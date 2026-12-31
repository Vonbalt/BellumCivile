using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using BellumCivile;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

internal static class FiefDesireTests
{
    private static T Blank<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));
    private static readonly Dictionary<Clan, List<Hero>> Adults = new Dictionary<Clan, List<Hero>>();
    private static readonly Dictionary<Clan, int> Fiefs = new Dictionary<Clan, int>();
    private static readonly TraitObject Generosity = Blank<TraitObject>(), Honor = Blank<TraitObject>(), Mercy = Blank<TraitObject>();
    private static Kingdom _realm;
    private static Clan _ruler;
    private static Hero _child, _retainer;
    private static int _tier, _generosity, _honor, _mercy, _reads, _vacancies;
    private static bool _endowed;
    private static bool Skip() => false;
    private static bool Realm(ref Kingdom __result) { __result = _realm; return false; }
    private static bool Ruler(ref Clan __result) { __result = _ruler; return false; }
    private static bool Houses(ref MBReadOnlyList<Clan> __result) { __result = new MBReadOnlyList<Clan>(Adults.Keys.ToList()); return false; }
    private static bool Tier(ref int __result) { __result = _tier; return false; }
    private static bool Holdings(Clan __instance, ref MBReadOnlyList<Town> __result)
    {
        __result = new MBReadOnlyList<Town>(Enumerable.Repeat<Town>(null, Fiefs[__instance]).ToList());
        return false;
    }
    private static bool Members(Clan __0, ref IEnumerable<Hero> __result) { _reads++; __result = Adults[__0]; return false; }
    private static bool Child(Hero __instance, ref bool __result) { __result = __instance == _child; return false; }
    private static bool Retainer(Hero __0, ref bool __result) { __result = __0 == _retainer; return false; }
    private static bool Supported(ref bool __result) { __result = _endowed; return false; }
    private static bool Vacancies(ref int __result) { __result = _vacancies; return false; }
    private static bool Relation(ref int __result) { __result = 60; return false; }
    private static bool Trait(MethodBase __originalMethod, ref TraitObject __result)
    {
        __result = __originalMethod.Name == "get_Generosity" ? Generosity :
            __originalMethod.Name == "get_Honor" ? Honor : __originalMethod.Name == "get_Mercy" ? Mercy : null;
        return false;
    }
    private static bool Level(TraitObject __0, ref int __result)
    {
        __result = __0 == Generosity ? _generosity : __0 == Honor ? _honor : __0 == Mercy ? _mercy : 0;
        return false;
    }

    internal static void Run(Action<bool, string> check)
    {
        var hooks = new Harmony("bellum.tests.fief_desire");
        void Patch(MethodBase m, string name) => hooks.Patch(m, prefix: new HarmonyMethod(typeof(FiefDesireTests), name));
        void Getter(Type type, string property, string name) => Patch(AccessTools.PropertyGetter(type, property), name);
        void Set(object o, string field, object value) => AccessTools.Field(o.GetType(), field).SetValue(o, value);
        var oldRegistry = LordshipBehavior.Instance;
        var registry = new LordshipBehavior();
        Clan House(string id)
        {
            var house = Blank<Clan>();
            house.StringId = id;
            Adults[house] = Enumerable.Range(0, 8).Select(i =>
            {
                var hero = Blank<Hero>();
                hero.StringId = id + i;
                Set(hero, "_clan", house);
                Set(hero, "_characterObject", Blank<CharacterObject>());
                Set(hero, "_heroState", Hero.CharacterStates.Active);
                AccessTools.PropertySetter(typeof(Hero), "Occupation").Invoke(hero, new object[] { Occupation.Lord });
                return hero;
            }).ToList();
            Set(house, "_leader", Adults[house][0]);
            Set(house, "_heroesCache", new MBList<Hero>());
            Set(house, "_companionsCache", new MBList<Hero>());
            Fiefs[house] = 2;
            return house;
        }
        try
        {
            _realm = Blank<Kingdom>();
            var voter = House("voter");
            var friend = House("friend");
            Getter(typeof(Clan), "Kingdom", nameof(Realm));
            Getter(typeof(Clan), "Tier", nameof(Tier));
            Getter(typeof(Clan), "Fiefs", nameof(Holdings));
            Getter(typeof(Kingdom), "RulingClan", nameof(Ruler));
            Getter(typeof(Kingdom), "Clans", nameof(Houses));
            foreach (string name in new[] { "CurrentTotalStrength", "Influence", "IsUnderMercenaryService", "IsMinorFaction", "IsEliminated" })
                Getter(typeof(Clan), name, nameof(Skip));
            Getter(typeof(Hero), "IsChild", nameof(Child));
            foreach (string name in new[] { "Generosity", "Mercy", "Honor", "Calculating" })
                Getter(typeof(DefaultTraits), name, nameof(Trait));
            Patch(AccessTools.Method(typeof(Hero), "GetTraitLevel"), nameof(Level));
            Patch(AccessTools.Method(typeof(Hero), "GetRelation", new[] { typeof(Hero) }), nameof(Relation));
            Patch(AccessTools.Method(typeof(HouseholdMembership), "Members"), nameof(Members));
            Patch(AccessTools.Method(typeof(HouseholdMembership), "IsRetainer"), nameof(Retainer));
            Patch(AccessTools.Method(typeof(LordshipBehavior), "HasServiceSupport"), nameof(Supported));
            Patch(AccessTools.Method(typeof(LordshipBehavior), "CountVacancies"), nameof(Vacancies));
            AccessTools.PropertySetter(typeof(LordshipBehavior), "Instance").Invoke(null, new object[] { registry });
            Set(registry, "_ready", true);

            int Practical() => ClanFiefDesireHelper.CalculatePracticalFiefs(voter);
            int Desired() => FactionObject.CalculateDesiredFiefs(voter);
            float Pressure() => ClanFiefDesireHelper.CalculateRebelliousFiefDesirePressure(voter);
            float Score(Clan candidate) => FiefNominationHelper.ScoreCandidate(voter, candidate, _realm, null, friend, null).Score
                - _tier * BellumCivileConstants.FiefCandidateRenownTierScale;
            _tier = 5;
            check(Practical() == 4 && Desired() == 4 && Pressure() == 20, "Eight adults support four estates at tier five");
            int scans = _reads;
            for (int i = 0; i < 1000; i++) Practical();
            check(_reads == scans, "A thousand repeated assessments reuse the household snapshot");
            check(Score(voter) == 60 && Score(friend) == 85, "A friendly capturer beats an equally needy neutral voter, 85 to 60");
            Fiefs[voter] = 4;
            check(Score(voter) == -15 && Score(friend) == 85, "Satisfaction reduces self-interest without changing a rival's need");
            Fiefs[voter] = 2;
            _generosity = -1;
            check(Desired() == 5 && Practical() == 4 && Score(voter) == 85, "Greed adds one personal holding and one self bonus");
            _ruler = voter;
            check(Score(voter) == 85, "A greedy ruler receives no second greed bonus");
            _ruler = null;
            _generosity = 0;
            _mercy = 1;
            check(Score(voter) == 60 && Score(friend) == 91, "Mercy rewards others, not the voter");
            _generosity = 1;
            check(Score(voter) == 40 && Score(friend) == 99, "Generosity curbs personal ambition and helps other houses");
            _generosity = _mercy = 0;
            Adults[voter].RemoveRange(3, 5);
            HouseholdMembership.Invalidate(voter);
            check(Desired() == 2 && Pressure() == 0, "A reduced household with three adults is content with two fiefs");
            Set(Adults[voter][2], "_heroState", Hero.CharacterStates.Prisoner);
            HouseholdMembership.Invalidate(voter);
            check(Practical() == 2, "Temporary imprisonment does not shrink a house's practical need");
            Set(Adults[voter][2], "_heroState", Hero.CharacterStates.Active);
            _honor = _generosity = -2;
            check(Desired() == 4 && Pressure() == 20 && Practical() == 2, "Dishonor and greed add political pressure, not administrative capacity");
            _ruler = friend;
            Fiefs[friend] = 4;
            check(ClanFiefDesireHelper.CalculateRulerHoardingPressure(voter) == 0,
                "Personal ambition alone does not count as unmet realm demand");
            Fiefs[voter] = 1;
            check(ClanFiefDesireHelper.CalculateRulerHoardingPressure(voter) == BellumCivileConstants.RebelliousRulerHoardingIntentPerFief,
                "One genuinely missing estate puts one surplus Crown holding in dispute");
            _ruler = null;
            Fiefs[voter] = 5;
            check(!FiefNominationHelper.IsWithinOrdinaryOwnershipCeiling(voter), "A greedy leader cannot raise the ordinary eligibility ceiling");
            _honor = _generosity = 1;
            Fiefs[voter] = 0;
            check(Desired() == 1 && Pressure() == 20, "Even a modest landless house wants a first seat and retains its landless pressure");
            _honor = 0;
            _generosity = -1;
            check(Score(voter) == 85, "A greedy landless lord does not apply the landless penalty to himself");
            _generosity = 0;
            _child = Adults[voter][2];
            HouseholdMembership.Invalidate(voter);
            check(Practical() == 1, "Children do not count as serving adults");
            _retainer = _child;
            _child = null;
            HouseholdMembership.Invalidate(voter);
            check(Practical() == 1, "An unsupported retainer cannot fill an office");
            _vacancies = 1;
            Fiefs[voter] = 1;
            check(Practical() == 2, "Acquiring a vacant lordship adds potential service capacity");
            _vacancies = 0;
            AccessTools.PropertySetter(typeof(LordshipBehavior), "Revision").Invoke(registry, new object[] { 1 });
            check(Practical() == 1, "A lordship change invalidates the capacity snapshot");
            _endowed = true;
            AccessTools.PropertySetter(typeof(LordshipBehavior), "Revision").Invoke(registry, new object[] { 2 });
            check(Practical() == 2, "A supported retainer counts without an additional vacancy");
            for (_tier = 0; _tier <= 6; _tier++)
                check(ClanFiefDesireHelper.CalculatePracticalFiefs(friend) == Math.Max(1, Math.Min(4, _tier - 1)),
                    "Tier and household limits both apply at tier " + _tier);
        }
        finally
        {
            HouseholdMembership.Invalidate();
            AccessTools.PropertySetter(typeof(LordshipBehavior), "Instance").Invoke(null, new object[] { oldRegistry });
            hooks.UnpatchAll(hooks.Id);
            Adults.Clear();
            Fiefs.Clear();
        }
    }
}
