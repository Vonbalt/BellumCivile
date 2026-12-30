using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BellumCivile.Behaviors;
using HarmonyLib;
using SandBox.CampaignBehaviors;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace BellumCivile.Patches
{
    [HarmonyPatch(typeof(PrisonBreakCampaignBehavior))]
    internal static class PrisonBreakCustodyPatch
    {
        private static TextObject HostageHint() => new TextObject("{=BC_BreakoutHostage}This prisoner stands surety for a treaty and cannot be freed by a prison break.");

        internal static InquiryElement CheckOption(InquiryElement option)
        {
            if (!HostageCustodyGuard.IsProtected((option.Identifier as CharacterObject)?.HeroObject)) return option;
            return new InquiryElement(option.Identifier, option.Title, option.ImageIdentifier, false, HostageHint().ToString());
        }

        [HarmonyTranspiler, HarmonyPatch("game_menu_castle_prison_break_on_consequence")]
        private static IEnumerable<CodeInstruction> FilterOptions(IEnumerable<CodeInstruction> instructions)
        {
            var check = AccessTools.Method(typeof(PrisonBreakCustodyPatch), nameof(CheckOption));
            int matches = 0;
            foreach (var op in instructions)
            {
                yield return op;
                if (op.opcode == OpCodes.Newobj && op.operand is ConstructorInfo ctor && ctor.DeclaringType == typeof(InquiryElement))
                {
                    yield return new CodeInstruction(OpCodes.Call, check);
                    matches++;
                }
            }
            if (matches != 1) throw new InvalidOperationException("Expected one prison break option builder.");
        }

        private static bool Available(Hero captive)
        {
            bool hostage = HostageCustodyGuard.IsProtected(captive);
            if (!hostage && captive?.IsAlive == true && captive.IsPrisoner)
            {
                var site = Settlement.CurrentSettlement;
                var jail = captive.PartyBelongedToAsPrisoner;
                if (site != null && jail != null && (jail == site.Party || jail == site.Town?.GarrisonParty?.Party))
                    return true;
            }
            BellumCivileNotifications.ShowPersonal(hostage ? HostageHint()
                : new TextObject("{=BC_BreakoutGone}This prisoner is no longer held here."), BellumNotificationColors.Warning);
            return false;
        }

        [HarmonyPrefix, HarmonyPatch("StartPrisonBreak")]
        private static bool Select(List<InquiryElement> __0, ref Hero ____prisonerHero)
        {
            if (__0.Count == 0 || Available((__0[0].Identifier as CharacterObject)?.HeroObject)) return true;
            ____prisonerHero = null;
            return false;
        }

        [HarmonyPrefix, HarmonyPatch("OpenPrisonBreakMission")]
        private static bool BeforePayment(ref Hero ____prisonerHero, string ____previousMenuId)
        {
            if (Available(____prisonerHero)) return true;
            ____prisonerHero = null;
            if (!string.IsNullOrEmpty(____previousMenuId)) GameMenu.SwitchToMenu(____previousMenuId);
            return false;
        }
    }

    // Native grants the relation before ApplyByEscape. Keep the model's amount and the
    // native skill reward, but only commit the personal memory after a successful release.
    [HarmonyPatch]
    internal static class PrisonBreakRewardPatch
    {
        private sealed class Reward
        {
            internal Hero Captive;
            internal int Amount;
            internal bool Notify;
            internal Reward Previous;
        }

        [ThreadStatic] private static Reward _pending;

        private static IEnumerable<MethodBase> TargetMethods()
        {
            var type = typeof(PrisonBreakCampaignBehavior);
            yield return AccessTools.Method(type, "prison_break_end_with_success_on_consequence");
            yield return AccessTools.Method(type, "prison_break_end_with_success_companion");
        }

        private static bool Prefix(ref Hero ____prisonerHero, out Reward __state)
        {
            __state = null;
            if (____prisonerHero?.IsPrisoner != true || HostageCustodyGuard.IsProtected(____prisonerHero))
            {
                ____prisonerHero = null;
                return false;
            }
            __state = _pending = new Reward { Captive = ____prisonerHero, Previous = _pending };
            return true;
        }

        internal static void Defer(Hero captive, int amount, bool affectRelatives, bool notify)
        {
            // A stray callback without a matching release must not grant a reward.
            if (_pending == null || _pending.Captive != captive) return;
            _pending.Amount = amount;
            _pending.Notify = notify;
        }

        private static void Finalizer(Reward __state, Exception __exception)
        {
            if (__state == null || _pending != __state) return;
            _pending = __state.Previous;
            if (__exception == null && __state.Amount != 0 && !__state.Captive.IsPrisoner && __state.Captive.IsAlive)
                RelationMemoryService.ApplyChange(Hero.MainHero, __state.Captive, __state.Amount, __state.Notify,
                    RelationMemorySources.RescuedFromCaptivity, 8f, RelationMemoryScope.Personal);
        }
    }

    [HarmonyPatch(typeof(PrisonBreakCampaignBehavior), "PrisonBreakEndedInternal")]
    internal static class PrisonBreakRelationPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var native = AccessTools.Method(typeof(ChangeRelationAction), nameof(ChangeRelationAction.ApplyPlayerRelation));
            var defer = AccessTools.Method(typeof(PrisonBreakRewardPatch), nameof(PrisonBreakRewardPatch.Defer));
            int matches = 0;
            foreach (var op in instructions)
            {
                if (op.Calls(native))
                {
                    op.operand = defer;
                    matches++;
                }
                yield return op;
            }
            if (matches != 1) throw new InvalidOperationException("Expected one prison break relation reward.");
        }
    }
}
