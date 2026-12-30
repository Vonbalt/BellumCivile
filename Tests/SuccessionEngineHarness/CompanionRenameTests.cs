using System;
using BellumCivile.Behaviors;
using BellumCivile.Patches;
using BellumCivile.ViewModelMixin;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection.ClanManagement;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

internal static partial class LordshipTests
{
    private static void CheckCompanionRename(Action<bool, string> check, Harmony harmony, Hero hero)
    {
        var oldPlayer = _player;
        var oldTitles = FeudalTitleBehavior.Instance;
        var textField = AccessTools.Field(typeof(GameTexts), "_gameTextManager");
        var oldTexts = textField.GetValue(null);
        var employer = AccessTools.Field(typeof(Hero), "_companionOf");
        var oldName = (TextObject)AccessTools.Field(typeof(Hero), "_name").GetValue(hero);
        var oldFirstName = hero.FirstName;
        var nameGetter = AccessTools.PropertyGetter(typeof(Hero), "Name");
        var mockName = AccessTools.Method(typeof(LordshipTests), nameof(Name));
        TextInquiryData prompt = null;
        void Capture(TextInquiryData inquiry, bool pause, bool priority) => prompt = inquiry;
        InformationManager.OnShowTextInquiry += Capture;
        try
        {
            var texts = new GameTextManager();
            texts.AddGameText("str_done").AddVariation("Done");
            texts.AddGameText("str_cancel").AddVariation("Cancel");
            texts.AddGameText("str_generic_character_name").AddVariation("{CHARACTER_NAME}");
            texts.AddGameText("str_generic_character_firstname").AddVariation("{CHARACTER_FIRSTNAME}");
            GameTexts.Initialize(texts);
            _player = hero.Clan;
            AccessTools.Property(typeof(FeudalTitleBehavior), "Instance").SetValue(null, new FeudalTitleBehavior());
            harmony.Unpatch(nameGetter, mockName);
            harmony.CreateClassProcessor(typeof(FeudalTitleHeroNamePatch)).Patch();

            var row = Blank<ClanLordItemVM>();
            AccessTools.Field(typeof(ClanLordItemVM), "_hero").SetValue(row, hero);
            var menu = new ClanMemberRenameMixin(row);
            check(!menu.CanRenameClanMember, "A non-family member outside the player's service has no feather");
            employer.SetValue(hero, _player);
            check(menu.CanRenameClanMember && !row.IsFamilyMember, "The companion feather does not confer family status");
            foreach (bool female in new[] { false, true })
            {
                hero.IsFemale = female;
                string personal = female ? "Melind" : "Roderic";
                string full = personal + (female ? " the Wainwright" : " the Exiled");
                string title = female ? "Dame " : "Sir ";
                hero.SetName(new TextObject(full), new TextObject(personal));
                FeudalTitleHeroNamePatch.InvalidateHero(hero);
                check(hero.Name.ToString() == title + full, "The personal lordship styles the original name: " + hero.Name);
                menu.ExecuteRenameClanMember();
                check(prompt.DefaultInputText == full && prompt.TextCondition(personal).Item1 && !prompt.TextCondition("{bad}").Item1,
                    "The native prompt edits only the untitled name and validates input");
                prompt.AffirmativeAction(personal);
                check(row.Name == title + personal && hero.Name.ToString() == row.Name && hero.FirstName.ToString() == personal,
                    "Saving removes the suffix and immediately shows the earned title: " + row.Name);
                menu.ExecuteRenameClanMember();
                check(prompt.DefaultInputText == personal, "A second edit never bakes the rank into the saved name");
                prompt.AffirmativeAction("Morgan");
                check(row.Name == title + "Morgan", "A new name retains one honorific");
            }
            menu.ExecuteRenameClanMember();
            employer.SetValue(hero, oldPlayer);
            prompt.AffirmativeAction("Changed");
            check(!menu.CanRenameClanMember && hero.FirstName.ToString() == "Morgan",
                "A stale prompt cannot rename a companion serving someone else");
            var family = Blank<ClanLordItemVM>();
            AccessTools.Field(typeof(ClanLordItemVM), "_hero").SetValue(family, _player.Leader);
            family.IsFamilyMember = true;
            var familyMenu = new ClanMemberRenameMixin(family);
            prompt = null;
            familyMenu.ExecuteRenameClanMember();
            check(familyMenu.CanRenameClanMember && prompt != null, "Family members still open the vanilla rename prompt");
        }
        finally
        {
            InformationManager.OnShowTextInquiry -= Capture;
            harmony.Unpatch(nameGetter, AccessTools.Method(typeof(FeudalTitleHeroNamePatch), "Postfix"));
            harmony.Patch(nameGetter, prefix: new HarmonyMethod(mockName));
            FeudalTitleHeroNamePatch.InvalidateHero(hero);
            hero.IsFemale = false;
            hero.SetName(oldName, oldFirstName);
            employer.SetValue(hero, null);
            _player = oldPlayer;
            textField.SetValue(null, oldTexts);
            AccessTools.Property(typeof(FeudalTitleBehavior), "Instance").SetValue(null, oldTitles);
        }
    }
}
