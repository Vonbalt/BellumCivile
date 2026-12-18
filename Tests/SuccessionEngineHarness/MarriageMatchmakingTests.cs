using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using BellumCivile;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Library;

internal static class MarriageMatchmakingTests
{
    private sealed class Manager : ICampaignBehaviorManager
    {
        private readonly List<CampaignBehaviorBase> _items = new List<CampaignBehaviorBase>();
        public T GetBehavior<T>() => _items.OfType<T>().FirstOrDefault();
        public IEnumerable<T> GetBehaviors<T>() => _items.OfType<T>();
        public void AddBehavior(CampaignBehaviorBase b) { _items.Add(b); }
        public void RemoveBehavior<T>() where T : CampaignBehaviorBase { }
        public void ClearBehaviors() { }
        public void InitializeCampaignBehaviors(IEnumerable<CampaignBehaviorBase> b) { }
        public void LoadBehaviorData() { }
        public void RegisterEvents() { }
    }
    private static int _day;
    private static int _rolls, _searches;
    private static bool _available, _refused;
    private static int _remainingTestWork;
    private static bool _family;
    private static Hero _hero;
    private static Kingdom _realm, _parent, _otherParent, _shell, _otherShell;
    private static Clan _first, _second;
    private static FactionObject _firstFaction, _secondFaction;
    private static bool _rebels;
    private static bool _feud;
    private static bool FeudParent(ref Kingdom __result) { __result = _feud ? _parent : null; return false; }
    private static bool Day(ref int __result) { __result = _day; return false; }
    private static int _interval;
    private static bool Interval(ref int __result) { __result = _interval; return false; }
    private static bool Year(ref int __result) { __result = 24; return false; }
    private static bool Available(ref bool __result) { __result = _available; return false; }
    private static bool Yes(ref bool __result) { __result = true; return false; }
    private static bool Family(ref bool __result) { __result = _family; return false; }
    private static bool NoCourt(ref CourtAgendaBehavior __result) { __result = null; return false; }
    private static bool Roll(ref float __result) { _rolls++; __result = .5f; return false; }
    private static bool Chance(ref float __result) { __result = 1; return false; }
    private static bool Need(ref float __result) { __result = 99; return false; }
    private static bool Label(ref string __result) { __result = "test marriage hero"; return false; }
    private static bool Skip() => false;
    private static bool House(ref Clan __result) { __result = _first; return false; }
    private static bool Heroes(ref IEnumerable<Hero> __result)
    { __result = new[] { _hero }; return false; }
    private static bool Search(object[] __args, ref int __result)
    {
        int budget = (int)__args[1];
        if (_remainingTestWork > budget)
        {
            _remainingTestWork -= budget;
            __args[4] = false;
            __result = budget;
            return false;
        }
        _searches++;
        var type = typeof(StrategicMarriageBehavior).Assembly.GetType("BellumCivile.Behaviors.BellumMarriageEvaluationStats");
        object stats = Activator.CreateInstance(type, nonPublic: true);
        AccessTools.Field(stats.GetType(), "TemporaryParticipants").SetValue(stats, _refused ? 0 : 1);
        AccessTools.Field(stats.GetType(), "LegalPairs").SetValue(stats, _refused ? 1 : 0);
        __args[3] = stats;
        __args[4] = true;
        __result = Math.Max(1, _remainingTestWork);
        _remainingTestWork = 0;
        return false;
    }
    private static bool Player(ref Clan __result) { __result = null; return false; }
    private static bool Realm(Clan __instance, ref Kingdom __result)
    { __result = _rebels ? (__instance == _first ? _shell : _otherShell) : _realm; return false; }
    private static bool Membership(Clan clan, ref FactionObject activeFaction, ref Kingdom rebelKingdom, ref bool __result)
    {
        activeFaction = clan == _first ? _firstFaction : _secondFaction;
        rebelKingdom = clan == _first ? _shell : _otherShell;
        __result = _rebels; return false;
    }

    internal static void Run(Action<bool, string> check)
    {
        T Blank<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));
        var assembly = typeof(StrategicMarriageBehavior).Assembly;
        var rules = assembly.GetType("BellumCivile.Behaviors.MarriageMatchmakingRules");
        var departure = AccessTools.Method(rules, "DepartureCost");
        var window = AccessTools.Method(rules, "InWindow");
        CheckSearchBudget(check, assembly);
        CheckSearchGeography(check, assembly);
        float Cost(bool leaves, bool fertile, int remaining, bool royal, float risk = 1) =>
            (float)departure.Invoke(null, new object[] { leaves, fertile, remaining, royal, risk });
        foreach (bool fertile in new[] { false, true })
        foreach (bool royal in new[] { false, true })
        for (int remaining = 0; remaining < 8; remaining++)
        {
            check(Cost(false, fertile, remaining, royal) == 0, "A receiving house never pays a departure or reserve penalty");
            check(Cost(true, fertile, remaining, royal) >= 0 && Cost(true, fertile, remaining, royal) <= 45,
                "Departure score remains bounded; household retention and survival eligibility are checked separately");
            if (remaining > 0) check(Cost(true, fertile, remaining, royal) <= Cost(true, fertile, remaining - 1, royal),
                "Additional household prospects never increase departure reluctance");
        }
        check(Cost(true, false, 0, false) == 25 && Cost(true, false, 1, false) == 12.5f && Cost(true, false, 2, false) == 0,
            "Last prospect, one remaining prospect and genuine spares have different household costs");
        check(Cost(true, false, 0, true) == 45 && Cost(true, false, 1, true) == 22.5f,
            "Royal reserve cost is directional and not stacked with household cost");
        check(Cost(true, true, 0, false) == 0, "An existing reproductive household avoids an invented extinction cost");
        check(Cost(true, true, 0, true, 0) == 0 && Cost(true, true, 0, true, .5f) == 22.5f,
            "Royal reserve concern follows the house's actual survival risk");
        foreach (int days in new[] { 12, 24, 84, 365 })
        for (int offset = 0; offset < days; offset++)
        for (int day = 0; day < days; day++)
        {
            bool actual = (bool)window.Invoke(null, new object[] { days * 3 + day, days, offset });
            check(actual == (day >= offset && day <= Math.Min(days - 1, offset + Math.Min(7, Math.Max(3, days / 4)))),
                "Availability window is distributed, bounded and cannot leak across annual boundary");
        }
        // Same realm/culture, equal ages/tier, need99, no relationship or claim benefits.
        float bloodline = 75 + 99 * .25f;
        check(bloodline - Cost(true, false, 2, false) >= 95 && bloodline - Cost(true, false, 0, false) < 95,
            "Spare-relative marriage is acceptable without treating last-relative departure as equally harmless");
        check(bloodline - Cost(true, false, 0, true) + 45 >= 95,
            "A sufficiently valuable strategic benefit can outweigh even the largest royal reserve concern");

        var type = typeof(StrategicMarriageBehavior);
        var helper = assembly.GetType("BellumCivile.Behaviors.BellumMarriageStrategyHelper");
        var h = new Harmony("bellum.test.marriage_matchmaking");
        void Patch(MethodBase method, string prefix) => h.Patch(method, prefix: new HarmonyMethod(typeof(MarriageMatchmakingTests), prefix));
        _realm = Blank<Kingdom>(); _parent = Blank<Kingdom>(); _otherParent = Blank<Kingdom>();
        _shell = Blank<Kingdom>(); _otherShell = Blank<Kingdom>();
        _first = Blank<Clan>(); _second = Blank<Clan>(); _first.StringId = "marriage_window_house";
        _firstFaction = Blank<FactionObject>();
        _secondFaction = Blank<FactionObject>();
        AccessTools.Field(typeof(FactionObject), "_parentKingdom").SetValue(_firstFaction, _parent);
        AccessTools.Field(typeof(FactionObject), "_parentKingdom").SetValue(_secondFaction, _otherParent);
        var scheduler = new StrategicMarriageBehavior();
        var previousCampaign = Campaign.Current;
        Dictionary<string, int> Dict(string name) => (Dictionary<string, int>)AccessTools.Field(type, name).GetValue(scheduler);
        bool Due() => (bool)AccessTools.Method(type, "ShouldEvaluateToday").Invoke(scheduler, new object[] { _first });
        try
        {
            _rebels = false;
            Patch(AccessTools.PropertyGetter(type, "CurrentDay"), nameof(Day));
            Patch(AccessTools.Method(type, "GetCampaignDaysInYear"), nameof(Year));
            _interval = 24;
            Patch(AccessTools.PropertyGetter(assembly.GetType("BellumCivile.BellumCivileOptions"), "MarriageEvaluationIntervalDays"), nameof(Interval));
            Patch(AccessTools.PropertyGetter(typeof(Clan), "PlayerClan"), nameof(Player));
            Patch(AccessTools.PropertyGetter(typeof(Clan), "Kingdom"), nameof(Realm));
            Patch(AccessTools.Method(typeof(FactionManagerBehavior), "IsClanOnActiveCivilWarRebelSide"), nameof(Membership));
            int offset = (int)AccessTools.Method(assembly.GetType("BellumCivile.Behaviors.MarriageOutcome"), "AnnualOffset")
                .Invoke(null, new object[] { _first.StringId, 24 });
            _day = 240 + offset;
            check(Due(), "House can use its original annual slot");
            _day++;
            check(Due(), "An unavailable house can use its annual slot on a later day in the window");
            Dict("_lastHouseEvaluationYear")[_first.StringId] = 10;
            check(!Due(), "Existing old-save annual receipt without pending search cannot be rerolled");
            Dict("_pendingMarriageYear")[_first.StringId] = 10;
            Dict("_marriageSearchCount")[_first.StringId] = 1;
            Dict("_nextMarriageSearchDay")[_first.StringId] = _day + 1;
            check(!Due(), "Pending accepted annual roll respects its retry interval");
            _day++;
            check(Due(), "Pending search resumes without reopening annual roll");
            Dict("_marriageSearchCount")[_first.StringId] = 3;
            check(!Due(), "At most three searches are permitted per successful annual roll");
            AccessTools.Method(type, "CloseMarriageSearch").Invoke(scheduler, new object[] { _first });
            check(!Due() && Dict("_pendingMarriageYear").Count == 0,
                "Closing a refused or completed opportunity retains the annual receipt");
            _rebels = true;
            var factions = Blank<FactionManagerBehavior>();
            var opposing = AccessTools.Method(helper, "AreClansOnOppositeActiveCivilWarSides");
            check(!(bool)opposing.Invoke(null, new object[] { _first, _second, factions }),
                "Separate rebellions in unrelated parent realms do not invent hostility between houses");
            AccessTools.Field(typeof(FactionObject), "_parentKingdom").SetValue(_secondFaction, _parent);
            check((bool)opposing.Invoke(null, new object[] { _first, _second, factions }),
                "Rival sides in one three-way civil war remain excluded from matchmaking");

            _rebels = false;
            var manager = new Manager(); manager.AddBehavior(factions); manager.AddBehavior(Blank<ClaimFeudWarBehavior>());
            var campaign = Blank<Campaign>(); campaign.AddCampaignBehaviorManager(manager);
            AccessTools.PropertySetter(typeof(Campaign), "Current").Invoke(null, new object[] { campaign });
            Patch(AccessTools.Method(typeof(ClaimFeudWarBehavior), "GetParentKingdomForTemporaryRealm"), nameof(FeudParent));
            var politicalRealm = AccessTools.Method(helper, "MarriagePoliticalRealm");
            _feud = false;
            check(politicalRealm.Invoke(null, new object[] { _first }) == _realm, "An independent or ordinary house retains its real political realm");
            _feud = true;
            check(politicalRealm.Invoke(null, new object[] { _first }) == _parent, "Private-feud shell resolves to its parent solely for marriage political scoring");
            _feud = false; _rebels = true;
            check(politicalRealm.Invoke(null, new object[] { _first }) == _parent, "Active civil-war house uses its parent for political-home scoring");
            _rebels = false;
            check(politicalRealm.Invoke(null, new object[] { _first }) == _realm, "Ended rebellion does not permanently attach an independent house to an old realm");
            _hero = Blank<Hero>();
            Patch(AccessTools.Method(assembly.GetType("BellumCivile.HouseholdMembership"), "Members"), nameof(Heroes));
            Patch(AccessTools.PropertyGetter(typeof(Hero), "Clan"), nameof(House));
            Patch(AccessTools.PropertyGetter(typeof(CourtAgendaBehavior), "Current"), nameof(NoCourt));
            Patch(AccessTools.PropertyGetter(assembly.GetType("BellumCivile.BellumCivileOptions"), "EnableBellumStrategicMarriageLogic"), nameof(Yes));
            Patch(AccessTools.Method(type, "FlushSummaryIfYearChanged"), nameof(Skip));
            Patch(AccessTools.Method(type, "HeroLabel"), nameof(Label));
            Patch(AccessTools.Method(type, "TraceMarriage"), nameof(Skip));
            Patch(AccessTools.Method(helper, "IsStrategicMarriageInitiator"), nameof(Available));
            Patch(AccessTools.Method(helper, "CalculateMarriageOpportunity"), nameof(Chance));
            Patch(AccessTools.Method(helper, "CalculateDynasticNeed"), nameof(Need));
            Patch(AccessTools.Method(type, "AdvanceScheduledMarriageSearch"), nameof(Search));
            Patch(AccessTools.Method(assembly.GetType("BellumCivile.HouseholdMembership"), "IsFamily"), nameof(Family));
            Patch(AccessTools.PropertyGetter(typeof(MBRandom), "RandomFloat"), nameof(Roll));
            for (int i = 0; offset > 10; i++)
            {
                _first.StringId = "marriage_defer_" + i;
                offset = (int)AccessTools.Method(assembly.GetType("BellumCivile.Behaviors.MarriageOutcome"), "AnnualOffset")
                    .Invoke(null, new object[] { _first.StringId, 24 });
            }
            scheduler = new StrategicMarriageBehavior(); _day = 240 + offset;
            _available = false; _refused = false; _family = true; _rolls = _searches = 0;
            void Discover() => AccessTools.Method(type, "OnDailyTickClan").Invoke(scheduler, new object[] { _first });
            void Hour() => AccessTools.Method(type, "ProcessScheduledMarriageSearches").Invoke(scheduler, null);
            void Tick() { Discover(); Hour(); }
            Tick();
            check(_rolls == 0 && _searches == 0, "Temporary absence does not consume or roll the annual opportunity");
            _available = true; _day++; Tick();
            check(_rolls == 1 && _searches == 1, "House recovering inside its window gets one ordinary annual roll");
            _day++; Tick();
            check(_rolls == 1 && _searches == 1, "Daily ticks do not bypass the three-day search retry interval");
            _day += 2; Tick();
            check(_rolls == 1 && _searches == 2, "Temporary-blocker search retries reuse the successful annual roll");
            // Rehydrate the exact saved dictionaries, rather than trusting transient runtime state.
            var restored = new StrategicMarriageBehavior();
            foreach (var name in new[] { "_lastHouseEvaluationYear", "_pendingMarriageYear", "_nextMarriageSearchDay", "_marriageSearchCount" })
                AccessTools.Field(type, name).SetValue(restored, new Dictionary<string, int>(Dict(name)));
            scheduler = restored; Tick();
            check(_rolls == 1 && _searches == 2, "Restored retry receipts cannot reroll or repeat a search on load");
            scheduler = new StrategicMarriageBehavior(); _day = 240 + offset; _refused = true; _rolls = _searches = 0;
            Tick(); _day += 3; Tick();
            check(_rolls == 1 && _searches == 1, "A genuine scored refusal closes the ordinary opportunity instead of soliciting daily consent");
            _family = false;
            _day = 240 + (offset + 12) % 24;
            Tick();
            check(_rolls == 2 && _searches == 2 && Dict("_lastHouseEvaluationYear")[_first.StringId] == 10
                && Dict("_lastHouseholdEvaluationYear")[_first.StringId] == 10,
                "A spent dynasty opportunity does not consume the separately staggered household opportunity");
            Tick();
            check(_rolls == 2 && _searches == 2, "Household refusal cannot reroll on another daily tick");
            _day += 24; _refused = false; Tick();
            check(_rolls == 3 && _searches == 3 && Dict("_pendingHouseholdMarriageYear")[_first.StringId] == 11,
                "Household opportunity resets in a new year and owns its independent retry state");
            AccessTools.Method(type, "RecordCourtMarriageOpportunity").Invoke(scheduler, new object[] { _first, null, false });
            check(Dict("_pendingHouseholdMarriageYear").Count == 1 && Dict("_householdSearchCount")[_first.StringId] == 1,
                "Court-sponsored dynastic receipt cannot close an ongoing household search");
            var saved = new Store(); scheduler.SyncData(saved); saved.IsLoading = true;
            scheduler = new StrategicMarriageBehavior(); scheduler.SyncData(saved); Tick();
            check(_rolls == 3 && _searches == 3,
                "Actual behavior save/load retains both annual channels and their retry clocks");
            _day += 3; Tick();
            check(_rolls == 3 && _searches == 4, "Restored household search retries without a second chance roll");
            saved.Data.Keys.Where(k => k.Contains("Household")).ToList().ForEach(k => saved.Data.Remove(k));
            scheduler = new StrategicMarriageBehavior(); scheduler.SyncData(saved);
            check(Dict("_lastHouseholdEvaluationYear").Count == 0 && Dict("_lastHouseEvaluationYear").Count == 1,
                "Old saves initialize household scheduling without erasing their dynastic annual receipts");

            scheduler = new StrategicMarriageBehavior();
            _day = 240 + offset; _family = true; _refused = true; _remainingTestWork = 1200; _rolls = _searches = 0;
            Discover(); Discover();
            check(_rolls == 1 && _searches == 0 && Dict("_queuedDynastySearches").Count == 1,
                "Daily discovery queues the search once without evaluating pairs");
            Hour();
            check(_remainingTestWork == 432 && _searches == 0 && Dict("_marriageSearchCount")[_first.StringId] == 0,
                "An oversized scan resumes next hour without consuming a retry or running past the hourly budget");
            var inFlight = new Store(); scheduler.SyncData(inFlight); inFlight.IsLoading = true;
            scheduler = new StrategicMarriageBehavior(); scheduler.SyncData(inFlight);
            _remainingTestWork = 1200;
            _day = 251 + offset; // Outside the old availability window, but the roll was already made.
            Discover(); Hour(); Hour();
            check(_rolls == 1 && _searches == 1 && Dict("_queuedDynastySearches").Count == 0,
                "A queued search survives save/load and the availability window without rerolling");

            // Simulate a pre-pacing save at the end of a 24-day year with a search in flight.
            foreach (var key in inFlight.Data.Keys.Where(k => k.Contains("MarriageReview")).ToList())
                inFlight.Data.Remove(key);
            _interval = 84;
            _day = 240 + offset;
            scheduler = new StrategicMarriageBehavior(); scheduler.SyncData(inFlight);
            int Cycle() => (int)AccessTools.PropertyGetter(type, "CurrentReviewIndex").Invoke(scheduler, null);
            check(Cycle() == 10 && !Due(), "Legacy receipts retain their index and prevent a second opportunity");
            _day = 264;
            check(Cycle() == 11, "Moving to 84-day matchmaking advances the index once at the old boundary");
            _interval = 24;
            var cycleSave = new Store(); scheduler.SyncData(cycleSave); cycleSave.IsLoading = true;
            scheduler = new StrategicMarriageBehavior(); scheduler.SyncData(cycleSave);
            _day = 347;
            check(Cycle() == 11, "Reloading with a different slider preserves the active cycle");
            _day = 348 + offset;
            check(Cycle() == 12 && Due(), "Next cycle adopts the shorter interval with offsets relative to its own start");
            _day += 24;
            check(Cycle() == 13, "Subsequent short cycles proceed at the new cadence");
        }
        finally
        {
            h.UnpatchAll(h.Id);
            _remainingTestWork = 0;
            AccessTools.PropertySetter(typeof(Campaign), "Current").Invoke(null, new object[] { previousCampaign });
        }
    }

    private static void CheckSearchBudget(Action<bool, string> check, Assembly assembly)
    {
        var searchType = assembly.GetType("BellumCivile.Behaviors.BellumMarriageStrategyHelper+ScheduledMarriageSearch");
        var advance = AccessTools.Method(searchType, "Advance");
        var steps = AccessTools.Field(searchType, "_steps");
        var complete = AccessTools.PropertyGetter(searchType, "Complete");
        foreach (int realms in new[] { 9, 55 })
        {
            int visited = 0;
            IEnumerable<bool> Sample()
            {
                for (int i = 0; i < realms * 120; i++) { visited++; yield return true; }
            }
            object search = FormatterServices.GetUninitializedObject(searchType);
            steps.SetValue(search, Sample().GetEnumerator());
            int hours = 0;
            while (!(bool)complete.Invoke(search, null))
            {
                int before = visited;
                int used = (int)advance.Invoke(search, new object[] { 768 });
                check(used == visited - before && used <= 768, "Search slices count and cap work on a " + realms + "-realm fixture");
                hours++;
            }
            check(visited == realms * 120 && hours == (realms * 120 + 767) / 768,
                "Budgeting spreads rather than drops work on a " + realms + "-realm fixture");
        }
    }

    private static void CheckSearchGeography(Action<bool, string> check, Assembly assembly)
    {
        var scope = assembly.GetType("BellumCivile.Behaviors.MarriageSearchScope");
        var pass = AccessTools.Method(scope, "DistantPass");
        string Pass(bool household, bool royal, bool viable, float risk, int local) =>
            pass.Invoke(null, new object[] { household, royal, viable, risk, local }).ToString();
        check(Pass(false, false, true, 1, 1) == "None" && Pass(true, false, true, 1, 1) == "None",
            "A viable local match ends the ordinary distant search, even with a stressed house");
        check(Pass(false, true, true, 0, 5) == "RoyalHouses" && Pass(true, true, true, 0, 5) == "None",
            "A royal dynastic search may still consider another Crown, not a retainer match");
        check(Pass(false, false, false, .5f, 4) == "AnyHouse" && Pass(false, false, false, .49f, 4) == "None",
            "An urgent dynasty with no agreed match can look beyond a well-populated local pool");
        check(Pass(true, false, false, 0, 1) == "AnyHouse" && Pass(true, false, false, 1, 2) == "None",
            "Thin local pools allow distant fallback, but household search does not borrow dynastic urgency");
        var start = AccessTools.Method(scope, "DistantStart");
        int Start(int day) => (int)start.Invoke(null, new object[] { "house", day, 55 });
        check(Enumerable.Range(800, 55).Select(Start).Distinct().Count() == 55 && Start(800) == Start(800),
            "Distant search windows rotate across realms and remain deterministic on reload");

        var graphType = assembly.GetType("BellumCivile.Behaviors.MarriageRealmGeography");
        object Graph(bool known) => Activator.CreateInstance(graphType, BindingFlags.NonPublic | BindingFlags.Instance,
            null, new object[] { known }, null);
        var knownGraph = Graph(true);
        var first = FormatterServices.GetUninitializedObject(typeof(Kingdom));
        var second = FormatterServices.GetUninitializedObject(typeof(Kingdom));
        var third = FormatterServices.GetUninitializedObject(typeof(Kingdom));
        var local = AccessTools.Method(graphType, "IsLocal");
        bool Local(object graph, object a, object b) => (bool)local.Invoke(graph, new[] { a, b });
        AccessTools.Method(graphType, "Add").Invoke(knownGraph, new[] { first, second });
        AccessTools.Method(graphType, "Add").Invoke(knownGraph, new[] { second, third });
        check(Local(knownGraph, first, first) && Local(knownGraph, first, second) && Local(knownGraph, second, first)
            && !Local(knownGraph, first, third), "Only direct neighbors are local, and a map edge counts in both directions");
        check(Local(Graph(false), first, third), "Missing geography preserves matchmaking rather than excluding unknown realms");
    }

    private sealed class Store : IDataStore
    {
        internal readonly Dictionary<string, object> Data = new Dictionary<string, object>();
        public bool IsLoading { get; set; }
        public bool IsSaving => !IsLoading;
        public bool SyncData<T>(string key, ref T value)
        {
            if (IsSaving)
            {
                Data[key] = value is Dictionary<string, int> dictionary ? new Dictionary<string, int>(dictionary) : (object)value;
                return true;
            }
            value = Data.TryGetValue(key, out var saved) ? (T)saved : default(T);
            return saved != null;
        }
    }
}
