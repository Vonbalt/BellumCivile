using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;

namespace BellumCivile.Behaviors
{
    internal enum MarriageInterest { Unacceptable, Low, Medium, High }

    internal static class DirectMarriageNegotiation
    {
        private const double NegotiationMargin = 0.25d;

        internal static MarriageInterest Interest(float score, int threshold)
        {
            if (float.IsNaN(score) || float.IsInfinity(score) || score < threshold * (1d - NegotiationMargin))
                return MarriageInterest.Unacceptable;
            if (score < threshold) return MarriageInterest.Low;
            return score < threshold * 1.25f ? MarriageInterest.Medium : MarriageInterest.High;
        }

        internal static int AdjustDowry(int baseDowry, float score, int threshold, bool playerReceives)
        {
            double reluctance = Math.Max(0d, Math.Min(1d, (threshold - score) / (threshold * NegotiationMargin)));
            double multiplier = playerReceives ? 1d + reluctance : 1d - reluctance * .5d;
            return (int)Math.Min(int.MaxValue, Math.Round(baseDowry * multiplier, MidpointRounding.AwayFromZero));
        }
    }

    internal static partial class BellumMarriageStrategyHelper
    {
        internal static float DirectProposalScore(Hero npc, Hero offered, Clan destination, bool betrothal)
        {
            var context = new EvaluationContext(Campaign.Current.GetCampaignBehavior<FactionManagerBehavior>(),
                true, new HashSet<Clan>());
            context.Realms[npc.Clan] = MarriagePoliticalRealm(npc.Clan);
            context.Realms[offered.Clan] = MarriagePoliticalRealm(offered.Clan);
            if (betrothal)
            {
                var health = context.Health(npc.Clan);
                bool family = HouseholdMembership.IsFamily(npc);
                return BetrothalBehavior.ProposalScore(context.Households, npc, offered, destination, BetrothalBehavior.BetrothalDelay(npc, offered),
                    family ? health.Risk : health.ManpowerRisk,
                    MarriageParticipantPolicy.IsDynasticPair(npc, offered) ? context.PoliticalValue(npc.Clan, offered.Clan) : 0f,
                    context.Realms);
            }

            // Score the agreed destination from the other house's perspective.
            var outcome = new MarriageOutcome(npc, offered, destination, context.CrownHeirs.Contains(npc), context.CrownHeirs.Contains(offered))
            {
                Separate = context.Households.Separate(npc, offered),
                FirstParentalEstateProspects = context.ParentalEstateProspects(npc),
                SecondParentalEstateProspects = context.ParentalEstateProspects(offered)
            };
            return EvaluateHouse(npc, offered, outcome, context, new List<string>());
        }
    }
}
