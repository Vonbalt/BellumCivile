using System;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    public partial class PartitionSuccessionBehavior
    {
        private CrownAccessionRecord _pendingGrant;
        private bool _deliveringGrant;
        internal bool GrantPending => _pendingGrant != null || _deliveringGrant;

        internal bool TryGrant(FeudalGrantPlan shown, string newHouseName, out TextObject failure)
        {
            failure = new TextObject("{=BC_Grant_Changed}The circumstances of this grant have changed. Review the terms again.");
            var titles = Campaign.Current.GetCampaignBehavior<FeudalTitleBehavior>();
            var root = titles.GetTitle(shown.Root.TitleId);
            if (root == null || shown.Source != Clan.PlayerClan || shown.Donor != Hero.MainHero || shown.Block != null) return false;
            var plan = new FeudalGrantPlan(root, shown.Recipient, shown.Audience, shown.IncludeHoldings);
            if (plan.Block != null) { failure = plan.Block; return false; }
            if (plan.Destination != shown.Destination || plan.Independent != shown.Independent || plan.Peer != shown.Peer
                || plan.RoyalGrant != shown.RoyalGrant || plan.Influence != shown.Influence || plan.Gold != shown.Gold
                || plan.IsHeir != shown.IsHeir || plan.Relation != shown.Relation || !plan.Titles.SequenceEqual(shown.Titles)
                || !plan.Fiefs.SequenceEqual(shown.Fiefs) || !plan.Household.SequenceEqual(shown.Household)) return false;
            if (plan.RoyalGrant)
                return FeudalTitlePlayerActionService.TryExecuteGrant(plan.Source, root, plan.Destination, out _, out _);
            bool retainer = plan.Audience == GrantAudience.Retainers;
            if (retainer && string.IsNullOrWhiteSpace(newHouseName)) return false;
            var record = new CrownAccessionRecord
            {
                Realm = plan.Source.Kingdom, PreviousHouse = plan.Source, Predecessor = plan.Donor,
                Heir = plan.Recipient, HeirHouse = plan.Recipient.Clan, Cadet = plan.Destination,
                IncomingSourceHouse = plan.Source, IncomingSourceHead = plan.Donor, IncomingSourceRealm = plan.Source.Kingdom,
                IncomingHousePrepared = true, HasLivingEndowment = plan.Audience == GrantAudience.Family,
                CreatesCadet = plan.Destination == null && !retainer, CadetId = "bc_partition_family_" + Guid.NewGuid().ToString("N"),
                CadetNamingSettlementId = plan.Fiefs.FirstOrDefault()?.StringId,
                RequiresRegency = plan.Recipient.Age < SuccessionLawHelper.GetAgeOfMajority(),
                PreserveHeirParty = true, Household = plan.Household.Select(h => h.StringId).ToList(),
                EndowmentFiefs = plan.Fiefs.Select(f => f.StringId).ToList(),
                EndowmentTitles = plan.Titles.Where(t => t.DeJureHolderClanId == plan.Source.StringId)
                    .OrderBy(t => t.TitleType).Select(t => t.TitleId).ToList(),
                EndowmentGold = plan.Gold, GrantRelation = plan.Relation, GrantRootId = root.TitleId,
                GrantedRank = (int)root.TitleType + 1, GrantAudienceId = (int)plan.Audience
            };
            if (record.CreatesCadet) record.CadetName = PreviewAbdicationCadetName(record);
            if (!NpcInfluenceBudgetService.TrySpend(plan.Source, plan.Influence,
                NpcInfluenceExpenseKind.Discretionary, "house_grant")) return false;
            _pendingGrant = record;
            if (retainer)
            {
                var barony = plan.Titles.First(t => t.TitleType == FeudalTitleType.Barony);
                var grant = new CompanionSubinfeudationPreview
                {
                    BaronyTitle = barony, Settlement = plan.Fiefs.First(),
                    LiegeTitle = titles.GetParentTitle(barony, FeudalHierarchyMode.DeFacto),
                    TransfersDeJure = barony.DeJureHolderClanId == plan.Source.StringId
                };
                try
                {
                    record.Cadet = CompanionSubinfeudationService.FoundRetainerHouse(record.Heir, grant, newHouseName);
                }
                catch (Exception ex) { BellumCivileLogger.Log("Retainer foundation interrupted: " + ex); }
                if (record.Cadet == null && record.Heir.Clan != null && record.Heir.Clan != plan.Source
                    && record.Heir.Clan.Leader == record.Heir) record.Cadet = record.Heir.Clan;
                if (record.Cadet == null)
                {
                    RefundGrant(record);
                    return false;
                }
            }
            ResumeHouseGrant();
            if (_pendingGrant == null && !record.EndowmentSettled) return false;
            failure = null;
            return true;
        }

        private void RefundGrant(CrownAccessionRecord record)
        {
            _pendingGrant = null;
            int cost = FeudalGrantPlan.Cost((GrantAudience)record.GrantAudienceId,
                (FeudalTitleType)(record.GrantedRank - 1), out _);
            NpcInfluenceBudgetService.Refund(record.EndowmentHouse, cost, NpcInfluenceExpenseKind.Discretionary, "house_grant");
        }

        private void ResumeHouseGrant()
        {
            var r = _pendingGrant;
            if (r == null || _deliveringGrant) return;
            _deliveringGrant = true;
            try
            {
                var source = r.EndowmentHouse;
                var titles = Campaign.Current.GetCampaignBehavior<FeudalTitleBehavior>();
                var audience = (GrantAudience)r.GrantAudienceId;
                if (audience == GrantAudience.Retainers && r.Cadet == null && r.Heir != null && r.Heir.Clan?.Leader == r.Heir
                    && r.Heir.Clan != source) r.Cadet = r.Heir.Clan;
                if (source?.IsEliminated != false || r.Heir?.IsAlive != true || r.EndowmentDonor?.IsAlive != true
                    || source.Kingdom != r.Realm || r.Realm?.IsEliminated != false || r.Cadet?.IsEliminated == true
                    || (!r.CreatesCadet || r.CadetInitialized) && r.Cadet?.Kingdom != r.Realm
                    || r.Heir.Clan != r.Cadet && !(r.CreatesCadet && !r.CadetAnnounced && r.Heir.Clan == source))
                {
                    FinishInterruptedGrant(r);
                    return;
                }
                if (r.CreatesCadet && !r.CadetAnnounced)
                {
                    if (!PrepareAbdicationCadet(r))
                    {
                        // No household created yet: the player can try again once the family is available.
                        if (r.Cadet == null) RefundGrant(r);
                        return;
                    }
                }
                if (r.Cadet?.Leader == null || r.Cadet.Kingdom != r.Realm) return;
                if (r.CreatesCadet || audience == GrantAudience.Retainers)
                    titles.MoveCrownHeirClaims(r.Heir, source, r.Cadet);
                // Native callbacks may have transferred possession before the save.
                // Recheck both possession and legal rights before each remaining step.
                foreach (string id in r.EndowmentFiefs.Except(r.DeliveredFiefs).ToList())
                {
                    var land = Settlement.Find(id);
                    if (land?.Town == null || land.OwnerClan != source && land.OwnerClan != r.Cadet)
                    { FinishInterruptedGrant(r); return; }
                    if (land.OwnerClan != r.Cadet)
                    {
                        if (land.SiegeEvent != null || land.Party?.MapEvent != null || FiefDeliberationBehavior.IsAwaitingAllocation(land)) return;
                        if (!titles.TransferInheritedPossession(source, r.Cadet, land)) return;
                    }
                    r.DeliveredFiefs.Add(id);
                }
                foreach (string id in r.EndowmentTitles.Except(r.DeliveredTitles).ToList())
                {
                    var t = titles.GetTitle(id);
                    if (t?.IsActive != true || !titles.DeliverHouseTitle(source, r.Cadet, t))
                    { FinishInterruptedGrant(r); return; }
                    r.DeliveredTitles.Add(id);
                }
                if (!CrownAccessionBehavior.DeliverAbdicationGold(r)) return;
                CompleteHouseGrant(r);
            }
            catch (Exception ex)
            {
                if (_pendingGrant == r && r.Cadet == null) RefundGrant(r);
                BellumCivileLogger.Log("Household grant interrupted: " + ex);
            }
            finally { _deliveringGrant = false; }
        }

        private void FinishInterruptedGrant(CrownAccessionRecord r)
        {
            BellumCivileLogger.Log("Grant stopped after change of ownership or household: " + r.GrantRootId);
            if (r.DeliveredFiefs.Count == 0 && r.DeliveredTitles.Count == 0 && !r.GoldDebited) RefundGrant(r);
            else
            {
                r.GrantedRank = 0;
                CompleteHouseGrant(r, true);
            }
            BellumCivileNotifications.ShowPersonal(new TextObject("{=BC_Grant_Interrupted}Circumstances have changed. The remaining lands cannot be granted."),
                BellumNotificationColors.Warning);
        }

        private void CompleteHouseGrant(CrownAccessionRecord r, bool partial = false)
        {
            r.EndowmentSettled = true;
            if (r.HasLivingEndowment && !_familyGrants.Contains(r)) _familyGrants.Add(r);
            _pendingGrant = null;
            HouseholdMembership.Invalidate(r.EndowmentHouse);
            HouseholdMembership.Invalidate(r.Cadet);
            HereditaryLoyaltyBehavior.Instance?.Invalidate();
            var titles = Campaign.Current.GetCampaignBehavior<FeudalTitleBehavior>();
            titles.ReconcileHouseGrant();
            if (partial) return;
            var title = titles.GetTitle(r.GrantRootId);
            bool retainer = r.GrantAudienceId == (int)GrantAudience.Retainers;
            var memory = FeudalTitlePlayerActionService.GrantMemory(retainer);
            RelationMemoryService.ApplyChange(r.EndowmentDonor, r.Heir, r.GrantRelation, true,
                memory.Source, memory.Years, memory.Scope, title.Name);
            if (r.Realm.RulingClan == r.EndowmentHouse && !retainer)
                FeudalTitlePlayerActionService.ApplyGrantMoodFallout(r.Realm, r.Cadet, r.GrantRelation);
            if (r.Realm.RulingClan == r.EndowmentHouse) PoliticalContextBehavior.CrownFavor(r.Realm, r.Cadet);
            NotificationHelper.ShowFeudalTitleGranted(r.EndowmentHouse, r.Cadet, title, false, r.GrantRelation);
        }
    }

    public partial class FeudalTitleBehavior
    {
        internal bool DeliverHouseTitle(Clan source, Clan recipient, FeudalTitleRecord title)
        {
            if (title.DeJureHolderClanId != source.StringId && title.DeJureHolderClanId != recipient.StringId
                || title.DeFactoHolderClanId != source.StringId && title.DeFactoHolderClanId != recipient.StringId) return false;
            if (title.DeJureHolderClanId != recipient.StringId || title.DeFactoHolderClanId != recipient.StringId)
                LegalizeTitleInheritance(recipient, title, "household_grant");
            RemoveClaimsForClanToTitle(source, title);
            return title.DeJureHolderClanId == recipient.StringId && title.DeFactoHolderClanId == recipient.StringId;
        }

        internal void ReconcileHouseGrant()
        {
            if (ReconcileAllDeFactoParents("household grant") > 0) RebuildRuntimeIndexes();
        }
    }
}
