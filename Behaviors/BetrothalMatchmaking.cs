using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;

namespace BellumCivile.Behaviors
{
    internal sealed partial class BetrothalBehavior
    {
        internal static int MinimumAgeForMatch(Clan first, Clan second)
        {
            Clan player = Clan.PlayerClan;
            return player != null && (first == player || second == player) ? 0
                : BellumCivileOptions.ClampNpcBetrothalAge(BellumCivileOptions.NpcBetrothalMinimumAge, Adulthood);
        }

        internal static bool MeetsMinimumAge(Hero hero, int minimumAge) =>
            hero != null && (minimumAge == 0 || hero.Age >= minimumAge);

        internal static double BetrothalDelay(Hero first, Hero second) =>
            Math.Max(0d, Adulthood - Math.Min(first.Age, second.Age));

        internal static float ProposalScore(MarriageHouseholdPolicy policy, Hero member, Hero counterpart, Clan destination,
            double delay, float risk, float politics, Dictionary<Clan, Kingdom> realms) =>
            BetrothalScore(member, counterpart, destination, delay, risk, politics, realms)
            - (policy.Separate(member, counterpart) ? policy.AuthorityCost(member, counterpart, destination) : 0);

        internal static float BetrothalScore(Hero member, Hero counterpart, Clan destination, double delay,
            float risk, float politics, Dictionary<Clan, Kingdom> realms)
        {
            var house = member.Clan;
            var other = counterpart.Clan;
            var realm = realms[house];
            var target = realms[other];
            var standing = MarriageStandingRules.Assess(other, target, realm);
            bool dynastic = MarriageParticipantPolicy.IsDynasticPair(member, counterpart);
            float score = 68f + house.GetRelationWithClan(other) * .35f;
            if (dynastic)
            {
                score += politics;
                if (standing != MarriageStanding.Sworn || MarriageStandingRules.Unsworn(house, realm))
                    score += 15 - standing.Reluctance();
                else if (realm == target) score += 15;
                score -= MarriageHealthRules.RankGap(house.Tier, other.Tier) * MarriageHealthRules.PreferenceScale(risk);
                score += Math.Min(15, Math.Max(0, other.Tier - house.Tier) * 5);
            }
            else
            {
                var home = destination == other ? standing : MarriageStandingRules.Assess(house, realm, target);
                score += home.Provision(realm != null && realm == target);
            }
            if (member.Culture == counterpart.Culture) score += 6;
            score += BellumMarriageStrategyHelper.MarriageFaithPreference(member, counterpart);
            if (member.IsChild && counterpart.IsChild) score += 12;
            else score -= 10;
            if (destination == house) score += 20 * risk;
            return score - BetrothalRules.DelayCost(delay);
        }

        internal static bool AcceptsAdultWait(Clan house, float risk, float politics) => risk >= .55f || politics >= 20f
            || house.Leader?.GetTraitLevel(DefaultTraits.Generosity) < 0;
    }

    internal static partial class BellumMarriageStrategyHelper
    {
        internal sealed class BetrothalMatch
        {
            internal TaleWorlds.CampaignSystem.Settlements.Settlement Estate;
            internal Hero First, Second;
            internal Clan OtherHouse;
            internal Clan Destination;
            internal float Score;
            internal float Rank;
            internal MatrilinealJustification MatrilinealReason;
            internal bool BothMinors;
        }

        internal static List<BetrothalMatch> FindPlayerBetrothalTestOffers(FactionManagerBehavior factions,
            bool? matrilineal, Hero playerMember, out string diagnostics)
        {
            // Betrothals use the family roster, not the adult marriage candidate index.
            var context = new EvaluationContext(factions, true, new HashSet<Clan>());
            context.Realms[Clan.PlayerClan] = MarriagePoliticalRealm(Clan.PlayerClan);
            var policy = new MarriageHouseholdPolicy();
            policy.UseCrownHeirs(context.CrownHeirs);
            var matches = new List<BetrothalMatch>();
            var players = HouseholdMembership.Members(Clan.PlayerClan).Where(hero =>
                (playerMember == null || hero == playerMember) && BetrothalBehavior.Potential(hero)).ToList();
            int legalPairs = 0;
            float best = float.NegativeInfinity;
            int threshold = BellumCivileOptions.MarriageAcceptanceThreshold;
            if (players.Count != 0)
            {
                foreach (Clan house in Clan.All)
                {
                    if (!IsStrategicMarriageClanAllowed(house, allowPlayerClan: false)
                        || GetCandidateHouseRejectionReason(house, Clan.PlayerClan, factions, true) != BellumMarriageRejectionReason.None) continue;
                    context.Realms[house] = MarriagePoliticalRealm(house);
                    foreach (Hero other in HouseholdMembership.Members(house).Where(BetrothalBehavior.Potential))
                    foreach (Hero player in players)
                    {
                        var match = EvaluateBetrothal(other, player, policy, context, matrilineal);
                        if (match == null) continue;
                        legalPairs++;
                        best = Math.Max(best, match.Score);
                        if (match.Score >= threshold) matches.Add(match);
                    }
                }
            }

            diagnostics = $"Eligible player family members: {players.Count}; legal pairs: {legalPairs}; "
                + $"best NPC score: {(legalPairs == 0 ? "none" : best.ToString("0.#"))}; required: {threshold}";
            return matches;
        }

        private static BetrothalMatch EvaluateBetrothal(Hero first, Hero second, MarriageHouseholdPolicy policy,
            EvaluationContext context, bool? matrilineal, bool routine = false,
            Clan requiredDestination = null, BellumMarriageEvaluationStats stats = null)
        {
            if (!BetrothalBehavior.CompatiblePair(first, second)) return null;
            Clan house = first.Clan, other = second.Clan;
            double delay = BetrothalBehavior.BetrothalDelay(first, second);
            bool minors = first.IsChild && second.IsChild;
            bool playerResponds = other == Clan.PlayerClan;
            float firstRisk = context.Health(house).Risk, secondRisk = playerResponds ? 0 : context.Health(other).Risk;
            float firstPolitics = context.PoliticalValue(house, other), secondPolitics = playerResponds ? 0 : context.PoliticalValue(other, house);
            if (!minors && (delay > 3d || !first.IsChild && !BetrothalBehavior.AcceptsAdultWait(house, firstRisk, firstPolitics)
                || !second.IsChild && !playerResponds && !BetrothalBehavior.AcceptsAdultWait(other, secondRisk, secondPolitics))) return null;
            Clan maternalHouse = first.IsFemale ? house : other;
            Clan paternalHouse = maternalHouse == house ? other : house;
            float threshold = BellumCivileOptions.MarriageAcceptanceThreshold;
            BetrothalMatch best = null;
            for (int i = 0; i < 2; i++)
            {
                Clan possible = routine ? (i == 0 ? paternalHouse : maternalHouse) : (i == 0 ? house : other);
                var reason = MatrilinealJustification.None;
                if (matrilineal.HasValue && matrilineal.Value != (possible == maternalHouse)
                    || requiredDestination != null && requiredDestination != possible
                    || (routine ? !context.RoutineHouseholdAllowed(first, second, possible, out reason)
                        : !BetrothalBehavior.CanSetDestination(first, second, possible, policy))) continue;
                int dowry = context.DowryFor(possible == house ? second : first, possible == house ? first : second);
                int deposit = MarriagePayments.Deposit(dowry);
                bool canPay = MarriagePayments.CanPay(possible, deposit)
                    && (deposit == 0 || MarriagePayments.Wallet(possible == house ? other : house) != null);
                if (!canPay && context.FundingDiagnostics == null) continue;
                float firstScore = BetrothalBehavior.ProposalScore(context.Households, first, second, possible, delay, firstRisk, firstPolitics, context.Realms);
                float secondScore = playerResponds ? firstScore
                    : BetrothalBehavior.ProposalScore(context.Households, second, first, possible, delay, secondRisk, secondPolitics, context.Realms);
                float score = Math.Min(firstScore, secondScore);
                if (!canPay)
                {
                    context.FundingDiagnostics.ConsiderFundingBlock(first, second, possible, possible == house ? other : house,
                        score, dowry, deposit, deposit: true);
                    continue;
                }
                TaleWorlds.CampaignSystem.Settlements.Settlement estate = null;
                float rank = score;
                if (routine)
                {
                    if (stats != null) stats.BetrothalLegalPairs++;
                    if (!playerResponds && score < threshold)
                    {
                        estate = context.Sweeten(first, second, possible, context.Households.Separate(first, second),
                            possible == house ? firstScore : secondScore, possible == house ? secondScore : firstScore,
                            threshold, dowry, out int bonus);
                        if (estate != null) rank = score = Math.Min(firstScore + (possible == house ? 0 : bonus),
                            secondScore + (possible == house ? bonus : 0));
                    }
                    if (score < threshold) continue;
                    if (playerResponds)
                    {
                        float playerScore = BetrothalBehavior.ProposalScore(context.Households, second, first, possible, delay,
                            context.Health(other).Risk, context.PoliticalValue(other, house), context.Realms);
                        if (!context.TryRankPlayerOffer(second, first, possible, playerScore, firstScore, threshold,
                            (first.IsFemale ? first : second).Age <= 45f, out rank))
                        {
                            estate = context.Sweeten(first, second, possible, context.Households.Separate(first, second),
                                firstScore, playerScore, threshold, dowry, out int bonus);
                            if (estate == null || !context.TryRankPlayerOffer(second, first, possible, playerScore + bonus,
                                firstScore, threshold, (first.IsFemale ? first : second).Age <= 45f, out rank))
                            {
                                if (stats != null) stats.PlayerOffersFiltered++;
                                continue;
                            }
                        }
                    }
                }
                if (best != null && score <= best.Score) continue;
                best = new BetrothalMatch { First = first, Second = second, OtherHouse = other, Estate = estate,
                    Destination = possible, Score = score, Rank = rank, BothMinors = minors, MatrilinealReason = reason };
                if (routine) return best;
            }
            return best;
        }

        internal static BetrothalMatch ReevaluateRoutineBetrothal(BetrothalMatch match)
        {
            var first = match.First;
            var second = match.Second;
            var factions = Campaign.Current.GetCampaignBehavior<FactionManagerBehavior>();
            if (GetCandidateHouseRejectionReason(first.Clan, second.Clan, factions, true) != BellumMarriageRejectionReason.None
                || !BetrothalBehavior.Potential(first) || !BetrothalBehavior.Potential(second)) return null;
            return EvaluateBetrothal(first, second, null, CurrentPairContext(first, second, factions),
                null, routine: true, requiredDestination: match.Destination);
        }

        private static IEnumerable<bool> SearchBetrothals(Clan house, bool includePlayer, EvaluationContext context,
            ScheduledMarriageMarket market, ScheduledMarriageSearch search, int day)
        {
            var initiators = market.PledgeCandidates(house);
            if (initiators.Count == 0) yield break;
            var distant = new List<Clan>();
            int localLegalHouses = 0;
            foreach (var other in context.Participants.Keys)
            {
                yield return true;
                if (other == house || !includePlayer && other == Clan.PlayerClan) continue;
                if (!market.IsLocal(house, other)) { distant.Add(other); continue; }
                int before = search.Stats.BetrothalLegalPairs;
                foreach (var step in SearchPledgeHouse(house, other, initiators, context, market, search, false)) yield return step;
                if (search.Stats.BetrothalLegalPairs > before) localLegalHouses++;
            }

            var pass = MarriageSearchScope.DistantPass(false, context.Realms[house]?.RulingClan == house,
                search.Betrothal != null, context.Health(house).Risk, localLegalHouses);
            if (pass == DistantMarriageSearch.None || distant.Count == 0) yield break;
            distant.Sort((a, b) => StringComparer.Ordinal.Compare(a.StringId, b.StringId));
            int start = MarriageSearchScope.DistantStart(house.StringId, day, distant.Count);
            int houses = 0;
            for (int i = 0; i < distant.Count && houses < MarriageSearchScope.DistantHouseLimit
                && search.Stats.DistantBetrothalPairs < MarriageSearchScope.DistantPairLimit; i++)
            {
                yield return true;
                var target = distant[(start + i) % distant.Count];
                if (pass == DistantMarriageSearch.RoyalHouses && context.Realms[target]?.RulingClan != target) continue;
                if (GetCandidateHouseRejectionReason(house, target, context.Factions, includePlayer) != BellumMarriageRejectionReason.None
                    || market.PledgeCandidates(target).Count == 0) continue;
                houses++;
                foreach (var step in SearchPledgeHouse(house, target, initiators, context, market, search, true)) yield return step;
            }
        }

        private static IEnumerable<bool> SearchPledgeHouse(Clan house, Clan other, List<Hero> initiators,
            EvaluationContext context, ScheduledMarriageMarket market, ScheduledMarriageSearch search, bool distant)
        {
            if (GetCandidateHouseRejectionReason(house, other, context.Factions, true) != BellumMarriageRejectionReason.None) yield break;
            int minimumAge = BetrothalBehavior.MinimumAgeForMatch(house, other);
            foreach (var first in initiators)
            {
                yield return true;
                if (!BetrothalBehavior.MeetsMinimumAge(first, minimumAge) || first.Clan != house || !BetrothalBehavior.Potential(first)) continue;
                foreach (var second in market.PledgeCandidates(other))
                {
                    if (distant && search.Stats.DistantBetrothalPairs >= MarriageSearchScope.DistantPairLimit) yield break;
                    yield return true;
                    if (!BetrothalBehavior.MeetsMinimumAge(second, minimumAge)) continue;
                    if (distant) search.Stats.DistantBetrothalPairs++;
                    if (second.Clan != other || !BetrothalBehavior.Potential(second)) continue;
                    var match = EvaluateBetrothal(first, second, null, context, null, routine: true, stats: search.Stats);
                    if (match == null) continue;
                    var best = search.Betrothal;
                    if (best == null || match.BothMinors && !best.BothMinors || match.BothMinors == best.BothMinors && match.Rank > best.Rank)
                        search.Betrothal = match;
                }
            }
        }
    }
}
