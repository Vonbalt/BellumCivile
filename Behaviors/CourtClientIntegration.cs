using System;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    public sealed partial class CourtAgendaBehavior
    {
        private RealmUnionRecord _clientRetirementAuthorization;

        internal TextObject ClientIntegrationTerms(Kingdom overlord, Kingdom client)
        {
            var titles = Campaign.Current?.GetCampaignBehavior<FeudalTitleBehavior>();
            var crown = titles?.GetKingdomPoliticalTitle(overlord);
            var acquired = titles?.GetKingdomPoliticalTitle(client);
            if (crown == null || acquired == null) return null;
            string key = acquired.TitleType > crown.TitleType
                ? "{=BC_ClientMotionHigherCrown}{TITLE} will pass to the ruling house and become the realm's primary title."
                : acquired.TitleType == crown.TitleType
                    ? "{=BC_ClientMotionEqualCrown}{TITLE} will pass to the ruling house as a secondary title."
                    : "{=BC_ClientMotionLowerCrown}The former ruler will keep {TITLE} as a subordinate title.";
            var text = new TextObject("{=BC_ClientMotionIntegrationTerms}{CLIENT} will cease to stand as a separate realm. Its houses will keep their lands. {CROWN_TERMS}")
                .SetTextVariable("CLIENT", client.Name).SetTextVariable("CROWN_TERMS",
                    new TextObject(key).SetTextVariable("TITLE", acquired.Name));
            var secondary = titles.GetAdditionalClientCrowns(client.RulingClan, acquired, crown).ToArray();
            return secondary.Length == 0 ? text : new TextObject("{=BC_ClientMotionSecondaryCrowns}{TERMS} The Crown also receives {TITLES}.")
                .SetTextVariable("TERMS", text).SetTextVariable("TITLES", string.Join(", ", secondary.Select(t => t.Name)));
        }

        private static bool ClientIntegrationAvailable(Kingdom overlord, CourtClientMotionRecord motion)
        {
            var client = motion.Client;
            if (overlord.FactionsAtWarWith.OfType<Kingdom>().Any() || client.FactionsAtWarWith.OfType<Kingdom>().Any()
                || WarPeaceRevampBehavior.HasInternalConflict(overlord) || WarPeaceRevampBehavior.HasInternalConflict(client)) return false;
            var titles = Campaign.Current?.GetCampaignBehavior<FeudalTitleBehavior>();
            var clientTitle = titles?.GetKingdomPoliticalTitle(client);
            var crown = titles?.GetKingdomPoliticalTitle(overlord);
            if (clientTitle == null || crown == null || clientTitle == crown || clientTitle.TitleId != motion.ClientCrownId
                || crown.TitleId != motion.OverlordCrownId || clientTitle.DeFactoHolderClanId != client.RulingClan.StringId
                || crown.DeFactoHolderClanId != overlord.RulingClan.StringId || clientTitle.DeJureHolderClanId != client.RulingClan.StringId
                || crown.DeJureHolderClanId != overlord.RulingClan.StringId) return false;
            var campaign = Campaign.Current;
            var pacts = campaign.GetCampaignBehavior<DefensivePactBehavior>();
            return campaign.GetCampaignBehavior<HostagePactBehavior>()?.HasPendingPartitionCustody(client) == false
                && campaign.GetCampaignBehavior<ForeignTreatyBehavior>()?.HasPendingRealmUnionSettlement(client.StringId) == false
                && pacts?.HasMembership(client.StringId) != true;
        }

        private static bool TryReadClientIntegrationHouses(Kingdom crown, CourtClientMotionRecord motion, out Clan[] houses)
        {
            houses = null;
            var client = motion.Client;
            var manager = Campaign.Current.GetCampaignBehavior<FactionManagerBehavior>();
            var treaties = Campaign.Current.GetCampaignBehavior<ForeignTreatyBehavior>();
            var alliances = Campaign.Current.GetCampaignBehavior<IAllianceCampaignBehavior>();
            var trade = Campaign.Current.GetCampaignBehavior<ITradeAgreementsCampaignBehavior>();
            if (manager == null || treaties == null || trade == null || alliances == null || client.UnresolvedDecisions.Count > 0
                || client.Armies.Any() || manager.GetFactionsInKingdom(client).Any(f => !f.IsIdeology)
                || treaties.GetRealmUnionTributes(client.StringId).Count > 0
                || !RealmUnionAllianceAdapter.CanTransferCalls(alliances, client, crown, out _)) return false;

            // Do not erase or silently assume an absorbed realm's unrelated diplomatic obligations.
            if (Kingdom.All.Any(other => other != null && other != client && !other.IsEliminated
                && ((other != crown && (alliances.IsAllyWithKingdom(client, other) || trade.HasTradeAgreement(client, other, out _)))
                    || (client.GetStanceWith(other)?.GetDailyTributeToPay(client) ?? 0) != 0))) return false;

            houses = client.Clans.OrderBy(c => c == client.RulingClan).ToArray();
            var known = houses.ToHashSet();
            if (houses.Length == 0 || !houses.Contains(client.RulingClan) || houses.Distinct().Count() != houses.Length
                || Clan.All.Any(c => c.Kingdom == client && !known.Contains(c))
                || houses.Any(c => c == null || c.IsEliminated || c.Kingdom != client || c.IsBanditFaction
                    || c.IsUnderMercenaryService && c.Settlements.Count != 0
                    || !c.IsUnderMercenaryService && NobleClanEligibilityHelper.IsNonPlayerMinorClan(c)
                    || c.Heroes.Any(h => h.PartyBelongedTo?.MapEvent != null || h.PartyBelongedTo?.SiegeEvent != null || h.PartyBelongedTo?.Army != null)
                    || c.Settlements.Any(s => s.SiegeEvent != null || s.Party?.MapEvent != null))) return false;
            return true;
        }

        private bool TryCaptureClientIntegration(CourtAgendaRecord agenda)
        {
            var motion = agenda.ClientMotion;
            if (motion?.Integration != null || motion?.Approved != true || !ClientIntegrationAvailable(agenda.Realm, motion)
                || !TryReadClientIntegrationHouses(agenda.Realm, motion, out var houses)) return false;
            var client = motion.Client;
            var crown = agenda.Realm;
            var titles = Campaign.Current.GetCampaignBehavior<FeudalTitleBehavior>();
            var inherited = titles.GetTitle(motion.ClientCrownId);
            var primary = titles.GetTitle(motion.OverlordCrownId);
            var crowns = new[] { inherited, primary }.Concat(titles.GetAdditionalClientCrowns(client.RulingClan, inherited, primary));
            motion.Integration = new RealmUnionRecord { Source = client, Destination = crown, Heir = motion.OverlordRuler,
                PreviousHouse = client.RulingClan, SurvivingHouse = crown.RulingClan, CapturedAt = CampaignTime.Now,
                InheritedCrownId = inherited.TitleId, PrimaryCrownId = primary.TitleId,
                Titles = crowns.Select(RealmUnionTitleRecord.Capture).ToList(),
                Clans = houses.Select(RealmUnionSnapshotService.CaptureClan).ToList() };
            return true;
        }

        private static bool EmptyClientRealm(Kingdom realm) => !realm.Clans.Any() && !realm.Settlements.Any() && !realm.Armies.Any()
            && !Clan.All.Any(c => c.Kingdom == realm) && !Settlement.All.Any(s => s.OwnerClan?.Kingdom == realm);

        internal bool IsClientIntegrationProtected(Kingdom realm) => realm != null && _agendas.Any(a =>
            a.ClientMotion?.Integration is RealmUnionRecord j && !j.Completed && (j.Source == realm || j.Destination == realm));

        internal bool ConsumeClientIntegrationRetirement(Kingdom realm)
        {
            var journal = _clientRetirementAuthorization;
            if (journal?.Source != realm || journal == null) return false;
            _clientRetirementAuthorization = null;
            return !journal.Completed && journal.RetirementStarted && !journal.SourceRetired && EmptyClientRealm(realm);
        }

        private bool TryAdvanceClientIntegration(CourtAgendaRecord agenda)
        {
            var motion = agenda.ClientMotion;
            var journal = motion.Integration;
            if (journal.Completed) return true;
            var factions = Campaign.Current?.GetCampaignBehavior<FactionManagerBehavior>();
            var titles = Campaign.Current?.GetCampaignBehavior<FeudalTitleBehavior>();
            if (factions == null || titles == null || journal.Destination.IsEliminated || journal.Destination.RulingClan != journal.SurvivingHouse
                || journal.Destination.IsAtWarWith(journal.Source)) return false;
            string failed = null;
            try
            {
                foreach (var entry in journal.Clans)
                {
                    if (entry.ActionCompleted && (entry.EndMercenaryContract || entry.RestorationCompleted)) continue;
                    if (!CrownAccessionBehavior.ApplyRealmUnionClanMove(journal, entry, factions, out failed)) return false;
                }
                if (!EmptyClientRealm(journal.Source)) { failed = "client realm is not empty"; return false; }
                if (!RealmUnionRetirementRules.VerifyDeliveredClans(journal, out failed) || journal.Clans.Any(r =>
                    r.Clan.IsEliminated || r.Clan.Kingdom != (r.EndMercenaryContract ? null : journal.Destination)
                    || !r.Holdings.SequenceEqual(r.Clan.Settlements.Select(s => s.StringId).OrderBy(id => id, StringComparer.Ordinal))))
                { failed = failed ?? "a delivered house or holding changed before retirement"; return false; }
                if (!journal.CrownVerified && !titles.ApplyClientIntegrationCrown(journal))
                { failed = "integrated crown could not be verified"; return false; }
                journal.CrownVerified = true;
                if (!journal.ObligationsSettled && ClientKingdomBehavior.Instance?.CloseIntegratedClientage(journal, motion.Clientage) != true)
                { failed = "client agreements could not be closed"; return false; }
                journal.ObligationsSettled = true;
                if (!journal.Source.IsEliminated)
                {
                    journal.RetirementStarted = true;
                    _clientRetirementAuthorization = journal;
                    try { DestroyKingdomAction.Apply(journal.Source); }
                    finally { _clientRetirementAuthorization = null; }
                }
                if (!journal.Source.IsEliminated) { failed = "native retirement was vetoed"; return false; }
                journal.SourceRetired = true;
                journal.Completed = true;
                journal.PendingReason = null;
                titles.CompleteClientIntegration(journal);
                return true;
            }
            catch (Exception ex) { failed = ex.ToString(); return journal.Completed; }
            finally
            {
                if (failed != null && journal.PendingReason != failed)
                    BellumCivileLogger.Log($"Client integration paused; source={journal.Source.StringId}; destination={journal.Destination.StringId}; reason={failed}.");
                journal.PendingReason = failed;
            }
        }
    }

    public sealed partial class ClientKingdomBehavior
    {
        internal bool CloseIntegratedClientage(RealmUnionRecord journal, ClientKingdomRecord expected)
        {
            var record = GetClientRecord(journal.Source);
            if (record != null && (record != expected || record.SuzerainKingdomId != journal.Destination.StringId)) return false;
            EndProtectedAgreements(journal.Source, journal.Destination, "client integration");
            if (record == null) return true;
            if (!_clients.Remove(record)) return false;
            AdvanceRuntimeRevision();
            return true;
        }
    }

    public partial class FeudalTitleBehavior
    {
        internal System.Collections.Generic.IEnumerable<FeudalTitleRecord> GetAdditionalClientCrowns(Clan house, FeudalTitleRecord client, FeudalTitleRecord overlord)
        {
            var historical = new System.Collections.Generic.HashSet<string>(_historicalRealmSovereignTitleByKingdomId.Values, StringComparer.Ordinal);
            return GetTitlesHeldByClan(house, deJure: false).Where(t => t.IsActive && t != client && t != overlord
                && t.TitleType >= overlord.TitleType && t.DeJureHolderClanId == house.StringId
                && (t.TitleType >= FeudalTitleType.Kingdom || historical.Contains(t.TitleId)));
        }

        internal bool ApplyClientIntegrationCrown(RealmUnionRecord journal)
        {
            var inherited = GetTitle(journal.InheritedCrownId);
            var primary = GetTitle(journal.PrimaryCrownId);
            if (inherited?.IsActive != true || primary?.IsActive != true || primary.DeFactoHolderClanId != journal.SurvivingHouse.StringId) return false;
            var snapshots = journal.Titles.Where(t => t.TitleId != primary.TitleId).ToArray();
            if (snapshots.Select(t => t.TitleId).Distinct().Count() != snapshots.Length || !snapshots.Any(t => t.TitleId == inherited.TitleId)) return false;
            var transfer = new System.Collections.Generic.List<FeudalTitleRecord>();
            foreach (var snapshot in snapshots)
            {
                var title = GetTitle(snapshot.TitleId);
                if (title?.IsActive != true || title.TitleType != snapshot.Rank || title.ParentTitleId != snapshot.LegalParentId
                    || title.AssociatedKingdomId != snapshot.OriginRealmId || title.CapitalSettlementId != snapshot.CapitalId) return false;
                bool eligibleToTransfer = title.TitleType >= primary.TitleType;
                string holder = title.DeFactoHolderClanId;
                if (holder != title.DeJureHolderClanId || holder != journal.PreviousHouse.StringId
                    && (!eligibleToTransfer || holder != journal.SurvivingHouse.StringId)) return false;
                if (eligibleToTransfer) transfer.Add(title);
            }
            foreach (var title in transfer.Where(t => t.DeFactoHolderClanId != journal.SurvivingHouse.StringId))
            {
                title.SetDeFactoHolder(journal.SurvivingHouse.StringId);
                title.SetDeJureHolder(journal.SurvivingHouse.StringId);
                title.MarkSynced(CurrentDay);
                RemoveRedundantClaimsForHolder(journal.SurvivingHouse, title);
            }
            var higher = transfer.Where(t => t.TitleType > primary.TitleType).OrderByDescending(t => t.TitleType)
                .ThenByDescending(t => t == inherited).ThenBy(t => t.TitleId, StringComparer.Ordinal).FirstOrDefault();
            if (inherited.TitleType < primary.TitleType) inherited.SetDeFactoParentTitle((higher ?? primary).TitleId);
            _currentRealmTitleByKingdomId[journal.Destination.StringId] = (higher ?? primary).TitleId;
            _historicalRealmSovereignTitleByKingdomId[journal.Source.StringId] = inherited.TitleId;
            RebuildRuntimeIndexes();
            return true;
        }

        internal void CompleteClientIntegration(RealmUnionRecord journal)
        {
            ReconcileAllDeFactoParents("client integration");
            RebuildRuntimeIndexes();
            RefreshCachedTitleNames();
            QueueServiceReviewForTitleAndChildren(GetTitle(journal.InheritedCrownId), "client integration");
        }
    }
}
