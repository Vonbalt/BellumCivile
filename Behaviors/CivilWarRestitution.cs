using System;
using System.Collections.Generic;
using System.Linq;
using BellumCivile.Patches;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using C = BellumCivile.BellumCivileConstants;

namespace BellumCivile.Behaviors
{
    public partial class CivilWarResolutionBehavior
    {
        private List<string> _pendingReunifications = new List<string>();
        private List<CivilWarRestitutionDemand> _restitutionDemands = new List<CivilWarRestitutionDemand>();
        private CivilWarRestitutionDemand _activeRestitutionInquiry;
        private enum RestitutionReply { Return, Keep }

        private void SyncForeignRestitution(IDataStore store)
        {
            store.SyncData("BC_PendingReunifications", ref _pendingReunifications);
            store.SyncData("BC_CivilWarRestitution", ref _restitutionDemands);
            if (_pendingReunifications == null) _pendingReunifications = new List<string>();
            if (_restitutionDemands == null) _restitutionDemands = new List<CivilWarRestitutionDemand>();
            if (store.IsLoading) _activeRestitutionInquiry = null;
        }

        private void CaptureRestitutionDemand(Kingdom rebel, Kingdom crown, Kingdom occupier, WarScoreRecord war)
        {
            if (!WarPeaceRevampBehavior.IsRevampEnabled() || war?.IsActive != true || crown.IsEliminated
                || BellumKingdomVisibilityHelper.IsTemporaryBellumKingdom(occupier)
                || ModIntegrationHelper.IsDiplomacyRebelKingdom(occupier)
                || _restitutionDemands.Any(d => d?.Rebel == rebel && d.Occupier == occupier)) return;

            var demand = new CivilWarRestitutionDemand { Rebel = rebel, Crown = crown, Occupier = occupier };
            foreach (var baseline in war.FiefSnapshots)
            {
                if (baseline == null || baseline.OwnerKingdomId != rebel.StringId || (!baseline.IsTown && !baseline.IsCastle)) continue;
                Settlement fief = FindRestitutionFief(baseline.SettlementId);
                // A house taking its own estate into a different realm is not a siege occupation.
                if (fief?.OwnerClan?.Kingdom != occupier || fief.OwnerClan.StringId == baseline.OwnerClanId) continue;
                demand.Holdings.Add(new WarScoreFiefSnapshotRecord(baseline.SettlementId, crown.StringId,
                    baseline.OwnerClanId, baseline.IsTown, baseline.IsCastle));
            }
            if (demand.Holdings.Count == 0) return;

            // For a war already active against the Crown, only a recorded earlier siege can override
            // a baseline that recorded the occupier as the owner when that war began.
            foreach (var entry in war.Events ?? Array.Empty<WarScoreEventRecord>())
            {
                if (entry == null || (entry.EventType != WarScoreEventType.TownCaptured && entry.EventType != WarScoreEventType.CastleCaptured)
                    || string.IsNullOrEmpty(entry.SettlementId)) continue;
                if (entry.ActorKingdomId == occupier.StringId && entry.TargetKingdomId == rebel.StringId)
                    demand.SiegeDays[entry.SettlementId] = entry.Day;
                else demand.SiegeDays.Remove(entry.SettlementId);
            }
            _restitutionDemands.Add(demand);
            BellumCivileLogger.Log($"Rebel occupations recorded for restitution; rebel={rebel.StringId}; crown={crown.StringId}; "
                + $"occupier={occupier.StringId}; holdings={string.Join(",", demand.Holdings.Select(s => s.SettlementId))}.");
        }

        private static Settlement FindRestitutionFief(string id) => Settlement.All.FirstOrDefault(f => f?.StringId == id);

        private void ProcessForeignRestitution()
        {
            if (_restitutionDemands.Count == 0 || _activeRestitutionInquiry != null || !WarPeaceRevampBehavior.IsRevampEnabled()) return;
            var scores = Campaign.Current?.GetCampaignBehavior<WarScoreBehavior>();
            if (scores == null) return;
            foreach (var demand in _restitutionDemands.ToList())
            {
                if (!RefreshRestitutionDemand(demand)) continue;
                if (demand.ReturnAgreed) { ReturnRestitutionFiefs(demand); continue; }
                if (demand.Crown.IsAtWarWith(demand.Occupier))
                {
                    if (scores.CarryRestitutionIntoExistingWar(demand)) FinishRestitution(demand, war: true);
                    continue;
                }

                var pact = GetRestitutionPact(demand);
                if (IsPlayerRestitutionRuler(demand))
                {
                    if (InformationManager.IsAnyInquiryActive() || ConflictOutcomeBehavior.Current?.HasPending == true
                        || !(Game.Current?.GameStateManager?.ActiveState is MapState) || Hero.OneToOneConversationHero != null) continue;
                    ShowRestitutionDemand(demand, pact);
                    break;
                }
                if (!CanRefuseRestitution(demand))
                {
                    ReturnRestitutionFiefs(demand);
                    continue;
                }

                var ruler = demand.Occupier.Leader;
                float strengthRatio = demand.Occupier.CurrentTotalStrength / System.Math.Max(1f, demand.Crown.CurrentTotalStrength);
                float load = Kingdom.All.Count(k => k != demand.Occupier && !k.IsEliminated && demand.Occupier.IsAtWarWith(k));
                int occupationValue = demand.Holdings.Sum(f => f.IsTown ? (int)C.WarScoreTownCaptured : (int)C.WarScoreCastleCaptured);
                if (CivilWarRestitutionDemand.ShouldKeep(pact != null, strengthRatio,
                    WarScoreBehavior.CalculatePowerWeightedWarWill(demand.Occupier), load, ruler.GetTraitLevel(DefaultTraits.Valor),
                    ruler.GetTraitLevel(DefaultTraits.Calculating), ruler.GetTraitLevel(DefaultTraits.Honor), occupationValue)
                    && OpenRestitutionWar(demand, scores, null)) continue;
                ReturnRestitutionFiefs(demand);
            }
        }

        private bool RefreshRestitutionDemand(CivilWarRestitutionDemand demand)
        {
            if (demand?.Rebel == null || demand.Crown == null || demand.Occupier == null
                || demand.Crown.IsEliminated || demand.Occupier.IsEliminated)
            {
                _restitutionDemands.Remove(demand);
                return false;
            }
            if (!demand.Rebel.IsEliminated || CivilWarConflictBehavior.IsRealmTransferPending(demand.Crown)
                || CivilWarConflictBehavior.IsRealmTransferPending(demand.Occupier)) return false;
            demand.Holdings?.RemoveAll(f => FindRestitutionFief(f?.SettlementId)?.OwnerClan?.Kingdom != demand.Occupier);
            if (demand.Holdings == null || demand.Holdings.Count == 0
                || (demand.RestitutionWarDeclared && !demand.Crown.IsAtWarWith(demand.Occupier)))
            {
                _restitutionDemands.Remove(demand);
                return false;
            }
            return IsRestitutionHouse(demand.Crown.RulingClan, demand.Crown)
                && IsRestitutionHouse(demand.Occupier.RulingClan, demand.Occupier);
        }

        private static bool IsRestitutionHouse(Clan house, Kingdom realm) => house != null && house.Kingdom == realm
            && !house.IsEliminated && !house.IsUnderMercenaryService && house.Leader?.IsAlive == true && house.Leader.Clan == house;

        private static bool IsPlayerRestitutionRuler(CivilWarRestitutionDemand demand) => demand.Occupier.Leader == Hero.MainHero
            && demand.Occupier.RulingClan == Clan.PlayerClan;

        private static bool CanRefuseRestitution(CivilWarRestitutionDemand demand) => WarScoreBehavior.IsForeignWarPair(demand.Crown, demand.Occupier)
            && !demand.Crown.IsAllyWith(demand.Occupier)
            && ClientKingdomBehavior.Instance?.IsProtectedClientPair(demand.Crown, demand.Occupier) != true
            && ClientKingdomBehavior.Instance?.CanDeclareWar(demand.Crown, demand.Occupier, out _) != false
            && Campaign.Current?.GetCampaignBehavior<HostagePactBehavior>()?.IsPreparingPactBetween(demand.Crown, demand.Occupier) != true;

        private static HostagePactRecord GetRestitutionPact(CivilWarRestitutionDemand demand)
            => Campaign.Current?.GetCampaignBehavior<HostagePactBehavior>()?.GetActivePacts(demand.Crown)
                .FirstOrDefault(p => p.FirstRealm == demand.Occupier || p.SecondRealm == demand.Occupier);

        private void ShowRestitutionDemand(CivilWarRestitutionDemand demand, HostagePactRecord pact, bool reminder = false)
        {
            var emittedHoldings = demand.Holdings.Select(f => f.SettlementId).ToList();
            bool canRefuse = CanRefuseRestitution(demand);
            var body = !canRefuse
                ? new TextObject("{=BC_RestitutionDemandProtected}A messenger from {RULER} brings word that {REALM} is once more united. The Crown demands the return of {FIEFS}. Your realm's obligations leave you no choice but to return the holdings.")
                : new TextObject("{=BC_RestitutionDemandBody}A messenger from {RULER} brings word that {REALM} is once more united. They demand the return of {FIEFS}, taken while its lords fought among themselves. If you refuse, {RULER} threatens war to reclaim their lands.");
            body.SetTextVariable("REALM", demand.Crown.Name).SetTextVariable("RULER", demand.Crown.Leader.Name)
                .SetTextVariable("FIEFS", string.Join(", ", emittedHoldings.Select(id => FindRestitutionFief(id)?.Name?.ToString() ?? id)));
            if (canRefuse && pact != null)
                body = new TextObject("{=BC_RestitutionDemandPact}{DEMAND}\n\nIf you refuse, your pledge of peace will be broken. Any hostages you gave may be kept prisoner or put to death.").SetTextVariable("DEMAND", body);
            if (reminder)
                body = new TextObject("{=BC_RestitutionMessengerWaits}{DEMAND}\n\nThe messenger holds his ground. 'I cannot return to my sovereign without your answer.'").SetTextVariable("DEMAND", body);

            string title = new TextObject("{=BC_RestitutionTitle}A Demand for Restitution").ToString();
            string returnText = new TextObject("{=BC_RestitutionReturn}Return the holdings").ToString();
            string refuseText = new TextObject("{=BC_RestitutionRefuse}Refuse the demand").ToString();
            void Answer(RestitutionReply reply)
            {
                if (!TryCloseRestitutionInquiry(demand)
                    || !emittedHoldings.SequenceEqual(demand.Holdings.Select(f => f.SettlementId))) return;
                RespondToRestitution(demand, reply, pact);
            }
            void RequestAnswer()
            {
                if (TryCloseRestitutionInquiry(demand))
                    ShowRestitutionDemand(demand, GetRestitutionPact(demand), reminder: true);
            }

            _activeRestitutionInquiry = demand;
            try
            {
                if (RestitutionInquiryExitPatch.IsAvailable)
                {
                    InformationManager.ShowInquiry(new ExplicitChoiceInquiryData(title, body.ToString(), returnText, refuseText,
                        () => Answer(RestitutionReply.Return), canRefuse ? (Action)(() => Answer(RestitutionReply.Keep)) : null,
                        !reminder ? (Action)RequestAnswer : null), true);
                    return;
                }

                // On an unsupported UI build the choice list keeps Escape separate from both answers.
                var choices = new List<InquiryElement> { new InquiryElement(RestitutionReply.Return, returnText, null) };
                if (canRefuse) choices.Add(new InquiryElement(RestitutionReply.Keep, refuseText, null));
                MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(title, body.ToString(), choices,
                    !reminder, 1, 1, new TextObject("{=BC_RestitutionAnswer}Give your answer").ToString(),
                    new TextObject("{=BC_RestitutionBack}Go back").ToString(),
                    selected =>
                    {
                        if (selected?.Count == 1 && choices.Contains(selected[0]) && selected[0].Identifier is RestitutionReply reply)
                            Answer(reply);
                        else TryCloseRestitutionInquiry(demand);
                    },
                    _ => RequestAnswer()), true);
            }
            catch
            {
                _activeRestitutionInquiry = null;
                throw;
            }
        }

        private bool TryCloseRestitutionInquiry(CivilWarRestitutionDemand demand)
        {
            if (_activeRestitutionInquiry != demand) return false;
            _activeRestitutionInquiry = null;
            return WarPeaceRevampBehavior.IsRevampEnabled() && _restitutionDemands.Contains(demand) && RefreshRestitutionDemand(demand)
                && IsPlayerRestitutionRuler(demand) && !demand.Crown.IsAtWarWith(demand.Occupier);
        }

        private void RespondToRestitution(CivilWarRestitutionDemand demand, RestitutionReply reply, HostagePactRecord shownPact)
        {
            if (reply == RestitutionReply.Return)
            {
                ReturnRestitutionFiefs(demand);
                return;
            }
            if (reply != RestitutionReply.Keep || !CanRefuseRestitution(demand)) return;
            var pact = GetRestitutionPact(demand);
            if (pact != shownPact) return;
            var scores = Campaign.Current?.GetCampaignBehavior<WarScoreBehavior>();
            if (scores != null && OpenRestitutionWar(demand, scores, pact)) return;
            BellumCivileNotifications.Show(new TextObject("{=BC_RestitutionWarBlocked}War could not be declared. The Crown's demand still stands."),
                BellumNotificationColors.Warning, primaryKingdom: demand.Occupier);
        }

        private bool OpenRestitutionWar(CivilWarRestitutionDemand demand, WarScoreBehavior scores, HostagePactRecord pact)
        {
            var baselines = demand.Holdings.Select(f => RestitutionBaselineForCurrentHouse(demand, f)).ToList();
            var context = new RestitutionWarContext(demand.Crown, demand.Occupier, baselines, pact);
            try { context.Run(() => DeclareWarAction.ApplyByKingdomDecision(demand.Crown, demand.Occupier)); }
            catch (Exception ex) { BellumCivileLogger.Log("Restitution war declaration was interrupted: " + ex); }
            if (!demand.Crown.IsAtWarWith(demand.Occupier)) return false;
            demand.RestitutionWarDeclared = true;
            // A later native or mod callback can fail after the stance has already changed.
            if (pact != null)
                Campaign.Current?.GetCampaignBehavior<HostagePactBehavior>()?.ResolveRestitutionPactBreach(pact, demand.Crown, demand.Occupier);
            if (scores.EnsureRestitutionWarTracked(demand, baselines)) FinishRestitution(demand, war: true);
            return true;
        }

        internal static WarScoreFiefSnapshotRecord RestitutionBaselineForCurrentHouse(CivilWarRestitutionDemand demand, WarScoreFiefSnapshotRecord fief)
        {
            Clan recipient = ResolveClanById(fief.OwnerClanId);
            if (!IsRestitutionHouse(recipient, demand.Crown)) recipient = demand.Crown.RulingClan;
            return new WarScoreFiefSnapshotRecord(fief.SettlementId, demand.Crown.StringId, recipient?.StringId, fief.IsTown, fief.IsCastle);
        }

        private void ReturnRestitutionFiefs(CivilWarRestitutionDemand demand)
        {
            demand.ReturnAgreed = true;
            foreach (var holding in demand.Holdings.ToList())
            {
                Settlement fief = FindRestitutionFief(holding.SettlementId);
                if (fief?.OwnerClan?.Kingdom != demand.Occupier) { demand.Holdings.Remove(holding); continue; }
                if (fief.IsUnderSiege) continue;
                var baseline = RestitutionBaselineForCurrentHouse(demand, holding);
                Clan recipient = ResolveClanById(baseline.OwnerClanId);
                if (!IsRestitutionHouse(recipient, demand.Crown)) continue;
                try { BellumTreatyTransferContext.Run(() => ChangeOwnerOfSettlementAction.ApplyByDefault(recipient.Leader, fief)); }
                catch (Exception ex) { BellumCivileLogger.Log($"Restitution handover interrupted; fief={fief.StringId}; {ex}"); }
                if (fief.OwnerClan?.Kingdom == demand.Crown) demand.Holdings.Remove(holding);
            }
            if (demand.Holdings.Count == 0) FinishRestitution(demand, war: false);
        }

        private void OnRestitutionFiefOwnerChanged(Settlement fief, bool openToClaim, Hero newOwner, Hero oldOwner,
            Hero capturer, ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail detail)
        {
            if (_restitutionDemands.Count == 0 || fief == null || !fief.IsFortification) return;
            var formerRealm = oldOwner?.Clan?.Kingdom;
            if (formerRealm == null || formerRealm == fief.OwnerClan?.Kingdom) return;
            foreach (var demand in _restitutionDemands)
                if (demand?.Occupier == formerRealm) demand.Holdings?.RemoveAll(f => f?.SettlementId == fief.StringId);
        }

        internal void RecognizeRatifiedRestitutionHoldings(IEnumerable<TreatyTermRecord> terms)
        {
            if (_restitutionDemands.Count == 0) return;
            foreach (var term in terms)
            {
                if (term == null || !ClientWarTerritory.IsTerritorial(term.Type)) continue;
                string occupierId = term.Type == TreatyTermType.RecognizeClientOccupation ? term.ThirdKingdomId : term.ToKingdomId;
                foreach (var demand in _restitutionDemands)
                    if (demand?.Occupier != null && demand.Occupier.StringId == occupierId
                        && (demand.Crown?.StringId == term.FromKingdomId || demand.Rebel?.StringId == term.FromKingdomId))
                        demand.Holdings?.RemoveAll(f => f?.SettlementId == term.SettlementId);
            }
        }

        private void FinishRestitution(CivilWarRestitutionDemand demand, bool war)
        {
            _restitutionDemands.Remove(demand);
            var notice = new TextObject(war
                ? "{=BC_RestitutionWarBegins}{CROWN} is at war with {OCCUPIER} over the holdings seized during the civil war."
                : "{=BC_RestitutionLandReturned}{OCCUPIER} has returned the disputed holdings to {CROWN}.")
                .SetTextVariable("CROWN", demand.Crown.Name).SetTextVariable("OCCUPIER", demand.Occupier.Name);
            BellumCivileNotifications.Show(notice, war ? BellumNotificationColors.Warning : BellumNotificationColors.Success,
                primaryKingdom: demand.Crown, secondaryKingdom: demand.Occupier, isMajorEvent: true);
            BellumCivileLogger.Log($"Reunification restitution settled; crown={demand.Crown.StringId}; occupier={demand.Occupier.StringId}; at_war={war}.");
        }
    }
}
