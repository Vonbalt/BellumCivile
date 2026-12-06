using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using BellumCivile;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Library;

internal static class OpeningCivilWarTests
{
    private sealed class Behaviors : ICampaignBehaviorManager
    {
        internal readonly List<CampaignBehaviorBase> Items = new List<CampaignBehaviorBase>();
        public T GetBehavior<T>() => Items.OfType<T>().FirstOrDefault();
        public IEnumerable<T> GetBehaviors<T>() => Items.OfType<T>();
        public void AddBehavior(CampaignBehaviorBase behavior) => Items.Add(behavior);
        public void RemoveBehavior<T>() where T : CampaignBehaviorBase => Items.RemoveAll(item => item is T);
        public void ClearBehaviors() => Items.Clear();
        public void InitializeCampaignBehaviors(IEnumerable<CampaignBehaviorBase> behaviors) => Items.AddRange(behaviors);
        public void LoadBehaviorData() { }
        public void RegisterEvents() { }
    }

    private sealed class Store : IDataStore
    {
        private readonly Dictionary<string, object> _data = new Dictionary<string, object>();
        public bool IsLoading { get; set; }
        public bool IsSaving => !IsLoading;
        public bool SyncData<T>(string key, ref T value)
        {
            if (IsSaving) _data[key] = value;
            else if (_data.TryGetValue(key, out object saved)) value = (T)saved;
            else return false;
            return true;
        }
    }

    private static Kingdom _crown, _shell, _neighbor, _rival;
    private static bool _atWar;
    private static bool _rebelCrownBlockedDuringBackfill;
    private const string CrownTitleId = "bc_title_kingdom_test_crown";
    private static readonly Dictionary<Clan, Kingdom> Homes = new Dictionary<Clan, Kingdom>();
    private static readonly Dictionary<Kingdom, Clan> Rulers = new Dictionary<Kingdom, Clan>();
    private static readonly Dictionary<Clan, Hero> Heads = new Dictionary<Clan, Hero>();
    private static bool No(ref bool __result) { __result = false; return false; }
    private static bool Yes(ref bool __result) { __result = true; return false; }
    private static bool Now(ref CampaignTime __result) { __result = CampaignTime.Zero; return false; }
    private static bool Skip() => false;
    private static bool All(ref MBReadOnlyList<Kingdom> __result)
    {
        __result = new MBReadOnlyList<Kingdom>(new[] { _crown, _shell, _neighbor, _rival });
        return false;
    }
    private static bool Clans(Kingdom __instance, ref MBReadOnlyList<Clan> __result)
    {
        __result = new MBReadOnlyList<Clan>(Homes.Where(pair => pair.Value == __instance).Select(pair => pair.Key).ToList());
        return false;
    }
    private static bool Home(Clan __instance, ref Kingdom __result) { __result = Homes[__instance]; return false; }
    private static bool Ruler(Kingdom __instance, ref Clan __result) { Rulers.TryGetValue(__instance, out __result); return false; }
    private static bool Head(Clan __instance, ref Hero __result) { __result = Heads[__instance]; return false; }
    private static bool ClanById(string __0, ref Clan __result)
    {
        __result = Homes.Keys.FirstOrDefault(clan => clan.StringId == __0);
        return false;
    }
    private static bool War(Kingdom __instance, IFaction __0, ref bool __result)
    {
        __result = (_atWar && ((__instance == _shell && __0 == _crown) || (__instance == _crown && __0 == _shell)))
            || (__instance == _neighbor && __0 == _rival) || (__instance == _rival && __0 == _neighbor);
        return false;
    }
    private static bool Backfill(FeudalTitleBehavior __instance, out bool changed)
    {
        var ensure = AccessTools.Method(typeof(FeudalTitleBehavior), "EnsureKingdomTitle", new[] { typeof(Kingdom), typeof(string) });
        _rebelCrownBlockedDuringBackfill = ensure.Invoke(__instance, new object[] { _shell, "test backfill" }) == null;
        var registry = (Dictionary<string, FeudalTitleRecord>)AccessTools.Field(typeof(FeudalTitleBehavior), "_titlesById").GetValue(__instance);
        registry.Add(CrownTitleId, new FeudalTitleRecord(CrownTitleId, "Westreach", FeudalTitleType.Kingdom,
            "test_loyal_house", "test_loyal_house", "", "test_capital", "test_crown", 0, 0));
        changed = false;
        return false;
    }
    private static T Blank<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));

    internal static void Run(Action<bool, string> check)
    {
        var harmony = new Harmony("bellum.tests.opening_civil_war");
        void Patch(MethodBase original, string prefix) =>
            harmony.Patch(original, prefix: new HarmonyMethod(typeof(OpeningCivilWarTests), prefix));
        object Call(object owner, string method, params object[] args) =>
            AccessTools.Method(owner.GetType(), method).Invoke(owner, args);
        var mod = typeof(FactionObject).Assembly;
        var helper = mod.GetType("BellumCivile.BellumKingdomVisibilityHelper", true);
        var validPermanent = AccessTools.Method(typeof(FeudalTitleBehavior), "IsValidPermanentKingdom");
        bool Temporary(Kingdom realm) =>
            (bool)AccessTools.Method(helper, "IsCivilWarShell").Invoke(null, new object[] { realm });
        var setCampaign = AccessTools.PropertySetter(typeof(Campaign), "Current");
        var oldCampaign = Campaign.Current;

        try
        {
            var campaign = Blank<Campaign>();
            setCampaign.Invoke(null, new object[] { campaign });
            var initializingShell = Blank<Kingdom>();
            initializingShell.StringId = "test_rebels";
            check(!Temporary(initializingShell), "Opening-side lookup is safe during native clan initialization before campaign behaviors exist");
            var behaviors = new Behaviors();
            var manager = new FactionManagerBehavior();
            behaviors.Items.Add(manager);
            campaign.AddCampaignBehaviorManager(behaviors);
            _crown = Realm("test_crown", "test_loyal_house"); _shell = Realm("test_rebels", "test_claimant_house");
            _neighbor = Realm("test_neighbor", "test_neighbor_house"); _rival = Realm("test_rival", "test_rival_house");
            var follower = House("test_rebel_follower", _shell);
            var ruler = Rulers[_crown];
            var claimant = Rulers[_shell];

            Patch(AccessTools.PropertyGetter(typeof(Kingdom), "All"), nameof(All));
            Patch(AccessTools.PropertyGetter(typeof(Kingdom), "Clans"), nameof(Clans));
            Patch(AccessTools.PropertyGetter(typeof(Kingdom), "RulingClan"), nameof(Ruler));
            Patch(AccessTools.PropertyGetter(typeof(Kingdom), "IsEliminated"), nameof(No));
            Patch(AccessTools.Method(typeof(Kingdom), "IsAtWarWith"), nameof(War));
            Patch(AccessTools.PropertyGetter(typeof(Clan), "Kingdom"), nameof(Home));
            Patch(AccessTools.PropertyGetter(typeof(Clan), "Leader"), nameof(Head));
            Patch(AccessTools.PropertyGetter(typeof(Clan), "IsEliminated"), nameof(No));
            Patch(AccessTools.PropertyGetter(typeof(Clan), "IsUnderMercenaryService"), nameof(No));
            Patch(AccessTools.PropertyGetter(typeof(Clan), "IsMinorFaction"), nameof(No));
            Patch(AccessTools.PropertyGetter(typeof(Hero), "IsDead"), nameof(No));
            Patch(AccessTools.PropertyGetter(typeof(CampaignTime), "Now"), nameof(Now));
            foreach (string name in new[] { "CaptureCivilWarStartFiefCounts", "CaptureCivilWarStartInfluence" })
                Patch(AccessTools.Method(typeof(FactionObject), name, new[] { typeof(IEnumerable<Clan>) }), nameof(Skip));
            Patch(AccessTools.Method(typeof(WarPeaceRevampBehavior), "IsRevampEnabled"), nameof(Yes));
            Patch(AccessTools.Method(typeof(WarScoreBehavior), "BuildFiefSnapshot"), nameof(Skip));
            Patch(AccessTools.Method(typeof(WarScoreBehavior), "UpdateOccupationScore"), nameof(Skip));
            Patch(AccessTools.Method(typeof(BellumCivileLogger), "Log"), nameof(Skip));
            Patch(AccessTools.Method(typeof(FeudalTitleBehavior), "BackfillAndRepairTitles"), nameof(Backfill));
            Patch(AccessTools.Method(typeof(FeudalTitleBehavior), "ResolveClan"), nameof(ClanById));
            foreach (string name in new[] { "RecoverRestoredRealmTitleStyles", "ReconcileAllDeFactoParents",
                "RememberCurrentClanLeaders", "ReconcileCurrentRealmTitles", "RefreshCachedTitleNames" })
                Patch(AccessTools.Method(typeof(FeudalTitleBehavior), name), nameof(Skip));
            Patch(AccessTools.Method(mod.GetType("BellumCivile.DynamicKingdomTitleNameHelper"), "CaptureNativeNamesAfterLoad"), nameof(Skip));
            Patch(AccessTools.Method(typeof(WarScoreBehavior), "ReconcileReversibleScores"), nameof(Skip));

            _atWar = false;
            Call(manager, "ArmOpeningCivilWars", new object[] { null });
            Call(manager, "EnsureOpeningCivilWarsAdopted");
            check(manager.GetFactionByRebelKingdom(_shell) == null && !Temporary(_shell),
                "A profile cannot invent a war or classify an unverified realm as a rebel shell");

            manager = new FactionManagerBehavior();
            behaviors.Items[0] = manager;
            _atWar = true;
            Rulers[_shell] = follower;
            Call(manager, "ArmOpeningCivilWars", new object[] { null });
            Call(manager, "EnsureOpeningCivilWarsAdopted");
            check(manager.GetFactionByRebelKingdom(_shell) == null,
                "The opening bootstrap does not seize another house's faction");
            Rulers[_shell] = claimant;
            Call(manager, "EnsureOpeningCivilWarsAdopted");
            check(manager.GetFactionByRebelKingdom(_shell) == null, "The bootstrap does not retry opportunistically during gameplay");

            manager = new FactionManagerBehavior();
            behaviors.Items[0] = manager;
            var scores = new WarScoreBehavior();
            behaviors.Items.Add(scores);
            Call(manager, "ArmOpeningCivilWars", new object[] { null });
            Call(scores, "OnWarDeclared", _shell, _crown, TaleWorlds.CampaignSystem.Actions.DeclareWarAction.DeclareWarDetail.Default);
            check(scores.GetActiveWar(_shell, _crown) == null, "A native stance event cannot open a foreign tracker for the pending scenario pair");
            Call(scores, "OnSessionLaunched", new object[] { null });
            var faction = manager.GetFactionByRebelKingdom(_shell);
            check(faction?.Type == FactionType.InstallRuler && faction.IsCivilWarActive()
                && faction.Members.Count == 2 && faction.Members.Contains(claimant) && faction.Members.Contains(follower)
                && !faction.Members.Contains(ruler) && Homes[claimant] == _shell && Homes[ruler] == _crown,
                "The already-hostile claimant faction is adopted without moving clans or issuing a new war");
            check(Temporary(_shell) && !(bool)validPermanent.Invoke(null, new object[] { _shell })
                && !Temporary(_neighbor) && !Temporary(_rival)
                && (Kingdom)Call(manager, "GetOpeningCivilWarParent", _shell) == _crown,
                "Before crown generation the rebel side is temporary and its baronies legally belong to the Crown");
            check(scores.GetActiveWar(_shell, _crown) == null
                && scores.GetActiveWar(_neighbor, _rival)?.ConflictType == WarScoreConflictType.ForeignWar,
                "War-score startup can run first without opening a foreign tracker for the Crown and its rebels");
            var titles = new FeudalTitleBehavior();
            Call(titles, "OnSessionLaunched", new object[] { null });
            var crownTitle = titles.GetTitle(CrownTitleId);
            var civil = scores.GetActiveWar(_shell, _crown);
            check(titles.GetStrongestActiveClaim(claimant, crownTitle)?.Strength == FeudalClaimStrength.Strong,
                "The claimant's house gets a strong claim to the existing Crown after the title registry is built");
            check(_rebelCrownBlockedDuringBackfill && civil?.ConflictType == WarScoreConflictType.CivilWar
                && civil.AttackerKingdomId == "test_rebels" && civil.DefenderKingdomId == "test_crown"
                && ReferenceEquals(civil, Call(scores, "RegisterOpeningCivilWar", faction, _shell))
                && (bool)AccessTools.Method(typeof(WarScoreBehavior), "IsForeignWarPair").Invoke(null, new object[] { _neighbor, _rival }),
                "The pair has one active civil-war record and unrelated realms stay on the foreign-war path");

            var save = new Store();
            manager.SyncData(save);
            var loaded = new FactionManagerBehavior();
            save.IsLoading = true;
            loaded.SyncData(save);
            behaviors.Items[0] = loaded;
            Call(loaded, "EnsureOpeningCivilWarsAdopted");
            check(loaded.GetFactionsInKingdom(_crown).Single() == faction && Temporary(_shell),
                "Save/load keeps the original faction and shell without replaying startup");
            loaded.RemoveFaction(faction);
            check(Temporary(_shell) && (Kingdom)Call(loaded, "GetOpeningCivilWarParent", _shell) == null,
                "Shell stays out of crown generation while deferred cleanup runs after faction removal");

            manager = new FactionManagerBehavior();
            behaviors.Items[0] = manager;
            scores = new WarScoreBehavior();
            behaviors.Items[1] = scores;
            var foreign = Call(scores, "RegisterConflict", WarScoreConflictType.ForeignWar, _shell, _crown, "", "native setup") as WarScoreRecord;
            _rebelCrownBlockedDuringBackfill = false;
            Call(manager, "ArmOpeningCivilWars", new object[] { null });
            titles = new FeudalTitleBehavior();
            Call(titles, "OnSessionLaunched", new object[] { null });
            Call(scores, "OnSessionLaunched", new object[] { null });
            check(_rebelCrownBlockedDuringBackfill && foreign?.IsActive == false
                && scores.GetActiveWar(_shell, _crown)?.ConflictType == WarScoreConflictType.CivilWar
                && titles.GetStrongestActiveClaim(claimant, titles.GetTitle(CrownTitleId))?.Strength == FeudalClaimStrength.Strong,
                "Title startup can run first, rejecting a second Crown and replacing a premature foreign tracker immediately");

            var countyClaimant = House("test_county_claimant", _rival);
            var claimTitles = new FeudalTitleBehavior();
            var registry = (Dictionary<string, FeudalTitleRecord>)AccessTools.Field(typeof(FeudalTitleBehavior), "_titlesById").GetValue(claimTitles);
            var county = new FeudalTitleRecord("bc_title_county_test_border", "Border", FeudalTitleType.County,
                "test_rival_house", "test_rival_house", "", "", "", 0, 0);
            registry.Add(county.TitleId, county);
            Call(claimTitles, "ApplyStartingProfileClaims");
            check(claimTitles.GetStrongestActiveClaim(countyClaimant, county) == null,
                "Loading a profile without a new-game event never seeds the historical claims");
            Call(claimTitles, "SelectStartingHierarchy", new object[] { null });
            Call(claimTitles, "ApplyStartingProfileClaims");
            var startingClaim = claimTitles.GetStrongestActiveClaim(countyClaimant, county);
            check(startingClaim?.Strength == FeudalClaimStrength.Weak && startingClaim.Source == "scenario_opening",
                "One-time initialization registers a source claim on its resolved legal title");
            startingClaim.SetActive(false);
            Call(claimTitles, "ApplyStartingProfileClaims");
            check(claimTitles.GetStrongestActiveClaim(countyClaimant, county) == null,
                "A removed opening claim is not regenerated by later startup callbacks");
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
            setCampaign.Invoke(null, new object[] { oldCampaign });
            Homes.Clear(); Heads.Clear(); Rulers.Clear();
        }
    }

    private static Kingdom Realm(string id, string clan)
    {
        var kingdom = Blank<Kingdom>();
        kingdom.StringId = id;
        Rulers.Add(kingdom, House(clan, kingdom));
        return kingdom;
    }

    private static Clan House(string id, Kingdom realm)
    {
        var house = Blank<Clan>(); house.StringId = id;
        var hero = Blank<Hero>(); hero.StringId = id + "_leader";
        Homes.Add(house, realm);
        Heads.Add(house, hero);
        return house;
    }
}
