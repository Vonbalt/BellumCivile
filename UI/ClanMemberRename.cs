using System;
using System.Collections.Generic;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.Prefabs2;
using Bannerlord.UIExtenderEx.ViewModels;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection;
using TaleWorlds.CampaignSystem.ViewModelCollection.ClanManagement;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace BellumCivile.ViewModelMixin
{
    [ViewModelMixin("RefreshValues", true)]
    internal sealed class ClanMemberRenameMixin : BaseViewModelMixin<ClanLordItemVM>
    {
        public ClanMemberRenameMixin(ClanLordItemVM vm) : base(vm) { }

        private static bool OwnCompanion(Hero hero) => hero?.CompanionOf != null && hero.IsPlayerCompanion
            && hero.IsAlive && !hero.IsDisabled;

        [DataSourceProperty]
        public bool CanRenameClanMember => ViewModel.IsFamilyMember || OwnCompanion(ViewModel.GetHero());

        [DataSourceMethod]
        public void ExecuteRenameClanMember()
        {
            var row = ViewModel;
            var hero = row.GetHero();
            if (!OwnCompanion(hero))
            {
                if (row.IsFamilyMember) row.ExecuteRename();
                return;
            }

            // Hero.Name includes the current honorific. Edit only the saved, untitled name.
            var original = AccessTools.Field(typeof(Hero), "_name")?.GetValue(hero) as TextObject;
            var commit = AccessTools.Method(typeof(ClanLordItemVM), "OnNamingHeroOver", new[] { typeof(string) });
            if (commit == null)
            {
                row.ExecuteRename();
                return;
            }

            string current = original?.ToString() ?? string.Empty;
            var rename = AccessTools.MethodDelegate<Action<string>>(commit, row);
            InformationManager.ShowTextInquiry(new TextInquiryData(
                new TextObject("{=2lFwF07j}Change Name").ToString(), string.Empty, true, true,
                GameTexts.FindText("str_done").ToString(), GameTexts.FindText("str_cancel").ToString(),
                name =>
                {
                    if (name == current || row.GetHero() != hero || !OwnCompanion(hero)) return;
                    rename(name);
                    // Vanilla sets the row to the typed text, bypassing the title display until refresh.
                    row.Name = hero.Name.ToString();
                }, null, textCondition: CampaignUIHelper.IsStringApplicableForHeroName, defaultInputText: current));
        }
    }

    [PrefabExtension("ClanMembers", "descendant::ButtonWidget[@Id='ChangeNameButton']")]
    internal sealed class ClanMemberRenameButton : PrefabExtensionSetAttributePatch
    {
        public override List<Attribute> Attributes => new List<Attribute>
        {
            new Attribute("IsEnabled", "@" + nameof(ClanMemberRenameMixin.CanRenameClanMember)),
            new Attribute("Command.Click", nameof(ClanMemberRenameMixin.ExecuteRenameClanMember))
        };
    }

    [PrefabExtension("ClanMembers", "descendant::ButtonWidget[@Id='ChangeNameButton']/Children/BrushWidget")]
    internal sealed class ClanMemberRenameFeather : PrefabExtensionSetAttributePatch
    {
        public override List<Attribute> Attributes => new List<Attribute>
        {
            new Attribute("IsVisible", "@" + nameof(ClanMemberRenameMixin.CanRenameClanMember))
        };
    }
}
