using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace BellumCivile.Patches
{
    /// <summary>
    /// Converts the kingdom menu's "keep all holdings" departure into Bellum's independence
    /// civil war before vanilla can detach the player as a kingdomless clan.
    /// </summary>
    [HarmonyPatch(typeof(KingdomManagementVM), "OnConfirmLeaveKingdomWithOption")]
    internal static class PlayerLandedSecessionPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(KingdomManagementVM __instance, List<InquiryElement> obj)
        {
            string selectedOption = obj?.FirstOrDefault()?.Identifier as string;
            if (selectedOption != "keep")
                return true;

            Clan player = Clan.PlayerClan;
            var block = player?.IsUnderMercenaryService != true && player?.Fiefs.Any(f => f.IsTown || f.IsCastle) == true
                ? Campaign.Current?.GetCampaignBehavior<FactionManagerBehavior>()?.CivilWarGraceBlock(player.Kingdom) : null;
            if (block != null)
            {
                BellumCivileNotifications.ShowPersonal(block, BellumNotificationColors.Warning);
                return false;
            }
            if (!WarPeaceRevampBehavior.IsRevampEnabled()) return true;

            // Never detach a second time if the political checks or realm transition failed.
            if (!WarPeaceRevampBehavior.TryStartPlayerLandedSecession(out TextObject reason))
            {
                BellumCivileNotifications.ShowPersonal(reason, BellumNotificationColors.Warning);
                return false;
            }

            __instance.ExecuteClose();
            return false;
        }
    }

    // A caller outside the kingdom menu can invoke the native action directly. Check
    // before it clears the clan's kingdom: the adoption callback runs after detachment.
    [HarmonyPatch(typeof(ChangeKingdomAction), "ApplyInternal")]
    internal static class PlayerSecessionActionPatch
    {
        private static bool Prefix(Clan clan, ChangeKingdomAction.ChangeKingdomActionDetail detail)
        {
            if (detail != ChangeKingdomAction.ChangeKingdomActionDetail.LeaveWithRebellion
                || clan == null || clan != Clan.PlayerClan || clan.IsUnderMercenaryService
                || !WarPeaceRevampBehavior.IsRevampEnabled() || !clan.Fiefs.Any(f => f.IsTown || f.IsCastle))
                return true;

            var block = WarPeaceRevampBehavior.PlayerSecessionBlock(clan);
            if (block == null) return true;
            BellumCivileNotifications.ShowPersonal(block, BellumNotificationColors.Warning);
            return false;
        }
    }

    [HarmonyPatch(typeof(KingdomManagementVM), "ExecuteKingdomAction")]
    internal static class PlayerSecessionOptionPatch
    {
        private static InquiryElement DescribeOption(InquiryElement option)
        {
            if (option.Identifier as string != "keep" || !option.IsEnabled || !WarPeaceRevampBehavior.IsRevampEnabled())
                return option;

            var block = WarPeaceRevampBehavior.PlayerSecessionBlock(Clan.PlayerClan);
            var hint = block ?? new TextObject("{=BC_Secession_KeepHint}Renounce your oath and keep your lands. Your former liege will wage war upon you, and the nobles of the realm will resent your betrayal. Your house will stand alone.");
            return new InquiryElement(option.Identifier, option.Title, option.ImageIdentifier, block == null, hint.ToString());
        }

        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var describe = AccessTools.Method(typeof(PlayerSecessionOptionPatch), nameof(DescribeOption));
            foreach (var instruction in instructions)
            {
                yield return instruction;
                if (instruction.opcode == OpCodes.Newobj && instruction.operand is ConstructorInfo ctor
                    && ctor.DeclaringType == typeof(InquiryElement))
                    yield return new CodeInstruction(OpCodes.Call, describe);
            }
        }
    }
}
