using System;
using System.Reflection;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;

namespace BellumCivile.Patches
{
    // Faiths compares "clan|realm" once per day. No conversion veto: a real
    // change of clan or a transfer to a newly independent kingdom still counts.
    internal static class FaithRealmTracking
    {
        private static MethodInfo _installed;
        internal static void Install(Assembly provider)
        {
            try
            {
                var target = provider.GetType("Faiths.HeroFaiths")?.GetMethod("Where",
                    BindingFlags.NonPublic | BindingFlags.Static, null, new[] { typeof(Hero) }, null);
                if (target?.ReturnType != typeof(string))
                {
                    BellumCivileLogger.Log("Faiths allegiance tracking unavailable: unrecognized HeroFaiths.Where.");
                    return;
                }
                if (_installed == target) return;
                var harmony = new Harmony("com.bellumcivile.faiths");
                harmony.Patch(target,
                    postfix: new HarmonyMethod(typeof(FaithRealmTracking), nameof(Normalize)));
                _installed = target;
                var recognise = provider.GetType("Faiths.Heresies")?.GetMethod("Recognise",
                    BindingFlags.NonPublic | BindingFlags.Static, null, Type.EmptyTypes, null);
                if (recognise?.ReturnType == typeof(void))
                    harmony.Patch(recognise, transpiler: new HarmonyMethod(typeof(FaithRealmTracking), nameof(SeatFilter)));
            }
            catch (Exception ex) { BellumCivileLogger.Log("Faiths allegiance integration skipped: " + ex.Message); }
        }

        // Limit only the capital-based recognition test, not the number of towns of this faith.
        private static IEnumerable<CodeInstruction> SeatFilter(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var all = AccessTools.PropertyGetter(typeof(Kingdom), nameof(Kingdom.All));
            int start = code.FindIndex(i => i.Calls(all));
            if (start >= 0 && start + 4 < code.Count && code.Count(i => i.Calls(all)) == 1 &&
                code[start + 2].opcode == OpCodes.Ldftn && code[start + 3].opcode == OpCodes.Newobj &&
                code[start + 3].operand is ConstructorInfo predicate && predicate.DeclaringType == typeof(Func<Kingdom, bool>) &&
                code[start + 4].operand is MethodInfo m && m.DeclaringType == typeof(Enumerable)
                && m.Name == nameof(Enumerable.FirstOrDefault) && m.ReturnType == typeof(Kingdom))
                code.Insert(start + 1, new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(FaithRealmTracking), nameof(Seats))));
            else BellumCivileLogger.Log("Faiths: unrecognized capital test, leaving recognition unchanged.");
            return code;
        }

        internal static IEnumerable<Kingdom> Seats(IEnumerable<Kingdom> realms) =>
            realms.Where(k => k != null && !BellumKingdomVisibilityHelper.IsTemporaryBellumKingdom(k));

        private static void Normalize(Hero __0, ref string __result)
        {
            if (!PoliticalContextBehavior.HasFaith) return;
            Clan clan = __0?.Clan;
            var realm = clan?.Kingdom;
            if (realm == null || clan.IsUnderMercenaryService || !BellumKingdomVisibilityHelper.IsTemporaryBellumKingdom(realm)
                || __result != clan.StringId + "|" + realm.StringId) return;
            var parent = CourtPoliticalPositionBehavior.ResolveRealm(realm);
            if (parent != null) __result = clan.StringId + "|" + parent.StringId;
        }
    }
}
