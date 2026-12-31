using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using BellumCivile;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Library;

internal static class MarriageStandingTests
{
    private static Clan _player;
    private static Kingdom _employer, _target;
    private static bool Player(ref Clan __result) { __result = _player; return false; }
    private static bool NoRealms(ref MBReadOnlyList<Kingdom> __result)
    { __result = new MBReadOnlyList<Kingdom>(Array.Empty<Kingdom>()); return false; }
    private static bool Empty(ref IEnumerable<Hero> __result) { __result = Array.Empty<Hero>(); return false; }
    private static bool Minority(ref bool __result) { __result = true; return false; }
    private static bool Peace(ref bool __result) { __result = false; return false; }
    private static bool Side(Clan __instance, ref IFaction __result)
    { __result = __instance == _player ? _employer : _target; return false; }
    private static bool Hostile(IFaction __0, IFaction __1, ref bool __result)
    { __result = __0 is Kingdom && __1 == _target && __0 != __1; return false; }

    private static void CheckMarket(Action<bool, string> check, Clan player, Clan npc, Kingdom home, Kingdom enemy)
    {
        _player = player;
        var harmony = new Harmony("bellum.test.marriage_standing");
        void Patch(System.Reflection.MethodInfo target, string method) =>
            harmony.Patch(target, prefix: new HarmonyMethod(typeof(MarriageStandingTests), method));
        try
        {
            Patch(AccessTools.PropertyGetter(typeof(Clan), "PlayerClan"), nameof(Player));
            Patch(AccessTools.PropertyGetter(typeof(Clan), "IsMinorFaction"), nameof(Minority));
            Patch(AccessTools.PropertyGetter(typeof(Kingdom), "All"), nameof(NoRealms));
            Patch(AccessTools.Method(typeof(HouseholdMembership), "Members"), nameof(Empty));
            var helper = typeof(BellumMarriageStrategyHelper);
            var collect = AccessTools.Method(AccessTools.Inner(helper, "EvaluationContext"), "CollectParticipants");
            var participants = new Dictionary<Clan, List<Hero>>();
            var realms = new Dictionary<Clan, Kingdom>();
            collect.Invoke(null, new object[] { false, null, null, true, participants, realms });
            check(participants.Count == 0, "Disabling player offers also excludes the independent player");
            collect.Invoke(null, new object[] { true, null, null, true, participants, realms });
            check(participants.ContainsKey(player) && realms[player] == null,
                "An independent captain is in the market even without a kingdom roster");
            check(!(bool)AccessTools.Method(helper, "IsStrategicMarriageClanAllowed").Invoke(null, new object[] { npc, true }),
                "Opening player offers does not open NPC minor companies");

            Patch(AccessTools.Method(typeof(Clan), "IsAtWarWith"), nameof(Peace));
            Patch(AccessTools.PropertyGetter(typeof(Clan), "MapFaction"), nameof(Side));
            Patch(AccessTools.Method(typeof(FactionManager), "IsAtWarAgainstFaction"), nameof(Hostile));
            _employer = _target = home;
            check(!MarriageParticipantPolicy.AtWar(player, npc), "Fighting on the same side permits a proposal");
            _employer = enemy;
            check(MarriageParticipantPolicy.AtWar(player, npc), "A hostile employer blocks the match even if clan stances are neutral");
        }
        finally { harmony.UnpatchAll(harmony.Id); }
    }

    private sealed class Store : IDataStore
    {
        private readonly Dictionary<string, object> _data = new Dictionary<string, object>();
        public bool IsLoading { get; set; }
        public bool IsSaving => !IsLoading;
        public bool SyncData<T>(string key, ref T value)
        {
            if (IsSaving) _data[key] = value;
            else if (_data.TryGetValue(key, out var saved)) value = (T)saved;
            else return false;
            return true;
        }
    }

    internal static void Run(Action<bool, string> check)
    {
        T Blank<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));
        var clan = Blank<Clan>();
        var a = Blank<Kingdom>();
        var b = Blank<Kingdom>();
        var c = Blank<Kingdom>();
        var d = Blank<Kingdom>();
        CheckMarket(check, clan, Blank<Clan>(), a, b);
        var history = new MercenaryRelationMemoryBehavior();
        MarriageStanding Status(Kingdom observer, Kingdom employer, double day, bool landed = false)
        {
            var rep = history.Reputation(clan, observer, day);
            return MarriageStandingRules.Classify(employer != null, employer == observer, landed,
                rep.Experienced, rep.Renowned, rep.Established);
        }
        check(Status(a, null, 0).Reluctance() == 35 && Status(a, null, 0, true).Reluctance() == 10,
            "A landless stranger and a landed independent house have different prospects");
        history.BeginService(clan, a, 1);
        history.BeginService(clan, a, 5);
        check(Status(a, a, 15).Reluctance() == 10 && Status(b, a, 15).Reluctance() == 20,
            "A new contract helps locally but does not make a captain a vassal");
        history.EndService(clan, 46);
        history.EndService(clan, 48);
        check(Status(a, null, 120) == MarriageStanding.Unknown, "Idle days and duplicate end events do not count");
        history.BeginService(clan, b, 120);
        history.EndService(clan, 170);
        check(Status(b, null, 180).Reluctance() == 25, "Experience persists between contracts");
        history.BeginService(clan, a, 180);
        var store = new Store();
        history.SyncData(store);
        history = new MercenaryRelationMemoryBehavior();
        store.IsLoading = true;
        history.SyncData(store);
        history.BeginService(clan, a, 200);
        check(Status(a, a, 234.99) == MarriageStanding.Local && Status(a, a, 235).Reluctance() == 5,
            "45 + 55 days with one realm, including the live contract across reload");
        history.BeginService(clan, c, 235);
        check(Status(a, c, 240) == MarriageStanding.Former && Status(b, c, 300) != MarriageStanding.Former,
            "Contracts count toward their own employer only");
        check(Status(d, c, 284.99) == MarriageStanding.Hired && Status(d, c, 285).Reluctance() == 15,
            "International recognition takes three different employers with 50 days each");
        history.EndService(clan, 285);
        check(Status(d, null, 380) == MarriageStanding.Renowned && Status(a, null, 380).Reluctance() == 10
            && !history.Reputation(Blank<Clan>(), a, 380).Experienced, "Credit belongs to one company; reputation never stacks");
        int[] gaps = { 0, 18, 30, 42, 54, 66, 78 };
        for (int own = 0; own <= 6; own++)
        for (int other = 0; other <= 6; other++)
            check(MarriageHealthRules.RankGap(own, other) == gaps[Math.Max(0, own - other)],
                $"Shared tier prejudice {own} vs {other}");
        check(MarriageStanding.Sworn.Reluctance() == 0 && MarriageStanding.Unknown.Provision(false) == 0
            && MarriageStanding.Renowned.Provision(false) == 10 && MarriageStanding.Established.Provision(true) == 15,
            "Household provision reflects the receiving home, not a dynastic alliance");
    }
}
