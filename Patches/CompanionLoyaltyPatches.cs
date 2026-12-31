using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;

namespace BellumCivile.Patches
{
    // These methods only roll/deliver native grievances or immediately remove an unhappy companion.
    [HarmonyPatch(typeof(CompanionGrievanceBehavior), "DecideCompanionGrievances")]
    internal static class CompanyGrievances
    {
        private static bool Prefix() => !CompanionLoyaltyBehavior.Enabled;
    }

    [HarmonyPatch(typeof(CompanionGrievanceBehavior), "OnHourlyTick")]
    internal static class CompanyGrievanceDelivery
    {
        private static bool Prefix() => !CompanionLoyaltyBehavior.Enabled;
    }

    [HarmonyPatch(typeof(CompanionRolesCampaignBehavior), "OnHeroRelationChanged")]
    internal static class CompanyDesertion
    {
        private static bool Prefix() => !CompanionLoyaltyBehavior.Enabled;
    }

    [HarmonyPatch(typeof(CompanionRolesCampaignBehavior), "companion_fire_condition")]
    internal static class CompanyDismissal
    {
        private static void Postfix(ref bool __result)
        {
            if (CompanionLoyaltyBehavior.Enabled) __result = false;
        }
    }

    [HarmonyPatch(typeof(LordConversationsCampaignBehavior), "conversation_hero_hire_on_condition")]
    internal static class CompanyRehire
    {
        private static void Postfix(ref bool __result)
        {
            if (!__result) return;
            var loyalty = CompanionLoyaltyBehavior.Current;
            var hero = Hero.OneToOneConversationHero;
            if (loyalty != null && (loyalty.Wandering(hero) != null || loyalty.RefusesPlayerOffer(hero))) __result = false;
        }
    }

}
