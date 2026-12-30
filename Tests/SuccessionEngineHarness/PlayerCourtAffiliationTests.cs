using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using BellumCivile;
using BellumCivile.Behaviors;
using BellumCivile.UI;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

internal static partial class PlayerCourtAffiliationTests
{
    private static readonly Dictionary<Clan, Kingdom> Realms = new Dictionary<Clan, Kingdom>();
    private static readonly Dictionary<Kingdom, Clan> Crowns = new Dictionary<Kingdom, Clan>();
    private static readonly Dictionary<Clan, Hero> Leaders = new Dictionary<Clan, Hero>();
    private static Clan _player, _ruler, _peer;
    private static Kingdom _home, _temporary;
    private static FactionManagerBehavior _manager;
    private static int _penalties, _registrations;
    private static class FaithProvider
    {
        public static bool IsActive() => true;
        public static string HeroFaithId(string id) => id == "ruler_leader" ? "crown" : id == "peer_leader" ? "founder" : "other";
    }
    private static readonly Type ManagerType = typeof(FactionManagerBehavior);
    private static T Blank<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));
    private static List<FactionObject> Factions => (List<FactionObject>)AccessTools.Field(ManagerType, "_activeFactions").GetValue(_manager);
    private static object Call(string method, params object[] args) => AccessTools.Method(ManagerType, method).Invoke(_manager, args);
    private static bool Player(ref Clan __result) { __result = _player; return false; }
    private static bool HeroHouse(ref Clan __result) { __result = _peer; return false; }
    private static bool Permanent(ref Kingdom __result) { __result = _home; return false; }
    private static bool PlayerHero(ref Hero __result) { __result = Leaders[_player]; return false; }
    private static bool ClanRealm(Clan __instance, ref Kingdom __result) { Realms.TryGetValue(__instance, out __result); return false; }
    private static bool Ruler(Kingdom __instance, ref Clan __result) { Crowns.TryGetValue(__instance, out __result); return false; }
    private static bool Leader(Clan __instance, ref Hero __result) { Leaders.TryGetValue(__instance, out __result); return false; }
    private static bool Clans(Kingdom __instance, ref MBReadOnlyList<Clan> __result)
    { __result = new MBReadOnlyList<Clan>(Realms.Where(x => x.Value == __instance).Select(x => x.Key).ToList()); return false; }
    private static bool EmptyFiefs(ref MBReadOnlyList<Town> __result)
    { __result = new MBReadOnlyList<Town>(new List<Town>()); return false; }
    private static bool Alive(ref bool __result) { __result = true; return false; }
    private static bool NotNoble(ref bool __result) { __result = false; return false; }
    private static bool Name(Hero __instance, ref TextObject __result) { __result = new TextObject(__instance.StringId); return false; }
    private static bool ClanName(Clan __instance, ref TextObject __result) { __result = new TextObject(__instance.StringId); return false; }
    private static readonly List<string> Messages = new List<string>();
    private static bool Message(string text) { Messages.Add(text); return false; }
    private static CourtAgendaBehavior _court;
    private static bool Court(ref CourtAgendaBehavior __result) { __result = _court; return false; }
    private static bool Now(ref CampaignTime __result) { __result = CampaignTime.Zero; return false; }
    private static bool Pick(ref int __result) { _draws++; __result = 0; return false; }
    private static bool Interval(ref int __result) { __result = 2; return false; }
    private static bool Skip() => false;
    private static bool Register(FactionObject newFaction)
    { Factions.Add(newFaction); _manager.InvalidateFactionLookupCache(false); _registrations++; return false; }
    private static bool FactionName(FactionType type, ref TextObject __result) { __result = new TextObject(type.ToString()); return false; }
    private static readonly Dictionary<Clan, Dictionary<FactionType, float>> Preferences = new Dictionary<Clan, Dictionary<FactionType, float>>();
    private static int _scoreReads;
    private static bool Scores(Clan clan, ref Dictionary<FactionType, float> __result)
    {
        _scoreReads++;
        __result = new Dictionary<FactionType, float>(Preferences[clan]);
        return false;
    }
    private static bool Power(Clan clan, ref float __result) { __result = clan.StringId == "strong" ? 100 : 10; return false; }
    private static bool Penalty(Hero firstHero, Hero secondHero, int relationChange, string sourceId)
    {
        if (firstHero != Leaders[_player] || secondHero != Leaders[_peer] || relationChange != -1 || sourceId != "court_neutrality")
            throw new Exception("Incorrect court neutrality recipient or memory");
        _penalties++; return false;
    }

    private sealed class Store : IDataStore
    {
        internal readonly Dictionary<string, object> Data = new Dictionary<string, object>();
        public bool IsLoading { get; set; }
        public bool IsSaving => !IsLoading;
        public bool SyncData<T>(string key, ref T data)
        {
            if (IsSaving) { Data[key] = data; return true; }
            if (!Data.TryGetValue(key, out object value)) return false;
            data = (T)value; return true;
        }
    }

    private static Clan Clan(string id, Kingdom realm)
    {
        var clan = Blank<Clan>(); clan.StringId = id;
        var hero = Blank<Hero>(); hero.StringId = id + "_leader";
        Realms[clan] = realm; Leaders[clan] = hero; return clan;
    }
    private static Kingdom Realm(string id) { var realm = Blank<Kingdom>(); realm.StringId = id; return realm; }
    private static FactionObject Setup(string shell, FactionType? type = FactionType.Nobility)
    {
        Realms.Clear(); Crowns.Clear(); Leaders.Clear(); _penalties = _registrations = 0;
        _manager = new FactionManagerBehavior();
        _home = Realm("home"); _temporary = Realm(shell);
        _player = Clan("player", _home); _ruler = Clan("ruler", _home); _peer = Clan("peer", _home);
        Crowns[_home] = _ruler; Crowns[_temporary] = _ruler;
        if (!type.HasValue) return null;
        var faction = new FactionObject("test court", _home, _peer, type.Value);
        faction.AddMember(_player); Factions.Add(faction);
        return faction;
    }
    private static void Move(Clan clan, Kingdom destination)
    {
        var old = Realms[clan]; Realms[clan] = destination;
        Call("OnClanChangedKingdom", clan, old, destination, ChangeKingdomAction.ChangeKingdomActionDetail.JoinKingdom, false);
        _manager.InvalidateFactionLookupCache(false);
    }
    private static void Restore() => Call("RestorePlayerCourtAffiliation");
    private static void Neutrality() => AccessTools.Method(typeof(IdeologyBehavior), "ApplyPlayerNeutralityPenalty")
        .Invoke(new IdeologyBehavior(), new object[] { _manager });
    private static bool Pending => AccessTools.Field(ManagerType, "_playerCourtReturnClan").GetValue(_manager) != null;

    private static void CheckNpcFounding(Action<bool, string> check)
    {
        var behavior = new IdeologyBehavior();
        var review = AccessTools.Method(typeof(IdeologyBehavior), "ReviewCourtMembership");
        void Start()
        {
            Setup("home_rebels_test", null);
            Preferences.Clear();
            Messages.Clear();
        }
        void Prefer(Clan house, float nobility, float glory, float liberty)
        {
            Preferences[house] = new Dictionary<FactionType, float>
            {
                [FactionType.Nobility] = nobility, [FactionType.Glory] = glory, [FactionType.Liberty] = liberty
            };
        }
        void Review(bool term = false)
        {
            _scoreReads = 0;
            _manager.InvalidateFactionLookupCache(false);
            review.Invoke(behavior, new object[] { _home, _manager, _manager.GetFactionsInKingdom(_home), term });
            check(Factions.SelectMany(f => f.Members).Distinct().Count() == Factions.Sum(f => f.Members.Count),
                "No house is counted by two court factions");
        }

        Start();
        Prefer(_peer, 10, 0, 0);
        Review();
        check(Factions.Count == 0 && _scoreReads == 0, "A lone NPC cannot count the player or Crown as a cofounder");
        var strong = Clan("strong", _home);
        Prefer(strong, 10, 0, 0);
        Review();
        var nobility = Factions.Single();
        check(nobility.Leader == strong && nobility.Type == FactionType.Nobility && nobility.Members.Count == 2
            && _scoreReads == 2, "Two houses found together under the stronger house, even when it is evaluated last");
        var dissenter = Clan("dissenter", _home);
        Prefer(dissenter, 2, 10, 1);
        Review();
        check(_scoreReads == 1 && Factions.Count == 1 && nobility.Members.Contains(dissenter),
            "A lone dissenter joins the next viable faction without rescoring incumbents");
        Prefer(strong, 2, 9, 0);
        Review(true);
        check(_scoreReads == 3 && Factions.Count == 1, "A leader with a seven-point preference does not count as willing");
        Prefer(strong, 2, 10, 0);
        Prefer(dissenter, 2, 6, 0);
        Realms[_player] = _temporary;
        Review(true);
        var glory = Factions.Single(f => f.Type == FactionType.Glory);
        check(glory.Leader == strong && glory.Members.Count == 2 && nobility.Members.Single() == _peer,
            "A leader and member can found at their exact eight- and four-point thresholds without dissolving the remaining house");
        Prefer(_peer, 0, 10, 0);
        Prefer(dissenter, 10, 0, 0);
        Review(true);
        check(Factions.Count == 2 && nobility.Members.Single() == dissenter && glory.Members.Contains(_peer),
            "Simultaneous transfers retain the original faction even when all its original members depart");
        Prefer(dissenter, 0, 10, 0);
        Review(true);
        check(Factions.Single() == glory && glory.Members.Count == 3, "An empty faction dissolves after all transfers");

        Start();
        var incumbent = new FactionObject("Old guard", _home, _peer, FactionType.Nobility);
        var invited = Clan("invited", _home);
        var unmoved = Clan("unmoved", _home);
        incumbent.AddMember(invited);
        incumbent.AddMember(unmoved);
        var destination = new FactionObject("War party", _home, _player, FactionType.Glory);
        Factions.Add(incumbent);
        Factions.Add(destination);
        Prefer(_peer, 10, 9, 0);
        Prefer(invited, 10, 6, 0);
        Prefer(unmoved, 10, 5, 0);
        var promises = new List<CourtAppealRecord>();
        foreach (var house in incumbent.Members)
            promises.Add(new CourtAppealRecord { Realm = _home, Speaker = Leaders[house], House = house, Favoured = destination });
        AccessTools.Field(typeof(IdeologyBehavior), "_courtAppeals").SetValue(behavior, promises);
        Review();
        check(_scoreReads == 0 && incumbent.Members.Count == 3 && promises.Count == 3, "No early transfer or expiry during daily membership maintenance");
        Review(true);
        check(destination.Members.Contains(invited) && incumbent.Members.Contains(_peer) && incumbent.Members.Contains(unmoved),
            "A hearing helps a member at exactly four points, but neither a member at three nor a leader at seven");

        Start();
        Prefer(_peer, 10, 9, 0);
        Prefer(Clan("strong", _home), 0, 9, 10);
        Prefer(Clan("third", _home), 0, 10, 0);
        Review();
        check(Factions.Single().Type == FactionType.Glory && Factions.Single().Members.Count == 3,
            "A split court with no first-choice pair chooses its highest combined score");

        Start();
        Prefer(_peer, 10, 0, 0);
        Prefer(Clan("second", _home), 10, 0, 0);
        Prefer(Clan("third", _home), 0, 10, 0);
        Prefer(Clan("fourth", _home), 0, 10, 0);
        Prefer(Clan("strong", _home), 2, 8, 10);
        Review();
        var secondChoice = Factions.Single(f => f.Type == FactionType.Glory);
        check(Factions.Count == 2 && secondChoice.Members.Count == 3 && secondChoice.Leader.StringId != "strong",
            "A strong fallback recruit joins its second choice without taking leadership from the founders");

        Start();
        var playerFaction = new FactionObject("Player", _home, _player, FactionType.Liberty);
        Factions.Add(playerFaction);
        Prefer(_peer, 1, 10, 8);
        Review();
        check(Factions.Single() == playerFaction && playerFaction.Leader == _player && playerFaction.Members.Count == 2,
            "An existing player-founded faction can recruit its second house");

        Start();
        strong = Clan("strong", _home);
        foreach (var clan in new[] { _peer, strong })
        {
            Prefer(clan, 1, 0, 0);
            Preferences[clan][FactionType.Tradition] = 10;
        }
        Review();
        check(Factions.Single().Type == FactionType.Tradition && Factions.Single().TraditionFaith == "other"
            && Factions.Single().Leader == strong, "Tradition takes the strongest cofounder's faith");

        Start();
        var solo = new FactionObject("Glory", _home, _peer, FactionType.Glory);
        playerFaction = new FactionObject("Liberty", _home, _player, FactionType.Liberty);
        Factions.Add(solo);
        Factions.Add(playerFaction);
        Prefer(_peer, 2, 30, 9);
        for (int i = 0; i < 3; i++) { Review(true); Review(); Review(); }
        check(Factions.Count == 2 && Messages.Count == 0,
            "The opening of the third term is still a chance to recover; daily assignments do not count");
        Review(true);
        check(Factions.Single() == playerFaction && playerFaction.Members.Contains(_peer) && playerFaction.Leader == _player,
            "After three completed terms the NPC drops the leader threshold and joins the player, never the reverse");
        check(Messages.Count == 1 && Messages[0].Contains("Glory") && Messages[0].Contains("Liberty")
            && Messages[0].Contains("peer") && Messages[0].Contains("lack of support"),
            "The player's court hears one disbandment message naming the cause, final house and destination");

        Start();
        solo = new FactionObject("Glory", _home, _peer, FactionType.Glory);
        Factions.Add(solo);
        Factions.Add(new FactionObject("Liberty", _home, _player, FactionType.Liberty));
        Prefer(_peer, 0, 20, 10);
        for (int i = 0; i < 3; i++) Review(true);
        var recruit = Clan("recruit", _home);
        Prefer(recruit, 0, 20, 0);
        Review(true);
        check(solo.Members.Count == 2 && Messages.Count == 0, "Recruitment at the final review takes priority over disbandment");
        solo.RemoveMember(recruit);
        Realms[recruit] = _temporary;
        for (int i = 0; i < 3; i++) Review(true);
        check(Factions.Contains(solo), "A recovered faction gets a fresh three-term grace period");
        Review(true);
        check(!Factions.Contains(solo), "A second uninterrupted period of isolation can still end the faction");

        Start();
        Realms[_player] = _temporary;
        strong = Clan("strong", _home);
        Factions.Add(new FactionObject("Glory", _home, _peer, FactionType.Glory));
        Factions.Add(new FactionObject("Nobility", _home, strong, FactionType.Nobility));
        Prefer(_peer, 5, 20, 0);
        Prefer(strong, 20, 5, 0);
        for (int i = 0; i < 4; i++) Review(true);
        check(Factions.Single().Leader == strong && Factions.Single().Members.Count == 2 && Messages.Count == 0,
            "Two isolated factions unite rather than swap houses, without sending foreign chat messages");

        Start();
        solo = new FactionObject("Glory", _home, _peer, FactionType.Glory);
        Factions.Add(solo);
        Prefer(_peer, 0, 20, 10);
        for (int i = 0; i < 5; i++) Review(true);
        check(Factions.Single() == solo, "A sole house with no eligible destination is not abandoned");
        Factions.Add(new FactionObject("Liberty", _home, _player, FactionType.Liberty));
        Review(true);
        check(Factions.Single().Leader == _player, "The house can move as soon as another faction becomes available");

        Start();
        solo = new FactionObject("Glory", _home, _peer, FactionType.Glory);
        Factions.Add(solo);
        Factions.Add(new FactionObject("Liberty", _home, _player, FactionType.Liberty));
        Prefer(_peer, 0, 20, 10);
        _court = new CourtAgendaBehavior();
        var agendas = (List<CourtAgendaRecord>)AccessTools.Field(typeof(CourtAgendaBehavior), "_agendas").GetValue(_court);
        var motion = new CourtAgendaRecord { Realm = _home, Faction = solo, State = CourtAgendaState.Voting };
        agendas.Add(motion);
        for (int i = 0; i < 4; i++) Review(true);
        check(Factions.Contains(solo), "A live vote prevents retirement of the sponsoring faction");
        motion.State = CourtAgendaState.Passed;
        Review(true);
        check(!Factions.Contains(solo), "Completed business does not renew an isolated faction's grace period");
        _court = null;

        solo = Setup("bc_feud_test_holder", FactionType.Glory);
        var alternative = new FactionObject("Liberty", _home, Clan("strong", _home), FactionType.Liberty);
        alternative.AddMember(Clan("ally", _home));
        Factions.Add(alternative);
        foreach (var member in alternative.Members) Prefer(member, 0, 0, 20);
        Prefer(_peer, 0, 20, 10);
        Move(_player, _temporary);
        for (int i = 0; i < 5; i++) Review(true);
        check(Pending && Factions.Contains(solo) && solo.Members.Single() == _peer,
            "An extended private war does not dissolve the player's original faction in their absence");
        Move(_player, _home);
        Restore();
        check(solo.Members.Contains(_player) && !Pending, "Returning player rejoins the original house, not a recreated faction");
    }

    private static void CheckRebelCourtAbsence(Action<bool, string> check)
    {
        var court = Setup("home_rebels_peer");
        var strong = Clan("strong", _home);
        court.AddMember(strong);
        var revolt = new FactionObject("test rebels", _home, _peer, FactionType.Abdication);
        revolt.AddMember(strong);
        Factions.Add(revolt);
        check(court.CalculateFactionPower() == 120 && court.Leader == _peer,
            "Plotting alone neither removes a house from court nor changes its power");
        revolt.SetRebelKingdom(_temporary);
        Move(_peer, _temporary);
        check(court.Leader == strong && court.HasActingLeader && court.IsAwayAtWar(_peer) && court.HasCourtSeat(_peer)
            && !court.Members.Contains(_peer) && court.CalculateFactionPower() == 110,
            "The leader's departure transfers court leadership and power without waiting for a tick");
        var rows = CourtAlignmentTooltip.Build(_peer, court, null);
        check(rows.Any(row => row.ValueLabel.Contains("taken up arms against its ruler"))
            && CourtAlignmentTooltip.NameColor(_peer, court).Equals(Colors.Red),
            "The red name and absence hint identify open rebellion");
        Move(strong, _temporary);
        var projection = court.CalculatePowerProjection();
        check(court.Leader == _player && projection.CommittedRebels.Single() == _player
            && projection.PledgedPower == 10 && projection.FactionPower == 10 && projection.LoyalistPower == 10,
            "Both houses leave the court projection without being counted for the loyalists");
        check(RebellionPowerHelper.CalculateProjectedConflictPower(_home, revolt.Members, revolt.Leader, revolt, false)
                .PledgedPower == 110 && revolt.Leader == _peer,
            "The real rebel army still counts both houses under its own leader");
        Move(_player, Realm("bc_feud_test_claimant"));
        Call("SanitizeIdeologyMemberships");
        check(court.DormantCourt && court.Leader == null && court.AbsentHouses.Count == 3
            && court.CalculateFactionPower() == 0 && CourtAgendaBehavior.MemberCount(court) == 0,
            "A mixture of feuds and rebellion can leave every seat absent without dissolving the court");
        Move(_player, _home); Restore();
        Move(strong, _home); Move(_peer, _home);
        check(!court.HasAbsentHouses && !court.HasActingLeader && court.Leader == _peer
            && court.CalculateFactionPower() == 120 && court.Members.Count == 3,
            "Returning houses restore the court and its original leadership once");

        court = Setup("scenario_york");
        revolt = new FactionObject("opening war", _home, _peer, FactionType.InstallRuler);
        revolt.SetRebelKingdom(_temporary);
        Factions.Add(revolt);
        Realms[_peer] = _temporary;
        check(court.CalculateFactionPower() == 10, "A stale roster cannot pledge a foreign house to the court");
        Call("SanitizeIdeologyMemberships");
        check(court.IsAwayAtWar(_peer) && court.Leader == _player && court.Members.Single() == _player,
            "Loading a legacy roster suspends a leader in a tracked scenario rebellion without an ID prefix");
        Move(_peer, Realm("home_indep_peer"));
        check(!court.HasAbsentHouses && !court.HasCourtSeat(_peer) && !court.HasActingLeader && court.Leader == _player,
            "An independent former rebel cannot retain the old court seat");
    }

    private static void CheckPrivateWarAbsence(Action<bool, string> check)
    {
        var court = Setup("bc_feud_test_holder");
        var strong = Clan("strong", _home);
        court.AddMember(strong);
        Move(_peer, _temporary);
        check(court.IsAwayAtWar(_peer) && court.Leader == strong && court.HasActingLeader
            && _manager.GetIdeologicalFaction(_peer) == null && CourtAgendaBehavior.MemberCount(court) == 2,
            "The strongest eligible house acts for the absent leader; only active houses count");
        var hint = CourtAlignmentTooltip.Build(_peer, court, null);
        check(hint.Any(r => r.DefinitionLabel == "Absent from Court")
            && hint.Any(r => r.ValueLabel.Contains("until the dispute is settled"))
            && CourtAlignmentTooltip.NameColor(_peer, court).Equals(Color.ConvertStringToColor("#FF8C00FF")),
            "Away portraits explain the absence instead of predicting alignment");
        var otherSide = Realm("bc_feud_test_claimant");
        Move(strong, otherSide);
        check(court.Leader == _player && CourtAgendaBehavior.MemberCount(court) == 1
            && !Enumerable.Range(0, 5).Any(_ => court.BeginSingleHouseTerm()),
            "Absences on both sides pause the lone-house timer and prevent two-house motions");
        Move(_player, _temporary);
        Call("SanitizeIdeologyMemberships");
        check(court.DormantCourt && court.Leader == null && court.DisplayLeader == _peer
            && court.Members.Count == 0 && Factions.Single() == court,
            "An entirely absent court retains its identity without an active leader or troops");
        var save = new Store(); _manager.SyncData(save); save.IsLoading = true;
        _manager = new FactionManagerBehavior(); _manager.SyncData(save);
        Move(strong, _home);
        check(court.Leader == strong && court.Members.Single() == strong && court.AbsentHouses.Count == 2,
            "One returning supporter can resume the court before the leader arrives");
        Move(_peer, _home);
        Move(_player, _home); Restore(); Restore();
        check(court.Leader == _peer && !court.HasActingLeader && !court.HasAbsentHouses
            && court.Members.Count == 3 && court.Members.Distinct().Count() == 3,
            "Settlement restores the original leader and every member exactly once");

        court = Setup("bc_feud_second_holder");
        Move(_peer, _temporary);
        Move(_peer, Realm("foreign"));
        Move(_peer, _home);
        check(!court.HasAbsentHouses && !court.Members.Contains(_peer) && court.Leader == _player && !court.HasActingLeader,
            "Genuine defection ends the absence without restoring a seat or its leadership");
        court = Setup("bc_feud_third_claimant");
        Move(_peer, _temporary);
        Crowns[_home] = _peer;
        Move(_peer, _home);
        check(!court.HasAbsentHouses && !court.Members.Contains(_peer), "An absent house taking the Crown cannot rejoin");
    }

    private static bool WarLean(ref float __result) { __result = 1f; return false; }

    // Compile the provider's actual postfixes against Bellum, not just a compatible stand-in.
    private static void CheckTraitsHooks(Assembly provider, Action<bool, string> check)
    {
        var harmony = new Harmony("bellum.tests.traits_hooks");
        var votes = provider.GetType("TraitsOfCalradia.WarVotes", true);
        var installer = AccessTools.Method(provider.GetType("TraitsOfCalradia.TraitPatches", true), "Patch");
        void Install(Type target, string method, string postfix, Type owner)
        {
            installer.Invoke(null, new object[] { harmony, target, method, postfix, owner });
            check(Harmony.GetPatchInfo(AccessTools.DeclaredMethod(target, method))?.Postfixes
                .Any(p => p.owner == harmony.Id && p.PatchMethod.Name == postfix) == true,
                "Installed Traits attaches directly to " + method);
        }
        try
        {
            Install(typeof(DynamicArmyManagementModel), "CanLordCreateArmy", "CanCreateArmy",
                provider.GetType("TraitsOfCalradia.AiStages", true));
            Install(typeof(ForeignTreatyBehavior), "ApplyCouncilRelationConsequences", "BellumTreaty", votes);
            var revamp = typeof(WarPeaceRevampBehavior);
            Install(revamp, "TryEvaluateWarSupport", "BellumVote", votes);
            Install(revamp, "TryEvaluatePeaceSupport", "BellumVote", votes);
            Install(revamp, "CalculateWartimeDailyStep", "BellumDay", votes);
            Install(revamp, "PeacetimeRates", "BellumRates", votes);
            harmony.Patch(AccessTools.Method(votes, "Lean"), prefix: new HarmonyMethod(typeof(PlayerCourtAffiliationTests), nameof(WarLean)));
            var rates = AccessTools.Method(revamp, "PeacetimeRates").Invoke(Blank<WarPeaceRevampBehavior>(), new object[] { Blank<Clan>() });
            check((float)AccessTools.Field(rates.GetType(), "_normal").GetValue(rates)
                > BellumCivileOptions.PeacetimeWarEnthusiasmRecoveryPercent / 100f,
                "Traits modifies the actual peacetime rate returned by Bellum");
        }
        finally { harmony.UnpatchAll(harmony.Id); }
    }

    internal static void Run(Action<bool, string> check)
    {
        var oldInstance = FactionManagerBehavior.Instance;
        var h = new Harmony("bellum.tests.player_court_return");
        void Patch(MethodBase method, string name) => h.Patch(method, prefix: new HarmonyMethod(typeof(PlayerCourtAffiliationTests), name));
        try
        {
            Patch(AccessTools.PropertyGetter(typeof(Clan), "PlayerClan"), nameof(Player));
            Patch(AccessTools.PropertyGetter(typeof(Hero), "MainHero"), nameof(PlayerHero));
            Patch(AccessTools.PropertyGetter(typeof(Clan), "Kingdom"), nameof(ClanRealm));
            Patch(AccessTools.PropertyGetter(typeof(Clan), "Leader"), nameof(Leader));
            Patch(AccessTools.PropertyGetter(typeof(Clan), "Fiefs"), nameof(EmptyFiefs));
            Patch(AccessTools.PropertyGetter(typeof(Kingdom), "RulingClan"), nameof(Ruler));
            Patch(AccessTools.PropertyGetter(typeof(Kingdom), "Clans"), nameof(Clans));
            Patch(AccessTools.PropertyGetter(typeof(Hero), "IsAlive"), nameof(Alive));
            Patch(AccessTools.PropertyGetter(typeof(Hero), "Name"), nameof(Name));
            Patch(AccessTools.Method(typeof(RebellionPowerHelper), "CalculateClanPower"), nameof(Power));
            Patch(AccessTools.PropertyGetter(typeof(CampaignTime), "Now"), nameof(Now));
            Patch(AccessTools.Method(typeof(MBRandom), "RandomInt", new[] { typeof(int) }), nameof(Pick));
            Patch(AccessTools.Method(typeof(MBRandom), "RandomInt", new[] { typeof(int), typeof(int) }), nameof(Interval));
            Patch(AccessTools.Method(typeof(IdeologyBehavior), "Msg"), nameof(Message));
            Patch(AccessTools.Method(typeof(RelationMemoryService), "ApplyChangeWithDefaultDuration"), nameof(Penalty));
            Patch(AccessTools.Method(typeof(FactionObject), "GetIdeologyDisplayName"), nameof(FactionName));
            Patch(AccessTools.Method(ManagerType, "RegisterNewFaction"), nameof(Register));
            Patch(AccessTools.Method(ManagerType, "QueueSettlementRefresh"), nameof(Skip));
            Patch(AccessTools.Method(ManagerType, "RepairReferencedKingdomRulerState"), nameof(Skip));
            Patch(AccessTools.Method(ManagerType.Assembly.GetType("BellumCivile.NobleClanEligibilityHelper"), "IsLiveNobleClan"), nameof(NotNoble));

            Setup("home_rebels_test", null);
            check(!TraditionCourt.CanJoin(_player, null), "No founding Tradition without a faith provider");
            var context = typeof(PoliticalContextBehavior);
            AccessTools.Field(context, "_api").SetValue(null, new CalradiaPolitics(null, typeof(FaithProvider), null));
            AccessTools.PropertySetter(context, "Started").Invoke(null, new object[] { true });
            AccessTools.PropertySetter(context, "FaithProviderPresent").Invoke(null, new object[] { true });
            var tradition = Setup("home_rebels_test", FactionType.Tradition);
            AccessTools.PropertySetter(ManagerType, "Instance").Invoke(null, new object[] { _manager });
            check(SuccessionLawBehavior.ReformOpposition(_home, RealmLawRegistry.GenderGroup) == tradition
                && SuccessionLawBehavior.ReformOpposition(_home, RealmLawRegistry.SuccessionGroup) == tradition
                && SuccessionLawBehavior.ReformOpposition(_home, RealmLawRegistry.TermGroup) == null,
                "Only inheritance and gender decrees anger Tradition");
            check(tradition.TraditionFaith == "founder" && tradition.Members.Contains(_player)
                && TraditionCourt.CanJoin(_peer, null), "Founder and joining house may both disagree with the ruler");
            check(SuccessionLawBehavior.LawChangeVassalRelationPenalty == -10 && SuccessionLawBehavior.TraditionRelationPenalty == -25
                && SuccessionLawBehavior.TraditionReformShock == -20, "Tradition reform penalty replaces rather than adds to the normal one");
            tradition.AddMember(Clan("third", _home));
            TraditionCourt.Reconcile(tradition, _manager);
            check(tradition.TraditionFaith == "founder" && tradition.Members.Count == 3, "Daily maintenance does not expel dissenters or change faith");
            TraditionCourt.ReviewFaith(tradition);
            check(tradition.TraditionFaith == "other" && tradition.Members.Count == 3, "Two out of three houses carry a term review without expulsion");
            string traitsDll = Environment.GetEnvironmentVariable("BELLUM_TEST_TRAITS_DLL");
            Type traits = null;
            if (!string.IsNullOrEmpty(traitsDll))
            {
                traits = Assembly.LoadFrom(traitsDll).GetType(CalradiaPolitics.TraitsApi, true);
                check(PoliticalContextBehavior.FindApi(CalradiaPolitics.TraitsApi) == traits
                    && CompatibilityReport.Detected().ContainsKey(nameof(BellumCivileSettings.BellumCompatTraits)),
                    "Campaign and MCM detect the loaded Traits API without requiring a standalone module ID");
                CheckTraitsHooks(traits.Assembly, check);
                bool Descriptions() => ((string[])AccessTools.Method(traits, "Doors").Invoke(null, null)).Contains("effects:BellumCivile");
                using (var integration = new CalradiaPolitics(traits, null, null))
                    check(Descriptions() && AccessTools.Field(typeof(CalradiaPolitics), "_known").GetValue(integration) != null
                        && AccessTools.Field(typeof(CalradiaPolitics), "_together").GetValue(integration) != null,
                        "Installed Traits accepts effects, discovery and conversation bindings");
                check(!Descriptions(), "Installed Traits removes effect descriptions after a campaign");
            }
            string dll = Environment.GetEnvironmentVariable("BELLUM_TEST_FAITHS_DLL");
            if (!string.IsNullOrEmpty(dll))
            {
                var provider = Assembly.LoadFrom(dll);
                var where = AccessTools.Method(provider.GetType("Faiths.HeroFaiths"), "Where");
                var faiths = provider.GetType("Faiths.FaithsApi");
                check(PoliticalContextBehavior.FindApi(CalradiaPolitics.FaithApi) == faiths
                    && CompatibilityReport.Detected().ContainsKey(nameof(BellumCivileSettings.BellumCompatReligion)),
                    "Campaign and MCM detect the loaded Faiths API without requiring a standalone module ID");
                var active = AccessTools.Method(faiths, "IsActive");
                Patch(active, nameof(Alive));
                bool Registered() => ((string[])AccessTools.Method(faiths, "Doors").Invoke(null, null)).Contains("pull:BellumCivile");
                using (var integration = new CalradiaPolitics(traits, faiths, null))
                {
                    if (traits != null)
                        check(((string[])AccessTools.Method(traits, "Doors").Invoke(null, null)).Contains("effects:BellumCivile"),
                            "Traits and Faiths accept simultaneous Bellum registration");
                    check(integration.EnableChaplain(id => null) && Registered(), "Installed Faiths accepts Bellum's pull and devotion API bindings");
                    check(integration.HasTaking && AccessTools.Field(typeof(CalradiaPolitics), "_heresyOf").GetValue(integration) != null
                        && AccessTools.Field(typeof(CalradiaPolitics), "_siteInfo").GetValue(integration) != null,
                        "Installed Faiths exposes the siege decision event, sanctuary details and heresy ancestry");
                    check(integration.HasInvitations && integration.HasSites &&
                        AccessTools.Field(typeof(CalradiaPolitics), "_invocation").GetValue(integration) != null,
                        "Installed Faiths supplies conversion, holy site and invocation APIs");
                }
                check(!Registered(), "Installed Faiths removes the callback on campaign exit");
                h.Unpatch(active, HarmonyPatchType.Prefix, h.Id);
                Patch(AccessTools.PropertyGetter(typeof(Hero), "Clan"), nameof(HeroHouse));
                Patch(AccessTools.Method(typeof(CourtPoliticalPositionBehavior), "ResolveRealm"), nameof(Permanent));
                string Identity() => (string)where.Invoke(null, new object[] { Leaders[_peer] });
                Realms[_peer] = _temporary;
                check(Identity() == "peer|home_rebels_test", "Unpatched Faiths observes a false realm transfer");
                BellumCivile.Patches.FaithRealmTracking.Install(provider);
                var recognition = AccessTools.Method(provider.GetType("Faiths.Heresies"), "Recognise");
                if (recognition != null)
                    check(Harmony.GetPatchInfo(recognition)?.Transpilers.Any(p => p.owner == "com.bellumcivile.faiths") == true
                        && PatchProcessor.GetCurrentInstructions(recognition).Count(i =>
                            i.Calls(AccessTools.Method(typeof(BellumCivile.Patches.FaithRealmTracking), "Seats"))) == 1
                        && BellumCivile.Patches.FaithRealmTracking.Seats(new[] { _home, _temporary, Realm("bc_feud_test_claimant") }).Single() == _home,
                        "Only genuine seats count towards Faiths recognition");
                check(Identity() == "peer|home", "Rebellion retains parent identity in Faiths");
                Realms[_peer] = Realm("bc_feud_test_claimant");
                check(Identity() == "peer|home", "Private war retains parent identity in Faiths");
                Realms[_peer] = Realm("home_indep_test");
                check(Identity() == "peer|home_indep_test", "Genuine independence is still a change of realm");
                h.Unpatch(AccessTools.PropertyGetter(typeof(Hero), "Clan"), HarmonyPatchType.Prefix, h.Id);
                h.Unpatch(AccessTools.Method(typeof(CourtPoliticalPositionBehavior), "ResolveRealm"), HarmonyPatchType.Prefix, h.Id);
            }

            foreach (var shell in new[] { "bc_feud_test_claimant", "home_rebels_test" })
            foreach (var type in new[] { FactionType.Glory, FactionType.Nobility, FactionType.Liberty, FactionType.Tradition })
            {
                var faction = Setup(shell, type);
                Move(_player, _temporary);
                check(Pending, "Player court preference captured before temporary transfer: " + shell + "/" + type);
                check(!faction.Members.Contains(_player) && faction.IsAwayAtWar(_player),
                    "Both private wars and civil wars reserve a seat outside the active roster");
                Realms[_peer] = _temporary; Realms[_ruler] = _temporary;
                Neutrality();
                check(_penalties == 0, "No neutrality penalty in a temporary conflict realm");
                var save = new Store(); _manager.SyncData(save); save.IsLoading = true;
                _manager = new FactionManagerBehavior(); _manager.SyncData(save);
                check(Pending && faction.IsAwayAtWar(_player), "Player affiliation and absence survive campaign behavior save/load");
                Move(_player, _home); Restore(); Restore();
                check(_manager.GetIdeologicalFaction(_player) == faction && faction.Leader == _peer
                    && faction.Members.Count(c => c == _player) == 1 && !Pending && _registrations == 0,
                    "Return rejoins the same court once without replacing its leader");
                Neutrality(); check(_penalties == 0, "Restored affiliation prevents a postwar neutrality penalty");
            }

            var oldCourt = Setup("home_rebels_test"); Move(_player, _temporary); Move(_player, _home); Restore();
            check(_manager.GetIdeologicalFaction(_player) == oldCourt && !Pending, "Intact civil-war membership is preserved without duplicate restoration");

            oldCourt = Setup("bc_feud_test_holder"); Move(_player, _temporary); Factions.Clear();
            Move(_player, _home); Restore(); Restore();
            check(_manager.GetIdeologicalFaction(_player)?.Type == FactionType.Nobility && _registrations == 1,
                "A dissolved original court faction is recreated once with the saved ideology");

            Setup("bc_feud_test_holder", null); Move(_player, _temporary); Move(_player, _home); Restore();
            check(!Pending && _manager.GetIdeologicalFaction(_player) == null, "Previously unaffiliated player is never assigned an invented preference");
            Neutrality(); check(_penalties == 1, "Voluntary neutrality in an ordinary court retains its named -1 penalty");

            Setup("home_rebels_test"); Move(_player, _temporary); Call("ForgetPlayerCourtAffiliation");
            Factions[0].RemoveMember(_player); Move(_player, _home); Restore();
            check(_manager.GetIdeologicalFaction(_player) == null, "Deliberate court departure cancels postwar restoration");

            Setup("bc_feud_test_holder"); Move(_player, _temporary); Move(_player, _home);
            var chosen = new FactionObject("new choice", _home, _player, FactionType.Liberty); Factions.Add(chosen);
            Restore(); check(_manager.GetIdeologicalFaction(_player) == chosen && !Pending, "A newer player faction choice is never overridden");

            Setup("home_rebels_test"); Move(_player, _temporary); Factions[0].RemoveMember(_player);
            Move(_player, _home); Crowns[_home] = _player; Restore();
            check(!Pending && _manager.GetIdeologicalFaction(_player) == null, "Accession to the Crown cancels restoration to a vassal faction");
            Neutrality(); check(_penalties == 0, "Rulers remain exempt from neutrality penalties");

            foreach (bool exile in new[] { false, true })
            {
                Setup("bc_feud_test_holder"); Move(_player, _temporary);
                var foreign = Realm("foreign"); Crowns[foreign] = _ruler;
                Move(_player, exile ? null : foreign); Restore();
                Move(_player, _home); Restore();
                check(!Pending && _manager.GetIdeologicalFaction(_player) == null,
                    "Exile or unrelated foreign defection cannot leave a stale affiliation receipt: " + exile);
            }

            foreach (string id in new[] { "home_restored", "home_restored_2", "home_indep_peer" })
            {
                Setup("home_rebels_test"); Move(_player, _temporary);
                var successor = Realm(id); Crowns[successor] = _peer; Realms[_peer] = successor;
                Move(_player, successor); Restore();
                check(_manager.GetIdeologicalFaction(_player)?.ParentKingdom == successor
                    && _manager.GetIdeologicalFaction(_player)?.Type == FactionType.Nobility,
                    "A non-ruling player retains their ideology in a permanent civil-war successor: " + id);
            }

            Setup("bc_feud_test_holder"); Move(_player, _temporary); _player.StartMercenaryService(); Restore();
            Neutrality(); check(!Pending && _penalties == 0, "Mercenary service cancels restoration and incurs no neutrality penalty");
            Setup("bc_feud_test_holder"); Move(_peer, _temporary);
            check(!Pending, "NPC transfers do not create player affiliation receipts");

            oldCourt = Setup("home_rebels_test"); Realms[_player] = _temporary;
            var legacy = new Store { IsLoading = true }; _manager.SyncData(legacy); Restore();
            check(Pending, "Older civil-war save can recover an affiliation still present in its roster");
            Move(_player, _home); Restore(); check(_manager.GetIdeologicalFaction(_player) == oldCourt, "Recovered legacy affiliation remains intact on return");
            Setup("bc_feud_test_holder", null); Realms[_player] = _temporary; Restore();
            check(!Pending, "Older feud save with no remaining affiliation is not guessed");

            var forget = AccessTools.Method(ManagerType, "ForgetPlayerCourtAffiliation");
            check(PatchProcessor.GetOriginalInstructions(AccessTools.Method(typeof(FactionsWindowVM), "ExecuteJoin"))
                .Any(i => i.Calls(forget)), "Explicit player court departure clears the saved preference through the UI");
            Patch(AccessTools.PropertyGetter(typeof(CourtAgendaBehavior), "Current"), nameof(Court));
            Patch(AccessTools.PropertyGetter(typeof(Clan), "Name"), nameof(ClanName));
            var noble = AccessTools.Method(typeof(NobleClanEligibilityHelper), "IsLiveNobleClan");
            h.Unpatch(noble, HarmonyPatchType.Prefix, h.Id);
            CheckAlignment(check);
            Patch(noble, nameof(NotNoble));
            Patch(AccessTools.Method(typeof(IdeologyBehavior), "CalculateRawIdeologyScores"), nameof(Scores));
            CheckPrivateWarAbsence(check);
            CheckRebelCourtAbsence(check);
            CheckNpcFounding(check);
        }
        finally
        {
            PoliticalContextBehavior.Clear();
            _court = null;
            Messages.Clear();
            h.UnpatchAll(h.Id);
            AccessTools.PropertySetter(ManagerType, "Instance").Invoke(null, new object[] { oldInstance });
            Realms.Clear(); Crowns.Clear(); Leaders.Clear();
            Preferences.Clear();
            _manager = null; _player = _ruler = _peer = null; _home = _temporary = null;
        }
    }
}
