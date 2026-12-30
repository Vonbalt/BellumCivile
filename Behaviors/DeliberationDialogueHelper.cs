using System;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Conversation;
using TaleWorlds.CampaignSystem.Conversation.Persuasion;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    internal static class DeliberationDialogueHelper
    {
        internal const int PageSize = 4;

        // As in vanilla courtship, keep persuasion alive for the reaction. Ending it in the
        // same sentence as the roll makes the conversation UI discard the result animation.
        internal static string AddFinalReaction(CampaignGameStarter starter, string answer, Func<bool> exhausted,
            bool personal = false)
        {
            string verdict = answer + "_verdict";
            starter.AddDialogLine(answer + "_reaction", answer, verdict, "{=!}{BC_FINAL_ARGUMENT}", () =>
            {
                if (!ConversationManager.GetPersuasionIsActive()
                    || !(ConversationManager.GetPersuasionProgressSatisfied() || exhausted())) return false;
                var last = ConversationManager.GetPersuasionChosenOptions()?.LastOrDefault();
                if (last == null) return false;
                MBTextManager.SetTextVariable("BC_FINAL_ARGUMENT", new TextObject(Reaction(last.Item2, personal)));
                return true;
            }, null, 125);
            return verdict;
        }

        // React to this argument, not to the entire negotiation. A good last argument can
        // still fall short of the goal, or a companion can be persuaded but decline marriage.
        private static string Reaction(PersuasionOptionResult result, bool personal)
        {
            switch (result)
            {
                case PersuasionOptionResult.CriticalSuccess:
                    return personal ? "{=BC_Argument_Warm}I've long wanted to hear you say that."
                        : "{=BC_Argument_Strong}Now there's a point I hadn't considered.";
                case PersuasionOptionResult.Success:
                    return personal ? "{=BC_Argument_Kind}I'm glad you told me that."
                        : "{=BC_Argument_Fair}Aye, there's some truth in that.";
                case PersuasionOptionResult.CriticalFailure:
                    return personal ? "{=BC_Argument_Hurt}Of all people, I never thought to hear that from you."
                        : "{=BC_Argument_Offended}You do your cause little good by speaking so.";
                default:
                    return personal ? "{=BC_Argument_Unsure}I wish I could see it as you do."
                        : "{=BC_Argument_Doubt}I have my doubts about that.";
            }
        }

        // The dialogue UI displays any non-null hint, even on a clickable option.
        internal static bool Clickable(bool enabled, out TextObject hint, string disabledReason = "{=9ACJsI6S}Blocked")
        {
            hint = enabled ? null : new TextObject(disabledReason);
            return enabled;
        }

        internal static bool IsConversationInArmy(Hero target)
        {
            return target?.PartyBelongedTo?.Army != null
                || MobileParty.MainParty?.Army != null;
        }
    }
}
