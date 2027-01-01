using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using System.Xml;
using BellumCivile;
using BellumCivile.Behaviors;
using BellumCivile.UI;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;
using TaleWorlds.Localization;

internal static partial class ClaimFeudCooldownTests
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
        private readonly Dictionary<string, object> _data = new Dictionary<string, object>();
        public bool IsLoading { get; set; }
        public bool IsSaving => !IsLoading;
        public bool SyncData<T>(string key, ref T data)
        {
            if (IsSaving)
            {
                object value = data;
                if (value is List<ClaimFeudRecord> records)
                    value = records.Select(Clone).ToList();
                if (value is Dictionary<string, string> ids)
                    value = new Dictionary<string, string>(ids);
                _data[key] = value;
            }
            else if (_data.TryGetValue(key, out object value)) data = (T)value;
            return true;
        }
        private static ClaimFeudRecord Clone(ClaimFeudRecord record)
        {
            var copy = Blank<ClaimFeudRecord>();
            foreach (var field in typeof(ClaimFeudRecord).GetFields(BindingFlags.Instance | BindingFlags.NonPublic))
            {
                if (field.GetCustomAttributes(false).Any(a => a.GetType().Name == "SaveableFieldAttribute"))
                    field.SetValue(copy, field.GetValue(record));
            }
            return copy;
        }
    }

    private static readonly Dictionary<Clan, Hero> Heads = new Dictionary<Clan, Hero>();
    private static readonly List<Clan> Houses = new List<Clan>();
    private static readonly HashSet<Kingdom> WarEnemies = new HashSet<Kingdom>();
    private static Campaign _campaign;
    private static Manager _manager;
    private static Kingdom _realm;
    private static Clan _crown, _claimant, _holder, _other, _player;
    private static FeudalTitleBehavior _titles;
    private static ClaimFeudBehavior _feuds;
    private static RealmPeaceEnforcementBehavior _peace;
    private static FeudalTitleRecord _title;
    private static float _day, _influence;
    private static int _spends;
    private static int _refunds, _starts, _accepted;
    private static bool _allowSpend, _allowStart, _unsafeUltimatum, _playerWasInLaunch, _extraPlayerCall;
    private static Action _acceptUltimatum, _refuseUltimatum;
    private static FactionObject _launched;
    private static FeudalTitleRecord _sovereign, _barony;
    private static readonly Dictionary<Clan, Kingdom> RealmOverrides = new Dictionary<Clan, Kingdom>();
    private static readonly Dictionary<Settlement, Clan> Owners = new Dictionary<Settlement, Clan>();
    private static readonly List<KingdomDecision> PendingVotes = new List<KingdomDecision>();
    private static int _titleSettlementTransfers, _civilTrackers, _tribunals;
    private static bool _forceTitleCollapse;
    private static InquiryData _inquiry;
    private static bool _canShowVacancyNotice;
    private static float _playerInfluenceSpent;
    private static int _truceYears;
    private static int _escalationPetitions, _escalationUltimatums, _automaticUltimatums, _abandonRelation;
    private static bool CaptureInquiry(InquiryData data) { _inquiry = data; return false; }
    private static bool CanShowEscalation(ref bool __result) { __result = _inquiry == null; return false; }
    private static bool CapturePetition() { _escalationPetitions++; return false; }
    private static bool CaptureUltimatum(ref bool __result) { _escalationUltimatums++; __result = true; return false; }
    private static bool CaptureAutomaticUltimatum(ref UltimatumResolution __result)
    { _automaticUltimatums++; __result = UltimatumResolution.DemandsAccepted; return false; }
    private static bool CaptureAbandonRelation(int relationChange) { _abandonRelation += relationChange; return false; }
    private static bool StablePower(FactionObject __instance, ref object __result)
    {
        __result = Activator.CreateInstance(typeof(FactionObject).Assembly.GetType("BellumCivile.RebellionPowerProjection", true),
            __instance.ParentKingdom, __instance.Members, null, null, 100f);
        return false;
    }
    private static bool CapturePlayerInfluence(float amount) { _playerInfluenceSpent -= amount; return false; }
    private static T Blank<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));
    private static T Field<T>(object o, string name) => (T)AccessTools.Field(o.GetType(), name).GetValue(o);
    private static object Call(object o, string name, params object[] args) => AccessTools.Method(o.GetType(), name).Invoke(o, args);
    private static List<ClaimFeudRecord> Records => Field<List<ClaimFeudRecord>>(_feuds, "_feuds");
    private static Dictionary<string, float> PeaceTimers => Field<Dictionary<string, float>>(_peace, "_royalPeaceUntilByRealmId");
    private static bool Skip() => false;
    private static bool No(ref bool __result) { __result = false; return false; }
    private static bool ZeroFloat(ref float __result) { __result = 0; return false; }
    private static bool ZeroInt(ref int __result) { __result = 0; return false; }
    private static int _rulerRelation;
    private static bool Relation(ref int __result) { __result = _rulerRelation; return false; }
    private static bool _deliveredFromCustody;
    private static bool TransferTribunalFief(Hero __0, Settlement __1)
    {
        _deliveredFromCustody = (bool)Call(_titles, "ConsumeAllocationCustody",
            FeudalTitleBehavior.BuildBaronyTitleId(__1), Owners[__1].StringId, __0.Clan.StringId,
            ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.Default);
        Owners[__1] = __0.Clan;
        return false;
    }
    private static Kingdom _tenureEnemy;
    private static bool TestKingdomReference(string value, ref Kingdom __result)
    {
        __result = new[] { _realm, _tenureEnemy }.FirstOrDefault(realm => realm != null && realm.StringId == value);
        return false;
    }
    private static bool TestSettlementReference(string settlementId, ref Settlement __result)
    { __result = Owners.Keys.FirstOrDefault(s => s.StringId == settlementId); return false; }
    private static bool HeroHouse(Hero __instance, ref Clan __result)
    { __result = Heads.FirstOrDefault(entry => entry.Value == __instance).Key; return false; }
    private static bool Current(ref Campaign __result) { __result = _campaign; return false; }
    private static bool Player(ref Clan __result) { __result = _player; return false; }
    private static bool Head(Clan __instance, ref Hero __result) { Heads.TryGetValue(__instance, out __result); return false; }
    private static bool MainHero(ref Hero __result) { Heads.TryGetValue(_player, out __result); return false; }
    private static bool Realm(Clan __instance, ref Kingdom __result)
    { __result = RealmOverrides.TryGetValue(__instance, out Kingdom realm) ? realm : _realm; return false; }
    private static bool Ruler(ref Clan __result) { __result = _crown; return false; }
    private static bool AllClans(ref MBReadOnlyList<Clan> __result) { __result = new MBReadOnlyList<Clan>(Houses); return false; }
    private static bool AllRealms(ref MBReadOnlyList<Kingdom> __result) { __result = new MBReadOnlyList<Kingdom>(new[] { _realm }.Concat(WarEnemies).ToList()); return false; }
    private static bool AtWar(Kingdom __instance, IFaction __0, ref bool __result)
    { __result = __instance == _realm && __0 is Kingdom other && WarEnemies.Contains(other); return false; }
    private static bool Name(ref TextObject __result) { __result = new TextObject("Test realm"); return false; }
    private static bool Day(ref float __result) { __result = _day; return false; }
    private static bool Year(ref int __result) { __result = 24; return false; }
    private static bool Influence(ref float __result) { __result = _influence; return false; }
    private static bool TitleName(FeudalTitleRecord __0, ref string __result)
    { __result = __0?.TitleType == FeudalTitleType.Duchy ? "Test duchy" : "Test county"; return false; }
    private static bool CanShowVacancyNotice(ref bool __result) { __result = _canShowVacancyNotice; return false; }
    private static bool Defiance(ref float __5, ref float __6, ref bool __result)
    { __5 = __6 = 100; __result = false; return false; }
    private static bool Spend(ref bool __result) { _spends++; __result = _allowSpend; return false; }
    private static bool Refund() { _refunds++; return false; }
    private static bool Now(ref CampaignTime __result) { __result = CampaignTime.Zero; return false; }
    private static bool Roster(Kingdom __instance, ref MBReadOnlyList<Clan> __result)
    { __result = new MBReadOnlyList<Clan>(Houses.Where(c => c.Kingdom == __instance).ToList()); return false; }
    private static bool Decisions(ref MBReadOnlyList<KingdomDecision> __result)
    { __result = new MBReadOnlyList<KingdomDecision>(PendingVotes); return false; }
    private static bool RulingHead(ref Hero __result) { __result = Heads[_crown]; return false; }
    private static bool TruceYears(ref int __result) { __result = _truceYears; return false; }
    private static bool LookupMarriageClan(string clanId, ref Clan __result) { __result = Houses.FirstOrDefault(clan => clan.StringId == clanId); return false; }
    private static bool LookupMarriageHero(string heroId, ref Hero __result) { __result = Heads.Values.FirstOrDefault(hero => hero.StringId == heroId); return false; }
    private static bool NoLiveMarriages(ref MBReadOnlyList<Hero> __result) { __result = new MBReadOnlyList<Hero>(Array.Empty<Hero>()); return false; }
    private static bool UnsafeUltimatum(ref bool __result) { __result = _unsafeUltimatum; return false; }
    private static bool ShowUltimatum(Action onAccept, Action onRefuse)
    { _acceptUltimatum = onAccept; _refuseUltimatum = onRefuse; return false; }
    private static bool LaunchResistance(FactionObject __instance, object __0, ref bool __result)
    {
        _starts++; _launched = __instance; _playerWasInLaunch = __instance.Members.Contains(_player);
        _extraPlayerCall = __0 != null; __result = _allowStart; return false;
    }
    private static bool AcceptUltimatum(FactionObject __instance, ref UltimatumResolution __result)
    {
        _accepted++;
        var manager = _manager.GetBehavior<FactionManagerBehavior>();
        manager.RemoveFaction(__instance);
        __result = UltimatumResolution.DemandsAccepted;
        return false;
    }
    private static bool Yes(ref bool __result) { __result = true; return false; }
    private static bool Sovereign(ref FeudalTitleRecord __result) { __result = _sovereign; return false; }
    private static bool ResolveHolding(string id, ref Settlement __result)
    { __result = Owners.Keys.FirstOrDefault(s => s.StringId == id); return false; }
    private static bool FindAllocationHolding(string __0, ref Settlement __result) => ResolveHolding(__0, ref __result);
    private static bool AllocationRealm(Settlement __instance, ref IFaction __result)
    { __result = Owners.TryGetValue(__instance, out var owner) ? owner.Kingdom : null; return false; }
    private static bool Owner(Settlement __instance, ref Clan __result) { Owners.TryGetValue(__instance, out __result); return false; }
    private static bool Holds(Kingdom __instance, ref MBReadOnlyList<Settlement> __result)
    { __result = new MBReadOnlyList<Settlement>(Owners.Where(p => p.Value.Kingdom == __instance).Select(p => p.Key).ToList()); return false; }
    private static bool Strongholds(Kingdom kingdom, ref int __result)
    { __result = _forceTitleCollapse && kingdom == _realm && _claimant.Kingdom != _realm ? 0 : 1; return false; }
    private static bool TransferPossession(Clan source, Clan recipient, Settlement holding, ref bool __result)
    {
        _titleSettlementTransfers++;
        Owners[holding] = recipient;
        if (_barony?.CapitalSettlementId == holding.StringId) _barony.SetDeFactoHolder(recipient.StringId);
        __result = true; return false;
    }
    private static bool LiveShell(FactionObject faction, Kingdom preferredKingdom, ref Kingdom __result)
    { __result = preferredKingdom ?? (Kingdom)Call(faction, "GetTrackedRebelKingdomIncludingEliminated"); return false; }
    private static bool TransferHouse(Clan clan, Kingdom targetKingdom, ref bool __result)
    { RealmOverrides[clan] = targetKingdom; __result = true; return false; }
    private static bool CountTracker() { _civilTrackers++; return false; }
    private static bool CountTribunal() { _tribunals++; return false; }

    private static Clan House(string id)
    {
        var clan = Blank<Clan>(); clan.StringId = id;
        var hero = Blank<Hero>(); hero.StringId = id + "_head";
        Heads[clan] = hero; Houses.Add(clan); return clan;
    }
    private static void Reset(FeudalClaimStrength strength = FeudalClaimStrength.Strong, bool registerClaim = true)
    {
        Houses.Clear(); Heads.Clear(); WarEnemies.Clear(); PendingVotes.Clear(); _manager.Items.Clear(); _day = 20; _influence = 1000; _spends = 0; _rulerRelation = 0;
        _realm = Blank<Kingdom>(); _realm.StringId = "realm";
        _crown = House("crown"); _player = _claimant = House("claimant");
        _holder = House("holder"); _other = House("other");
        _titles = new FeudalTitleBehavior(); _feuds = new ClaimFeudBehavior(); _peace = new RealmPeaceEnforcementBehavior();
        _manager.Items.AddRange(new CampaignBehaviorBase[] { _titles, _feuds, _peace });
        var parent = new FeudalTitleRecord("parent", "Parent", FeudalTitleType.Duchy,
            _claimant.StringId, _claimant.StringId, "", "", _realm.StringId, 0, 0);
        _title = new FeudalTitleRecord("county", "County", FeudalTitleType.County,
            _holder.StringId, _holder.StringId, parent.TitleId, "", _realm.StringId, 0, 0);
        var registry = Field<Dictionary<string, FeudalTitleRecord>>(_titles, "_titlesById");
        registry.Add(parent.TitleId, parent); registry.Add(_title.TitleId, _title);
        Call(_titles, "RebuildRuntimeIndexes", true, true);
        if (registerClaim) _titles.RegisterClaim(_claimant, _title, strength, "fixture");
    }
    private static ClaimFeudRecord Record(Clan claimant = null, Clan holder = null, string titleId = null)
    {
        var record = new ClaimFeudRecord("feud_" + Records.Count, _realm.StringId,
            (claimant ?? _claimant).StringId, (holder ?? _holder).StringId, titleId ?? _title.TitleId,
            _titles.GetStrongestActiveClaim(_claimant, _title)?.Strength ?? FeudalClaimStrength.Strong,
            100, _day, "fixture", "fixture");
        record.SetState(ClaimFeudState.AwaitingPlayerResponse);
        Records.Add(record); return record;
    }
    private static void Rule(ClaimFeudRecord record, ClaimFeudJudgment judgment, ClaimFeudResponse response = ClaimFeudResponse.Accept)
        => Call(_feuds, "ApplyRulingOutcome", _titles, record, _realm, Heads[_crown], _claimant, _holder, _title,
            judgment, response, ClaimFeudResponse.Accept);
    private static TextObject Cooldown(Clan claimant = null, Clan holder = null, FeudalTitleRecord title = null)
        => (TextObject)Call(_feuds, "GetDisputeCooldownBlockReason", claimant ?? _claimant, holder ?? _holder, title ?? _title);
    private static bool ImmediateWar(out string reason)
        => _feuds.TryStartImmediateRevocationWar(_titles, _claimant, _holder, _title,
            FeudalClaimStrength.Strong, out _, out reason);
    private static TextObject Hint(FeudalRevocationPreview preview)
    {
        var vm = typeof(ClaimFeudBehavior).Assembly.GetType("BellumCivile.UI.VanillaTabs.Kingdoms.Hierarchy.HierarchyTitleNodeVM", true);
        return (TextObject)AccessTools.Method(vm, "BuildRevocationHint").Invoke(FormatterServices.GetUninitializedObject(vm), new object[] { preview });
    }

    internal static void Run(Action<bool, string> check, bool integration = false)
    {
        var h = new Harmony("bellum.tests.claim_feud_cooldowns");
        _manager = new Manager(); _campaign = Blank<Campaign>(); _campaign.AddCampaignBehaviorManager(_manager);
        void Patch(MethodBase method, string prefix)
        {
            if (method == null) throw new Exception("Missing cooldown fixture method: " + prefix);
            h.Patch(method, prefix: new HarmonyMethod(typeof(ClaimFeudCooldownTests), prefix));
        }
        void Getter(Type type, string property, string prefix) => Patch(AccessTools.PropertyGetter(type, property), prefix);
        var mod = typeof(ClaimFeudBehavior).Assembly;
        try
        {
            Getter(typeof(Campaign), "Current", nameof(Current));
            Getter(typeof(CampaignTime), "DaysInYear", nameof(Year));
            Getter(typeof(Clan), "PlayerClan", nameof(Player));
            Getter(typeof(Clan), "Leader", nameof(Head));
            Getter(typeof(Clan), "Kingdom", nameof(Realm));
            Getter(typeof(Clan), "All", nameof(AllClans));
            Getter(typeof(Clan), "Influence", nameof(Influence));
            foreach (string flag in new[] { "IsEliminated", "IsUnderMercenaryService", "IsMinorFaction" })
                Getter(typeof(Clan), flag, nameof(No));
            Getter(typeof(Hero), "IsDead", nameof(No));
            Getter(typeof(Kingdom), "IsEliminated", nameof(No));
            Getter(typeof(Kingdom), "RulingClan", nameof(Ruler));
            Getter(typeof(Kingdom), "All", nameof(AllRealms));
            Getter(typeof(Kingdom), "Name", nameof(Name));
            Patch(AccessTools.Method(typeof(Kingdom), "IsAtWarWith"), nameof(AtWar));
            foreach (var type in new[] { typeof(ClaimFeudBehavior), typeof(FeudalTitleBehavior), typeof(RealmPeaceEnforcementBehavior) })
                Getter(type, "CurrentDay", nameof(Day));
            Patch(AccessTools.Method(typeof(ClaimFeudBehavior), "ApplyRulingRelations"), nameof(Skip));
            Patch(AccessTools.Method(typeof(ClaimFeudBehavior), "WouldHolderDefyRevocation"), nameof(Defiance));
            Patch(AccessTools.Method(typeof(FeudalTitleBehavior), "QueueServiceReviewForTitleAndChildren"), nameof(Skip));
            Patch(AccessTools.Method(typeof(BellumIntegrationBehavior), "IsBarredId"), nameof(No));
            Patch(AccessTools.Method(mod.GetType("BellumCivile.BellumCivileLogger"), "Log"), nameof(Skip));
            Patch(AccessTools.Method(mod.GetType("BellumCivile.FeudalTitleDisplayHelper"), "FormatTitleName",
                new[] { typeof(FeudalTitleRecord), typeof(Clan) }), nameof(TitleName));
            Patch(AccessTools.Method(mod.GetType("BellumCivile.NpcInfluenceBudgetService"), "TrySpend"), nameof(Spend));
            if (integration)
            {
                RunPetitionApiCases(check, Patch);
                return;
            }
            RunUsurpationControlCases(check);
            RunCases(check);
            Getter(typeof(Kingdom), "UnresolvedDecisions", nameof(Decisions));
            Getter(typeof(Settlement), "MapFaction", nameof(AllocationRealm));
            Patch(AccessTools.Method(typeof(Settlement), "Find", new[] { typeof(string) }), nameof(FindAllocationHolding));
            Getter(typeof(TaleWorlds.Core.Game), "CheatMode", nameof(Yes));
            RunEndFeudCases(check);
            RunPendingWarCases(check);
            Patch(AccessTools.Method(mod.GetType("BellumCivile.ClanFiefDesireHelper"), "CalculateRebelliousFiefDesirePressure"), nameof(ZeroFloat));
            Patch(AccessTools.Method(mod.GetType("BellumCivile.ClanFiefDesireHelper"), "CalculateFiefDesirePressure"), nameof(ZeroFloat));
            Patch(AccessTools.Method(typeof(ClaimFeudBehavior), "CalculatePowerAdvantageScore"), nameof(ZeroFloat));
            Patch(AccessTools.Method(typeof(ClaimFeudBehavior), "CalculatePersonalityScore"), nameof(ZeroFloat));
            Patch(AccessTools.Method(typeof(Hero), "GetRelation", new[] { typeof(Hero) }), nameof(Relation));
            Patch(AccessTools.Method(mod.GetType("BellumCivile.MarriageAllianceHelper"), "HasMarriageAlliance"), nameof(No));
            Patch(AccessTools.Method(typeof(ClaimFeudBehavior), "AreCloseDynasticKin"), nameof(No));
            Patch(AccessTools.Method(mod.GetType("BellumCivile.NotificationHelper"), "ShowClaimFeudStarted"), nameof(Skip));
            Patch(AccessTools.Method(mod.GetType("BellumCivile.BellumCivileDebug"), "Trace"), nameof(Skip));
            Patch(AccessTools.Method(typeof(InformationManager), "ShowInquiry", new[] { typeof(InquiryData), typeof(bool), typeof(bool) }), nameof(CaptureInquiry));
            Patch(AccessTools.Method(mod.GetType("BellumCivile.BellumCivileNotifications"), "ShowPersonal", new[] { typeof(TextObject), typeof(Color) }), nameof(Skip));
            Patch(AccessTools.Method(typeof(FactionsWindowVM), "RefreshAvailableFactionTypes"), nameof(Skip));
            Patch(AccessTools.Method(typeof(FactionsWindowVM), "RefreshButtonStates"), nameof(Skip));
            Patch(AccessTools.Method(typeof(FactionsWindowVM), "RefreshFactionList"), nameof(Skip));
            Patch(AccessTools.Method(typeof(TaleWorlds.CampaignSystem.Actions.ChangeClanInfluenceAction), "Apply"), nameof(CapturePlayerInfluence));
            RunSelectionCases(check);
            Getter(typeof(CampaignTime), "Now", nameof(Now));
            Getter(typeof(Kingdom), "Leader", nameof(RulingHead));
            Getter(typeof(Kingdom), "Clans", nameof(Roster));
            Patch(AccessTools.Method(typeof(CrownAccessionBehavior), "IsHereditaryRealm"), nameof(No));
            Patch(AccessTools.Method(typeof(FactionObject), "ShouldDelayUltimatumForUnsafeLeaderLocation"), nameof(UnsafeUltimatum));
            Patch(AccessTools.Method(typeof(FactionObject), "StartOpenRebellion"), nameof(LaunchResistance));
            Patch(AccessTools.Method(typeof(FactionObject), "AcceptDemands"), nameof(AcceptUltimatum));
            Patch(AccessTools.Method(typeof(NotificationHelper), "ShowUltimatumToPlayer"), nameof(ShowUltimatum));
            Patch(AccessTools.Method(typeof(NotificationHelper), "ShowFeudalTitleRevocationDefied",
                new[] { typeof(Clan), typeof(Clan), typeof(FeudalTitleRecord), typeof(bool) }), nameof(Skip));
            Patch(AccessTools.Method(typeof(NotificationHelper), "ShowFeudalTitleRevoked"), nameof(Skip));
            Patch(AccessTools.Method(mod.GetType("BellumCivile.RebellionPowerHelper"), "CalculateClanPower"), nameof(ZeroFloat));
            Patch(AccessTools.Method(typeof(FeudalTitlePlayerActionService), "ApplyRevocationRelationPenalty"), nameof(Skip));
            Patch(AccessTools.Method(mod.GetType("BellumCivile.NpcInfluenceBudgetService"), "Refund"), nameof(Refund));
            RunRevocationResistanceCases(check);
            Patch(AccessTools.Method(typeof(FeudalTitleBehavior), "GetRealmSovereignTitle", new[] { typeof(Kingdom), typeof(FeudalHierarchyMode) }), nameof(Sovereign));
            Patch(AccessTools.Method(typeof(FeudalTitleBehavior), "GetKingdomPoliticalTitle"), nameof(Sovereign));
            Patch(AccessTools.Method(mod.GetType("BellumCivile.BellumKingdomVisibilityHelper"), "IsTemporaryBellumKingdom"), nameof(No));
            Patch(AccessTools.Method(typeof(FeudalTitleBehavior), "FindCrownClaimSettlement"), nameof(ResolveHolding));
            Patch(AccessTools.Method(typeof(FeudalTitleBehavior), "TransferChallengePossession"), nameof(TransferPossession));
            Getter(typeof(Settlement), "OwnerClan", nameof(Owner));
            Getter(typeof(Kingdom), "Settlements", nameof(Holds));
            var resolver = typeof(CivilWarResolutionBehavior);
            Patch(AccessTools.Method(resolver, "CountStrongholds"), nameof(Strongholds));
            Patch(AccessTools.Method(resolver, "ResolveTrackedRebelKingdom"), nameof(LiveShell));
            Patch(AccessTools.Method(resolver, "PrepareMercenarySettlement"), nameof(Yes));
            Patch(AccessTools.Method(resolver, "TransferCivilWarClan"), nameof(TransferHouse));
            Patch(AccessTools.Method(resolver, "DrainAndDestroyRebelKingdom"), nameof(Yes));
            foreach (string method in new[] { "CaptureCurrentCivilWarFiefSnapshot", "ApplyCivilWarPeaceIfNeeded", "ApplyCivilWarVictoryInfluenceRewards", "PacifyIdeologies" })
                Patch(AccessTools.Method(resolver, method), nameof(Skip));
            Patch(AccessTools.Method(resolver, "CompleteCivilWarTracker"), nameof(CountTracker));
            Patch(AccessTools.Method(resolver, "QueuePlayerTribunal"), nameof(CountTribunal));
            Patch(AccessTools.Method(resolver, "ApplyPostWarConsequences"), nameof(CountTribunal));
            RunCrownTitleClaimCases(check);
            var marriageType = typeof(MarriageAllianceBehavior);
            Getter(mod.GetType("BellumCivile.BellumCivileOptions", true), "MarriageTruceYears", nameof(TruceYears));
            Getter(typeof(Hero), "AllAliveHeroes", nameof(NoLiveMarriages));
            Getter(typeof(Hero), "IsAlive", nameof(Yes));
            Patch(AccessTools.Method(marriageType, "CanResolveCampaignObjects"), nameof(Yes));
            Patch(AccessTools.Method(marriageType, "FindClan"), nameof(LookupMarriageClan));
            Patch(AccessTools.Method(marriageType, "FindHero"), nameof(LookupMarriageHero));
            RunMarriageTruceCases(check);
            Patch(AccessTools.Method(typeof(FeudalTitleBehavior), "ReconcileAllDeFactoParents"), nameof(ZeroInt));
            Patch(AccessTools.Method(typeof(FeudalTitleBehavior), "ResolveKingdomReference"), nameof(TestKingdomReference));
            Patch(AccessTools.Method(typeof(FeudalTitleBehavior), "ResolveSettlement"), nameof(TestSettlementReference));
            Getter(typeof(Hero), "Clan", nameof(HeroHouse));
            Getter(typeof(Hero), "Name", nameof(Name));
            Getter(typeof(Clan), "Name", nameof(Name));
            Patch(AccessTools.Method(mod.GetType("BellumCivile.RelationMemoryService"), "ApplyChange"), nameof(Skip));
            Patch(AccessTools.Method(mod.GetType("BellumCivile.BellumCivileNotifications"), "Show",
                new[] { typeof(TextObject), typeof(Color), typeof(Kingdom), typeof(Kingdom), typeof(Clan), typeof(Clan), typeof(bool), typeof(bool) }), nameof(Skip));
            Patch(AccessTools.Method(typeof(FeudalTitleBehavior), "CanShowTitleVacancyNotice"), nameof(CanShowVacancyNotice));
            RunUpperTitleTenureCases(check);
            Getter(typeof(Clan), "IsClanTypeMercenary", nameof(No));
            Getter(typeof(Clan), "IsBanditFaction", nameof(No));
            Patch(AccessTools.Method(typeof(GiveGoldAction), "ApplyBetweenCharacters"), nameof(Skip));
            Patch(AccessTools.Method(mod.GetType("BellumCivile.NpcInfluenceBudgetService"), "CanAfford"), nameof(Yes));
            Patch(AccessTools.Method(typeof(NotificationHelper), "ShowFeudalTitleUsurped"), nameof(Skip));
            RunVacantTitleAssumptionCases(check);
            h.Unpatch(AccessTools.Method(typeof(FeudalTitleBehavior), "GetRealmSovereignTitle",
                new[] { typeof(Kingdom), typeof(FeudalHierarchyMode) }), HarmonyPatchType.Prefix, h.Id);
            RunImperialTitleTenureCases(check);

            Patch(AccessTools.Method(mod.GetType("BellumCivile.Behaviors.PlayerEscalationInquiry", true), "CanShow"), nameof(CanShowEscalation));
            Patch(AccessTools.Method(typeof(ClaimFeudBehavior), "ResolvePetition"), nameof(CapturePetition));
            Patch(AccessTools.Method(typeof(FactionObject), "TriggerUltimatum", Type.EmptyTypes), nameof(CaptureUltimatum));
            Patch(AccessTools.Method(typeof(FactionObject), "ResolveUltimatum"), nameof(CaptureAutomaticUltimatum));
            Patch(AccessTools.Method(typeof(FactionObject), "CanTriggerUltimatum"), nameof(Yes));
            Patch(AccessTools.Method(typeof(FactionObject), "CalculatePowerProjection"), nameof(StablePower));
            Patch(AccessTools.Method(mod.GetType("BellumCivile.RebellionPowerHelper"), "CalculateRebellionPowerThreshold"), nameof(ZeroFloat));
            Getter(typeof(Hero), "MainHero", nameof(MainHero));
            var relations = AccessTools.Method(mod.GetType("BellumCivile.RelationMemoryService"), "ApplyChange");
            h.Unpatch(relations, HarmonyPatchType.Prefix, h.Id);
            Patch(relations, nameof(CaptureAbandonRelation));
            RunPlayerEscalationCases(check);
        }
        finally { h.UnpatchAll(h.Id); _campaign = null; _allowSpend = false; RealmOverrides.Clear(); Owners.Clear(); }
    }

    private static void RunPlayerEscalationCases(Action<bool, string> check)
    {
        Assembly.Load("TaleWorlds.MountAndBlade.GauntletUI");
        var patch = typeof(FactionObject).Assembly.GetType("BellumCivile.Patches.RestitutionInquiryExitPatch", true);
        AccessTools.Method(patch, "Initialize").Invoke(null, null);
        check((bool)AccessTools.Property(patch, "IsAvailable").GetValue(null), "The compact popup supports explicit choices on the installed game build");
        bool CanExit(InquiryData inquiry) =>
            (bool)AccessTools.Method(patch, "CanExit").Invoke(null, new object[] { null, inquiry });
        void TickFeuds() => Call(_feuds, "TickActiveFeudPressure", _titles);
        ClaimFeudRecord FullFeud()
        {
            var pending = Record();
            pending.SetState(ClaimFeudState.Agitating);
            return pending;
        }

        Reset();
        _inquiry = null;
        _escalationPetitions = 0;
        FullFeud();
        var store = new Store();
        _feuds.SyncData(store);
        var loaded = new ClaimFeudBehavior();
        store.IsLoading = true;
        loaded.SyncData(store);
        _manager.Items.Remove(_feuds);
        _manager.Items.Add(loaded);
        _feuds = loaded;
        var feud = Records.Single();
        var foreign = Blank<Kingdom>();
        foreign.StringId = "foreign";
        WarEnemies.Add(foreign);
        TickFeuds();
        var prompt = _inquiry;
        check(prompt != null && feud.State == ClaimFeudState.Agitating && _escalationPetitions == 0,
            $"A saved full-pressure feud reopens without petitioning (state={feud.State}, reason={feud.DebugReason})");
        check(prompt.AffirmativeText == "Petition the ruler" && prompt.NegativeText == "Set the feud aside" && !CanExit(prompt),
            "The feud uses a compact choice that cannot be abandoned with Escape");
        check(prompt.Text.Contains("at war abroad"), "The petition remains available and explains the foreign-war restriction");
        TickFeuds();
        check(ReferenceEquals(_inquiry, prompt), "An open feud choice is not duplicated on a later tick");
        prompt.AffirmativeAction();
        prompt.AffirmativeAction();
        check(feud.State == ClaimFeudState.PetitionReady && _escalationPetitions == 1,
            "The player explicitly hands the feud to the existing court petition path once");

        Reset();
        _inquiry = null;
        feud = FullFeud();
        TickFeuds();
        _inquiry.NegativeAction();
        check(feud.State == ClaimFeudState.Cooldown && feud.CooldownUntilDay > _day
            && _titles.GetStrongestActiveClaim(_claimant, _title) != null,
            "Backing down starts the existing feud cooldown without surrendering the title claim");
        Reset();
        _inquiry = null;
        feud = FullFeud();
        TickFeuds();
        _title.SetActive(false);
        _inquiry.AffirmativeAction();
        check(feud.State == ClaimFeudState.Agitating && _escalationPetitions == 1,
            "A stale feud choice cannot petition for a title that is no longer valid");
        Reset();
        feud = FullFeud();
        _player = _other;
        _inquiry = null;
        TickFeuds();
        check(_inquiry == null && feud.State == ClaimFeudState.PetitionReady && _escalationPetitions == 1,
            "An NPC claimant automatically queues a full-pressure feud for the next tick");
        TickFeuds();
        check(_escalationPetitions == 2, "The queued NPC petition proceeds without player input");

        Reset();
        _inquiry = null;
        _escalationUltimatums = _automaticUltimatums = _abandonRelation = 0;
        var factions = new FactionManagerBehavior();
        _manager.Items.Add(factions);
        FactionObject Rebel(Clan leader, float discontent)
        {
            var faction = new FactionObject("Test plot", _realm, leader, FactionType.Independence);
            AccessTools.Field(typeof(FactionObject), "_discontent").SetValue(faction, discontent);
            factions.RegisterNewFaction(faction);
            return faction;
        }
        var plot = Rebel(_player, 99f);
        plot.Members.Add(_holder);
        plot.DailyTick();
        prompt = _inquiry;
        check(prompt?.AffirmativeText == "Issue the ultimatum" && prompt.NegativeText == "Abandon the plot"
            && !CanExit(prompt) && _automaticUltimatums == 0 && plot.Discontent == 100f,
            "A player-led faction crossing 100% pauses for an explicit compact choice rather than issuing demands");
        plot.DailyTick();
        check(ReferenceEquals(_inquiry, prompt), "The same open ultimatum choice is not duplicated");
        prompt.NegativeAction();
        prompt.NegativeAction();
        check(factions.GetRebelFaction(_player) == null && _abandonRelation == -10 && _escalationUltimatums == 0,
            "Abandoning the plot uses the regular disband penalty once without issuing an ultimatum");

        _inquiry = null;
        plot = Rebel(_player, 100f);
        plot.DailyTick();
        _inquiry.AffirmativeAction();
        check(_escalationUltimatums == 1, "Issuing the ultimatum uses the existing command");
        factions.RemoveFaction(plot);
        _inquiry = null;
        plot = Rebel(_other, 99f);
        plot.Members.Add(_player);
        plot.DailyTick();
        check(_inquiry == null && _automaticUltimatums == 1,
            "An NPC-led faction with the player as a member still escalates automatically");
    }

    private static void RunVacantTitleAssumptionCases(Action<bool, string> check)
    {
        void Setup(int count, int controlled)
        {
            Reset();
            _sovereign = null;
            _allowSpend = true;
            foreach (Hero leader in Heads.Values) AccessTools.Field(typeof(Hero), "_gold").SetValue(leader, 1_000_000);
            _title.SetDeJureHolder(string.Empty);
            _title.SetDeFactoHolder(string.Empty);
            Field<Dictionary<string, FeudalTitleRecord>>(_titles, "_titlesById").Remove(_title.ParentTitleId);
            var registry = Field<Dictionary<string, FeudalTitleRecord>>(_titles, "_titlesById");
            for (int i = 0; i < count; i++)
            {
                var owner = i < controlled ? _other : _holder;
                var child = new FeudalTitleRecord("barony_" + i, "Seat " + i, FeudalTitleType.Barony,
                    owner.StringId, owner.StringId, _title.TitleId, "", _realm.StringId, 0, 0);
                registry.Add(child.TitleId, child);
            }
            Call(_titles, "RebuildRuntimeIndexes", true, false);
            _titles.RegisterClaim(_holder, _title, FeudalClaimStrength.Strong, "former_holder");
        }
        FeudalTitleUsurpationAssessment Assess() => FeudalTitleUsurpationAssessmentService.Evaluate(_titles, _other, _title, false);

        Setup(4, 2);
        check(Assess().IsVacantControlAssumption && !Assess().CanUsurp && Assess().RequiredTitles == 3,
            "Claimless assumption cannot break a tie of two out of four subordinate titles");
        Setup(5, 3);
        var assumption = Assess();
        check(assumption.CanUsurp && assumption.IsVacantControlAssumption && !assumption.HasClaim
            && assumption.ControlledTitles == 3 && assumption.RequiredTitles == 3,
            "Three out of five branches qualifies for claimless control under the shared strict majority");
        _title.SetDeJureHolder(_holder.StringId);
        check(!Assess().CanUsurp, "A legal holder alone prevents claimless assumption");
        _title.SetDeJureHolder(string.Empty);
        _title.SetDeFactoHolder(_holder.StringId);
        check(!Assess().CanUsurp, "An actual holder alone also prevents claimless assumption");
        _title.SetDeFactoHolder(string.Empty);
        _sovereign = _title;
        check(!Assess().CanUsurp, "Vacancy cannot bypass a sovereign title's protection");
        _sovereign = _titles.GetTitle("barony_0");
        check(!Assess().CanUsurp && Assess().RestrictionReason?.ToString().Contains("outrank") == true,
            "Assumption cannot give a vassal a title at or above the rank of the Crown");
        _sovereign = null;
        var historicCrowns = Field<Dictionary<string, string>>(_titles, "_historicalRealmSovereignTitleByKingdomId");
        historicCrowns["historic_realm"] = _title.TitleId;
        check(!Assess().CanUsurp, "A historical sovereign title cannot be occupied through the vacancy shortcut");
        historicCrowns.Clear();

        _player = _other;
        var preview = FeudalTitlePlayerActionService.GetUsurpationPreview(_player, _title);
        check(preview.CanUsurp && preview.IsVacantControlAssumption && preview.SovereignElevation == null,
            "The player preview offers de facto control without a sovereign elevation prompt");
        var vmType = typeof(ClaimFeudBehavior).Assembly.GetType("BellumCivile.UI.VanillaTabs.Kingdoms.Hierarchy.HierarchyTitleNodeVM", true);
        var vm = FormatterServices.GetUninitializedObject(vmType);
        AccessTools.Field(vmType, "<Title>k__BackingField").SetValue(vm, _title);
        var hint = ((TextObject)Call(vm, "BuildUsurpHint", preview)).ToString();
        check((string)AccessTools.Property(vmType, "UsurpText").GetValue(vm) == "Usurp"
            && hint.Contains("vacant") && hint.Contains("de facto") && hint.Contains("claim is still needed")
            && hint.Contains("3/5") && hint.Contains("Majority required: 3"),
            "The same Usurp button explains vacant tenure and the exact majority in its tooltip");
        check(FeudalTitlePlayerActionService.TryExecuteUsurpation(_player, _title, out _)
            && _title.DeFactoHolderClanId == _player.StringId && string.IsNullOrEmpty(_title.DeJureHolderClanId)
            && _titles.GetStrongestActiveClaim(_holder, _title)?.Strength == FeudalClaimStrength.Strong,
            "Player assumption changes possession alone and preserves the former holder's claim");
        check(!Assess().CanUsurp, "A de facto holder still needs a claim to establish legal ownership");
        _titles.RegisterClaim(_player, _title, FeudalClaimStrength.Weak, "fixture");
        var recognition = Assess();
        check(recognition.CanUsurp && recognition.IsLegalRecognition
            && recognition.GoldCost + assumption.GoldCost == _titles.GetTitleFormationGoldCost(_title.TitleType)
            && recognition.InfluenceCost + assumption.InfluenceCost == _titles.GetTitleFormationInfluenceCost(_title.TitleType),
            "Recognition checks the same independent majority and the two stages split the normal cost");
        check(FeudalTitlePlayerActionService.TryExecuteUsurpation(_player, _title, out _)
            && _title.DeFactoHolderClanId == _player.StringId && _title.DeJureHolderClanId == _player.StringId,
            "Pressing the new claim completes tenure without transferring possession again");

        Setup(5, 3);
        _player = _other;
        _titles.RegisterClaim(_player, _title, FeudalClaimStrength.Weak, "fixture");
        var expected = new object[] { _player, _title, FeudalSovereignElevationChoice.NotApplicable, true, null };
        int spends = _spends;
        check(!(bool)AccessTools.Method(typeof(FeudalTitlePlayerActionService), "TryExecuteUsurpationWithExpectedTenure").Invoke(null, expected)
            && _spends == spends && string.IsNullOrEmpty(_title.DeFactoHolderClanId),
            "A confirmation for claimless control cannot silently commit or charge for a changed action");
        check(FeudalTitlePlayerActionService.TryExecuteUsurpation(_player, _title, out _)
            && _title.DeJureHolderClanId == _player.StringId, "A valid claim to a vacant title still grants full tenure in one step");

        Setup(5, 3);
        var npc = new FeudalTitleUsurpationBehavior();
        check(npc.TryRunAutonomousUsurpationEvaluationForClan(_titles, _other, out string report)
            && report.Contains("assumed de facto") && _title.DeFactoHolderClanId == _other.StringId
            && string.IsNullOrEmpty(_title.DeJureHolderClanId),
            "The NPC political scheduler discovers the claimless vacancy above its holdings and assumes control");

        Setup(3, 0);
        var registry = Field<Dictionary<string, FeudalTitleRecord>>(_titles, "_titlesById");
        var unrelated = new FeudalTitleRecord("unrelated_liege", "Liege", FeudalTitleType.Duchy,
            _other.StringId, _other.StringId, "", "", _realm.StringId, 0, 0);
        var vassalSeat = new FeudalTitleRecord("vassal_seat", "Vassal seat", FeudalTitleType.Barony,
            _holder.StringId, _holder.StringId, unrelated.TitleId, "", _realm.StringId, 0, 0);
        registry.Add(unrelated.TitleId, unrelated);
        registry.Add(vassalSeat.TitleId, vassalSeat);
        Call(_titles, "RebuildRuntimeIndexes", true, false);
        check(Assess().CanUsurp && npc.TryRunAutonomousUsurpationEvaluationForClan(_titles, _other, out _)
            && _title.DeFactoHolderClanId == _other.StringId && string.IsNullOrEmpty(_title.DeJureHolderClanId),
            "NPC discovery counts independently tied vassal holdings even outside the line of actual descent");
    }

    private static void RunUpperTitleTenureCases(Action<bool, string> check)
    {
        FeudalTitleRecord duchy = null, first = null, second = null;
        void SetupTenure()
        {
            Owners.Clear();
            Reset();
            _sovereign = null;
            _tenureEnemy = Blank<Kingdom>(); _tenureEnemy.StringId = "enemy";
            var registry = Field<Dictionary<string, FeudalTitleRecord>>(_titles, "_titlesById");
            duchy = registry[_title.ParentTitleId];
            first = new FeudalTitleRecord("first_barony", "First", FeudalTitleType.Barony,
                _holder.StringId, _holder.StringId, _title.TitleId, "", _realm.StringId, 0, 0);
            second = new FeudalTitleRecord("second_barony", "Second", FeudalTitleType.Barony,
                _other.StringId, _other.StringId, _title.TitleId, "", _realm.StringId, 0, 0);
            registry.Add(first.TitleId, first);
            registry.Add(second.TitleId, second);
            Call(_titles, "RebuildRuntimeIndexes", true, false);
        }
        void StartLoss(FeudalTitleRecord child, Clan next, Kingdom warFrom = null, Kingdom warTo = null)
        {
            Call(_titles, "RecordUpperTitleFootingLoss", child, child.DeFactoHolderClanId, warFrom, warTo);
            child.SetDeFactoHolder(next.StringId);
            Call(_titles, "RebuildRuntimeIndexes", true, false);
        }
        void ProcessLosses() => Call(_titles, "ProcessUpperTitleFootingLosses");
        bool Punish(params Clan[] verifiedWinners) => (bool)Call(new CivilWarResolutionBehavior(),
            "ApplyPostWarPunishment", _realm, Heads[_crown], _holder, new List<Clan> { _other, _claimant }, 0,
            new HashSet<string>(verifiedWinners.Select(clan => clan.StringId)));

        SetupTenure();
        duchy.SetDeJureHolder(_holder.StringId); duchy.SetDeFactoHolder(_holder.StringId);
        Call(_titles, "RebuildRuntimeIndexes", true, false);
        check(Call(_titles, "FindTribunalUpperTitle", _realm, _holder) == duchy,
            "A tribunal chooses the duchy before the defeated house's county");
        var confiscate = new object[] { _realm, _holder, null };
        check((bool)Call(_titles, "TryConfiscateTribunalUpperTitle", confiscate) && confiscate[2] == duchy
            && duchy.DeJureHolderClanId == _crown.StringId && duchy.DeFactoHolderClanId == _crown.StringId
            && _title.DeFactoHolderClanId == _holder.StringId && first.DeFactoHolderClanId == _holder.StringId
            && _titles.GetStrongestActiveClaim(_holder, duchy)?.Strength == FeudalClaimStrength.Strong,
            "Confiscation transfers one title, leaves the holdings untouched, and preserves a strong claim");
        check(!(bool)Call(_titles, "CanReceiveTribunalUpperTitle", _other, _title)
            && !(bool)Call(_titles, "CanReceiveTribunalUpperTitle", _claimant, _title),
            "An automatic reward needs both a claim to the exact title and a child holding");
        _titles.RegisterClaim(_other, _title, FeudalClaimStrength.Weak, "fixture");
        check((bool)Call(_titles, "CanReceiveTribunalUpperTitle", _other, _title),
            "A valid claimant with their own child holding can receive the confiscated title");
        _title.SetDeFactoHolder(_crown.StringId);
        Call(_titles, "RebuildRuntimeIndexes", true, false);
        StartLoss(_title, _other);
        ProcessLosses();
        check(duchy.DeFactoHolderClanId == _crown.StringId, "Royal tribunal custody does not immediately become vacant");

        SetupTenure();
        _titles.RegisterClaim(_other, _title, FeudalClaimStrength.Weak, "fixture");
        check(Punish(_other, _claimant) && _title.DeFactoHolderClanId == _other.StringId
            && _titles.GetStrongestActiveClaim(_holder, _title)?.Strength == FeudalClaimStrength.Strong,
            "An NPC ruler grants the confiscated county only to a qualifying winning house");
        SetupTenure();
        _titles.RegisterClaim(_other, _title, FeudalClaimStrength.Weak, "fixture");
        check(Punish(_claimant) && _title.DeFactoHolderClanId == _crown.StringId,
            "An eligible child holder without a winning-side receipt does not receive the confiscated county");
        SetupTenure();
        _player = _crown;
        _titles.RegisterClaim(_other, _title, FeudalClaimStrength.Weak, "fixture");
        check(Punish(_other) && _title.DeFactoHolderClanId == _player.StringId,
            "A player ruler keeps the confiscated county even when a winning claimant could take it");

        CourtAgendaBehavior RoyalCounty(int relation, bool playerVassal)
        {
            SetupTenure();
            _rulerRelation = relation;
            if (playerVassal) _player = _other;
            duchy.SetDeJureHolder(_holder.StringId); duchy.SetDeFactoHolder(_holder.StringId);
            _title.SetDeJureHolder(_crown.StringId); _title.SetDeFactoHolder(_crown.StringId);
            first.SetDeJureHolder(_other.StringId); first.SetDeFactoHolder(_other.StringId);
            Call(_titles, "RebuildRuntimeIndexes", true, false);
            var court = new CourtAgendaBehavior();
            _manager.AddBehavior(court);
            _inquiry = null;
            return court;
        }
        List<CourtTitleGrantRecord> Offers(CourtAgendaBehavior office) =>
            Field<List<CourtTitleGrantRecord>>(office, "_tribunalOffers");

        var source = typeof(CourtAgendaBehavior).Assembly.GetType("BellumCivile.CourtTitleGrantObjectiveSource");
        foreach (bool viaCourt in new[] { true, false })
        foreach (bool vacant in new[] { true, false })
        {
            RoyalCounty(80, viaCourt);
            var target = viaCourt ? _title : duchy;
            if (!viaCourt)
            {
                _player = _crown;
                _title.SetDeJureHolder(_other.StringId);
                _title.SetDeFactoHolder(_other.StringId);
            }
            string legal = vacant ? string.Empty : _holder.StringId;
            target.SetDeJureHolder(legal);
            target.SetDeFactoHolder(_crown.StringId);
            Call(_titles, "RebuildRuntimeIndexes", true, false);
            var rival = _titles.GetStrongestActiveClaim(_claimant, target)
                ?? _titles.RegisterClaim(_claimant, target, FeudalClaimStrength.Strong, "fixture");
            var claim = viaCourt
                ? _titles.RegisterClaim(_other, target, FeudalClaimStrength.Weak, "fabricated_claim", carrierHero: _other.Leader)
                : _titles.RegisterClaim(_other, target, FeudalClaimStrength.Strong, "former_holder");
            bool granted;
            if (viaCourt)
            {
                var plan = (CourtTitleGrantRecord)AccessTools.Method(source, "Snapshot")
                    .Invoke(null, new object[] { _realm, target, _other });
                plan.Paid = plan.TransferAttempted = true;
                granted = (bool)Call(_titles, "CompleteCourtTitleGrant", plan, null);
            }
            else granted = _titles.TryGrantTitleByRuler(_crown, _other, target, false, out _, out _);

            check(granted && target.DeFactoHolderClanId == _other.StringId && target.DeJureHolderClanId == legal
                && claim != null && _titles.GetStrongestActiveClaim(_other, target) == claim
                && rival != null && _titles.GetStrongestActiveClaim(_claimant, target) == rival,
                $"Possession-only {target.TitleType} grant preserves the recipient's and rival's claims (vacant: {vacant})");
            var assessment = FeudalTitleUsurpationAssessmentService.Evaluate(_titles, _other, target, false);
            check(assessment.CanUsurp && assessment.IsLegalRecognition == vacant,
                $"The {target.TitleType} recipient may still seek {(vacant ? "recognition" : "usurpation")}");
        }

        foreach (bool includePossession in new[] { true, false })
        {
            RoyalCounty(80, false);
            if (!includePossession) _title.SetDeFactoHolder(_holder.StringId);
            var claim = _titles.RegisterClaim(_other, _title, FeudalClaimStrength.Strong, "fixture");
            check(claim != null && _titles.TryGrantTitleByRuler(_crown, _other, _title, false, out _, out _)
                && _title.DeJureHolderClanId == _other.StringId
                && _title.DeFactoHolderClanId == (includePossession ? _other : _holder).StringId
                && _titles.GetStrongestActiveClaim(_other, _title) == null,
                $"Legal ownership settles the recipient's claim (possession granted: {includePossession})");
        }

        RoyalCounty(29, false);
        check(Punish(_other) && duchy.DeFactoHolderClanId == _crown.StringId && _title.DeFactoHolderClanId == _crown.StringId,
            "Controlling both baronies is insufficient for claimless recognition below +30");
        RoyalCounty(30, false);
        _sovereign = new FeudalTitleRecord("crown_title", "Realm", FeudalTitleType.Kingdom,
            _crown.StringId, _crown.StringId, "", "", _realm.StringId, 0, 0);
        bool CrownEligible(bool byPossession) => (bool)AccessTools.Method(source, "Eligible")
            .Invoke(null, new object[] { _realm, _title, _other, byPossession });
        check(CrownEligible(true) && !CrownEligible(false),
            "The Crown may recognize both baronies without making the house eligible to petition without a claim");
        _rulerRelation = 29;
        check(!CrownEligible(true), "A pending Crown recognition rechecks the relationship floor");
        _rulerRelation = 30;
        check(Punish(_other) && duchy.DeFactoHolderClanId == _crown.StringId && duchy.DeJureHolderClanId == _crown.StringId
            && _title.DeFactoHolderClanId == _other.StringId && _title.DeJureHolderClanId == _other.StringId
            && _titles.GetStrongestActiveClaim(_holder, duchy)?.Strength == FeudalClaimStrength.Strong,
            "Jarjara stays with the Crown while the loyal holder of Quyaz and Tubilis receives Jabal Tamar instead");
        RoyalCounty(80, false);
        first.SetDeFactoHolder(_holder.StringId);
        Call(_titles, "RebuildRuntimeIndexes", true, false);
        check(Punish(_other) && _title.DeFactoHolderClanId == _crown.StringId,
            "Legal rights without actual control cannot justify a claimless grant");
        RoyalCounty(80, false);
        _title.SetDeJureHolder(_claimant.StringId);
        Call(_titles, "RebuildRuntimeIndexes", true, false);
        check(Punish(_other) && _title.DeFactoHolderClanId == _crown.StringId && _title.DeJureHolderClanId == _claimant.StringId,
            "The Crown cannot substitute a county whose legal rights belong to another house");

        var office = RoyalCounty(30, true);
        check(Punish(_other) && Offers(office).Single().ByPossession && _title.DeFactoHolderClanId == _crown.StringId
            && _inquiry == null, "The player is offered a postwar county without immediate transfer or a popup inside the sentence");
        var loaded = new CourtAgendaBehavior();
        Offers(loaded).AddRange(Offers(office));
        check((bool)Call(loaded, "ProcessTribunalRewardInquiry") && _inquiry.Text.Contains("Test county")
            && _inquiry.Text.Contains("rebellion") && _inquiry.Text.Contains("Relations: -10"),
            "A pending offer can resume from its saved record with a named reward and refusal consequence");
        _inquiry.AffirmativeAction(); _inquiry.NegativeAction();
        check(_title.DeFactoHolderClanId == _player.StringId && duchy.DeFactoHolderClanId == _crown.StringId
            && _spends == 0 && Offers(loaded).Count == 0, "Acceptance gives only the county and does not charge for a court motion");
        office = RoyalCounty(30, true);
        check(Punish(_other) && (bool)Call(office, "ProcessTribunalRewardInquiry"), "A second fixture offers the county to the player");
        _inquiry.NegativeAction(); _inquiry.AffirmativeAction();
        check(_title.DeFactoHolderClanId == _crown.StringId && Offers(office).Count == 0 && _spends == 0,
            "A declined honor stays with the Crown even on a repeated answer");
        office = RoyalCounty(30, true);
        check(Punish(_other) && (bool)Call(office, "ProcessTribunalRewardInquiry"), "A third fixture offers the county to the player");
        _rulerRelation = 29;
        _inquiry.AffirmativeAction();
        check(_title.DeFactoHolderClanId == _crown.StringId && Offers(office).Count == 0,
            "A stale offer cannot bypass the relationship requirement");
        SetupTenure();
        _player = _other;
        office = new CourtAgendaBehavior();
        _manager.AddBehavior(office);
        _titles.RegisterClaim(_other, _title, FeudalClaimStrength.Weak, "fixture");
        check(Punish(_other) && Offers(office).Single().TribunalSourceTitleId == _title.TitleId
            && _title.DeFactoHolderClanId == _crown.StringId && (bool)Call(office, "ProcessTribunalRewardInquiry"),
            "A claimed confiscated title itself still needs player consent");
        _inquiry.AffirmativeAction();
        check(_title.DeFactoHolderClanId == _player.StringId, "The Crown can deliver the exact confiscated title after acceptance");

        var custody = new Harmony("bellum.test.tribunal_fief_delivery");
        try
        {
            custody.Patch(AccessTools.Method(typeof(ChangeOwnerOfSettlementAction), "ApplyByDefault"),
                prefix: new HarmonyMethod(typeof(ClaimFeudCooldownTests), nameof(TransferTribunalFief)));
            custody.Patch(AccessTools.PropertyGetter(typeof(Settlement), "Name"),
                prefix: new HarmonyMethod(typeof(ClaimFeudCooldownTests), nameof(Name)));
            var fief = Blank<Settlement>(); fief.StringId = "reward_castle";
            AccessTools.Field(typeof(Settlement), "Town").SetValue(fief, Blank<Town>());
            Owners.Add(fief, _crown);
            var key = FeudalTitleBehavior.BuildBaronyTitleId(fief);
            var barony = new FeudalTitleRecord(key, "Reward Castle", FeudalTitleType.Barony,
                _crown.StringId, _crown.StringId, "", fief.StringId, _realm.StringId, 0, 0);
            Field<Dictionary<string, FeudalTitleRecord>>(_titles, "_titlesById").Add(key, barony);
            Call(_titles, "RebuildRuntimeIndexes", true, false);
            Call(office, "OfferTribunalFief", _realm, fief, _player);
            check((bool)Call(office, "ProcessTribunalRewardInquiry") && _inquiry.Text.Contains("fief of")
                && Owners[fief] == _crown, "An offered castle remains with the Crown pending player consent");
            _inquiry.NegativeAction();
            check(Owners[fief] == _crown && Offers(office).Count == 0, "Refusing the castle leaves the Crown in possession");
            Call(office, "OfferTribunalFief", _realm, fief, _player);
            check((bool)Call(office, "ProcessTribunalRewardInquiry"), "A fresh castle offer reaches the player");
            _deliveredFromCustody = false;
            _inquiry.AffirmativeAction();
            check(Owners[fief] == _player && _deliveredFromCustody && !(bool)Call(_titles, "IsHeldForAllocation", fief, _crown),
                "Accepted castle transfers from custody without manufacturing a Crown claim or leaving an allocation marker");
        }
        finally { custody.UnpatchAll(custody.Id); }
        _inquiry = null;

        SetupTenure();
        _sovereign = _title;
        check(Call(_titles, "FindTribunalUpperTitle", _realm, _holder) == null, "Sovereign titles are never tribunal spoils");
        _sovereign = null;

        SetupTenure();
        second.SetDeFactoHolder(_holder.StringId);
        Call(_titles, "RebuildRuntimeIndexes", true, false);
        StartLoss(first, _claimant);
        ProcessLosses();
        check(_title.DeFactoHolderClanId == _holder.StringId, "A second independent holding preserves the county");
        WarEnemies.Add(_tenureEnemy);
        StartLoss(second, _claimant, _realm, _tenureEnemy);
        ProcessLosses();
        check(_title.DeFactoHolderClanId == _holder.StringId, "Occupation cannot vacate a county while the war is active");
        var store = new Store();
        _titles.SyncData(store);
        store.IsLoading = true;
        _titles.SyncData(store);
        ProcessLosses();
        check(_title.DeFactoHolderClanId == _holder.StringId, "An unresolved occupation survives a save/load");

        // Keep the realm resolvable, but report peace.
        WarEnemies.Clear();
        ProcessLosses();
        check(_title.IsActive && string.IsNullOrEmpty(_title.DeJureHolderClanId) && string.IsNullOrEmpty(_title.DeFactoHolderClanId)
            && _title.ParentTitleId == duchy.TitleId && first.ParentTitleId == _title.TitleId
            && _titles.GetStrongestActiveClaim(_holder, _title)?.Strength == FeudalClaimStrength.Strong,
            "Permanent loss of the last holding vacates both rights, preserves the tree, and leaves a strong claim");
        check(FeudalTitleUsurpationAssessmentService.Evaluate(_titles, _claimant, _title, checkResources: false).CanUsurp
            && !FeudalTitleUsurpationAssessmentService.Evaluate(_titles, _other, _title, checkResources: false).CanUsurp,
            "A vacant title still uses normal claim and independent control requirements");

        SetupTenure();
        WarEnemies.Add(_tenureEnemy);
        StartLoss(first, _other, _realm, _tenureEnemy);
        ProcessLosses();
        first.SetDeFactoHolder(_holder.StringId);
        WarEnemies.Clear();
        Call(_titles, "RebuildRuntimeIndexes", true, false);
        ProcessLosses();
        check(_title.DeFactoHolderClanId == _holder.StringId, "A returned occupation preserves the holder at peace");

        SetupTenure();
        var settlement = Blank<Settlement>(); settlement.StringId = "test_fief";
        first.SetCapitalSettlement(settlement.StringId);
        Owners[settlement] = _claimant;
        Field<Dictionary<string, string>>(_titles, "_allocationCustodianByTitle")[first.TitleId] = _claimant.StringId;
        StartLoss(first, _claimant);
        ProcessLosses();
        check(_title.DeFactoHolderClanId == _holder.StringId, "A pending fief allocation cannot vacate an upper title");
        Field<Dictionary<string, string>>(_titles, "_allocationCustodianByTitle").Remove(first.TitleId);
        ProcessLosses();
        check(string.IsNullOrEmpty(_title.DeFactoHolderClanId), "The footing check resumes once allocation is final");

        SetupTenure();
        duchy.SetDeJureHolder(_holder.StringId);
        duchy.SetDeFactoHolder(_holder.StringId);
        // Put the duchy check ahead of the county check; the duchy initially still has the county.
        first.SetDeFactoParentTitle(duchy.TitleId);
        Call(_titles, "RebuildRuntimeIndexes", true, false);
        StartLoss(first, _other);
        ProcessLosses();
        ProcessLosses();
        check(string.IsNullOrEmpty(_title.DeFactoHolderClanId) && string.IsNullOrEmpty(duchy.DeFactoHolderClanId)
            && _titles.GetStrongestActiveClaim(_holder, duchy)?.Strength == FeudalClaimStrength.Strong,
            "Losing the last landed county can also vacate its duchy without removing either title");

        SetupTenure();
        _title.SetDeJureHolder(_other.StringId);
        StartLoss(first, _claimant);
        ProcessLosses();
        check(_title.DeJureHolderClanId == _other.StringId && _title.DeFactoHolderClanId == _holder.StringId,
            "A settled child transfer cannot erase split third-party rights");

        Dictionary<string, string> PlayerVacancies() => Field<Dictionary<string, string>>(_titles, "_playerTitleVacancies");
        void ShowVacancies() => Call(_titles, "TryShowTitleVacancyNotice");

        SetupTenure();
        StartLoss(first, _other);
        ProcessLosses();
        check(PlayerVacancies().Count == 0, "An NPC title loss never enters the player's popup queue");

        SetupTenure();
        _player = _holder;
        duchy.SetDeJureHolder(string.Empty);
        duchy.SetDeFactoHolder(_holder.StringId);
        first.SetDeFactoParentTitle(duchy.TitleId);
        Call(_titles, "RebuildRuntimeIndexes", true, false);
        WarEnemies.Add(_tenureEnemy);
        StartLoss(first, _other, _realm, _tenureEnemy);
        _inquiry = null;
        _canShowVacancyNotice = true;
        ProcessLosses(); ShowVacancies();
        check(PlayerVacancies().Count == 0 && _inquiry == null, "Occupation does not show a title-loss popup");
        WarEnemies.Clear();
        var queue = Field<Queue<string>>(_titles, "_upperTitleFootingOrder");
        var duchyFirst = queue.OrderBy(key => key.StartsWith(duchy.TitleId + "|", StringComparison.Ordinal) ? 0 : 1).ToList();
        queue.Clear();
        foreach (string key in duchyFirst) queue.Enqueue(key);
        ProcessLosses(); ShowVacancies();
        check(PlayerVacancies().Count == 1 && _inquiry == null, "A vacancy waits for any cascade before opening a popup");
        var cascade = queue.ToList();
        queue.Clear();
        for (int i = 0; i < 8; i++) queue.Enqueue("stale receipt " + i);
        foreach (string key in cascade) queue.Enqueue(key);
        ProcessLosses(); ShowVacancies();
        check(PlayerVacancies().Count == 1 && _inquiry == null, "An hourly backlog does not split a pending cascade into two popups");
        ProcessLosses();
        check(PlayerVacancies().Count == 2, "A lower and upper vacancy from the same loss enter the same batch");
        var noticeStore = new Store();
        _titles.SyncData(noticeStore);
        PlayerVacancies().Clear();
        noticeStore.IsLoading = true;
        _titles.SyncData(noticeStore);
        _canShowVacancyNotice = false;
        ProcessLosses(); ShowVacancies();
        check(PlayerVacancies().Count == 2 && _inquiry == null,
            "Undelivered vacancy notices survive save/load and wait until the map can show them");
        _canShowVacancyNotice = true;
        ShowVacancies();
        check(_inquiry != null && _inquiry.TitleText == "Titles Fall Vacant"
            && _inquiry.Text.Contains("your hold on the Test duchy")
            && _inquiry.Text.Contains("your house's right to the Test county")
            && _inquiry.Text.Split(new[] { "strong claim" }, StringSplitOptions.None).Length == 2,
            "One notice names both lost titles and only promises the legal holder's strong claim");
        var shown = _inquiry;
        ShowVacancies();
        check(ReferenceEquals(shown, _inquiry), "The active popup is not shown twice");
        shown.AffirmativeAction();
        _inquiry = null;
        ProcessLosses(); ShowVacancies();
        check(PlayerVacancies().Count == 0 && _inquiry == null, "Acknowledging the popup removes its batch");

        SetupTenure();
        _player = _holder;
        StartLoss(first, _other);
        ProcessLosses(); ProcessLosses(); ShowVacancies();
        check(_inquiry != null && _inquiry.TitleText == "A Title Falls Vacant"
            && _inquiry.AffirmativeText == "Continue", "A single lost title uses the singular heading and Continue button");
        _inquiry.AffirmativeAction();
        _inquiry = null;
        _canShowVacancyNotice = false;
    }

    private static void RunImperialTitleTenureCases(Action<bool, string> check)
    {
        FeudalTitleRecord empire = null, kingdom = null, duchy = null, barony = null, allyDuchy = null, allyBarony = null;
        void Index() => Call(_titles, "RebuildRuntimeIndexes", true, false);
        void SetUp()
        {
            Reset();
            _sovereign = null;
            _tenureEnemy = Blank<Kingdom>(); _tenureEnemy.StringId = "independent_realm";
            var registry = Field<Dictionary<string, FeudalTitleRecord>>(_titles, "_titlesById");
            FeudalTitleRecord AddTitle(string id, FeudalTitleType rank, Clan clan, FeudalTitleRecord parent = null)
            {
                var title = new FeudalTitleRecord(id, id, rank, clan.StringId, clan.StringId,
                    parent?.TitleId ?? "", "", _realm.StringId, 0, 0);
                registry.Add(id, title);
                return title;
            }
            empire = AddTitle("empire", FeudalTitleType.Empire, _crown);
            kingdom = AddTitle("vassal_kingdom", FeudalTitleType.Kingdom, _holder, empire);
            duchy = registry[_title.ParentTitleId];
            duchy.SetParentTitle(kingdom.TitleId); duchy.SetDeFactoParentTitle(kingdom.TitleId);
            duchy.SetDeJureHolder(_holder.StringId); duchy.SetDeFactoHolder(_holder.StringId);
            barony = AddTitle("imperial_barony", FeudalTitleType.Barony, _holder, _title);
            allyDuchy = AddTitle("ally_duchy", FeudalTitleType.Duchy, _other, kingdom);
            allyBarony = AddTitle("ally_barony", FeudalTitleType.Barony, _other, allyDuchy);
            Index();
        }
        void TransferLastBarony()
        {
            Call(_titles, "RecordUpperTitleFootingLoss", barony, barony.DeFactoHolderClanId, null, null);
            barony.SetDeFactoHolder(_other.StringId);
            Index();
            for (int i = 0; i < 4; i++)
                Call(_titles, "ProcessUpperTitleFootingLosses");
        }
        bool Vacant(FeudalTitleRecord title) => title.IsActive && string.IsNullOrEmpty(title.DeJureHolderClanId)
            && string.IsNullOrEmpty(title.DeFactoHolderClanId);

        SetUp();
        check(_titles.IsRealmSovereignTitle(_realm, empire)
            && !_titles.IsRealmSovereignTitle(_realm, kingdom)
            && Call(_titles, "FindTribunalUpperTitle", _realm, _holder) == kingdom,
            "An empire can confiscate a subordinate kingdom before the defeated house's duchy and county");
        _titles.RegisterClaim(_other, kingdom, FeudalClaimStrength.Weak, "fixture");
        bool confiscated = (bool)Call(new CivilWarResolutionBehavior(), "ApplyPostWarPunishment", _realm, Heads[_crown], _holder,
            new List<Clan> { _other }, 0, new HashSet<string> { _other.StringId });
        check(confiscated && kingdom.DeJureHolderClanId == _other.StringId && kingdom.DeFactoHolderClanId == _other.StringId
            && duchy.DeFactoHolderClanId == _holder.StringId && _title.DeFactoHolderClanId == _holder.StringId
            && barony.DeFactoHolderClanId == _holder.StringId && allyBarony.DeFactoHolderClanId == _other.StringId
            && _titles.GetStrongestActiveClaim(_holder, kingdom)?.Strength == FeudalClaimStrength.Strong,
            "An emperor can reward an eligible winning claimant with the kingdom without transferring the subordinate holdings");

        SetUp();
        TransferLastBarony();
        check(Vacant(_title) && Vacant(duchy) && Vacant(kingdom) && kingdom.ParentTitleId == empire.TitleId
            && allyDuchy.ParentTitleId == kingdom.TitleId && empire.DeFactoHolderClanId == _crown.StringId
            && _titles.GetStrongestActiveClaim(_holder, kingdom)?.Strength == FeudalClaimStrength.Strong,
            "Loss of the last landed branch vacates a subordinate kingdom without dismantling the hierarchy or touching the empire");

        SetUp();
        WarEnemies.Add(_tenureEnemy);
        Field<Dictionary<string, string>>(_titles, "_independentRealmSourceTitleByKingdomId")[_tenureEnemy.StringId] = kingdom.TitleId;
        check(_titles.IsRealmSovereignTitle(_tenureEnemy, kingdom) && Call(_titles, "FindTribunalUpperTitle", _realm, _holder) == duchy,
            "A kingdom that is another live realm's sovereign title is skipped even if it still has imperial de jure ties");
        TransferLastBarony();
        check(kingdom.DeJureHolderClanId == _holder.StringId && kingdom.DeFactoHolderClanId == _holder.StringId
            && empire.DeFactoHolderClanId == _crown.StringId,
            "Losing a sovereign kingdom's last landed branch does not vacate its crown");
    }

    private static void RunMarriageTruceCases(Action<bool, string> check)
    {
        Reset();
        var previous = MarriageAllianceBehavior.Instance;
        var marriages = new MarriageAllianceBehavior();
        var ticks = AccessTools.Field(typeof(CampaignTime), "TimeTicksPerDay");
        object oldTicks = ticks.GetValue(null);
        ticks.SetValue(null, 1000L);
        _truceYears = 5;
        string key = $"v3|{_claimant.StringId}|{_holder.StringId}|{Heads[_claimant].StringId}|{Heads[_holder].StringId}";
        Field<List<string>>(marriages, "_marriageAlliancePairs").Add(key);
        Field<Dictionary<string, CampaignTime>>(marriages, "_marriageTruceWeddings")[key] = CampaignTime.Zero;
        try
        {
            var preview = _feuds.GetPressableFeudPreviews(_claimant).Single(p => p.TitleId == _title.TitleId);
            check(!preview.IsEnabled && preview.DisabledReason.Contains("marriage truce") && preview.DisabledReason.Contains("120 more days"),
                "A five-year marriage truce still follows the 24-day calendar, unlike the fixed feud cooldown");
            check(!_feuds.TryStartPlayerFeud(_claimant, _title.TitleId, out _, out string reason)
                && reason == preview.DisabledReason && Records.Count == 0, "Confirming a claim cannot bypass its truce or open a feud");
            check(((IList)Call(_feuds, "GetRankedFeudCandidates", _titles, _claimant, false)).Count == 0
                && !ImmediateWar(out string warReason) && warReason == preview.DisabledReason,
                "The AI skips the truced claim and the immediate private-war entry cannot bypass the agreement");
            var revocation = FeudalTitlePlayerActionService.GetRevocationPreview(_claimant, _title);
            check(!revocation.CanRevoke && revocation.Reason == preview.DisabledReason && _spends == 0,
                "A vassal cannot use a claimed revocation to sidestep the truce");
            check(Call(_feuds, "GetNewDisputeBlockReason", _holder, _claimant, _title) != null
                && Call(_feuds, "GetNewDisputeBlockReason", _other, _holder, _title) == null,
                "The block is bilateral and does not affect a third house");
            _truceYears = 100;
            check(_feuds.GetPressableFeudPreviews(_claimant).Single().DisabledReason.Contains("while their alliance lasts"),
                "Lifetime truce previews do not display a fabricated day count");
            Clan crown = _crown;
            _crown = _claimant;
            check(Call(_feuds, "GetNewDisputeBlockReason", _claimant, _holder, _title) == null,
                "Marriage truces do not turn Crown revocations into private feuds");
            _crown = crown;
            _truceYears = 0;
            check(_feuds.GetPressableFeudPreviews(_claimant).Single().IsEnabled && _titles.GetStrongestActiveClaim(_claimant, _title) != null,
                "Turning off truces immediately restores the feud option without affecting the title claim");
        }
        finally
        {
            ticks.SetValue(null, oldTicks);
            AccessTools.Field(typeof(MarriageAllianceBehavior), "<Instance>k__BackingField").SetValue(null, previous);
        }
    }

    private static void RunUsurpationControlCases(Action<bool, string> check)
    {
        Reset();
        var registry = Field<Dictionary<string, FeudalTitleRecord>>(_titles, "_titlesById");
        FeudalTitleRecord AddBarony(string id, Clan owner, string parent)
        {
            var barony = new FeudalTitleRecord(id, id, FeudalTitleType.Barony, owner.StringId,
                owner.StringId, parent, "", _realm.StringId, 0, 0);
            registry.Add(id, barony);
            return barony;
        }
        void Index() => Call(_titles, "RebuildRuntimeIndexes", true, false);
        FeudalTitleUsurpationAssessment Assess() =>
            FeudalTitleUsurpationAssessmentService.Evaluate(_titles, _claimant, _title, checkResources: false);

        var first = AddBarony("first_barony", _holder, _title.TitleId);
        var second = AddBarony("second_barony", _holder, _title.TitleId);
        Index();
        var blocked = Assess();
        check(!blocked.CanUsurp && blocked.HasClaim && blocked.ControlledTitles == 0 && blocked.RequiredTitles == 2,
            "A duke cannot usurp a vassal's county by counting authority over the same county's baronies");
        _player = _holder;
        check(!Assess().CanUsurp, "The same control rule applies when the claimant is an NPC and the holder is the player");
        _player = _claimant;
        check(_titles.IsTitleWithinDeFactoAuthority(second, _claimant) && _titles.IsClanWithinDeFactoAuthority(_holder, _claimant),
            "Other systems still see the same feudal hierarchy");
        check(FeudalTitlePlayerActionService.GetRevocationPreview(_claimant, _title).CanRevoke,
            "The liege can still demand a normal revocation");

        var preview = FeudalTitlePlayerActionService.GetUsurpationPreview(_claimant, _title);
        var vmType = typeof(ClaimFeudBehavior).Assembly.GetType("BellumCivile.UI.VanillaTabs.Kingdoms.Hierarchy.HierarchyTitleNodeVM", true);
        var vm = FormatterServices.GetUninitializedObject(vmType);
        AccessTools.Field(vmType, "<Title>k__BackingField").SetValue(vm, _title);
        string hint = ((TextObject)Call(vm, "BuildUsurpHint", preview)).ToString();
        check(!preview.CanUsurp && hint.Contains("Branches that answer to you only through this title do not count")
            && hint.Contains("independently controlled: 0. Required: 2 of 2."),
            "The disabled usurpation tooltip explains the boundary and shows the correct branch count");

        first.SetDeFactoParentTitle(string.Empty);
        Index();
        check(!FeudalTitleUsurpationAssessmentService.IsControlUnitHeldByClaimant(_titles, first, _claimant),
            "The holder's county cannot prove independent allegiance in the fallback check");

        first.SetDeFactoHolder(_claimant.StringId);
        second.SetDeFactoHolder(_claimant.StringId);
        Index();
        var peerClaim = Assess();
        check(peerClaim.CanUsurp && peerClaim.ControlledTitles == 2 && peerClaim.RequiredTitles == 2,
            "A claim against a non-ruling house still qualifies when both baronies are held directly");

        var formerCrown = _crown;
        _crown = _holder;
        var throne = new FeudalTitleRecord("empire", "Empire", FeudalTitleType.Empire,
            _crown.StringId, _crown.StringId, "", "", _realm.StringId, 0, 0);
        registry.Add(throne.TitleId, throne);
        Index();
        var crownPreview = FeudalTitlePlayerActionService.GetUsurpationPreview(_claimant, _title);
        string crownHint = ((TextObject)Call(vm, "BuildUsurpHint", crownPreview)).ToString();
        check(!crownPreview.CanUsurp && crownHint.Contains("Press a claim against the Crown from the Factions tab"),
            "A player holding both baronies cannot usurp the Crown's county and gets the correct tooltip");
        check(FeudalTitlePlayerActionService.GetUsurpationPreview(_claimant, throne).Reason
            == "the realm's sovereign title must be contested through succession or rebellion",
            "The sovereign title keeps its separate succession or rebellion explanation");
        _player = _holder;
        check(!_titles.TryUsurpTitle(_claimant, _title, "test crown usurpation", out string blockedReason)
            && blockedReason == crownPreview.Reason && _title.DeFactoHolderClanId == _holder.StringId,
            "NPC execution cannot bypass the shared block on taking a title from its own Crown");
        _player = _claimant;
        _title.SetDeJureHolder(_claimant.StringId);
        check(Assess().Reason == crownPreview.Reason, "A legal holder must also press its claim if the Crown possesses the title");
        _title.SetDeJureHolder(_holder.StringId);
        _crown = formerCrown;

        var foreign = Blank<Kingdom>(); foreign.StringId = "foreign";
        RealmOverrides[_holder] = foreign;
        _crown = _claimant;
        AddBarony("third_barony", _holder, _title.TitleId);
        second.SetDeFactoHolder(_other.StringId);
        second.SetDeFactoParentTitle(_title.DeFactoParentTitleId);
        Index();
        var foreignClaim = Assess();
        check(foreignClaim.CanUsurp && foreignClaim.ControlledTitles == 2 && foreignClaim.TotalTitles == 3
            && foreignClaim.RequiredTitles == 2 && foreignClaim.GoldCost == 150000 && foreignClaim.InfluenceCost == 150,
            "A ruler can still usurp a foreign county with a strict majority held personally and by a vassal");

        second.SetDeFactoParentTitle(string.Empty);
        Index();
        var minority = Assess();
        check(!minority.CanUsurp && minority.ControlledTitles == 1, "A genuinely independent direct hold is not enough by itself");
        AddBarony("independent_vassal_holding", _other, _title.DeFactoParentTitleId);
        Index();
        var independent = Assess();
        check(independent.CanUsurp && independent.ControlledTitles == 2 && independent.TotalTitles == 3,
            "A vassal's independent title chain still proves allegiance through the holder fallback");
        RealmOverrides.Clear();
    }

    private static void RunRevocationResistanceCases(Action<bool, string> check)
    {
        FactionManagerBehavior Setup(bool asCrown = true)
        {
            Reset();
            _allowSpend = _allowStart = true; _unsafeUltimatum = false;
            _starts = _refunds = _accepted = 0; _launched = null;
            _acceptUltimatum = _refuseUltimatum = null;
            if (asCrown) _crown = _claimant;
            var manager = new FactionManagerBehavior();
            _manager.Items.Add(manager);
            return manager;
        }
        bool Execute(out bool defied, out string reason) =>
            FeudalTitlePlayerActionService.TryExecuteRevocationWithResponse(_claimant, _title, true, out defied, out reason);
        bool HoldsTitle() => _title.DeFactoHolderClanId == _holder.StringId && _title.DeJureHolderClanId == _holder.StringId;
        string Consequence() => ((TextObject)AccessTools.Method(typeof(FeudalTitlePlayerActionService), "GetRevocationWarConsequence")
            .Invoke(null, new object[] { _claimant, _holder })).ToString();
        FactionObject Existing(FactionManagerBehavior manager)
        {
            var faction = new FactionObject("Test faction", _realm, _other, FactionType.Independence);
            faction.Members.Add(_holder);
            manager.RegisterNewFaction(faction);
            return faction;
        }

        var factions = Setup();
        check(!ImmediateWar(out string reason) && reason.Contains("ruling clan") && Records.Count == 0,
            "The private-war entry point cannot register a defied Crown revocation");
        check(Consequence().Contains("abdication") && Execute(out bool defied, out _) && defied
            && _starts == 1 && _launched.Type == FactionType.Abdication && _launched.Leader == _holder
            && _acceptUltimatum == null && HoldsTitle() && Records.Count == 0 && _spends == 1 && _refunds == 0,
            "Without an existing faction, refusal starts an abdication war directly and keeps the title");

        factions = Setup();
        Field<Dictionary<Kingdom, CampaignTime>>(factions, "_initialCivilWarGrace")[_realm] = CampaignTime.Days(30);
        check(Execute(out _, out _) && _starts == 1 && Field<bool>(_launched, "_judgmentResistance"),
            "Refusing a Crown decree uses the existing judgment-resistance exception to civil-war grace");
        factions = Setup();
        PeaceTimers[_realm.StringId] = _day + 20;
        check(!Execute(out _, out _) && _spends == 0 && _starts == 0 && HoldsTitle(),
            "Royal Peace still prevents claimed revocation from being issued or starting resistance");

        factions = Setup();
        var existing = Existing(factions);
        check(Consequence().Contains("ultimatum") && Execute(out defied, out _) && defied
            && existing.IsUltimatumPending && _starts == 0 && _refuseUltimatum != null,
            "A holder who is only a member triggers their existing faction's ultimatum");
        _refuseUltimatum();
        check(_starts == 1 && _launched == existing && existing.Type == FactionType.Independence
            && existing.Members.Contains(_holder) && HoldsTitle() && Records.Count == 0 && _refunds == 0,
            "Refusing that ultimatum launches the original rebellion rather than a second abdication faction");

        factions = Setup();
        existing = Existing(factions);
        check(Execute(out _, out _) && existing.IsUltimatumPending, "The Crown can choose to accept the faction's ultimatum");
        _acceptUltimatum();
        check(_accepted == 1 && _starts == 0 && _refunds == 0 && HoldsTitle() && Records.Count == 0,
            "Accepting the existing demands avoids war without taking the refused title");

        factions = Setup();
        existing = Existing(factions);
        check(Execute(out _, out _) && !Execute(out _, out _) && _refunds == 1 && existing.IsUltimatumPending,
            "A second demand does not replace or bypass an already pending ultimatum");
        _title.SetActive(false);
        _refuseUltimatum();
        check(_starts == 0 && !existing.IsUltimatumPending && _refunds == 2 && Records.Count == 0,
            "A stale demand clears the deferred ultimatum and refunds its original cost");
        check(!Field<bool>(existing, "_judgmentResistance") && factions.GetRebelFaction(_holder) == existing,
            "A cancelled confrontation returns the existing faction to its original state");

        factions = Setup(); _unsafeUltimatum = true;
        check(!Execute(out defied, out _) && !defied && _starts == 0 && _refunds == 1
            && factions.GetRebelFaction(_holder) == null && HoldsTitle() && Records.Count == 0,
            "An unsafe fallback is refunded and leaves no stray faction or private dispute");
        factions = Setup(); _allowStart = false;
        check(!Execute(out _, out _) && _starts == 1 && _refunds == 1
            && factions.GetRebelFaction(_holder) == null && HoldsTitle() && Records.Count == 0,
            "A clean failure to create the fallback war leaves the title and removes the new faction");

        factions = Setup(); existing = Existing(factions); _player = _holder;
        var result = (UltimatumResolution)Call(existing, "RefuseDemandsAndRebel", null, false, _holder);
        check(result == UltimatumResolution.RebellionStarted && _playerWasInLaunch && !_extraPlayerCall && existing.Members.Contains(_holder),
            "A player who has chosen to defy as a member stays with the faction without a second side-choice prompt");

        factions = Setup();
        check(FeudalTitlePlayerActionService.TryExecuteRevocationWithResponse(_claimant, _title, false, out defied, out _)
            && !defied && _starts == 0 && factions.GetRebelFaction(_holder) == null && Records.Count == 0
            && _title.DeFactoHolderClanId == _claimant.StringId && _title.DeJureHolderClanId == _claimant.StringId,
            "A vassal who submits still surrenders their title without any civil war");

        Setup(asCrown: false);
        check(Consequence().Contains("private war") && Execute(out defied, out _) && defied && _starts == 0
            && Records.Single().State == ClaimFeudState.DefiedPendingWar && HoldsTitle(),
            "Revocation between two non-ruling houses keeps the existing private-war path");
    }

    private static void RunCrownTitleClaimCases(Action<bool, string> check)
    {
        var singleton = AccessTools.PropertySetter(typeof(FeudalTitleBehavior), "Instance");
        var previous = FeudalTitleBehavior.Instance;
        FactionManagerBehavior Setup(bool claimantOwnsLegally, bool barony)
        {
            Reset();
            RealmOverrides.Clear(); Owners.Clear(); _barony = null;
            _titleSettlementTransfers = _civilTrackers = _tribunals = 0;
            _forceTitleCollapse = false;
            singleton.Invoke(null, new object[] { _titles });
            var manager = new FactionManagerBehavior();
            _manager.Items.Add(manager);
            _sovereign = new FeudalTitleRecord("sovereign", "Kingdom", FeudalTitleType.Kingdom,
                _crown.StringId, _crown.StringId, "", "", _realm.StringId, 0, 0);
            var registry = Field<Dictionary<string, FeudalTitleRecord>>(_titles, "_titlesById");
            if (barony)
            {
                _barony = _title = new FeudalTitleRecord("barony", "Calioc", FeudalTitleType.Barony, _crown.StringId,
                    _crown.StringId, "", "calioc", _realm.StringId, 0, 0);
                registry.Add(_title.TitleId, _title);
                var holding = Blank<Settlement>(); holding.StringId = _title.CapitalSettlementId;
                Owners[holding] = _crown;
            }
            _title.SetDeJureHolder(claimantOwnsLegally ? _claimant.StringId : _crown.StringId);
            _title.SetDeFactoHolder(_crown.StringId);
            Call(_titles, "RebuildRuntimeIndexes", true, true);
            if (barony && !claimantOwnsLegally) _titles.RegisterClaim(_claimant, _title, FeudalClaimStrength.Weak, "fixture");
            return manager;
        }
        FactionObject Found(FactionManagerBehavior manager, string crownId = null)
            => (FactionObject)Call(manager, "TryFoundCrownClaim", _claimant, _title, crownId ?? _crown.StringId, null);
        string State(FactionObject faction, Kingdom rebel = null)
            => Call(faction, "CrownClaimState", new object[] { rebel }).ToString();
        bool Accepted(FactionObject faction) => (bool)Call(faction, "TrySettleAcceptedCrownClaim");
        try
        {
            var manager = Setup(claimantOwnsLegally: false, barony: false);
            var faction = Found(manager);
            check(faction != null && faction.Type == FactionType.CrownTitleClaim && State(faction) == "Valid",
                "An active claim to a subordinate title held by the Crown can found one distinct faction");
            check(Found(manager) == null && manager.GetRebelFaction(_claimant) == faction,
                "Founding revalidates the faction and does not duplicate it");
            check(Accepted(faction) && _title.DeJureHolderClanId == _claimant.StringId && _title.DeFactoHolderClanId == _claimant.StringId
                && _realm.RulingClan == _crown && _titles.GetStrongestActiveClaim(_crown, _title)?.Strength == FeudalClaimStrength.Weak,
                "Crown concession awards both rights without changing the ruler or inventing other awards");

            manager = Setup(claimantOwnsLegally: true, barony: true);
            faction = Found(manager);
            check(faction != null && _titles.GetStrongestActiveClaim(_claimant, _title) == null && Accepted(faction)
                && _titleSettlementTransfers == 1 && Owners.Single().Value == _claimant
                && _title.DeJureHolderClanId == _claimant.StringId && _titles.GetStrongestActiveClaim(_crown, _title) == null,
                "For an occupied barony, legal tenure alone suffices and a concession restores possession without rewriting law");

            manager = Setup(claimantOwnsLegally: false, barony: false);
            _title.SetDeJureHolder(_other.StringId);
            check(Found(manager) == null, "A Crown occupation cannot be used to take a third house's legal title");
            _title.SetDeJureHolder(_crown.StringId);
            check(Found(manager, "displaced") == null, "A founding choice recorded under an earlier Crown is rejected");
            var original = _title; _title = _sovereign;
            _titles.RegisterClaim(_claimant, _title, FeudalClaimStrength.Strong, "fixture");
            check(Found(manager) == null, "The realm's sovereign title is reserved for throne claimant factions");
            _title = original;
            faction = Found(manager);
            faction.Members.Add(_other);
            faction.RemoveMember(_claimant);
            check(faction.Leader == _claimant && State(faction) == "Invalid",
                "The saved claimant cannot be replaced by a supporter inheriting the demand");

            manager = Setup(claimantOwnsLegally: true, barony: true);
            faction = Found(manager);
            var resolver = new CivilWarResolutionBehavior();
            _manager.Items.Add(resolver);
            var rebel = Blank<Kingdom>(); rebel.StringId = "realm_rebels_claimant";
            faction.SetRebelKingdom(rebel);
            RealmOverrides[_claimant] = rebel;
            var holding = Owners.Single().Key;
            var otherHolding = Blank<Settlement>(); otherHolding.StringId = "internal_occupation"; Owners[otherHolding] = _other;
            var foreignHolding = Blank<Settlement>(); foreignHolding.StringId = "foreign_occupation"; Owners[foreignHolding] = _crown;
            AccessTools.Field(typeof(FactionObject), "_crownClaimStartingFiefs").SetValue(faction,
                Owners.Select(pair => new WarScoreFiefSnapshotRecord(pair.Key.StringId, _realm.StringId, pair.Value.StringId, true, false)).ToList());
            RealmOverrides[_holder] = Blank<Kingdom>();
            Call(faction, "ObserveCrownClaimOccupation", foreignHolding, _crown, _holder,
                ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.BySiege, rebel);
            Owners[foreignHolding] = _holder;
            foreach (var captured in new[] { holding, otherHolding })
            {
                Clan former = Owners[captured];
                Owners[captured] = _claimant;
                Call(faction, "ObserveCrownClaimOccupation", captured, former, _claimant,
                    ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.BySiege, rebel);
            }
            _title.SetDeFactoHolder(_claimant.StringId);
            check(State(faction, rebel) == "Valid", "Occupation by the lawful claimant is not itself a Crown concession");
            _forceTitleCollapse = true;
            resolver.HandleCollapsedParentKingdom(_realm);
            check(_civilTrackers == 1 && _tribunals == 0 && _realm.RulingClan == _crown && _claimant.Kingdom == _realm
                && Owners[holding] == _claimant && Owners[otherHolding] == _other && Owners[foreignHolding] == _holder,
                "The claimant taking the last loyalist stronghold awards only the contested barony and preserves the realm and its Crown");
            check(manager.GetRebelFaction(_claimant) == null && _title.DeJureHolderClanId == _claimant.StringId,
                "A successful title war reunifies and removes the rebellion without a Crown transfer");

            manager = Setup(claimantOwnsLegally: false, barony: false);
            faction = Found(manager);
            faction.SetRebelKingdom(rebel);
            RealmOverrides[_claimant] = rebel;
            resolver.ResolveLiegeVictory(faction, rebel);
            check(_tribunals == 1 && _civilTrackers == 1 && _title.DeFactoHolderClanId == _crown.StringId
                && _titles.GetStrongestActiveClaim(_claimant, _title)?.Strength == FeudalClaimStrength.Weak,
                "A victorious Crown retains the titled estate, can judge the rebellion and weakens a strong claim");

            manager = Setup(claimantOwnsLegally: true, barony: true);
            faction = Found(manager);
            faction.SetRebelKingdom(rebel);
            RealmOverrides[_claimant] = rebel;
            Call(resolver, "ResolveWhitePeace", faction, rebel, false, null);
            check(_tribunals == 0 && _civilTrackers == 1 && _title.DeFactoHolderClanId == _crown.StringId
                && _title.DeJureHolderClanId == _claimant.StringId && _claimant.Kingdom == _realm,
                "White peace reunites the houses without settling the claim or transferring legal rights");
        }
        finally { singleton.Invoke(null, new object[] { previous }); RealmOverrides.Clear(); Owners.Clear(); }
    }

    private static void RunEndFeudCases(Action<bool, string> check)
    {
        Reset();
        var game = AccessTools.Field(typeof(TaleWorlds.Core.Game), "_current");
        object previous = game.GetValue(null);
        try
        {
            game.SetValue(null, Blank<TaleWorlds.Core.Game>());
            var opponent = Blank<Kingdom>(); opponent.StringId = "holder_realm";
            WarEnemies.Add(opponent);
            var feuds = new ClaimFeudWarBehavior();
            _manager.AddBehavior(feuds);
            var wars = Field<List<ClaimFeudWarRecord>>(feuds, "_wars");
            var war = new ClaimFeudWarRecord("private", "petition", "parent", _realm.StringId, opponent.StringId,
                "county", "claimant", "holder", "claimant,other", "holder", "", "", 0);
            wars.Add(war);
            var name = AccessTools.Property(typeof(Clan), "Name");
            name.SetValue(_claimant, new TextObject("dey Cortain"));
            name.SetValue(_holder, new TextObject("dey Arromanc"));
            name.SetValue(_other, new TextObject("dey Cortain"));
            string End(string command) => CheatCommands.EndFeud(command.Split(' ').ToList());
            check(End("holder").StartsWith("Usage:") && End("holder draw").StartsWith("Usage:"),
                "End feud requires an explicit supported outcome");
            check(End("dey Cortain peace").Contains("clan ID") && End("crown peace").StartsWith("Error:"),
                "Duplicate names and nonparticipants cannot select a war");
            foreach (var test in new[] { ("dey Arromanc CLAIMANT", _realm.StringId), ("claimant holder", opponent.StringId),
                ("OTHER peace", "") })
            {
                var settlements = new InternalPeaceSettlementBehavior();
                _manager.AddBehavior(settlements);
                var winners = Field<Dictionary<string, string>>(settlements, "_winner");
                string result = End(test.Item1);
                check(result.StartsWith("Queued") && winners.TryGetValue("feud:private", out string id) && id == test.Item2
                    && war.IsActive, "End feud queues the requested side for map processing: " + test.Item1 + " / " + result);
                check(End("holder claimant").StartsWith("Error:") && winners.Count == 1 && winners["feud:private"] == test.Item2,
                    "A second command cannot replace an accepted settlement");
                _manager.RemoveBehavior<InternalPeaceSettlementBehavior>();
            }
            _manager.AddBehavior(new InternalPeaceSettlementBehavior());
            war.RemoveWithdrawnHouse("other");
            check(End("other peace").StartsWith("Error:"), "Withdrawn supporters cannot end the war");
            war.QueueResolution(ClaimFeudWarOutcome.HolderVictory, "deferred");
            check(End("claimant claimant").StartsWith("Error:"), "Deferred victories cannot be overwritten");
            war.SetActive(false);
            check(End("claimant peace").StartsWith("Error:"), "Historical wars cannot be reopened");
        }
        finally { game.SetValue(null, previous); }
    }

    private static void RunPendingWarCases(Action<bool, string> check)
    {
        Reset();
        var first = Blank<Kingdom>(); first.StringId = "foreign_a";
        var last = Blank<Kingdom>(); last.StringId = "foreign_b";
        var feudRealm = Blank<Kingdom>(); feudRealm.StringId = "bc_feud_other_holder";
        WarEnemies.UnionWith(new[] { first, last, feudRealm });
        var fiefs = new FiefDeliberationBehavior();
        _manager.AddBehavior(fiefs);
        var holding = Blank<Settlement>(); holding.StringId = "war_castle";
        AccessTools.Field(typeof(Settlement), "Town").SetValue(holding, Blank<Town>());
        Owners.Add(holding, _crown);
        string key = _realm.StringId + "|" + holding.StringId;
        var queued = Field<Dictionary<string, CampaignTime>>(fiefs, "_pendingFiefDate");
        var opened = Field<Dictionary<string, CampaignTime>>(fiefs, "_openedFiefVoteDates");
        var firstRefusal = Field<Dictionary<string, CampaignTime>>(fiefs, "_pendingFirstRightDate");
        queued.Add(key, CampaignTime.Zero);
        var record = Record();
        record.SetState(ClaimFeudState.PetitionReady);
        record.SetPressure(82f);

        var vm = Blank<ClaimFeudItemVM>();
        AccessTools.Field(typeof(ClaimFeudItemVM), "_record").SetValue(vm, record);
        void Refresh() => Call(vm, "RefreshPetitionState", _claimant);
        string HintText(object hint) => Field<TextObject>(hint, "HintText").ToString();
        bool PausedByConflict()
        {
            object[] args = { record, _claimant, _holder, null };
            return (bool)AccessTools.Method(typeof(ClaimFeudBehavior), "TryGetTemporaryPauseReason").Invoke(_feuds, args);
        }
        Refresh();
        check(vm.CanPetition && !vm.HasPendingWarStatus && !PausedByConflict()
            && HintText(vm.PetitionHint).Contains("The ruler can hear this petition"),
            "Foreign war still allows a court petition and explains the consequence of defiance");

        Rule(record, ClaimFeudJudgment.UpholdHolder, ClaimFeudResponse.Defy);
        Refresh();
        check(!vm.CanPetition && vm.PendingWarStatusText.Contains("the realm is at war abroad") && record.Pressure == 82f
            && HintText(vm.PendingWarStatusHint).Contains("automatically"),
            "Pending defiance below full intensity shows the foreign-war delay");
        var war = new ClaimFeudWarBehavior();
        check(!(bool)Call(war, "TryStartFeudWar", record) && record.State == ClaimFeudState.Paused
            && record.ResumeState == ClaimFeudState.DefiedPendingWar && !war.HasActiveWarForFeud(record.RecordId),
            "The war launcher still pauses pending defiance without creating a feud war");
        check(!_feuds.TryPetitionFeud(record.RecordId, _claimant, out string petitionReport)
            && petitionReport.Contains("awaiting private war") && record.State == ClaimFeudState.Paused,
            "A stale petition cannot reopen a ruling while pending defiance is paused");

        var notifications = typeof(ClaimFeudBehavior).Assembly.GetType("BellumCivile.NotificationHelper");
        var response = AccessTools.Method(notifications, "GetClaimFeudResponseText");
        string RulingText(ClaimFeudResponse claimantResponse, ClaimFeudResponse holderResponse) =>
            response.Invoke(null, new object[] { _realm, ClaimFeudJudgment.UpholdHolder, null, null, claimantResponse, holderResponse }).ToString();
        check(RulingText(ClaimFeudResponse.Defy, ClaimFeudResponse.Accept).Contains("Private banners cannot be raised")
            && RulingText(ClaimFeudResponse.Defy, ClaimFeudResponse.Defy).Contains("Both houses delivered letters")
            && !RulingText(ClaimFeudResponse.Accept, ClaimFeudResponse.Accept).Contains("banners"),
            "Ruling messages distinguish one or both defiant houses from peaceful acceptance during foreign war");

        WarEnemies.Remove(first);
        Refresh();
        check(PausedByConflict() && vm.PendingWarStatusText.Contains("at war abroad"),
            "Ending only one of multiple foreign wars does not lift the delay");
        WarEnemies.Remove(last);
        Refresh();
        check(PausedByConflict() && vm.PendingWarStatusText == "Private war pending: fief distribution"
            && HintText(vm.PendingWarStatusHint).Contains("finished distributing its fiefs")
            && HintText(vm.PetitionHint).Contains("finished distributing its fiefs")
            && RulingText(ClaimFeudResponse.Defy, ClaimFeudResponse.Accept).Contains("finished distributing its fiefs"),
            "After foreign peace the queue keeps the feud paused and updates the status, tooltip and ruling notice");
        var revocationHint = AccessTools.Method(typeof(FeudalTitlePlayerActionService), "GetRevocationWarConsequence");
        check(revocationHint.Invoke(null, new object[] { _claimant, _holder }).ToString().Contains("finished distributing its fiefs")
            && !revocationHint.Invoke(null, new object[] { _crown, _holder }).ToString().Contains("distributing its fiefs"),
            "Revocation explains the pause for private wars without changing Crown resistance");
        record.Resume(_day);
        check(!(bool)Call(war, "TryStartFeudWar", record) && record.State == ClaimFeudState.Paused
            && record.ResumeState == ClaimFeudState.DefiedPendingWar && !war.HasActiveWarForFeud(record.RecordId),
            "The actual launcher cannot create a private war while fief deliberation is queued");

        queued.Remove(key);
        KingdomDecision Ballot(KingdomDecision ballot)
        {
            AccessTools.Field(typeof(KingdomDecision), "_kingdom").SetValue(ballot, _realm);
            AccessTools.Field(ballot.GetType(), "Settlement").SetValue(ballot, holding);
            return ballot;
        }
        var preliminary = Ballot(Blank<SettlementClaimantPreliminaryDecision>());
        var selection = Ballot(Blank<SettlementClaimantDecision>());
        PendingVotes.Add(preliminary);
        PendingVotes.Add(selection);
        check(PausedByConflict(), "A native preliminary and claimant ballot both hold the launch");
        PendingVotes.Remove(selection);
        check(PausedByConflict(), "Resolving one ballot does not release the feud while another is unresolved");
        PendingVotes.Clear();
        firstRefusal.Add(key, CampaignTime.Zero);
        check(PausedByConflict(), "A pending first-refusal choice does not leave a gap before fief deliberation begins");
        firstRefusal.Clear();
        holding.Town.IsOwnerUnassigned = true;
        opened.Add(key, CampaignTime.Zero);
        check(PausedByConflict(), "Recoverable allocations still hold the feud between ballots");
        Field<Dictionary<string, int>>(fiefs, "_pendingFiefRetryCount")[key] = 7;
        check(!PausedByConflict(), "An exhausted recovery receipt is not an ongoing vote");
        PendingVotes.Add(selection);
        Owners[holding] = House("foreign_holder");
        RealmOverrides[Owners[holding]] = last;
        queued.Add(key, CampaignTime.Zero);
        check(!PausedByConflict(), "A ballot and queue for land outside the realm do not hold the feud");
        PendingVotes.Clear();
        RealmOverrides.Remove(Owners[holding]);
        Owners.Remove(holding);
        queued.Clear();
        opened.Clear();
        record.SetState(ClaimFeudState.PetitionReady);
        queued.Add(key, CampaignTime.Zero);
        Owners.Add(holding, _crown);
        Refresh();
        check(vm.CanPetition && !vm.HasPendingWarStatus && !PausedByConflict()
            && HintText(vm.PetitionHint).Contains("finished distributing its fiefs"),
            "Ongoing allocation does not block a petition, only the eventual private war");
        record.SetState(ClaimFeudState.DefiedPendingWar);
        queued.Clear();
        Owners.Remove(holding);
        Refresh();
        check(!PausedByConflict() && vm.PendingWarStatusText == "Private war pending"
            && !RulingText(ClaimFeudResponse.Defy, ClaimFeudResponse.Accept).Contains("cannot be raised"),
            "Finishing the last allocation releases the feud even if another internal feud remains hostile");
        record.SetState(ClaimFeudState.WarActive);
        Refresh();
        check(!vm.HasPendingWarStatus && !vm.CanPetition, "The pending banner disappears once a private war is active");

        record.Pause(ClaimFeudState.PetitionReady, "fixture", _day);
        var window = Blank<FactionsWindowVM>();
        Call(window, "TryApplySelectedClaimFeudButtonState", record);
        check(window.CreateDestroyText == "Abandon" && !window.IsCreateDestroyEnabled,
            "An ordinary paused feud does not offer an unusable Abandon action");
        WarEnemies.Add(last);
        record.Pause(ClaimFeudState.DefiedPendingWar, "foreign war", _day);
        Call(window, "TryApplySelectedClaimFeudButtonState", record);
        check(window.CreateDestroyText == "Surrender" && window.IsCreateDestroyEnabled,
            "The claimant can choose Surrender while pending defiance is paused");
        check(_feuds.TrySurrenderPlayerFeud(record.RecordId, _claimant, out _) && record.State == ClaimFeudState.Settled
            && record.CooldownUntilDay > _day && _title.DeJureHolderClanId == _holder.StringId,
            "Surrender during the delay upholds the holder and starts the existing cooldown before any banners are raised");
    }

    private static void RunSelectionCases(Action<bool, string> check)
    {
        DirectoryInfo root = null;
        foreach (string searchRoot in new[] { Environment.CurrentDirectory, AppDomain.CurrentDomain.BaseDirectory })
        {
            root = new DirectoryInfo(searchRoot);
            while (root != null && !File.Exists(Path.Combine(root.FullName, "BellumCivile.csproj"))) root = root.Parent;
            if (root != null) break;
        }
        check(root != null, "Repository found for faction-selection prefab checks");
        var prefab = new XmlDocument();
        prefab.Load(Path.Combine(root.FullName, "GUI/Prefabs/KingdomManagement/Factions/BellumFactionsPanel.xml"));
        var confirm = (XmlElement)prefab.SelectSingleNode("//ButtonWidget[@Command.Click='ExecuteConfirmCreate']");
        check(confirm != null && confirm.GetAttribute("IsEnabled") == "@IsCreationChoiceSelected",
            "The founding confirmation button is disabled until an explicit selection exists");
        var row = (XmlElement)prefab.SelectSingleNode("//*[@Id='BellumTypeList']//ButtonWidget[@Command.Click='ExecuteSelect']");
        check(row != null && row.GetAttribute("IsSelected") == "@IsSelected" && row.GetAttribute("DoNotPassEventsToChildren") == "true",
            "The selected row is visibly highlighted and receives clicks over its label");
        var strings = new XmlDocument(); strings.Load(Path.Combine(root.FullName, "ModuleData/Languages/EN/strings.xml"));
        foreach (string id in new[] { "Title", "Body", "Accept", "Back", "Changed", "Unavailable", "HolderChanged", "Started" })
            check(strings.SelectNodes("//string[@id='BC_FeudConfirm_" + id + "']").Count == 1,
                "The feud confirmation text has one English localization entry: " + id);
        foreach (string id in new[] { "BC_Menu_StartClaimFeudGeneric", "BC_UI_Hint_StartClaimFeudGeneric", "BC_UI_Err_ClaimFeudNoTarget", "BC_UI_Err_ClaimFeudCivilWar" })
            check(strings.SelectNodes("//string[@id='" + id + "']").Count == 1, "The generic feud row has one English localization entry: " + id);

        Reset(registerClaim: false);
        var window = Blank<FactionsWindowVM>();
        window.AvailableFactionTypes = new MBBindingList<PoliticalActionVM>();
        void AppendFeuds(bool ruler = false)
        {
            window.AvailableFactionTypes.Clear();
            Call(window, "AppendClaimFeudActions", ruler, null, null);
        }
        AppendFeuds();
        var fallback = window.AvailableFactionTypes.Single();
        check(fallback.Name == "Start feud over a title" && !fallback.IsEnabled && string.IsNullOrEmpty(fallback.TargetTitleId)
            && fallback.Hint.HintText.ToString().Contains("active weak or strong claim")
            && fallback.Hint.HintText.ToString().Contains("another vassal house"),
            "The menu offers a disabled explanation when no title can be disputed");
        fallback.ExecuteSelect();
        check(window.SelectedFactionType == null, "The generic feud entry cannot be selected");
        AppendFeuds(ruler: true);
        check(window.AvailableFactionTypes.Single().Hint.HintText.ToString().Contains("judgment and decree"),
            "The generic feud entry retains the ruler restriction");
        var royalPeace = Field<Dictionary<string, float>>(_peace, "_royalPeaceUntilByRealmId");
        royalPeace[_realm.StringId] = _day + 12f;
        AppendFeuds();
        check(window.AvailableFactionTypes.Single().Hint.HintText.ToString().Contains("Remaining duration: 12 days"),
            "With no specific target, the generic entry can explain Royal Peace");
        royalPeace.Clear();
        _titles.RegisterClaim(_claimant, _title, FeudalClaimStrength.Strong, "fixture");
        var otherTitle = new FeudalTitleRecord("other_county", "Other County", FeudalTitleType.County,
            _other.StringId, _other.StringId, "", "", _realm.StringId, 0, 0);
        Field<Dictionary<string, FeudalTitleRecord>>(_titles, "_titlesById").Add(otherTitle.TitleId, otherTitle);
        Call(_titles, "RebuildRuntimeIndexes", true, true);
        _titles.RegisterClaim(_claimant, otherTitle, FeudalClaimStrength.Weak, "fixture");
        AppendFeuds();
        check(window.AvailableFactionTypes.Count == 2 && window.AvailableFactionTypes.All(row => row.IsEnabled)
            && window.AvailableFactionTypes.Select(row => row.TargetTitleId).ToHashSet().SetEquals(new[] { _title.TitleId, otherTitle.TitleId }),
            "Two eligible claims replace the placeholder with one selectable row per title");
        var cooldown = Record();
        cooldown.SetState(ClaimFeudState.Settled);
        cooldown.SetCooldownUntilDay(_day + 10f);
        AppendFeuds();
        var cooledRow = window.AvailableFactionTypes.Single(item => item.TargetTitleId == _title.TitleId);
        check(window.AvailableFactionTypes.Count == 2 && !cooledRow.IsEnabled
            && cooledRow.Hint.HintText.ToString().Contains("cooling down for 10 more days"),
            "A temporarily blocked title keeps its specific row and reason rather than being replaced by the generic row");

        Reset();
        window.AvailableFactionTypes.Clear();
        PoliticalActionVM Choice(string title, string holder, string name, string house, bool enabled = true)
            => PoliticalActionVM.ForClaimFeud(new ClaimFeudActionPreview
            {
                TitleId = title, TitleName = name, HolderClanId = holder, HolderName = house, IsEnabled = enabled
            }, null, "Start feud over " + name, "");
        var pravend = Choice("town_V3", "dey_tihr", "Barony of Pravend", "dey Tihr");
        var ormanfard = Choice("castle_V4", "dey_folcun", "Barony of Ormanfard", "dey Folcun");
        var disabled = Choice("blocked", "other", "Blocked", "Other", false);
        window.AvailableFactionTypes.Add(ormanfard);
        window.AvailableFactionTypes.Add(pravend);
        window.AvailableFactionTypes.Add(disabled);
        window.SelectedFactionType = ormanfard; ormanfard.IsSelected = true;
        Call(window, "OpenCreationSelector");
        check(window.IsCreatingFaction && window.SelectedFactionType == null && !window.IsCreationChoiceSelected && !ormanfard.IsSelected,
            "Opening the founding menu clears the old selection instead of choosing the first feud");
        Call(window, "OnFactionTypeSelected", disabled);
        Call(window, "OnFactionTypeSelected", Choice("stale", "other", "Stale", "Other"));
        check(window.SelectedFactionType == null, "Disabled or stale rows cannot become the selected action");
        Call(window, "OnFactionTypeSelected", pravend);
        check(window.SelectedFactionType == pravend && pravend.IsSelected && window.IsCreationChoiceSelected && !ormanfard.IsSelected,
            "The explicitly clicked claim, not the first claim, becomes selected");
        _inquiry = null; window.ExecuteConfirmCreate();
        check(_inquiry != null && _inquiry.Text.Contains("Barony of Pravend") && _inquiry.Text.Contains("dey Tihr")
            && _inquiry.Text.Contains("100") && Records.Count == 0,
            "Feud confirmation names the selected title, holder and cost before creating a dispute");
        var confirmation = _inquiry;
        Call(window, "OnFactionTypeSelected", ormanfard);
        confirmation.AffirmativeAction();
        check(Records.Count == 0 && window.SelectedFactionType == ormanfard,
            "Changing selection after confirmation prevents the old feud from starting");
        Call(window, "OnFactionTypeSelected", pravend); _inquiry = null; window.ExecuteConfirmCreate();
        _influence = 0; _inquiry.AffirmativeAction();
        check(Records.Count == 0 && window.IsCreatingFaction, "Influence lost before confirmation prevents the feud without closing the menu");
        _influence = 1000;
        window.ExecuteCancelCreate();
        check(!window.IsCreatingFaction && window.SelectedFactionType == null && !pravend.IsSelected,
            "Cancelling clears the selected action before the next opening");

        var start = AccessTools.Method(typeof(ClaimFeudBehavior), "TryStartPlayerFeudForHolder");
        var changed = new object[] { _claimant, _title.TitleId, _other.StringId, null, null };
        check(!(bool)start.Invoke(_feuds, changed) && Records.Count == 0
            && ((string)changed[4]).Contains("holder has changed"),
            "The real feud backend rejects the selected title when its current holder differs from the confirmed house");
        var matching = new object[] { _claimant, _title.TitleId, _holder.StringId, null, null };
        bool started = (bool)start.Invoke(_feuds, matching);
        var record = matching[3] as ClaimFeudRecord;
        check(started && record != null && record.TargetTitleId == _title.TitleId && record.HolderClanId == _holder.StringId,
            "The real feud backend records the exact confirmed title and holder when both remain eligible");

        Reset(); _playerInfluenceSpent = 0;
        window.AvailableFactionTypes.Clear();
        var real = Choice(_title.TitleId, _holder.StringId, "County", "Holder");
        window.AvailableFactionTypes.Add(real);
        Call(window, "OpenCreationSelector");
        Call(window, "OnFactionTypeSelected", real);
        _inquiry = null; window.ExecuteConfirmCreate();
        check(_inquiry != null && Records.Count == 0 && _playerInfluenceSpent == 0,
            "An unaccepted confirmation does not start a feud or spend influence");
        _inquiry.AffirmativeAction();
        check(Records.Count == 1 && Records[0].TargetTitleId == _title.TitleId
            && Records[0].HolderClanId == _holder.StringId && _playerInfluenceSpent == 100
            && !window.IsCreatingFaction && window.SelectedFactionType == null,
            "Accepting a valid confirmation starts exactly the selected feud and charges once");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void RunCases(Action<bool, string> check)
    {
        foreach (var strength in new[] { FeudalClaimStrength.Strong, FeudalClaimStrength.Weak })
        {
            Reset(strength); var record = Record();
            Rule(record, ClaimFeudJudgment.UpholdHolder);
            check(record.State == ClaimFeudState.Settled && record.CooldownUntilDay == _day + 84,
                $"Accepted holder judgment starts 84 days of cooldown: {strength}; state={record.State}; until={record.CooldownUntilDay}; day={_day}; year={CampaignTime.DaysInYear}");
            check(_titles.GetStrongestActiveClaim(_claimant, _title)?.Strength ==
                (strength == FeudalClaimStrength.Strong ? (FeudalClaimStrength?)FeudalClaimStrength.Weak : null),
                "Existing strong-to-weak / weak-to-extinguished consequences are preserved: " + strength);
            check(_title.DeFactoHolderClanId == _holder.StringId && _title.DeJureHolderClanId == _holder.StringId,
                "Holder judgment preserves the holder's title");
        }

        Reset(); var claimantWin = Record(); Rule(claimantWin, ClaimFeudJudgment.UpholdClaimant);
        check(claimantWin.State == ClaimFeudState.Settled && claimantWin.CooldownUntilDay == _day + 84,
            "Accepted claimant judgment also starts 84 days");
        check(_title.DeFactoHolderClanId == _claimant.StringId && _title.DeJureHolderClanId == _claimant.StringId
            && _titles.GetStrongestActiveClaim(_holder, _title)?.Strength == FeudalClaimStrength.Weak,
            "Claimant receives the title and former holder retains a weak counterclaim");
        check(Cooldown(_holder, _claimant) != null, "Cooldown also bars the dispossessed house's reversed counterclaim");

        Reset(); var abstain = Record(); Rule(abstain, ClaimFeudJudgment.Abstain);
        check(abstain.State == ClaimFeudState.Settled && abstain.CooldownUntilDay == _day + 84
            && _titles.GetStrongestActiveClaim(_claimant, _title)?.Strength == FeudalClaimStrength.Strong,
            "Accepted abstention retains its existing cooldown without weakening the claim");
        Reset(); var defied = Record(); Rule(defied, ClaimFeudJudgment.UpholdHolder, ClaimFeudResponse.Defy);
        check(defied.State == ClaimFeudState.DefiedPendingWar && defied.CooldownUntilDay < 0,
            "Defied judgments remain eligible for war instead of receiving a premature settlement cooldown");
        Reset(); var failed = Record(); _title.SetActive(false); Rule(failed, ClaimFeudJudgment.UpholdClaimant);
        check(failed.State == ClaimFeudState.Resolved && failed.CooldownUntilDay < 0,
            "Failed title settlement does not start a cooldown");

        Reset(); var settled = Record(); Rule(settled, ClaimFeudJudgment.UpholdHolder);
        float expiry = settled.CooldownUntilDay;
        _day += .25f;
        check(Cooldown().ToString().Contains(84 + " more days"), "Remaining days round up");
        check(Cooldown(_holder, _claimant).ToString() == Cooldown().ToString(), "The same houses share one timer in either direction");
        check(Cooldown(_other, _holder) == null, "Another house is not barred by this pair's cooldown");
        var different = new FeudalTitleRecord("other_county", "Other", FeudalTitleType.County, "holder", "holder", "", "", "realm", 0, 0);
        check(Cooldown(title: different) == null, "An unrelated title is not barred");
        var duplicate = Record(_holder, _claimant); duplicate.SetState(ClaimFeudState.Settled); duplicate.SetCooldownUntilDay(expiry + 5);
        check(Cooldown().ToString().Contains((84 + 5) + " more days"), "Multiple receipts use the latest expiry");
        Records.Remove(duplicate);

        foreach (Clan actor in new[] { _claimant, _other })
        {
            _player = actor;
            var preview = FeudalTitlePlayerActionService.GetRevocationPreview(_claimant, _title);
            check(!preview.CanRevoke && preview.RestrictionReason != null && preview.Reason == Cooldown().ToString(),
                "Player and NPC revocation previews share the cooldown restriction");
            check(ReferenceEquals(Hint(preview), preview.RestrictionReason), "Hierarchy uses the actual localized cooldown hint");
            check(!FeudalTitlePlayerActionService.TryExecuteRevocationWithResponse(_claimant, _title, false, out _, out string reason)
                && reason == preview.Reason && _spends == 0, "Accepted revocation cannot bypass cooldown or spend influence");
            check(!FeudalTitlePlayerActionService.TryExecuteRevocationWithResponse(_claimant, _title, true, out _, out reason)
                && reason == preview.Reason && _spends == 0, "Defied revocation cannot bypass cooldown or spend influence");
        }
        _player = _claimant;
        check(((IList)Call(_feuds, "BuildRevocationCandidates", _titles, _claimant)).Count == 0,
            "Political scheduler excludes cooled-down revocations");
        int count = Records.Count;
        check(!ImmediateWar(out string blocked) && blocked == Cooldown().ToString() && Records.Count == count,
            "Direct revocation-war entry is blocked before creating a feud or calling allies");
        check(!_feuds.TryStartPlayerFeud(_claimant, _title.TitleId, out _, out _) && Records.Count == count,
            "Ordinary player feuds remain blocked by the same timer");
        var disabled = _feuds.GetPressableFeudPreviews(_claimant).Single(p => p.TitleId == _title.TitleId);
        check(!disabled.IsEnabled && disabled.DisabledReason == Cooldown().ToString(), "Claim selection retains its cooldown tooltip");
        var candidateType = typeof(ClaimFeudBehavior).GetNestedType("ClaimFeudCandidate", BindingFlags.NonPublic);
        var candidate = Activator.CreateInstance(candidateType, _claimant, _holder, _title,
            FeudalClaimStrength.Weak, "fixture", 100f, new List<string>());
        check(Call(_feuds, "StartFeud", candidate, "fixture") == null && Records.Count == count,
            "Stale ordinary feud candidates cannot reactivate a cooled-down dispute");

        var stale = new FeudalRevocationPreview { CanRevoke = true, HolderClan = _holder, InfluenceCost = 100 };
        foreach (bool defy in new[] { false, true })
        {
            var args = new object[] { _claimant, _title, stale, defy, false, null };
            bool executed = (bool)AccessTools.Method(typeof(FeudalTitlePlayerActionService), "TryExecuteRevocationInternal").Invoke(null, args);
            check(!executed && (string)args[5] == Cooldown().ToString() && _spends == 0
                && _title.DeFactoHolderClanId == _holder.StringId, "A stale confirmation is rechecked before any side effects: " + defy);
        }

        var store = new Store(); _feuds.SyncData(store); _manager.Items.Remove(_feuds);
        _feuds = new ClaimFeudBehavior(); _manager.Items.Add(_feuds); store.IsLoading = true; _feuds.SyncData(store);
        check(!ReferenceEquals(Records.Single(), settled) && Records.Single().CooldownUntilDay == expiry && Cooldown() != null,
            "Existing saved record fields preserve the cooldown after reload");
        _day = expiry - .01f; check(Cooldown().ToString().Contains("1 more days"), "Last partial day remains blocked");
        _day = expiry; check(Cooldown() == null, "Cooldown expires at the exact saved deadline");
        check(FeudalTitlePlayerActionService.GetRevocationPreview(_claimant, _title).CanRevoke,
            "Otherwise-valid revocation becomes available again when cooldown expires");

        Reset(); var prior = Record(); Rule(prior, ClaimFeudJudgment.UpholdHolder);
        PeaceTimers[_realm.StringId] = _day + 12.2f; _influence = 0;
        var royal = FeudalTitlePlayerActionService.GetRevocationPreview(_claimant, _title);
        string expected = _peace.GetRoyalPeaceBlockReason(_realm).ToString();
        check(!royal.CanRevoke && royal.Reason == expected && expected.Contains("13 days") && expected.Contains("claim is preserved"),
            "Royal Peace takes priority over cooldown and insufficient influence, with rounded remaining days");
        check(ReferenceEquals(Hint(royal), royal.RestrictionReason), "Hierarchy shows the exact standard Royal Peace explanation");
        check(!ImmediateWar(out string royalReason) && royalReason == expected, "Direct war entry preserves the standard Royal Peace reason");
        check(!FeudalTitlePlayerActionService.TryExecuteRevocation(_claimant, _title, out _, out royalReason)
            && royalReason == expected && _spends == 0, "Royal Peace prevents revocation without spending influence");
        Records.Clear();
        check(!FeudalTitlePlayerActionService.GetRevocationPreview(_claimant, _title).CanRevoke,
            "Royal Peace bars revocation even with no previous dispute between the houses");
        _day += 13; _influence = 1000;
        check(FeudalTitlePlayerActionService.GetRevocationPreview(_claimant, _title).CanRevoke,
            "Expired Royal Peace no longer bars an otherwise-valid revocation");
    }
}
