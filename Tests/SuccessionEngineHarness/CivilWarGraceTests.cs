using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using BellumCivile;
using BellumCivile.Behaviors;
using BellumCivile.Patches;
using BellumCivile.UI;
using BellumCivile.UI.VanillaTabs.Kingdoms.Factions;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

internal static class CivilWarGraceTests
{
    private sealed class Manager : ICampaignBehaviorManager
    {
        internal readonly List<CampaignBehaviorBase> Items = new List<CampaignBehaviorBase>();
        public T GetBehavior<T>() => Items.OfType<T>().FirstOrDefault();
        public IEnumerable<T> GetBehaviors<T>() => Items.OfType<T>();
        public void AddBehavior(CampaignBehaviorBase b) => Items.Add(b);
        public void RemoveBehavior<T>() where T : CampaignBehaviorBase => Items.RemoveAll(b => b is T);
        public void ClearBehaviors() => Items.Clear();
        public void InitializeCampaignBehaviors(IEnumerable<CampaignBehaviorBase> b) => Items.AddRange(b);
        public void LoadBehaviorData() { }
        public void RegisterEvents() { }
    }
    private sealed class Store : IDataStore
    {
        internal readonly Dictionary<string, object> Values = new Dictionary<string, object>();
        public bool IsLoading { get; set; }
        public bool IsSaving => !IsLoading;
        public bool SyncData<T>(string key, ref T value)
        {
            if (IsLoading) { if (!Values.TryGetValue(key, out var saved)) return false; value = (T)saved; }
            else Values[key] = value;
            return true;
        }
    }
    private static Campaign _campaign;
    private static Kingdom _parent;
    private static Clan _clan;
    private static double _day;
    private static readonly HashSet<Kingdom> Gone = new HashSet<Kingdom>();
    private static readonly List<Kingdom> Realms = new List<Kingdom>();
    private static MultiSelectionInquiryData _inquiry;
    private static InquiryData _confirmation;
    private static int _memories, _notices;
    private static readonly List<string> PersonalNotices = new List<string>();
    private static bool _warActive;
    private static Clan _ruler;
    private static Hero _head;
    private static bool _mercenary;
    private static float _influence = 1000;
    private static T Blank<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));
    private static bool Campaign(ref Campaign __result) { __result = _campaign; return false; }
    private static bool Now(ref CampaignTime __result) { __result = CampaignTime.Days((float)_day); return false; }
    private static bool Eliminated(Kingdom __instance, ref bool __result) { __result = Gone.Contains(__instance); return false; }
    private static bool _detached, _startAllowed;
    private static int _rallies, _starts, _penalties;
    private static bool Realm(Clan __instance, ref Kingdom __result)
    { __result = _detached && __instance == _clan ? null : _parent; return false; }
    private static bool Settlements(ref MBReadOnlyList<Settlement> __result)
    { __result = new MBReadOnlyList<Settlement>(new List<Settlement> { Blank<Settlement>() }); return false; }
    private static bool Fiefs(ref MBReadOnlyList<Town> __result)
    { __result = new MBReadOnlyList<Town>(new List<Town> { Blank<Town>() }); return false; }
    private static bool Clans(ref MBReadOnlyList<Clan> __result)
    { __result = new MBReadOnlyList<Clan>(new List<Clan> { _clan, _ruler }); return false; }
    private static bool Rally() { _rallies++; return false; }
    private static bool Penalty() { _penalties++; return false; }
    private static bool OpenWar(FactionObject __instance, bool clearStandaloneLeaderWar, ref bool __result)
    {
        _starts++;
        __result = _startAllowed && clearStandaloneLeaderWar == _detached && __instance.IsUnilateralSecession;
        return false;
    }
    private static bool No(ref bool __result) { __result = false; return false; }
    private static bool Active(ref bool __result) { __result = _warActive; return false; }
    private static bool Skip() => false;
    private static bool NoUnsafe(ref bool __result) { __result = false; return false; }
    private static bool Player(ref Clan __result) { __result = _clan; return false; }
    private static bool Ruler(ref Clan __result) { __result = _ruler; return false; }
    private static bool Head(ref Hero __result) { __result = _head; return false; }
    private static bool Decisions(ref MBReadOnlyList<KingdomDecision> __result)
    { __result = new MBReadOnlyList<KingdomDecision>(new List<KingdomDecision>()); return false; }
    private static bool Mercenary(ref bool __result) { __result = _mercenary; return false; }
    private static bool All(ref MBReadOnlyList<Kingdom> __result) { __result = new MBReadOnlyList<Kingdom>(Realms); return false; }
    private static bool Yes(ref bool __result) { __result = true; return false; }
    private static bool Two(ref int __result) { __result = 2; return false; }
    private static bool Influence(ref float __result) { __result = _influence; return false; }
    private static bool Name(ref TextObject __result) { __result = new TextObject("Test Realm"); return false; }
    private static bool ClanName(Clan __instance, ref TextObject __result) { __result = new TextObject(__instance.StringId); return false; }
    private static bool NoPolicy(ref PolicyObject __result) { __result = null; return false; }
    private static bool Capture(MultiSelectionInquiryData __0) { _inquiry = __0; return false; }
    private static bool Confirm(InquiryData __0) { _confirmation = __0; return false; }
    private static bool Notice(TextObject __0) { _notices++; PersonalNotices.Add(__0.ToString()); return false; }
    private static bool Memory() { _memories++; return false; }
    private static bool Future(CampaignTime __instance, ref bool __result) { __result = __instance.ToDays > _day; return false; }
    private static bool Past(CampaignTime __instance, ref bool __result) { __result = __instance.ToDays < _day; return false; }
    private static bool Date(ref string __result) { __result = "Day 100"; return false; }
    private static IGrouping<string, T> Group<T>(object[] motions) => motions.Cast<T>().GroupBy(_ => "Ruler's authority").Single();
    private static object Call(object owner, string name, params object[] args) => AccessTools.Method(owner.GetType(), name).Invoke(owner, args);
    private static void Field(object owner, string name, object value) => AccessTools.Field(owner.GetType(), name).SetValue(owner, value);
    private static Kingdom NewRealm(string id) { var realm = Blank<Kingdom>(); realm.StringId = id; return realm; }
    private static FactionObject Faction(Kingdom realm, FactionType type = FactionType.Abdication, bool fought = false)
    {
        var faction = Blank<FactionObject>();
        Field(faction, "_name", "Test coalition"); Field(faction, "_parentKingdom", realm);
        Field(faction, "_members", new List<Clan> { _clan }); Field(faction, "_leader", _clan);
        Field(faction, "_type", type); Field(faction, "_rebellionCreationCompleted", fought);
        return faction;
    }

    internal static void Run(Action<bool, string> check)
    {
        var harmony = new Harmony("bellum.test.civil_war_grace");
        var options = typeof(FactionObject).Assembly.GetType("BellumCivile.BellumCivileOptions", true);
        var settingsCache = AccessTools.Field(options, "_settings");
        object oldSettings = settingsCache.GetValue(null);
        var ticks = AccessTools.Field(typeof(CampaignTime), "TimeTicksPerDay");
        object oldTicks = ticks.GetValue(null);
        var calendar = new[] { "DaysInWeek", "WeeksInSeason", "SeasonsInYear" }.Select(n => AccessTools.Field(typeof(CampaignTime), n)).ToArray();
        var oldCalendar = calendar.Select(f => f.GetValue(null)).ToArray();
        void Patch(MethodBase method, string prefix) => harmony.Patch(method, prefix: new HarmonyMethod(typeof(CivilWarGraceTests), prefix));
        _campaign = Blank<Campaign>(); _parent = NewRealm("empire_w");
        _clan = Blank<Clan>(); _clan.StringId = "rebels";
        var manager = new Manager(); _campaign.AddCampaignBehaviorManager(manager);
        FactionManagerBehavior behavior = null;
        List<CivilWarGraceRecord> records = null;
        List<FactionObject> active = null;
        var settingsType = typeof(FactionObject).Assembly.GetType("BellumCivile.BellumCivileSettings", true);
        object settings = null;
        void Days(int days) => AccessTools.Property(settingsType, "CivilWarGraceDays").SetValue(settings, days);
        void Setup(int days = 84)
        {
            Gone.Clear(); _day = 100; manager.Items.Clear();
            _ruler = Blank<Clan>(); _head = Blank<Hero>();
            _warActive = false;
            Realms.Clear(); Realms.Add(_parent);
            behavior = new FactionManagerBehavior(); manager.Items.Add(behavior);
            records = (List<CivilWarGraceRecord>)AccessTools.Field(typeof(FactionManagerBehavior), "_civilWarGrace").GetValue(behavior);
            active = (List<FactionObject>)AccessTools.Field(typeof(FactionManagerBehavior), "_activeFactions").GetValue(behavior);
            Days(days);
        }
        void Queue(FactionObject faction, Kingdom shell, Kingdom result = null) => Call(behavior, "QueueCivilWarGrace", faction, shell, result);
        void Maintain() => Call(behavior, "MaintainCivilWarGrace");
        bool Protected(Kingdom realm) => (bool)Call(behavior, "HasCivilWarGrace", realm);
        bool Blocked(FactionObject faction) => (bool)Call(behavior, "IsCivilWarGraceBlocked", faction);
        bool CanIssue(FactionObject faction) => (bool)Call(faction, "CanTriggerUltimatum", new object[] { null });
        void Outcomes(FactionObject faction, params Kingdom[] realms) => Call(behavior, "AddCivilWarGraceRealms", faction, realms);
        try
        {
            Patch(AccessTools.PropertyGetter(typeof(Campaign), "Current"), nameof(Campaign));
            Patch(AccessTools.PropertyGetter(typeof(CampaignTime), "Now"), nameof(Now));
            Patch(AccessTools.PropertyGetter(typeof(CampaignTime), "IsFuture"), nameof(Future));
            Patch(AccessTools.PropertyGetter(typeof(CampaignTime), "IsPast"), nameof(Past));
            Patch(AccessTools.Method(typeof(CampaignTime), "ToString", Type.EmptyTypes), nameof(Date));
            Patch(AccessTools.PropertyGetter(typeof(Kingdom), "IsEliminated"), nameof(Eliminated));
            Patch(AccessTools.PropertyGetter(typeof(Clan), "Kingdom"), nameof(Realm));
            Patch(AccessTools.PropertyGetter(typeof(Clan), "PlayerClan"), nameof(Player));
            Patch(AccessTools.PropertyGetter(typeof(Clan), "Name"), nameof(ClanName));
            Patch(AccessTools.PropertyGetter(typeof(Clan), "Leader"), nameof(Head));
            Patch(AccessTools.PropertyGetter(typeof(Kingdom), "Name"), nameof(Name));
            Patch(AccessTools.PropertyGetter(typeof(Kingdom), "RulingClan"), nameof(Ruler));
            Patch(AccessTools.PropertyGetter(typeof(Kingdom), "UnresolvedDecisions"), nameof(Decisions));
            Patch(AccessTools.PropertyGetter(typeof(Kingdom), "All"), nameof(All));
            Patch(AccessTools.Method(typeof(FactionObject), "IsCivilWarActive"), nameof(Active));
            Patch(AccessTools.Method(typeof(FactionObject), "ShouldDelayUltimatumForUnsafeLeaderLocation"), nameof(NoUnsafe));
            Patch(AccessTools.Method(typeof(FactionObject).Assembly.GetType("BellumCivile.FeudalTitleStylePresetCatalog"), "CreateDropdown"), nameof(Skip));
            Patch(AccessTools.Method(typeof(FactionObject).Assembly.GetType("BellumCivile.BellumCivileNotifications"), "ShowPersonal", new[] { typeof(TextObject), typeof(Color) }), nameof(Notice));
            ticks.SetValue(null, 1000L);
            calendar[0].SetValue(null, 7); calendar[1].SetValue(null, 3); calendar[2].SetValue(null, 4);
            settings = Activator.CreateInstance(settingsType, true); settingsCache.SetValue(null, settings);
            const int duration = 84;
            Setup();
            var shell = NewRealm("empire_w_rebels_rebels");
            var war = Faction(_parent, fought: true); active.Add(war);
            Queue(war, shell); Queue(war, shell);
            check(records.Count == 1 && records[0].DurationDays == duration && !records[0].Settled,
                "One completed-war identity captures the configured day count only once");
            check(Protected(_parent) && !Protected(shell), "Settlement immediately protects the parent, never the temporary war shell");
            _day += 20; Maintain();
            check(!records[0].Settled, "An active faction or surviving rebel shell cannot start consuming the grace period");
            active.Clear(); Gone.Add(shell);
            var accession = new CrownAccessionBehavior(); manager.Items.Add(accession);
            var crown = new CrownAccessionRecord { Realm = _parent };
            ((List<CrownAccessionRecord>)AccessTools.Field(typeof(CrownAccessionBehavior), "_accessions").GetValue(accession)).Add(crown);
            Maintain(); check(!records[0].Settled, "A pending accession keeps protection active without consuming the recovery period");
            crown.Completed = true; Maintain();
            double end = _day + duration;
            check(records[0].Settled && records[0].UntilDay == end, "The full grace period starts after realm retirement and succession settle");
            _day += 1; Maintain(); Queue(war, shell);
            check(records.Count == 1 && records[0].UntilDay == end, "Hourly maintenance and repeated outcome callbacks cannot renew the same war");
            Days(500); check(records[0].UntilDay == end, "Changing MCM does not rewrite a recorded recovery period");
            var fresh = Faction(_parent);
            check(Blocked(fresh) && !CanIssue(fresh), "A fresh ordinary faction cannot issue an ultimatum during grace");
            fresh.DailyTick(); check(fresh.Discontent == 0, "Dormant conspiracies do not gain discontent during grace");
            behavior.RegisterNewFaction(fresh); check(!active.Contains(fresh), "New rebellion registration is blocked before membership or summary callbacks");
            var member = Blank<Clan>(); fresh.AddMember(member);
            check(!fresh.Members.Contains(member), "New supporters cannot join an uncommitted conspiracy during grace");
            fresh.Leader = Blank<Clan>(); check(Blocked(fresh), "Replacing the faction leader cannot bypass realm-wide protection");
            var bloc = Faction(_parent, FactionType.Nobility);
            check(!Blocked(bloc), "Ordinary court affiliation and non-rebellion business remain available");
            var ideology = new IdeologyBehavior();
            check(!(bool)Call(ideology, "CanSelectCourtChallenge", bloc, _parent)
                && !(bool)Call(ideology, "TryLaunchCourtChallenge", bloc, _parent),
                "Court challenge selection and direct coalition launch both respect the realm timer");
            check(!(bool)Call(ideology, "TriggerGrandCoalition", bloc, _parent, behavior, false),
                "The emergency/direct coalition backend cannot bypass protection");
            var court = new CourtAgendaBehavior(); manager.Items.Add(court);
            check(!(bool)Call(court, "MayStartAutomaticCourtChallenge", bloc, _parent), "Automatic ordinary and emergency court evaluation is blocked before rolling");
            ((List<CourtAgendaRecord>)AccessTools.Field(typeof(CourtAgendaBehavior), "_agendas").GetValue(court))
                .Add(new CourtAgendaRecord { Realm = _parent, Faction = bloc, State = CourtAgendaState.Crisis });
            check(!(bool)Call(court, "MayStartAutomaticCourtChallenge", bloc, _parent)
                && !(bool)Call(ideology, "TryLaunchCourtChallenge", bloc, _parent),
                "An announced but unissued court crisis cannot bypass pacification");
            var heirs = new SuccessionChallengeBehavior();
            check(Call(heirs, "TryBegin", _parent, Blank<Hero>(), 0d, false) == null
                && Call(heirs, "TryBegin", _parent, Blank<Hero>(), 0d, true) == null,
                "Both AI and player hereditary challenges stop at the shared eligibility gate");
            var contests = new ElectiveContestBehavior();
            var winner = Blank<Hero>();
            var ballot = new ElectiveContestRecord { Id = "postwar_election", Realm = _parent, ElectedWinner = winner };
            ((List<ElectiveContestRecord>)AccessTools.Field(typeof(ElectiveContestBehavior), "_contests").GetValue(contests)).Add(ballot);
            Call(contests, "CompleteAccession", new CrownAccessionRecord { ElectiveContestId = ballot.Id,
                Realm = _parent, Heir = winner, Completed = true, TitleTransferred = true });
            check(ballot.AccessionCompleted && ballot.Closed && !ballot.WarDispatchStarted,
                "An election completed during grace installs its winner without opening a new armed dispute");
            _day += duration;
            check(!(bool)Call(ballot, "ShouldAdvance", _day), "A blocked election contest cannot revive an obsolete ballot when grace expires");
            _day -= duration;
            var committed = Faction(_parent); Field(committed, "_ultimatumPending", true);
            check(!Blocked(committed), "A pending ultimatum is not cancelled by another civil war ending");
            committed = Faction(_parent); Call(committed, "BindSuccessionChallenge", "saved-challenge");
            check(!Blocked(committed), "Frozen hereditary and elective war startup remains recoverable");
            var resistance = Faction(_parent); Call(resistance, "MarkJudgmentResistance");
            behavior.RegisterNewFaction(resistance);
            check(active.Contains(resistance) && !Blocked(resistance) && CanIssue(resistance),
                "Deliberate treason judgments can still provoke a new resistance war");
            check(Call(behavior, "CivilWarGraceBlock", _parent).ToString().StartsWith("The realm is currently pacified."), "Player rejection uses the shared pacification message");
            _day = end - .25;
            check(Protected(_parent) && Call(behavior, "CivilWarGraceBlock", _parent).ToString().Contains("barred for 1 days."),
                "A fractional final day remains protected and rounds up for display");
            _day = end;
            check(!Protected(_parent) && !Blocked(fresh), "Protection expires exactly at its saved deadline without a daily-tick delay");
            check(Call(behavior, "CivilWarGraceBlock", _parent) == null, "Expired protection leaves no stale blocking tooltip");

            Setup(); PersonalNotices.Clear();
            var independent = NewRealm("independent");
            var unrelated = Faction(NewRealm("unrelated"));
            var npcClan = Blank<Clan>(); npcClan.StringId = "Other House";
            var playerLed = Faction(_parent, FactionType.Independence);
            var playerJoined = Faction(independent);
            playerJoined.Leader = npcClan;
            playerJoined.Members.Add(npcClan);
            var npcOnly = Faction(_parent, FactionType.InstallRuler);
            npcOnly.Leader = npcClan;
            npcOnly.Members.Remove(_clan);
            npcOnly.Members.Add(npcClan);
            var courtFaction = Faction(_parent, FactionType.Nobility);
            var issued = Faction(_parent); Field(issued, "_ultimatumPending", true);
            var resolved = Faction(_parent); Field(resolved, "_ultimatumResolved", true);
            var starting = Faction(_parent); Field(starting, "_rebellionCreationStarted", true);
            var parallelWar = Faction(_parent, fought: true); Field(parallelWar, "_rebelKingdomStringId", "other_rebels_shell");
            var committedCourt = Faction(_parent); Call(committedCourt, "MarkCommittedCourtChallenge");
            var resisting = Faction(_parent); Call(resisting, "MarkJudgmentResistance");
            var frozenChallenge = Faction(_parent); Call(frozenChallenge, "BindSuccessionChallenge", "another-heir");
            var protectedFactions = new[] { unrelated, courtFaction, issued, resolved, starting, parallelWar, committedCourt, resisting, frozenChallenge };
            active.AddRange(protectedFactions);
            active.AddRange(new[] { playerLed, playerJoined, npcOnly });
            war = Faction(_parent, fought: true); active.Add(war);
            Queue(war, shell, independent); Maintain();
            check(active.Contains(playerLed) && active.Contains(playerJoined) && PersonalNotices.Count == 0,
                "An unfinished settlement blocks new rebels but does not disband their existing factions yet");
            active.Remove(war); Gone.Add(shell); Maintain();
            check(active.SequenceEqual(protectedFactions),
                "Settlement disbands only uncommitted rebels in its protected realms, including permanent independence outcomes");
            check(PersonalNotices.Count == 2 && PersonalNotices.Any(n => n.Contains("rebels Secessionists"))
                && PersonalNotices.Any(n => n.Contains("Other House Coalition"))
                && PersonalNotices.All(n => n.Contains("Test Realm") && n.Contains("barred for " + duration + " days")),
                "Only the player leader and member cases get a personal notice with the remaining grace");
            Maintain(); Queue(war, shell, independent); Maintain();
            check(PersonalNotices.Count == 2, "Settlement retries do not repeat disband notices");
            var lateRealm = NewRealm("late_outcome");
            var lateFaction = Faction(lateRealm); lateFaction.Leader = npcClan; lateFaction.Members.Remove(_clan);
            active.Add(lateFaction);
            Outcomes(war, lateRealm); Maintain();
            check(!active.Contains(lateFaction) && Protected(lateRealm) && PersonalNotices.Count == 2,
                "A newly recorded permanent outcome of a settled war also disbands its dormant factions");

            var priorSave = new Store();
            Call(behavior, "SyncCivilWarGrace", priorSave); priorSave.IsLoading = true;
            var olderLoad = new FactionManagerBehavior();
            var staleFaction = Faction(_parent);
            var savedFactions = new List<FactionObject> { staleFaction, issued };
            Field(olderLoad, "_activeFactions", savedFactions);
            Call(olderLoad, "SyncCivilWarGrace", priorSave);
            _day += 10;
            manager.Items.Add(accession);
            crown.Completed = false;
            Call(olderLoad, "MaintainCivilWarGrace");
            check(savedFactions.Contains(staleFaction) && PersonalNotices.Count == 2,
                "Save cleanup waits for an unfinished crown accession");
            crown.Completed = true;
            Call(olderLoad, "MaintainCivilWarGrace");
            check(savedFactions.SequenceEqual(new[] { issued }) && PersonalNotices.Count == 3
                && PersonalNotices.Last().Contains("barred for " + (duration - 10) + " days"),
                "Loading an already pacified realm clears a stranded faction without resetting its timer");
            Call(olderLoad, "MaintainCivilWarGrace");
            check(PersonalNotices.Count == 3, "Subsequent hourly ticks do not repeat the save cleanup");
            var expiredLoad = new FactionManagerBehavior();
            var expiredFactions = new List<FactionObject> { Faction(_parent) };
            Field(expiredLoad, "_activeFactions", expiredFactions);
            Call(expiredLoad, "SyncCivilWarGrace", priorSave);
            _day = records.Single().UntilDay;
            Call(expiredLoad, "MaintainCivilWarGrace");
            check(expiredFactions.Count == 1 && PersonalNotices.Count == 3, "Expired postwar protection does not disband factions on load");

            Setup(140); war = Faction(_parent, FactionType.Independence, true); Queue(war, shell);
            var countyA = NewRealm("empire_w_indep_a"); var countyB = NewRealm("empire_w_indep_b");
            Outcomes(war, countyA, countyB, countyA, shell, null); Gone.Add(shell); Maintain();
            check(records.Single().Realms.Count == 3 && Protected(_parent) && Protected(countyA) && Protected(countyB),
                "Independence protects the surviving parent and every permanent successor without duplicate targets");
            double savedEnd = records[0].UntilDay;
            var store = new Store(); Call(behavior, "SyncCivilWarGrace", store); store.IsLoading = true;
            var loaded = new FactionManagerBehavior(); Call(loaded, "SyncCivilWarGrace", store);
            check((bool)Call(loaded, "HasCivilWarGrace", countyB)
                && ((List<CivilWarGraceRecord>)AccessTools.Field(typeof(FactionManagerBehavior), "_civilWarGrace").GetValue(loaded)).Single().UntilDay == savedEnd,
                "Protection for multiple resulting realms survives a behavior save/load roundtrip");
            Call(new FactionManagerBehavior(), "SyncCivilWarGrace", new Store { IsLoading = true });
            check(true, "Older saves without the new key initialize safely without retroactive cooldowns");
            Setup(24); war = Faction(_parent, fought: true); Queue(war, shell);
            var restored = NewRealm("empire_w_restored"); Outcomes(war, restored); Gone.Add(_parent); Gone.Add(shell); Maintain();
            check(!Protected(_parent) && Protected(restored) && records.Single().DurationDays == 24,
                "A restored successor receives the configured 24-day recovery while the destroyed parent is ignored");
            Setup(0); war = Faction(_parent, fought: true); Queue(war, shell);
            var zeroGraceFaction = Faction(_parent); active.Add(zeroGraceFaction);
            check(!Protected(_parent), "Zero records no new blocking period even during settlement");
            Days(duration); Queue(war, shell); check(records.Count == 1 && !Protected(_parent), "A recorded zero cannot become a new grace period on retry after changing settings");
            Gone.Add(shell); Maintain();
            check(records.Single().Settled && !Protected(_parent), "Zero-duration settlements finish without granting protection");
            check(active.Contains(zeroGraceFaction), "Disabling postwar grace leaves existing conspiracies alone");
            Setup(); Queue(Faction(_parent), null); Queue(Faction(_parent, FactionType.Nobility, true), shell);
            check(records.Count == 0, "Peaceful ultimatums, preparations and ordinary court factions cannot generate postwar immunity");
            check(!Protected(null) && !Protected(NewRealm("foreign")), "Unrelated kingdoms and null references are unaffected");
            Setup(); war = Faction(_parent, fought: true); Queue(war, shell); Gone.Add(shell); Maintain();
            end = records[0].UntilDay; _day += 10;
            var second = Faction(_parent, fought: true); Queue(second, shell); Maintain();
            check(records.Count == 2 && records.Last().UntilDay > end && Protected(_parent),
                "A genuinely different completed civil war grants a new period without reusing the first war's receipt");

            Setup(0);
            Call(behavior, "ArmInitialCivilWarGrace", new object[] { null });
            Call(behavior, "ApplyInitialCivilWarGrace", new object[] { null });
            check(!Protected(_parent), "Zero disables campaign-start pacification too");

            Setup(37);
            var modded = NewRealm("rhodok"); var eliminated = NewRealm("eliminated");
            Realms.AddRange(new[] { modded, eliminated, shell }); Gone.Add(eliminated);
            Call(behavior, "ApplyInitialCivilWarGrace", new object[] { null });
            check(!Protected(_parent), "Loading an existing save cannot arm startup pacification");
            Call(behavior, "ArmInitialCivilWarGrace", new object[] { null });
            double initialEnd = _day + 37;
            Call(behavior, "ApplyInitialCivilWarGrace", new object[] { null });
            check(Protected(_parent) && Protected(modded) && !Protected(eliminated) && !Protected(shell),
                "A new game protects every starting permanent realm, including modded realms, for the configured 37 days");
            check(Call(behavior, "CivilWarGraceBlock", modded).ToString() ==
                $"The realm is currently pacified. New rebellions against the crown are barred for 37 days.",
                "Startup protection uses exactly the same countdown tooltip as postwar protection");
            check(records.Count == 0, "Startup protection does not invent a civil war");
            var laterRealm = NewRealm("later_realm"); Realms.Add(laterRealm); _day += 10;
            Call(behavior, "ArmInitialCivilWarGrace", new object[] { null }); Call(behavior, "ApplyInitialCivilWarGrace", new object[] { null });
            check(!Protected(laterRealm) && ((CampaignTime)AccessTools.Field(typeof(FactionManagerBehavior), "_initialCivilWarGraceUntil").GetValue(behavior)).ToDays == initialEnd,
                "Repeated startup callbacks neither renew grace nor grant it to later-created realms");
            store = new Store(); Call(behavior, "SyncCivilWarGrace", store); store.IsLoading = true;
            loaded = new FactionManagerBehavior(); Call(loaded, "SyncCivilWarGrace", store);
            Call(loaded, "ApplyInitialCivilWarGrace", new object[] { null });
            check((bool)Call(loaded, "HasCivilWarGrace", modded) && !(bool)Call(loaded, "HasCivilWarGrace", laterRealm),
                "Startup realm membership and frozen deadlines survive save/load without a new grant");
            Days(duration); war = Faction(_parent, fought: true); Queue(war, shell); Gone.Add(shell); Maintain();
            double postwarEnd = records.Single().UntilDay;
            check(Call(behavior, "CivilWarGraceBlock", _parent).ToString().Contains($"for {duration} days."),
                "Overlapping protection reports the later postwar deadline, never their sum");
            _day = initialEnd;
            check(!Protected(modded) && Protected(_parent), "Startup expires exactly while a longer postwar period remains active");
            _day = postwarEnd; check(!Protected(_parent), "Both protections expire without another campaign tick");
            var old = new FactionManagerBehavior(); Call(old, "SyncCivilWarGrace", new Store { IsLoading = true });
            Call(old, "ApplyInitialCivilWarGrace", new object[] { null });
            check(!(bool)Call(old, "HasCivilWarGrace", _parent), "Old saves with no startup keys never receive retroactive pacification");

            Setup(); Call(behavior, "ArmInitialCivilWarGrace", new object[] { null });
            store = new Store(); Call(behavior, "SyncCivilWarGrace", store); store.IsLoading = true;
            loaded = new FactionManagerBehavior(); Call(loaded, "SyncCivilWarGrace", store); _day += 2;
            Call(loaded, "ApplyInitialCivilWarGrace", new object[] { null });
            check((bool)Call(loaded, "HasCivilWarGrace", _parent)
                && ((CampaignTime)AccessTools.Field(typeof(FactionManagerBehavior), "_initialCivilWarGraceUntil").GetValue(loaded)).ToDays == 100 + duration,
                "A save made between new-game arming and publication recovers without shifting its original deadline");
            Setup(); calendar[0].SetValue(null, 3); calendar[1].SetValue(null, 2);
            Call(behavior, "ArmInitialCivilWarGrace", new object[] { null }); Call(behavior, "ApplyInitialCivilWarGrace", new object[] { null });
            check(Call(behavior, "CivilWarGraceBlock", _parent).ToString().Contains("for 84 days."),
                "The same 84-day protection applies with a 24-day calendar year");
            calendar[0].SetValue(null, 7); calendar[1].SetValue(null, 3);

            Patch(AccessTools.PropertyGetter(typeof(Clan), "IsUnderMercenaryService"), nameof(Mercenary));
            Patch(AccessTools.PropertyGetter(typeof(Clan), "Influence"), nameof(Influence));
            foreach (bool startup in new[] { true, false })
            {
                Setup(); _ruler = Blank<Clan>(); _mercenary = false;
                if (startup)
                {
                    Call(behavior, "ArmInitialCivilWarGrace", new object[] { null });
                    Call(behavior, "ApplyInitialCivilWarGrace", new object[] { null });
                }
                else { Queue(Faction(_parent, fought: true), shell); Gone.Add(shell); Maintain(); }
                var window = Blank<KingdomFactionsTabVM>();
                window.Factions = new MBBindingList<FactionItemVM>();
                window.CourtFactions = new MBBindingList<FactionItemVM>();
                window.RebelFactions = new MBBindingList<FactionItemVM>();
                window.FeudFactions = new MBBindingList<ClaimFeudItemVM>();
                window.AvailableFactionTypes = new MBBindingList<PoliticalActionVM>();
                window.AgendaListLeft = new MBBindingList<AgendaItemVM>();
                window.AgendaListRight = new MBBindingList<AgendaItemVM>();
                window.FactionLikesList = new MBBindingList<AgendaItemVM>();
                window.FactionDislikesList = new MBBindingList<AgendaItemVM>();
                string Hint(object tooltip) => ((TextObject)AccessTools.Field(tooltip.GetType(), "HintText").GetValue(tooltip)).ToString();
                PoliticalActionVM Choice(FactionType type) => window.AvailableFactionTypes.Single(row => row.FactionType == type);
                PoliticalActionVM OpenFound()
                {
                    window.ExecuteCancelCreate();
                    Call(window, "RefreshButtonStates");
                    window.ExecuteCreate();
                    return Choice(FactionType.Abdication);
                }
                Field(window, "_isCrownSelected", true);
                Call(window, "RefreshButtonStates");
                check(window.ShowFactionActionButtons && !window.IsJoinLeaveEnabled && window.JoinLeaveText == "Join"
                    && Hint(window.JoinLeaveHint).Contains("Only the ruling house"), "Crown shows the disabled Join with its membership explanation");
                _ruler = _clan;
                Call(window, "RefreshButtonStates");
                check(window.ShowFactionActionButtons && !window.IsJoinLeaveEnabled && window.JoinLeaveText == "Leave"
                    && Hint(window.JoinLeaveHint).Contains("Only the ruling house"), "Crown shows disabled Leave to the ruler");
                _ruler = Blank<Clan>();
                Call(window, "OnFactionSelected", new object[] { null });
                check(!window.IsCrownSelected && !Hint(window.JoinLeaveHint).Contains("Only the ruling house"),
                    "Selecting another row clears the Crown-specific tooltip before refreshing actions");
                window.IsPrivyCouncilSelected = true;
                check(!window.ShowFactionActionButtons, "The Privy Council still uses its own action row");
                window.IsPrivyCouncilSelected = false;
                Field(window, "_isCrownSelected", true);
                string pacified = Call(behavior, "CivilWarGraceBlock", _parent).ToString();
                var rebellion = OpenFound();
                check(window.IsCreatingFaction && window.IsCreateDestroyEnabled && !rebellion.IsEnabled
                    && Hint(rebellion.Hint).Contains(pacified),
                    "Found opens from Crown and the rebellion row explains " + (startup ? "startup" : "postwar") + " grace");
                check(Choice(FactionType.Nobility).IsEnabled, "Eligible court factions can still be founded during pacification");
                _day++;
                rebellion = OpenFound();
                check(!Hint(rebellion.Hint).Contains(pacified)
                    && Hint(rebellion.Hint).Contains(Call(behavior, "CivilWarGraceBlock", _parent).ToString()),
                    "Reopening Found refreshes the rebellion row's pacification countdown");
                _mercenary = true;
                OpenFound();
                check(window.IsCreatingFaction && window.AvailableFactionTypes.All(row => !row.IsEnabled
                    && Hint(row.Hint).Contains("Mercenaries cannot found")) && !window.IsCreationChoiceSelected,
                    "Mercenaries can inspect Found but cannot select or confirm any row");
                _mercenary = false; _ruler = _clan;
                rebellion = OpenFound();
                check(window.IsCreatingFaction && !rebellion.IsEnabled && Hint(rebellion.Hint).Contains("yourself"),
                    "A ruler can inspect why founding a rebellion is blocked");
                _ruler = Blank<Clan>(); _day += duration; _influence = 0;
                rebellion = OpenFound();
                rebellion.ExecuteSelect();
                check(window.IsCreatingFaction && !rebellion.IsEnabled && Hint(rebellion.Hint).Contains("100 influence")
                    && !window.IsCreationChoiceSelected, "Low influence disables the row and explains the cost, not the menu");
                _influence = 1000;
                var membership = Faction(_parent);
                Field(membership, "_leader", Blank<Clan>());
                active.Add(membership);
                OpenFound();
                check(window.IsCreatingFaction && window.AvailableFactionTypes.All(row => !row.IsEnabled
                    && Hint(row.Hint).Contains("already participating in a rebellion")),
                    "An existing rebel member can inspect the menu but cannot found another faction");
                Field(membership, "_leader", _clan);
                window.ExecuteCancelCreate();
                Call(window, "RefreshButtonStates");
                window.ExecuteCreate();
                check(window.CreateDestroyText == "Disband" && !window.IsCreateDestroyEnabled && !window.IsCreatingFaction,
                    "The Disband replacement is still blocked away from the player's rebellion");
                active.Remove(membership);
                rebellion = OpenFound();
                check(rebellion.IsEnabled && !Hint(rebellion.Hint).Contains("pacified"),
                    "Once eligible again, reopening Found enables the rebellion choice");
            }

            Setup(); war = Faction(_parent, fought: true); Queue(war, shell); Gone.Add(shell); Maintain();
            court = new CourtAgendaBehavior(); manager.Items.Add(court); bloc = Faction(_parent, FactionType.Nobility); bloc.Mood = -100;
            check(!(bool)Call(court, "ShouldStartCourtCrisis", bloc, _parent), "Player-led low mood cannot turn an ordinary agenda into a new crisis during grace");
            committed = Faction(_parent); Field(committed, "_ultimatumPending", true);
            check(behavior.PlayerRebellionJoinBlock(committed) != null && !Blocked(committed),
                "An issued ultimatum can finish but cannot recruit a new voluntary player pledge during grace");
            committed.Members.Clear(); committed.AddMember(_clan);
            check(!committed.Members.Contains(_clan), "The membership backend also rejects a new player pledge to an unstarted pending ultimatum");
            _warActive = true;
            check(behavior.PlayerRebellionJoinBlock(committed) == null, "Joining a war already under way is not confused with starting a new rebellion");
            _warActive = false;
            check(behavior.PlayerRebellionJoinBlock(bloc) == null && behavior.PlayerRebellionJoinBlock(resistance) == null,
                "Court affiliation and resistance to judgment retain their join exceptions");

            Patch(AccessTools.Method(typeof(CourtAgendaBehavior), "CanChooseTermBusiness"), nameof(Yes));
            Patch(AccessTools.Method(typeof(CourtAgendaBehavior), "Eligible"), nameof(Yes));
            Patch(AccessTools.Method(typeof(CourtAgendaBehavior), "MemberCount"), nameof(Two));
            Patch(AccessTools.Method(typeof(CourtAgendaBehavior), "ReviewInheritedFactionAgenda"), nameof(Skip));
            Patch(AccessTools.Method(typeof(CourtAgendaBehavior), "TryWithdrawChangedPolicyAgenda"), nameof(No));
            Patch(AccessTools.Method(typeof(CourtAgendaBehavior), "Policy"), nameof(NoPolicy));
            Patch(AccessTools.Method(typeof(CourtAgendaBehavior), "AgendaOwnerName"), nameof(Name));
            Patch(AccessTools.Method(typeof(CourtAgendaBehavior), "NotifyAgenda"), nameof(Skip));
            Patch(AccessTools.Method(typeof(CourtAgendaBehavior), "ApplyMemberMemory"), nameof(Memory));
            Patch(AccessTools.Method(typeof(MBInformationManager), "ShowMultiSelectionInquiry"), nameof(Capture));
            Patch(AccessTools.Method(typeof(InformationManager), "ShowInquiry"), nameof(Confirm));
            var agenda = new CourtAgendaRecord { Realm = _parent, Faction = bloc, Sponsor = _clan,
                State = CourtAgendaState.AwaitingPlayerDecision, SessionDate = CampaignTime.Days((float)_day + 10),
                ObjectiveData = new CourtObjectiveRecord { Kind = "policy" } };
            Call(court, "Advance", agenda, ideology);
            check(!agenda.CrisisInterventionPending && agenda.State == CourtAgendaState.AwaitingPlayerDecision,
                "The real daily agenda advancement cannot recreate a player crisis through its low-mood branch");
            agenda.CrisisInterventionPending = true; _memories = _notices = 0;
            Call(court, "ShowTermBusinessInquiry", agenda);
            var approve = _inquiry.InquiryElements.Single(e => (int)e.Identifier == 0);
            var decline = _inquiry.InquiryElements.Single(e => (int)e.Identifier == 1);
            string hint = Call(behavior, "CivilWarGraceBlock", _parent).ToString();
            check(!approve.IsEnabled && approve.Hint == hint, "A pending crisis popup disables Approve with the shared countdown tooltip");
            check(decline.IsEnabled && decline.Title == "Set the crisis aside" && decline.Hint == hint
                && (int)Call(court, "ReplacementCost", agenda, true) == 0, "A prohibited crisis can be set aside or substituted without influence cost");
            _inquiry.AffirmativeAction(new List<InquiryElement> { approve });
            check(agenda.State == CourtAgendaState.AwaitingPlayerDecision && agenda.CrisisInterventionPending && _notices == 1,
                "Forcing a disabled Approve callback cannot turn a prohibited crisis into a committed coalition");
            Call(court, "ShowTermBusinessInquiry", agenda); _inquiry.AffirmativeAction(new List<InquiryElement> { decline });
            check(!agenda.CrisisInterventionPending && agenda.State == CourtAgendaState.NotProposed && _memories == 0 && !agenda.OrdinaryCrisisRestrained,
                "Setting a prohibited crisis aside applies neither a relation penalty nor a permanent restraint");
            var motionType = typeof(CourtAgendaBehavior).GetNestedType("PlayerMotion", BindingFlags.NonPublic);
            object Motion(string kind)
            {
                var motion = Activator.CreateInstance(motionType, true);
                Field(motion, "Kind", kind); Field(motion, "Label", new TextObject("Debate the ruler's tyranny"));
                var candidateType = AccessTools.Field(motionType, "Candidate").FieldType;
                Field(motion, "Candidate", Activator.CreateInstance(candidateType, BindingFlags.Instance | BindingFlags.NonPublic,
                    null, new object[] { _parent.StringId, "debate", null }, null));
                return motion;
            }
            var debate = Motion("court_tyranny_debate");
            var choice = (InquiryElement)Call(court, "PlayerMotionChoice", agenda, debate, 0);
            check(!choice.IsEnabled && choice.Hint == hint, "The substitute tyranny motion remains visible but disabled with the grace tooltip");
            var group = AccessTools.Method(typeof(CivilWarGraceTests), "Group").MakeGenericMethod(motionType).Invoke(null, new object[] { new[] { debate } });
            var categoryChoice = (InquiryElement)Call(court, "PlayerMotionCategoryChoice", agenda, group);
            check(!categoryChoice.IsEnabled && categoryChoice.Hint == hint, "The tyranny-only motion category also explains pacification");
            check(((InquiryElement)Call(court, "PlayerMotionChoice", agenda, Motion("policy"), 0)).IsEnabled,
                "Ordinary substitute motions remain available during grace");
            Patch(AccessTools.Method(typeof(IdeologyBehavior), "CanConsiderCourtChallenge"), nameof(Yes));
            Patch(AccessTools.GetDeclaredConstructors(typeof(FactionObject).Assembly.GetType("BellumCivile.CourtTermContext")).Single(), nameof(Skip));
            manager.Items.Add(ideology);
            var available = (System.Collections.IList)Call(court, "AvailablePlayerMotions", agenda, "court_tyranny_debate");
            check(available.Count == 1 && !((InquiryElement)Call(court, "PlayerMotionChoice", agenda, available[0], 0)).IsEnabled,
                "An otherwise eligible tyranny debate is actually listed rather than hidden while pacified");
            check(((System.Collections.IList)Call(court, "AvailablePlayerMotions", agenda, "unavailable_kind")).Count == 0,
                "Tyranny debates cannot leak into policy or council nomination availability");
            Call(court, "ShowPlayerMotionConfirmation", agenda, debate, false, 0, null);
            check(_notices == 2, "A forced disabled motion cannot even open its approval preview");
            records.Clear(); agenda.State = CourtAgendaState.AwaitingPlayerDecision; agenda.PlayerSelectionConfirmed = false;
            int previewPrice = (int)Call(court, "ReplacementCost", agenda, false);
            Call(court, "ShowPlayerMotionConfirmation", agenda, debate, false, previewPrice, null);
            check(_confirmation != null, "An eligible debate can open its normal preview outside grace");
            Queue(Faction(_parent, fought: true), shell); _confirmation.AffirmativeAction();
            check(agenda.State == CourtAgendaState.AwaitingPlayerDecision && !agenda.PlayerSelectionConfirmed
                && agenda.SubstitutionInfluencePaid == 0 && _notices == 3,
                "Grace starting after a preview blocks stale confirmation before agenda mutation or influence payment");
            agenda.State = CourtAgendaState.Crisis; agenda.SessionDate = CampaignTime.Days((float)_day - 1);
            Call(court, "Advance", agenda, ideology);
            check(agenda.State == CourtAgendaState.Crisis, "A previously scheduled unissued crisis pauses without being mislabeled TooWeak");
            foreach (bool compact in new[] { false, true })
                check(Call(court, "DescribeAgendaEntry", _parent, bloc, compact, agenda).ToString().Contains(hint),
                    "Paused crisis status explains pacification in the " + (compact ? "compact" : "full") + " agenda display");
            bloc.Mood = -20; Call(court, "Advance", agenda, ideology);
            check(agenda.State == CourtAgendaState.Withdrawn, "Mood recovery can still withdraw a paused crisis before grace expires");
            bloc.Mood = -100; records.Clear();
            check((bool)Call(court, "ShouldStartCourtCrisis", bloc, _parent), "Player-led mood escalation becomes available again after protection ends");
            // Each field remains explicitly saveable, and existing faction IDs are only appended.
            var ids = typeof(FactionObject).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .Select(f => f.GetCustomAttributesData().FirstOrDefault(a => a.AttributeType.Name == "SaveableFieldAttribute"))
                .Where(a => a != null).Select(a => Convert.ToInt32(a.ConstructorArguments[0].Value)).ToArray();
            check(ids.Distinct().Count() == ids.Length
                && ids.Where(id => id <= 38).OrderBy(id => id).SequenceEqual(Enumerable.Range(1, 38)),
                "Judgment and committed-crisis marker IDs survive later additions to the faction save record");
            check(ids.Contains(56), "The unilateral secession flag is saved without reusing an existing field");

            Setup();
            TestSecession(check, harmony, Patch, behavior, active, (BellumCivileSettings)settings, shell);
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id); settingsCache.SetValue(null, oldSettings); ticks.SetValue(null, oldTicks);
            for (int i = 0; i < calendar.Length; i++) calendar[i].SetValue(null, oldCalendar[i]);
            _campaign = null; _detached = false;
        }
    }

    private static void TestSecession(Action<bool, string> check, Harmony harmony, Action<MethodBase, string> patch,
        FactionManagerBehavior manager, List<FactionObject> active, BellumCivileSettings settings, Kingdom shell)
    {
        _starts = _rallies = _penalties = 0;
        _startAllowed = _detached = _mercenary = false;
        patch(AccessTools.Method(typeof(GameTexts), "FindText"), nameof(Name));
        patch(AccessTools.PropertyGetter(typeof(Clan), "Settlements"), nameof(Settlements));
        patch(AccessTools.PropertyGetter(typeof(Clan), "Fiefs"), nameof(Fiefs));
        patch(AccessTools.PropertyGetter(typeof(Clan), "All"), nameof(Clans));
        patch(AccessTools.PropertyGetter(typeof(Settlement), "IsTown"), nameof(Yes));
        patch(AccessTools.PropertyGetter(typeof(Town), "IsTown"), nameof(Yes));
        patch(AccessTools.PropertyGetter(typeof(Clan), "IsBanditFaction"), nameof(No));
        patch(AccessTools.Method(typeof(Clan), "IsAtWarWith"), nameof(Yes));
        patch(AccessTools.Method(typeof(FactionObject), "StartOpenRebellion"), nameof(OpenWar));
        patch(AccessTools.Method(typeof(CivilWarSolidarityHelper), "RallyAiSupporters"), nameof(Rally));
        patch(AccessTools.Method(typeof(GuardClanChangedKingdomRelationsPatch), "ApplySafeLeaveRelationPenalties"), nameof(Penalty));
        patch(AccessTools.Method(typeof(KingdomManagementVM), "ExecuteClose"), nameof(Skip));
        harmony.CreateClassProcessor(typeof(PlayerLandedSecessionPatch)).Patch();
        harmony.CreateClassProcessor(typeof(PlayerSecessionOptionPatch)).Patch();
        harmony.CreateClassProcessor(typeof(PlayerSecessionActionPatch)).Patch();
        var menu = Blank<KingdomManagementVM>();
        Field(menu, "_isKingdomActionEnabled", true);
        InquiryElement Keep()
        {
            Call(menu, "ExecuteKingdomAction");
            return _inquiry.InquiryElements.Single(e => (string)e.Identifier == "keep");
        }
        settings.EnableWarPeaceLogicRevamp = false;
        var native = Keep();
        var surrender = _inquiry.InquiryElements.Single(e => (string)e.Identifier == "dontkeep");
        settings.EnableWarPeaceLogicRevamp = true;
        var keep = Keep();
        check(keep.IsEnabled && keep.Hint.Contains("stand alone") && native.Hint != keep.Hint
            && surrender.HasSameContentWith(_inquiry.InquiryElements.Single(e => (string)e.Identifier == "dontkeep")),
            "Only the native keep-holdings option changes when the revamp is on");

        Call(manager, "ArmInitialCivilWarGrace", new object[] { null });
        Call(manager, "ApplyInitialCivilWarGrace", new object[] { null });
        check(!Keep().IsEnabled && Keep().Hint.Contains("pacified"), "Realm pacification explains the disabled option");
        int notices = _notices;
        ChangeKingdomAction.ApplyByLeaveWithRebellionAgainstKingdom(_clan);
        check(_notices == notices + 1 && PersonalNotices.Last().Contains("pacified"),
            "Calling the native departure directly cannot bypass realm pacification");
        _day += 85;

        var movement = Faction(_parent, FactionType.Independence);
        active.Add(movement);
        var ally = Blank<Clan>(); ally.StringId = "other_house";
        movement.AddMember(ally);
        check(!movement.IsUnilateralSecession && movement.Members.Contains(ally)
            && IdeologyBehavior.IsAvailableConspiracyForRecruitment(movement, _parent),
            "An organized independence movement can still gather supporters");
        Field(movement, "_ultimatumPending", true);
        check(!Keep().IsEnabled, "An outstanding ultimatum blocks personal secession");
        _inquiry.AffirmativeAction(new List<InquiryElement> { keep });
        check(_starts == 0 && active.Single() == movement, "A stale confirmation cannot bypass an ultimatum");
        Field(movement, "_ultimatumPending", false);
        _inquiry.AffirmativeAction(new List<InquiryElement> { keep });
        check(_starts == 1 && _penalties == 0 && active.Single() == movement,
            "A failed start preserves the old movement and never falls back to a native exit");
        _startAllowed = true;
        _inquiry.AffirmativeAction(new List<InquiryElement> { keep });
        var solo = active.Single();
        check(_starts == 2 && _penalties == 1 && _rallies == 0 && solo.IsUnilateralSecession
            && solo.Members.SequenceEqual(new[] { _clan }), "Only the founder secedes and the ordinary defection penalty applies once");
        solo.SetRebelKingdom(shell);
        _warActive = true;
        solo.AddMember(ally);
        check(manager.PlayerRebellionJoinBlock(solo) != null && !solo.Members.Contains(ally)
            && manager.ShouldBlockExternalCivilWarRecruitment(ally, shell), "Solo war rejects voluntary entry and native recruitment");
        check(!(bool)Call(new IdeologyBehavior(), "AttemptDefectToActiveCivilWar", ally, manager),
            "Rebellious lords cannot defect into a solo war");
        _warActive = false;
        manager.RemoveFaction(solo);
        check(!manager.IsUnilateralSecessionRealm(shell), "Recruitment restriction ends with the war");

        _detached = true;
        var revamp = new WarPeaceRevampBehavior();
        var pending = (Dictionary<string, string>)AccessTools.Field(typeof(WarPeaceRevampBehavior), "_pendingVanillaSecessions").GetValue(revamp);
        pending.Add(_clan.StringId, _parent.StringId);
        Call(revamp, "ProcessPendingVanillaSecessions");
        check(pending.Count == 0 && active.Single().IsUnilateralSecession && _starts == 3 && _rallies == 0 && _penalties == 1,
            "Adoption of a native player departure skips solidarity too");
        check(!FactionObject.CreateLandedSecession(_parent, ally).IsUnilateralSecession,
            "A native NPC departure is not a player's unilateral secession");
    }
}
