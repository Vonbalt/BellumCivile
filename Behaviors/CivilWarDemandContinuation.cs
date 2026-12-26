using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;

namespace BellumCivile.Behaviors
{
    public partial class CivilWarResolutionBehavior
    {
        // The claimant cannot inherit through a union with a temporary rebel kingdom.
        // Return the houses first; the accession journal alone installs the lawful ruler.
        internal bool TryReuniteInheritingClaimant(CrownAccessionRecord accession)
        {
            var heir = accession.Heir;
            var house = heir?.Clan;
            var realm = accession.Realm;
            if (realm == null || house == null || house.Leader != heir || !CrownAccessionBehavior.RequiresRealmUnion(house, realm)
                || accession.Predecessor?.IsDead != true || accession.IsAbdication || accession.RegentReplacement
                || accession.ElectiveElection || accession.DepositionElection || accession.MandateExpiry || accession.Emergency
                || SuccessionRealmRules.Classify(accession.HouseLaw) != RealmSuccessionSystem.Hereditary) return true;

            var shell = house.Kingdom;
            var faction = Campaign.Current.GetCampaignBehavior<FactionManagerBehavior>()?.GetFactionByRebelKingdom(shell);
            if (faction?.Type != FactionType.InstallRuler || faction.ParentKingdom != realm
                || faction.Leader != house || !faction.IsTrackedRebelKingdom(shell)) return true;

            if (realm.RulingClan != accession.PreviousHouse || accession.TitleTransferred) return false;
            var challenge = SuccessionChallengeBehavior.Instance?.GetWarRecord(faction);
            if (challenge != null && (challenge.Challenger != heir || challenge.Phase != SuccessionChallengePhase.ActiveWar
                || challenge.WarOutcome != SuccessionChallengeOutcome.None
                || challenge.WarShell != null && challenge.WarShell != shell)) return false;
            if (faction.IsChallengeStartupPending || CivilWarConflictBehavior.IsFactionTransferPending(faction)
                || _pendingMercenarySettlements.Any(r => r.Faction == faction)
                || !faction.TryValidateActiveRebellion(out var active, out _) || active != shell) return false;

            ResolveWhitePeace(faction, shell, demandSatisfied: true);
            return house.Kingdom == realm && (challenge == null || challenge.ResolutionReturned);
        }

        internal void ReconcileSatisfiedCivilWarDemands(IEnumerable<FactionObject> factions)
        {
            foreach (var faction in factions.Where(f => !f.IsIdeology && f.HasTrackedRebelKingdom).ToList())
                if (!ReconcileCrownTitleClaim(faction))
                    TrySettleSatisfiedCivilWarDemand(faction);
        }

        private bool TrySettleSatisfiedCivilWarDemand(FactionObject faction)
        {
            if (CivilWarConflictBehavior.IsFactionTransferPending(faction)) return false;
            var realm = faction?.ParentKingdom;
            if (realm?.IsEliminated != false || faction.IsChallengeStartupPending
                || CrownAccessionBehavior.Instance?.IsPending(realm) == true
                || _pendingSuccessionCandidates.ContainsKey(realm.StringId)
                || realm.UnresolvedDecisions.Any(d => d is TaleWorlds.CampaignSystem.Election.KingSelectionKingdomDecision)) return false;
            var legalRuler = RegencyBehavior.Instance?.GetLegalClanHead(realm.RulingClan) ?? realm.Leader;
            if (legalRuler?.IsAlive != true) return false;
            var titles = Campaign.Current.GetCampaignBehavior<FeudalTitleBehavior>();
            var crown = titles?.GetRealmSovereignTitle(realm);
            if (crown == null || crown.DeJureHolderClanId != realm.RulingClan.StringId
                || crown.DeFactoHolderClanId != realm.RulingClan.StringId) return false;
            bool satisfied = CivilWarContinuationRules.DemandSatisfied(faction.Type,
                faction.AbdicationMonarch != null && legalRuler != faction.AbdicationMonarch,
                faction.Leader == realm.RulingClan);
            if (!satisfied) return false;
            var rebel = faction.GetTrackedRebelKingdomIncludingEliminated();
            if (rebel == null || rebel == realm || rebel.IsEliminated) return false;
            // This settles only this coalition, with no tribunal or victory over another side.
            ResolveWhitePeace(faction, rebel, demandSatisfied: true);
            return true;
        }
    }
}
