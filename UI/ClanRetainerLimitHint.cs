using System.Collections.Generic;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.Prefabs2;
using Bannerlord.UIExtenderEx.ViewModels;
using BellumCivile.Patches;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection.ClanManagement.Categories;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace BellumCivile.ViewModelMixin
{
    [ViewModelMixin("RefreshValues", true)]
    internal sealed class ClanRetainerLimitMixin : BaseViewModelMixin<ClanMembersVM>
    {
        private HintViewModel _hint;

        public ClanRetainerLimitMixin(ClanMembersVM vm) : base(vm) { }

        internal static TextObject LimitText(Clan clan, ClanMembersVM roster) =>
            new TextObject("{=BC_ClanRoster_CompanionLimit}Companion slots used: {USED}/{LIMIT}{newline}Outside the companion limit: {EXTRA}{newline}{newline}Children born to your retainers do not use companion slots.")
                .SetTextVariable("USED", clan.Companions.Count)
                .SetTextVariable("LIMIT", clan.CompanionLimit)
                .SetTextVariable("EXTRA", ClanMemberHouseholdPatch.OutsideLimit(clan, roster))
                .SetTextVariable("newline", "\n");

        [DataSourceMethod]
        public void ExecuteBeginRetainerLimitHint()
        {
            var clan = Clan.PlayerClan;
            if (!HouseholdMembership.Supports(clan)) return;
            _hint = new HintViewModel(LimitText(clan, ViewModel));
            _hint.ExecuteBeginHint();
        }

        [DataSourceMethod]
        public void ExecuteEndRetainerLimitHint() => _hint?.ExecuteEndHint();
    }

    [PrefabExtension("ClanMembers", "descendant::PartyHeaderToggleWidget[@Id='CompanionsToggleButton']")]
    internal sealed class ClanRetainerLimitExtension : PrefabExtensionSetAttributePatch
    {
        public override List<Attribute> Attributes => new List<Attribute>
        {
            new Attribute("Command.HoverBegin", nameof(ClanRetainerLimitMixin.ExecuteBeginRetainerLimitHint)),
            new Attribute("Command.HoverEnd", nameof(ClanRetainerLimitMixin.ExecuteEndRetainerLimitHint))
        };
    }
}
