using System.Collections.Generic;
using System.Linq;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Conversation;
using TaleWorlds.CampaignSystem.Conversation.Persuasion;

namespace BellumCivile.Patches
{
    // Retain both native persuasion rounds, but never allow the shortcut to an unquoted barter.
    [HarmonyPatch(typeof(RomanceCampaignBehavior))]
    internal static class PersonalCourtshipPatches
    {
        [HarmonyPrefix, HarmonyPatch("conversation_finalize_courtship_for_hero_on_condition")]
        private static bool FinalizeSelf(ref bool __result) => VanillaTerms(ref __result);

        [HarmonyPrefix, HarmonyPatch("conversation_finalize_courtship_for_other_on_condition")]
        private static bool FinalizeRelative(ref bool __result) => VanillaTerms(ref __result);

        private static bool VanillaTerms(ref bool result)
        {
            if (!BellumCivileOptions.EnableBellumStrategicMarriageLogic) return true;
            result = false;
            return false;
        }

        [HarmonyPrefix, HarmonyPatch("MarriageCourtshipPossibility")]
        private static bool CanCourt(Hero __0, Hero __1, ref bool __result)
        {
            if (!BellumCivileOptions.EnableBellumStrategicMarriageLogic || __0 != Hero.MainHero
                || __0?.Clan == null || __1?.Clan == null) return true;
            if (__0.Clan == __1.Clan) { __result = false; return false; }
            if (__0.Clan.Leader != __0 || __1.Clan.Leader != __1) return true;
            __result = !FactionManager.IsAtWarAgainstFaction(__0.MapFaction, __1.MapFaction)
                && BellumMarriageModel.CanPropose(__0, __1);
            return false;
        }

        [HarmonyPrefix, HarmonyPatch("GetPersuasionTasksForCourtshipStage2")]
        private static void PersonalProperty(ref Hero __1)
        {
            if (BellumCivileOptions.EnableBellumStrategicMarriageLogic) __1 = Hero.MainHero;
        }

        // Native tests for leadership before temporary military obligations, then
        // permanently rejects an otherwise viable pair just by opening the menu.
        [HarmonyPrefix, HarmonyPatch("conversation_romance_blocked_on_condition")]
        private static bool BusyLeader(ref bool __result)
        {
            var partner = Hero.OneToOneConversationHero;
            if (!BellumCivileOptions.EnableBellumStrategicMarriageLogic || partner?.Clan == null
                || partner.Clan.Leader != partner || Hero.MainHero?.Clan == null || Hero.MainHero.Clan.Leader != Hero.MainHero
                || !(partner.IsPrisoner || partner.PartyBelongedTo?.Army != null || partner.PartyBelongedTo?.MapEvent != null
                    || Hero.MainHero.PartyBelongedTo?.Army != null || Hero.MainHero.PartyBelongedTo?.MapEvent != null)
                || FactionManager.IsAtWarAgainstFaction(Hero.MainHero.MapFaction, partner.MapFaction)) return true;
            __result = false;
            return false;
        }

        [HarmonyPrefix, HarmonyPatch("conversation_fail_courtship_on_consequence")]
        private static bool CourtshipEnded(ref List<PersuasionTask> ____allReservations)
        {
            if (!BellumCivileOptions.EnableBellumStrategicMarriageLogic || ____allReservations == null
                || !ConversationManager.GetPersuasionIsActive()) return true;
            // The native "try later" option runs the very same consequence as exhausting the arguments.
            if (____allReservations.Any(task => task.Options.Any(option => !option.IsBlocked)))
            {
                ____allReservations = null;
                ConversationManager.EndPersuasion();
                return false;
            }
            var last = ConversationManager.GetPersuasionChosenOptions()?.LastOrDefault();
            Campaign.Current.GetCampaignBehavior<SpecificMarriageProposalBehavior>()?.RecordRebuff(
                Hero.OneToOneConversationHero, last?.Item2 == PersuasionOptionResult.CriticalFailure);
            return true;
        }
    }
}
