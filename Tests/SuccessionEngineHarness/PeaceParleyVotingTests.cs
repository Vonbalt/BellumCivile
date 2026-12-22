using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using BellumCivile;
using BellumCivile.Behaviors;
using BellumCivile.UI.Parley;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

internal static class PeaceParleyVotingTests
{
    private sealed class Manager : ICampaignBehaviorManager
    {
        internal readonly List<CampaignBehaviorBase> Items = new List<CampaignBehaviorBase>();
        public T GetBehavior<T>() => Items.OfType<T>().FirstOrDefault();
        public IEnumerable<T> GetBehaviors<T>() => Items.OfType<T>();
        public void AddBehavior(CampaignBehaviorBase behavior) => Items.Add(behavior);
        public void RemoveBehavior<T>() where T : CampaignBehaviorBase => Items.RemoveAll(b => b is T);
        public void ClearBehaviors() => Items.Clear();
        public void InitializeCampaignBehaviors(IEnumerable<CampaignBehaviorBase> behaviors) => Items.AddRange(behaviors);
        public void LoadBehaviorData() { }
        public void RegisterEvents() { }
    }

    private static Campaign _campaign;
    private static Kingdom _winner, _loser, _playerRealm;
    private static Kingdom _client;
    private static ClientKingdomBehavior _clients;
    private static bool _atWar, _nativeVeto;
    private static Kingdom _peaceFirst, _peaceSecond;
    private static Clan _player, _winnerRuler, _loserRuler, _winnerNoble, _loserNoble;
    private static readonly Dictionary<Clan, float> Balances = new Dictionary<Clan, float>();
    private static TreatyProposalRecord _proposal;
    private static bool _winnerAccepts, _loserAccepts, _storyBlocked, _realmsAvailable;
    private static float? _winnerRulerWill;
    private static bool _eligibleWhite, _cancelAtSettlement;
    private static float _roll;
    private static int _rolls;
    private static int _closed, _applied, _consequences, _playerCharges, _evaluations;
    private static string _outcomeTitle, _outcomeBody;
    private static T Blank<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));
    private static bool Campaign(ref Campaign __result) { __result = _campaign; return false; }
    private static bool Player(ref Clan __result) { __result = _player; return false; }
    private static bool Realm(ref Kingdom __result) { __result = _playerRealm; return false; }
    private static bool Ruler(Kingdom __instance, ref Clan __result)
    { __result = __instance == _winner ? _winnerRuler : _loserRuler; return false; }
    private static bool Resolve(string kingdomId, ref Kingdom __result)
    { __result = kingdomId == "voting_one" ? _winner : kingdomId == "voting_two" ? _loser : null; return false; }
    private static bool All(ref MBReadOnlyList<Kingdom> __result)
    {
        var kingdoms = new List<Kingdom> { _winner, _loser };
        if (_client != null) kingdoms.Add(_client);
        __result = new MBReadOnlyList<Kingdom>(kingdoms);
        return false;
    }
    private static bool Clients(ref ClientKingdomBehavior __result) { __result = _clients; return false; }
    private static bool AtWar(ref bool __result) { __result = _atWar; return false; }
    private static bool MakePeace(IFaction __0, IFaction __1)
    {
        if (!BellumPeaceResolutionContext.IsBellumPeaceResolution)
            throw new InvalidOperationException("Unprotected peace action");
        _peaceFirst = (Kingdom)__0;
        _peaceSecond = (Kingdom)__1;
        if (!_nativeVeto)
        {
            _atWar = false;
            _campaign.GetCampaignBehavior<WarScoreBehavior>().GetActiveWar(_peaceFirst, _peaceSecond).MarkEnded(100);
        }
        return false;
    }
    private static bool Name(Kingdom __instance, ref TextObject __result)
    { __result = new TextObject(__instance.StringId); return false; }
    private static bool Balance(Clan __instance, ref float __result)
    { __result = Balances[__instance]; return false; }
    private static bool Spend(Clan clan, float amount)
    {
        Balances[clan] += amount;
        if (clan == _player && amount < 0) _playerCharges++;
        return false;
    }
    private static bool No(ref bool __result) { __result = false; return false; }
    private static bool Yes(ref bool __result) { __result = true; return false; }
    private static bool FilingCost(ref int __result) { __result = 100; return false; }
    private static bool White(ref bool __result) { __result = _eligibleWhite; return false; }
    private static bool Roll(ref float __result) { _rolls++; __result = _roll; return false; }
    private static bool Zero(ref float __result) { __result = 0; return false; }
    private static bool Story(ref bool __result) { __result = _storyBlocked; return false; }
    private static bool Available(ref bool __result) { __result = _realmsAvailable; return false; }
    private static bool Now(ref CampaignTime __result) { __result = CampaignTime.Days(100); return false; }
    private static bool Days(ref double __result) { __result = 100; return false; }
    private static bool Draft(TreatyProposalRecord proposal)
    { proposal.ReplaceTerms(new[] { new TreatyTermRecord(TreatyTermType.WhitePeace, 0) }); return false; }
    private static bool Eligible(Kingdom kingdom, ref IEnumerable<Clan> __result)
    {
        _evaluations++;
        var clans = kingdom == _winner ? new[] { _winnerRuler, _winnerNoble } : new[] { _loserRuler, _loserNoble };
        __result = kingdom == _playerRealm ? clans.Concat(new[] { _player }) : clans;
        return false;
    }
    private static bool Snapshot(Clan sponsor, int filingCost, ref TreatyCouncilSnapshot __result)
    {
        float Will(Clan clan)
        {
            if (clan == _winnerRuler && _winnerRulerWill.HasValue)
                return _winnerRulerWill.Value;
            bool accepts = clan == _winnerRuler || clan == _winnerNoble ? _winnerAccepts : _loserAccepts;
            return accepts ? 0f : 99f;
        }
        var rows = Balances.Select(pair => new TreatyCouncilClanSnapshot(pair.Key.StringId, Will(pair.Key),
            100f, pair.Value - (pair.Key == sponsor ? filingCost : 0), 0, 0)).ToArray();
        __result = (TreatyCouncilSnapshot)AccessTools.Constructor(typeof(TreatyCouncilSnapshot),
            new[] { typeof(IEnumerable<TreatyCouncilClanSnapshot>) }).Invoke(new object[] { rows });
        return false;
    }
    private static bool Apply(WarScoreRecord war, TreatyProposalRecord proposal, ref bool __result)
    {
        if (_cancelAtSettlement)
        {
            proposal.SetState(TreatyProposalState.Cancelled, "late cancellation", 100);
            war.EndParley();
            __result = false;
            return false;
        }
        _applied++;
        proposal.SetState(TreatyProposalState.Applied, "test settlement", 100);
        war.EndParley();
        __result = true;
        return false;
    }
    private static bool Consequences() { _consequences++; return false; }
    private static bool HideNotification() => false;
    private static bool Outcome(object outcome)
    {
        _outcomeTitle = (string)AccessTools.Property(outcome.GetType(), "Title").GetValue(outcome);
        _outcomeBody = (string)AccessTools.Property(outcome.GetType(), "Description").GetValue(outcome);
        return false;
    }

    internal static void Run(Action<bool, string> check)
    {
        var harmony = new Harmony("bellum.test.parley_voting");
        void Patch(MethodBase method, string name)
        {
            if (method == null) throw new MissingMethodException(name);
            harmony.Patch(method, prefix: new HarmonyMethod(typeof(PeaceParleyVotingTests), name));
        }
        var assembly = typeof(ForeignTreatyBehavior).Assembly;
        var treaties = new ForeignTreatyBehavior();
        var scores = new WarScoreBehavior();
        _campaign = Blank<Campaign>();
        var manager = new Manager(); manager.AddBehavior(treaties); manager.AddBehavior(scores);
        _campaign.AddCampaignBehaviorManager(manager);
        _winner = Blank<Kingdom>(); _winner.StringId = "voting_one";
        _loser = Blank<Kingdom>(); _loser.StringId = "voting_two";
        Clan House(string id) { var clan = Blank<Clan>(); clan.StringId = id; return clan; }
        _player = House("player"); _winnerRuler = House("ruler_one"); _loserRuler = House("ruler_two");
        _winnerNoble = House("noble_one"); _loserNoble = House("noble_two");
        var proposals = (List<TreatyProposalRecord>)AccessTools.Field(typeof(ForeignTreatyBehavior), "_proposals").GetValue(treaties);
        var wars = (List<WarScoreRecord>)AccessTools.Field(typeof(WarScoreBehavior), "_wars").GetValue(scores);
        WarScoreRecord Setup(bool playerWins = true)
        {
            _playerRealm = playerWins ? _winner : _loser;
            _closed = _applied = _consequences = _playerCharges = _evaluations = 0;
            _outcomeTitle = _outcomeBody = null;
            _storyBlocked = false; _realmsAvailable = true;
            _winnerAccepts = _loserAccepts = false;
            _winnerRulerWill = null;
            _eligibleWhite = _cancelAtSettlement = false;
            _roll = 1f; _rolls = 0;
            Balances.Clear();
            foreach (var clan in new[] { _player, _winnerRuler, _loserRuler, _winnerNoble, _loserNoble })
                Balances[clan] = 1000;
            // The existing 100-influence initiation charge has already been paid when voting begins.
            Balances[_player] = 900;
            var war = new WarScoreRecord("voting_one|voting_two", "voting_one", "voting_two", 0, null);
            war.BeginParley(false, 100);
            wars.Clear(); wars.Add(war);
            _proposal = new TreatyProposalRecord(war.WarKey, _winner.StringId, _loser.StringId,
                _winner.StringId, 100, 0, false);
            _proposal.AddTerm(new TreatyTermRecord(TreatyTermType.WhitePeace, 0));
            proposals.Clear(); proposals.Add(_proposal);
            return war;
        }
        PeaceParleyVM View()
        {
            var vm = Blank<PeaceParleyVM>();
            AccessTools.Field(typeof(PeaceParleyVM), "_proposal").SetValue(vm, _proposal);
            AccessTools.Field(typeof(PeaceParleyVM), "_closeAction").SetValue(vm, (Action)(() => _closed++));
            vm.IsPlayerVassal = true;
            return vm;
        }
        try
        {
            Patch(AccessTools.PropertyGetter(typeof(Campaign), "Current"), nameof(Campaign));
            Patch(AccessTools.PropertyGetter(typeof(Clan), "PlayerClan"), nameof(Player));
            Patch(AccessTools.PropertyGetter(typeof(Clan), "Influence"), nameof(Balance));
            Patch(AccessTools.Method(typeof(ChangeClanInfluenceAction), "Apply"), nameof(Spend));
            Patch(AccessTools.Method(typeof(WarPeaceRevampBehavior), "GetPlayerPoliticalKingdom"), nameof(Realm));
            Patch(AccessTools.PropertyGetter(typeof(Kingdom), "RulingClan"), nameof(Ruler));
            Patch(AccessTools.PropertyGetter(typeof(Kingdom), "All"), nameof(All));
            Patch(AccessTools.PropertyGetter(typeof(Kingdom), "Name"), nameof(Name));
            Patch(AccessTools.Method(typeof(ForeignTreatyBehavior), "ResolveKingdom"), nameof(Resolve));
            Patch(AccessTools.Method(typeof(ForeignTreatyBehavior), "IsTreatyRealmAvailable"), nameof(Available));
            Patch(AccessTools.Method(typeof(ForeignTreatyBehavior), "IsAiOnlyWar"), nameof(No));
            Patch(AccessTools.Method(typeof(ForeignTreatyBehavior), "DraftAiTerms"), nameof(Draft));
            Patch(AccessTools.Method(typeof(TreatyRatificationService), "GetEligibleClans"), nameof(Eligible));
            Patch(AccessTools.Method(typeof(TreatyCouncilSnapshot), "Capture"), nameof(Snapshot));
            Patch(AccessTools.Method(typeof(ForeignTreatyBehavior), "ApplyTreatyCore"), nameof(Apply));
            Patch(AccessTools.Method(typeof(ForeignTreatyBehavior), "ApplyFinalCouncilConsequences"), nameof(Consequences));
            Patch(AccessTools.Method(typeof(ForeignTreatyBehavior), "ShowTreatyRejectedMessage"), nameof(HideNotification));
            Patch(AccessTools.Method(assembly.GetType("BellumCivile.NpcInfluenceBudgetService", true), "GetProtectedReserve"), nameof(Zero));
            Patch(AccessTools.Method(assembly.GetType("BellumCivile.StorylineWarProtectionHelper", true), "IsPeaceBlocked"), nameof(Story));
            Patch(AccessTools.Method(typeof(WarScoreBehavior), "IsMutualWhitePeaceEligible"), nameof(White));
            Patch(AccessTools.PropertyGetter(typeof(CampaignTime), "Now"), nameof(Now));
            Patch(AccessTools.PropertyGetter(typeof(CampaignTime), "ToDays"), nameof(Days));
            Patch(AccessTools.Method(typeof(PeaceParleyVM), "ShowTreatyOutcomeInquiry"), nameof(Outcome));

            Patch(AccessTools.Method(typeof(WarPeaceRevampBehavior), "IsRevampEnabled"), nameof(Yes));
            Patch(AccessTools.PropertyGetter(typeof(MBRandom), "RandomFloat"), nameof(Roll));
            Patch(AccessTools.Method(typeof(MakePeaceKingdomDecision), "GetProposalInfluenceCost"), nameof(FilingCost));
            var file = AccessTools.Method(assembly.GetType("BellumCivile.Patches.NpcKingdomDecisionProposalBudgetPatch", true), "Prefix");
            WarScoreRecord Start()
            {
                var war = Setup();
                war.EndParley(); proposals.Clear();
                _eligibleWhite = true;
                _loserAccepts = true;
                return war;
            }
            bool File(bool foreign = false, bool mirror = false)
            {
                var decision = Blank<MakePeaceKingdomDecision>();
                AccessTools.Field(typeof(KingdomDecision), "_kingdom").SetValue(decision, foreign ? _loser : _winner);
                AccessTools.Field(typeof(KingdomDecision), "<ProposerClan>k__BackingField")
                    .SetValue(decision, foreign ? _loserNoble : _winnerNoble);
                AccessTools.Field(typeof(MakePeaceKingdomDecision), "FactionToMakePeaceWith").SetValue(decision, foreign ? _winner : _loser);
                AccessTools.Field(typeof(MakePeaceKingdomDecision), "_isProposedByOpponent").SetValue(decision, mirror);
                return (bool)file.Invoke(null, new object[] { decision, mirror });
            }
            bool Queue(WarScoreRecord war) => treaties.TryQueueAiParley(war, false, true, "test", _winner, out _);
            var blocked = Start();
            _winnerAccepts = true; _loserAccepts = false;
            check(!File() && !blocked.ParleyPending && proposals.Count == 0 && Balances[_winnerNoble] == 1000
                && _rolls == 0, "Hostile opponent blocks the native motion before its filing charge");
            _loserAccepts = true;
            check(!File() && !Queue(blocked) && _evaluations == 2, "Deferred motions cannot retry through another route");
            check(treaties.TryQueuePlayerParley(blocked, false, true, "manual", out _),
                "Deliberate player initiative remains available during automatic deferral");

            var fee = Start();
            _winnerRulerWill = 50;
            Balances[_winnerNoble] = 200;
            Balances[_player] = 150;
            check(File() && Balances[_winnerNoble] == 100 && Queue(fee) && _rolls == 0,
                "The filing fee reduces the sponsor's forecast opposition from 150 to 75, letting the player's 150 carry the vote");

            var opposed = Start();
            _winnerAccepts = true;
            Balances[_winnerRuler] = 0;
            check(Queue(opposed) && treaties.TrySetPlayerVote(proposals.Single().ProposalId, TreatyCouncilVoteStance.Nay, 150, out _)
                && treaties.TrySignPlayerParley(proposals.Single().ProposalId, out _)
                && proposals.Single().State == TreatyProposalState.Rejected && Balances[_player] == 825,
                "The player can still stop a forecast peace with a full-strength vote and pay half on refusal");

            var decisive = Start();
            _winnerRulerWill = 0f;
            Balances[_winnerRuler] = 25;
            Balances[_player] = 150;
            check(Queue(decisive) && !proposals.Single().PlayerVoteSubmitted && _rolls == 0,
                "A 150 vote can tie the council and let the ruler afford the deciding override without committing the player");
            var insufficient = Start();
            _winnerRulerWill = 0f;
            Balances[_winnerRuler] = 25;
            Balances[_player] = 149;
            check(!Queue(insufficient) && _rolls == 0, "An unaffordable 150 pledge cannot rescue a hopeless draft");
            foreach (int balance in new[] { 324, 325 })
            {
                var veto = Start();
                _winnerAccepts = true; _winnerRulerWill = 99;
                Balances[_winnerRuler] = balance;
                check(Queue(veto) == (balance < 325) && _rolls == 0,
                    "Only an affordable sovereign veto against the player's strongest pledge blocks the draft: " + balance);
            }

            foreach (float roll in new[] { 0.099f, 0.10f })
            {
                var close = Start();
                Balances[_player] = 0;
                Balances[_winnerNoble] = 25;
                _roll = roll;
                bool allowed = File(foreign: true);
                check(allowed == (roll < .1f) && _rolls == 1 && !close.ParleyPending
                    && Balances[_loserNoble] == (allowed ? 900 : 1000),
                    "One close court gets one ten-percent chance before a foreign courier is paid for: " + roll);
                if (!allowed) continue;
                _roll = 1f;
                check(File(mirror: true) && treaties.TryQueueAiParley(close, false, true, "courier", _loser, out _)
                    && proposals.Count == 1 && _rolls == 1 && _evaluations == 2 && Balances[_loserNoble] == 900,
                    "The mirrored courier reuses the approved draft and does not charge or roll again");
                AccessTools.Method(typeof(ForeignTreatyBehavior), "ResolvePendingParley")
                    .Invoke(treaties, new object[] { close, proposals.Single(), true });
                check(proposals.Single().State == TreatyProposalState.Rejected && Balances[_winnerNoble] == 12.5f
                    && Balances[_loserNoble] == 825 && _playerCharges == 0,
                    "Unattended refusal spends half on both sides, preserving the full filing charge");
            }
            var bothClose = Start();
            _loserAccepts = false;
            Balances[_player] = 0;
            Balances[_winnerNoble] = Balances[_loserNoble] = 25;
            _roll = 0;
            check(!Queue(bothClose) && _rolls == 0, "Two hostile courts never receive a speculative roll");
            Setup();
            _winnerAccepts = _loserAccepts = _cancelAtSettlement = true;
            treaties.TrySetPlayerVote(_proposal.ProposalId, TreatyCouncilVoteStance.Yay, 150, out _);
            treaties.TrySignPlayerParley(_proposal.ProposalId, out _);
            check(_proposal.State == TreatyProposalState.Cancelled && _playerCharges == 0
                && Balances[_winnerNoble] == 1000 && Balances[_loserNoble] == 1000,
                "Cancellation at the final handover leaves both councils uncharged");

            foreach (bool majorityAccepts in new[] { false, true })
            foreach (int available in new[] { 0, 150, 174, 175 })
            {
                var war = Setup();
                _winnerAccepts = majorityAccepts;
                _loserAccepts = true;
                _winnerRulerWill = majorityAccepts ? 70f : 0f;
                Balances[_winnerRuler] = available;
                treaties.TrySetPlayerVote(_proposal.ProposalId, TreatyCouncilVoteStance.Abstain, 0, out _);
                var council = treaties.EvaluateCouncil(war, _proposal, _winner, true);
                var ruler = council.Members.Single(m => m.Clan == _winnerRuler);
                bool accepts = treaties.WouldCouncilAccept(_winner, council, false, false, out bool usesOverride);
                bool canOverride = available >= 175;
                string label = $"majorityAccepts={majorityAccepts}; available={available}";
                check(ruler.InfluenceCommitment == 0
                    && ruler.Stance == (majorityAccepts ? TreatyCouncilVoteStance.Nay : TreatyCouncilVoteStance.Yay)
                    && council.Participation == 150 && council.VotingCapacity == 300 && council.IsRatified == majorityAccepts,
                    "Sovereign retains a preference but has no ordinary vote or voting capacity: " + label);
                check(usesOverride == canOverride && accepts == (majorityAccepts != canOverride)
                    && Balances[_winnerRuler] == available, "Preview honors the vassal margin without charging: " + label);
                View().ExecuteSignTreaty();
                check(_proposal.State == (accepts ? TreatyProposalState.Applied : TreatyProposalState.Rejected)
                    && Balances[_winnerRuler] == available - (canOverride ? 175 : 0)
                    && Balances[_winnerNoble] == (accepts ? 850 : 925) && Balances[_loserRuler] == 1000
                    && Balances[_loserNoble] == (accepts ? 850 : 925),
                    "Actual overrides cost the full amount; both councils pay half on rejection: " + label);
            }

            // At day 100 these enthusiasm levels give treaty assessments of -19.5 and -20.
            foreach (float enthusiasm in new[] { 59f, 60f })
            {
                Setup();
                _winnerAccepts = _loserAccepts = true;
                _winnerRulerWill = enthusiasm;
                treaties.TrySetPlayerVote(_proposal.ProposalId, TreatyCouncilVoteStance.Abstain, 0, out _);
                View().ExecuteSignTreaty();
                bool veto = enthusiasm == 60f;
                check(_proposal.State == (veto ? TreatyProposalState.Rejected : TreatyProposalState.Applied)
                    && Balances[_winnerRuler] == (veto ? 825 : 1000),
                    "A funded sovereign yields for free until opposition reaches the veto threshold: " + enthusiasm);
            }

            foreach (bool playerWins in new[] { false, true })
            foreach (bool winnerAccepts in new[] { false, true })
            foreach (bool loserAccepts in new[] { false, true })
            foreach (var stance in new[] { TreatyCouncilVoteStance.Yay, TreatyCouncilVoteStance.Nay, TreatyCouncilVoteStance.Abstain })
            foreach (int amount in stance == TreatyCouncilVoteStance.Abstain ? new[] { 0 } : new[] { 25, 75, 150 })
            {
                var war = Setup(playerWins);
                _winnerAccepts = winnerAccepts;
                _loserAccepts = loserAccepts;
                bool accept = winnerAccepts && loserAccepts;
                check(treaties.TrySetPlayerVote(_proposal.ProposalId, stance, amount, out _)
                    && Balances[_player] == 900, "Choosing a commitment records but does not spend it: " + stance + " " + amount);
                View().ExecuteSignTreaty();
                string label = "playerWins=" + playerWins + "; winnerAccepts=" + winnerAccepts
                    + "; loserAccepts=" + loserAccepts + "; vote=" + stance + "; amount=" + amount;
                check(_proposal.State == (accept ? TreatyProposalState.Applied : TreatyProposalState.Rejected)
                    && _closed == 1 && !war.ParleyPending && _evaluations == 2, "Manual white peace reaches both councils and closes normally: " + label);
                float expectedBalance = 900 - amount * (accept ? 1f : 0.5f);
                check(Balances[_player] == expectedBalance && _playerCharges == (amount == 0 ? 0 : 1)
                    && _proposal.PlayerInfluenceSpent == (amount > 0), "Actual commitment spending is exact, including rejection and free abstention: " + label);
                check(_applied == (accept ? 1 : 0) && _consequences == 1
                    && _outcomeTitle == (accept ? "Peace Treaty Ratified" : "Peace Treaty Rejected")
                    && !_outcomeBody.Contains("ceased to exist"), "Correct outcome replaces the false invalidation message: " + label);
                check(!treaties.TrySignPlayerParley(_proposal.ProposalId, out _)
                    && Balances[_player] == expectedBalance && _consequences == 1,
                    "Repeated finalization cannot charge or apply consequences twice: " + label);
            }

            foreach (string failure in new[] { "quest", "realm", "balance", "empty", "repaired" })
            {
                var war = Setup();
                treaties.TrySetPlayerVote(_proposal.ProposalId, TreatyCouncilVoteStance.Yay, 150, out _);
                if (failure == "quest") _storyBlocked = true;
                if (failure == "realm") _realmsAvailable = false;
                if (failure == "balance") AccessTools.Field(typeof(WarScoreRecord), "_score").SetValue(war, -20f);
                if (failure == "empty") _proposal.ReplaceTerms(Array.Empty<TreatyTermRecord>());
                if (failure == "repaired") _proposal.AddTerm(new TreatyTermRecord(TreatyTermType.ConcedeDefeat, 10));
                View().ExecuteSignTreaty();
                check(_proposal.State == TreatyProposalState.Cancelled && _closed == 1 && !war.ParleyPending
                    && Balances[_player] == 900 && _playerCharges == 0 && !_proposal.PlayerInfluenceSpent
                    && _evaluations == 0 && _applied == 0 && _consequences == 0,
                    "Real invalidation or unreviewed fallback stays free of vote and treaty effects: " + failure);
                check(_outcomeBody.Contains("ceased to exist") == (failure == "realm"),
                    "Cancellation wording only claims a lost war/realm for that actual failure: " + failure);
            }
            foreach (bool zeroCommitment in new[] { false, true })
            {
                var war = Setup();
                if (zeroCommitment) treaties.TrySetPlayerVote(_proposal.ProposalId, TreatyCouncilVoteStance.Yay, 0, out _);
                check(!treaties.TrySignPlayerParley(_proposal.ProposalId, out _)
                    && _proposal.State == TreatyProposalState.ParleyPending && war.ParleyPending
                    && Balances[_player] == 900 && _evaluations == 0,
                    "Manual exception still requires a submitted valid response: zeroCommitment=" + zeroCommitment);
            }
            var automaticWar = Setup();
            treaties.TrySetPlayerVote(_proposal.ProposalId, TreatyCouncilVoteStance.Yay, 150, out _);
            AccessTools.Method(typeof(ForeignTreatyBehavior), "ResolvePendingParley")
                .Invoke(treaties, new object[] { automaticWar, _proposal, true });
            check(_proposal.State == TreatyProposalState.Cancelled && _playerCharges == 0 && _evaluations == 0
                && !automaticWar.ParleyPending, "Automatic resolution cannot inherit the manual exception from a saved player vote");

            foreach (var reason in new[] {
                Tuple.Create("the council-controlled white peace no longer meets mutual peace eligibility", "automatic settlement"),
                Tuple.Create("the promised hostage could not be delivered", "hostage could not be delivered"),
                Tuple.Create("unknown future cancellation", "current circumstances") })
            {
                Setup();
                _proposal.SetState(TreatyProposalState.Cancelled, reason.Item1);
                object inquiry = AccessTools.Method(typeof(PeaceParleyVM), "BuildTreatyOutcomeInquiry").Invoke(View(), new object[] { false });
                string body = (string)AccessTools.Property(inquiry.GetType(), "Description").GetValue(inquiry);
                check(body.Contains(reason.Item2) && !body.Contains("ceased to exist"), "Cancellation reports its real reason safely: " + reason.Item1);
            }

            // Run the console route through real treaty settlement, standing in only for the engine's peace event.
            harmony.Unpatch(AccessTools.Method(typeof(ForeignTreatyBehavior), "ApplyTreatyCore"), HarmonyPatchType.Prefix, harmony.Id);
            Patch(AccessTools.Method(typeof(ForeignTreatyBehavior), "ShowTreatyAcceptedMessage"), nameof(HideNotification));
            Patch(AccessTools.Method(typeof(Kingdom), "IsAtWarWith"), nameof(AtWar));
            Patch(AccessTools.Method(typeof(MakePeaceAction), "Apply"), nameof(MakePeace));
            Patch(AccessTools.PropertyGetter(typeof(ClientKingdomBehavior), "Instance"), nameof(Clients));
            string Force(params string[] args) => CheatCommands.ForcePeace(args.ToList());
            string Direct() => Force("voting_two", "|", "voting_one");
            _atWar = true;
            var active = Setup();
            check(Force("voting_one").StartsWith("Usage:") && Force("voting_one", "|", "voting_one").StartsWith("Error:")
                && Force("voting", "|", "voting_two").Contains("ambiguous"), "Force peace requires two distinct unambiguous realms");
            _storyBlocked = true;
            check(Direct().StartsWith("Error:") && active.ParleyPending && _proposal.State == TreatyProposalState.ParleyPending,
                "A protected quest war retains its pending vote");
            _storyBlocked = false;
            foreach (var kind in new[] { WarScoreConflictType.CivilWar, WarScoreConflictType.ClaimFeud })
            {
                wars[0] = new WarScoreRecord(active.WarKey, "voting_one", "voting_two", 0, null, kind);
                check(Direct().StartsWith("Error:") && wars[0].IsActive && _peaceFirst == null,
                    "Force peace does not settle internal conflict: " + kind);
            }
            active = Setup();
            _proposal.SetPlayerVote(TreatyCouncilVoteStance.Nay, 150);
            var other = new TreatyProposalRecord("other|war", "other", "war", "other", 100, 0, false);
            proposals.Add(other);
            check(Direct().StartsWith("White peace") && !active.IsActive && !active.ParleyPending
                && _peaceFirst == _winner && _peaceSecond == _loser && !BellumPeaceResolutionContext.IsBellumPeaceResolution,
                "A reversed console pair reaches Bellum settlement despite no mutual exhaustion");
            check(_proposal.State == TreatyProposalState.Cancelled && other.State == TreatyProposalState.ParleyPending
                && proposals.Last().State == TreatyProposalState.Applied && proposals.Last().IsExplicitWhitePeace
                && _evaluations == 0 && _consequences == 0 && _playerCharges == 0 && Balances[_player] == 900,
                "Only this war's pending vote is cancelled and no influence is spent");
            check(Direct().StartsWith("Error:") && proposals.Count == 3, "Repeat command cannot create another treaty");
            _atWar = true;
            _nativeVeto = true;
            active = Setup();
            check(Direct().StartsWith("Error:") && active.IsActive && active.ParleyPending
                && proposals.Single().State == TreatyProposalState.ParleyPending,
                "A vetoed peace action leaves the pending vote intact without recording a treaty");
            _nativeVeto = false;
            _client = Blank<Kingdom>(); _client.StringId = "voting_client";
            _clients = new ClientKingdomBehavior();
            ((List<ClientKingdomRecord>)AccessTools.Field(typeof(ClientKingdomBehavior), "_clients").GetValue(_clients))
                .Add(new ClientKingdomRecord("voting_client", "voting_one", 0, true, 0));
            active = Start();
            active.SetOccupationScore(-50);
            check(Force("voting_client", "|", "voting_two").StartsWith("White peace") && !active.IsActive
                && _peaceFirst == _loser && _peaceSecond == _winner && proposals.Single().WarKey == active.WarKey,
                "A client request settles the principal conflict and respects the defender's lead");
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id); Balances.Clear(); _campaign = null;
            _client = _peaceFirst = _peaceSecond = null;
            _clients = null;
            _nativeVeto = false;
        }
    }
}
