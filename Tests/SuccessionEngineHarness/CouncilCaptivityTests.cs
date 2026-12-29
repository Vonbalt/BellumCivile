using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Threading;
using BellumCivile;
using BellumCivile.Behaviors;
using BellumCivile.WarPeace;
using BellumCivile.UI.VanillaTabs.Kingdoms.Factions;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Election;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;
using TaleWorlds.Localization;

internal static partial class CouncilCaptivityTests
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
        public bool IsSaving { get; set; } = true;
        public bool IsLoading => !IsSaving;
        public bool SyncData<T>(string key, ref T data)
        {
            if (IsSaving) Values[key] = data;
            else if (Values.TryGetValue(key, out var value)) data = (T)value;
            return true;
        }
    }

    private static readonly Dictionary<Clan, Hero> Heads = new Dictionary<Clan, Hero>();
    private static readonly HashSet<Hero> Captives = new HashSet<Hero>();
    private static Kingdom _realm, _enemy;
    private static Clan _crown, _holder, _challenger, _newCaptive, _player;
    private static float _day, _competence;
    private static bool _war;
    private static int _dismissals, _notices;
    private static Action _duringOfficeIndex;
    private static MobileParty _patrol;
    private static class TestFaiths
    {
        public static bool IsActive() => true;
        public static string HeroFaithId(string id) => id == "challenger" ? "other" : "crown";
        public static string[] HolySiteFaiths(string id) => id == "shared" ? new[] { "other", "crown" }
            : id == "rival" ? new[] { "crown" } : new[] { "other" };
        internal static bool Hostile, Schism;
        public static bool FaithsAtOdds(string a, string b) => Hostile && a == "other" && b == "crown";
        public static string[] HeresyOf(string id) => Schism && id == "crown" ? new[] { "other", "" } : null;
        public static string[] FaithInfo(string id) => new[] { id, "Test faith" };
        internal static int Invitations;
        public static string CanConvertHero(string id, string faith, string source) =>
            id == "challenger" && faith == "crown" && source == "BellumCivile" ? "ok:0.5" : "invalid";
        public static string TryConvertHero(string id, string faith, string source, string reason)
        {
            Invitations++;
            return "refused:devotion";
        }
        private static string _devotion = "devout";
        private static bool _excommunicated;
        public static string Devotion(string id) => id == "new_captive" ? "lukewarm" : id == "holder" ? _devotion : "devout";
        public static IReadOnlyList<string> View(string id) =>
            id == "holder" && _excommunicated ? new[] { "excommunicated" } : Array.Empty<string>();
        public static event Action<string, string, string> DevotionChanged;
        public static event Action<string, string, bool> Changed;
        internal static void ChangeDevotion(string next)
        {
            var before = _devotion;
            _devotion = next;
            DevotionChanged?.Invoke("holder", before, next);
        }
        internal static void Excommunicate(bool value)
        {
            _excommunicated = value;
            Changed?.Invoke("holder", "excommunicated", value);
        }
        internal static Func<string, string[]> Pull;
        internal static readonly List<string> Deeds = new List<string>();
        public static bool RegisterPull(string name, Func<string, string[]> pull) { Pull = pull; return true; }
        public static bool UnregisterPull(string name) => true;
        public static bool AddDevotion(string id, int points, string reason) {
            for (int i = 0; i < points; i++) Deeds.Add(id);
            return true;
        }
    }
    private static Town _town;
    private static float _loyalty;
    private static bool Loyalty(ref float __result) { __result = _loyalty; return false; }
    private static Village _village;
    private static Settlement _seat, _hamlet;
    private static Settlement _current;
    private static readonly Dictionary<Town, Settlement> Sites = new Dictionary<Town, Settlement>();
    private static readonly Dictionary<Town, float> Stocks = new Dictionary<Town, float>();
    private static bool Stock(Fief __instance, ref float __result) { __result = Stocks[(Town)__instance]; return false; }
    private static bool Capacity(ref int __result) { __result = 100; return false; }
    private static bool Current(ref Settlement __result) { __result = _current; return false; }
    private static bool Gate(Settlement __instance, ref CampaignVec2 __result)
    { __result = new CampaignVec2(new Vec2(__instance.StringId == "far" ? 9999 : 5, 10), true); return false; }
    private static bool Fiefs(ref MBReadOnlyList<Town> __result)
    { __result = new MBReadOnlyList<Town>(Sites.Count == 0 ? new[] { _town } : Sites.Keys.ToArray()); return false; }
    private static bool Villages(ref MBReadOnlyList<Village> __result)
    { __result = new MBReadOnlyList<Village>(new[] { _village }); return false; }
    private static bool Place(SettlementComponent __instance, ref Settlement __result)
    { __result = __instance is Town town && Sites.TryGetValue(town, out var site) ? site : __instance == _town ? _seat : _hamlet; return false; }
    private static bool Heroes(Clan __instance, ref MBReadOnlyList<Hero> __result)
    { __result = new MBReadOnlyList<Hero>(new[] { Heads[__instance] }); return false; }
    private static bool Skip() => false;
    private static bool Yes(ref bool __result) { __result = true; return false; }
    private static bool No(ref bool __result) { __result = false; return false; }
    private static bool Now(ref CampaignTime __result) { __result = CampaignTime.Days(_day); return false; }
    private static bool _feuding;
    private static bool Realm(Clan __instance, ref Kingdom __result)
    {
        __result = _feuding && (__instance == _holder || __instance == _newCaptive) ? _enemy : _realm;
        return false;
    }
    private static bool Eligible(Kingdom kingdom, ref bool __result) { __result = kingdom == _realm; return false; }
    private static bool Kingdoms(ref MBReadOnlyList<Kingdom> __result)
    { __result = new MBReadOnlyList<Kingdom>(new List<Kingdom> { _realm, _enemy }); return false; }
    private static bool Clans(ref MBReadOnlyList<Clan> __result)
    {
        _duringOfficeIndex?.Invoke();
        __result = new MBReadOnlyList<Clan>(Heads.Keys.ToList());
        return false;
    }
    private static bool Patrol(ref MobileParty __result) { __result = _patrol; return false; }
    private static bool NoPatrolHome(ref Settlement __result) { __result = null; return false; }
    private static bool PatrolFaction(ref IFaction __result) { __result = _realm; return false; }
    private static bool Crown(ref Clan __result) { __result = _crown; return false; }
    private static bool Player(ref Clan __result) { __result = _player; return false; }
    private static bool Family(Hero __instance, ref Clan __result)
    { __result = Heads.FirstOrDefault(pair => pair.Value == __instance).Key; return false; }
    private static bool MainHero(ref Hero __result) { __result = Heads[_player]; return false; }
    private static bool Leader(Clan __instance, ref Hero __result) { __result = Heads[__instance]; return false; }
    private static bool Resolve(string clanId, ref Clan __result)
    { __result = Heads.Keys.FirstOrDefault(c => c.StringId == clanId); return false; }
    private static bool Captive(Hero __instance, ref bool __result) { __result = Captives.Contains(__instance); return false; }
    private static bool War(ref bool __result) { __result = _war; return false; }
    private static bool Zero(ref float __result) { __result = 0; return false; }
    private static bool Relation(ref int __result) { __result = 0; return false; }
    private static bool Weight(ref float __result) { __result = 2; return false; }
    private static bool Competence(ref float __result) { __result = _competence; return false; }
    private static bool Name(ref TextObject __result) { __result = new TextObject("{=!}Test councillor"); return false; }
    private static int _sponsorGold, _plotCosts, _exposures;
    private static bool PlotRuler(Kingdom __instance, ref Clan __result)
    { __result = __instance == _enemy ? _challenger : _crown; return false; }
    private static bool PlotLeader(Kingdom __instance, ref Hero __result) { __result = __instance.RulingClan.Leader; return false; }
    private static bool Gold(ref int __result) { __result = _sponsorGold; return false; }
    private static bool Charge(int __2) { _plotCosts += __2; return false; }
    private static bool Expose() { _exposures++; return false; }
    private static readonly List<string> InvestigationLog = new List<string>();
    private static bool RecordInvestigation(TextObject text) { InvestigationLog.Add(text.ToString()); return false; }

    private static void CheckTaskRewards(Action<bool, string> check)
    {
        var stories = new HashSet<string>();
        var endings = new HashSet<string>();
        var losses = new HashSet<string>();
        foreach (string id in new[] {
            CouncilBrief.Highway, CouncilBrief.Muster, CouncilBrief.Logistics,
            "seneschal_audit_vassals", "seneschal_subsidize_infrastructure", "seneschal_stockpile_provisions", "seneschal_restore_order",
            "chancellor_appease_nobles", "chancellor_improve_foreign_relations", "chancellor_fabricate_grievances",
            DefensivePactThreatRules.ChancellorAssignmentId, "spymaster_uncover_dissent", "spymaster_sow_rumors",
            "spymaster_counter_espionage", Chaplaincy.Spread, Chaplaincy.Devotion, Chaplaincy.Concord })
        {
            var duty = PrivyCouncilAssignmentRegistry.GetAssignment(id);
            var seat = new PrivyCouncilOfficeRecord(_realm.StringId, duty.Office, 0);
            seat.SetAssignment(id, 0);
            seat.BeginWork("holder", 0, 50, .6f);
            var task = new CouncilBrief { Duty = id, Office = duty.Office, Realm = _realm, Ruler = Heads[_crown],
                Officer = Heads[_holder], Serial = seat.Serial };
            string text = task.Reward(seat).ToString();
            check(endings.Add(task.Outcome(true).ToString()) && losses.Add(task.Outcome(false).ToString()),
                "Distinct success and failure for " + id);
            string office = PrivyCouncilBehavior.GetOfficeName(task.Office, _realm).ToString();
            check(stories.Add(text.Split('\n')[0]) && text.Contains(office) && text.Contains("Test councillor")
                && text.Contains(duty.Name.ToString()) && text.Contains("50% to 65%") && text.Contains("-5")
                && !text.Contains("{") && seat.Effort == 0 && task.Outcome(true).ToString().Contains(office),
                "Individual service, office and actual reward without granting credit: " + id);
            check(text.Contains("Relations with Test councillor: +2")
                && task.Outcome(true).ToString().Contains("Relations with Test councillor: +2")
                && task.Outcome(false).ToString().Contains("Relations with Test councillor: -2"),
                "Journal previews and reports the personal ruler relation: " + id);
            if (id != "spymaster_counter_espionage") continue;
            seat.BeginWork("holder", 0, 95, .99f);
            task.Serial = seat.Serial;
            check(task.Reward(seat).ToString().Contains("95% to 100%"), "The reward respects the cap on full success");
            task.PlotId = "plot";
            string investigation = task.Reward(seat).ToString();
            check(investigation.Contains("plot will be exposed") && investigation.Contains(duty.Name.ToString())
                && !investigation.Contains("95%") && task.Outcome(true).ToString().Contains("plot"),
                "A real investigation only offers conditional commission credit");
            seat.ResolveWork(seat.DueDay);
            check(!task.Reward(seat).ToString().Contains(duty.Name.ToString()) && !task.CreditsAssignment(seat)
                && task.Reward(seat).ToString().Contains("Relations with Test councillor: +2"),
                "An investigation still promises personal credit after its commission resolves");
            seat.BeginWork("holder", 20, 50, .4f);
            check(!task.CreditsAssignment(seat), "An investigation cannot earn credit on a later commission");
        }
    }
    private static bool Dismiss(ref int __result) { _dismissals++; __result = 25; return false; }
    private static bool Notice() { _notices++; return false; }
    private static bool Log(string message)
    {
        if (message.Contains("daily update failed") || message.Contains("Council invitation failed")
            || message.Contains("errand review failed") || message.Contains("Council investigation failed"))
            throw new InvalidOperationException(message);
        return false;
    }

    internal static void Run(Action<bool, string> check)
    {
        T Blank<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));
        Clan House(string id) { var c = Blank<Clan>(); c.StringId = id; Heads[c] = Blank<Hero>(); return c; }
        var old = Campaign.Current;
        var ticks = AccessTools.Field(typeof(CampaignTime), "TimeTicksPerDay");
        var oldTicks = ticks.GetValue(null);
        var h = new Harmony("bellum.test.council_captivity");
        void Patch(MethodBase m, string name) => h.Patch(m, prefix: new HarmonyMethod(typeof(CouncilCaptivityTests), name));
        var type = typeof(PrivyCouncilBehavior);
        var b = new PrivyCouncilBehavior();
        var manager = new Manager(); manager.AddBehavior(b);
        void Invalidate() => AccessTools.Method(type, "InvalidateRuntimeCache").Invoke(b, new object[] { true });
        PrivyCouncilOfficeRecord Seat(PrivyCouncilOffice office, float controversy = 20)
        {
            var seat = new PrivyCouncilOfficeRecord(_realm.StringId, office, 0);
            seat.Appoint(_holder.StringId, 1);
            seat.SetControversy(controversy, "test", 2);
            seat.SetAssignment(PrivyCouncilAssignmentRegistry.GetAssignments(office)[1].Id, 2);
            AccessTools.Field(type, "_officeRecords").SetValue(b, new List<PrivyCouncilOfficeRecord> { seat });
            Invalidate();
            return seat;
        }
        void Daily() { _day++; AccessTools.Method(type, "OnDailyTick").Invoke(b, null); }
        float Penalty(PrivyCouncilOffice office) => (float)AccessTools.Method(type, "GetCaptivitySupportPenalty")
            .Invoke(b, new object[] { _realm, office });
        try
        {
            ticks.SetValue(null, 1000L); Heads.Clear(); Captives.Clear(); _day = 10; _war = false; _competence = 60;
            _realm = Blank<Kingdom>(); _realm.StringId = "council_captivity";
            _enemy = Blank<Kingdom>(); _enemy.StringId = "enemy";
            _crown = House("crown"); _holder = House("holder"); _challenger = House("challenger");
            _newCaptive = House("new_captive"); _player = _challenger;
            var campaign = Blank<Campaign>();
            AccessTools.PropertySetter(typeof(Campaign), "Current").Invoke(null, new object[] { campaign });
            campaign.AddCampaignBehaviorManager(manager);
            Patch(AccessTools.PropertyGetter(typeof(CampaignTime), "Now"), nameof(Now));
            Patch(AccessTools.PropertyGetter(typeof(TaleWorlds.Core.MBRandom), "RandomFloat"), nameof(Zero));
            Patch(AccessTools.Method(typeof(CampaignTime), "HoursFromNow"), nameof(Now));
            Patch(AccessTools.PropertyGetter(typeof(Kingdom), "All"), nameof(Kingdoms));
            Patch(AccessTools.PropertyGetter(typeof(Kingdom), "Clans"), nameof(Clans));
            Patch(AccessTools.PropertyGetter(typeof(Kingdom), "RulingClan"), nameof(Crown));
            Patch(AccessTools.PropertyGetter(typeof(Kingdom), "IsEliminated"), nameof(No));
            Patch(AccessTools.PropertyGetter(typeof(Clan), "All"), nameof(Clans));
            Patch(AccessTools.PropertyGetter(typeof(Clan), "Kingdom"), nameof(Realm));
            Patch(AccessTools.PropertyGetter(typeof(Clan), "Leader"), nameof(Leader));
            Patch(AccessTools.PropertyGetter(typeof(Clan), "PlayerClan"), nameof(Player));
            // Install before the first daily tick: the optimized JIT can inline the native getter.
            Patch(AccessTools.PropertyGetter(typeof(Hero), "MainHero"), nameof(MainHero));
            Patch(AccessTools.PropertyGetter(typeof(QuestBase), "IsOngoing"), nameof(Yes));
            Patch(AccessTools.Method(typeof(CouncilErrandQuest), "Record"), nameof(RecordInvestigation));
            Patch(AccessTools.PropertyGetter(typeof(Fief), "FoodStocks"), nameof(Stock));
            Patch(AccessTools.Method(typeof(Town), "FoodStocksUpperLimit"), nameof(Capacity));
            Patch(AccessTools.PropertyGetter(typeof(Clan), "Renown"), nameof(Zero));
            Patch(AccessTools.PropertyGetter(typeof(Hero), "Name"), nameof(Name));
            Patch(AccessTools.PropertyGetter(typeof(Hero), "IsPrisoner"), nameof(Captive));
            Patch(AccessTools.Method(typeof(Hero), "GetRelation"), nameof(Relation));
            Patch(AccessTools.Method(typeof(FactionManager), "IsAtWarAgainstFaction"), nameof(War));
            Patch(AccessTools.Method(typeof(NobleClanEligibilityHelper), "IsLiveNobleClan"), nameof(Yes));
            Patch(AccessTools.Method(type.Assembly.GetType("BellumCivile.MarriageAllianceHelper"), "HasMarriageAlliance"), nameof(No));
            Patch(AccessTools.Method(type, "IsEligiblePermanentRealm"), nameof(Eligible));
            Patch(AccessTools.Method(type, "EnsureCouncilForKingdom"), nameof(Skip));
            Patch(AccessTools.Method(type, "IsOfficeUnlocked"), nameof(Yes));
            Patch(AccessTools.Method(type, "ResolveClan"), nameof(Resolve));
            Patch(AccessTools.Method(type, "CalculateCompetence"), nameof(Competence));
            Patch(AccessTools.Method(type, "GetPoliticalWeight"), nameof(Weight));
            Patch(AccessTools.Method(type, "GetLocalizedOfficeName"), nameof(Name));
            Patch(AccessTools.Method(type, "ApplyDismissalAftermath"), nameof(Dismiss));
            Patch(AccessTools.Method(type, "QueuePlayerDisgracedDismissal"), nameof(Notice));
            foreach (var method in type.Assembly.GetType("BellumCivile.BellumCivileNotifications").GetMethods().Where(m => m.Name == "Show"))
                Patch(method, nameof(Skip));
            Patch(AccessTools.Method(typeof(BellumCivileLogger), "Log"), nameof(Log));

            foreach (PrivyCouncilOffice office in Enum.GetValues(typeof(PrivyCouncilOffice)))
            {
                Captives.Clear(); _war = false; _dismissals = _notices = 0;
                var seat = Seat(office);
                string assignment = seat.AssignmentId;
                float freeSupport = b.CalculateAppointmentSupport(_realm, _challenger, _holder, office);
                Captives.Add(Heads[_holder]); Captives.Add(Heads[_newCaptive]);
                var candidates = b.GetAppointmentCandidatesForVote(_realm, office);
                check(candidates.Contains(_holder) && candidates.Contains(_challenger) && !candidates.Contains(_newCaptive),
                    office + ": captive incumbent can be retained, but new captive nominees are excluded");
                check(Math.Abs(freeSupport - b.CalculateAppointmentSupport(_realm, _challenger, _holder, office) - 10) < .001,
                    office + ": capture reduces shared support score by ten");
                _war = true;
                check(Penalty(office) == (office == PrivyCouncilOffice.Marshal ? 20 : 10),
                    office + ": only wartime Marshal has the larger penalty");
                check(b.GetAssignmentEffectMultiplier(_realm, office, assignment) == 0
                    && b.GetAssignmentDrawbackMultiplier(_realm, office, assignment) == 0,
                    office + ": captivity suspends assignment effects and drawbacks");
                foreach (var player in new[] { _holder, _crown, _challenger })
                {
                    _player = player; Daily();
                    check(b.GetOfficeHolder(_realm, office) == _holder && seat.AppointedDay == 1 && _dismissals == 0,
                        office + ": player/NPC capture preserves tenure and creates no dismissal grievance");
                }
                check(seat.Controversy == 21.5f && seat.AssignmentId == assignment && seat.LastAssignmentChangedDay == 2,
                    office + ": captive ticks add 0.5 without recovery or resetting assignment");
                check(b.GetCouncilInfluenceGain(_holder) > 0,
                    office + ": captive holder retains council influence");
                check(b.TryAppointOffice(_realm, office, _holder, false) && seat.Controversy == 21.5f && seat.AppointedDay == 1,
                    office + ": retention does not reset tenure or controversy");
                Captives.Remove(Heads[_holder]); Invalidate();
                check(Penalty(office) == 0 && b.GetAssignmentEffectMultiplier(_realm, office, assignment) > 0,
                    office + ": release removes support penalty and resumes duties");
                Daily();
                check(Math.Abs(seat.Controversy - 21.384f) < .001f && seat.AssignmentId == assignment,
                    office + ": release resumes normal recovery with the same assignment");
                Captives.Add(Heads[_holder]); Daily();
                check(Math.Abs(seat.Controversy - 21.884f) < .001f, office + ": recapture resumes accumulation");
                seat.SetControversy(99.5f, "test", _day); _player = _holder; Daily();
                check(b.GetOfficeHolder(_realm, office) == null && seat.Controversy == 100 && _dismissals == 1 && _notices == 1,
                    office + ": reaches 100 and dismisses once, including advisors and player holders");
                Daily();
                check(_dismissals == 1 && !seat.IsCaptivityVacancy,
                    office + ": dismissal creates ordinary vacancy without repeated grievances");
            }

            Captives.Clear(); _player = _challenger;
            var previousWar = _war;
            var previousDay = _day;
            var feuds = new ClaimFeudWarBehavior();
            manager.AddBehavior(feuds);
            _enemy.StringId = "bc_feud_council_claimant";
            var feud = new ClaimFeudWarRecord("test", "feud", _realm.StringId, _enemy.StringId, "bc_feud_council_holder",
                "barony", _holder.StringId, "rival", _holder.StringId, "rival", "", "", _day);
            AccessTools.Field(typeof(ClaimFeudWarBehavior), "_wars").SetValue(feuds, new List<ClaimFeudWarRecord> { feud });
            foreach (PrivyCouncilOffice office in Enum.GetValues(typeof(PrivyCouncilOffice)))
            {
                _war = false;
                var seat = Seat(office);
                if (seat.Timed) seat.BeginWork(Heads[_holder].StringId, _day, 60, .4f, legacy: true);
                float support = b.CalculateAppointmentSupport(_realm, _challenger, _holder, office);
                float due = seat.DueDay;
                int serial = seat.Serial;
                _feuding = true;
                AccessTools.Method(type, "OnFeudTransfer").Invoke(b, new object[] { _holder, _realm, _enemy });
                var nomineesForFeud = b.GetAppointmentCandidatesForVote(_realm, office);
                check(nomineesForFeud.Contains(_holder) && !nomineesForFeud.Contains(_newCaptive),
                    office + ": only the incumbent can stand while fighting a private war");
                check(!b.TrySetOfficeAssignment(_realm, office, seat.AssignmentId, _crown, true, out var hint)
                    && hint.ToString().Contains("until the dispute is settled"), office + ": private war prevents new duties");
                check(b.GetAssignmentEffectMultiplier(_realm, office, seat.AssignmentId) == 0
                    && b.GetAssignmentDrawbackMultiplier(_realm, office, seat.AssignmentId) == 0
                    && b.GetDailySalary(_realm, office) == 0, office + ": feud suspends effects and pay");
                _war = true;
                Captives.Add(Heads[_holder]);
                check(Math.Abs(support - b.CalculateAppointmentSupport(_realm, _challenger, _holder, office)
                    - (office == PrivyCouncilOffice.Marshal ? 20 : 10)) < .001f, office + ": only one absence penalty");
                for (int day = 0; day < 4; day++) Daily();
                Captives.Clear();
                for (int day = 0; day < 3; day++) Daily();
                check(b.GetOfficeHolder(_realm, office) == _holder && Math.Abs(seat.Controversy - 25) < .001f,
                    office + ": feud retains seat, adds five in seven days even while captive");
                _feuding = false;
                AccessTools.Method(type, "OnFeudTransfer").Invoke(b, new object[] { _holder, _enemy, _realm });
                check(!seat.Timed || (seat.Serial == serial && seat.DueDay == due + 7),
                    office + ": original commission resumes without rerolling");
                Daily();
                check(seat.Controversy < 25 && b.GetAssignmentEffectMultiplier(_realm, office, seat.AssignmentId) > 0,
                    office + ": duties and recovery resume once the dispute is settled");
            }
            var neglected = Seat(PrivyCouncilOffice.Seneschal, 99.5f);
            _feuding = true;
            Daily();
            _feuding = false;
            AccessTools.Method(type, "OnFeudTransfer").Invoke(b, new object[] { _holder, _enemy, _realm });
            check(neglected.Controversy == 100 && b.GetOfficeHolder(_realm, neglected.Office) == null,
                "A councillor disgraced during a private war is not reinstated on settlement");
            _war = previousWar;
            _day = previousDay;
            _enemy.StringId = "enemy";
            manager.ClearBehaviors(); manager.AddBehavior(b);
            Seat(PrivyCouncilOffice.Seneschal);
            check(b.GetSeneschalTaxBonusRate(_realm) > 0, "Free seneschal supplies tax bonus");
            Captives.Add(Heads[_holder]);
            check(b.GetSeneschalTaxBonusRate(_realm) == 0, "Captured seneschal supplies no tax bonus");
            Seat(PrivyCouncilOffice.Chancellor); Captives.Clear();
            check(b.GetClaimFeudPressureMultiplier(_realm) < 1.5f, "Free chancellor moderates feud pressure");
            Captives.Add(Heads[_holder]);
            check(b.GetClaimFeudPressureMultiplier(_realm) == 1.5f, "Captured chancellor cannot moderate feud pressure");
            Seat(PrivyCouncilOffice.Spymaster); Captives.Clear();
            check(b.GetIntrigueProxy(_realm) == Heads[_holder], "Free spymaster serves as intrigue proxy");
            Captives.Add(Heads[_holder]);
            check(b.GetIntrigueProxy(_realm) == Heads[_crown] && b.GetIntrigueSkillModifier(_realm, true) == 0
                && b.GetIntrigueSkillModifier(_realm, false) == -50, "Captured spymaster is unavailable for intrigue duties");

            Captives.Clear();
            _player = _challenger;
            var plot = ProxyWarBehavior.NpcMissionId("York", CampaignTime.Days(30));
            var invitation = new CouncilBrief { PlotId = plot };
            var offer = AccessTools.Field(type, "_councilOffer");
            offer.SetValue(b, invitation);
            b.ResolveInvestigation(ProxyWarBehavior.NpcMissionId("York", CampaignTime.Days(50)), false);
            b.ResolveInvestigation(ProxyWarBehavior.NpcMissionId("England", CampaignTime.Days(30)), false);
            check(offer.GetValue(b) == invitation, "Another sponsor or a later plot cannot consume an investigation");
            check(!b.ResolveInvestigation(plot, false) && offer.GetValue(b) == null,
                "Revoked plot withdraws its invitation and causes no exposure");
            var spySeat = Seat(PrivyCouncilOffice.Spymaster);
            b.OnConspiracyErupted(_realm);
            b.OnHostilePlotResolved(_realm, false);
            check(Math.Abs(spySeat.Controversy - 35.3f) < .001f, "An outbreak and a hostile success scale once with Spymaster competence");
            b.OnHostilePlotResolved(_realm, true);
            Captives.Add(Heads[_holder]);
            b.OnHostilePlotResolved(_realm, true);
            b.OnConspiracyErupted(_realm);
            Captives.Clear();
            check(Math.Abs(spySeat.Controversy - 30.3f) < .001f, "Exposure removes five points and a captive Spymaster gets no plot assessments");
            var timed = Seat(PrivyCouncilOffice.Seneschal);
            timed.SetAssignment("seneschal_restore_order", _day);
            timed.BeginWork(Heads[_holder].StringId, _day, 60, .70f);
            Invalidate();
            float start = _day;
            Daily();
            check(timed.Preparing && timed.DueDay == start + 14 && b.GetAssignmentEffectMultiplier(_realm,
                timed.Office, timed.AssignmentId) == 0f, "Daily work gives no benefits while preparing");
            Captives.Add(Heads[_holder]);
            Daily();
            Daily();
            Captives.Clear();
            Daily();
            check(timed.DueDay == start + 16 && timed.Preparing, "Two days in captivity postpone the due date by two days");
            _day = timed.DueDay - 1;
            Daily();
            check(timed.Stage == CommissionStage.Limited && timed.DueDay == _day + 30 &&
                Math.Abs(b.GetAssignmentEffectMultiplier(_realm, timed.Office, timed.AssignmentId) - .55f) < .001f,
                "Daily resolution starts the limited result independently of AI selection");
            _day = timed.DueDay - 1;
            Daily();
            check(!timed.Timed && timed.AssignmentId == "seneschal_none" && timed.NextAssignmentReviewDay == _day
                && b.GetAssignmentCooldownRemaining(_realm, timed.Office) == 0,
                "Result expires and releases the office for player and AI");
            var earlier = Seat(PrivyCouncilOffice.Spymaster);
            Daily();
            check(earlier.Stage == CommissionStage.Legacy && earlier.DueDay == _day + 30
                && Math.Abs(earlier.Controversy - 19.884f) < .001f, "Old standing work gets a remaining effect, not an unearned result");
            earlier.BeginWork("different_officer", _day, 60, .4f);
            Daily();
            check(!earlier.Timed && Math.Abs(earlier.Controversy - 19.768f) < .001f, "A new clan head cannot inherit credit for ongoing work");
            var reassurance = Seat(PrivyCouncilOffice.Chancellor, 20);
            reassurance.SetAssignment("chancellor_reassure_realms", 2);
            Invalidate();
            var reassuranceDefinition = PrivyCouncilAssignmentRegistry.GetAssignment(reassurance.AssignmentId);
            check(!b.GetAssignmentDescription(reassuranceDefinition, _realm).ToString().Contains("controversy each week")
                && !b.GetAssignmentStatusHint(_realm, PrivyCouncilOffice.Chancellor).ToString().Contains("controversy each week"),
                "Reassurance no longer charges weekly controversy");
            check(b.Reassurance(_realm) > 0, "Legacy duty preserves reassurance");
            reassurance.BeginWork("holder", _day, 60, .7f);
            check(b.Reassurance(_realm) == 0 && b.GetAssignmentCooldownRemaining(_realm, reassurance.Office) == 44,
                "No immediate benefit; preparation and effect share a lock");
            reassurance.ResolveWork(_day + 14);
            check(Math.Abs(b.Reassurance(_realm) - .3) < .001 && reassurance.Controversy == 20,
                "Limited reassurance delivers half the usual rate without upkeep");
            Captives.Add(Heads[_holder]);
            Invalidate();
            check(b.Reassurance(_realm) == 0, "Captivity suspends the result");
            Captives.Clear();
            var options = type.Assembly.GetType("BellumCivile.BellumCivileOptions", true);
            var settingsType = type.Assembly.GetType("BellumCivile.BellumCivileSettings", true);
            var settingsField = AccessTools.Field(options, "_settings");
            var oldSettings = settingsField.GetValue(null);
            try
            {
                var settings = Activator.CreateInstance(settingsType, true);
                AccessTools.Property(settingsType, "EnableDefensivePacts").SetValue(settings, false);
                settingsField.SetValue(null, settings);
                check(b.Reassurance(_realm) == 0, "Reassurance stops when defensive pacts are disabled");
            }
            finally { settingsField.SetValue(null, oldSettings); }
            Captives.Add(Heads[_holder]);
            // Exercise the native decision contract, then the behavior's save/load callback.
            var retained = Seat(PrivyCouncilOffice.Marshal, 35);
            var decision = new PrivyCouncilAppointmentDecision(_crown, PrivyCouncilOffice.Marshal,
                new[] { _holder, _challenger });
            var outcome = decision.DetermineInitialCandidates()
                .OfType<PrivyCouncilAppointmentDecision.PrivyCouncilAppointmentOutcome>()
                .Single(c => c.CandidateClan == _holder);
            decision.ApplyChosenOutcome(outcome);
            check(retained.AppointedDay == 1 && retained.Controversy == 35,
                "Native retention outcome preserves captive incumbent tenure and controversy");
            var oldHistory = (Dictionary<string, float>)AccessTools.Field(type, "_captivityDismissalUntilByClan").GetValue(b);
            oldHistory["legacy"] = _day + 100;
            var saved = new Store(); b.SyncData(saved); saved.IsSaving = false;
            b = new PrivyCouncilBehavior(); b.SyncData(saved);
            manager.ClearBehaviors(); manager.AddBehavior(b);
            check(b.GetOfficeHolder(_realm, PrivyCouncilOffice.Marshal) == _holder && Penalty(PrivyCouncilOffice.Marshal) == 20
                && ((Dictionary<string, float>)AccessTools.Field(type, "_captivityDismissalUntilByClan").GetValue(b)).ContainsKey("legacy"),
                "Save/load callback retains captive holder and historical dismissal entries");
            Daily();
            check(retained.Controversy == 35.5f, "Loaded captive resumes gradual controversy");

            Captives.Clear();
            var core = Seat(PrivyCouncilOffice.Marshal);
            var advisor = new PrivyCouncilOfficeRecord(_realm.StringId, PrivyCouncilOffice.FirstAdvisor, 0);
            advisor.Appoint(_challenger.StringId, 1);
            advisor.SetAssignment("first_advisor_counsel_crown", 2);
            AccessTools.Field(type, "_officeRecords").SetValue(b, new List<PrivyCouncilOfficeRecord> { core, advisor });
            Invalidate();
            check(b.GetEffectiveCoreOfficeCompetence(_realm, PrivyCouncilOffice.Marshal) > 60,
                "Available advisor contributes to cached core competence");
            Captives.Add(Heads[_challenger]);
            AccessTools.Method(type, "OnCouncillorCaptured").Invoke(b, new object[] { null, Heads[_challenger] });
            check(b.GetEffectiveCoreOfficeCompetence(_realm, PrivyCouncilOffice.Marshal) == 60,
                "Capture event removes cached advisor bonus on the same day");
            Captives.Clear();
            var release = AccessTools.Method(type, "OnCouncillorReleased");
            release.Invoke(b, new object[] { Heads[_challenger], null, null,
                Activator.CreateInstance(release.GetParameters()[3].ParameterType), false });
            check(b.GetEffectiveCoreOfficeCompetence(_realm, PrivyCouncilOffice.Marshal) > 60,
                "Release event restores advisor bonus on the same day");
            var weekLength = AccessTools.Field(typeof(CampaignTime), "DaysInWeek");
            var oldWeek = weekLength.GetValue(null);
            try
            {
                Captives.Add(Heads[_crown]);
                advisor.SetAssignment("first_advisor_mediate_council", _day);
                var pressure = AccessTools.Method(type, "ApplyMarshalPressures");
                var mediation = AccessTools.Method(type, "ApplyWeeklyAssignmentEffects");
                float reliefOverThreeWeeks = 0;
                foreach (int days in new[] { 7, 3 })
                {
                    weekLength.SetValue(null, days);
                    Invalidate();
                    core.SetControversy(20, "test", _day);
                    for (int i = 0; i < 21 / days; i++) pressure.Invoke(b, new object[] { _realm });
                    check(Math.Abs(core.Controversy - 28.1f) < .001f,
                        "A captive ruler produces consistent Marshal pressure over 21 days with week length " + days);
                    for (int i = 0; i < 21 / days; i++) mediation.Invoke(b, new object[] { _realm });
                    if (days == 7) reliefOverThreeWeeks = 28.1f - core.Controversy;
                    check(reliefOverThreeWeeks > 0 && Math.Abs(28.1f - core.Controversy - reliefOverThreeWeeks) < .001f,
                        "Advisor mediation offers equal relief over 21 days with week length " + days);
                }
            }
            finally
            {
                weekLength.SetValue(null, oldWeek);
                Captives.Clear();
            }
            var disgraced = Seat(PrivyCouncilOffice.SecondAdvisor, 100);
            _dismissals = 0; Daily();
            check(string.IsNullOrEmpty(disgraced.HolderClanId) && _dismissals == 1,
                "Free advisor at 100 is dismissed before daily recovery");
            disgraced.SetControversy(0, "test", _day);
            _day += 10; Daily();
            check(disgraced.Controversy == 0, "Empty advisory office does not accrue core vacancy controversy");

            var legacy = new PrivyCouncilOfficeRecord(_realm.StringId, PrivyCouncilOffice.Marshal, 0);
            var marker = AccessTools.Field(typeof(PrivyCouncilOfficeRecord), "_captivityVacancy");
            check(marker.GetCustomAttributes(false).Any(a => a.GetType().Name == "SaveableFieldAttribute"),
                "Legacy captivity vacancy field remains save-compatible");
            marker.SetValue(legacy, true);
            check(legacy.IsCaptivityVacancy, "Old vacancy marker is still readable");
            legacy.Appoint(_holder.StringId, _day);
            check(!legacy.IsCaptivityVacancy, "New appointment clears legacy vacancy flag");
            var severity = AccessTools.Method(type, "DismissalSeverity");
            check((int)severity.Invoke(null, new object[] { 100f, false }) == 25
                && (int)severity.Invoke(null, new object[] { 100f, true }) == 13,
                "Normal dismissal severity and legacy captivity grievance semantics remain distinct");

            Captives.Clear();
            foreach (var pair in Heads) pair.Value.StringId = pair.Key.StringId;
            _competence = 50;
            var sixth = Seat(Chaplaincy.Seat);
            Patch(AccessTools.PropertyGetter(typeof(Kingdom), "Fiefs"), nameof(Fiefs));
            Patch(AccessTools.PropertyGetter(typeof(SettlementComponent), "Settlement"), nameof(Place));
            Patch(AccessTools.PropertyGetter(typeof(Settlement), "BoundVillages"), nameof(Villages));
            var api = new CalradiaPolitics(typeof(TestFaiths), typeof(TestFaiths), null);
            var political = typeof(PoliticalContextBehavior);
            AccessTools.Field(political, "_api").SetValue(null, api);
            AccessTools.PropertySetter(political, "Started").Invoke(null, new object[] { true });
            Chaplaincy.Sync(api);
            b.ReconcileSixthSeat();
            CheckTaskRewards(check);
            check(sixth.AssignmentId == "chaplain_none" && string.IsNullOrEmpty(sixth.HolderClanId),
                "An old Second Advisor does not inherit a religious office");
            var nominees = b.GetAppointmentCandidatesForVote(_realm, Chaplaincy.Seat);
            check(nominees.Contains(_holder) && !nominees.Contains(_challenger) && !nominees.Contains(_newCaptive),
                "The Chaplain ballot requires the ruler's faith and sufficient devotion");
            sixth.Appoint(_holder.StringId, _day);
            sixth.SetAssignment(Chaplaincy.Concord, _day);
            Invalidate();
            Chaplaincy.Refresh(b);
            check(Chaplaincy.ReliefFor(_realm, Heads[_holder], Heads[_challenger]) == 3
                && Chaplaincy.ReliefFor(_realm, Heads[_holder], Heads[_crown]) == 0,
                "Half relief rounds up for a five-point faith penalty and leaves shared faith alone");
            TestFaiths.ChangeDevotion("lukewarm");
            Chaplaincy.Refresh(b);
            check(Chaplaincy.ReliefFor(_realm, Heads[_holder], Heads[_challenger]) == 0,
                "Dropping below practising removes cached concord before daily office validation");
            TestFaiths.ChangeDevotion("practising");
            Chaplaincy.Refresh(b);
            check(Chaplaincy.ReliefFor(_realm, Heads[_holder], Heads[_challenger]) == 3,
                "Regaining devotion restores concord while still in office");
            TestFaiths.ChangeDevotion("devout");
            Captives.Add(Heads[_holder]);
            Invalidate();
            Chaplaincy.Refresh(b);
            check(Chaplaincy.ReliefFor(_realm, Heads[_holder], Heads[_challenger]) == 0,
                "A captive Chaplain cannot maintain religious concord");
            Captives.Clear();
            _town = Blank<Town>(); _village = Blank<Village>();
            _seat = Blank<Settlement>(); _seat.StringId = "seat";
            _hamlet = Blank<Settlement>(); _hamlet.StringId = "hamlet";
            sixth.SetAssignment(Chaplaincy.Spread, _day);
            Invalidate();
            Chaplaincy.Refresh(b);
            check(TestFaiths.Pull("seat").SequenceEqual(new[] { "crown", "5" })
                && TestFaiths.Pull("hamlet").SequenceEqual(new[] { "crown", "5" })
                && TestFaiths.Pull("foreign") == null, "Settlement pull includes bound villages but not foreign holdings");
            TestFaiths.Excommunicate(true);
            Chaplaincy.Refresh(b);
            check(TestFaiths.Pull("seat") == null && TestFaiths.Pull("hamlet") == null,
                "An excommunicated Chaplain cannot keep spreading the ruler's faith");
            TestFaiths.Excommunicate(false);
            Chaplaincy.Refresh(b);
            check(TestFaiths.Pull("seat") != null, "Restoring the Chaplain also restores the cached settlement effect");
            Patch(AccessTools.PropertyGetter(typeof(Clan), "Heroes"), nameof(Heroes));
            Patch(AccessTools.PropertyGetter(typeof(Hero), "IsAlive"), nameof(Yes));
            Patch(AccessTools.PropertyGetter(typeof(Hero), "IsChild"), nameof(No));
            Patch(AccessTools.PropertyGetter(typeof(Hero), "IsLord"), nameof(Yes));
            sixth.SetAssignment(Chaplaincy.Devotion, _day);
            Invalidate();
            Chaplaincy.Refresh(b);
            TestFaiths.Deeds.Clear();
            _day = 12;
            Daily();
            check(TestFaiths.Pull("seat") == null && TestFaiths.Deeds.Count == 0, "Changing duty removes the old settlement effect");
            Daily();
            check(TestFaiths.Deeds.Count == 3 && !TestFaiths.Deeds.Contains("challenger"),
                "Fortnightly devotion credits each eligible noble once, excluding other faiths");
            Patch(AccessTools.Method(typeof(CouncilIncidentContext), "ChangeHolderRelation"), nameof(CaptureRelation));
            var randomInt = AccessTools.Method(typeof(TaleWorlds.Core.MBRandom), "RandomInt", new[] { typeof(int) });
            Patch(randomInt, nameof(Relation));
            Patch(AccessTools.PropertyGetter(typeof(Hero), "Clan"), nameof(Family));
            Patch(AccessTools.PropertyGetter(typeof(Hero), "IsActive"), nameof(Yes));
            Patch(AccessTools.PropertyGetter(typeof(Settlement), "OwnerClan"), nameof(Crown));
            var sanctuary = new SacredInterest(api, Heads[_challenger], "other");
            Patch(AccessTools.PropertyGetter(typeof(Settlement), "Name"), nameof(Name));
            Patch(AccessTools.PropertyGetter(typeof(Kingdom), "Leader"), nameof(PlotLeader));
            var shared = Blank<Settlement>(); shared.StringId = "shared";
            var shrines = new List<Settlement> { _seat, _hamlet };
            check(sanctuary.Score(_realm, shrines) == 13 && sanctuary.Score(_realm, new List<Settlement> { shared }) == 0,
                "A devout Tradition lord counts each interest once and respects shared sanctuaries");
            check(new SacredInterest(api, Heads[_holder], null).Score(_realm, shrines) == 0 &&
                new SacredInterest(api, Heads[_holder], "other").Score(_realm, shrines) == 5,
                "A different personal religion does not override the court's sacred interests");
            var shell = Blank<Kingdom>(); shell.StringId = "bc_feud_test_claimant";
            check(sanctuary.Score(shell, shrines) == 0, "A temporary realm never attracts a sacred-site bonus");
            var rival = Blank<Settlement>(); rival.StringId = "rival";
            shrines.Add(rival);
            var interest = new WarTargetScore();
            TestFaiths.Hostile = TestFaiths.Schism = true;
            sanctuary.Score(_realm, shrines, interest);
            var motive = WarDeclarationReasonTextHelper.SelectPrimaryMotive(interest);
            check(interest.Score == 25 && interest.Motives.Count == 2 && motive.Type == WarTargetMotiveType.WarAgainstHeresy &&
                motive.Score == 15 && motive.SubjectId == "rival" && motive.SiteFaithId == "crown",
                "One recovery and one schism cap at 25, with the stronger cause and enemy sanctuary preserved");
            check(WarDeclarationReasonTextHelper.Build(interest, null).ToString().Contains("Test faith")
                && WarDeclarationReasonTextHelper.BuildPublicJustification(motive.Type, motive.Subject).ToString().Contains("Test faith"),
                "The vote and public declaration name the same faith");
            TestFaiths.Schism = false;
            interest = new WarTargetScore();
            sanctuary.Score(_realm, shrines, interest);
            motive = WarDeclarationReasonTextHelper.SelectPrimaryMotive(interest);
            check(interest.Score == 23 && interest.Motives.Single(m => m.Type == WarTargetMotiveType.ReligiousEnmity).Score == 10 &&
                motive.Type == WarTargetMotiveType.HolySiteRecovery && motive.SubjectId == "hamlet" && motive.SiteFaithId == "other",
                "Hostility does not imply heresy; equally weighted recoveries use stable settlement IDs");
            interest.Motives.Add(new WarTargetMotive { Type = WarTargetMotiveType.Liberation, Score = 1 });
            check(WarDeclarationReasonTextHelper.SelectPrimaryMotive(interest).Type == WarTargetMotiveType.Liberation,
                "Liberation retains precedence");
            TestFaiths.Hostile = false;
            h.Unpatch(AccessTools.PropertyGetter(typeof(Settlement), "OwnerClan"), HarmonyPatchType.Prefix, h.Id);
            RunChaplainIncidentChecks(check, b, sixth, manager, Invalidate, Daily);
            h.Unpatch(AccessTools.PropertyGetter(typeof(Hero), "Clan"), HarmonyPatchType.Prefix, h.Id);
            h.Unpatch(AccessTools.PropertyGetter(typeof(Hero), "IsActive"), HarmonyPatchType.Prefix, h.Id);
            h.Unpatch(randomInt, HarmonyPatchType.Prefix, h.Id);
            PoliticalContextBehavior.Clear();
            AccessTools.PropertySetter(political, "Started").Invoke(null, new object[] { true });
            b.ReconcileSixthSeat();
            check(sixth.AssignmentId == "second_advisor_none" && string.IsNullOrEmpty(sixth.HolderClanId),
                "Removing Faiths restores the advisory seat without carrying over its holder or duties");
            PoliticalContextBehavior.Clear();
            _competence = 60;
            var patrolSeat = Seat(PrivyCouncilOffice.Marshal);
            patrolSeat.SetAssignment("marshal_organize_patrols", _day);
            RunAssignmentThreadChecks(check, b, Invalidate, Patch);

            _player = _holder;
            _current = _seat;
            AccessTools.Field(typeof(Settlement), "Town").SetValue(_seat, _town);
            Patch(AccessTools.PropertyGetter(typeof(Settlement), "CurrentSettlement"), nameof(Current));
            Patch(AccessTools.PropertyGetter(typeof(Settlement), "OwnerClan"), nameof(Crown));
            Patch(AccessTools.PropertyGetter(typeof(Settlement), "IsUnderSiege"), nameof(No));
            Patch(AccessTools.PropertyGetter(typeof(Town), "Loyalty"), nameof(Loyalty));
            Patch(AccessTools.Method(typeof(CouncilErrandQuest), "Report"), nameof(Skip));
            Patch(AccessTools.Method(typeof(CouncilErrandQuest), "ReportStop"), nameof(Skip));
            Patch(AccessTools.Method(typeof(RelationMemoryService), "ApplyChangeWithDefaultDuration"), nameof(CouncilRelation));
            Patch(AccessTools.Method(typeof(QuestBase), "CompleteQuestWithCancel"), nameof(Cancelled));
            TaskRelations.Clear();
            var relief = Seat(PrivyCouncilOffice.Seneschal);
            relief.SetAssignment("seneschal_restore_order", _day);
            relief.BeginWork(Heads[_holder].StringId, _day, 60, .95f);
            var errand = Blank<CouncilErrandQuest>();
            errand.Brief = new CouncilBrief { Realm = _realm, Ruler = Heads[_crown], Officer = Heads[_holder],
                Site = _seat, Duty = relief.AssignmentId, Office = relief.Office, Serial = relief.Serial, Due = relief.DueDay };
            AccessTools.Field(type, "_councilQuest").SetValue(b, errand);
            _loyalty = 39;
            var finish = AccessTools.Method(type, "CompleteStop");
            Action restore = () => _loyalty += 3;
            finish.Invoke(b, new object[] { errand.Brief, _seat, restore });
            finish.Invoke(b, new object[] { errand.Brief, _seat, restore });
            check(_loyalty == 42 && relief.Effort == 1 && relief.Controversy == 15 && TaskRelations.SequenceEqual(new[] { 2 }),
                "Relief that removes the original grievance still earns credit exactly once");
            var investigator = Seat(PrivyCouncilOffice.Spymaster);
            TaskRelations.Clear();
            offer.SetValue(b, invitation);
            check(!b.ResolveInvestigation(plot, true) && TaskRelations.Count == 0,
                "An unaccepted offer has no personal quest penalty");
            var withdrawn = Blank<CouncilErrandQuest>();
            withdrawn.Brief = invitation;
            AccessTools.Field(type, "_councilQuest").SetValue(b, withdrawn);
            check(!b.ResolveInvestigation(plot, false) && TaskRelations.Count == 0,
                "A cancelled investigation has no personal quest penalty");
            foreach (int verdict in new[] { 1, -1, 0 })
            {
                var investigation = Blank<CouncilErrandQuest>();
                investigation.Brief = new CouncilBrief { Realm = _realm, Ruler = Heads[_crown], Officer = Heads[_holder],
                    Site = _seat, Duty = investigator.AssignmentId, Office = investigator.Office, PlotId = plot, Verdict = verdict };
                AccessTools.Field(type, "_councilQuest").SetValue(b, investigation);
                investigator.SetControversy(20, "test", _day);
                check(b.InvestigationVerdict(plot) == verdict && b.InvestigationVerdict("other") == 0,
                    "Only the original mission uses the player's verdict: " + verdict);
                b.OnHostilePlotResolved(_realm, verdict == 1, plot);
                check(investigator.Controversy == (verdict == 1 ? 15 : 25)
                    && AccessTools.Field(type, "_councilQuest").GetValue(b) == null,
                    "Personal investigation is scored only once, including an unanswered charge: " + verdict);
            }
            check(TaskRelations.SequenceEqual(new[] { 2, -2, -2 }),
                "Investigation success, failure and expiry affect the ruler even without a matching assignment");
            TaskRelations.Clear();
            AccessTools.Field(type, "_officeRecords").SetValue(b, new List<PrivyCouncilOfficeRecord> { relief });
            Invalidate();
            Patch(AccessTools.PropertyGetter(typeof(Hero), "Clan"), nameof(Player));
            Patch(AccessTools.PropertyGetter(typeof(MobileParty), "MainParty"), nameof(Patrol));
            Patch(AccessTools.PropertyGetter(typeof(Settlement), "GatePosition"), nameof(Gate));
            AccessTools.Field(typeof(MobileParty), "_position").SetValue(_patrol, new CampaignVec2(new Vec2(10, 10), true));
            Settlement AddSite(string id, float food)
            {
                var town = Blank<Town>();
                var site = Blank<Settlement>();
                site.StringId = id;
                AccessTools.Field(typeof(Settlement), "Town").SetValue(site, town);
                Sites.Add(town, site);
                Stocks.Add(town, food);
                return site;
            }
            AddSite("far", 0);
            AddSite("highest", 48);
            var mid = AddSite("mid", 12);
            var last = AddSite("last", 28);
            var first = AddSite("first", 1);
            CheckPersonalQuests(check, b, first, mid, Seat, Invalidate, Patch);
            AccessTools.Field(type, "_officeRecords").SetValue(b, new List<PrivyCouncilOfficeRecord> { relief });
            Invalidate();
            _current = _seat;
            TaskRelations.Clear();
            check(b.TrySetOfficeAssignment(_realm, relief.Office, "seneschal_stockpile_provisions", _crown, true, out _)
                && relief.TaskChecked, "The personal roll occurs on assignment, before a daily tick");
            var route = (CouncilBrief)offer.GetValue(b);
            check(route?.Site == first && route.Second == mid && route.Third == last && route.Quantity == 30
                && route.Due == relief.DueDay, "The three hungriest reachable garrisons share the preparation deadline");
            offer.SetValue(b, null);
            errand.Brief = route;
            AccessTools.Field(type, "_councilQuest").SetValue(b, errand);
            int cargo = 90;
            void Deliver(Settlement target)
            {
                _current = target;
                Action deliver = () => { cargo -= route.Quantity; Stocks[target.Town] += route.Quantity; };
                finish.Invoke(b, new object[] { route, target, deliver });
            }
            Deliver(last);
            Deliver(last);
            check(route.Completed == 4 && route.Pending == 3 && relief.Effort == 0 && cargo == 60 && TaskRelations.Count == 0,
                "An out-of-order delivery cannot be repeated or complete the whole undertaking");
            Stocks[mid.Town] = 75;
            AccessTools.Method(type, "ReviewCouncilTask").Invoke(b, new object[] { _day });
            check(route.Pending == 1 && route.Excused == 2 && relief.Effort == 0, "An independently supplied garrison drops out");
            var loaded = Blank<CouncilBrief>();
            foreach (var field in typeof(CouncilBrief).GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
                .Where(f => f.IsDefined(typeof(TaleWorlds.SaveSystem.SaveableFieldAttribute), false)))
                field.SetValue(loaded, field.GetValue(route));
            route = errand.Brief = loaded;
            check(route.Pending == 1 && route.StopAt(last) == 0 && route.StopAt(mid) == 0
                && route.StopAt(first) == 1 && route.Quantity == 30 && route.Due == relief.DueDay,
                "Saved fields preserve delivery credit, excused stops, cargo and deadline");
            Deliver(first);
            check(route.Pending == 0 && cargo == 30 && relief.Effort == 1 && TaskRelations.SequenceEqual(new[] { 2 }),
                "Only the final delivery awards the ruler's favour");
            TaskRelations.Clear();

            Votes.Clear();
            _resignations = _cancelled = 0;
            _influence = 0;
            Patch(AccessTools.PropertyGetter(typeof(Kingdom), "UnresolvedDecisions"), nameof(Decisions));
            Patch(AccessTools.Method(typeof(ChangeClanInfluenceAction), "Apply"), nameof(Influence));
            var view = Blank<PrivyCouncilVM>();
            var selected = Blank<PrivyCouncilOfficeVM>();
            AccessTools.Field(typeof(PrivyCouncilVM), "_kingdom").SetValue(view, _realm);
            AccessTools.Field(typeof(PrivyCouncilVM), "_selectedOffice").SetValue(view, selected);
            AccessTools.Field(typeof(PrivyCouncilOfficeVM), "_portraitClan").SetValue(selected, _holder);
            AccessTools.Field(typeof(PrivyCouncilOfficeVM), "<Office>k__BackingField").SetValue(selected, relief.Office);
            AccessTools.Field(typeof(PrivyCouncilOfficeVM), "<HasHolder>k__BackingField").SetValue(selected, true);
            void RefreshActions() => AccessTools.Method(typeof(PrivyCouncilVM), "RefreshProposalState").Invoke(view, new object[] { b });
            _player = _challenger;
            RefreshActions();
            check(view.DismissText == "Dismiss" && view.ShowDismissCost && !view.IsDismissEnabled
                && !b.TryResignPlayerOffice(_realm, relief.Office, out _), "A vassal cannot resign another clan's seat");
            _player = _holder;
            RefreshActions();
            check(view.DismissText == "Resign" && !view.ShowDismissCost && view.IsDismissEnabled,
                "Selecting your seat offers resignation with no influence price");
            var vote = Blank<PrivyCouncilAppointmentDecision>();
            AccessTools.Field(typeof(PrivyCouncilAppointmentDecision), "_office").SetValue(vote, relief.Office);
            Votes.Add(vote);
            check(!b.TryResignPlayerOffice(_realm, relief.Office, out _) && _resignations == 0,
                "A vote filed after opening the confirmation protects the incumbent");
            AccessTools.Field(typeof(PrivyCouncilAppointmentDecision), "_office").SetValue(vote, PrivyCouncilOffice.Marshal);
            relief.SetControversy(100, "test", _day);
            check(!b.TryResignPlayerOffice(_realm, relief.Office, out _), "Resignation cannot preempt disgrace");
            relief.SetControversy(30, "test", _day);
            int dismissals = _dismissals;
            AccessTools.Field(type, "_councilQuest").SetValue(b, errand);
            check(b.TryResignPlayerOffice(_realm, relief.Office, out _) && _resignations == 1 && _influence == 0
                && _cancelled == 1 && TaskRelations.Count == 0 && _dismissals == dismissals && !relief.Timed && relief.VacancyStartedDay == _day
                && b.GetOfficeHolder(_realm, relief.Office) == null, "Unrelated votes allow free resignation and cancellation of council duties");
            Votes.Clear();
            relief.Appoint(_challenger.StringId, _day);
            check(!b.TryResignPlayerOffice(_realm, relief.Office, out _) && _resignations == 1
                && b.GetOfficeHolder(_realm, relief.Office) == _challenger, "Stale confirmation cannot displace a successor");
            var campaigns = new MarshalCampaignBehavior();
            var orders = new RoyalArmyOrdersBehavior();
            manager.AddBehavior(campaigns);
            manager.AddBehavior(orders);
            var fronts = (List<MarshalCampaignEntry>)AccessTools.Field(typeof(MarshalCampaignBehavior), "_fronts").GetValue(campaigns);
            fronts.Add(new MarshalCampaignEntry { Realm = _realm });
            var riders = (Dictionary<Army, RoyalArmyOrder>)AccessTools.Field(typeof(RoyalArmyOrdersBehavior), "_pending").GetValue(orders);
            var army = Blank<Army>();
            riders[army] = new RoyalArmyOrder { Army = army, Realm = _realm, Issuer = Heads[_holder], PayingClan = _holder, ReservedInfluence = 50 };
            Seat(PrivyCouncilOffice.Marshal);
            check(b.TryResignPlayerOffice(_realm, PrivyCouncilOffice.Marshal, out _) && _resignations == 2
                && fronts.Count == 0 && riders.Count == 0 && _influence == 50,
                "Resigning the Marshal's office withdraws pending campaigns and refunds undelivered orders");

            var plots = new ProxyWarBehavior();
            manager.AddBehavior(plots);
            var recruit = new CharacterObject { StringId = "local_recruit" };
            AccessTools.Method(typeof(TaleWorlds.Core.BasicCharacterObject), "SetName")
                .Invoke(recruit, new object[] { new TextObject("{=!}Local Recruit") });
            var traveller = (CharacterObject)AccessTools.Method(type, "TravellerTemplate").Invoke(null, new object[] { recruit });
            check(traveller.Name.ToString() == "Suspicious Traveller" && recruit.Name.ToString() == "Local Recruit"
                && traveller.StringId != recruit.StringId, "The named street suspect does not rename local troops");
            string Investigate(params string[] args) =>
                CheatCommands.CouncilTask(new[] { "investigation" }.Concat(args).ToList());
            check(Investigate().Contains("Spymaster"), "An investigation cannot be forced without the office");
            var spy = Seat(PrivyCouncilOffice.Spymaster);
            spy.BeginWork(Heads[_holder].StringId, _day, 50, .9f);
            h.Unpatch(AccessTools.PropertyGetter(typeof(Kingdom), "RulingClan"), HarmonyPatchType.Prefix, h.Id);
            Patch(AccessTools.PropertyGetter(typeof(Kingdom), "RulingClan"), nameof(PlotRuler));
            Patch(AccessTools.PropertyGetter(typeof(Kingdom), "Name"), nameof(Name));
            Patch(AccessTools.PropertyGetter(typeof(Kingdom), "IsMinorFaction"), nameof(No));
            Patch(AccessTools.Method(typeof(Kingdom), "IsAllyWith"), nameof(No));
            Patch(AccessTools.PropertyGetter(typeof(Town), "IsTown"), nameof(Yes));
            Patch(AccessTools.PropertyGetter(typeof(Hero), "Gold"), nameof(Gold));
            Patch(AccessTools.Method(typeof(GiveGoldAction), "ApplyBetweenCharacters"), nameof(Charge));
            Patch(AccessTools.Method(typeof(TaleWorlds.Core.MBRandom), "RandomInt", new[] { typeof(int) }), nameof(Relation));
            Patch(AccessTools.Method(typeof(ProxyWarBehavior), "ApplyDiscoveryFallout"), nameof(Expose));
            Patch(AccessTools.Method(typeof(ProxyWarBehavior), "CalculateDiscoveryChance",
                new[] { typeof(Hero), typeof(Hero), typeof(int) }), nameof(Zero));
            InvestigationLog.Clear();
            _sponsorGold = _plotCosts = _exposures = 0;
            check(Investigate("enemy").Contains("eligible sponsor"), "A test plot still respects the sponsor's reserve");
            _sponsorGold = 300000;
            check(Investigate(_realm.StringId).Contains("eligible sponsor"), "The player realm cannot sponsor its own investigation");
            offer.SetValue(b, errand.Brief);
            check(Investigate().Contains("No plot started") && _plotCosts == 0 && offer.GetValue(b) == errand.Brief,
                "No charges or overwritten invitation while another case is pending");
            offer.SetValue(b, null);
            AccessTools.Field(type, "_lastTaskDay").SetValue(b, _day);
            var result = Investigate("enemy");
            var brief = (CouncilBrief)offer.GetValue(b);
            check(brief?.Investigation == true && brief.Office == PrivyCouncilOffice.Spymaster && brief.Site != null
                && brief.Due == _day + 10 && brief.PlotId == ProxyWarBehavior.NpcMissionId("enemy", CampaignTime.Days(brief.Due))
                && _plotCosts == 80000, "Command queues a paid ten-day plot despite a recent errand: " + result);
            check(Investigate().Contains("eligible sponsor") && _plotCosts == 80000 && offer.GetValue(b) == brief,
                "An active foreign mission cannot be replaced by another test plot");
            var caseFile = Blank<CouncilErrandQuest>();
            caseFile.Brief = brief;
            offer.SetValue(b, null);
            AccessTools.Field(type, "_councilQuest").SetValue(b, caseFile);
            var arrest = AccessTools.Method(type, "Arrest");
            var answer = AccessTools.Method(type, "AnswerWatch");
            var resolve = AccessTools.Method(typeof(ProxyWarBehavior), "ResolveNpcMissions");
            _current = brief.Site;
            arrest.Invoke(b, new object[] { brief, brief.Suspect, true });
            arrest.Invoke(b, new object[] { brief, (brief.Suspect + 1) % 3, true });
            answer.Invoke(b, new object[] { brief });
            resolve.Invoke(plots, null);
            check(_exposures == 0 && spy.Effort == 0 && brief.GuardReport && brief.Verdict == 1
                && InvestigationLog.Count == 1 && InvestigationLog[0].Contains("forced to kill"),
                "The street fight records resistance once without resolving the case inside town");
            _current = null;
            var unrelated = new CouncilBrief { Realm = brief.Realm, PlotId = "other", GuardReport = true, Verdict = 1 };
            check(!plots.ResolveInvestigatedPlot(unrelated) && _exposures == 0,
                "The watch cannot advance an unrelated mission against the same realm");
            answer.Invoke(b, new object[] { brief });
            answer.Invoke(b, new object[] { brief });
            check(_exposures == 1 && spy.Effort == 1 && spy.Controversy == 15 && !brief.GuardReport
                && InvestigationLog.Count == 2 && InvestigationLog[1].Contains("right man")
                && AccessTools.Field(type, "_councilQuest").GetValue(b) == null,
                "The watch resolves the correct plot and credits Counter-Espionage on departure");
            _day = brief.Due;
            resolve.Invoke(plots, null);
            check(_exposures == 1 && spy.Controversy == 15 && _plotCosts == 80000 && TaskRelations.SequenceEqual(new[] { 2 }),
                "The ordinary mission timer cannot settle or charge the case twice");
            foreach (bool won in new[] { true, false })
            {
                Investigate("enemy");
                brief = (CouncilBrief)offer.GetValue(b);
                caseFile.Brief = brief;
                offer.SetValue(b, null);
                AccessTools.Field(type, "_councilQuest").SetValue(b, caseFile);
                InvestigationLog.Clear();
                float before = spy.Controversy;
                _current = brief.Site;
                arrest.Invoke(b, new object[] { brief, won ? (brief.Suspect + 1) % 3 : brief.Suspect, won });
                if (won)
                {
                    _current = null;
                    answer.Invoke(b, new object[] { brief });
                }
                else
                {
                    _day = brief.Due;
                    resolve.Invoke(plots, null);
                }
                check(brief.Verdict < 0 && !brief.GuardReport && spy.Controversy == before + 5
                    && AccessTools.Field(type, "_councilQuest").GetValue(b) == null
                    && InvestigationLog.Count == 2 && InvestigationLog[0].Contains(won ? "forced to kill" : "struck you down")
                    && InvestigationLog[1].Contains(won ? "no spy" : "no trace"),
                    won ? "A wrong accusation fails even if the watch uncovers the plot independently"
                        : "Defeat fails with an escape report even if the player waits in town until the deadline");
            }
            check(TaskRelations.SequenceEqual(new[] { 2, -2, -2 }),
                "The watch awards favour once for the right suspect and penalizes a mistake or defeat once each");
        }
        finally
        {
            PoliticalContextBehavior.Clear();
            _duringOfficeIndex = null; _patrol = null;
            TestFaiths.Pull = null; TestFaiths.Deeds.Clear();
            _town = null; _village = null; _seat = _hamlet = null;
            Sites.Clear(); Stocks.Clear(); _current = null;
            h.UnpatchAll(h.Id); Heads.Clear(); Captives.Clear(); ticks.SetValue(null, oldTicks);
            AccessTools.PropertySetter(typeof(Campaign), "Current").Invoke(null, new object[] { old });
        }
    }

    private static readonly List<KingdomDecision> Votes = new List<KingdomDecision>();
    private static bool Decisions(ref MBReadOnlyList<KingdomDecision> __result)
    { __result = new MBReadOnlyList<KingdomDecision>(Votes); return false; }
    private static int _resignations, _cancelled;
    private static float _influence;
    private static readonly List<int> TaskRelations = new List<int>();
    private static bool CouncilRelation(Hero firstHero, Hero secondHero, int relationChange, string sourceId, RelationMemoryScope scope, string contextText)
    {
        if (firstHero != Heads[_crown] || secondHero != Heads[_holder] || scope != RelationMemoryScope.Personal)
            throw new InvalidOperationException("Unexpected ruler or councillor in a personal relation change");
        if (sourceId == RelationMemorySources.CouncilWork && !string.IsNullOrWhiteSpace(contextText))
        {
            TaskRelations.Add(relationChange);
            return false;
        }
        if (relationChange != -5 || sourceId != RelationMemorySources.CouncilResignation)
            throw new InvalidOperationException("Unexpected resignation consequence");
        _resignations++;
        return false;
    }
    private static bool Cancelled() { _cancelled++; return false; }
    private static bool Influence(float __1) { _influence += __1; return false; }
    private static int _chaplainRelation;
    private static bool CaptureRelation(int __0) { _chaplainRelation += __0; return false; }

    private static void RunChaplainIncidentChecks(Action<bool, string> check, PrivyCouncilBehavior council,
        PrivyCouncilOfficeRecord record, Manager manager, Action invalidate, Action daily)
    {
        const PrivyCouncilOffice office = Chaplaincy.Seat;
        var incidents = new CouncilIncidentBehavior();
        void Install(CouncilIncidentBehavior behavior)
        {
            manager.RemoveBehavior<CouncilIncidentBehavior>();
            manager.AddBehavior(behavior);
            AccessTools.Field(typeof(PrivyCouncilBehavior), "_incidentBehavior").SetValue(council, behavior);
            incidents = behavior;
        }
        Install(incidents);
        CouncilIncidentContext Context(string duty, CouncilIncidentQuality quality) =>
            new CouncilIncidentContext(incidents, council, _realm, office, duty, _holder, 50, quality);
        var duties = new Dictionary<string, string>
        {
            [Chaplaincy.Spread] = CouncilIncidentAspects.ChaplainSpread,
            [Chaplaincy.Devotion] = CouncilIncidentAspects.ChaplainDevotion,
            [Chaplaincy.Concord] = CouncilIncidentAspects.ChaplainConcord
        };
        var results = new HashSet<string>();
        foreach (var duty in duties)
        {
            record.SetAssignment(duty.Key, _day);
            invalidate();
            foreach (var story in CouncilIncidentRegistry.GetEligibleDefinitions(office, duty.Key))
            {
                var ctx = Context(duty.Key, CouncilIncidentQuality.Success);
                var options = story.GetOptions(ctx);
                var hints = string.Join(" ", options.SelectMany(o => o.GetHints(ctx)));
                check(story.GetDescription(ctx).ToString().Contains("Test councillor") && options.Count == 3
                    && hints.Contains("Chaplain") && !hints.Contains("Advisor") && !hints.Contains("{"),
                    story.Id + " renders the correct holder, office and choices");
                void Outcome(int choice, CouncilIncidentQuality quality, float multiplier, int controversy, int relation)
                {
                    incidents.ClearAssignmentAspectModifiers(_realm, office);
                    record.SetControversy(30, "test", _day);
                    _chaplainRelation = 0;
                    var text = string.Join(" ", options[choice].Apply(Context(duty.Key, quality)));
                    var effects = incidents.GetActiveAssignmentModifiers(_realm, office, duty.Key);
                    check(text.Length > 0 && results.Add(text) && _chaplainRelation == relation
                        && record.Controversy == 30 + controversy
                        && incidents.GetAssignmentAspectMultiplier(_realm, office, duty.Key, duty.Value) == multiplier
                        && (multiplier == 1 ? effects.Count == 0 : effects.Count == 1
                            && effects[0].SourceId == story.Id && effects[0].IncidentTitle.ToString() == story.GetTitle(ctx).ToString()
                            && effects[0].RemainingDays == (choice == 0 ? 30 : 15)), story.Id + " choice " + choice + " " + quality);
                }
                Outcome(0, CouncilIncidentQuality.Success, 2, -5, 5);
                Outcome(0, CouncilIncidentQuality.Neutral, 1.5f, 0, 5);
                Outcome(0, CouncilIncidentQuality.Failure, 0.5f, 10, 5);
                Outcome(1, CouncilIncidentQuality.Neutral, 1, 0, -10);
                Outcome(2, CouncilIncidentQuality.Success, 1.5f, -2, 0);
                Outcome(2, CouncilIncidentQuality.Neutral, 1, 0, 0);
                Outcome(2, CouncilIncidentQuality.Failure, 0.75f, 5, 0);
            }
        }
        check(results.Count == 63, "Nine Chaplain petitions each have seven distinct outcomes");
        incidents.ClearAssignmentAspectModifiers(_realm, office);

        void Assign(string duty)
        {
            check(council.TrySetOfficeAssignment(_realm, office, duty, _crown, true, out _) && record.Preparing
                && record.DueDay == _day + 15 && !council.IsAssignmentActive(_realm, office, duty),
                "The Chaplain prepares orders without early benefits: " + duty);
            // Simulate a pre-commission save to exercise the old petitions and their saved modifiers.
            record.BeginWork(Heads[_holder].StringId, _day, 50, 0, legacy: true);
            invalidate();
        }
        void Endorse(string id, CouncilIncidentQuality quality)
        {
            var ctx = Context(record.AssignmentId, quality);
            CouncilIncidentRegistry.GetDefinition(id).GetOptions(ctx)[0].Apply(ctx);
        }

        Assign(Chaplaincy.Spread);
        Endorse("chaplain_spread_petition", CouncilIncidentQuality.Success);
        Chaplaincy.Refresh(council);
        check(TestFaiths.Pull("seat")[1] == "10" && TestFaiths.Pull("hamlet")[1] == "10"
            && council.GetAssignmentStatusHint(_realm, office).ToString().Contains("Preachers on the Road"),
            "Settlement and village pull and the active incident tooltip reflect the endorsement");
        Captives.Add(Heads[_holder]);
        invalidate();
        Chaplaincy.Refresh(council);
        check(TestFaiths.Pull("seat") == null, "Captivity suspends boosted religious influence");
        Captives.Clear();
        invalidate();
        var saved = new Store();
        incidents.SyncData(saved);
        saved.Values["BellumCivile_CouncilIncident_PendingEvent"] = "chaplain_spread_petition";
        saved.Values["BellumCivile_CouncilIncident_PendingKingdom"] = _realm.StringId;
        saved.IsSaving = false;
        Install(new CouncilIncidentBehavior());
        incidents.SyncData(saved);
        AccessTools.Method(typeof(CouncilIncidentBehavior), "CompletePendingIncident").Invoke(incidents, null);
        bool Cooling(string id, float day) => (bool)AccessTools.Method(typeof(CouncilIncidentBehavior), "IsIncidentOnCooldown")
            .Invoke(incidents, new object[] { _realm, CouncilIncidentRegistry.GetDefinition(id), day });
        check(Cooling("chaplain_spread_petition", _day + 83) && !Cooling("chaplain_spread_petition", _day + 84)
            && !Cooling("chaplain_spread_local_tongue", _day), "A restored petition cools down independently for 84 days");
        _day += 29;
        Chaplaincy.Refresh(council);
        check(TestFaiths.Pull("seat")[1] == "10", "An active incident survives council incident SyncData");
        _day++;
        Chaplaincy.Refresh(council);
        check(TestFaiths.Pull("seat")[1] == "5", "The pull bonus expires without opening the council");

        Assign(Chaplaincy.Concord);
        Endorse("chaplain_concord_petition", CouncilIncidentQuality.Success);
        Endorse("chaplain_concord_feast", CouncilIncidentQuality.Neutral);
        Chaplaincy.Refresh(council);
        check(Chaplaincy.ReliefFor(_realm, Heads[_holder], Heads[_challenger]) == 5,
            "Overlapping concessions never turn a faith penalty into a bonus");
        Assign(Chaplaincy.Devotion);
        Chaplaincy.Refresh(council);
        check(incidents.GetActiveAssignmentModifiers(_realm, office, Chaplaincy.Concord).Count == 0
            && Chaplaincy.ReliefFor(_realm, Heads[_holder], Heads[_challenger]) == 0,
            "Reassignment clears both the concord snapshot and its incident modifiers");
        TestFaiths.Deeds.Clear();
        Endorse("chaplain_devotion_petition", CouncilIncidentQuality.Neutral);
        _day = 55;
        daily();
        check(TestFaiths.Deeds.Count == 3, "Fractional devotion awards only whole points on the first fortnight");
        _day += 13;
        daily();
        check(TestFaiths.Deeds.Count == 9, "The second fortnight includes carried devotion");
        record.AccrueDevotion(0.5f);
        Assign(Chaplaincy.Spread);
        Assign(Chaplaincy.Devotion);
        check(record.AccrueDevotion(0.5f) == 0, "Reassignment clears fractional devotion");
        record.Vacate(_day);
        record.Appoint(_holder.StringId, _day);
        check(record.AccrueDevotion(0.5f) == 0, "A new appointment does not inherit fractional devotion");
        record.SetAssignment(Chaplaincy.Spread, _day);
        record.BeginWork(Heads[_holder].StringId, _day, 50, .60f);
        invalidate();
        var previousPlayer = _player;
        _player = _crown;
        var question = (CouncilIncidentDefinition)AccessTools.Field(typeof(CouncilIncidentBehavior), "Conscience").GetValue(null);
        check(PoliticalContextBehavior.Invitations?.CanInvite("challenger", "crown") == true &&
            Chaplaincy.Qualified(_realm, _holder) == true, "The faith provider and Chaplain are available");
        check((bool)AccessTools.Method(typeof(CouncilIncidentBehavior), "AtCourt")
            .Invoke(null, new object[] { _realm, _holder, Heads[_challenger] }), "Guest belongs to the court");
        check(incidents.TryQueuePlayerCouncilIncident(question.Id, out string reason), "Eligible vassal gets a private audience: " + reason);
        var audience = new Store();
        incidents.SyncData(audience);
        check(audience.Values["BC_Conscience_Guest"] == Heads[_challenger], "The named guest is saved");
        audience.IsSaving = false;
        void Reload() { Install(new CouncilIncidentBehavior()); incidents.SyncData(audience); }
        Reload();
        var court = Context(Chaplaincy.Spread, CouncilIncidentQuality.Neutral);
        var choices = question.GetOptions(court);
        check(choices.Count == 2 && !question.GetDescription(court).ToString().Contains("{"), "Reloaded petition keeps two personal choices");
        choices[1].Apply(court);
        choices[0].Apply(court);
        check(TestFaiths.Invitations == 0, "Respecting conscience consumes the audience without conversion");
        Reload();
        court = Context(Chaplaincy.Spread, CouncilIncidentQuality.Neutral);
        choices = question.GetOptions(court);
        Captives.Add(Heads[_challenger]);
        choices[0].Apply(court);
        check(TestFaiths.Invitations == 0 && question.GetOptions(court).Count == 0, "Captivity cancels an invitation even after opening");
        Captives.Clear();
        Reload();
        court = Context(Chaplaincy.Spread, CouncilIncidentQuality.Neutral);
        choices = question.GetOptions(court);
        choices[0].Apply(court);
        choices[0].Apply(court);
        check(TestFaiths.Invitations == 1 && record.Advice == CouncilAdvice.Ordinary, "One attempt per audience, no assignment modifier");
        AccessTools.Method(typeof(CouncilIncidentBehavior), "CompletePendingIncident").Invoke(incidents, null);
        _player = previousPlayer;
        record.Advise(CouncilAdvice.Endorse);
        _day = record.DueDay - 1;
        daily();
        Chaplaincy.Refresh(council);
        check(record.Stage == CommissionStage.Limited && TestFaiths.Pull("seat")[1] == "3.13",
            "A limited Chaplain result applies half the endorsed religious pull");
        _day = record.DueDay - 1;
        daily();
        Chaplaincy.Refresh(council);
        check(!record.Timed && TestFaiths.Pull("seat") == null, "Expired Chaplain work clears the Faiths snapshot");
        TestFaiths.Deeds.Clear();
        record.SetAssignment(Chaplaincy.Devotion, _day);
        record.BeginWork(Heads[_holder].StringId, _day, 50, 0);
        _day = record.DueDay;
        record.ResolveWork(_day);
        invalidate();
        for (int day = 1; day <= 30; day++)
        {
            daily();
            check(TestFaiths.Deeds.Count == 3 * (day / 14) && !TestFaiths.Deeds.Contains("challenger"),
                "Only same-faith nobles gain devotion on service days 14 and 28, day " + day);
        }
        check(!record.Timed, "Strengthen Devotion releases the Chaplain at the end of the commission");
        manager.RemoveBehavior<CouncilIncidentBehavior>();
        AccessTools.Field(typeof(PrivyCouncilBehavior), "_incidentBehavior").SetValue(council, null);
    }

    private static void RunAssignmentThreadChecks(Action<bool, string> check, PrivyCouncilBehavior council,
        Action invalidate, Action<MethodBase, string> patch)
    {
        const PrivyCouncilOffice Office = PrivyCouncilOffice.Marshal;
        const string Assignment = "marshal_organize_patrols";
        const string Aspect = "patrol_party_size";
        var incidents = new CouncilIncidentBehavior();
        incidents.SetAssignmentAspectModifier(_realm, Office, Assignment, Aspect, "thread_test", 1.25f, 5f);

        _patrol = (MobileParty)FormatterServices.GetUninitializedObject(typeof(MobileParty));
        var party = (PartyBase)FormatterServices.GetUninitializedObject(typeof(PartyBase));
        AccessTools.Field(typeof(PartyBase), "<MobileParty>k__BackingField").SetValue(party, _patrol);
        patch(AccessTools.PropertyGetter(typeof(MobileParty), "IsPatrolParty"), nameof(Yes));
        patch(AccessTools.PropertyGetter(typeof(MobileParty), "HomeSettlement"), nameof(NoPatrolHome));
        patch(AccessTools.PropertyGetter(typeof(MobileParty), "MapFaction"), nameof(PatrolFaction));
        var patches = typeof(PrivyCouncilBehavior).Assembly.GetType("BellumCivile.CouncilAssignmentRuntimePatches", true);
        var councilField = AccessTools.Field(patches, "_councilBehavior");
        var incidentField = AccessTools.Field(patches, "_incidentBehavior");
        var oldCouncil = councilField.GetValue(null);
        var oldIncidents = incidentField.GetValue(null);
        var applyPatrol = AccessTools.Method(patches, "ApplyPatrolSizeAssignment");
        float PatrolSize()
        {
            var args = new object[] { party, new ExplainedNumber(100f) };
            applyPatrol.Invoke(null, args);
            return ((ExplainedNumber)args[1]).ResultNumber;
        }

        try
        {
            councilField.SetValue(null, council);
            incidentField.SetValue(null, incidents);
            invalidate();
            float size = 0, effect = 0, drawback = 0, aspect = 0;
            bool officeMissing = false;
            Exception failure = null;
            void ReadOnWorker()
            {
                var worker = new Thread(() =>
                {
                    try
                    {
                        size = PatrolSize();
                        effect = council.GetAssignmentEffectMultiplier(_realm, Office, Assignment, requireFunding: true);
                        drawback = council.GetAssignmentDrawbackMultiplier(_realm, Office, Assignment);
                        aspect = incidents.GetAssignmentAspectMultiplier(_realm, Office, Assignment, Aspect);
                        officeMissing = council.GetOfficeRecords(_realm).Count == 0 && council.GetOfficeRecord(_realm, Office) == null
                            && council.GetOfficeHolder(_realm, Office) == null;
                    }
                    catch (Exception ex) { failure = ex; }
                }) { IsBackground = true };
                worker.Start();
                if (!worker.Join(TimeSpan.FromSeconds(5)))
                    throw new TimeoutException("Worker council reads must not wait for the campaign thread");
                if (failure != null) throw new InvalidOperationException("Worker council query failed", failure);
            }

            bool overlapped = false;
            _duringOfficeIndex = () =>
            {
                _duringOfficeIndex = null;
                overlapped = true;
                ReadOnWorker();
            };
            float ownerSize = PatrolSize();
            check(overlapped && size == 100f && effect == 0f && drawback == 0f && aspect == 1f && officeMissing,
                "Overlapping worker reads leave patrol size and incidents neutral during a dirty council index rebuild");
            check(ownerSize > 110f && Math.Abs(incidents.GetAssignmentAspectMultiplier(_realm, Office, Assignment, Aspect) - 1.25f) < .001f
                && council.GetOfficeRecords(_realm).Count == 1,
                "Campaign-thread patrol size and incident bonus remain active without duplicate office records");

            ReadOnWorker();
            check(size == 100f && effect == 0f && drawback == 0f && aspect == 1f && officeMissing,
                "Worker reads also bypass live records and assignment state when the caches are already warm");
            check(Math.Abs(PatrolSize() - ownerSize) < .001f, "Worker reads leave the campaign thread's cached patrol bonus unchanged");
        }
        finally
        {
            _duringOfficeIndex = null;
            councilField.SetValue(null, oldCouncil);
            incidentField.SetValue(null, oldIncidents);
        }
    }
}
