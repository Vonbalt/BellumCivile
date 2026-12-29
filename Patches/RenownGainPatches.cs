using System;
using System.Collections.Generic;
using System.Reflection;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.TournamentGames;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace BellumCivile.Patches
{
    // These calls set up a starting position or promise an exact amount. They
    // are not gameplay rewards, even though the game uses AddRenown for them.
    [HarmonyPatch]
    internal static class FixedRenownPatch
    {
        [ThreadStatic] internal static bool Active;

        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(CampaignAdvancedStartingPlayerOptionsCampaignBehavior), "EnsureMinimumClanTier");
            yield return AccessTools.Method(typeof(TournamentCampaignBehavior), "InitializeTournamentLeaderboard");
            yield return AccessTools.Method(typeof(RebellionsCampaignBehavior), "CreateRebelPartyAndClan");
            yield return AccessTools.Method(typeof(TaleWorlds.CampaignSystem.CharacterCreationContent.CharacterCreationContent), "ApplySkillAndAttributeEffects");
            yield return AccessTools.Method(typeof(CampaignCheats), "AddRenown");
            yield return AccessTools.Method(typeof(SandBox.Add100RenownCheat), "ExecuteCheat");
        }

        private static void Prefix(out bool __state)
        {
            __state = Active;
            Active = true;
        }

        private static void Finalizer(bool __state) => Active = __state;

        internal static void Transfer(Hero recipient, float paid)
        {
            Prefix(out bool previous);
            try { GainRenownAction.Apply(recipient, paid, true); }
            finally { Active = previous; }
        }
    }

    // GainRenownAction calls Clan.AddRenown and then publishes the amount as
    // an integer. Scale before both, consuming the exemption on the first write
    // so unrelated awards from tier-change listeners still work normally.
    [HarmonyPatch(typeof(GainRenownAction), "ApplyInternal")]
    internal static class RenownActionGainPatch
    {
        internal struct Award
        {
            internal Hero Hero;
            internal Clan Pending;
            internal float Amount;
        }

        [ThreadStatic] internal static Award Current;

        private static void Prefix(Hero __0, ref float __1, out Award __state)
        {
            __state = Current;
            Current = default;
            if (FixedRenownPatch.Active || __0 == null || !(__1 > 0f)) return;
            float amount = DynamicRenownBehavior.Earned(__0.Clan, __1);
            if (amount == __1) return;
            __1 = amount;
            Current = new Award { Hero = __0, Pending = __0.Clan, Amount = amount };
        }

        private static void Finalizer(Award __state) => Current = __state;
    }

    [HarmonyPatch(typeof(Clan), nameof(Clan.AddRenown))]
    internal static class ClanRenownGainPatch
    {
        private static void Prefix(Clan __instance, ref float __0)
        {
            if (RenownActionGainPatch.Current.Pending == __instance)
                RenownActionGainPatch.Current.Pending = null;
            else if (!FixedRenownPatch.Active)
                __0 = DynamicRenownBehavior.Earned(__instance, __0);
            else if (__instance.IsRebelClan && __instance.Renown == 0f && __0 > 0f
                && Campaign.Current.Models.ClanTierModel is BellumClanTierModel model && model.Custom)
            {
                // The settlement rebellion grants 200-299 outright after assigning a tier.
                // It must not promote a brand-new house on a cheaper custom scale.
                int tier = __instance.Tier;
                __0 = Math.Max(__0, model.GetRequiredRenownForTier(tier));
                if (tier < model.MaxClanTier) __0 = Math.Min(__0, model.GetRequiredRenownForTier(tier + 1) - 1);
            }
        }

        private static void Postfix(Clan __instance, float __0)
        {
            // Recovery within a tier does not raise a native tier-change event.
            if (__0 > 0f) DynamicRenownBehavior.Current?.CheckRecovery(__instance);
        }
    }

    [HarmonyPatch(typeof(SandBox.CampaignBehaviors.DefaultNotificationsCampaignBehavior), "OnRenownGained")]
    internal static class FractionalRenownNoticePatch
    {
        private static bool Prefix(Hero __0, int __1, bool __2)
        {
            var award = RenownActionGainPatch.Current;
            if (__2 || award.Hero != __0 || award.Amount == __1 || __0.Clan != Clan.PlayerClan) return true;
            var party = __0.PartyBelongedTo;
            var text = GameTexts.FindText(party == null ? "str_clan_gained_renown" : "str_party_gained_renown");
            if (party != null) text.SetTextVariable("PARTY", party.Name);
            text.SetTextVariable("CLAN", __0.Clan.Name);
            text.SetTextVariable("NEW_RENOWN", __0.Clan.Renown.ToString("0.###"));
            text.SetTextVariable("AMOUNT_TO_ADD", award.Amount.ToString("0.###"));
            MBInformationManager.AddQuickInformation(text);
            return false;
        }
    }

    [HarmonyPatch(typeof(TournamentGame), nameof(TournamentGame.TournamentWinRenown), MethodType.Getter)]
    internal static class TournamentRenownPreviewPatch
    {
        private static void Postfix(ref float __result) =>
            __result = DynamicRenownBehavior.Earned(Clan.PlayerClan, __result);
    }

    [HarmonyPatch(typeof(PlayerEncounter), nameof(PlayerEncounter.GetBattleRewards))]
    internal static class BattleRenownPreviewPatch
    {
        internal static void Postfix(ref ExplainedNumber __0)
        {
            float original = __0.ResultNumber;
            float reward = DynamicRenownBehavior.Earned(Clan.PlayerClan, original);
            if (original == reward) return;
            // A struct copy still shares the battle's list of explanation lines.
            var label = new TextObject("{=BC_Renown_BattleReward}Battle renown");
            var preview = new ExplainedNumber(__0.IncludeDescriptions ? 0f : original, true, label);
            if (__0.IncludeDescriptions) preview.AddFromExplainedNumber(__0, label);
            preview.Add(reward - original, new TextObject("{=BC_MCM_RenownGain}Renown Gain Multiplier (%)"));
            __0 = preview;
        }
    }
}
