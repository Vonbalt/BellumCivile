using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using C = BellumCivile.BellumCivileConstants;

namespace BellumCivile.Behaviors
{
    internal enum MatrilinealJustification { None, LawfulSuccession, EndangeredLine }

    internal static class RoutineMarriageOfferRules
    {
        internal static MatrilinealJustification MatrilinealReason(bool protectedBride, bool blood, bool fertile,
            int otherProspects, float dynastyRisk)
        {
            if (protectedBride) return MatrilinealJustification.LawfulSuccession;
            return blood && !fertile && otherProspects == 0 && dynastyRisk >= .75f
                ? MatrilinealJustification.EndangeredLine : MatrilinealJustification.None;
        }

        internal static bool IsWorthShowing(float playerScore, float threshold, bool receives, float politicalValue,
            bool sameCourt, float incomingClaim, float outgoingClaim, bool householdNeed)
        {
            bool usefulTie = sameCourt || politicalValue >= 25f;
            if (!(playerScore >= threshold * (receives ? .75f : .90f))) return false;
            if (receives) return usefulTie || incomingClaim > 0f || householdNeed;
            if (outgoingClaim >= C.MarriageScoreStrongTitleClaim)
                return usefulTie && playerScore >= threshold;
            return usefulTie || householdNeed;
        }

        internal static float Rank(float npcScore, float playerScore, bool usefulDomesticTie, bool sameCourt)
        {
            // A politically attractive match still has to pass both independent gates before ranking.
            return .45f * npcScore + .55f * playerScore + (sameCourt ? 25f : usefulDomesticTie ? 15f : 0f);
        }
    }

    internal static partial class BellumMarriageStrategyHelper
    {
        private sealed partial class EvaluationContext
        {
            private readonly Dictionary<Hero, MatrilinealJustification> _maternalReasons =
                new Dictionary<Hero, MatrilinealJustification>();

            private MatrilinealJustification MaternalReason(Hero bride)
            {
                if (_maternalReasons.TryGetValue(bride, out var reason)) return reason;
                if (!HouseholdMembership.IsFamily(bride)) return _maternalReasons[bride] = MatrilinealJustification.None;
                if (_households.MustRemain(bride)) return _maternalReasons[bride] = MatrilinealJustification.LawfulSuccession;
                var health = Health(bride.Clan);
                // A minor may continue the line at the eventual wedding; count other blood children as alternatives.
                int alternatives = health.BloodProspects.Count - (health.BloodProspects.Contains(bride) ? 1 : 0)
                    + Math.Max(0, health.Children - (bride.IsChild ? 1 : 0));
                return _maternalReasons[bride] = RoutineMarriageOfferRules.MatrilinealReason(false, bride.Age <= 45f && IsBloodMember(bride),
                    health.HasFertileCouple, alternatives, health.Risk);
            }

            internal bool RoutineHouseholdAllowed(Hero first, Hero second, Clan destination,
                out MatrilinealJustification reason)
            {
                reason = MatrilinealJustification.None;
                if (destination == null || first.Clan == second.Clan || first.IsFemale == second.IsFemale
                    || destination != first.Clan && destination != second.Clan) return false;
                Hero bride = first.IsFemale ? first : second;
                if (destination == bride.Clan)
                {
                    reason = MaternalReason(bride);
                    if (reason == MatrilinealJustification.None) return false;
                }
                Hero leaving = destination == first.Clan ? second : first;
                return leaving == Hero.MainHero || _households.MustRemain(leaving)
                    ? _households.Separate(first, second) : !_households.IsLastContinuation(leaving);
            }

            private readonly Dictionary<Clan, (float Value, bool Domestic, bool SameCourt)> _playerTies
                = new Dictionary<Clan, (float, bool, bool)>();
            private readonly List<string> _claimScratch = new List<string>();

            private (float Value, bool Domestic, bool SameCourt) PlayerPoliticalTie(Clan playerHouse, Clan npcHouse)
            {
                if (_playerTies.TryGetValue(npcHouse, out var tie)) return tie;
                var realm = Realms[playerHouse];
                float politics = PoliticalValue(playerHouse, npcHouse);
                if (MarriageStandingRules.Unsworn(playerHouse, realm) || MarriageStandingRules.Unsworn(npcHouse, Realms[npcHouse]))
                    return _playerTies[npcHouse] = (politics, false, false);
                bool domestic = realm == Realms[npcHouse];
                // Foreign royal ties remain possible, but routine matches give domestic ties priority.
                var bloc = domestic && politics > 0f ? Factions?.GetIdeologicalFaction(playerHouse) : null;
                bool sameCourt = bloc != null && bloc == Factions.GetIdeologicalFaction(npcHouse);
                return _playerTies[npcHouse] = (domestic ? politics : Math.Max(0f, politics - 25f), domestic, sameCourt);
            }

            internal bool TryRankPlayerOffer(Hero player, Hero npc, Clan destination, float playerScore,
                float npcScore, float threshold, bool canFoundLine, out float rank)
            {
                rank = npcScore;
                bool receives = destination == player.Clan;
                if (!(playerScore >= threshold * (receives ? .75f : .90f))) return false;
                bool family = HouseholdMembership.IsFamily(player);
                var tie = family ? PlayerPoliticalTie(player.Clan, npc.Clan) : default;
                var health = Health(player.Clan);
                bool householdNeed = receives
                    ? family ? canFoundLine && health.Risk >= .5f : health.ManpowerRisk >= .25f || health.HouseholdNeed >= .25f
                    : !family && health.ManpowerRisk <= .15f && health.StaffDepartureCost(player) <= 0f
                        && Health(npc.Clan).ManpowerRisk >= .25f;
                // Reuse the market's directional claim forecast; cash never raises this score.
                float claim = 0f;
                if (family && !_households.Separate(player, npc))
                {
                    _claimScratch.Clear();
                    claim = IncomingClaimValue(receives ? player.Clan : npc.Clan, receives ? npc : player, _claimScratch, canFoundLine);
                }
                if (!RoutineMarriageOfferRules.IsWorthShowing(playerScore, threshold, receives, tie.Value,
                    tie.SameCourt, receives ? claim : 0f, receives ? 0f : claim, householdNeed)) return false;
                rank = RoutineMarriageOfferRules.Rank(npcScore, playerScore, tie.Domestic && tie.Value >= 25f, tie.SameCourt);
                return true;
            }
        }
    }
}
