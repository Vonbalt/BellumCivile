using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Settlements;

namespace BellumCivile.Patches
{
    [HarmonyPatch(typeof(HeroSpawnCampaignBehavior), "OnCompanionRemoved")]
    internal static class HouseholdDepartureTown
    {
        private static bool Prefix(Hero __0) => CompanionLoyaltyBehavior.Current?.Placing(__0) != true;
    }

    // Run native education, trait and equipment events. Only suppress the two relocation attempts
    // for a dependent whose employer has ceased to exist or whose family is between employers.
    [HarmonyPatch(typeof(HeroSpawnCampaignBehavior), "OnHeroComesOfAge")]
    internal static class HouseholdBirthTown
    {
        private static bool Prefix(Hero __0) => CompanionLoyaltyBehavior.Current?.IsFreeDependent(__0) != true;
    }

    [HarmonyPatch(typeof(TeleportationCampaignBehavior), "OnHeroComesOfAge")]
    internal static class HouseholdPartyCommand
    {
        private static bool Prefix(Hero __0) => CompanionLoyaltyBehavior.Current?.IsFreeDependent(__0) != true;
    }

    [HarmonyPatch(typeof(CampaignEventDispatcher), nameof(CampaignEventDispatcher.OnHeroComesOfAge))]
    internal static class HouseholdAdulthood
    {
        private static void Postfix(Hero __0) => CompanionLoyaltyBehavior.Current?.ComeOfAge(__0);
    }

    [HarmonyPatch(typeof(CampaignEventDispatcher), nameof(CampaignEventDispatcher.OnClanDestroyed))]
    internal static class HouseholdClanDestruction
    {
        private static void Prefix(Clan __0) => CompanionLoyaltyBehavior.Current?.ShelterDependents(__0);
    }

    [HarmonyPatch(typeof(CompanionsCampaignBehavior), "SwapCompanions")]
    internal static class HouseholdTownSwap
    {
        private static IEnumerable<Hero> Travellers(IEnumerable<Hero> candidates)
        {
            var service = CompanionLoyaltyBehavior.Current;
            return service == null ? candidates : candidates.Where(service.CanLead);
        }

        private static void Enter(Hero hero, Settlement town)
        {
            EnterSettlementAction.ApplyForCharacterOnly(hero, town);
            CompanionLoyaltyBehavior.Current?.Follow(hero, town);
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var enter = AccessTools.Method(typeof(EnterSettlementAction), nameof(EnterSettlementAction.ApplyForCharacterOnly));
            int filters = 0, arrivals = 0;
            foreach (var instruction in instructions)
            {
                if (instruction.Calls(enter))
                {
                    instruction.operand = AccessTools.Method(typeof(HouseholdTownSwap), nameof(Enter));
                    arrivals++;
                }
                yield return instruction;
                if (instruction.operand is MethodInfo method && method.DeclaringType == typeof(Enumerable)
                    && method.Name == nameof(Enumerable.Where) && method.ReturnType == typeof(IEnumerable<Hero>))
                {
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(HouseholdTownSwap), nameof(Travellers)));
                    filters++;
                }
            }
            if (filters != 2 || arrivals != 2) throw new InvalidOperationException("Unexpected native wanderer swap.");
        }
    }

    // The native spawn pool is a set of templates, not a count of people. A grown child can
    // share a parent's template; retiring one must not free the surviving wanderer's slot.
    [HarmonyPatch(typeof(CompanionsCampaignBehavior), "RemoveFromAliveCompanions")]
    internal static class HouseholdSharedTemplate
    {
        private static bool Prefix(Hero __0, HashSet<CharacterObject> ____aliveCompanionTemplates)
        {
            var template = __0.Template;
            if (template == null || !____aliveCompanionTemplates.Contains(template)) return true;
            bool Shares(Hero h) => h != null && h != __0 && h.IsAlive && !h.IsDisabled && h.IsWanderer && h.Template == template;
            return !Shares(__0.Spouse) && !Shares(__0.Father) && !Shares(__0.Mother)
                && !__0.Children.Any(Shares) && !__0.Siblings.Any(Shares);
        }
    }

    // Do not change KillCharacterAction globally: battle deaths and other removals must remain individual.
    [HarmonyPatch(typeof(CompanionsCampaignBehavior), "TryKillCompanion")]
    internal static class HouseholdTavernCleanup
    {
        private static void Remove(Hero h, bool notify, bool forced)
        {
            if (CompanionLoyaltyBehavior.Current?.TryCleanup(h) != true)
                KillCharacterAction.ApplyByRemove(h, notify, forced);
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var remove = AccessTools.Method(typeof(KillCharacterAction), nameof(KillCharacterAction.ApplyByRemove));
            int calls = 0;
            foreach (var instruction in instructions)
            {
                if (instruction.Calls(remove))
                {
                    instruction.operand = AccessTools.Method(typeof(HouseholdTavernCleanup), nameof(Remove));
                    calls++;
                }
                yield return instruction;
            }
            if (calls != 1) throw new InvalidOperationException("Unexpected native wanderer cleanup.");
        }
    }
}
