using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;
using BellumCivile;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;

internal static class ClientCrownMotionTests
{
    private static ClientKingdomBehavior _clients;
    private static Kingdom _client, _overlord, _third;
    private static Hero _overlordRuler, _clientRuler;
    private static bool _hostile, _veto;
    private static int _endedAgreements;
    private static Func<Kingdom, Kingdom, DeclareWarAction.DeclareWarDetail, bool> _authorize;
    private static Dictionary<string, FeudalTitleRecord> _titles;
    private static bool War(ref bool __result) { __result = _hostile; return false; }
    private static bool Resolve(string kingdomId, ref Kingdom __result)
    { __result = kingdomId == "client" ? _client : kingdomId == "overlord" ? _overlord : null; return false; }
    private static bool Leader(Kingdom __instance, ref Hero __result)
    { __result = __instance == _overlord ? _overlordRuler : __instance == _client ? _clientRuler : null; return false; }
    private static bool Cleanup() { _endedAgreements++; return false; }
    private static bool ReadTitle(string titleId, ref FeudalTitleRecord __result)
    { _titles.TryGetValue(titleId, out __result); return false; }
    private static bool Skip() => false;
    private static bool Day(ref float __result) { __result = 100; return false; }
    private static bool Now(ref CampaignTime __result) { __result = CampaignTime.Days(100); return false; }
    private static bool Enabled(ref bool __result) { __result = true; return false; }
    private static bool Declare()
    {
        if (_authorize(_third, _client, DeclareWarAction.DeclareWarDetail.CausedByKingdomDecision)
            || _authorize(_overlord, _client, DeclareWarAction.DeclareWarDetail.Default))
            throw new Exception("Punitive authorization escaped its pair or action");
        if (!_authorize(_overlord, _client, DeclareWarAction.DeclareWarDetail.CausedByKingdomDecision)
            || _authorize(_overlord, _client, DeclareWarAction.DeclareWarDetail.CausedByKingdomDecision))
            throw new Exception("Punitive authorization must be consumed exactly once");
        if (!_veto) _hostile = true;
        return false;
    }

    internal static void Run(Action<bool, string> check)
    {
        var assembly = typeof(CourtClientMotionRecord).Assembly;
        var rules = assembly.GetType("BellumCivile.CourtClientMotionRules", true);
        object Rule(string name, params object[] args) => AccessTools.Method(rules, name).Invoke(null, args);
        check((double)Rule("IntegrationVoteDay", 184d, 84d) == 174d, "Integration votes near the end of the existing term");
        check((bool)Rule("HasNotice", 160d, 174d) && !(bool)Rule("HasNotice", 160.1d, 174d), "A late agenda cannot shorten the 14-day notice");
        check((bool)Rule("Integratable", 10d, 60) && !(bool)Rule("Integratable", 9.999d, 100)
            && !(bool)Rule("Integratable", 20d, 59), "Integration enforces both continuous tenure and close friendship");
        check((bool)Rule("Punishable", -60, 75f, true, false) && !(bool)Rule("Punishable", -59, 100f, true, false)
            && !(bool)Rule("Punishable", -100, 74.9f, true, false) && !(bool)Rule("Punishable", -100, 100f, false, false)
            && !(bool)Rule("Punishable", -100, 100f, true, true), "Punitive eligibility requires hostility, baseline desire, open preparations and an expired grace period");
        check((bool)Rule("HasEmergencyVoteWindow", 100d, 5, 109d) && !(bool)Rule("HasEmergencyVoteWindow", 100d, 5, 108d)
            && !(bool)Rule("HasEmergencyVoteWindow", 100d, 10, 109d) && (bool)Rule("HasEmergencyVoteWindow", 100d, 0, 104d),
            "Emergency motion reserves time for the configured deliberation, native ballot and result before preparations expire");
        double Urgency(float readiness, int fronts = 0, int mercy = 0, int calculating = 0, int valor = 0)
            => (double)Rule("EmergencyExpeditionChance", readiness, fronts, mercy, calculating, valor);
        check(Urgency(99f, mercy: -2, valor: 2) == 0 && Urgency(101f, mercy: -1) > Urgency(101f)
            && Urgency(101f, mercy: 1) < Urgency(101f), "Temperament cannot turn an unready client into a credible threat");
        check(Urgency(150f, calculating: 1) > Urgency(150f) && Urgency(101f, calculating: 1) < Urgency(101f)
            && Urgency(150f, fronts: 2, calculating: 1) < Urgency(150f, calculating: 1),
            "Calculating rulers react to strong threats but hesitate on marginal threats or with other fronts open");

        var canSetAside = AccessTools.Method(typeof(CourtAgendaBehavior), "CanSetAsideCrownAgenda");
        bool CanSetAside(CourtAgendaRecord agenda) => (bool)canSetAside.Invoke(null, new object[] { agenda });
        check(CanSetAside(new CourtAgendaRecord { State = CourtAgendaState.Announced }), "An announced unpaid policy can be set aside");
        foreach (var blocked in new[] {
            new CourtAgendaRecord { State = CourtAgendaState.Deliberating }, new CourtAgendaRecord { State = CourtAgendaState.Voting },
            new CourtAgendaRecord { State = CourtAgendaState.PursuingObjective }, new CourtAgendaRecord { State = CourtAgendaState.Crisis },
            new CourtAgendaRecord { State = CourtAgendaState.Announced, PaidInfluence = 100 },
            new CourtAgendaRecord { State = CourtAgendaState.Announced, SubstitutionInfluencePaid = 100 },
            new CourtAgendaRecord { State = CourtAgendaState.Announced, ObjectiveData = new CourtObjectiveRecord { Kind = "treason" } },
            new CourtAgendaRecord { State = CourtAgendaState.Announced, ObjectiveData = new CourtObjectiveRecord { Kind = "client_integration" } } })
            check(!CanSetAside(blocked), "An emergency does not displace committed or priority business: " + (blocked.ObjectiveData?.Kind ?? blocked.State.ToString()));
        int Lean(bool integration, FactionType type) => (int)Rule("FactionLean", integration, type);
        check(Lean(false, FactionType.Glory) > 0 && Lean(false, FactionType.Liberty) < 0 && Lean(false, FactionType.Nobility) == 0
            && Lean(true, FactionType.Liberty) > 0 && Lean(true, FactionType.Nobility) < 0 && Lean(true, FactionType.Glory) == 0,
            "Court allegiances favor the agreed motion without adding weights to a neutral faction");

        var opinionType = assembly.GetType("BellumCivile.CourtClientMotionOpinion", true);
        object Opinion(bool integration, float desire, float fiefs, float strength, int fronts) =>
            AccessTools.Method(opinionType, "Shared").Invoke(null, new object[] { integration, true, true, 70, desire, fiefs, strength, fronts });
        object ReadOpinion(object opinion, string property) => AccessTools.Property(opinionType, property).GetValue(opinion);
        void Weigh(object opinion, bool integration, FactionType faction, int relation, bool marriage) =>
            AccessTools.Method(opinionType, "AddVoterWeights").Invoke(opinion, new object[] { integration, faction, relation, marriage });
        var favorable = Opinion(true, 80f, 0f, 0f, 0);
        Weigh(favorable, true, FactionType.Liberty, 0, false);
        check(Math.Abs((float)ReadOpinion(favorable, "Support") - 73.8f) < .001f
            && (int)ReadOpinion(favorable, "Stance") == 1 && ReadOpinion(favorable, "Reason").ToString() == "Allegiance",
            "An integration supporter cites the strongest favorable reason even when resistance carries more weight on its own");
        var cautious = Opinion(false, 100f, 0f, .5f, 2);
        Weigh(cautious, false, FactionType.Liberty, 60, true);
        check(Math.Abs((float)ReadOpinion(cautious, "Support") - 13.75f) < .001f
            && (int)ReadOpinion(cautious, "Stance") == -1 && ReadOpinion(cautious, "Reason").ToString() == "OtherFronts",
            "An expedition opponent cites their strongest objection, using the same numeric weights as the ballot");
        var neutral = Activator.CreateInstance(opinionType, BindingFlags.NonPublic | BindingFlags.Instance, null, new object[] { 50f }, null);
        check((int)ReadOpinion(neutral, "Stance") == 0 && ReadOpinion(neutral, "Reason").ToString() == "None",
            "An evenly divided lord does not claim to favor either side");

        var h = new Harmony("bellum.test.client_crown_motions");
        void Patch(MethodBase method, string name) => h.Patch(method, prefix: new HarmonyMethod(typeof(ClientCrownMotionTests), name));
        T Blank<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));
        _clients = new ClientKingdomBehavior();
        _client = Blank<Kingdom>(); _client.StringId = "client";
        _overlord = Blank<Kingdom>(); _overlord.StringId = "overlord";
        _third = Blank<Kingdom>(); _third.StringId = "third";
        _overlordRuler = Blank<Hero>(); _clientRuler = Blank<Hero>();
        var record = new ClientKingdomRecord("client", "overlord", 100, true, 150, 200);
        check((float)AccessTools.Property(typeof(ClientKingdomRecord), "PairStartedDay").GetValue(record) == 200f
            && record.StartedDay == 100f, "Inherited clientage preserves its existing history but restarts tenure with a new overlord");
        var records = (List<ClientKingdomRecord>)AccessTools.Field(typeof(ClientKingdomBehavior), "_clients").GetValue(_clients);
        var motion = new CourtClientMotionRecord();
        void Set(string field, object value) => AccessTools.Field(typeof(CourtClientMotionRecord), field).SetValue(motion, value);
        Set("Client", _client); Set("Clientage", record); Set("OverlordRuler", _overlordRuler); Set("ClientRuler", _clientRuler); Set("Approved", true);
        MethodInfo authorization = AccessTools.Method(typeof(ClientKingdomBehavior), "TryAuthorizePunitiveDeclaration");
        _authorize = (a, b, d) => (bool)authorization.Invoke(_clients, new object[] { a, b, d });
        MethodInfo enact = AccessTools.Method(typeof(ClientKingdomBehavior), "TryDeclarePunitiveWar");
        bool Execute() => (bool)enact.Invoke(_clients, new object[] { _overlord, motion });
        var ticks = AccessTools.Field(typeof(CampaignTime), "TimeTicksPerDay");
        var oldTicks = ticks.GetValue(null);
        try
        {
            Patch(AccessTools.PropertyGetter(typeof(Kingdom), "Leader"), nameof(Leader));
            Patch(AccessTools.Method(typeof(Kingdom), "IsAtWarWith"), nameof(War));
            Patch(AccessTools.Method(typeof(ClientKingdomBehavior), "ResolveKingdom"), nameof(Resolve));
            Patch(AccessTools.Method(typeof(ClientKingdomBehavior), "EndProtectedAgreements"), nameof(Cleanup));
            Patch(AccessTools.Method(typeof(DeclareWarAction), "ApplyByKingdomDecision"), nameof(Declare));
            records.Add(record); _hostile = false; _veto = true; _endedAgreements = 0;
            check(!_authorize(_overlord, _client, DeclareWarAction.DeclareWarDetail.CausedByKingdomDecision)
                && !_clients.CanDeclareWar(_overlord, _client, out _), "Ordinary declarations cannot use the punitive exception");
            check(!Execute() && !_hostile && records.Contains(record) && _endedAgreements == 0,
                "A vetoed native declaration leaves clientage and both protected agreements intact");
            _veto = false;
            check(Execute() && _hostile && records.Count == 0 && _endedAgreements == 1,
                "Verified punitive hostility ends clientage and the protected agreements exactly once");
            check(!Execute() && _endedAgreements == 1, "Replaying an approved punitive motion cannot end the agreements twice");

            var titleType = typeof(FeudalTitleBehavior);
            Patch(AccessTools.Method(titleType, "GetTitle"), nameof(ReadTitle));
            Patch(AccessTools.Method(titleType, "RebuildRuntimeIndexes"), nameof(Skip));
            Patch(AccessTools.Method(titleType, "RemoveRedundantClaimsForHolder"), nameof(Skip));
            Patch(AccessTools.PropertyGetter(titleType, "CurrentDay"), nameof(Day));
            var titleBehavior = new FeudalTitleBehavior();
            var formerHouse = Blank<Clan>(); formerHouse.StringId = "old";
            var rulingHouse = Blank<Clan>(); rulingHouse.StringId = "new";
            var political = (Dictionary<string, string>)AccessTools.Field(titleType, "_currentRealmTitleByKingdomId").GetValue(titleBehavior);
            var historical = (Dictionary<string, string>)AccessTools.Field(titleType, "_historicalRealmSovereignTitleByKingdomId").GetValue(titleBehavior);
            var applyCrown = AccessTools.Method(titleType, "ApplyClientIntegrationCrown");
            var snapshot = AccessTools.Method(typeof(RealmUnionTitleRecord), "Capture");
            void VerifyRank(FeudalTitleType clientRank, FeudalTitleType overlordRank, bool transfer, bool promote)
            {
                var primary = new FeudalTitleRecord("original", "Existing Crown", overlordRank, "new", "new", "", "a", "overlord", 0, 0);
                var source = new FeudalTitleRecord("absorbed", "Client Crown", clientRank, "old", "old", "legal_parent", "b", "client", 0, 0);
                _titles = new Dictionary<string, FeudalTitleRecord> { [primary.TitleId] = primary, [source.TitleId] = source };
                var journal = new RealmUnionRecord { Source = _client, Destination = _overlord, PreviousHouse = formerHouse,
                    SurvivingHouse = rulingHouse, InheritedCrownId = source.TitleId, PrimaryCrownId = primary.TitleId,
                    Titles = new List<RealmUnionTitleRecord> { (RealmUnionTitleRecord)snapshot.Invoke(null, new object[] { source }) } };
                bool Apply() => (bool)applyCrown.Invoke(titleBehavior, new object[] { journal });
                check(Apply() && Apply() && source.DeFactoHolderClanId == (transfer ? "new" : "old")
                    && source.DeJureHolderClanId == source.DeFactoHolderClanId && source.ParentTitleId == "legal_parent"
                    && source.AssociatedKingdomId == "client" && historical["client"] == source.TitleId
                    && political["overlord"] == (promote ? source.TitleId : primary.TitleId)
                    && (transfer || source.DeFactoParentTitleId == primary.TitleId),
                    "Integration preserves legal geography and applies the rank rule for " + overlordRank + " absorbing " + clientRank);
            }
            VerifyRank(FeudalTitleType.Kingdom, FeudalTitleType.Duchy, true, true);
            VerifyRank(FeudalTitleType.Kingdom, FeudalTitleType.Kingdom, true, false);
            VerifyRank(FeudalTitleType.Kingdom, FeudalTitleType.Empire, false, false);

            var courtType = typeof(CourtAgendaBehavior);
            ticks.SetValue(null, 1000L);
            var court = new CourtAgendaBehavior();
            var agenda = new CourtAgendaRecord { Realm = _overlord, State = CourtAgendaState.Deliberating,
                VoteDate = CampaignTime.Days(174), ObjectiveData = new CourtObjectiveRecord {
                    Kind = "client_integration", DeadlineDay = 184, HasTermSnapshot = true } };
            AccessTools.Field(typeof(CourtAgendaRecord), "ClientMotion").SetValue(agenda, motion);
            ((List<CourtAgendaRecord>)AccessTools.Field(courtType, "_agendas").GetValue(court)).Add(agenda);
            Patch(AccessTools.PropertyGetter(typeof(CampaignTime), "Now"), nameof(Now));
            Patch(AccessTools.Method(typeof(WarPeaceRevampBehavior), "IsRevampEnabled"), nameof(Enabled));
            AccessTools.Method(courtType, "RecoverClientIntegrationPressure").Invoke(court, null);
            float Bonus(ClientKingdomRecord pair) => (float)AccessTools.Method(courtType, "ClientIntegrationDesireBonus")
                .Invoke(court, new object[] { _client, pair });
            Set("Approved", false);
            check(Bonus(record) == 25f && Bonus(new ClientKingdomRecord("client", "overlord", 100, true, 150)) == 0f,
                "Reloaded deliberation restores +25 only for the original clientage record");
            Set("Approved", true);
            check(Bonus(record) == 0f && agenda.VoteDate.ToDays == 174d,
                "Ratification ends the pressure without altering the saved vote date");
        }
        finally { h.UnpatchAll(h.Id); ticks.SetValue(null, oldTicks); _authorize = null; }
    }
}
