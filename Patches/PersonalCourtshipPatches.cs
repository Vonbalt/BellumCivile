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

        // Attach hints to the existing lines once, keeping their native consequences and persuasion tasks.
        [HarmonyPostfix, HarmonyPatch("AddDialogs")]
        private static void CourtshipOptions(RomanceCampaignBehavior __instance)
        {
            var manager = Campaign.Current?.ConversationManager;
            if (manager == null || !(AccessTools.Field(typeof(ConversationManager), "_sentences")?.GetValue(manager)
                is List<ConversationSentence> sentences)) return;
            foreach (var line in sentences)
                if (line.OnCondition?.Target == __instance)
                    SpecificMarriageProposalBehavior.AttachCourtshipHint(line, __instance);
        }

        // Older saves may contain a rejection caused by merely viewing a blocked courtship.
        // Without any rolls vanilla has neither a cooldown nor a valid reply to a retry.
        [HarmonyPostfix, HarmonyPatch("conversation_courtship_cooldown_expired_on_condition")]
        private static void AllowUnrecordedRetry(List<PersuasionAttempt> ____previousRomancePersuasionAttempts, ref bool __result)
        {
            if (__result || !BellumCivileOptions.EnableBellumStrategicMarriageLogic) return;
            var partner = Hero.OneToOneConversationHero;
            if (partner != null && SpecificMarriageProposalBehavior.IsRetry(Romance.GetRomanticLevel(Hero.MainHero, partner))
                && !____previousRomancePersuasionAttempts.Any(a => a.PersuadedHero == partner))
                __result = true;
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
