using System;
using System.Collections.Generic;
using BellumCivile.Patches;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    internal static class PlayerEscalationInquiry
    {
        internal static bool CanShow()
        {
            var map = Game.Current?.GameStateManager?.ActiveState as MapState;
            return map != null && !map.AtMenu && !map.MapConversationActive && !map.IsSimulationActive
                && map.NextIncident == null && Campaign.Current?.CurrentMenuContext == null
                && Hero.OneToOneConversationHero == null && Hero.MainHero?.IsAlive == true
                && !InformationManager.IsAnyInquiryActive() && ConflictOutcomeBehavior.Current?.HasPending != true;
        }

        internal static void Show(TextObject title, TextObject body, TextObject advance, TextObject abandon, Action<bool> answer)
        {
            bool answered = false;
            void Answer(bool proceed)
            {
                if (answered) return;
                answered = true;
                answer(proceed);
            }

            if (RestitutionInquiryExitPatch.IsAvailable)
            {
                InformationManager.ShowInquiry(new ExplicitChoiceInquiryData(title.ToString(), body.ToString(),
                    advance.ToString(), abandon.ToString(), () => Answer(true), () => Answer(false)), true);
                return;
            }

            // Keep Escape from acting as a vote to abandon even if the native popup hotkey patch is unavailable.
            var choices = new List<InquiryElement>
            {
                new InquiryElement(true, advance.ToString(), null),
                new InquiryElement(false, abandon.ToString(), null)
            };
            MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(title.ToString(), body.ToString(),
                choices, false, 1, 1, new TextObject("{=BC_UI_Confirm}Confirm").ToString(), "",
                selected =>
                {
                    if (selected?.Count == 1 && choices.Contains(selected[0]) && selected[0].Identifier is bool proceed)
                        Answer(proceed);
                }, null), true);
        }
    }

    public partial class FactionManagerBehavior
    {
        internal void TryShowPlayerUltimatumChoice(FactionObject faction)
        {
            if (!PlayerEscalationInquiry.CanShow() || !CanDisbandPlayerConspiracy(faction)
                || !faction.AwaitingPlayerEscalation || !faction.CanTriggerUltimatum(out _)) return;

            var body = new TextObject("{=BC_RebelEscalation_Body}The lords who pledged themselves to {FACTION} will wait no longer. Lay your demands before the Crown, or send them home and risk their resentment.")
                .SetTextVariable("FACTION", faction.GetDisplayName());
            PlayerEscalationInquiry.Show(new TextObject("{=BC_RebelEscalation_Title}The Lords Demand an Answer"), body,
                new TextObject("{=BC_RebelEscalation_Issue}Issue the ultimatum"),
                new TextObject("{=BC_RebelEscalation_Abandon}Abandon the plot"), proceed =>
                {
                    if (!CanDisbandPlayerConspiracy(faction) || !faction.AwaitingPlayerEscalation) return;
                    if (proceed) faction.TriggerUltimatum();
                    else TryDisbandPlayerConspiracy(faction);
                });
        }

        internal bool CanDisbandPlayerConspiracy(FactionObject faction)
        {
            Clan player = Clan.PlayerClan;
            return faction != null && player != null && faction.Leader == player && faction.ParentKingdom != null
                && !faction.ParentKingdom.IsEliminated && player.Kingdom == faction.ParentKingdom
                && faction.ParentKingdom.RulingClan != player && !faction.IsIdeology
                && !faction.IsCommittedCrownChallenge && !faction.HasTrackedRebelKingdom && !faction.IsCivilWarActive()
                && !CivilWarConflictBehavior.IsFactionTransferPending(faction) && _activeFactions.Contains(faction);
        }

        internal bool TryDisbandPlayerConspiracy(FactionObject faction)
        {
            if (!CanDisbandPlayerConspiracy(faction)) return false;
            string name = faction.GetDisplayName().ToString();
            foreach (Clan member in faction.Members)
            {
                if (member != Clan.PlayerClan && member?.Leader != null)
                    RelationMemoryService.ApplyChange(Hero.MainHero, member.Leader, -10, true,
                        RelationMemorySources.AbandonedMyCause, 10f, RelationMemoryScope.House, name);
            }
            RemoveFaction(faction);
            BellumCivileNotifications.ShowPersonal(new TextObject("{=BC_UI_Msg_Disbanded}You have disbanded the {FACTION_NAME}.")
                .SetTextVariable("FACTION_NAME", name), BellumNotificationColors.Danger);
            return true;
        }
    }
}
