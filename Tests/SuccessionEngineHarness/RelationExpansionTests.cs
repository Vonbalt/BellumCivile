using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.Serialization;
using BellumCivile;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Localization;

internal static class RelationExpansionTests
{
    private static readonly Dictionary<Hero, Clan> Houses = new Dictionary<Hero, Clan>();
    private static readonly HashSet<Hero> Notables = new HashSet<Hero>();
    private static readonly HashSet<Hero> Children = new HashSet<Hero>();
    private static readonly Dictionary<string, Hero> Heroes = new Dictionary<string, Hero>();
    private static readonly Dictionary<string, int> Raw = new Dictionary<string, int>();
    private static Hero _player;
    private static float _day;
    private static int _kinshipIncrease;
    private static string Key(Hero a, Hero b) => RelationMemoryRecord.BuildPairKey(a.StringId, b.StringId);
    private static bool House(Hero __instance, ref Clan __result) { Houses.TryGetValue(__instance, out __result); return false; }
    private static bool Notable(Hero __instance, ref bool __result) { __result = Notables.Contains(__instance); return false; }
    private static bool Child(Hero __instance, ref bool __result) { __result = Children.Contains(__instance); return false; }
    private static bool Yes(ref bool __result) { __result = true; return false; }
    private static bool No(ref bool __result) { __result = false; return false; }
    private static bool Player(ref Hero __result) { __result = _player; return false; }
    private static bool Father(Hero __instance, ref Hero __result) { __result = __instance.StringId == "son" ? _player : null; return false; }
    private static bool PlayerClan(ref Clan __result) { __result = Houses[_player]; return false; }
    private static bool Day(ref float __result) { __result = _day; return false; }
    private static bool Year(ref int __result) { __result = 84; return false; }
    private static bool Name(Hero __instance, ref TextObject __result) { __result = new TextObject(__instance.StringId); return false; }
    private static bool Natural(Hero firstHero, Hero secondHero, ref int __result)
    { __result = Notables.Contains(firstHero) || Notables.Contains(secondHero) ? 0 : 20 + _kinshipIncrease; return false; }
    private static bool KinshipIncrease(Hero first, Hero second, ref int __result)
    { __result = Notables.Contains(first) || Notables.Contains(second) ? 0 : _kinshipIncrease; return false; }
    private static bool GetRaw(Hero firstHero, Hero secondHero, ref int __result) { Raw.TryGetValue(Key(firstHero, secondHero), out __result); return false; }
    private static bool SetRaw(Hero firstHero, Hero secondHero, int value) { Raw[Key(firstHero, secondHero)] = value; return false; }
    private static bool Objects(DynamicRelationBehavior __instance)
    {
        var index = (Dictionary<string, Hero>)AccessTools.Field(typeof(DynamicRelationBehavior), "_heroesById").GetValue(__instance);
        index.Clear(); foreach (var hero in Heroes) index[hero.Key] = hero.Value;
        var houses = (Dictionary<string, Clan>)AccessTools.Field(typeof(DynamicRelationBehavior), "_clansById").GetValue(__instance);
        foreach (var clan in Houses.Values) houses[clan.StringId] = clan;
        return false;
    }
    private sealed class Store : IDataStore
    {
        internal readonly Dictionary<string, object> Data = new Dictionary<string, object>();
        public bool IsLoading { get; set; }
        public bool IsSaving => !IsLoading;
        public bool SyncData<T>(string key, ref T data)
        {
            if (IsSaving) { Data[key] = data; return true; }
            if (!Data.TryGetValue(key, out object value)) return false;
            data = (T)value; return true;
        }
    }
    private static T Blank<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));
    private static void CheckOpeningHistory(Action<bool, string> check, Hero companion, Hero noble)
    {
        var type = typeof(DynamicRelationBehavior);
        List<RelationMemoryRecord> Ledger(DynamicRelationBehavior b) =>
            (List<RelationMemoryRecord>)AccessTools.Field(type, "_relationMemories").GetValue(b);
        DynamicRelationBehavior Start(Hero target, int natural, int raw = 0)
        {
            _day = 100;
            _kinshipIncrease = natural - 20;
            Raw[Key(_player, target)] = raw;
            var b = new DynamicRelationBehavior();
            Objects(b);
            return b;
        }
        int Read(DynamicRelationBehavior b, Hero target) =>
            b.GetRelationForRead(_player, target, Raw[Key(_player, target)]);
        DynamicRelationBehavior Reload(DynamicRelationBehavior b, bool loseMarker = false)
        {
            var store = new Store();
            b.SyncData(store);
            if (loseMarker) store.Data.Remove("BellumCivile_RelationMaterializedValues");
            store.IsLoading = true;
            var loaded = new DynamicRelationBehavior();
            loaded.SyncData(store);
            return loaded;
        }
        void Seed(DynamicRelationBehavior b, Hero target, string source, int amount, float day, float decay = 0)
        {
            var record = new RelationMemoryRecord(RelationMemoryScope.Personal, _player.StringId, target.StringId,
                source, null, amount, day, day + 840, decay);
            AccessTools.Method(type, "AddMemoryRecord").Invoke(b, new object[] { record });
        }

        var hire = Start(companion, -15);
        check(Read(hire, companion) == -15 && Ledger(hire).Count == 0, "Fresh hire: no artificial +15 for different culture and faith");
        hire.RecordService(companion, _player, 2, "company_agreed", 1, 4);
        check(Read(hire, companion) == -13 && Ledger(hire).Count == 1, "Shared my views adds only the genuine +2");
        check(Read(Reload(hire), companion) == -13, "Recruitment opinion survives reloading");
        var ally = Start(companion, 20);
        check(Read(ally, companion) == 20 && Ledger(ally).Count == 0, "Same faith and culture do not create an opening grudge");

        var favor = Start(noble, 25);
        favor.RecordService(_player, noble, 19, "genuine_favor", 1, 40);
        var restored = Reload(favor, true);
        check(Read(restored, noble) == 44 && Ledger(restored).Count == 1, "Lost marker cannot count a +19 memory twice");
        _day += 84;
        Raw[Key(_player, noble)] = 25;
        check(Read(restored, noble) == 25 && Ledger(restored).Count == 1, "A stored score already reflecting expiration is not a new grievance");

        var external = Start(noble, 25, 50);
        Read(external, noble);
        Raw[Key(_player, noble)] = 42;
        check(Read(external, noble) == 42 && Ledger(external).Count == 2
            && Ledger(external)[1].SourceId == RelationMemorySources.RecentGrievance && Ledger(external)[1].Value == -8,
            "An unrelated external change still earns a genuine grievance");

        var household = Start(noble, 25, 44);
        var shared = new RelationMemoryRecord(RelationMemoryScope.House, _player.Clan.StringId, noble.Clan.StringId,
            "real_house_favor", null, 19, _day, _day + 84);
        AccessTools.Method(type, "AddMemoryRecord").Invoke(household, new object[] { shared });
        check(Read(household, noble) == 44 && Ledger(household).Count == 1,
            "A house-wide favor already represented in the native total is not imported a second time");

        var drift = Start(noble, 25, 65);
        var old = new Store { IsLoading = true };
        old.Data["BellumCivile_DynamicRelationRecords"] = new Dictionary<string, DynamicRelationRecord>
            { [Key(_player, noble)] = new DynamicRelationRecord(65, _day - 7) };
        drift.SyncData(old);
        check(Read(drift, noble) == 65 && Ledger(drift).Count == 0, "Pre-session reads leave pending legacy balances alone");
        AccessTools.Method(type, "MigrateLegacyRelationRecords").Invoke(drift, null);
        check(Read(drift, noble) == 64 && Ledger(drift).Count == 1 && Ledger(drift)[0].LegacyWeeklyDecay == 1,
            "Only the real legacy migration creates a weekly balance, preserving elapsed weeks");
        _day += 7;
        drift = Reload(drift);
        check(Read(drift, noble) == 63, "Real legacy fading continues across saves");
        Seed(drift, noble, RelationMemorySources.RecentGrievance, -40, _day - 14);
        drift.RepairRelationHistory(_player, noble, true);
        check(Ledger(drift).Count == 2, "A known legacy migration is protected even against an equal same-day penalty");

        foreach (var example in new[] { (-5, 57), (25, 61), (25, 53), (25, -53) })
        {
            int natural = example.Item1, difference = example.Item2;
            string key = Key(_player, noble);
            var b = Start(noble, natural, natural + difference);
            check(Read(b, noble) == natural + difference && Ledger(b).Count == 1
                && Ledger(b)[0].SourceId == RelationMemorySources.PriorPersonalHistory && Ledger(b)[0].LegacyWeeklyDecay == 0,
                "Nonzero native relation imports only the difference without weekly drift");
            b = Reload(b);
            Raw[key] = natural;
            check(Read(b, noble) == natural && Ledger(b).Count == 0, "A passive reset retires the imported difference without recording an opposite event");
            _day += 70;
            check(Read(Reload(b), noble) == natural, "No artificial long-term drift after a reset");

            var real = Start(noble, natural, natural + difference);
            var state = real.PrepareRelationSet(_player, noble);
            Raw[key] = natural;
            real.CaptureRelationSet(_player, noble, natural, state);
            check(Read(real, noble) == natural && Ledger(real).Count == 2
                && Ledger(real)[1].Value == -difference, "An explicit change of the same size is still real");
            real.RepairRelationHistory(_player, noble, true);
            check(Ledger(real).Count == 2, "Repair never strips an explicit change against a marked native import");

            var legacy = Start(noble, natural);
            Read(legacy, noble);
            Seed(legacy, noble, RelationMemorySources.PriorHistory, difference, _day, 1);
            Seed(legacy, noble, difference > 0 ? RelationMemorySources.RecentGrievance : RelationMemorySources.RecentFavor, -difference, _day);
            Seed(legacy, noble, "real_favor", 2, _day);
            _day += 70;
            int drifted = Read(legacy, noble);
            check(drifted == natural + 2 - Math.Sign(difference) * 10
                && legacy.RepairRelationHistory(_player, noble, false).StartsWith("Possible")
                && Ledger(legacy).Count == 3 && Raw[key] == drifted, "Preview identifies old mirrored records after weekly fading without editing them");
            legacy.RepairRelationHistory(_player, noble, true);
            check(Ledger(legacy).Count == 1 && Read(Reload(legacy), noble) == natural + 2,
                "Confirmed repair keeps unrelated favors and persists without synthetic changes");
        }
        var oldHire = Start(companion, -15);
        Read(oldHire, companion);
        Seed(oldHire, companion, RelationMemorySources.PriorPersonalHistory, 15, _day);
        Seed(oldHire, companion, "company_agreed", 2, _day);
        check(Read(oldHire, companion) == 2, "Old recruit fixture reproduces the screenshot");
        oldHire.RepairRelationHistory(_player, companion, true);
        check(Read(oldHire, companion) == -13 && Ledger(oldHire).Count == 1, "Confirmed old recruit repair keeps the conversation");

        var unrelated = Start(noble, 25);
        Read(unrelated, noble);
        Seed(unrelated, noble, RelationMemorySources.PriorHistory, 53, _day - 1, 1);
        Seed(unrelated, noble, RelationMemorySources.RecentGrievance, -53, _day);
        unrelated.RepairRelationHistory(_player, noble, true);
        check(Ledger(unrelated).Count == 2, "Equal values alone cannot qualify an old grievance for removal");
    }

    internal static void Run(Action<bool, string> check)
    {
        var previous = DynamicRelationBehavior.Instance;
        var harmony = new Harmony("bellum.test.relation_expansion");
        var type = typeof(DynamicRelationBehavior);
        try
        {
            var house = Blank<Clan>(); house.StringId = "house";
            Hero Hero(string id, bool notable = false)
            {
                var h = Blank<Hero>(); h.StringId = id; Heroes[id] = h;
                if (notable) Notables.Add(h); else Houses[h] = house;
                return h;
            }
            _player = Hero("player"); var son = Hero("son"); var notable = Hero("notable", true);
            var otherNotable = Hero("other_notable", true);
            void Prop(Type t, string name, string prefix) => harmony.Patch(AccessTools.PropertyGetter(t, name), prefix: new HarmonyMethod(typeof(RelationExpansionTests), prefix));
            Prop(typeof(Hero), "Clan", nameof(House)); Prop(typeof(Hero), "MainHero", nameof(Player));
            Prop(typeof(Hero), "Father", nameof(Father));
            Prop(typeof(Clan), "PlayerClan", nameof(PlayerClan)); Prop(typeof(Hero), "IsNotable", nameof(Notable));
            Prop(typeof(Hero), "IsChild", nameof(Child)); Prop(typeof(Hero), "IsAlive", nameof(Yes));
            Prop(typeof(Hero), "IsDisabled", nameof(No)); Prop(typeof(Hero), "IsLord", nameof(Yes));
            Prop(typeof(Hero), "Name", nameof(Name));
            Prop(typeof(Clan), "IsMinorFaction", nameof(No)); Prop(typeof(Clan), "IsNoble", nameof(Yes));
            Prop(typeof(Clan), "IsEliminated", nameof(No));
            Prop(type.Assembly.GetType("BellumCivile.BellumCivileOptions"), "EnableDynamicRelationDrift", nameof(Yes));
            Prop(type, "CurrentDay", nameof(Day));
            Prop(typeof(CampaignTime), "DaysInYear", nameof(Year));
            foreach (var pair in new[] { new[] { "GetNaturalRelationRaw", nameof(Natural) }, new[] { "GetRawRelation", nameof(GetRaw) },
                new[] { "SetRawRelation", nameof(SetRaw) }, new[] { "RebuildObjectResolutionCaches", nameof(Objects) } })
                harmony.Patch(AccessTools.Method(type, pair[0]), prefix: new HarmonyMethod(typeof(RelationExpansionTests), pair[1]));
            bool Eligible(Hero a, Hero b) => (bool)AccessTools.Method(type, "ShouldAffectPair").Invoke(null, new object[] { a, b });
            check(Eligible(_player, son), "Same-clan adults enter personal memory system");
            check(Eligible(_player, notable) && Eligible(son, notable), "Player and noble notable pairs are eligible");
            check(Eligible(notable, otherNotable), "Actual notable-to-notable events can use personal memory storage");
            check(!Eligible(_player, _player), "Self-relation remains excluded");
            Children.Add(son); check(!Eligible(_player, son), "Children remain excluded"); Children.Clear();
            var baseline = type.Assembly.GetType("BellumCivile.DynamicRelationBaselineHelper");
            harmony.Patch(AccessTools.Method(baseline, "CalculateRaw"), prefix: new HarmonyMethod(typeof(RelationExpansionTests), nameof(Natural)));
            check((int)AccessTools.Method(baseline, "CalculatePoliticalConditionsRaw").Invoke(null, new object[] { _player, son }) == 0,
                "Same-clan pairs skip all inter-house political modifiers");
            check((int)AccessTools.Method(baseline, "CalculateFoundationRaw").Invoke(null, new object[] { notable, _player }) == 0,
                "Notables do not acquire a noble trait/culture starting score");

            foreach (Hero target in new[] { son, notable })
            foreach (int opening in new[] { -35, 0, 35, 60, 100 })
            {
                _day = 100; Raw.Clear(); Raw[Key(_player, target)] = opening;
                var behavior = new DynamicRelationBehavior(); Objects(behavior);
                int Read() => behavior.GetRelationForRead(_player, target, Raw[Key(_player, target)]);
                int initial = opening == 0 && target == son ? 20 : opening;
                check(Read() == initial, "A fresh relationship starts naturally; existing nonzero relations are preserved");
                if (target == notable && opening == 0)
                {
                    var materialized = (IDictionary)AccessTools.Field(type, "_runtimeMaterializedPairValues").GetValue(behavior);
                    check(materialized.Count == 0, "Viewing neutral notable creates no materialized pair");
                    var savedNeutral = new Store(); behavior.SyncData(savedNeutral);
                    check(((Dictionary<string, int>)savedNeutral.Data["BellumCivile_RelationOpeningAdjustments"]).Count == 0,
                        "Neutral notable inspection creates no saved opening record");
                }
                int change = opening == 100 ? -5 : 5;
                var state = behavior.PrepareRelationSet(_player, target);
                Raw[Key(_player, target)] = initial + change;
                using (RelationMemoryService.Begin("test_favor", 1))
                    behavior.CaptureRelationSet(_player, target, initial + change, state);
                check(Read() == initial + change, "New relation change is captured once on top of opening history");
                var save = new Store(); behavior.SyncData(save);
                var loaded = new DynamicRelationBehavior(); save.IsLoading = true; loaded.SyncData(save);
                check(loaded.GetRelationForRead(_player, target, Raw[Key(_player, target)]) == initial + change,
                    "Opening adjustment and event memory survive behavior save/load");
                _day = 10000;
                check(loaded.GetRelationForRead(_player, target, Raw[Key(_player, target)]) == (target == notable ? 0 : 20),
                    "Expired opening history and event return to current natural baseline");
                var expiredSave = new Store(); loaded.SyncData(expiredSave); expiredSave.IsLoading = true;
                var expiredReload = new DynamicRelationBehavior(); expiredReload.SyncData(expiredSave);
                check(expiredReload.GetRelationForRead(_player, target, Raw[Key(_player, target)]) == (target == notable ? 0 : 20),
                    "Save/load cannot recreate expired opening history");
            }
            _day = 100; Raw[Key(_player, notable)] = 60;
            var tooltipBehavior = new DynamicRelationBehavior(); Objects(tooltipBehavior);
            object[] tooltipArgs = { notable, 0, null };
            bool built = (bool)AccessTools.Method(type, "TryBuildEncyclopediaThresholdTooltip").Invoke(tooltipBehavior, tooltipArgs);
            check(built && (int)tooltipArgs[1] == 60 && ((IList)tooltipArgs[2]).Count > 1,
                "Notable encyclopedia tooltip displays preserved actual personal relation");
            check((bool)AccessTools.Method(type, "CanBuildPlayerRelationTooltip").Invoke(tooltipBehavior, new object[] { _player, son }),
                "Player household members can display the relation tooltip");
            var oldSave = new Store { IsLoading = true };
            oldSave.Data["BellumCivile_RelationOpeningAdjustments"] = null;
            var legacy = new DynamicRelationBehavior(); legacy.SyncData(oldSave);
            check(legacy.GetRelationForRead(_player, notable, 60) == 60, "Legacy save without opening history initializes safely");

            // Reconstruct the prior permanent-offset save format rather than testing only new saves.
            foreach (int value in new[] { -15, 15 })
            {
                _day = 100; Raw[Key(_player, notable)] = value;
                var seed = new DynamicRelationBehavior(); Objects(seed);
                seed.GetRelationForRead(_player, notable, value);
                var permanent = new Store(); seed.SyncData(permanent);
                permanent.Data["BellumCivile_RelationMemories"] = new List<RelationMemoryRecord>();
                permanent.Data["BellumCivile_RelationOpeningAdjustments"] = new Dictionary<string, int> { [Key(_player, notable)] = value };
                permanent.Data["BellumCivile_MemoryDurationMultiplier"] = 2f;
                permanent.IsLoading = true;
                var migrated = new DynamicRelationBehavior(); migrated.SyncData(permanent);
                check(migrated.GetRelationForRead(_player, notable, value) == value, "Permanent opening upgrade preserves positive and negative totals");
                var converted = new Store(); migrated.SyncData(converted);
                var records = (List<RelationMemoryRecord>)converted.Data["BellumCivile_RelationMemories"];
                check(records.Count == 1 && records[0].SourceId == RelationMemorySources.PriorPersonalHistory,
                    "Permanent opening becomes one named personal memory");
                float expectedDays = 10 * Math.Max(1, CampaignTime.DaysInYear);
                check(Math.Abs(records[0].ExpiryDay - 100 - expectedDays) < .1f,
                    "Pre-session migration respects saved duration multiplier");
                check(((Dictionary<string, int>)converted.Data["BellumCivile_RelationOpeningAdjustments"]).Count == 0,
                    "Permanent opening save key is emptied after conversion");
                converted.IsLoading = true;
                var once = new DynamicRelationBehavior(); once.SyncData(converted);
                check(once.GetRelationForRead(_player, notable, value) == value, "Converted opening is not duplicated on reload");
                _day = 10000;
                check(once.GetRelationForRead(_player, notable, value) == 0, "Converted positive and negative opening memories both expire");
            }

            var companion = Hero("companion");
            var noble = Hero("noble");
            Houses[noble] = Blank<Clan>(); Houses[noble].StringId = "noble_house";
            CheckOpeningHistory(check, companion, noble);
            harmony.Patch(AccessTools.Method(baseline, "CalculateKinshipBaselineIncrease"), prefix: new HarmonyMethod(typeof(RelationExpansionTests), nameof(KinshipIncrease)));
            foreach (int opening in new[] { -35, 0, 35, 100 })
            {
                _kinshipIncrease = 0; _day = 100; Raw[Key(_player, son)] = opening;
                var before = new DynamicRelationBehavior(); Objects(before);
                if (opening == 0)
                {
                    // The old version had explicitly preserved this neutral score against a +20 baseline.
                    var old = new Store { IsLoading = true };
                    old.Data["BellumCivile_RelationOpeningAdjustments"] = new Dictionary<string, int> { [Key(_player, son)] = -20 };
                    before.SyncData(old);
                }
                check(before.GetRelationForRead(_player, son, opening) == opening, "Pre-kinship save seeded");
                var state = before.PrepareRelationSet(_player, son);
                int change = opening == 100 ? -5 : 5;
                Raw[Key(_player, son)] = opening + change;
                using (RelationMemoryService.Begin("migration_favor", 1)) before.CaptureRelationSet(_player, son, opening + change, state);
                var saved = new Store(); before.SyncData(saved);
                saved.Data.Remove("BellumCivile_BloodKinshipBaselineMigrated");
                _kinshipIncrease = 20;
                var upgraded = new DynamicRelationBehavior(); saved.IsLoading = true; upgraded.SyncData(saved);
                check(upgraded.GetRelationForRead(_player, son, Raw[Key(_player, son)]) == opening + change,
                    "Old tracked household pair keeps its visible total after kinship upgrade");
                var again = new Store(); upgraded.SyncData(again);
                var reloaded = new DynamicRelationBehavior(); again.IsLoading = true; reloaded.SyncData(again);
                check(reloaded.GetRelationForRead(_player, son, Raw[Key(_player, son)]) == opening + change,
                    "Kinship migration runs once across save/load");
                _day = 10000;
                check(reloaded.GetRelationForRead(_player, son, Raw[Key(_player, son)]) == 40,
                    "Kinship migration offsets expire with personal history");
            }
            var otherHouse = Blank<Clan>(); otherHouse.StringId = "other_house"; Houses[son] = otherHouse;
            _day = 100; Raw[Key(_player, son)] = 0;
            var crossHouse = new DynamicRelationBehavior(); Objects(crossHouse);
            check(crossHouse.GetRelationForRead(_player, son, 0) == 40,
                "Fresh cross-house blood relatives benefit from their natural bond");
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
            AccessTools.PropertySetter(type, "Instance").Invoke(null, new object[] { previous });
            Houses.Clear(); Heroes.Clear(); Notables.Clear(); Children.Clear(); Raw.Clear();
            _kinshipIncrease = 0;
        }
    }
}
