using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;

namespace BellumCivile.Patches
{
    // The native daily tick only warns and removes excess companions. Leave recruitment limits alone.
    [HarmonyPatch(typeof(PerkResetCampaignBehavior), "DailyTick")]
    internal static class RenownCompanionProtectionPatch
    {
        private static bool Prefix() => DynamicRenownBehavior.Current?.ProtectCompanions(Clan.PlayerClan) != true;
    }
}
