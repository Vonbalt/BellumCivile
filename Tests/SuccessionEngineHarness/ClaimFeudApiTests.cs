using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using BellumCivile;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.Core;
using TaleWorlds.Library;

internal static partial class ClaimFeudCooldownTests
{
    private static int _judgmentPrompts, _rulings, _playerResponses;
    private static MultiSelectionInquiryData _judgmentPrompt;
    private static Clan _defier;
    private static bool CaptureJudgment(MultiSelectionInquiryData __0)
    { _judgmentPrompts++; _judgmentPrompt = __0; return false; }
    private static bool CaptureRuling() { _rulings++; return false; }
    private static bool CapturePlayerResponse() { _playerResponses++; return false; }
    private static bool FeudPower(Clan __0, ref float __result)
    { __result = __0 == _defier ? 1000 : 0; return false; }

    private static void RunPetitionApiCases(Action<bool, string> check, Action<MethodBase, string> patch)
    {
        patch(AccessTools.PropertyGetter(typeof(Kingdom), "Clans"), nameof(Roster));
        patch(AccessTools.PropertyGetter(typeof(Hero), "Clan"), nameof(HeroHouse));
        patch(AccessTools.PropertyGetter(typeof(Hero), "Name"), nameof(Name));
        patch(AccessTools.PropertyGetter(typeof(Clan), "Name"), nameof(Name));
        patch(AccessTools.PropertyGetter(typeof(Hero), "IsAlive"), nameof(Yes));
        patch(AccessTools.Method(typeof(Hero), "GetRelation", new[] { typeof(Hero) }), nameof(ZeroInt));
        patch(AccessTools.Method(typeof(Hero), "GetTraitLevel"), nameof(ZeroInt));
        foreach (var trait in new[] { "Mercy", "Honor", "Valor", "Calculating" })
            patch(AccessTools.PropertyGetter(typeof(DefaultTraits), trait), nameof(Skip));
        patch(AccessTools.Method(typeof(RebellionPowerHelper), "CalculateClanPower"), nameof(FeudPower));
        patch(AccessTools.Method(typeof(MarriageAllianceHelper), "HasMarriageAlliance"), nameof(No));
        patch(AccessTools.Method(typeof(BellumCivileDebug), "Trace"), nameof(Skip));
        patch(AccessTools.Method(typeof(NotificationHelper), "ShowClaimFeudRuling"), nameof(CaptureRuling));
        patch(AccessTools.Method(typeof(MBInformationManager), "ShowMultiSelectionInquiry"), nameof(CaptureJudgment));
        patch(AccessTools.Method(typeof(ClaimFeudBehavior), "ShowPlayerRulingInquiry"), nameof(CapturePlayerResponse));
        patch(AccessTools.Method(typeof(RealmPeaceEnforcementBehavior), "GetRealmPreview"), nameof(Skip));

        void Setup()
        {
            Reset();
            _manager.Items.Add(new BellumIntegrationBehavior());
            _player = _crown;
            _defier = null;
            _judgmentPrompts = _rulings = _playerResponses = 0;
            _judgmentPrompt = null;
        }
        ClaimFeudRecord Start()
        {
            var feud = Record();
            feud.SetState(ClaimFeudState.Agitating);
            feud.RecordSupporters(0, 0, _claimant.StringId + "," + _other.StringId, _holder.StringId);
            return feud;
        }
        void Tick() { _day++; Call(_feuds, "OnDailyTick"); }
        ClaimFeudSnapshot Snapshot() => BellumIntegration.GetClaimFeuds(_realm).Single();
        bool Judge(string id, ClaimFeudVerdict verdict) =>
            BellumIntegration.TryJudgeClaimFeud(Heads[_crown], id, verdict, out _);

        Setup();
        check(!BellumIntegration.GetClaimFeuds(_realm).Any() && !Judge(_title.TitleId, ClaimFeudVerdict.UpholdClaimant),
            "An unpressed title claim is not a petition");
        check(Task.Run(() =>
        {
            try { BellumIntegration.GetClaimFeuds(_realm); return false; }
            catch (InvalidOperationException) { return true; }
        }).Result, "Campaign-thread guard applies to petitions");
        var record = Start();
        var before = Snapshot();
        check(before.Claimant == _claimant && before.Holder == _holder && before.Ruler == Heads[_crown]
            && before.TitleId == _title.TitleId && before.TitleName == "Test county"
            && before.ClaimantSupporters.SequenceEqual(new[] { _other }) && before.HolderSupporters.Count == 0,
            "Snapshot identifies the title and copies pledged houses without principals");
        record.RecordWithdrawal(_other.StringId);
        check(before.ClaimantSupporters.Count == 1 && Snapshot().ClaimantSupporters.Count == 0,
            "Changes to live support do not mutate a previous snapshot");
        check(!before.CanJudge && !Judge(before.Id, ClaimFeudVerdict.Abstain), "Intensity alone cannot create a hearing");
        record.SetState(ClaimFeudState.PetitionReady);
        record.SetPressure(80);
        check(!Judge(before.Id, ClaimFeudVerdict.Abstain), "The claimant's early petition threshold grants no external authority");
        record.SetPressure(100);
        check(!BellumIntegration.CanJudgeClaimFeud(Heads[_other], before.Id, out var reason) && reason != null
            && !Judge(before.Id, (ClaimFeudVerdict)4) && record.Judgment == ClaimFeudJudgment.None,
            "Non-rulers and attempts to enforce peace through the verdict API are rejected");
        PeaceTimers[_realm.StringId] = _day + 3;
        check(!Snapshot().CanJudge && !Judge(before.Id, ClaimFeudVerdict.UpholdHolder)
            && record.State == ClaimFeudState.PetitionReady, "Royal Peace blocks a verdict without mutating the feud");
        PeaceTimers.Clear();
        foreach (var stage in new[] { ClaimFeudState.Paused, ClaimFeudState.WarActive, ClaimFeudState.AwaitingPlayerResponse,
            ClaimFeudState.DefiedPendingWar, ClaimFeudState.Settled, ClaimFeudState.Resolved })
        {
            record.SetState(stage);
            check(!Judge(before.Id, ClaimFeudVerdict.Abstain), "Cannot judge at stage " + stage);
        }
        record.SetState(ClaimFeudState.PetitionReady);
        _title.SetDeFactoHolder(_other.StringId);
        check(!Judge(before.Id, ClaimFeudVerdict.UpholdClaimant), "A change of holder invalidates an old hearing");

        Setup();
        record = Start();
        int listeners = 0;
        bool accepted = false;
        BellumIntegration.ClaimFeudPetitionReady += p =>
        {
            listeners++;
            accepted = p.CanJudge && p.Stage == ClaimFeudState.PetitionReady
                && BellumIntegration.TryJudgeClaimFeud(p.Ruler, p.Id, ClaimFeudVerdict.UpholdClaimant, out _);
        };
        BellumIntegration.ClaimFeudPetitionReady += p => listeners++;
        Tick(); Tick();
        check(accepted && listeners == 1 && record.State == ClaimFeudState.Settled && _rulings == 1
            && _title.DeFactoHolderClanId == _claimant.StringId && _title.DeJureHolderClanId == _claimant.StringId
            && _judgmentPrompts == 0 && !Judge(record.IntegrationId, ClaimFeudVerdict.Abstain),
            "An accepted court verdict transfers the title once without a second listener or Bellum popup");

        Setup();
        record = Start();
        _defier = _holder;
        Tick();
        check(Judge(Snapshot().Id, ClaimFeudVerdict.UpholdClaimant) && record.State == ClaimFeudState.DefiedPendingWar
            && record.HolderResponse == ClaimFeudResponse.Defy && _title.DeFactoHolderClanId == _holder.StringId,
            "A defiant house keeps the title pending the normal war process");
        Tick();
        check(_judgmentPrompts == 0 && _rulings == 1 && !Snapshot().CanJudge, "Defiance cannot cause a second hearing");

        Setup();
        record = Start();
        int failures = 0;
        BellumIntegration.ClaimFeudPetitionReady += p => { failures++; throw new Exception("test bridge failure"); };
        Tick(); Tick(); Tick();
        check(failures == 1 && _judgmentPrompts == 1 && record.State == ClaimFeudState.AwaitingPlayerRulerJudgment
            && !Judge(record.IntegrationId, ClaimFeudVerdict.Abstain), "A failed listener leaves one normal popup, protected from late replies");
        _judgmentPrompt.AffirmativeAction(new List<InquiryElement> { _judgmentPrompt.InquiryElements[1] });
        check(record.Judgment == ClaimFeudJudgment.UpholdHolder && record.State == ClaimFeudState.Settled && _rulings == 1
            && _titles.GetStrongestActiveClaim(_claimant, _title)?.Strength == FeudalClaimStrength.Weak,
            "Bellum's own fallback still settles the title and weakens the claim");

        Setup();
        record = Start(); Tick(); Tick();
        _judgmentPrompt.NegativeAction(null);
        check(Snapshot().CanJudge && Judge(record.IntegrationId, ClaimFeudVerdict.Abstain),
            "A deferred petition may be heard at court instead");
        Tick();
        check(_judgmentPrompts == 1 && record.Judgment == ClaimFeudJudgment.Abstain && _rulings == 1,
            "Abstention consumes the deferred petition");

        Setup();
        record = Start(); Tick();
        var id = Snapshot().Id;
        var store = new Store();
        _feuds.SyncData(store);
        store.IsLoading = true;
        _feuds.SyncData(store);
        check(Snapshot().Id == id && Snapshot().CanJudge, "A pending occurrence retains its public ID through save/load");
        record = Records.Single();
        record.Reactivate(_realm.StringId, FeudalClaimStrength.Strong, 100, _day, "fixture", "repeat");
        Tick();
        check(Snapshot().Id != id && !Judge(id, ClaimFeudVerdict.UpholdClaimant)
            && Judge(Snapshot().Id, ClaimFeudVerdict.UpholdHolder), "The old verdict cannot target a reactivated dispute");

        Setup();
        record = Start();
        AccessTools.Field(typeof(ClaimFeudRecord), "_integrationId").SetValue(record, null);
        Tick();
        var legacy = Snapshot();
        check(!string.IsNullOrEmpty(legacy.Id) && legacy.Id == Snapshot().Id && Judge(legacy.Id, ClaimFeudVerdict.Abstain),
            "Existing saves without an occurrence ID still expose a usable petition");
        record.Reactivate(_realm.StringId, FeudalClaimStrength.Strong, 100, _day, "fixture", "repeat");
        Tick();
        check(!Judge(legacy.Id, ClaimFeudVerdict.Abstain), "Legacy IDs cannot be used after reactivation");

        Setup();
        _player = _other;
        record = Start();
        BellumIntegration.ClaimFeudPetitionReady += p => { };
        Tick(); Tick();
        check(record.Judgment != ClaimFeudJudgment.None && _judgmentPrompts == 0 && _rulings == 1,
            "An unanswered petition falls back to the usual NPC ruler decision");

        Setup();
        _player = _holder;
        record = Start(); Tick();
        check(Judge(Snapshot().Id, ClaimFeudVerdict.UpholdClaimant) && _playerResponses == 1 && _judgmentPrompts == 0
            && record.State == ClaimFeudState.AwaitingPlayerResponse && record.HolderResponse == ClaimFeudResponse.None
            && !Snapshot().CanJudge, "A ruler's verdict never decides a player vassal's response for them");
    }
}
