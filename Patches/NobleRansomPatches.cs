using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BellumCivile.Behaviors;
using HarmonyLib;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.BarterSystem.Barterables;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.MapNotificationTypes;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace BellumCivile.Patches
{
    // Replace just the existing reward in each dialogue, not every release or relation event.
    [HarmonyPatch]
    internal static class PrisonerFreedomMemoryPatch
    {
        private const string Rescue = "conversation_player_liberates_prisoner_on_consequence";

        private static IEnumerable<MethodBase> TargetMethods()
        {
            var type = typeof(LordConversationsCampaignBehavior);
            yield return AccessTools.Method(type, Rescue);
            yield return AccessTools.Method(type, "conversation_talk_lord_defeat_to_lord_release_on_consequence");
            yield return AccessTools.Method(type, "conversation_talk_lord_freed_to_lord_release_on_consequence");
            yield return AccessTools.Method(type, "conversation_player_let_prisoner_go_on_consequence");
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase original)
        {
            var native = AccessTools.Method(typeof(ChangeRelationAction), nameof(ChangeRelationAction.ApplyPlayerRelation));
            var wrapper = AccessTools.Method(typeof(PrisonerFreedomMemoryPatch), nameof(Apply));
            int matches = 0;
            foreach (var instruction in instructions)
            {
                if (instruction.Calls(native))
                {
                    yield return new CodeInstruction(original.Name == Rescue ? OpCodes.Ldc_I4_1 : OpCodes.Ldc_I4_0)
                        .MoveLabelsFrom(instruction).MoveBlocksFrom(instruction);
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = wrapper;
                    matches++;
                }
                yield return instruction;
            }
            if (matches != 1) throw new InvalidOperationException("Expected one native prisoner release reward.");
        }

        private static void Apply(Hero freed, int amount, bool affectRelatives, bool notify, bool rescued)
        {
            if (freed == null || HostageCustodyGuard.IsProtected(freed)) return;
            RelationMemoryService.ApplyChange(Hero.MainHero, freed, rescued ? 15 : amount, notify,
                rescued ? RelationMemorySources.RescuedFromCaptivity : RelationMemorySources.GrantedFreedom,
                rescued ? 8f : 5f, RelationMemoryScope.Personal);
            CompanionLoyaltyBehavior.Current?.Witness(rescued ? CampIssue.Rescue : CampIssue.Release);
        }
    }

    [HarmonyPatch(typeof(SetPrisonerFreeBarterable), nameof(SetPrisonerFreeBarterable.GetUnitValueForFaction))]
    internal static class NobleRansomPricePatch
    {
        private static bool Prefix(IFaction faction, Hero ____prisonerCharacter, ref int __result)
        {
            Hero captive = ____prisonerCharacter;
            if (!NobleRansom.Applies(captive)) return true;
            int value = Campaign.Current.Models.RansomValueCalculationModel.PrisonerRansomValue(captive.CharacterObject);
            int price = NobleRansom.CaptorPrice(value, BellumCivileOptions.NobleRansomPercent);
            if (faction == captive.Clan || faction == captive.MapFaction)
                __result = captive.IsPrisoner
                    ? NobleRansom.HouseholdValue(price, captive.CaptivityStartTime.ElapsedWeeksUntilNow)
                    : price;
            else
            {
                // War Sails can inspect the barter again after the prisoner has gone free.
                var prison = captive.PartyBelongedToAsPrisoner;
                __result = captive.IsPrisoner && prison != null && faction?.MapFaction == prison.MapFaction ? -price : 0;
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(SetPrisonerFreeBarterable), nameof(SetPrisonerFreeBarterable.Apply))]
    internal static class NobleRansomBarterPatch
    {
        private static void Prefix(Hero ____prisonerCharacter, out bool __state) =>
            __state = NobleRansom.Applies(____prisonerCharacter) && ____prisonerCharacter.IsPrisoner;

        private static void Postfix(Hero ____prisonerCharacter, Hero ____ransompayer, bool __state)
        {
            if (__state) NobleRansom.Thank(____prisonerCharacter, ____ransompayer);
        }
    }

    [HarmonyPatch(typeof(RansomOfferCampaignBehavior), "ConsiderRansomPrisoner")]
    internal static class NobleRansomOfferPatch
    {
        private static bool Prefix(RansomOfferCampaignBehavior __instance, Hero hero, Hero ____currentRansomHero,
            List<Hero> ____heroesWithDeclinedRansomOffers)
        {
            if (!NobleRansom.Applies(hero)) return true;
            Clan captor = HouseholdRansomBehavior.ResolveCaptorClan(hero);
            if (captor?.Leader == null || captor == hero.Clan || !NobleRansom.MayRelease(hero)) return false;
            bool playerOffer = captor == Clan.PlayerClan || hero.Clan == Clan.PlayerClan;
            if (playerOffer && (____currentRansomHero != null || MobileParty.MainParty.IsInNavalAutoTravel)) return false;
            float chance = !playerOffer ? 0.1f : ____heroesWithDeclinedRansomOffers.Contains(hero) ? 0.12f : 0.2f;
            if (MBRandom.RandomFloat >= chance) return false;

            var release = new SetPrisonerFreeBarterable(hero, captor.Leader, hero.PartyBelongedToAsPrisoner, hero.Clan.Leader);
            int value = release.GetUnitValueForFaction(hero.Clan);
            int price = playerOffer ? NobleRansom.Quote(value) : -release.GetUnitValueForFaction(captor);
            if (!playerOffer && value <= price) return false;
            Hero payer = NobleRansom.FindPayer(hero, price);
            if (payer == null) return false;
            if (playerOffer)
            {
                __instance.SetCurrentRansomHero(hero, payer);
                var notice = new TextObject("{=ZqJ92UN4}A courier with a ransom offer for the freedom of {CAPTIVE_HERO.NAME} has arrived.");
                StringHelpers.SetCharacterProperties("CAPTIVE_HERO", hero.CharacterObject, notice);
                Campaign.Current.CampaignInformationManager.NewMapNoticeAdded(new RansomOfferMapNotification(hero, notice));
            }
            else NobleRansom.Negotiate(captor, hero, payer);
            return false;
        }
    }

    [HarmonyPatch(typeof(RansomOfferCampaignBehavior), "OnRansomOffered")]
    internal static class NobleRansomNoticePatch
    {
        private static bool Prefix(RansomOfferCampaignBehavior __instance, Hero captiveHero,
            Hero ____currentRansomHero, Hero ____currentRansomPayer)
        {
            if (captiveHero == null || captiveHero != ____currentRansomHero) return false;
            Hero payer = ____currentRansomPayer;
            Clan captor = HouseholdRansomBehavior.ResolveCaptorClan(captiveHero);
            if (IsCurrent(captiveHero, payer, captor) && NobleRansom.MayRelease(captiveHero))
            {
                // The native inquiry disables Accept for a shortfall on the player's side.
                if (payer == Hero.MainHero) return true;
                var release = new SetPrisonerFreeBarterable(captiveHero, captor.Leader, captiveHero.PartyBelongedToAsPrisoner, payer);
                if (NobleRansom.CanPay(payer, NobleRansom.Quote(release.GetUnitValueForFaction(captiveHero.Clan)))) return true;
            }
            Withdraw(__instance, captiveHero);
            return false;
        }

        internal static bool IsCurrent(Hero captive, Hero payer, Clan captor) =>
            NobleRansom.Applies(captive) && captor?.Leader?.IsAlive == true && captor != captive.Clan
            && payer?.IsAlive == true && !payer.IsDisabled && payer.Clan == captive.Clan
            && (!payer.IsPrisoner || payer == captive)
            && (captive.Clan == Clan.PlayerClan ? payer == Hero.MainHero : captor == Clan.PlayerClan);

        internal static void Withdraw(RansomOfferCampaignBehavior behavior, Hero captive)
        {
            if (captive != null) CampaignEventDispatcher.Instance.OnRansomOfferCancelled(captive);
            behavior.SetCurrentRansomHero(null);
            BellumCivileNotifications.ShowPersonal(new TextObject("{=BC_Ransom_Withdrawn}The terms of this ransom can no longer be met. No gold has changed hands."),
                BellumNotificationColors.Warning);
        }
    }

    [HarmonyPatch(typeof(RansomOfferCampaignBehavior), "AcceptRansomOffer")]
    internal static class NobleRansomPaymentPatch
    {
        private static bool Prefix(RansomOfferCampaignBehavior __instance, int ransomPrice, Hero ____currentRansomHero,
            Hero ____currentRansomPayer, List<Hero> ____heroesWithDeclinedRansomOffers)
        {
            Hero captive = ____currentRansomHero;
            Hero payer = ____currentRansomPayer;
            var captor = HouseholdRansomBehavior.ResolveCaptorClan(captive);
            // Native acceptance tops up an insolvent NPC's purse before transferring gold.
            if (NobleRansomNoticePatch.IsCurrent(captive, payer, captor)
                && NobleRansom.TryPay(captive, payer, captor.Leader, ransomPrice))
            {
                ____heroesWithDeclinedRansomOffers.Remove(captive);
                Campaign.Current.CampaignBehaviorManager.GetBehavior<IStatisticsCampaignBehavior>()?.OnPlayerAcceptedRansomOffer(ransomPrice);
            }
            else NobleRansomNoticePatch.Withdraw(__instance, captive);
            return false;
        }
    }
}
