using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using BellumCivile.Behaviors;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement.Decisions.ItemTypes;

namespace BellumCivile
{
    internal sealed class CrownFiefDecree
    {
        // Only the off-ballot outcome created by a confirmed player decree carries this price.
        // An ordinary election won by the ruling house must never pay it.
        private static readonly ConditionalWeakTable<DecisionOutcome, CrownFiefDecree> Confirmed =
            new ConditionalWeakTable<DecisionOutcome, CrownFiefDecree>();

        internal readonly SettlementClaimantDecision Decision;
        internal readonly int Cost;
        internal readonly Clan LeadingHouse;
        private readonly HashSet<Clan> _opponents = new HashSet<Clan>();
        private bool _issued;

        private CrownFiefDecree(SettlementClaimantDecision decision, IEnumerable<DecisionOutcome> outcomes)
        {
            Decision = decision;
            int spent = 0;
            float best = 0;
            bool single = !decision.DetermineSupporters().Skip(1).Any();
            foreach (var outcome in outcomes.OfType<SettlementClaimantDecision.ClanAsDecisionOutcome>())
            {
                if (outcome.TotalSupportPoints > best)
                {
                    best = outcome.TotalSupportPoints;
                    LeadingHouse = outcome.Clan;
                }
                else if (outcome.TotalSupportPoints == best) LeadingHouse = null;

                foreach (var vote in outcome.SupporterList)
                {
                    if (vote.Clan == null || vote.Clan == Clan.PlayerClan
                        || vote.SupportWeight < Supporter.SupportWeights.SlightlyFavor || !_opponents.Add(vote.Clan)) continue;
                    if (!single) spent += decision.GetInfluenceCost(outcome, vote.Clan, vote.SupportWeight);
                }
            }
            Cost = Math.Max(100, spent + 1);
        }

        internal static CrownFiefDecree Review(DecisionItemBaseVM vm)
        {
            var election = vm?.KingdomDecisionMaker;
            if (election == null || !vm.IsActive || vm.IsKingsDecisionOver || election.IsCancelled
                || !(vm.DecisionOptionsList?.FirstOrDefault()?.Decision is SettlementClaimantDecision decision)
                || !election.IsPlayerChooser) return null;
            Clan player = Clan.PlayerClan;
            Kingdom realm = player?.Kingdom;
            if (realm == null || realm.IsEliminated || realm.RulingClan != player || player.Leader != Hero.MainHero
                || decision.Kingdom != realm || decision.Settlement?.MapFaction != realm || decision.ClanToExclude == player
                || (decision.ClanToExclude != null && decision.ClanToExclude == decision.ProposerClan)
                || !realm.UnresolvedDecisions.Contains(decision) || BellumKingdomVisibilityHelper.IsTemporaryBellumKingdom(realm)
                || CourtAgendaBehavior.Current?.IsGrantElection(decision) == true
                || election.PossibleOutcomes.Count == 0
                || election.PossibleOutcomes.OfType<SettlementClaimantDecision.ClanAsDecisionOutcome>().Any(o => o.Clan == player))
                return null;
            return new CrownFiefDecree(decision, election.PossibleOutcomes);
        }

        internal void Confirm(DecisionItemBaseVM vm)
        {
            var live = Review(vm);
            if (_issued || live == null || live.Decision != Decision || live.Cost != Cost || Clan.PlayerClan.Influence < Cost
                || live.LeadingHouse != LeadingHouse || !live._opponents.SetEquals(_opponents)) return;

            _issued = true;
            var outcome = new SettlementClaimantDecision.ClanAsDecisionOutcome(Clan.PlayerClan);
            outcome.SetSponsor(Clan.PlayerClan);
            Confirmed.Add(outcome, this);
            try
            {
                // The ruler chooses a result, not a fourth candidate for the houses to vote on.
                vm.KingdomDecisionMaker.OnPlayerSupport(outcome, Supporter.SupportWeights.Choose);
                vm.CanEndDecision = true;
                vm.ExecuteFinalSelection();
            }
            finally { Confirmed.Remove(outcome); }
        }

        internal static CrownFiefDecree For(KingdomDecision decision, DecisionOutcome outcome) =>
            outcome != null && Confirmed.TryGetValue(outcome, out var decree) && decree.Decision == decision ? decree : null;

        internal void RecordOpposition(Hero ruler)
        {
            void Grievance(Clan house, string source)
            {
                if (house?.Leader?.IsAlive == true && house.Kingdom == ruler.Clan.Kingdom && house != ruler.Clan)
                    RelationMemoryService.ApplyChange(house.Leader, ruler, -5, false, source, 10f,
                        RelationMemoryScope.House, Decision.Settlement.Name.ToString());
            }
            foreach (var house in _opponents) Grievance(house, RelationMemorySources.FiefVoteOverruled);
            Grievance(LeadingHouse, RelationMemorySources.FiefWithheldByCrown);
        }
    }
}
