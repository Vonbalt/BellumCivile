using System;
using System.Linq;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement.Decisions;
using TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement.Decisions.ItemTypes;

namespace BellumCivile.Patches
{
    [HarmonyPatch(typeof(KingdomDecisionsVM), "GetDecisionItemBasedOnType")]
    internal static class VoluntaryPactDecisionUIPatch
    {
        private static bool Prefix(KingdomDecisionsVM __instance, KingdomDecision decision, ref DecisionItemBaseVM __result)
        {
            if (!(decision is VoluntaryPactDecision) && !(decision is DefensivePactJoinDecision)
                && !(decision is CourtClientMotionDecision) && !(decision is PrisonerExchangeDecision)) return true;
            var done = AccessTools.MethodDelegate<Action>(AccessTools.Method(typeof(KingdomDecisionsVM), "OnDecisionOver"), __instance);
            __result = new DecisionItemBaseVM(decision, done);
            return false;
        }
    }

    [HarmonyPatch(typeof(KingdomElection), "ApplyChosenOutcome")]
    internal static class StaleClientMotionBallotPatch
    {
        [HarmonyPrefix, HarmonyPriority(Priority.First)]
        private static bool Prefix(KingdomDecision ____decision)
        {
            if (!(____decision is CourtClientMotionDecision) && !(____decision is PrisonerExchangeDecision)
                && !(____decision is DefensivePactJoinDecision)) return true;
            var motion = ____decision;
            if (motion.IsAllowed()) return true;
            // An already-open ballot can become obsolete after native StartElection checked it.
            var realm = motion.Kingdom;
            if (realm?.UnresolvedDecisions.Contains(motion) == true)
            {
                realm.RemoveDecision(motion);
                CampaignEventDispatcher.Instance?.OnKingdomDecisionCancelled(motion, Clan.PlayerClan?.Kingdom == realm);
            }
            return false;
        }
    }
}
