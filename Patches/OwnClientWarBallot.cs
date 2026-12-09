using System.Linq;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.Localization;

namespace BellumCivile.Patches
{
    internal static class OwnClientWarBallot
    {
        internal static bool IsBlocked(DeclareWarDecision decision) => ClientKingdomBehavior.Instance?.BlocksWarAgainstClient(
            decision?.Kingdom, decision?.FactionToDeclareWarOn as Kingdom) == true;

        internal static TextObject DisabledReason() =>
            new TextObject("{=BC_UI_OwnClientWarDisabled}The realm cannot declare war on its own client kingdom.");

        internal static TextObject CancellationText(DeclareWarDecision decision) =>
            new TextObject("{=BC_OwnClientWarVoteCancelled}The council has set aside the war proposal. {CLIENT} is a client of our realm.")
                .SetTextVariable("CLIENT", decision.FactionToDeclareWarOn.Name);
    }

    [HarmonyPatch(typeof(KingdomElection), "ApplyChosenOutcome")]
    internal static class OwnClientWarElectionPatch
    {
        [HarmonyPrefix]
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(KingdomDecision ____decision)
        {
            if (!(____decision is DeclareWarDecision war) || !OwnClientWarBallot.IsBlocked(war))
                return true;

            // IsAllowed handles pending votes; this also covers a ballot already opened by the UI.
            Kingdom realm = war.Kingdom;
            if (realm.UnresolvedDecisions.Contains(war))
            {
                realm.RemoveDecision(war);
                CampaignEventDispatcher.Instance.OnKingdomDecisionCancelled(war, Clan.PlayerClan?.Kingdom == realm);
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(KingdomElection), nameof(KingdomElection.GetChosenOutcomeText))]
    internal static class OwnClientWarElectionResultPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(KingdomDecision ____decision, ref TextObject __result)
        {
            if (!(____decision is DeclareWarDecision war) || !OwnClientWarBallot.IsBlocked(war))
                return true;
            __result = OwnClientWarBallot.CancellationText(war);
            return false;
        }
    }
}
