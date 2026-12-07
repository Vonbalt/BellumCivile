using System.Collections.Generic;
using System.Linq;
using BellumCivile.Patches;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.CampaignSystem.Settlements;

namespace BellumCivile.Behaviors
{
    public partial class FiefDeliberationBehavior
    {
        private Dictionary<string, RebelFiefAllocationRecord> _rebelFiefAllocations =
            new Dictionary<string, RebelFiefAllocationRecord>();

        private void SyncRebelFiefAllocations(IDataStore store)
        {
            store.SyncData("BC_RebelFiefAllocations", ref _rebelFiefAllocations);
            if (_rebelFiefAllocations == null)
                _rebelFiefAllocations = new Dictionary<string, RebelFiefAllocationRecord>();
        }

        private static FactionObject FindWartimeFiefFaction(Kingdom rebels)
        {
            if (rebels?.IsEliminated != false || !BellumKingdomVisibilityHelper.IsCivilWarShell(rebels)) return null;
            var faction = Campaign.Current?.GetCampaignBehavior<FactionManagerBehavior>()?.GetFactionByRebelKingdom(rebels);
            return faction != null && RebelFiefAllocationRecord.Supports(faction.Type) && faction.IsCivilWarActive()
                && !CivilWarConflictBehavior.IsRealmTransferPending(rebels)
                ? faction : null;
        }

        private RebelFiefAllocationRecord GetRebelFiefAllocation(Settlement holding) =>
            holding != null && _rebelFiefAllocations.TryGetValue(holding.StringId, out var entry) ? entry : null;

        private static bool IsRebelBallotHouse(Clan clan, Kingdom realm) =>
            clan?.Kingdom == realm && NobleClanEligibilityHelper.IsLiveNobleClan(clan);

        private bool CanVoteOnRebelFief(Kingdom realm, Settlement holding)
        {
            var entry = GetRebelFiefAllocation(holding);
            return entry != null && entry.Rebels == realm && !entry.Awarded
                && entry.Disposition == RebelFiefDisposition.Wartime && holding.OwnerClan == entry.Holder
                && holding.MapFaction == realm && FindWartimeFiefFaction(realm)?.ParentKingdom == entry.Crown;
        }

        private bool CanDeliberateOnFief(Kingdom realm, Settlement holding) =>
            CanDeliberateFiefs(realm) || CanVoteOnRebelFief(realm, holding);

        internal bool IsRebelConquestBallot(SettlementClaimantDecision decision)
        {
            var realm = decision?.Kingdom;
            return realm != null && decision.ClanToExclude == null && !decision.IsEnforced
                && IsRebelBallotHouse(decision.ProposerClan, realm) && CanVoteOnRebelFief(realm, decision.Settlement);
        }

        internal bool MayOpenRebelConquestBallot(SettlementClaimantDecision decision)
        {
            if (!IdeologyBehavior.IsModAddingDecision || !IsRebelConquestBallot(decision)
                || (!_pendingFiefDate.ContainsKey(PendingKey(decision.Kingdom, decision.Settlement))
                    && !HasOpenedAllocation(decision.Kingdom, decision.Settlement))) return false;
            GetRebelFiefAllocation(decision.Settlement).Ballot = decision;
            return true;
        }

        internal bool MayResolveRebelConquestBallot(SettlementClaimantDecision decision) =>
            IsRebelConquestBallot(decision) && GetRebelFiefAllocation(decision.Settlement).Ballot == decision;

        private void ForgetRebelConquestBallot(KingdomDecision decision)
        {
            if (!(decision is SettlementClaimantDecision claimant)) return;
            var entry = GetRebelFiefAllocation(claimant.Settlement);
            if (entry?.Ballot == claimant) entry.Ballot = null;
        }

        private bool ObserveRebelFiefOwnership(Settlement holding, bool openToClaim, Clan oldOwner,
            Clan newOwner, Hero capturer, ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail detail)
        {
            var entry = GetRebelFiefAllocation(holding);
            if (entry != null && entry.Holder == oldOwner && newOwner?.Kingdom == entry.Rebels
                && detail == ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.ByKingDecision
                && FiefVoteResolutionPatch.IsRebelConquestAward(holding))
            {
                entry.Holder = newOwner;
                return true; // Do not remove the decision while Bannerlord is applying its outcome.
            }

            bool siege = detail == ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.BySiege;
            if (entry != null && (siege || newOwner != oldOwner))
            {
                _rebelFiefAllocations.Remove(holding.StringId);
                ClearRebelFiefBallot(entry.Rebels, holding);
            }

            var rebels = newOwner?.Kingdom;
            if (!siege || !openToClaim || holding.Town == null || BellumTreatyTransferContext.IsTreatyTransfer
                || oldOwner?.Kingdom == null || rebels == null || oldOwner.Kingdom == rebels
                || FindWartimeFiefFaction(rebels)?.ParentKingdom != oldOwner.Kingdom)
                return false;

            _recentSiegeParticipantClanIdsBySettlement.TryGetValue(holding.StringId, out var participants);
            ClearFiefVoteStateForSettlement(holding, "new rebel conquest");
            if (participants != null) _recentSiegeParticipantClanIdsBySettlement[holding.StringId] = participants;
            var snapshot = Campaign.Current?.GetCampaignBehavior<WarScoreBehavior>()?
                .GetActiveWar(rebels, oldOwner.Kingdom)?.GetSnapshot(holding.StringId);
            // Prefer the verified pre-siege owner if an award or succession changed the opening record.
            var openingHolder = snapshot?.OwnerKingdomId == oldOwner.Kingdom.StringId
                ? oldOwner.Kingdom.Clans.FirstOrDefault(clan => clan.StringId == snapshot.OwnerClanId) : null;
            _rebelFiefAllocations[holding.StringId] = new RebelFiefAllocationRecord
            {
                Holding = holding, Rebels = rebels, Crown = oldOwner.Kingdom,
                PreviousHolder = oldOwner, Holder = newOwner, OpeningHolder = openingHolder
            };
            if (rebels.Clans.Count(clan => IsRebelBallotHouse(clan, rebels)) > 1)
            {
                holding.Town.IsOwnerUnassigned = true;
                QueueFiefVote(rebels, holding, newOwner, capturer, null,
                    "{=BC_RebelFiefVote_Announcement}The rebel houses will vote on who shall hold {SETTLEMENT_NAME} within {DAYS} days. The grant is subject to the outcome of the war.");
            }
            return true;
        }

        internal void RecordRebelFiefAward(Settlement holding, Kingdom realm, Clan winner)
        {
            var entry = GetRebelFiefAllocation(holding);
            if (entry == null || entry.Rebels != realm || entry.Disposition != RebelFiefDisposition.Wartime
                || entry.Awarded || holding.OwnerClan != winner || !IsRebelBallotHouse(winner, realm)) return;

            entry.Holder = winner;
            entry.Awarded = true;
            entry.Ballot = null;
            var titles = Campaign.Current?.GetCampaignBehavior<FeudalTitleBehavior>();
            if (titles != null && titles.TryGetBarony(holding, out var title) && titles.HasActiveClaim(winner, title))
                entry.ClaimAgainst = title.DeJureHolderClanId ?? string.Empty;
            BellumCivileLogger.Log($"Rebel conquest awarded; realm={realm.StringId}; fief={holding.StringId}; house={winner.StringId}.");
        }

        private void ClearRebelFiefBallot(Kingdom realm, Settlement holding)
        {
            if (realm == null || holding == null) return;
            ClearBribedVotesForSettlement(realm, holding);
            RemovePendingKey(PendingKey(realm, holding));
            foreach (var decision in realm.UnresolvedDecisions.OfType<SettlementClaimantDecision>()
                .Where(ballot => ballot.Settlement == holding).ToList())
                realm.RemoveDecision(decision);
        }

        internal void PrepareRebelFiefSettlement(Kingdom rebels, Kingdom destination, bool victory)
        {
            if (rebels == null || _rebelFiefAllocations.Count == 0) return;
            foreach (var entry in _rebelFiefAllocations.Values.Where(record => record.Rebels == rebels).ToList())
            {
                if (entry.Disposition != RebelFiefDisposition.Wartime) continue;
                entry.Disposition = victory ? RebelFiefDisposition.Keep : RebelFiefDisposition.Return;
                entry.Destination = destination;
                entry.Ballot = null;
                ClearRebelFiefBallot(rebels, entry.Holding);
                ResolveRebelFiefSettlement(entry);
            }
        }

        internal void CompleteRebelFiefVictory(Kingdom rebels, IReadOnlyCollection<Kingdom> destinations)
        {
            foreach (var entry in _rebelFiefAllocations.Values.Where(record => record.Rebels == rebels
                && record.Disposition == RebelFiefDisposition.Keep).ToList())
            {
                if (entry.Destination == null && destinations.Contains(entry.Holder?.Kingdom))
                    entry.Destination = entry.Holder.Kingdom;
                ResolveRebelFiefSettlement(entry);
            }
        }

        private void ReconcileRebelFiefSettlements()
        {
            if (_rebelFiefAllocations.Count == 0) return;
            foreach (var pair in _rebelFiefAllocations.ToList())
            {
                var entry = pair.Value;
                if (entry?.Holding?.Town == null || entry.Holder == null || entry.Rebels == null)
                {
                    _rebelFiefAllocations.Remove(pair.Key);
                    continue;
                }
                if (entry.Disposition != RebelFiefDisposition.Wartime)
                    ResolveRebelFiefSettlement(entry);
                else if (entry.Holding.OwnerClan != entry.Holder
                    || (entry.Rebels.IsEliminated && !CivilWarConflictBehavior.IsRealmTransferPending(entry.Rebels)))
                {
                    ClearRebelFiefBallot(entry.Rebels, entry.Holding);
                    _rebelFiefAllocations.Remove(pair.Key);
                }
            }
        }

        private void ResolveRebelFiefSettlement(RebelFiefAllocationRecord entry)
        {
            var holding = entry.Holding;
            var realm = entry.Destination;
            var holder = entry.Holder;
            if (holding.OwnerClan != holder || (holder.Kingdom != entry.Rebels && holder.Kingdom != realm))
            {
                _rebelFiefAllocations.Remove(holding.StringId);
                return;
            }
            if (realm == null && entry.Disposition == RebelFiefDisposition.Keep && !entry.Rebels.IsEliminated)
                return; // Independence destinations are only known after partition.
            if (realm?.IsEliminated != false)
            {
                _rebelFiefAllocations.Remove(holding.StringId);
                return;
            }
            if (holding.SiegeEvent != null || holding.Party?.MapEvent != null) return;
            var titles = Campaign.Current?.GetCampaignBehavior<FeudalTitleBehavior>();
            if (entry.Disposition == RebelFiefDisposition.Return)
            {
                if (titles == null) return;
                var original = entry.PreviousHolder;
                bool directReturn = IsRebelBallotHouse(original, realm);
                if (!directReturn && IsRebelBallotHouse(entry.OpeningHolder, realm) && entry.OpeningHolder != holder)
                {
                    original = entry.OpeningHolder;
                    directReturn = true;
                }
                if (!directReturn && titles.TryGetBarony(holding, out var title))
                {
                    original = realm.Clans.FirstOrDefault(clan => clan.StringId == title.DeJureHolderClanId
                        && clan != holder && IsRebelBallotHouse(clan, realm));
                    directReturn = original != null;
                }
                var recipient = directReturn ? original : realm.RulingClan;
                if (!IsRebelBallotHouse(recipient, realm)) return;
                if (recipient != holder && !titles.TransferChallengePossession(holder, recipient, holding)) return;
                holding.Town.IsOwnerUnassigned = false;
                if (!directReturn) QueuePostwarFiefAllocation(realm, holding);
                BellumCivileLogger.Log($"Rebel conquest returned; fief={holding.StringId}; house={recipient.StringId}; custody_only={!directReturn}.");
            }
            else
            {
                if (holder.Kingdom != realm) return; // The clan has not yet moved with its fief.
                if (entry.Awarded)
                {
                    if (entry.ClaimAgainst != null)
                    {
                        if (titles == null) return;
                        titles.RatifyRebelFiefClaim(holder, holding, entry.ClaimAgainst);
                    }
                }
                else QueuePostwarFiefAllocation(realm, holding);
            }
            _rebelFiefAllocations.Remove(holding.StringId);
        }

        internal bool IsPendingRebelFiefReturn(Settlement holding) =>
            GetRebelFiefAllocation(holding)?.Disposition == RebelFiefDisposition.Return;

        private void QueuePostwarFiefAllocation(Kingdom realm, Settlement holding)
        {
            if (!CanDeliberateFiefs(realm) || !IsRebelBallotHouse(realm.RulingClan, realm)
                || realm.Clans.Count(clan => IsRebelBallotHouse(clan, realm)) < 2)
            {
                holding.Town.IsOwnerUnassigned = false;
                return;
            }
            holding.Town.IsOwnerUnassigned = true;
            QueueFiefVote(realm, holding, realm.RulingClan, null, null);
        }
    }
}
