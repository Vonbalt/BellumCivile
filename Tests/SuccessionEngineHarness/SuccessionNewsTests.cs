using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;
using BellumCivile;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using Death = TaleWorlds.CampaignSystem.Actions.KillCharacterAction.KillCharacterActionDetail;

internal static class SuccessionNewsTests
{
    private static T Blank<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));
    private static readonly Hero Old = Blank<Hero>(), Heir = Blank<Hero>(), Regent = Blank<Hero>(), Enemy = Blank<Hero>();
    private static readonly Clan House = Blank<Clan>();
    private static readonly Kingdom Realm = Blank<Kingdom>();
    private static readonly RegencyBehavior Regency = Blank<RegencyBehavior>();
    private static Hero _head;
    private static float _day;
    private static bool _busy, _child, _shell;
    private static int _readings;
    private static SuccessionNewsScope _scope;
    private static readonly List<InquiryData> Letters = new List<InquiryData>();
    private static bool Scope(ref SuccessionNewsScope __result) { __result = _scope; return false; }
    private static bool Time(ref CampaignTime __result) { __result = CampaignTime.Days(_day); return false; }
    private static bool Temporary(ref bool __result) { __result = _shell; return false; }
    private static bool Ready(ref bool __result) { __result = !_busy; return false; }
    private static bool Ruling(ref Clan __result) { __result = House; return false; }
    private static bool Country(ref Kingdom __result) { __result = Realm; return false; }
    private static bool Head(ref Hero __result) { __result = _head; return false; }
    private static bool Father(Hero __instance, ref Hero __result) { __result = __instance == Heir ? Old : null; return false; }
    private static bool RegencyInstance(ref RegencyBehavior __result) { __result = Regency; return false; }
    private static bool Protector(ref Hero __result) { __result = Regent; return false; }
    private static bool Dead(Hero __instance, ref bool __result) { __result = __instance == Old; return false; }
    private static bool Alive(Hero __instance, ref bool __result) { __result = __instance != Old; return false; }
    private static bool No(ref bool __result) { __result = false; return false; }
    private static bool Age(ref float __result) { __result = _child ? 9 : 29; return false; }
    private static bool Majority(ref int __result) { __result = 18; return false; }
    private static bool Delay(ref double __result) { __result = 2; return false; }
    private static bool Name(Hero __instance, ref TextObject __result)
    {
        __result = new TextObject(__instance == Old ? "King Derthert" : __instance == Heir ? "Morcon"
            : __instance == Regent ? "Lady Liena" : "Count Melcor");
        return false;
    }
    private static bool RealmName(ref TextObject __result) { __result = new TextObject("Vlandia"); return false; }
    private static bool Reading(ref SuccessionReception __result)
    {
        _readings++;
        __result = new SuccessionReception { Reception = CrownReception.Divided, Family = RoyalDissent.Shock };
        return false;
    }
    private static bool Show(InquiryData __0) { Letters.Add(__0); return false; }
    private static bool Fail(Exception __0) => throw __0;

    internal static void Run(Action<bool, string> check)
    {
        var reading = new SuccessionReception();
        check(reading.Classify(false, false, false, false) == CrownReception.Uncertain, "No vassals is not a ringing endorsement");
        reading.AddHouse(7, 0, 150);
        reading.AddHouse(1, 110, 150);
        check(reading.Classify(false, false, false, false) == CrownReception.Welcomed, "Intent uses the configured threshold");
        reading.AddHouse(1, 120, 150);
        check(reading.Classify(false, false, false, false) == CrownReception.Cautious, "Wavering minority");
        check(reading.Classify(false, false, true, false) == CrownReception.Divided, "Organized opposition overrides a quiet court");
        reading.AddHouse(5, 150, 150);
        check(reading.Classify(false, false, false, false) == CrownReception.Divided, "Prominent discontent divides the court");
        reading.AddHouse(5, 200, 150);
        check(reading.Classify(false, false, false, false) == CrownReception.Hostile
            && reading.Classify(true, false, false, false) == CrownReception.War, "Hostility is distinct from open war");
        reading.ConsiderHeir(new HereditaryLoyaltyAssessment { Position = -60, Shock = -25 });
        check(reading.Family == RoyalDissent.Disloyal, "A previously disloyal heir is not blamed on succession shock");
        reading.ConsiderHeir(new HereditaryLoyaltyAssessment { Position = -40, Shock = -25 });
        check(reading.Family == RoyalDissent.Shock, "A shock crossing 25 loyalty warrants a distinct report");
        foreach (Death cause in Enum.GetValues(typeof(Death)))
        {
            var unknown = SuccessionNewsWriter.Opening(CrownChange.Inheritance, true, cause, false, true, false, false);
            check(!unknown.Contains("{KILLER}") && !unknown.Contains("{PLACE}"), "No invented culprit or site: " + cause);
        }
        check(!SuccessionNewsWriter.Opening(CrownChange.Inheritance, true, Death.Murdered, false, true, true, false)
            .Contains("{KILLER}"), "A murder report never exposes a hidden killer");
        check(SuccessionNewsWriter.Voice(1, 0, 0, 0, 0, false, false, false, true, false).Contains("peace")
            && SuccessionNewsWriter.Voice(-1, 0, 0, 0, 0, false, false, false, true, false).Contains("names"),
            "Merciful and harsh claimants receive different accounts");

        var h = new Harmony("bellum.tests.succession_news");
        void Patch(MethodBase target, string prefix) => h.Patch(target, prefix: new HarmonyMethod(typeof(SuccessionNewsTests), prefix));
        void Get(Type type, string member, string prefix) => Patch(AccessTools.PropertyGetter(type, member), prefix);
        var t = typeof(CrownAccessionBehavior);
        var behavior = new CrownAccessionBehavior();
        var riders = (List<SuccessionDispatch>)AccessTools.Field(t, "_riders").GetValue(behavior);
        void Call(string name, params object[] args) => AccessTools.Method(t, name).Invoke(behavior, args);
        void Tick() => Call("DeliverSuccessionNews", 0f);
        void Record(CrownAccessionRecord record) => Call("RecordAccessionNews", record);
        var ticks = AccessTools.Field(typeof(CampaignTime), "TimeTicksPerDay");
        object before = ticks.GetValue(null);
        try
        {
            ticks.SetValue(null, 24000L);
            _day = 40; _child = true; _busy = false; _shell = false; _head = Heir; _readings = 0;
            _scope = SuccessionNewsScope.Home;
            Letters.Clear();
            Get(typeof(BellumCivileOptions), "SuccessionNews", nameof(Scope));
            Get(typeof(CampaignTime), "Now", nameof(Time));
            Get(typeof(Clan), "PlayerClan", nameof(Ruling));
            Get(typeof(Clan), "Kingdom", nameof(Country));
            Get(typeof(Clan), "HasBloodFeudWithPlayer", nameof(Ready));
            Get(typeof(Hero), "Clan", nameof(Ruling));
            Get(typeof(Kingdom), "RulingClan", nameof(Ruling));
            Get(typeof(Kingdom), "IsEliminated", nameof(No));
            Get(typeof(Kingdom), "Name", nameof(RealmName));
            Get(typeof(Hero), "Name", nameof(Name));
            Get(typeof(Hero), "IsDead", nameof(Dead));
            Get(typeof(Hero), "IsAlive", nameof(Alive));
            Get(typeof(Hero), "IsFemale", nameof(No));
            Get(typeof(Hero), "Father", nameof(Father));
            Get(typeof(Hero), "Age", nameof(Age));
            Get(typeof(Hero), "MainHero", nameof(Head));
            Get(typeof(RegencyBehavior), "Instance", nameof(RegencyInstance));
            Patch(AccessTools.Method(typeof(RegencyBehavior), "GetRegent"), nameof(Protector));
            Patch(AccessTools.Method(typeof(SuccessionLawHelper), "GetAgeOfMajority"), nameof(Majority));
            Patch(AccessTools.Method(typeof(ElectiveSuccessionBehavior), "LegalHead"), nameof(Head));
            Patch(AccessTools.Method(typeof(RoyalMessenger), "TravelDays"), nameof(Delay));
            Patch(AccessTools.Method(typeof(BellumKingdomVisibilityHelper), "IsTemporaryBellumKingdom"), nameof(Temporary));
            Patch(AccessTools.Method(typeof(SuccessionReception), "Read"), nameof(Reading));
            Patch(AccessTools.Method(t, "ReportNewsError"), nameof(Fail));
            Patch(AccessTools.Method(t, "CanReadNews"), nameof(Ready));
            Patch(AccessTools.Method(typeof(InformationManager), "ShowInquiry"), nameof(Show));

            var record = new CrownAccessionRecord { Realm = Realm, Predecessor = Old, Heir = Heir, TitleTransferred = true };
            Record(record);
            record.Completed = true; record.RegentReplacement = true; Record(record);
            record.RegentReplacement = false; record.Predecessor = Heir; record.ElectiveElection = true; Record(record);
            record.Predecessor = Old; record.ElectiveElection = false; _shell = true; Record(record);
            _shell = false; _scope = SuccessionNewsScope.Disabled; Record(record);
            check(riders.Count == 0, "Skip unfinished accessions, regent changes, re-elections, temporary realms and disabled news");
            _scope = SuccessionNewsScope.Home;
            record.DeathReport = new SuccessionDispatch { Previous = Old, Killer = Enemy, Place = "Talivel Castle", DeathDetail = (int)Death.DiedInBattle };
            Record(record);
            Tick(); Tick();
            check(_readings == 1 && riders.Count == 1 && riders[0].Due == 42 && Letters.Count == 0,
                "One court assessment while the messenger is traveling");
            _day = 42; _busy = true; Tick();
            check(Letters.Count == 0, "Busy map defers delivery");
            _busy = false; Tick(); Tick();
            var letter = Letters[0];
            check(Letters.Count == 1 && letter.Text.Contains("King Derthert") && letter.Text.Contains("Count Melcor")
                && letter.Text.Contains("Talivel Castle") && letter.Text.Contains("Morcon") && letter.Text.Contains("Lady Liena")
                && letter.Text.Contains("regent") && !letter.Text.Contains("{"), "Battle, child, regent and reaction share one localized letter");
            letter.AffirmativeAction();
            check(riders.Count == 0, "Acknowledgment retires the saved rider");
            _day = 43; _child = false;
            Record(record); Tick();
            _head = Regent; behavior.ReportSurrender(Realm, Heir, Regent);
            check(riders.Count == 1 && riders[0].Sovereign == Regent, "A later surrender replaces the old rider");
            _head = Heir; Tick();
            check(riders.Count == 0 && Letters.Count == 1, "A stale sovereign never reaches the player");
            record.DepositionElection = record.ElectiveElection = true;
            record.ElectiveExcluded = Enemy; record.Predecessor = Heir;
            Record(record); Tick();
            check(riders.Count == 1 && riders[0].Body.Contains("Count Melcor") && riders[0].Body.Contains("electors"),
                "An elected caretaker succeeds the deposed sovereign, not himself");

            riders.Clear();
            var started = ChangeBloodFeudStateAction.ChangeBloodFeudActionDetail.StartedByPlayerExecuteAHero;
            behavior.ReportSurrender(Realm, Old, Heir);
            Call("RecordBloodFeud", House, Old, started);
            check(riders.Count == 1 && riders[0].Feud == null, "A later execution does not turn an abdication into a blood feud");
            riders.Clear();
            var pending = new CrownAccessionRecord { Realm = Realm, Predecessor = Old, Heir = Heir, TitleTransferred = true };
            ((List<CrownAccessionRecord>)AccessTools.Field(t, "_accessions").GetValue(behavior)).Add(pending);
            Call("CaptureDeathNews", Old, Enemy, Death.Executed, true);
            Call("RecordBloodFeud", House, Old, started);
            pending.Completed = true;
            Record(pending);
            check(riders.Count == 1 && riders[0].Feud == House && riders[0].Killer == Enemy && pending.DeathReport == null,
                "An execution and its blood feud survive the wait for an heir");
            riders[0].Feud = null;
            Call("RecordBloodFeud", House, Old, started);
            check(riders[0].Feud == House, "A feud can also be confirmed just after accession");
            riders[0].Feud = null;
            riders[0].DeathDetail = (int)Death.Lost;
            Tick();
            check(!riders[0].Title.Contains("Death") && riders[0].Body.Contains("disappearance"), "A missing sovereign is not pronounced dead");
            riders.Clear();

            Patch(AccessTools.Method(typeof(IdeologyEventShockBehavior), "IsCompletedLegalAccession"), nameof(Ready));
            var faction = Blank<FactionObject>();
            faction.Leader = House;
            AccessTools.Field(typeof(FactionObject), "_type").SetValue(faction, FactionType.InstallRuler);
            var notice = new ConflictOutcomeNotice { Id = "claimant-test", PlayerInvolved = true };
            notice.Names["FORMER_SOVEREIGN"] = notice.Names["RULER"] = "King Derthert";
            notice.Names["LEADER"] = "Morcon";
            notice.Names["REALM"] = "Vlandia";
            behavior.ReportCivilVictory(notice, faction, Realm);
            new ConflictOutcomeBehavior().Publish(notice, "claimant");
            check(riders.Count == 0 && notice.Body.Contains("first petitions") && !notice.Body.Contains("{"),
                "A participant sees the court's reaction in the victory notice, without a second rider");
            behavior.ReportCivilVictory(new ConflictOutcomeNotice(), faction, Realm);
            check(riders.Count == 1 && riders[0].Change == CrownChange.Conquest,
                "An observer hears of the same victory by messenger");
        }
        finally { h.UnpatchAll(h.Id); ticks.SetValue(null, before); }
    }
}
