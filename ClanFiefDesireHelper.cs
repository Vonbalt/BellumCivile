using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.Library;
using C = BellumCivile.BellumCivileConstants;

namespace BellumCivile
{
    internal static class ClanFiefDesireHelper
    {
        public const float RebelliousPressurePerMissingFief = 10f;
        public const float LandlessDesperationBonus = 10f;

        // One adult at home and one in the field per holding, allowing an odd adult
        // to cover one more estate. Even the smallest house has a claim to a first seat.
        internal static int CalculatePracticalFiefs(Clan clan)
        {
            if (clan == null || clan.Tier <= 2) return 1;
            int adults = HouseholdMembership.CountServiceAdults(clan);
            return MathF.Max(1, MathF.Min(clan.Tier - 1, (adults + 1) / 2));
        }

        // Personal ambition affects political discontent, not another house's assessment of need.
        public static int CalculateDesiredFiefs(Clan clan)
        {
            int practical = CalculatePracticalFiefs(clan);
            Hero leader = clan?.Leader;
            return leader == null ? practical : PersonalTarget(practical,
                leader.GetTraitLevel(DefaultTraits.Generosity), leader.GetTraitLevel(DefaultTraits.Honor));
        }

        internal static int PersonalTarget(int practical, int generosity, int honor) =>
            MathF.Max(1, practical - System.Math.Sign(generosity) - System.Math.Sign(honor));

        public static int CalculateMissingFiefs(Clan clan)
        {
            if (clan == null)
                return 0;

            return CalculateDesiredFiefs(clan) - clan.Fiefs.Count;
        }

        public static float CalculateRebelliousFiefDesirePressure(Clan clan)
        {
            return CalculateFiefDesirePressure(clan, includeLandlessDesperation: true);
        }

        public static float CalculateRulerHoardingPressure(Clan assessingClan)
        {
            Kingdom kingdom = assessingClan?.Kingdom;
            Clan rulingClan = kingdom?.RulingClan;
            if (rulingClan == null || assessingClan == rulingClan)
                return 0f;

            int crownSurplus = MathF.Max(
                0,
                rulingClan.Fiefs.Count - C.RebelliousRulerReservedFiefs);
            if (crownSurplus == 0)
                return 0f;

            int realmUnmetDemand = 0;
            foreach (Clan vassal in kingdom.Clans)
            {
                if (!IsEligibleVassalForLandDemand(vassal, rulingClan))
                    continue;

                realmUnmetDemand += MathF.Max(0, CalculatePracticalFiefs(vassal) - vassal.Fiefs.Count);
                if (realmUnmetDemand >= crownSurplus)
                    break;
            }

            int actionableHoarding = MathF.Min(crownSurplus, realmUnmetDemand);
            if (actionableHoarding == 0)
                return 0f;

            float pressure = MathF.Min(
                C.RebelliousRulerHoardingIntentCap,
                actionableHoarding * C.RebelliousRulerHoardingIntentPerFief);
            if (CalculateMissingFiefs(assessingClan) <= 0)
                pressure *= C.RebelliousRulerHoardingSatisfiedMultiplier;

            return pressure;
        }

        private static float CalculateFiefDesirePressure(Clan clan, bool includeLandlessDesperation)
        {
            if (clan == null)
                return 0f;

            int missingFiefs = CalculateMissingFiefs(clan);
            if (missingFiefs <= 0)
                return 0f;

            float pressure = missingFiefs * RebelliousPressurePerMissingFief;
            if (includeLandlessDesperation && clan.Fiefs.Count == 0)
                pressure += LandlessDesperationBonus;

            return pressure;
        }

        private static bool IsEligibleVassalForLandDemand(Clan clan, Clan rulingClan)
        {
            return clan != null
                && clan != rulingClan
                && !clan.IsEliminated
                && !clan.IsUnderMercenaryService
                && (!clan.IsMinorFaction || clan == Clan.PlayerClan)
                && clan.Leader != null
                && clan.Leader.IsAlive;
        }
    }
}
