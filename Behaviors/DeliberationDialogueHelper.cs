using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    internal static class DeliberationDialogueHelper
    {
        internal const int PageSize = 4;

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
