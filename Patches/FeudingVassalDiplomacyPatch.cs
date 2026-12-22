using System;
using System.Linq;
using BellumCivile.Behaviors;
using BellumCivile.WarPeace;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.CampaignSystem.ViewModelCollection;
using TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement.Diplomacy;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace BellumCivile.Patches
{
    [HarmonyPatch(typeof(KingdomDiplomacyVM), "OnSetWarItem")]
    internal static class FeudingVassalPeacePatch
    {
        private static bool Prefix(KingdomDiplomacyVM __instance, KingdomWarItemVM item)
        {
            if (!(item?.Faction1 is Kingdom source) || !(item.Faction2 is Kingdom target)
                || !FeudingVassals.ExternalPair(source, target)) return true;
            var reason = new TextObject("{=BC_Feud_NoSeparatePeace}Only the liege can settle this war. Negotiate peace with {REALM}.")
                .SetTextVariable("REALM", FeudingVassals.Realm(target).Name);
            if (FeudingVassals.IsShell(source)) reason = FeudingVassalDiplomacyPatch.Unavailable();
            __instance.Actions.Add(new KingdomDiplomacyProposalActionItemVM(
                new TextObject("{=BC_Diplomacy_NegotiatePeace}Negotiate Peace"), reason, 0, false, reason, () => { }));
            return false;
        }
    }

    // The entry stays visible, but the proposal, price, support and ballot all
    // concern the actual liege. Do not offer trade or alliance with a shell.
    [HarmonyPatch(typeof(KingdomDiplomacyVM), "OnSetPeaceItem")]
    internal static class FeudingVassalDiplomacyPatch
    {
        private static bool Prefix(KingdomDiplomacyVM __instance, KingdomTruceItemVM item,
            Action<KingdomDecision> ____forceDecision)
        {
            var source = item?.Faction1 as Kingdom;
            var target = item?.Faction2 as Kingdom;
            if (!FeudingVassals.IsShell(target) && !FeudingVassals.IsShell(source)) return true;
            var parent = FeudingVassals.Current.Parent(target);
            var enabled = CanPropose(source, target, parent, out var decision, out var reason);
            var description = parent?.Leader == null || target?.RulingClan == null || source == parent
                ? Unavailable() : Warning(target, parent);
            if (enabled && WarPeaceRevampBehavior.IsRevampEnabled())
                description = new TextObject("{=BC_Feud_WarSupport}{WARNING} Council support: {SUPPORT}.")
                    .SetTextVariable("WARNING", description)
                    .SetTextVariable("SUPPORT", WarDeclarationCouncilService.GetSupportLabel(
                        WarDeclarationCouncilService.EvaluatePreliminary(decision).Tally));
            __instance.Actions.Add(new KingdomDiplomacyProposalActionItemVM(
                new TextObject("{=BC_Diplomacy_DeclareWar}Declare War"), description,
                decision?.GetProposalInfluenceCost() ?? 0, enabled, reason,
                () => Confirm(source, target, parent, ____forceDecision)));
            return false;
        }

        internal static TextObject Unavailable() => new TextObject(
            "{=BC_Feud_ForeignAffairs}The liege conducts foreign affairs on behalf of these houses.");

        private static TextObject Warning(Kingdom target, Kingdom parent) =>
            new TextObject("{=BC_Feud_WarWarning}Despite its private quarrel, {HOUSE} remains sworn to {RULER}. To attack this house is to declare war on {REALM} and all its vassals.")
                .SetTextVariable("HOUSE", target.RulingClan.Name)
                .SetTextVariable("RULER", parent.Leader.Name)
                .SetTextVariable("REALM", parent.Name);

        private static bool CanPropose(Kingdom source, Kingdom target, Kingdom parent,
            out DeclareWarDecision decision, out TextObject reason)
        {
            reason = Unavailable();
            decision = null;
            if (source == null || source != Clan.PlayerClan?.Kingdom || source == parent
                || parent?.Leader == null || target?.RulingClan == null || parent.IsEliminated
                || FeudingVassals.Current.Parent(target) != parent || source.IsAtWarWith(parent)
                || BellumKingdomVisibilityHelper.IsTemporaryBellumKingdom(source)
                || ClientKingdomBehavior.Instance?.IsClientKingdom(source) == true
                || ClientKingdomBehavior.Instance?.BlocksWarAgainstClient(source, parent) == true
                || source.IsAllyWith(parent) || source.UnresolvedDecisions.Any(d => d is DeclareWarDecision)) return false;
            decision = new DeclareWarDecision(Clan.PlayerClan, parent);
            if (!CampaignUIHelper.GetMapScreenActionIsEnabledWithReason(out reason)) return false;
            if (Clan.PlayerClan.IsUnderMercenaryService)
            {
                reason = GameTexts.FindText("str_cannot_propose_war_truce_while_mercenary");
                return false;
            }
            if (decision.GetProposalInfluenceCost() > Clan.PlayerClan.Influence)
            {
                reason = GameTexts.FindText("str_warning_you_dont_have_enough_influence");
                return false;
            }
            if (WarPeaceRevampBehavior.IsRevampEnabled())
            {
                var fronts = WarFrontReadinessService.Assess(source, parent);
                if (!fronts.CanPropose(Clan.PlayerClan))
                {
                    reason = ForeignPolicyDiplomacyButtonPatch.GetThirdFrontDisabledReason(fronts.ExistingForeignWarCount);
                    return false;
                }
            }
            return Campaign.Current.Models.KingdomDecisionPermissionModel.IsWarDecisionAllowedBetweenKingdoms(source, parent, out reason)
                && decision.CanMakeDecision(out reason, includeReason: true);
        }

        internal static void Confirm(Kingdom source, Kingdom target, Kingdom parent, Action<KingdomDecision> forceDecision)
        {
            if (!CanPropose(source, target, parent, out _, out var reason))
            {
                InformationManager.DisplayMessage(new InformationMessage((reason ?? Unavailable()).ToString()));
                return;
            }
            InformationManager.ShowInquiry(new InquiryData(
                new TextObject("{=BC_Feud_WarTitle}A Declaration of War").ToString(), Warning(target, parent).ToString(),
                true, true, new TextObject("{=BC_Feud_WarProceed}Proceed").ToString(),
                new TextObject("{=BC_UI_Cancel}Cancel").ToString(), () =>
                {
                    if (!CanPropose(source, target, parent, out var decision, out var blocked))
                    {
                        InformationManager.DisplayMessage(new InformationMessage((blocked ?? Unavailable()).ToString()));
                        return;
                    }
                    source.AddDecision(decision);
                    if (source.UnresolvedDecisions.Contains(decision)) forceDecision?.Invoke(decision);
                }, null));
        }
    }
}
