using System.Collections.Generic;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.BarterSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.CampaignBehaviors.BarterBehaviors;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.Localization;

namespace BellumCivile.Patches
{
    // Only the disposable escort is restricted. A minority regent still
    // governs a real house and must be able to act for the ward.
    [HarmonyPatch]
    internal static class DynastyCaretakerPatch
    {
        internal static bool IsEscort(Clan clan) =>
            clan?.StringId?.StartsWith("bc_dynasty_escort", System.StringComparison.Ordinal) == true
            && CrownAccessionBehavior.Instance?.IsCaretakerHouse(clan) == true;

        private static TextObject Reason() =>
            new TextObject("{=BC_Dynasty_Restricted}A caretaker cannot swear an oath, take lands or claim a crown.");

        [HarmonyPostfix]
        [HarmonyPatch(typeof(LordConversationsCampaignBehavior), "conversation_player_is_offering_mercenary_on_clickable_condition")]
        private static void Contract(ref bool __result, ref TextObject __0) => Service(ref __result, ref __0);

        [HarmonyPostfix]
        [HarmonyPatch(typeof(LordConversationsCampaignBehavior), "conversation_player_is_offering_vassalage_on_clickable_condition")]
        private static void Service(ref bool __result, ref TextObject __0)
        {
            if (!IsEscort(Clan.PlayerClan)) return;
            __result = false;
            __0 = Reason();
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(VassalAndMercenaryOfferCampaignBehavior), "CanPlayerClanReceiveMercenaryOffer")]
        private static void MercenaryInvitation(ref bool __result) => Invitation(ref __result);

        [HarmonyPostfix]
        [HarmonyPatch(typeof(VassalAndMercenaryOfferCampaignBehavior), "CanPlayerClanReceiveVassalOffer")]
        private static void Invitation(ref bool __result)
        {
            if (__result && IsEscort(Clan.PlayerClan)) __result = false;
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(EncounterGameMenuBehavior), "game_menu_town_town_besiege_on_condition")]
        private static void Besiege(MenuCallbackArgs __0, bool __result)
        {
            if (!__result || !IsEscort(Clan.PlayerClan)) return;
            __0.IsEnabled = false;
            __0.Tooltip = Reason();
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(FiefBarterBehavior), nameof(FiefBarterBehavior.CheckForBarters))]
        private static bool FiefTrade(BarterData __0) =>
            !IsEscort(__0?.OffererHero?.Clan) && !IsEscort(__0?.OtherHero?.Clan);

        [HarmonyPostfix]
        [HarmonyPatch(typeof(DefaultKingdomCreationModel), nameof(DefaultKingdomCreationModel.IsPlayerKingdomCreationPossible))]
        private static void Crown(ref bool __result, ref List<TextObject> __0)
        {
            if (!IsEscort(Clan.PlayerClan)) return;
            __result = false;
            __0 = new List<TextObject> { Reason() };
        }

        // Recheck at commitment for offers or grants queued before a switch.
        // Leaving a realm and relinquishing property must remain possible.
        [HarmonyPrefix]
        [HarmonyPatch(typeof(ChangeKingdomAction), "ApplyInternal")]
        private static bool Join(Clan __0, Kingdom __1) => __1 == null || !IsEscort(__0);

        [HarmonyPrefix]
        [HarmonyPatch(typeof(KingdomManager), nameof(KingdomManager.CreateKingdom))]
        private static bool Found(Clan founderClan) => !IsEscort(founderClan);

        [HarmonyPrefix]
        [HarmonyPatch(typeof(ChangeOwnerOfSettlementAction), "ApplyInternal")]
        private static bool Grant(Hero newOwner) => !IsEscort(newOwner?.Clan);
    }
}
