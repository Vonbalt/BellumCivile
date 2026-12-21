using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BellumCivile;
using BellumCivile.Behaviors;
using BellumCivile.WarPeace;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;
using TaleWorlds.Localization;

// Use the same two rulers, native agreements and captured dialogue callbacks as release.
internal static partial class ClientVoluntaryReleaseTests
{
    private static float _protectorStrength;
    private static int _opinion;
    private static CourtProtectionReach _reach;
    private static FaithAffinity _faith;
    private static Kingdom _third;
    private static bool SubmissionRealms(ref MBReadOnlyList<Kingdom> __result)
    { __result = new MBList<Kingdom> { _client, _overlord, _third }; return false; }
    private static bool SubmissionStrength(Kingdom __instance, ref float __result)
    { __result = __instance == _client ? 100 : _protectorStrength; return false; }
    private static bool SubmissionFiefs(ref MBReadOnlyList<Town> __result)
    { __result = new MBList<Town> { Blank<Town>() }; return false; }
    private static bool SubmissionReach(ref CourtProtectionReach __result) { __result = _reach; return false; }
    private static bool Opinion(ref int __result) { __result = _opinion; return false; }
    private static bool CompareFaith(string __0, Hero __1, ref FaithAffinity __result)
    {
        if (__0 != "court_faith" || __1 != _recipient) throw new Exception("Expected Tradition's faith and the foreign ruler");
        __result = _faith; return false;
    }

    private static void RunSubmission(Action<bool, string> check, Harmony h, ClientKingdomBehavior clients,
        Clan vassal, List<RelationMemoryRecord> memories, Manager manager, Kingdom third)
    {
        CourtProtectionScore Score(double own = 100, double other = 150, CourtProtectionReach reach = CourtProtectionReach.Land,
            bool lawful = false, bool allied = false, int opinion = 0, int valor = 0, int ambition = 0) =>
            CourtProtectionRules.PeacetimeScore(own, other, reach, lawful, allied, opinion, valor, ambition);
        check(Score().Total == 60 && Score().WouldAccept && !Score(other: 149).WouldAccept, "Neutral land neighbor accepts at the threshold");
        check(Score(reach: CourtProtectionReach.Maritime).Total == 58 && Score(lawful: true, allied: true).Total == 70,
            "Sea access, lawful overlordship and alliance affect the offer");
        check(Score(other: 100) == null && Score(own: double.NaN) == null && Score(reach: CourtProtectionReach.None) == null,
            "Invalid, unreachable and equal-strength protectors cannot accept");
        check(Score(own: 0, opinion: 100, valor: 2, ambition: 2).Total == 80
            && Score(opinion: -100, valor: -2, ambition: -2).Total == 45, "Power, relations and personality stay bounded");
        int Penalty(FactionType type, bool foreign = false, bool lawful = true) =>
            (int)Call(Clients, "SubmissionPenalty", null, type, foreign, lawful, FaithAffinity.Unknown);
        check(Penalty(FactionType.Glory) == -10 && Penalty(FactionType.Liberty) == 0 && Penalty(FactionType.Liberty, true) == -5
            && Penalty(FactionType.Nobility) == 0 && Penalty(FactionType.Nobility, lawful: false) == -5, "Contextual dissent by ideology");

        void Patch(MethodBase method, string handler) =>
            h.Patch(method, prefix: new HarmonyMethod(typeof(ClientVoluntaryReleaseTests), handler));
        Patch(AccessTools.PropertyGetter(typeof(Kingdom), "All"), nameof(SubmissionRealms));
        Patch(AccessTools.PropertyGetter(typeof(Kingdom), "CurrentTotalStrength"), nameof(SubmissionStrength));
        Patch(AccessTools.PropertyGetter(typeof(Kingdom), "Fiefs"), nameof(SubmissionFiefs));
        Patch(AccessTools.Method(typeof(Hero), "GetRelation", new[] { typeof(Hero) }), nameof(Opinion));
        Patch(AccessTools.Method(typeof(Hero), "GetTraitLevel"), nameof(Skip));
        Patch(AccessTools.PropertyGetter(typeof(DefaultTraits), "Valor"), nameof(Skip));
        Patch(AccessTools.Method(typeof(WarTargetScoringService), "ProtectionReach"), nameof(SubmissionReach));
        Patch(AccessTools.Method(Clients, "ShowClientageNotification"), nameof(Skip));
        Patch(AccessTools.Method(typeof(PoliticalContextBehavior), "Compare"), nameof(CompareFaith));
        _third = third;
        var hostages = new HostagePactBehavior();
        manager.Items.Add(hostages);
        var pact = new HostagePactRecord { FirstRealm = _client, SecondRealm = third, Phase = HostagePactPhase.Active };
        Set(hostages, "_pacts", new List<HostagePactRecord> { pact });
        foreach (var realm in new[] { _client, _overlord })
        {
            Set(realm, "_factionsAtWarWith", new MBList<IFaction>());
            Set(realm, "_unresolvedDecisions", new MBList<KingdomDecision>());
        }
        Set(vassal, "_kingdom", _client);
        Set(_client, "_clans", new MBList<Clan> { _playerHouse, vassal });
        var faction = new FactionObject("Tradition", _client, vassal, FactionType.Tradition);
        Set(faction, "_traditionFaith", "court_faith");
        var factions = new FactionManagerBehavior();
        Set(factions, "_activeFactions", new List<FactionObject> { faction });
        var setter = AccessTools.PropertySetter(typeof(FactionManagerBehavior), "Instance");
        var old = FactionManagerBehavior.Instance;
        setter.Invoke(null, new object[] { factions });
        try
        {
            Call(Clients, "AddVoluntarySubmissionDialogues", clients, Blank<CampaignGameStarter>());
            void Act(string id) => Lines["bc_submit_" + id].Consequence.DynamicInvoke();
            bool Visible(string id) => (bool)Lines["bc_submit_" + id].Condition.DynamicInvoke();
            void Ask() { Act("open"); Act("propose"); }
            string Hint()
            {
                object[] args = { null };
                if (!(bool)Lines["bc_submit_confirm"].Clickable.DynamicInvoke(args)) throw new Exception("Oath unexpectedly disabled");
                return ((TextObject)args[0]).ToString();
            }
            void Refused(string reason)
            {
                Ask();
                check(Visible("refuse") && !Visible("accept") && Variables["BC_SUBMIT_REPLY"].GetID() == "BC_Submit_" + reason
                    && clients.GetClientRecord(_client) == null && _rewards == 0, "Spoken refusal without side effects: " + reason);
                Act("refuse");
            }
            check(Visible("open"), "Independent player ruler can open negotiations");
            Refused("Pact");
            check(pact.Phase == HostagePactPhase.Active, "An oath cannot break an existing hostage pact");
            pact.Phase = HostagePactPhase.Ended;
            var otherWars = (MBList<IFaction>)AccessTools.Field(typeof(Kingdom), "_factionsAtWarWith").GetValue(_overlord);
            otherWars.Add(third); Refused("ProtectorWar"); otherWars.Clear();
            var decisions = (MBList<KingdomDecision>)AccessTools.Field(typeof(Kingdom), "_unresolvedDecisions").GetValue(_client);
            decisions.Add(Blank<DeclareWarDecision>()); Refused("Unsettled"); decisions.Clear();
            _protectorStrength = 100; Refused("Strength");
            _protectorStrength = 150; _reach = CourtProtectionReach.None; Refused("Distance");
            _reach = CourtProtectionReach.Land; _opinion = -100; Refused("Trust");
            _opinion = 0;
            Act("open"); Act("proposal_cancel"); Ask(); Act("confirmation_cancel");
            check(clients.GetClientRecord(_client) == null && _rewards == 0, "Either cancellation leaves independence and opinions intact");
            Ask(); _speaker = vassal.Leader; Act("confirm"); _speaker = _recipient;
            check(Visible("failed") && clients.GetClientRecord(_client) == null, "Another ruler cannot inherit the oath");
            Ask();
            var wars = (MBList<IFaction>)AccessTools.Field(typeof(Kingdom), "_factionsAtWarWith").GetValue(_client);
            wars.Add(third); Act("confirm");
            check(Visible("failed") && _rewards == 0 && clients.GetClientRecord(_client) == null,
                "A war started after the proposal prevents alignment");
            Refused("ClientWar"); wars.Clear();
            foreach (FaithAffinity faith in Enum.GetValues(typeof(FaithAffinity)))
            {
                _faith = faith; Ask();
                bool disagree = faith != FaithAffinity.Same && faith != FaithAffinity.Unknown;
                string hint = Hint();
                check(Visible("accept") && hint.Contains("84") && hint.Contains("-5") == disagree && _rewards == 0,
                    "Tradition preview for " + faith);
            }
            _faith = FaithAffinity.Different;
            var trade = manager.GetBehavior<ITradeAgreementsCampaignBehavior>();
            check(trade.HasTradeAgreement(_client, third, out _), "Negotiations leave third-party trade alone");
            Ask(); Act("confirm"); Act("confirm");
            var record = clients.GetClientRecord(_client);
            check(Visible("sworn") && !Visible("open") && clients.IsClientOf(_client, _overlord)
                && record.WasVoluntary && record.LiberationCooldownUntilDay == _day + 84, "Oath creates normal voluntary clientage once");
            check(!trade.HasTradeAgreement(_client, third, out _) && trade.HasTradeAgreement(_client, _overlord, out _)
                && manager.GetBehavior<IAllianceCampaignBehavior>().IsAllyWithKingdom(_client, _overlord),
                "The oath keeps protected ties and ends third-party trade");
            check(_rewards == 2 && memories.Any(m => m.SourceId == RelationMemorySources.VoluntaryClientage && m.Value == 5)
                && memories.Any(m => m.SourceId == RelationMemorySources.SurrenderedIndependence && m.Value == -5
                    && m.ExpiryDay == _day + 5 * 84), "One ruler favor and one five-year Tradition grievance: "
                    + string.Join(", ", memories.Select(m => m.SourceId + "/" + m.Value + "/" + m.ExpiryDay)));
            var store = new Store { IsSaving = true }; clients.SyncData(store); store.IsSaving = false;
            var loaded = new ClientKingdomBehavior(); loaded.SyncData(store);
            check(loaded.IsClientOf(_client, _overlord) && loaded.GetClientRecord(_client).WasVoluntary, "Submitted realm survives save/load");
            ((List<ClientKingdomRecord>)AccessTools.Field(Clients, "_clients").GetValue(clients)).Clear();
            Ask(); check(!Hint().Contains("-5"), "An existing grievance is not promised again");
            Act("confirm"); check(_rewards == 2, "Further oaths cannot stack or renew either memory");
        }
        finally { setter.Invoke(null, new object[] { old }); _third = null; }
    }
}
