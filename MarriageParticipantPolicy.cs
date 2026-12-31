using TaleWorlds.CampaignSystem;

namespace BellumCivile
{
    internal static class MarriageParticipantPolicy
    {
        internal static bool AtWar(Clan first, Clan second)
        {
            if (first.IsAtWarWith(second)) return true;
            // Contracts change the side a company fights for, not necessarily its own clan stance.
            IFaction a = first.MapFaction, b = second.MapFaction;
            return a != b && (a != first || b != second) && FactionManager.IsAtWarAgainstFaction(a, b);
        }

        internal static bool IsCompanion(Hero hero) => hero?.IsWanderer == true && hero.Clan != null
            && hero.CompanionOf == hero.Clan && HouseholdMembership.Supports(hero.Clan);

        internal static bool IsParticipant(Hero hero) => hero != null && (hero.IsLord || IsCompanion(hero));

        internal static bool BringsRetainerIntoService(Hero player, Hero other, Clan destination) =>
            destination != null && destination == Clan.PlayerClan && player?.Clan == destination
            && other?.Clan != null && other.Clan != destination
            && HouseholdMembership.IsRetainer(player) && HouseholdMembership.IsRetainer(other);

        internal static bool LacksCompanionSlot(Hero player, Hero other, Clan destination) =>
            BringsRetainerIntoService(player, other, destination)
            && destination.Companions.Count >= destination.CompanionLimit;

        internal static bool SameMarriageStanding(Hero first, Hero second) =>
            !BellumCivileOptions.EnableBellumStrategicMarriageLogic || first?.Clan == null || second?.Clan == null
            || !HouseholdMembership.Supports(first.Clan) || !HouseholdMembership.Supports(second.Clan)
            || HouseholdMembership.IsFamily(first) == HouseholdMembership.IsFamily(second);

        internal static float RetainerCost(Hero member, Hero spouse) =>
            Behaviors.MarriageHealthRules.MixedStatusCost(HouseholdMembership.IsFamily(member), HouseholdMembership.IsFamily(spouse), 0);

        internal static bool IsDynasticPair(Hero first, Hero second) => first?.Clan != null && second?.Clan != null
            && first.Clan != second.Clan && HouseholdMembership.IsFamily(first) && HouseholdMembership.IsFamily(second);
    }
}
