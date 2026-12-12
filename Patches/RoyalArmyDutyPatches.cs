using System.Collections.Generic;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.ViewModelCollection;
using TaleWorlds.Localization;

namespace BellumCivile.Patches
{
    [HarmonyPatch(typeof(CampaignUIHelper), nameof(CampaignUIHelper.GetMobilePartyBehaviorText))]
    internal static class RoyalArmySupportTooltipPatch
    {
        private static void Postfix(MobileParty __0, ref string __result)
        {
            if (__0?.DefaultBehavior != RoyalArmyOrder.SupportMovement || __0.Army?.LeaderParty != __0
                || __0.ShortTermBehavior != AiBehavior.GoToPoint || __0.MapEvent != null || __0.SiegeEvent != null) return;
            var target = Campaign.Current?.GetCampaignBehavior<RoyalArmyOrdersBehavior>()?.Find(__0.Army)?.SupportedArmy;
            if (target != null && target.LeaderParty == __0.TargetParty)
                __result = new TextObject("{=BC_Orders_Supporting}Supporting {ARMY}.").SetTextVariable("ARMY", target.Name).ToString();
        }
    }

    // Run before PlayerEncounter expands each admitted leader into its attached parties.
    [HarmonyPatch(typeof(DefaultEncounterModel), nameof(DefaultEncounterModel.FindNonAttachedNpcPartiesWhoWillJoinPlayerEncounter))]
    internal static class RoyalArmySiegeReliefPatch
    {
        private static void Postfix(List<MobileParty> __0, List<MobileParty> __1)
        {
            var battle = PlayerEncounter.Battle;
            if (battle == null || !battle.IsSiegeOutside || battle.IsFinalized || battle.IsNavalMapEvent) return;
            var player = MobileParty.MainParty;
            if (player?.Army == null || player.Army.LeaderParty != player || player.IsCurrentlyAtSea
                || battle.AttackerSide.LeaderParty != player.Party || battle.PlayerSide != battle.AttackerSide.MissionSide) return;
            Campaign.Current.GetCampaignBehavior<RoyalArmyOrdersBehavior>()?.IncludeReliefSupport(battle, player, __0, __1);
        }
    }

    internal static class RoyalArmyFormation
    {
        internal static MobileParty SupportedLeader(MobileParty party)
        {
            if (party?.DefaultBehavior != RoyalArmyOrder.SupportMovement || party.Army?.LeaderParty != party
                || party.IsCurrentlyAtSea || party.IsTransitionInProgress || party.CurrentSettlement != null
                || party.MapEvent != null || party.SiegeEvent != null) return null;
            var other = party.TargetParty;
            if (other == null || other.Army?.LeaderParty != other || other.IsCurrentlyAtSea
                || other.IsTransitionInProgress || other.CurrentSettlement != null || other.SiegeEvent != null
                || other.MapEvent != null) return null;
            var order = Campaign.Current?.GetCampaignBehavior<RoyalArmyOrdersBehavior>()?.Find(party.Army);
            return order?.SupportedArmy == other.Army && !party.Army.IsWaitingForArmyMembers() ? other : null;
        }

        internal static float FormationRadius(float radius) => radius * 0.4f;

        internal static bool StayTogether(float distanceSquared, float radius, bool commonEnemy) =>
            commonEnemy && distanceSquared <= 4f * radius * radius;
    }

    // GoAroundParty normally chooses a point 1.15 joining radii away. Keep native path validation.
    [HarmonyPatch(typeof(MobilePartyAi), "GetDefendingPosition")]
    internal static class RoyalArmySupportPositionPatch
    {
        private static void Prefix(MobileParty ____mobileParty, ref float __2)
        {
            if (RoyalArmyFormation.SupportedLeader(____mobileParty) != null)
                __2 = RoyalArmyFormation.FormationRadius(Campaign.Current.Models.EncounterModel.GetEncounterJoiningRadius);
        }
    }

    [HarmonyPatch(typeof(DefaultMobilePartyAIModel), "GetBestInitiativeBehavior")]
    internal static class RoyalArmySupportInitiativePatch
    {
        private static void Postfix(MobileParty __0, ref AiBehavior __1, ref MobileParty __2, ref float __3)
        {
            if (__1 != AiBehavior.FleeToPoint && __1 != AiBehavior.FleeToGate && __1 != AiBehavior.FleeToParty) return;
            var other = RoyalArmyFormation.SupportedLeader(__0);
            if (other == null || __2?.MapFaction == null || !RoyalArmyFormation.StayTogether(
                __0.Position.DistanceSquared(other.Position), Campaign.Current.Models.EncounterModel.GetEncounterJoiningRadius,
                other.MapFaction.IsAtWarWith(__2.MapFaction))) return;

            // Fall back to the standing order, not an independent attack on the besiegers.
            __1 = AiBehavior.None;
            __2 = null;
            __3 = 0f;
        }
    }

    // Native CheckArmyDispersion still handles starvation, cohesion and the end of war.
    [HarmonyPatch(typeof(Army), "CheckInactivity")]
    internal static class RoyalArmyDutyInactivityPatch
    {
        private static bool Prefix(Army __instance)
        {
            var order = Campaign.Current?.GetCampaignBehavior<RoyalArmyOrdersBehavior>()?.Find(__instance);
            if (order?.IsDefensive != true) return true;
            var leader = __instance.LeaderParty;
            if (order.IsSupport)
                return leader.DefaultBehavior != order.Movement || leader.TargetParty != order.SupportedArmy.LeaderParty;
            return !(leader.CurrentSettlement == order.Target ||
                (leader.DefaultBehavior == order.Movement && leader.TargetSettlement == order.Destination));
        }
    }

    [HarmonyPatch(typeof(GarrisonTroopsCampaignBehavior), "ManageGarrisonForArmy")]
    internal static class RoyalArmyReinforcementPatch
    {
        private static bool Prefix(MobileParty __0, Settlement __1, ref Settlement ____newlyConqueredFortification)
        {
            if (__0?.Army == null) return true;
            var order = Campaign.Current?.GetCampaignBehavior<RoyalArmyOrdersBehavior>()?.Find(__0.Army);
            if (order?.Command != RoyalCommand.Reinforce || order.Target != __1) return true;
            // Preserve native bookkeeping, but neither donate troops nor take them from the garrison.
            if (____newlyConqueredFortification == __1) ____newlyConqueredFortification = null;
            return false;
        }
    }
}
