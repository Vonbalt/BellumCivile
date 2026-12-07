using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using System.Xml;
using BellumCivile;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Library;
using TaleWorlds.Localization;

internal static class RealmNameTests
{
    private static readonly Assembly Assembly = typeof(FeudalTitleRecord).Assembly;
    private static Type Type(string name) => Assembly.GetType("BellumCivile." + name, true);
    private static object Call(string type, string method, params object[] args) => AccessTools.Method(Type(type), method).Invoke(null, args);
    private static T Blank<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));
    // Reflection avoids the harness JIT inlining native getters before Harmony is installed.
    private static TextObject Full => (TextObject)AccessTools.Property(typeof(Kingdom), "Name").GetValue(_realm);
    private static TextObject Short => (TextObject)AccessTools.Property(typeof(Kingdom), "InformalName").GetValue(_realm);
    private static TextObject Encyclopedia => (TextObject)AccessTools.Property(typeof(Kingdom), "FormalName").GetValue(_realm);
    private static void Rename(TextObject full, TextObject shortName, TextObject formalName = null) => AccessTools.Method(typeof(Kingdom), "ChangeKingdomName")
        .Invoke(_realm, new object[] { full, shortName, formalName });
    private static Clan _house;
    private static Kingdom _realm;
    private static Hero _leader;
    private static FeudalTitleRecord _title;
    private static int _resolutions;
    private static bool RulingHouse(ref Clan __result) { __result = _house; return false; }
    private static bool Leader(ref Hero __result) { __result = _leader; return false; }
    private static bool Realm(ref Kingdom __result) { __result = _realm; return false; }
    private static bool No(ref bool __result) { __result = false; return false; }
    private static bool Banner(ref TaleWorlds.Core.Banner __result) { __result = null; return false; }
    private static bool NoCapital(ref TaleWorlds.CampaignSystem.Settlements.Settlement __result)
    { __result = null; return false; }
    private static bool Day(ref float __result) { __result = 100; return false; }
    private static bool All(ref MBReadOnlyList<Kingdom> __result)
    { __result = new MBReadOnlyList<Kingdom>(new List<Kingdom> { _realm }); return false; }
    private static bool Sovereign(ref FeudalTitleRecord __result)
    { _resolutions++; __result = _title; return false; }
    private static bool SettingsDefinitions(object settings, ref object __result)
    {
        var discoverer = settings.GetType().BaseType.Assembly.GetType("MCM.Implementation.AttributeSettingsPropertyDiscoverer");
        __result = AccessTools.Method(discoverer, "GetPropertiesInternal").Invoke(null, new[] { settings });
        return false;
    }
    private static readonly Dictionary<string, string> Translations = new Dictionary<string, string>
        {
            ["BC_Test_RealmRoot"] = "Valandie", ["BC_Test_NativeRealm"] = "Valandie",
            ["BC_Test_RealmRank"] = "Royaume", ["BC_Test_RealmFormat"] = "{TITLE_NAME} ({TITLE_NOUN})",
            ["BC_Test_Territory"] = "Morcombie",
            ["BC_Test_House"] = "Corenios traduits",
            ["BC_Resolution_EmpireIndep"] = "{CLAN_NAME} : despotat",
            ["BC_CourtFactionReferenceFormat"] = "faction {FACTION_NAME}"
        };

    internal static void Run(Action<bool, string> check)
    {
        var h = new Harmony("bellum.test.realm_names");
        var settingsField = AccessTools.Field(Type("BellumCivileOptions"), "_settings");
        var configField = AccessTools.Field(Type("FeudalTitleConfig"), "_instance");
        var previousSettings = settingsField.GetValue(null);
        var previousConfig = configField.GetValue(null);
        var previousTitles = FeudalTitleBehavior.Instance;
        var languageField = AccessTools.Field(typeof(MBTextManager), "_activeTextLanguageId");
        var languageIndex = AccessTools.Field(typeof(MBTextManager), "_activeTextLanguageIndex");
        object previousLanguage = languageField.GetValue(null), previousIndex = languageIndex.GetValue(null);
        var languageTexts = (IDictionary)AccessTools.Field(typeof(LocalizedTextManager), "_gameTextDictionary").GetValue(null);
        var previousTexts = Translations.Keys.ToDictionary(key => key, key => languageTexts[key]);
        void Patch(MethodBase method, string prefix) => h.Patch(method, prefix: new HarmonyMethod(typeof(RealmNameTests), prefix));
        void Mode(object settings, int mode)
        {
            var dropdown = AccessTools.Property(settings.GetType(), "RealmNameDisplay").GetValue(settings);
            AccessTools.Property(dropdown.GetType(), "SelectedIndex").SetValue(dropdown, mode);
        }
        int Selected(object settings)
        {
            var dropdown = AccessTools.Property(settings.GetType(), "RealmNameDisplay").GetValue(settings);
            return (int)AccessTools.Property(dropdown.GetType(), "SelectedIndex").GetValue(dropdown);
        }
        void Revise() => AccessTools.PropertySetter(typeof(FeudalTitleBehavior), "DisplayRevision")
            .Invoke(FeudalTitleBehavior.Instance, new object[] { FeudalTitleBehavior.Instance.DisplayRevision + 1 });
        void AssertNames(string full, string shortName, string context)
        {
            check(Full.ToString() == full, context + ": full name (" + Full + ")");
            check(Short.ToString() == shortName, context + ": short name");
            check(Encyclopedia.ToString() == full, context + ": encyclopedia title");
        }
        void AssertCoalitionNames(string root, string context)
        {
            foreach (var source in new[] { FactionType.Nobility, FactionType.Glory, FactionType.Liberty })
            {
                var coalition = Blank<FactionObject>();
                AccessTools.Field(typeof(FactionObject), "_parentKingdom").SetValue(coalition, _realm);
                AccessTools.Field(typeof(FactionObject), "_name").SetValue(coalition, "Old ranked realm " + source + " Grand Coalition");
                coalition.MarkAsGrandCoalition(source);
                check(coalition.GetDisplayName().ToString() == root + " " + source + " Grand Coalition",
                    context + ": existing " + source + " coalition uses only the realm root");
            }
            var legacy = Blank<FactionObject>();
            AccessTools.Field(typeof(FactionObject), "_parentKingdom").SetValue(legacy, _realm);
            AccessTools.Field(typeof(FactionObject), "_name").SetValue(legacy, "Old ranked realm Grand Coalition");
            check(legacy.GetDisplayName().ToString() == root + " Grand Coalition", context + ": untagged legacy coalition also omits rank");
        }
        void AddRoot(string id, string native, string root)
        {
            var entryType = Type("RealmNameConfig").GetNestedType("Entry", BindingFlags.NonPublic);
            var dictionary = (IDictionary)AccessTools.Field(Type("RealmNameConfig"), "_entries").GetValue(null);
            if (dictionary == null)
            {
                dictionary = (IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(string), entryType));
                AccessTools.Field(Type("RealmNameConfig"), "_entries").SetValue(null, dictionary);
            }
            var entry = Activator.CreateInstance(entryType, true);
            AccessTools.Field(entryType, "Root").SetValue(entry, root);
            AccessTools.Field(entryType, "NativeName").SetValue(entry, native);
            dictionary[id] = entry;
        }
        void SaveCheck(Kingdom realm, string name, string shortName, string encyclopedia)
        {
            var objects = new List<object>();
            AccessTools.Method(typeof(Kingdom), "AutoGeneratedInstanceCollectObjects").Invoke(realm, new object[] { objects });
            string[] fields = { "Name", "InformalName", "FormalName" };
            string[] values = { name, shortName, encyclopedia };
            for (int i = 0; i < fields.Length; i++)
            {
                var value = (TextObject)AccessTools.Method(typeof(Kingdom), "AutoGeneratedGetMemberValue" + fields[i])
                    .Invoke(null, new object[] { realm });
                check(value.ToString() == values[i], "Save writer retains native " + fields[i]);
                check(objects.Any(o => ReferenceEquals(o, value)), "Save collector and writer share " + fields[i] + " object identity");
            }
        }
        try
        {
            Call("DynamicKingdomTitleNameHelper", "BeginCampaign");
            object settings = Activator.CreateInstance(Type("BellumCivileSettings"), true);
            settingsField.SetValue(null, settings);
            Assembly mcm = settings.GetType().BaseType.Assembly;
            Patch(AccessTools.Method(mcm.GetType("MCM.Abstractions.BaseSettingsExtensions"), "GetAllSettingPropertyDefinitions"), nameof(SettingsDefinitions));
            h.CreateClassProcessor(Type("Patches.RealmNameSettingsMigrationPatch")).Patch();
            object format = Activator.CreateInstance(mcm.GetType("MCM.Implementation.JsonSettingsFormat"), new object[] { null });
            object Load(string json)
            {
                object loaded = Activator.CreateInstance(Type("BellumCivileSettings"), true);
                AccessTools.Method(format.GetType(), "LoadFromJson").Invoke(format, new[] { loaded, json });
                return loaded;
            }
            check(Selected(settings) == 2, "New installations use Sovereign Title as the default");
            check(Selected(Load("{}")) == 2, "Settings without a saved naming preference use Sovereign Title");
            foreach (bool legacy in new[] { false, true })
            {
                object old = Load("{\"UseSovereignTitlesAsRealmNames\":" + legacy.ToString().ToLowerInvariant() + "}");
                check(Selected(old) == (legacy ? 2 : 1), "Legacy boolean migrates: " + legacy);
            }
            for (int index = 0; index < 3; index++)
            {
                Mode(settings, index);
                string json = (string)AccessTools.Method(format.GetType(), "SaveJson").Invoke(format, new[] { settings });
                check(json.Contains("RealmNameDisplay") && !json.Contains("UseSovereignTitlesAsRealmNames"),
                    "MCM serializes only the visible selector: " + index);
                check(Selected(Load(json)) == index, "MCM selector survives a settings roundtrip: " + index);
            }
            Mode(settings, 0);
            Call("Patches.RealmNameSettingsMigrationPatch", "Prefix", settings, "{\"RealmNameDisplay\":0,\"UseSovereignTitlesAsRealmNames\":true}");
            check(Selected(settings) == 0, "Explicit new selector wins over stale legacy preference");
            check(Selected(Load("{\"UseSovereignTitlesAsRealmNames\":true,\"RealmNameDisplay\":0}")) == 0,
                "MCM loads a modern Native selection without reviving the legacy toggle");
            Mode(settings, 99);
            check((RealmNameDisplayMode)AccessTools.Property(Type("BellumCivileOptions"), "RealmNameDisplay").GetValue(null)
                == RealmNameDisplayMode.SovereignTitle, "Invalid selector safely uses the default");
            Mode(settings, 1);

            object config = Activator.CreateInstance(Type("FeudalTitleConfig"), true);
            var xml = new XmlDocument();
            xml.LoadXml("<TitleStyle kingdom='vlandia'><Rank tier='Kingdom' titleName='{=BC_Test_RealmRank}Kingdom' titleFormat='{=BC_Test_RealmFormat}{TITLE_NOUN} of {TITLE_NAME}' /><CourtFactions nobility='Nobility' glory='Glory' liberty='Liberty' /></TitleStyle>");
            var style = AccessTools.Method(Type("FeudalTitleConfig"), "ReadTitleStyle").Invoke(null, new object[] { xml.DocumentElement });
            ((IList)AccessTools.Field(config.GetType(), "_styles").GetValue(config)).Add(style);
            xml.LoadXml("<TitleStyle kingdom='court_prose_test'><CourtFactions liberty='Commons League' glory='The Banner Party' nobility='Reform' /></TitleStyle>");
            var customCourt = AccessTools.Method(Type("FeudalTitleConfig"), "ReadTitleStyle").Invoke(null, new object[] { xml.DocumentElement });
            ((IList)AccessTools.Field(config.GetType(), "_styles").GetValue(config)).Add(customCourt);
            configField.SetValue(null, config);
            AccessTools.PropertySetter(typeof(FeudalTitleBehavior), "Instance").Invoke(null, new object[] { new FeudalTitleBehavior() });
            _realm = Blank<Kingdom>(); _realm.StringId = "vlandia";
            _house = Blank<Clan>(); _house.StringId = "test_house";
            _leader = Blank<Hero>();
            _title = new FeudalTitleRecord("crown", "{=BC_Test_Territory}Morcomb", FeudalTitleType.Kingdom,
                _house.StringId, _house.StringId, "", "", _realm.StringId, 0, 0);
            _realm.ChangeKingdomName(new TextObject("{=BC_Test_NativeRealm}Vlandia"), new TextObject("Vlandian short"));
            var customRealm = Blank<Kingdom>(); customRealm.StringId = "court_prose_test";
            customRealm.ChangeKingdomName(new TextObject("Custom Court"), new TextObject("Custom Court"));
            FactionObject CourtFaction(Kingdom realm, FactionType type)
            {
                var faction = Blank<FactionObject>();
                AccessTools.Field(typeof(FactionObject), "_parentKingdom").SetValue(faction, realm);
                AccessTools.Field(typeof(FactionObject), "_type").SetValue(faction, type);
                return faction;
            }
            string Prose(FactionObject faction) =>
                ((TextObject)AccessTools.Method(typeof(FactionObject), "GetProseName").Invoke(faction, null)).ToString();
            var standardLiberty = CourtFaction(_realm, FactionType.Liberty);
            check(Prose(standardLiberty) == "Liberty faction" && standardLiberty.GetDisplayName().ToString() == "Liberty",
                "Court prose adds a faction label without changing the tab name");
            check(Prose(CourtFaction(customRealm, FactionType.Nobility)) == "Reform faction",
                "Court prose uses the configured realm-specific name");
            check(Prose(CourtFaction(customRealm, FactionType.Liberty)) == "Commons League",
                "Court prose does not stack a second label on a league");
            var bannerParty = CourtFaction(customRealm, FactionType.Glory);
            check(Prose(bannerParty) == "Banner Party" && bannerParty.GetDisplayName().ToString() == "The Banner Party",
                "A configured party name avoids a duplicate label and article in prose");
            AccessTools.PropertySetter(typeof(Kingdom), "FormalName").Invoke(_realm, new object[] { new TextObject("Native encyclopedia") });
            AddRoot("vlandia", "{=BC_Test_NativeRealm}Vlandia", "{=BC_Test_RealmRoot}Vlandia");
            Patch(AccessTools.PropertyGetter(typeof(Kingdom), "RulingClan"), nameof(RulingHouse));
            Patch(AccessTools.PropertyGetter(typeof(Clan), "PlayerClan"), nameof(RulingHouse));
            Patch(AccessTools.PropertyGetter(typeof(Clan), "Leader"), nameof(Leader));
            Patch(AccessTools.PropertyGetter(typeof(Clan), "Kingdom"), nameof(Realm));
            Patch(AccessTools.PropertyGetter(typeof(Kingdom), "IsEliminated"), nameof(No));
            Patch(AccessTools.PropertyGetter(typeof(Kingdom), "Banner"), nameof(Banner));
            Patch(AccessTools.PropertyGetter(typeof(Kingdom), "All"), nameof(All));
            Patch(AccessTools.Method(typeof(FeudalTitleBehavior), "GetRealmSovereignTitle", new[] { typeof(Kingdom), typeof(FeudalHierarchyMode) }), nameof(Sovereign));
            h.CreateClassProcessor(Type("Patches.DynamicKingdomTitleNamePatch")).Patch();
            h.CreateClassProcessor(Type("Patches.DynamicKingdomTitleNameSaveBoundaryPatch")).Patch();
            _resolutions = 0;
            AssertNames("Kingdom of Vlandia", "Vlandia", "Identity mode");
            for (int i = 0; i < 1000; i++) { var name = Full; var shortName = Short; }
            check(_resolutions == 1, "Two thousand full/short reads reuse one sovereign lookup");
            AssertCoalitionNames("Vlandia", "Identity mode");
            check(Full.Value == "{=BC_Test_RealmFormat}{TITLE_NOUN} of {TITLE_NAME}"
                && ((TextObject)Full.Attributes["TITLE_NAME"]).Value == "{=BC_Test_RealmRoot}Vlandia",
                "Display names retain localized format and root tokens");
            SaveCheck(_realm, "Vlandia", "Vlandian short", "Native encyclopedia");
            AssertNames("Kingdom of Vlandia", "Vlandia", "Save suppression has ended");
            Mode(settings, 2);
            AssertNames("Kingdom of Morcomb", "Morcomb", "Sovereign mode");
            AssertCoalitionNames("Morcomb", "Sovereign mode");
            _title.SetName("New Morcomb"); Revise();
            AssertNames("Kingdom of New Morcomb", "New Morcomb", "Title rename invalidates cache");
            AssertCoalitionNames("New Morcomb", "Title rename");
            var kingdomTitle = _title;
            _title = new FeudalTitleRecord("county", "Morcomb", FeudalTitleType.County,
                _house.StringId, _house.StringId, "", "", _realm.StringId, 0, 0); Revise();
            AssertNames("County of Morcomb", "Morcomb", "Independent county rank");
            AssertCoalitionNames("Morcomb", "Independent county");
            _title = new FeudalTitleRecord("empire", "Calradia", FeudalTitleType.Empire,
                _house.StringId, _house.StringId, "", "", _realm.StringId, 0, 0); Revise();
            AssertNames("Empire of Calradia", "Calradia", "Sovereign promotion");
            AssertCoalitionNames("Calradia", "Sovereign promotion");
            _title = kingdomTitle; Revise();
            int before = _resolutions;
            _leader = Blank<Hero>(); Full.ToString();
            check(_resolutions == before + 1, "New ruler within the same house invalidates style context");
            var projected = Full; var projectedShort = Short;
            Mode(settings, 0); Full.ToString();
            Rename(projected, projectedShort);
            check(Full.ToString() == "Vlandia" && Short.ToString() == "Vlandian short",
                "Projected readback after cache invalidation cannot overwrite native full/short names");
            AssertCoalitionNames("Vlandia", "Native mode avoids native informal demonyms");
            check(Encyclopedia.ToString() == "Native encyclopedia",
                "Native mode leaves the original formal source intact");
            Mode(settings, 1);
            AssertNames("Kingdom of Vlandia", "Vlandia", "Readback does not become an identity rename");

            _title.SetName("{=BC_Test_Territory}Morcomb"); Revise();
            var savedDisplay = Full;
            foreach (var translation in Translations) languageTexts[translation.Key] = translation.Value;
            languageField.SetValue(null, "BellumTestLanguage"); languageIndex.SetValue(null, 42);
            AssertNames("Valandie (Royaume)", "Valandie", "Translated identity, rank and word order");
            check(Prose(CourtFaction(customRealm, FactionType.Nobility)) == "faction Reform",
                "Localized prose can place the faction label before the configured name");
            AssertCoalitionNames("Valandie", "Translated identity and suffix rank format");
            check(savedDisplay.ToString() == "Valandie (Royaume)", "Previously returned TextObject also follows language changes");
            Mode(settings, 2);
            AssertNames("Morcombie (Royaume)", "Morcombie", "Translated sovereign territory");
            AssertCoalitionNames("Morcombie", "Translated sovereign territory");
            languageField.SetValue(null, previousLanguage); languageIndex.SetValue(null, previousIndex);

            Call("Patches.ArtemRealmNameCompatibility", "TryApply", h);
            foreach (bool alternate in new[] { false, true })
            {
                var view = new ArtemsBetterUIVisuals.BetterUIVisualsKingdomLabelsView { Realm = _realm, Alternate = alternate };
                view.RebuildLabels();
                var label = view.Labels.Single();
                check(label.KingdomName == "Kingdom of Morcomb", "Artem route renders exactly one rank: alternate=" + alternate);
                Mode(settings, 1); view.OnMapScreenUpdate(1.1f);
                check(ReferenceEquals(label, view.Labels.Single()) && label.KingdomName == "Kingdom of Vlandia",
                    "Artem setting refresh updates the existing label without a border/movie rebuild");
                Mode(settings, 0); view.OnMapScreenUpdate(1.1f);
                check(label.KingdomName == (alternate ? "Kingdom of Vlandia" : "Native encyclopedia"),
                    "Artem retains its own naming choice in Native mode");
                Mode(settings, 2);
            }
            var refreshing = new ArtemsBetterUIVisuals.BetterUIVisualsKingdomLabelsView { Realm = _realm, Alternate = true };
            refreshing.RebuildLabels();
            _title.SetName("Other Land"); Revise(); refreshing.OnMapScreenUpdate(1.1f);
            check(refreshing.Labels.Single().KingdomName == "Kingdom of Other Land", "Artem refreshes changed sovereign names");
            refreshing.ThrowOnRebuild = true;
            try { refreshing.RebuildLabels(); } catch (InvalidOperationException) { }
            check(AccessTools.Field(Type("Patches.ArtemRealmNameCompatibility"), "_capture").GetValue(null) == null,
                "Failed third-party rebuild restores the thread capture scope");

            Mode(settings, 1);
            Rename(new TextObject("Named Realm"), new TextObject("Realm"), new TextObject("The Named Realm"));
            AssertNames("Kingdom of Named Realm", "Named Realm", "Beta three-name rename");
            SaveCheck(_realm, "Named Realm", "Realm", "The Named Realm");
            Rename(Full, Short, Encyclopedia);
            SaveCheck(_realm, "Named Realm", "Realm", "The Named Realm");
            Mode(settings, 0);
            check(Encyclopedia.ToString() == "The Named Realm", "Native mode retains explicit beta formal rename");
            Mode(settings, 1);
            Rename(new TextObject("{=!}My Realm"), new TextObject("My Realm"));
            AssertNames("Kingdom of My Realm", "My Realm", "Explicit realm rename updates identity mode");
            Mode(settings, 2);
            AssertNames("Kingdom of Other Land", "Other Land", "Realm rename does not rename the legal title");
            SaveCheck(_realm, "My Realm", "My Realm", "My Realm");
            _realm.StringId = "foreign_conversion"; Mode(settings, 1);
            check(Full.ToString() == "My Realm", "Unconfigured conversion identity stays native");
            _realm.StringId = "vlandia_rebels_1"; Mode(settings, 2);
            check(Full.ToString() == "My Realm" && Short.ToString() == "My Realm", "Temporary rebellion retains native names");
            _realm.StringId = "bc_feud_1";
            check(Full.ToString() == "My Realm", "Temporary feud retains its native name");
            _realm.StringId = "vlandia";
            Mode(settings, 1);
            Rename(new TextObject("{=BC_Test_RealmRoot}Vlandia"), new TextObject("Vlandian short"));
            languageField.SetValue(null, "BellumTestLanguage"); languageIndex.SetValue(null, 42);
            AssertNames("Valandie (Royaume)", "Valandie", "Remembered realm rename retains its localization token");
            languageField.SetValue(null, previousLanguage); languageIndex.SetValue(null, previousIndex);
            Rename(new TextObject("{=!}My Realm"), new TextObject("My Realm"));
            Mode(settings, 2);
            Call("DynamicKingdomTitleNameHelper", "CaptureNativeNamesAfterLoad");
            SaveCheck(_realm, "My Realm", "My Realm", "My Realm");

            Call("DynamicKingdomTitleNameHelper", "BeginCampaign");
            SaveCheck(_realm, "My Realm", "My Realm", "My Realm");
            check(true, "Saving before any display read preserves collector/value identity for all three fields");

            Patch(AccessTools.Method(typeof(FeudalTitleBehavior), "SelectKingdomCapital"), nameof(NoCapital));
            Patch(AccessTools.PropertyGetter(typeof(FeudalTitleBehavior), "CurrentDay"), nameof(Day));
            var titles = (IDictionary)AccessTools.Field(typeof(FeudalTitleBehavior), "_titlesById").GetValue(FeudalTitleBehavior.Instance);
            var overrides = (IDictionary)AccessTools.Field(typeof(FeudalTitleBehavior), "_playerTitleNameOverrides").GetValue(FeudalTitleBehavior.Instance);
            var configuredNames = (IDictionary)AccessTools.Field(config.GetType(), "_titleNames").GetValue(config);
            var ensure = AccessTools.Method(typeof(FeudalTitleBehavior), "EnsureKingdomTitle",
                new[] { typeof(Kingdom), typeof(string), typeof(bool).MakeByRefType() });
            bool Repair()
            {
                object[] args = { _realm, "realm naming regression test", false };
                _title = (FeudalTitleRecord)ensure.Invoke(FeudalTitleBehavior.Instance, args);
                Revise();
                return (bool)args[2];
            }
            void LoadGeneratedRealm(string id, TextObject native)
            {
                _realm.StringId = id;
                Rename(native, native.CopyTextObject());
                foreach (string field in new[] { "_realmIdentityRoots", "_realmIdentityNativeNames" })
                    ((IDictionary)AccessTools.Field(typeof(FeudalTitleBehavior), field).GetValue(FeudalTitleBehavior.Instance)).Clear();
                Call("DynamicKingdomTitleNameHelper", "BeginCampaign");
                AddRoot("unrelated_realm", "Unrelated", "Unrelated");
                Call("DynamicKingdomTitleNameHelper", "RecordLoadedNativeNames", _realm, native, native,
                    native);
            }
            TextObject Generated(string template, string root) => new TextObject(template)
                .SetTextVariable("CLAN_NAME", new TextObject(root));
            var examples = new[]
            {
                new[] { "corenios", "{=BC_Resolution_EmpireIndep}Despotate of {CLAN_NAME}", "Corenios", "Exarchate" },
                new[] { "cortain", "{=BC_Resolution_VlandiaIndep}Duchy of {CLAN_NAME}", "dey Cortain", "Exarchate" },
                new[] { "folcun", "{=BC_Resolution_VlandiaIndep}Duchy of {CLAN_NAME}", "dey Folcun", "Kingdom" }
            };
            foreach (var example in examples)
            {
                string id = "test_indep_" + example[0], root = example[2], rank = example[3];
                var native = Generated(example[1], root);
                LoadGeneratedRealm(id, native);
                xml.LoadXml("<TitleStyle kingdom='" + id + "'><Rank tier='Kingdom' titleName='" + rank + "' /></TitleStyle>");
                ((IList)AccessTools.Field(config.GetType(), "_styles").GetValue(config)).Add(
                    AccessTools.Method(Type("FeudalTitleConfig"), "ReadTitleStyle").Invoke(null, new object[] { xml.DocumentElement }));
                string titleId = "bc_title_kingdom_" + id;
                var existing = new FeudalTitleRecord(titleId, native.ToString(), FeudalTitleType.Kingdom,
                    _house.StringId, _house.StringId, "", "", id, 0, 0);
                titles[titleId] = existing;
                check(Repair() && ReferenceEquals(existing, _title) && _title.Name == root,
                    "Existing generated Crown root repaired in place: " + root);
                check(_title.TitleType == FeudalTitleType.Kingdom && _title.DeJureHolderClanId == _house.StringId
                    && _title.DeFactoHolderClanId == _house.StringId && _title.AssociatedKingdomId == id,
                    "Name repair leaves rank, holders and realm unchanged: " + root);
                check(!Repair(), "Repeated generated-name repair is idempotent: " + root);
                Mode(settings, 2);
                AssertNames(rank + " of " + root, root, "Repaired Sovereign mode: " + root);
                check((string)AccessTools.Method(Type("FeudalTitleDisplayHelper"), "FormatTitleName",
                    new[] { typeof(FeudalTitleRecord), typeof(Clan) }).Invoke(null, new object[] { _title, _house }) == rank + " of " + root,
                    "Hierarchy formatting agrees with realm name: " + root);
                Mode(settings, 1);
                AssertNames(rank + " of " + root, root, "Generated Realm Identity mode: " + root);
                Mode(settings, 0);
                check(Full.ToString() == native.ToString(), "Generated native name remains untouched: " + root);
                SaveCheck(_realm, native.ToString(), native.ToString(), native.ToString());
                Mode(settings, 2);
                titles.Remove(titleId);
                check(Repair() && _title.Name == root, "New generated Crown starts with a clean root: " + root);
                overrides[titleId] = "Duchy of My Choice";
                Repair();
                check(_title.Name == "Duchy of My Choice", "Explicit title rename wins over generated root: " + root);
                overrides.Remove(titleId);
                configuredNames[titleId] = "{=BC_Test_Territory}Morcomb";
                Repair();
                check(_title.Name == "{=BC_Test_Territory}Morcomb", "Configured localized title name wins: " + root);
                configuredNames.Remove(titleId);
            }

            foreach (string template in new[]
            {
                "{=BC_Resolution_BattaniaIndep}Chiefdom of {CLAN_NAME}",
                "{=BC_Resolution_SturgiaIndep}Principality of {CLAN_NAME}",
                "{=BC_Resolution_NordIndep}Jarldom of {CLAN_NAME}",
                "{=BC_Resolution_AseraiIndep}Emirate of {CLAN_NAME}",
                "{=BC_Resolution_KhuzaitIndep}{CLAN_NAME} Horde",
                "{=BC_Resolution_DefaultIndep}{CLAN_NAME} Confederacy"
            })
            {
                var root = (TextObject)Call("IndependentKingdomProfileHelper", "ResolveFallbackNameRoot",
                    Generated(template, "{=BC_Test_House}Corenios"));
                check(root?.Value == "{=BC_Test_House}Corenios", "Cultural fallback recovers only the localized house: " + template);
            }
            foreach (var invalid in new[] { null, new TextObject("Duchy of Custom Land"),
                Generated("{=ThirdParty_Realm}Duchy of {CLAN_NAME}", "My House"),
                new TextObject("{=BC_Resolution_EmpireIndep}Despotate of {CLAN_NAME}"),
                Generated("{=BC_Resolution_EmpireIndep}Despotate of {CLAN_NAME}", "") })
                check(Call("IndependentKingdomProfileHelper", "ResolveFallbackNameRoot", invalid) == null,
                    "Unknown or incomplete native name is not guessed or stripped");

            var translatedNative = Generated(examples[0][1], "{=BC_Test_House}Corenios");
            LoadGeneratedRealm("vlandia", translatedNative);
            check(Repair() && _title.Name == "{=BC_Test_House}Corenios", "Generated Crown retains the house translation token");
            Mode(settings, 2);
            AssertNames("Kingdom of Corenios", "Corenios", "Generated localized Crown in English");
            languageField.SetValue(null, "BellumTestLanguage"); languageIndex.SetValue(null, 42);
            check(Call("DynamicKingdomTitleNameHelper", "GetNativeName", _realm).ToString() == "Corenios traduits : despotat",
                "Native generated template follows translated word order");
            AssertNames("Corenios traduits (Royaume)", "Corenios traduits", "Generated sovereign translated without rank duplication");
            check(!Repair(), "Language change does not rewrite generated title records");
            Mode(settings, 1);
            AssertNames("Corenios traduits (Royaume)", "Corenios traduits", "Generated identity translated without rank duplication");
            languageField.SetValue(null, previousLanguage); languageIndex.SetValue(null, previousIndex);
            _house.StringId = "a_different_ruling_house";
            check((string)Call("DynamicKingdomTitleNameHelper", "GetNativeTitleRoot", _realm) == "{=BC_Test_House}Corenios",
                "Root recovery uses the original house, not the current ruling dynasty");
            _house.StringId = "test_house";
            var dynamicHouse = new TextObject("{=!}{HOUSE}-{ESTATE}").SetTextVariable("HOUSE", "dey Folcun").SetTextVariable("ESTATE", "Meroc");
            LoadGeneratedRealm("test_dynamic_house", new TextObject(examples[2][1]).SetTextVariable("CLAN_NAME", dynamicHouse));
            Repair();
            check(new TextObject(_title.Name).ToString() == "dey Folcun-Meroc" && !_title.Name.Contains("{HOUSE}"),
                "Dynamic clan names become complete literal roots in string-backed title records");
            Rename(new TextObject("{=!}My Chosen Realm"), new TextObject("My Chosen Realm"));
            check(Call("DynamicKingdomTitleNameHelper", "GetGeneratedRealmRoot", _realm) == null,
                "Explicit realm rename stops generated-root recovery");
            Mode(settings, 1);
            AssertNames("Kingdom of My Chosen Realm", "My Chosen Realm", "Explicit realm identity rename remains authoritative");

            LoadGeneratedRealm("aserai", new TextObject("Aserai"));
            AddRoot("aserai", "Aserai", "Aserai");
            xml.LoadXml("<TitleStyle kingdom='aserai'><Rank tier='Kingdom' titleName='Saltanat' titleFormat='{TITLE_NOUN} {TITLE_NAME}' /><CourtFactions nobility='Nobility' glory='Glory' liberty='Liberty' /></TitleStyle>");
            ((IList)AccessTools.Field(config.GetType(), "_styles").GetValue(config)).Add(
                AccessTools.Method(Type("FeudalTitleConfig"), "ReadTitleStyle").Invoke(null, new object[] { xml.DocumentElement }));
            _title = new FeudalTitleRecord("aserai_crown", "al-Asarin", FeudalTitleType.Kingdom,
                _house.StringId, _house.StringId, "", "", "aserai", 0, 0); Revise(); Mode(settings, 2);
            check(Full.ToString() == "Saltanat al-Asarin", "Full immersive realm name retains its sovereign rank");
            AssertCoalitionNames("al-Asarin", "Immersive Aserai example");

            Mode(settings, 0);
            LoadGeneratedRealm("nord2", new TextObject("Kingdom of Rhodok"));
            AddRoot("nord2", "Kingdom of Rhodok", "Rhodok");
            check(((TextObject)Call("DynamicKingdomTitleNameHelper", "GetRanklessNameText", _realm)).ToString() == "Rhodok"
                && Full.ToString() == "Kingdom of Rhodok", "Configured native rank-free root leaves the actual native realm name unchanged");
            Rename(new TextObject("{=!}Kingdom of My Choice"), new TextObject("Chosen people"));
            check(((TextObject)Call("DynamicKingdomTitleNameHelper", "GetRanklessNameText", _realm)).ToString() == "Kingdom of My Choice",
                "Rank-free fallback does not strip words from an explicit custom realm identity");
            LoadGeneratedRealm("test_indep_coalition", Generated("{=BC_Resolution_AseraiIndep}Emirate of {CLAN_NAME}", "Banu Test"));
            check(((TextObject)Call("DynamicKingdomTitleNameHelper", "GetRanklessNameText", _realm)).ToString() == "Banu Test",
                "Generated native realm names recover their stored root without string stripping");
            check(((TextObject)Call("DynamicKingdomTitleNameHelper", "GetRanklessNameText", new object[] { null })).IsEmpty(),
                "Missing parent realm has a safe empty naming fallback");
            check(PatchProcessor.GetOriginalInstructions(AccessTools.Method(typeof(IdeologyBehavior), "AssembleAndLaunchGrandCoalition"))
                .Any(i => i.Calls(AccessTools.Method(Type("DynamicKingdomTitleNameHelper"), "GetRanklessNameText"))),
                "New coalition records use the same rank-free root as their localized display");
        }
        finally
        {
            h.UnpatchAll(h.Id);
            Call("DynamicKingdomTitleNameHelper", "BeginCampaign");
            settingsField.SetValue(null, previousSettings); configField.SetValue(null, previousConfig);
            AccessTools.PropertySetter(typeof(FeudalTitleBehavior), "Instance").Invoke(null, new object[] { previousTitles });
            languageField.SetValue(null, previousLanguage); languageIndex.SetValue(null, previousIndex);
            _realm = null; _house = null; _leader = null; _title = null;
            foreach (var previous in previousTexts)
            {
                if (previous.Value == null) languageTexts.Remove(previous.Key);
                else languageTexts[previous.Key] = previous.Value;
            }
        }
    }
}

// Only the audited public naming call sites are reproduced; no game rendering or
// copied third-party implementation is needed to exercise the adapter's real IL.
namespace ArtemsBetterUIVisuals
{
    public sealed class BetterUIVisualsKingdomLabelVM
    {
        public string KingdomName { get; set; }
        public BetterUIVisualsKingdomLabelVM(string name) { KingdomName = name; }
    }
    public sealed class BetterUIVisualsKingdomLabelsView
    {
        public Kingdom Realm;
        public bool Alternate, ThrowOnRebuild;
        public readonly List<BetterUIVisualsKingdomLabelVM> Labels = new List<BetterUIVisualsKingdomLabelVM>();
        [MethodImpl(MethodImplOptions.NoInlining)]
        public void RebuildLabels()
        {
            Labels.Clear();
            string name = Alternate
                ? new TextObject("{=ABUV16}Kingdom of {KINGDOM_NAME}").SetTextVariable("KINGDOM_NAME", Realm.Name).ToString()
                : Realm.FormalName.ToString();
            if (ThrowOnRebuild) throw new InvalidOperationException("Test rebuild interrupted");
            Labels.Add(new BetterUIVisualsKingdomLabelVM(name));
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        public void OnMapScreenUpdate(float dt) { }
    }
}
