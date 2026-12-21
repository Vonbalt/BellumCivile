using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    public partial class ClaimFeudBehavior
    {
        internal event Action<ClaimFeudSnapshot> PetitionReady;

        internal IReadOnlyList<ClaimFeudSnapshot> GetFeudSnapshots(Kingdom realm)
        {
            if (realm == null || realm.IsEliminated || string.IsNullOrEmpty(realm.StringId)) return Array.Empty<ClaimFeudSnapshot>();
            var titles = Campaign.Current.GetCampaignBehavior<FeudalTitleBehavior>();
            if (titles == null) return Array.Empty<ClaimFeudSnapshot>();

            var results = new List<ClaimFeudSnapshot>();
            using (new ClanReadScope())
            {
                foreach (var record in _feuds)
                {
                    if (record?.ParentKingdomId != realm.StringId || !IsActiveFeudState(record.State)) continue;
                    var claimant = ResolveClan(record.ClaimantClanId);
                    var holder = ResolveClan(record.HolderClanId);
                    var title = titles.GetTitle(record.TargetTitleId);
                    if (claimant == null || holder == null || title == null) continue;
                    results.Add(FeudSnapshot(record, realm, claimant, holder, titles, title));
                }
            }
            return results.AsReadOnly();
        }

        private ClaimFeudSnapshot FeudSnapshot(ClaimFeudRecord record, Kingdom realm, Clan claimant, Clan holder,
            FeudalTitleBehavior titles, FeudalTitleRecord title)
        {
            // The saved side rosters also contain each principal. Do not roll calls
            // to arms or claim that projected support has already been pledged.
            IReadOnlyList<Clan> Supporters(string ids) => SplitClanIds(ids)
                .Where(id => !record.HasWithdrawn(id)).Select(ResolveClan)
                .Where(c => c != null && !c.IsEliminated && c != claimant && c != holder && c != realm.RulingClan)
                .ToList().AsReadOnly();
            return new ClaimFeudSnapshot(record, realm, claimant, holder,
                FeudalTitleDisplayHelper.FormatTitleName(title, claimant),
                Supporters(record.ClaimantSupporterIds), Supporters(record.HolderSupporterIds),
                CanHearPetition(record, realm, realm.RulingClan?.Leader, claimant, holder, titles, title, out _));
        }

        // Offer only the existing queue window. A listener cannot hold up Bellum's
        // next daily decision by failing, declining or simply never calling back.
        private void NotifyPetitionReady(ClaimFeudRecord record, Clan claimant, Clan holder,
            FeudalTitleBehavior titles, FeudalTitleRecord title)
        {
            var listeners = PetitionReady;
            if (listeners == null) return;
            var realm = claimant.Kingdom;
            if (realm == null) return;
            ClaimFeudSnapshot snapshot;
            using (new ClanReadScope())
                snapshot = FeudSnapshot(record, realm, claimant, holder, titles, title);
            if (!snapshot.CanJudge) return;
            foreach (Action<ClaimFeudSnapshot> listener in listeners.GetInvocationList())
            {
                if (record.State != ClaimFeudState.PetitionReady || record.Judgment != ClaimFeudJudgment.None
                    || record.IntegrationId != snapshot.Id) break;
                try { listener(snapshot); }
                catch (Exception ex) { BellumCivileLogger.Log($"Claim feud petition listener failed for {snapshot.Id}: {ex}"); }
            }
        }

        private bool CanHearPetition(ClaimFeudRecord record, Kingdom realm, Hero ruler, Clan claimant, Clan holder,
            FeudalTitleBehavior titles, FeudalTitleRecord title, out TextObject reason)
        {
            reason = null;
            if (record == null || record.Judgment != ClaimFeudJudgment.None || record.Pressure != 100f
                || (record.State != ClaimFeudState.PetitionReady && record.State != ClaimFeudState.AwaitingPlayerRulerJudgment)
                || realm == null || realm.IsEliminated || realm.StringId != record.ParentKingdomId
                || ruler == null || !ruler.IsAlive || realm.RulingClan?.Leader != ruler
                || claimant?.Kingdom != realm || holder?.Kingdom != realm || claimant == holder
                || claimant.Leader?.IsAlive != true || holder.Leader?.IsAlive != true || titles == null)
            {
                reason = BellumIntegration.UnavailablePetition();
                return false;
            }
            if (_shownPlayerRulerJudgmentInquiries.Contains(record.IntegrationId))
            {
                reason = new TextObject("{=BC_Integration_PetitionOpen}The ruler is already hearing this petition.");
                return false;
            }
            if (!IsRecordStillValid(titles, record, claimant, holder, title, out _))
            {
                reason = new TextObject("{=BC_ClaimFeud_ReportInvalid}The feud is no longer legally valid.");
                return false;
            }
            if (CourtAgendaBehavior.Current?.HasPendingRoyalPeace(realm) == true
                || TryGetTemporaryPauseReason(record, claimant, holder, out _))
            {
                reason = new TextObject("{=BC_Integration_PetitionSuspended}The Crown cannot hear this dispute at present.");
                return false;
            }
            return true;
        }

        // A null verdict is a read-only eligibility check. Both entry points
        // resolve current campaign objects rather than trusting an old snapshot.
        internal bool TryHandlePetition(Hero ruler, string id, ClaimFeudVerdict? verdict, out TextObject reason)
        {
            reason = BellumIntegration.UnavailablePetition();
            if (string.IsNullOrEmpty(id) || ruler == null) return false;
            var record = _feuds.FirstOrDefault(f => f?.IntegrationId == id);
            if (record == null) return false;
            var titles = Campaign.Current.GetCampaignBehavior<FeudalTitleBehavior>();
            var title = titles?.GetTitle(record.TargetTitleId);
            var realm = ResolveKingdom(record.ParentKingdomId);
            var claimant = ResolveClan(record.ClaimantClanId);
            var holder = ResolveClan(record.HolderClanId);
            if (!CanHearPetition(record, realm, ruler, claimant, holder, titles, title, out reason)) return false;
            if (!verdict.HasValue) return true;
            ClaimFeudJudgment judgment;
            switch (verdict.Value)
            {
                case ClaimFeudVerdict.UpholdClaimant: judgment = ClaimFeudJudgment.UpholdClaimant; break;
                case ClaimFeudVerdict.UpholdHolder: judgment = ClaimFeudJudgment.UpholdHolder; break;
                case ClaimFeudVerdict.Abstain: judgment = ClaimFeudJudgment.Abstain; break;
                default:
                    reason = new TextObject("{=BC_Integration_PetitionVerdict}That is not a valid ruling on a private feud.");
                    return false;
            }
            ResolvePetition(titles, record, claimant, holder, title, judgment);
            if (record.Judgment == judgment) return true;
            reason = BellumIntegration.UnavailablePetition();
            return false;
        }
    }
}
