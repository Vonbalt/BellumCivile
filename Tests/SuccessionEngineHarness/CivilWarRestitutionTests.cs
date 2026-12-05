using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using BellumCivile;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

internal static class CivilWarRestitutionTests
{
    private static T Empty<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));

    private sealed class ScoreBehaviorManager : ICampaignBehaviorManager
    {
        private readonly WarScoreBehavior _scores = new WarScoreBehavior();
        public T GetBehavior<T>() => GetBehaviors<T>().FirstOrDefault();
        public IEnumerable<T> GetBehaviors<T>() => new[] { _scores }.OfType<T>();
        public void AddBehavior(CampaignBehaviorBase behavior) { }
        public void RemoveBehavior<T>() where T : CampaignBehaviorBase { }
        public void ClearBehaviors() { }
        public void InitializeCampaignBehaviors(IEnumerable<CampaignBehaviorBase> behaviors) { }
        public void LoadBehaviorData() { }
        public void RegisterEvents() { }
    }

    private static MultiSelectionInquiryData _inquiry;
    private static InquiryData _compactInquiry;
    private static HostagePactRecord _currentPact, _warPact;
    private static Hero _ruler;
    private static bool _canRefuse;
    private static int _shows, _wars, _returns, _dismissals;
    private static bool Capture(MultiSelectionInquiryData __0) { _inquiry = __0; _shows++; return false; }
    private static bool CaptureCompact(InquiryData __0) { _compactInquiry = __0; _shows++; return false; }
    private static bool Dismiss() { _dismissals++; return false; }
    private static bool Pact(ref HostagePactRecord __result) { __result = _currentPact; return false; }
    private static bool CanRefuse(ref bool __result) { __result = _canRefuse; return false; }
    private static bool Yes(ref bool __result) { __result = true; return false; }
    private static bool No(ref bool __result) { __result = false; return false; }
    private static bool Ruler(ref Hero __result) { __result = _ruler; return false; }
    private static bool RealmName(ref TextObject __result) { __result = new TextObject("the Aserai"); return false; }
    private static bool HeroName(ref TextObject __result) { __result = new TextObject("Sultan Unqid"); return false; }
    private static bool NoFief(ref Settlement __result) { __result = null; return false; }
    private static bool ReturnHoldings() { _returns++; return false; }
    private static bool OpenWar(HostagePactRecord pact, ref bool __result) { _wars++; _warPact = pact; __result = true; return false; }

    private sealed class SaveStore : IDataStore
    {
        private readonly Dictionary<string, object> _saved = new Dictionary<string, object>();
        public bool IsLoading { get; set; }
        public bool IsSaving => !IsLoading;
        public bool SyncData<T>(string key, ref T value)
        {
            if (IsSaving) _saved[key] = value;
            else if (_saved.TryGetValue(key, out object saved)) value = (T)saved;
            return _saved.ContainsKey(key);
        }
    }

    internal static void Run(Action<bool, string> check)
    {
        var demand = typeof(CivilWarRestitutionDemand);
        bool Keep(bool pact, float strength, float enthusiasm, float wars, int valor = 2, int honor = -1)
            => (bool)AccessTools.Method(demand, "ShouldKeep").Invoke(null, new object[] { pact, strength, enthusiasm, wars, valor, 0, honor, 25 });
        check(!Keep(true, 2, 100, 0), "Even a fearless, much stronger occupier returns the holdings while pledged to peace");
        check(!Keep(false, 0.7f, 100, 0) && !Keep(false, 2, 35, 0), "Lack of strength or enthusiasm means unconditional return");
        check(!Keep(false, 1, 55, 0, 0, 1), "An evenly matched cautious ruler returns the holdings");
        check(Keep(false, 1.35f, 65, 0) && !Keep(false, 1.35f, 65, 2), "A bold stronger ruler can keep holdings, unless overextended");

        var crown = Empty<Kingdom>(); var occupier = Empty<Kingdom>(); var other = Empty<Kingdom>();
        crown.StringId = "crown"; occupier.StringId = "occupier"; other.StringId = "rebel";
        var pact = new HostagePactRecord { FirstRealm = crown, SecondRealm = occupier };
        var unconfirmed = new HostagePactRecord { FirstRealm = crown, SecondRealm = occupier };
        var context = demand.Assembly.GetType("BellumCivile.RestitutionWarContext", true);
        var opening = new WarScoreFiefSnapshotRecord("castle", "crown", "old_house", false, true);
        var scope = Activator.CreateInstance(context, BindingFlags.NonPublic | BindingFlags.Instance, null,
            new object[] { crown, occupier, new[] { opening }, pact }, null);
        object For(Kingdom first, Kingdom second) => AccessTools.Method(context, "For").Invoke(null, new object[] { first, second });
        object Breaker(HostagePactRecord value) => AccessTools.Method(context, "PactBreaker").Invoke(scope, new object[] { value });
        void RunWithScope(Action action) => AccessTools.Method(context, "Run").Invoke(scope, new object[] { action });
        check(For(crown, occupier) == null, "No restitution context exists before the native declaration");
        try
        {
            RunWithScope(() =>
            {
                check(For(crown, occupier) == scope && For(occupier, crown) == null && For(crown, other) == null,
                    "Only the exact Crown-to-occupier declaration carries restitution, not a simultaneous call to war");
                check(Breaker(pact) == occupier && Breaker(unconfirmed) == null,
                    "Only the confirmed hostage pact attributes the breach to the withholding realm");
                throw new InvalidOperationException("interrupted declaration");
            });
        }
        catch (TargetInvocationException ex) when (ex.InnerException is InvalidOperationException) { }
        check(For(crown, occupier) == null && pact.Phase == HostagePactPhase.Preparing,
            "An interrupted declaration leaves no leaked scope and does not alter the pact on its own");

        WarScoreFiefSnapshotRecord Held(string id, string realm) => new WarScoreFiefSnapshotRecord(id, realm, realm + "_house", false, true);
        var carry = AccessTools.Method(typeof(WarScoreRecord), "CarryRestitutionBaseline");
        void Carry(WarScoreRecord war, string fief, float? siege, bool newWar = false)
            => carry.Invoke(war, new object[] { Held(fief, "crown"), "occupier", siege, newWar });
        var existing = new WarScoreRecord("crown|occupier", "occupier", "crown", 20,
            new[] { Held("prior-occupation", "occupier"), Held("later-occupation", "occupier"), Held("third-party-title", "stranger"), Held("existing", "crown") });
        existing.AddBattleScore(12, 40);
        Carry(existing, "prior-occupation", 15);
        Carry(existing, "later-occupation", 21);
        Carry(existing, "third-party-title", 15);
        Carry(existing, "existing", 15);
        Carry(existing, "new", null);
        Carry(existing, "new", null);
        check(existing.FiefSnapshots.Count == 5 && existing.GetSnapshot("new").OwnerKingdomId == "crown"
            && existing.GetSnapshot("prior-occupation").OwnerKingdomId == "crown"
            && existing.GetSnapshot("later-occupation").OwnerKingdomId == "occupier"
            && existing.GetSnapshot("third-party-title").OwnerKingdomId == "stranger"
            && existing.GetSnapshot("existing").OwnerKingdomId == "crown" && existing.BattleScore == 12 && existing.AttackerKingdomId == "occupier",
            "Existing war absorbs only the disputed baseline, retaining its orientation, history and other ownership facts");
        var fresh = new WarScoreRecord("crown|occupier", "crown", "occupier", 20,
            new[] { Held("old-occupation", "occupier"), Held("undisputed", "occupier") });
        Carry(fresh, "old-occupation", null, newWar: true);
        check(fresh.GetSnapshot("old-occupation").OwnerKingdomId == "crown" && fresh.GetSnapshot("undisputed").OwnerKingdomId == "occupier"
            && fresh.BattleScore == 0 && fresh.Events.Count == 0, "The opening tracker can correct an already existing occupation without importing any old war events");

        var town = new WarScoreFiefSnapshotRecord("old-town", "crown", "old_house", true, false);
        carry.Invoke(fresh, new object[] { town, "occupier", null, true });
        var owners = new Dictionary<string, string> { ["old-occupation"] = "occupier", ["old-town"] = "occupier", ["undisputed"] = "occupier" };
        Func<string, string> currentOwner = id => owners[id];
        float Score() => (float)AccessTools.Method(typeof(WarScoreBehavior), "CalculateOccupationScoreFromOwners")
            .Invoke(null, new object[] { fresh, currentOwner });
        check(Score() == -25f, "The defender occupier opens with +25 from the inherited town and castle, without moving either owner");
        owners["old-town"] = "crown";
        check(Score() == -10f, "Taking back the town removes its +15");
        owners["old-occupation"] = "third-party";
        check(Score() == 0f, "An unrelated third-party takeover removes the rest of the occupier's territorial leverage");

        var behavior = new CivilWarResolutionBehavior();
        var behaviorType = typeof(CivilWarResolutionBehavior);
        var pending = AccessTools.Field(behaviorType, "_pendingReunifications");
        var savedDemands = AccessTools.Field(behaviorType, "_restitutionDemands");
        var queued = new CivilWarRestitutionDemand { Rebel = other, Crown = crown, Occupier = occupier, ReturnAgreed = true };
        queued.Holdings.Add(town);
        var store = new SaveStore();
        AccessTools.Method(behaviorType, "QueuePendingRebelCleanup").Invoke(behavior, new object[] { other, crown, true });
        ((List<CivilWarRestitutionDemand>)savedDemands.GetValue(behavior)).Add(queued);
        behavior.SyncData(store);
        store.IsLoading = true;
        var loaded = new CivilWarResolutionBehavior(); loaded.SyncData(store);
        check(((List<string>)pending.GetValue(loaded)).SequenceEqual(new[] { "rebel" })
            && ((List<CivilWarRestitutionDemand>)savedDemands.GetValue(loaded)).Single().ReturnAgreed,
            "Deferred reunification and an agreed but not yet completed return survive SyncData");
        var recognize = AccessTools.Method(behaviorType, "RecognizeRatifiedRestitutionHoldings");
        var unrelated = new TreatyTermRecord(TreatyTermType.TransferFief, 1, "old-town", fromKingdomId: "third-party", toKingdomId: "occupier");
        recognize.Invoke(loaded, new object[] { new[] { unrelated } });
        check(queued.Holdings.Count == 1, "An unrelated realm cannot ratify away the Crown's restitution demand");
        var accepted = new TreatyTermRecord(TreatyTermType.TransferFief, 1, "old-town", fromKingdomId: "crown", toKingdomId: "occupier");
        recognize.Invoke(loaded, new object[] { new[] { accepted } });
        check(queued.Holdings.Count == 0, "A ratified concession of the disputed fief cancels that holding in the demand");
    }

    internal static void RunPlayerInquiry(Action<bool, string> check)
    {
        var harmony = new Harmony("bellum.tests.restitution_inquiry");
        var type = typeof(CivilWarResolutionBehavior);
        var priorCampaign = Campaign.Current;
        var setCampaign = AccessTools.PropertySetter(typeof(Campaign), "Current");
        var campaign = Empty<Campaign>();
        campaign.AddCampaignBehaviorManager(new ScoreBehaviorManager());
        void Patch(MethodBase original, string prefix) => harmony.Patch(original,
            prefix: new HarmonyMethod(typeof(CivilWarRestitutionTests), prefix));
        try
        {
            setCampaign.Invoke(null, new object[] { campaign });
            var crown = Empty<Kingdom>(); crown.StringId = "crown";
            var occupier = Empty<Kingdom>(); occupier.StringId = "occupier";
            var rebel = Empty<Kingdom>(); rebel.StringId = "rebel";
            var pact = new HostagePactRecord { FirstRealm = crown, SecondRealm = occupier };
            _ruler = Empty<Hero>(); _inquiry = null; _currentPact = _warPact = null;
            _canRefuse = true; _shows = _wars = _returns = 0;
            Patch(AccessTools.Method(typeof(MBInformationManager), "ShowMultiSelectionInquiry"), nameof(Capture));
            Patch(AccessTools.Method(typeof(InformationManager), "ShowInquiry"), nameof(CaptureCompact));
            Patch(AccessTools.Method(typeof(InformationManager), "HideInquiry"), nameof(Dismiss));
            Patch(AccessTools.Method(typeof(WarPeaceRevampBehavior), "IsRevampEnabled"), nameof(Yes));
            Patch(AccessTools.PropertyGetter(typeof(Kingdom), "Name"), nameof(RealmName));
            Patch(AccessTools.PropertyGetter(typeof(Kingdom), "Leader"), nameof(Ruler));
            Patch(AccessTools.PropertyGetter(typeof(Hero), "Name"), nameof(HeroName));
            Patch(AccessTools.Method(typeof(Kingdom), "IsAtWarWith"), nameof(No));
            Patch(AccessTools.Method(type, "CanRefuseRestitution"), nameof(CanRefuse));
            Patch(AccessTools.Method(type, "FindRestitutionFief"), nameof(NoFief));
            Patch(AccessTools.Method(type, "GetRestitutionPact"), nameof(Pact));
            Patch(AccessTools.Method(type, "RefreshRestitutionDemand"), nameof(Yes));
            Patch(AccessTools.Method(type, "IsPlayerRestitutionRuler"), nameof(Yes));
            Patch(AccessTools.Method(type, "ReturnRestitutionFiefs"), nameof(ReturnHoldings));
            Patch(AccessTools.Method(type, "OpenRestitutionWar"), nameof(OpenWar));

            var resolver = new CivilWarResolutionBehavior();
            var demand = new CivilWarRestitutionDemand { Rebel = rebel, Crown = crown, Occupier = occupier };
            demand.Holdings.Add(new WarScoreFiefSnapshotRecord("Barihal Castle", crown.StringId, "old_house", false, true));
            ((List<CivilWarRestitutionDemand>)AccessTools.Field(type, "_restitutionDemands").GetValue(resolver)).Add(demand);
            var show = AccessTools.Method(type, "ShowRestitutionDemand");
            void Open(HostagePactRecord currentPact = null)
            {
                _currentPact = currentPact;
                show.Invoke(resolver, new object[] { demand, currentPact, false });
            }
            void Submit(int index) => _inquiry.AffirmativeAction(new List<InquiryElement> { _inquiry.InquiryElements[index] });

            Open();
            check(_inquiry.IsExitShown && _inquiry.MinSelectableOptionCount == 1 && _inquiry.MaxSelectableOptionCount == 1
                && _inquiry.InquiryElements.Count == 2 && _inquiry.DescriptionText.Contains("threatens war"),
                "The fallback list requires an explicit answer and warns of war on the first screen");
            Submit(1);
            check(_shows == 1 && _wars == 1 && _warPact == null && _returns == 0,
                "A deliberate refusal starts war without a second popup");

            Open(pact);
            check(_inquiry.DescriptionText.Contains("pledge of peace will be broken") && _inquiry.DescriptionText.Contains("put to death"),
                "The opening demand discloses both the pact breach and the risk to hostages");
            _inquiry.NegativeAction(new List<InquiryElement>());
            check(_shows == 3 && _wars == 1 && _returns == 0 && !_inquiry.IsExitShown
                && _inquiry.DescriptionText.Contains("without your answer") && _inquiry.InquiryElements.Count == 2,
                "Escape opens the messenger's follow-up without choosing war or conceding the castle");
            Submit(0);
            check(_shows == 3 && _wars == 1 && _returns == 1, "An explicit return settles the demand without a second confirmation");

            Open(pact); Submit(1);
            check(_shows == 4 && _wars == 2 && _warPact == pact, "One submitted refusal passes the disclosed pact to the war declaration");
            Open(pact); _currentPact = null; Submit(1);
            check(_wars == 2 && _returns == 1, "An outdated refusal cannot start war after the pact changes");

            _canRefuse = false; Open();
            check(_inquiry.InquiryElements.Count == 1 && _inquiry.DescriptionText.Contains("no choice but to return"),
                "A protected diplomatic relationship only offers return");
            _inquiry.NegativeAction(null);
            check(_wars == 2 && _returns == 1 && !_inquiry.IsExitShown && _inquiry.InquiryElements.Count == 1,
                "Escape cannot hand over the holdings even when return is the only permitted answer");

            var native = Assembly.Load("TaleWorlds.MountAndBlade.GauntletUI");
            var manager = native.GetType("TaleWorlds.MountAndBlade.GauntletUI.GauntletQueryManager", true);
            var tick = AccessTools.DeclaredMethod(manager, "OnEarlyTick");
            var patch = type.Assembly.GetType("BellumCivile.Patches.RestitutionInquiryExitPatch", true);
            AccessTools.Method(patch, "Initialize").Invoke(null, null);
            var canExit = AccessTools.Method(patch, "CanExit");
            var exit = AccessTools.Method(patch, "HandleExit");
            bool AllowsExit() => (bool)canExit.Invoke(null, new object[] { null, _compactInquiry });
            void Escape() => exit.Invoke(null, new object[] { null, _compactInquiry });
            var instructions = PatchProcessor.GetCurrentInstructions(tick);
            check((bool)AccessTools.Property(patch, "IsAvailable").GetValue(null)
                && instructions.Count(i => i.Calls(canExit)) == 1 && instructions.Count(i => i.Calls(exit)) == 1,
                "The compact inquiry intercepts the native Exit hotkey without replacing the button callbacks");

            _canRefuse = true; _shows = _wars = _returns = _dismissals = 0;
            Open(pact);
            check(_compactInquiry.AffirmativeText == "Return the holdings" && _compactInquiry.NegativeText == "Refuse the demand"
                && _compactInquiry.Text.Contains("put to death") && AllowsExit(),
                "The two-button inquiry gives the hostage warning before the choice is made");
            _compactInquiry.NegativeAction();
            check(_wars == 1 && _warPact == pact && _shows == 1 && _dismissals == 0 && _returns == 0,
                "Clicking Refuse starts the correct war without opening a follow-up");
            Open(); Escape();
            check(_shows == 3 && _dismissals == 1 && _wars == 1 && _returns == 0 && !AllowsExit()
                && _compactInquiry.Text.Contains("without your answer") && _compactInquiry.IsNegativeOptionShown,
                "Escape opens the compact reminder, leaving both buttons available and disabling repeated Escape");
            Escape();
            _compactInquiry.AffirmativeAction();
            check(_shows == 3 && _dismissals == 1 && _wars == 1 && _returns == 1,
                "An explicit return from the reminder settles the demand; repeated Escape has no side effect");

            _canRefuse = false; Open(); Escape();
            check(!_compactInquiry.IsNegativeOptionShown && !AllowsExit() && _returns == 1 && _wars == 1,
                "The protected compact reminder only offers return, and Escape does not choose it");
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
            setCampaign.Invoke(null, new object[] { priorCampaign });
        }
    }
}
