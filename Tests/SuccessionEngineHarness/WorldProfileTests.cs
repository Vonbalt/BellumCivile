using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Localization;

internal static class WorldProfileTests
{
    private static readonly Type ProfileType = typeof(FeudalTitleBehavior).Assembly.GetType("BellumCivile.BellumWorldProfile", true);
    private static object _profile;

    private static bool GetSelected(ref object __result) { __result = _profile; return false; }
    private static object Get(object instance, string property) => AccessTools.Property(instance.GetType(), property).GetValue(instance);

    internal static void Run(Action<bool, string> check)
    {
        string root = Path.Combine(Path.GetTempPath(), "BellumWorldProfile-" + Guid.NewGuid().ToString("N"));
        const string opening = "<StartingCivilWar crown=\"test_crown\" rebels=\"test_rebels\" leader=\"test_claimant_house\" type=\"InstallRuler\"/>";
        string Data(string module) => Path.Combine(root, module, "ModuleData");
        string Write(string module, string filename, string contents)
        {
            string folder = Data(module);
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, filename);
            File.WriteAllText(path, contents);
            return path;
        }

        var harmony = new Harmony("bellum.tests.world-profile");
        try
        {
            const string hierarchy = "bellum_feudal_titles_patch.xml";
            string Module(string body) => "<BellumFeudalTitles overhaul_mod=\"yes\" profileId=\"test-overhaul\" targetModule=\"TestWorld\">" + body + "</BellumFeudalTitles>";
            string profile = Write("Profile", hierarchy, "<BellumFeudalTitles/>");
            Write("Addon", hierarchy, "<BellumFeudalTitles overhaul_mod=\"no\"><Title id=\"addon_title\" type=\"Duchy\"/></BellumFeudalTitles>");
            var target = ("TestWorld", Path.Combine(root, "World"));
            var provider = ("TestProfile", Path.Combine(root, "Profile"));
            var addon = ("TestAddon", Path.Combine(root, "Addon"));
            var select = AccessTools.Method(ProfileType, "Select");
            object Select(params (string Id, string Folder)[] modules) => select.Invoke(null, new object[] { modules, new Func<bool>(() => false) });
            object ordinary = Select(target, provider, addon);
            check(!(bool)Get(ordinary, "IsExclusive"), "Missing and explicit no flags leave ordinary patches additive");

            var dadg = ("DellarteDellaGuerra", Path.Combine(root, "DADG"));
            var patch = ("DadgBellumPatch", Path.Combine(root, "DADGPatch"));
            Directory.CreateDirectory(dadg.Item2);
            Write("DADGPatch", hierarchy, "<BellumFeudalTitles overhaul_mod='yes' profileId='britain' targetModule='DellarteDellaGuerra'/>");
            File.WriteAllText(Path.Combine(dadg.Item2, "SubModule.xml"), "<Module><Version value='v0.3.0'/></Module>");
            File.WriteAllText(Path.Combine(patch.Item2, "SubModule.xml"),
                "<Module><DependedModules><DependedModule Id='DellarteDellaGuerra' DependentVersion='v0.2.1'/></DependedModules></Module>");
            string mismatch = (string)Get(Select(dadg, patch), "Error");
            check(mismatch.Contains("DADG v0.3.0") && mismatch.Contains("requires DADG v0.2.1"),
                "Mismatched DADG installations identify both installed and required versions");
            check(((string)Get(Select(dadg), "Error")).Contains("Enable the DADG Bellum Patch"),
                "A missing patch gets a separate load order instruction");

            File.WriteAllText(profile, Module(opening));
            check(Get(Select(provider), "Error") != null, "Exclusive profiles require their target to be active");
            check(Get(Select(target, provider), "Error") != null, "Missing profile data does not silently load the base world");
            Write("Profile", "bellum_realm_names.xml", "<RealmNames/>");
            Write("Profile", "succession_config.xml", "<SuccessionConfig/>");
            Write("Profile", "bellum_hero_names.xml", "<HeroNames/>");
            File.WriteAllText(profile, Module(opening + opening));
            check(((string)Get(Select(target, provider), "Error")).Contains("only once"), "An opening realm cannot be used in two conflicts");
            File.WriteAllText(profile, Module(opening + "<Title id=\"bc_title_kingdom_test_rebels\" type=\"Kingdom\"/>"));
            check(((string)Get(Select(target, provider), "Error")).Contains("own sovereign title"), "Opening rebels cannot define a second Crown");
            File.WriteAllText(profile, Module(opening + "<IndependentRealmNaming nameFormat=\"Missing clan\" rulerTitle=\"Lord\"/>"));
            check(((string)Get(Select(target, provider), "Error")).Contains("IndependentRealmNaming"), "Independent naming requires the clan-name token");

            const string independent = "<StartingIndependentRealm kingdom=\"test_isles\" title=\"test_duchy\"/>";
            const string duchy = "<Title id=\"test_duchy\" type=\"Duchy\" name=\"Isles\" kingdom=\"test_crown\" deJureClan=\"test_isles_house\"><Child id=\"test_county\"/></Title>";
            const string crown = "<Title id=\"bc_title_kingdom_test_crown\" type=\"Kingdom\" name=\"Westreach\" kingdom=\"test_crown\"><Child id=\"test_duchy\"/></Title>";
            const string county = "<Title id=\"test_county\" type=\"County\" name=\"Islay\" kingdom=\"test_crown\" deJureClan=\"test_isles_house\"><Child settlement=\"test_island\"/></Title>";
            File.WriteAllText(profile, Module(independent + duchy + "<Title id=\"extra\" type=\"Kingdom\" kingdom=\"test_isles\"/>"));
            check(((string)Get(Select(target, provider), "Error")).Contains("StartingIndependentRealm"), "An opening independent duchy cannot also define a Crown");
            File.WriteAllText(profile, Module(opening + independent.Replace("test_isles", "test_rebels") + duchy));
            check(((string)Get(Select(target, provider), "Error")).Contains("StartingIndependentRealm"), "An opening rebel shell cannot also be a permanent breakaway realm");
            File.WriteAllText(profile, Module(independent + crown + duchy + county));
            _profile = Select(target, provider);
            check(Get(_profile, "Error") == null, "A declared breakaway duchy can keep a foreign legal parent");
            harmony.Patch(AccessTools.PropertyGetter(ProfileType, "Current"), prefix: new HarmonyMethod(typeof(WorldProfileTests), nameof(GetSelected)));
            StartingIndependentRealmTests.Run(check);

            File.WriteAllText(profile, Module(opening
                + "<Title id=\"bc_title_kingdom_test_crown\" type=\"Kingdom\" name=\"Westreach\" kingdom=\"test_crown\"/>"
                + "<StartingClaim clan=\"test_county_claimant\" title=\"bc_title_county_test_border\" strength=\"Weak\"/>"));
            _profile = Select(target, addon, provider);
            check((string)Get(_profile, "Id") == "test-overhaul", "An exclusive profile loads without third-party files");
            var config = ProfileType.Assembly.GetType("BellumCivile.FeudalTitleConfig", true);
            object titles = AccessTools.Method(config, "Load").Invoke(null, null);
            var configured = ((IEnumerable)Get(titles, "Titles")).Cast<object>().Single();
            check((string)AccessTools.Field(configured.GetType(), "Id").GetValue(configured) == "bc_title_kingdom_test_crown",
                "Only the selected profile contributes titles, not the base or additive files");

            var naming = ProfileType.Assembly.GetType("BellumCivile.IndependentKingdomProfileHelper", true);
            var house = (Clan)FormatterServices.GetUninitializedObject(typeof(Clan));
            AccessTools.Property(typeof(Clan), "Name").SetValue(house, new TextObject("{=!}Test House"));
            house.Culture = (CultureObject)FormatterServices.GetUninitializedObject(typeof(CultureObject));
            house.Culture.StringId = "khuzait";
            object Generate() => AccessTools.Method(naming, "CreateForTitle").Invoke(null, new object[] { house, null, null });
            var neutral = Generate();
            check(Get(neutral, "Name").ToString() == "Realm of Test House" && Get(neutral, "RulerTitle").ToString() == "Ruler",
                "Exclusive profiles without naming rules use a neutral fallback despite reused culture IDs");
            var active = _profile;
            _profile = ordinary;
            check(Get(Generate(), "Name").ToString() == "Test House Horde", "Ordinary worlds keep their culture-specific fallback");
            _profile = active;
            var behavior = new FeudalTitleBehavior();
            var metadata = new List<KeyValuePair<string, string>>();
            var collect = AccessTools.Method(typeof(FeudalTitleBehavior), "CollectWorldProfileMetadata");
            collect.Invoke(behavior, new object[] { metadata });
            check(metadata.Count == 0 && Get(behavior, "ConfiguredHierarchyTitles") == null, "Loading an unmarked save does not seed a profile");
            AccessTools.Method(typeof(FeudalTitleBehavior), "SelectStartingHierarchy").Invoke(behavior, new object[] { null });
            collect.Invoke(behavior, new object[] { metadata });
            check(metadata.Single().Value == "test-overhaul" && Get(behavior, "ConfiguredHierarchyTitles") != null,
                "New games record and use their exclusive profile");
            OpeningCivilWarTests.Run(check);
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
            _profile = null;
            Directory.Delete(root, true);
        }
    }
}
