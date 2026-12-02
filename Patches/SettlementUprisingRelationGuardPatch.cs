using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;

namespace BellumCivile.Patches
{
    [HarmonyPatch(typeof(RebellionsCampaignBehavior), "CreateRebelPartyAndClan")]
    internal static class SettlementUprisingRelationGuardPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var codes = instructions.ToList();
            var setRelation = AccessTools.Method(typeof(Hero), nameof(Hero.SetPersonalRelation), new[] { typeof(Hero), typeof(int) });
            var matches = codes.Where(c => c.Calls(setRelation)).ToList();
            if (matches.Count != 1)
            {
                BellumCivileLogger.Log("Settlement uprising relation guard was not applied: native relation assignment anchor changed.");
                return codes;
            }

            // Only the per-kingdom relation write is optional. Do not skip native uprising side effects.
            matches[0].opcode = OpCodes.Call;
            matches[0].operand = AccessTools.Method(typeof(SettlementUprisingRelationGuardPatch), nameof(SetRelationIfRulerPresent));
            return codes;
        }

        private static void SetRelationIfRulerPresent(Hero ruler, Hero rebel, int value)
            => ruler?.SetPersonalRelation(rebel, value);
    }
}
