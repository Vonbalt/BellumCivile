using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    public partial class FeudalTitleBehavior
    {
        // One receipt per affected upper title and changed child, persisted through war and save/load.
        private Dictionary<string, string> _upperTitleFootingLosses = new Dictionary<string, string>();
        private readonly Queue<string> _upperTitleFootingOrder = new Queue<string>();

        internal static bool IsOrdinaryUpperRank(FeudalTitleRecord title)
            => title?.IsActive == true && title.TitleType > FeudalTitleType.Barony && title.TitleType < FeudalTitleType.Empire;

        private bool IsUpperTitleSuccessionProtected(FeudalTitleRecord title)
            => CrownAccessionBehavior.Instance?.IsRealmUnionTitleProtected(title.TitleId) == true
                || Campaign.Current?.GetCampaignBehavior<PartitionSuccessionBehavior>()
                    ?.IsCrownPromotionTitleProtected(title.TitleId) == true;

        internal TextObject GetVacantTitleAssumptionBlock(Clan clan, FeudalTitleRecord title)
        {
            if (_historicalRealmSovereignTitleByKingdomId.ContainsValue(title.TitleId) || IsSovereignTitle(title, clan.Kingdom))
                return new TextObject("{=BC_Hierarchy_AssumeCrownBlocked}a sovereign title cannot be assumed without a claim");
            var realm = clan.Kingdom;
            var crown = IsValidPermanentKingdom(realm)
                ? GetRealmSovereignTitle(realm, FeudalHierarchyMode.DeFacto) ?? GetKingdomPoliticalTitle(realm) : null;
            if (crown != null && title.TitleType >= crown.TitleType)
                return new TextObject("{=BC_Hierarchy_AssumeSovereignRankBlocked}assuming this title would equal or outrank your realm's crown");
            if (IsUpperTitleSuccessionProtected(title) || IsFeudTarget(title))
                return new TextObject("{=BC_Hierarchy_AssumeDisputedBlocked}the title is still subject to an unresolved settlement or feud");
            return null;
        }

        internal FeudalTitleRecord FindTribunalUpperTitle(Kingdom realm, Clan defeated)
        {
            if (realm == null || defeated == null || defeated == realm.RulingClan)
                return null;

            return GetTitlesHeldByClan(defeated).Concat(GetTitlesHeldByClan(defeated, deJure: false))
                .Distinct()
                .Where(title => IsOrdinaryUpperRank(title) && IsTitleWithinOriginRealm(title, realm)
                    && !IsSovereignTitle(title, defeated.Kingdom) && !IsUpperTitleSuccessionProtected(title))
                .OrderByDescending(title => title.TitleType)
                .ThenByDescending(title => title.DeJureHolderClanId == defeated.StringId)
                .ThenBy(title => title.TitleId, StringComparer.Ordinal)
                .FirstOrDefault();
        }

        internal bool TryConfiscateTribunalUpperTitle(Kingdom realm, Clan defeated, out FeudalTitleRecord title)
        {
            title = null;
            Clan crown = realm?.RulingClan;
            if (crown == null || crown.IsEliminated || crown.Leader?.IsAlive != true)
                return false;

            title = FindTribunalUpperTitle(realm, defeated);
            if (title == null)
                return false;

            string oldLegal = title.DeJureHolderClanId;
            string oldActual = title.DeFactoHolderClanId;
            if (oldActual == defeated.StringId)
                RecordUpperTitleFootingLoss(title, oldActual, null, null);
            if (oldLegal == defeated.StringId)
                title.SetDeJureHolder(crown.StringId);
            if (oldActual == defeated.StringId)
                title.SetDeFactoHolder(crown.StringId);
            title.SetTribunalCustodian(crown.StringId);
            title.MarkSynced(CurrentDay);
            if (oldLegal == defeated.StringId)
                RegisterFormerUpperTitleHolderClaim(title, defeated, crown.Leader, "title_confiscated_tribunal");
            RemoveRedundantClaimsForHolder(crown, title);

            RebuildRuntimeIndexes();
            if (ReconcileAllDeFactoParents("tribunal title confiscation") > 0)
                RebuildRuntimeIndexes();
            QueueServiceReviewForTitleAndChildren(title, "tribunal title confiscation");
            TitleAcquisitionBehavior.Acquired(crown, title, oldLegal, oldActual);
            BellumCivileLogger.Log($"Tribunal confiscated upper title; title={title.TitleId}; defeated={defeated.StringId}; custodian={crown.StringId}; de_jure={oldLegal}->{title.DeJureHolderClanId}; de_facto={oldActual}->{title.DeFactoHolderClanId}.");
            return true;
        }

        internal bool CanReceiveTribunalUpperTitle(Clan candidate, FeudalTitleRecord title)
            => HasActiveClaim(candidate, title) && RecipientHoldsImmediateChildTitle(candidate, title)
                && HasUpperTitleFooting(title, candidate.StringId);

        internal bool CanReceiveTribunalReward(Clan crown, Clan candidate, FeudalTitleRecord title, TitleGrantHoldings holdings, bool byPossession)
            => byPossession
                ? holdings.CanRecognize(crown, candidate) && HasUpperTitleFooting(title, candidate.StringId)
                : CanReceiveTribunalUpperTitle(candidate, title);

        // The sentence determines what is forfeited, not what the victor must give away.
        // Only descend the legal branch; an unrelated Crown holding is never a substitute.
        internal IEnumerable<FeudalTitleRecord> TribunalRewardTitles(Kingdom realm, FeudalTitleRecord source)
        {
            var crown = realm?.RulingClan;
            if (crown == null || !IsOrdinaryUpperRank(source) || !source.IsInTribunalCustody(crown.StringId)) yield break;
            var sovereign = GetRealmSovereignTitle(realm, FeudalHierarchyMode.DeFacto) ?? GetKingdomPoliticalTitle(realm);
            var disputed = GetProtectedFeudTitles();
            foreach (var title in Branch(source))
            {
                if (title.IsDeliberatelyDissolved || sovereign != null && title.TitleType >= sovereign.TitleType
                    || IsSovereignTitle(title, realm) || IsUpperTitleSuccessionProtected(title) || disputed.Contains(title.TitleId)) continue;
                if (title != source && (title.DeJureHolderClanId != crown.StringId || title.DeFactoHolderClanId != crown.StringId
                    || title.IsInTribunalCustody(crown.StringId) || !IsTitleWithinOriginRealm(title, realm))) continue;
                yield return title;
            }

            IEnumerable<FeudalTitleRecord> Branch(FeudalTitleRecord root)
            {
                yield return root;
                if (root.TitleType <= FeudalTitleType.County) yield break;
                foreach (var child in GetChildTitles(root, FeudalHierarchyMode.DeJure))
                    if (IsOrdinaryUpperRank(child) && child.TitleType < root.TitleType)
                        foreach (var descendant in Branch(child)) yield return descendant;
            }
        }

        private void RegisterFormerUpperTitleHolderClaim(FeudalTitleRecord title, Clan former, Hero source, string reason)
        {
            if (former?.IsEliminated == false && former.Leader?.IsAlive == true)
                RegisterClaim(former, title, FeudalClaimStrength.Strong, reason, source, former,
                    carrierHero: former.Leader, generationDepth: 1);
        }

        private void RecordUpperTitleFootingLoss(FeudalTitleRecord child, string oldOwnerId, Kingdom warFrom, Kingdom warTo)
        {
            if (child == null || string.IsNullOrEmpty(oldOwnerId))
                return;

            var seen = new HashSet<string>();
            foreach (var mode in new[] { FeudalHierarchyMode.DeJure, FeudalHierarchyMode.DeFacto })
            {
                var chain = new HashSet<string>();
                for (var upper = GetParentTitle(child, mode); IsOrdinaryUpperRank(upper) && chain.Add(upper.TitleId);
                    upper = GetParentTitle(upper, mode))
                {
                    string holderId = GetUndisputedUpperHolder(upper);
                    if (!seen.Add(upper.TitleId) || string.IsNullOrEmpty(holderId) || upper.IsInTribunalCustody(holderId)
                        || (holderId != oldOwnerId && !HasIndependentUpperTitleAuthority(child, holderId, upper)))
                        continue;

                    string key = upper.TitleId + "|" + child.TitleId + "|" + warFrom?.StringId + "|" + warTo?.StringId;
                    if (!_upperTitleFootingLosses.ContainsKey(key))
                        _upperTitleFootingOrder.Enqueue(key);
                    _upperTitleFootingLosses[key] = holderId;
                }
            }
        }

        private static string GetUndisputedUpperHolder(FeudalTitleRecord title)
        {
            string legal = title.DeJureHolderClanId;
            string actual = title.DeFactoHolderClanId;
            if (!string.IsNullOrEmpty(legal) && !string.IsNullOrEmpty(actual) && legal != actual)
                return null;
            return string.IsNullOrEmpty(legal) ? actual : legal;
        }

        internal bool IsCrownProtectedForGrant(FeudalTitleRecord title) =>
            IsUpperTitleSuccessionProtected(title) || title.IsInTribunalCustody(Clan.PlayerClan.StringId);

        internal bool IsGrantBelowRetainedTitle(FeudalTitleRecord title, Clan source, HashSet<string> outgoing)
        {
            for (var parent = GetParentTitle(title, FeudalHierarchyMode.DeFacto);
                parent?.IsActive == true && parent.TitleType > title.TitleType;
                parent = GetParentTitle(title, FeudalHierarchyMode.DeFacto))
            {
                if (parent.DeFactoHolderClanId == source.StringId && !outgoing.Contains(parent.TitleId)) return true;
                title = parent;
            }
            return false;
        }

        internal bool WouldLoseGrantFooting(Clan source, IEnumerable<FeudalTitleRecord> grant)
        {
            var outgoing = new HashSet<string>(grant.Where(t => t.DeFactoHolderClanId == source.StringId)
                .Select(t => t.TitleId));
            if (outgoing.Count == 0) return false;
            foreach (var title in GetTitlesHeldByClan(source, false))
            {
                if (!IsOrdinaryUpperRank(title) || outgoing.Contains(title.TitleId)
                    || IsSovereignTitle(title, source.Kingdom) || GetChildTitles(title).Count == 0) continue;
                var children = GetDescendantBaronyTitles(title, FeudalHierarchyMode.DeJure)
                    .Concat(GetDescendantBaronyTitles(title, FeudalHierarchyMode.DeFacto));
                if (children.Any(b => HasIndependentUpperTitleAuthority(b, source.StringId, title))
                    && !children.Any(b => HasIndependentUpperTitleAuthority(b, source.StringId, title, outgoing)))
                    return true;
            }
            return false;
        }

        private bool HasIndependentUpperTitleAuthority(FeudalTitleRecord child, string holderId, FeudalTitleRecord upper,
            HashSet<string> outgoing = null)
        {
            // Do not count authority that exists only because the house holds the title being tested.
            var seen = new HashSet<string>();
            for (var current = child; current?.IsActive == true && current.TitleType < upper.TitleType && seen.Add(current.TitleId);
                current = GetParentTitle(current, FeudalHierarchyMode.DeFacto))
            {
                if (current.DeFactoHolderClanId == holderId && outgoing?.Contains(current.TitleId) != true)
                    return true;
            }
            return false;
        }

        private bool HasUpperTitleFooting(FeudalTitleRecord title, string holderId)
            => GetDescendantBaronyTitles(title, FeudalHierarchyMode.DeJure)
                .Concat(GetDescendantBaronyTitles(title, FeudalHierarchyMode.DeFacto))
                .Any(barony => HasIndependentUpperTitleAuthority(barony, holderId, title));

        private bool IsUpperTitleFootingTransferPending(string[] receipt)
        {
            if (receipt.Length != 4)
                return false;
            FeudalTitleRecord child = GetTitle(receipt[1]);
            if (child == null)
                return false;
            if (IsUpperTitleSuccessionProtected(child))
                return true;

            Kingdom from = ResolveKingdomReference(receipt[2]);
            Kingdom to = ResolveKingdomReference(receipt[3]);
            if (from != null && to != null && from != to && !from.IsEliminated && !to.IsEliminated
                && (from.IsAtWarWith(to) || Campaign.Current?.GetCampaignBehavior<WarScoreBehavior>()?.GetActiveWar(from, to) != null))
                return true;

            if (child.TitleType != FeudalTitleType.Barony)
                return false;
            Settlement settlement = ResolveSettlement(child.CapitalSettlementId);
            Kingdom realm = settlement?.OwnerClan?.Kingdom;
            return realm != null && (IsTemporaryRebelKingdom(realm)
                || settlement.Town?.IsOwnerUnassigned == true
                || IsAllocationCustodian(child.TitleId, settlement.OwnerClan.StringId)
                || Campaign.Current?.GetCampaignBehavior<FiefDeliberationBehavior>()?.HasPendingFiefVoteForSettlement(realm, settlement) == true);
        }

        private void ProcessUpperTitleFootingLosses()
        {
            // Wait through a quiet pass so a county and any duchy it supported can be announced together.
            _playerTitleVacanciesReady = _playerTitleVacancies.Count != 0;
            if (_upperTitleFootingLosses.Count == 0)
                return;
            if (_upperTitleFootingOrder.Count == 0)
                foreach (string key in _upperTitleFootingLosses.Keys)
                    _upperTitleFootingOrder.Enqueue(key);

            int budget = Math.Min(8, _upperTitleFootingOrder.Count);
            while (budget-- > 0)
            {
                string key = _upperTitleFootingOrder.Dequeue();
                if (!_upperTitleFootingLosses.TryGetValue(key, out string holderId))
                    continue;
                string[] receipt = key.Split('|');
                FeudalTitleRecord title = receipt.Length == 4 ? GetTitle(receipt[0]) : null;
                if (!IsOrdinaryUpperRank(title) || GetUndisputedUpperHolder(title) != holderId
                    || title.IsInTribunalCustody(holderId))
                {
                    _upperTitleFootingLosses.Remove(key);
                    continue;
                }

                Clan holder = ResolveClan(holderId);
                if (holder?.IsEliminated != false)
                {
                    _upperTitleFootingLosses.Remove(key);
                    continue;
                }

                if (IsUpperTitleSuccessionProtected(title)
                    || Campaign.Current?.GetCampaignBehavior<PartitionSuccessionBehavior>()?.HasPendingUpperTitleSettlement(holder) == true
                    || IsUpperTitleFootingTransferPending(receipt))
                {
                    _upperTitleFootingOrder.Enqueue(key);
                    continue;
                }

                if (HasUpperTitleFooting(title, holderId) || GetChildTitles(title).Count == 0
                    || IsSovereignTitle(title, holder.Kingdom))
                {
                    _upperTitleFootingLosses.Remove(key);
                    continue;
                }

                // Other fiefs below the same title may still be under occupation or awaiting votes.
                if (HasOtherPendingUpperTitleTransfer(title.TitleId, holderId, key))
                {
                    _upperTitleFootingOrder.Enqueue(key);
                    continue;
                }

                _upperTitleFootingLosses.Remove(key);
                bool wasLegalHolder = title.DeJureHolderClanId == holderId;
                if (title.DeFactoHolderClanId == holderId)
                    RecordUpperTitleFootingLoss(title, holderId, null, null);
                title.SetDeJureHolder(string.Empty);
                title.SetDeFactoHolder(string.Empty);
                title.MarkSynced(CurrentDay);
                if (wasLegalHolder)
                    RegisterFormerUpperTitleHolderClaim(title, holder, holder.Leader, "title_lost_footing");
                RebuildRuntimeIndexes();
                QueueServiceReviewForTitleAndChildren(title, "upper title vacated after loss of footing");
                QueueTitleVacancyNotice(holder, title, wasLegalHolder);
                BellumCivileLogger.Log($"Upper title vacated after permanent loss of land; title={title.TitleId}; former_holder={holderId}; trigger={receipt[1]}.");
            }

            if (_playerTitleVacanciesReady && HasQueuedPlayerTitleVacancyCascade())
                _playerTitleVacanciesReady = false;
        }

        private bool HasOtherPendingUpperTitleTransfer(string titleId, string holderId, string currentKey)
            => _upperTitleFootingLosses.Any(entry => entry.Key != currentKey && entry.Value == holderId
                && entry.Key.StartsWith(titleId + "|", StringComparison.Ordinal)
                && IsUpperTitleFootingTransferPending(entry.Key.Split('|')));
    }
}
