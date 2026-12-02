using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement.Diplomacy;
using TaleWorlds.Library;

namespace BellumCivile.Patches
{
    [HarmonyPatch(typeof(KingdomDiplomacyVM), nameof(KingdomDiplomacyVM.RefreshDiplomacyList))]
    internal static class RestorationDiplomacyListPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var codes = instructions.ToList();
            var all = AccessTools.PropertyGetter(typeof(Kingdom), nameof(Kingdom.All));
            var enemies = AccessTools.PropertyGetter(typeof(Kingdom), nameof(Kingdom.FactionsAtWarWith));
            var allCalls = codes.Where(c => c.Calls(all)).ToList();
            var enemyCalls = codes.Where(c => c.Calls(enemies)).ToList();
            if (allCalls.Count != 1 || enemyCalls.Count != 1)
            {
                BellumCivileLogger.Log("Restoration diplomacy list guard was not applied: native kingdom-list anchors changed.");
                return codes;
            }

            allCalls[0].opcode = OpCodes.Call;
            allCalls[0].operand = AccessTools.Method(typeof(RestorationDiplomacyListPatch), nameof(VisibleKingdoms));
            enemyCalls[0].opcode = OpCodes.Call;
            enemyCalls[0].operand = AccessTools.Method(typeof(RestorationDiplomacyListPatch), nameof(VisibleEnemies));
            return codes;
        }

        private static MBReadOnlyList<Kingdom> VisibleKingdoms() => Filter(Kingdom.All);
        private static MBReadOnlyList<IFaction> VisibleEnemies(Kingdom playerRealm) => Filter(playerRealm.FactionsAtWarWith);

        private static MBReadOnlyList<T> Filter<T>(MBReadOnlyList<T> source) where T : class, IFaction
        {
            if (!source.Any(f => BellumKingdomVisibilityHelper.IsEmptyRetiringShell(f as Kingdom)))
                return source;
            return new MBReadOnlyList<T>(source.Where(f => !BellumKingdomVisibilityHelper.IsEmptyRetiringShell(f as Kingdom)).ToList());
        }
    }

    [HarmonyPatch(typeof(KingdomDiplomacyVM), "OnSetCurrentDiplomacyItem")]
    internal static class RestorationDiplomacySelectionPatch
    {
        // A list already open when a realm becomes a retirement shell can still contain its old row.
        private static bool Prefix(KingdomDiplomacyItemVM item)
            => !BellumKingdomVisibilityHelper.IsEmptyRetiringShell(item?.Faction2 as Kingdom)
                && !BellumKingdomVisibilityHelper.IsEmptyRetiringShell(item?.Faction1 as Kingdom);
    }
}
