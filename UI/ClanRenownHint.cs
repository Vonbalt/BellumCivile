using System;
using System.Collections.Generic;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.Prefabs2;
using Bannerlord.UIExtenderEx.ViewModels;
using BellumCivile.Behaviors;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection;
using TaleWorlds.CampaignSystem.ViewModelCollection.ClanManagement;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace BellumCivile.ViewModelMixin
{
    [ViewModelMixin("RefreshValues", true)]
    internal sealed class ClanRenownMixin : BaseViewModelMixin<ClanManagementVM>
    {
        public ClanRenownMixin(ClanManagementVM vm) : base(vm)
        {
            if (!BellumCivileOptions.DynamicRenown && BellumCivileOptions.TierSettings == null) return;
            vm.CurrentRenownOverPreviousTier = Math.Max(0, vm.CurrentRenownOverPreviousTier);
            vm.RenownHint = new BasicTooltipViewModel(() =>
            {
                Clan clan = Clan.PlayerClan;
                var rows = CampaignUIHelper.GetClanRenownTooltip(clan);
                AddStanding(rows, clan, DynamicRenownBehavior.Current);
                return rows;
            });
        }

        [DataSourceProperty]
        public Color ClanStandingColor => DynamicRenownBehavior.Current?.IsDeclining(Clan.PlayerClan, out _) == true
            ? Colors.Red : Color.ConvertStringToColor("#DDC3A1FF");

        internal static void AddStanding(List<TooltipProperty> rows, Clan clan, DynamicRenownBehavior behavior)
        {
            if (behavior == null || !BellumCivileOptions.DynamicRenown || clan.Tier <= DynamicRenownBehavior.LowestTier(clan)) return;
            int minimum = DynamicRenownBehavior.Threshold(clan);
            int i = Math.Min(rows.Count, 1);
            rows.Insert(i++, new TooltipProperty(new TextObject("{=BC_Renown_Minimum}Minimum for this tier:").ToString(), minimum.ToString(), 0));
            if (!behavior.IsDeclining(clan, out CampaignTime deadline)) return;
            rows.Insert(i++, new TooltipProperty(new TextObject("{=BC_Renown_Decline}Reputation in Decline").ToString(),
                string.Empty, -1, false, TooltipProperty.TooltipPropertyFlags.Title));
            var warning = new TextObject("{=BC_Renown_Deadline}Earn {AMOUNT} more renown by {DATE} to keep your clan tier. Days left: {DAYS}.")
                .SetTextVariable("AMOUNT", (int)Math.Ceiling(minimum - clan.Renown))
                .SetTextVariable("DATE", deadline.ToString())
                .SetTextVariable("DAYS", (int)Math.Max(0, Math.Ceiling((deadline - CampaignTime.Now).ToDays)));
            rows.Insert(i, new TooltipProperty(string.Empty, warning.ToString(), -1, false, TooltipProperty.TooltipPropertyFlags.MultiLine));
        }
    }

    [PrefabExtension("ClanScreen", "descendant::TextWidget[@Text='@CurrentRenownText']")]
    internal sealed class ClanRenownExtension : PrefabExtensionSetAttributePatch
    {
        public override List<Attribute> Attributes => new List<Attribute>
        {
            new Attribute("Brush.FontColor", "@" + nameof(ClanRenownMixin.ClanStandingColor))
        };
    }
}
