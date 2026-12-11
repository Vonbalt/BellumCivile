using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using System.Threading.Tasks;
using BellumCivile;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Library;

internal static class ArmyApiTests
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

    private static readonly Dictionary<MobileParty, Hero> Leaders = new Dictionary<MobileParty, Hero>();
    private static Hero _main;
    private static int _relation;
    private static bool Leader(MobileParty __instance, ref Hero __result) { __result = Leaders[__instance]; return false; }
    private static bool Player(ref Hero __result) { __result = _main; return false; }
    private static bool Relation(ref int __result) { __result = _relation; return false; }
    private static bool Enabled(ref bool __result) { __result = true; return false; }
    private static bool Kingdoms(ref MBReadOnlyList<Kingdom> __result)
    {
        __result = new MBReadOnlyList<Kingdom>(Leaders.Values.Select(hero => hero.Clan.Kingdom).Distinct());
        return false;
    }
    private static bool Clans(ref MBReadOnlyList<Clan> __result)
    {
        __result = new MBReadOnlyList<Clan>(Leaders.Values.Select(hero => hero.Clan).Distinct());
        return false;
    }
    private static T Blank<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));
    private static void Set(object obj, string field, object value) => AccessTools.Field(obj.GetType(), field).SetValue(obj, value);

    internal static void Run(Action<bool, string> check)
    {
        var old = Campaign.Current;
        var h = new Harmony("bellum.tests.army-api");
        var realm = Blank<Kingdom>(); realm.StringId = "realm";
        void Current(Campaign c) => AccessTools.PropertySetter(typeof(Campaign), "Current").Invoke(null, new object[] { c });
        bool Rejected() { try { BellumIntegration.IsTemporaryWarRealm(realm); return false; } catch (InvalidOperationException) { return true; } }
        MobileParty Party(string id, Clan clan = null)
        {
            var party = Blank<MobileParty>();
            var hero = Blank<Hero>(); hero.StringId = id;
            if (clan == null)
            {
                clan = Blank<Clan>(); clan.StringId = id;
                Set(clan, "_kingdom", realm); Set(clan, "_leader", hero);
            }
            Set(hero, "_clan", clan); Set(hero, "_heroState", Hero.CharacterStates.Active);
            Leaders.Add(party, hero);
            return party;
        }
        try
        {
            void Patch(System.Reflection.MethodInfo method, string name) => h.Patch(method, prefix: new HarmonyMethod(typeof(ArmyApiTests), name));
            Patch(AccessTools.PropertyGetter(typeof(Kingdom), "All"), nameof(Kingdoms));
            Patch(AccessTools.Method(typeof(Kingdom), "IsAtWarWith"), nameof(Enabled));
            Current(null);
            check(Rejected(), "Requires an active campaign");
            var campaign = Blank<Campaign>(); Current(campaign);
            var manager = new Manager(); campaign.AddCampaignBehaviorManager(manager);
            manager.Items.Add(new BellumIntegrationBehavior());
            check(Task.Run(Rejected).Result, "Rejects calls off the campaign thread");
            var council = new PrivyCouncilBehavior();
            manager.Items.Add(council);
            manager.Items.Add(new FeudalTitleBehavior());
            var records = (List<PrivyCouncilOfficeRecord>)AccessTools.Field(typeof(PrivyCouncilBehavior), "_officeRecords").GetValue(council);
            var office = new PrivyCouncilOfficeRecord(realm.StringId, PrivyCouncilOffice.Marshal, 0);
            records.Add(office);
            var options = typeof(BellumIntegration).Assembly.GetType("BellumCivile.BellumCivileOptions", true);
            Patch(AccessTools.PropertyGetter(typeof(MobileParty), "LeaderHero"), nameof(Leader));
            Patch(AccessTools.PropertyGetter(typeof(Clan), "All"), nameof(Clans));
            Patch(AccessTools.PropertyGetter(typeof(Hero), "MainHero"), nameof(Player));
            Patch(AccessTools.PropertyGetter(options, "EnableFeudalArmySummons"), nameof(Enabled));
            Patch(AccessTools.PropertyGetter(options, "EnableRebelliousArmyRefusal"), nameof(Enabled));
            Patch(AccessTools.Method(typeof(CharacterRelationManager), "GetHeroRelation"), nameof(Relation));
            Patch(AccessTools.Method(typeof(Hero), "GetRelation", new[] { typeof(Hero) }), nameof(Relation));
            var ruler = Party("ruler"); var peer = Party("peer"); var target = Party("target");
            var clan = Leaders[peer].Clan;
            Set(realm, "_rulingClan", Leaders[ruler].Clan);
            _relation = 60;
            check(!BellumIntegration.IsTemporaryWarRealm(realm) && BellumIntegration.HasRealmArmyCommand(Leaders[ruler].Clan)
                && BellumIntegration.CanSummonArmyParty(ruler, target), "Ruling clan has ordinary realm command");
            check(!BellumIntegration.CanSummonArmyParty(null, target) && !BellumIntegration.CanSummonArmyParty(peer, peer)
                && BellumIntegration.CanSummonArmyParty(peer, Party("kinsman", clan)), "Invalid pairs rejected; own house allowed");
            check(!BellumIntegration.CanSummonArmyParty(peer, target), "NPC friendship cannot bypass hierarchy");
            _main = Leaders[peer];
            check(BellumIntegration.CanSummonArmyParty(peer, target), "Player friendship allows a personal summons");
            _relation = 0;
            check(!BellumIntegration.CanSummonArmyParty(peer, target), "Ordinary peer cannot summon an unrelated house");
            office.Appoint(clan.StringId, 1);
            check(BellumIntegration.IsRealmMarshal(clan) && BellumIntegration.HasRealmArmyCommand(clan)
                && BellumIntegration.CanSummonArmyParty(peer, target), "Serving Marshal may call across the hierarchy");
            Set(_main, "_heroState", Hero.CharacterStates.Prisoner);
            check(BellumIntegration.IsRealmMarshal(clan) && !BellumIntegration.HasRealmArmyCommand(clan), "Captivity suspends authority but preserves office");
            Set(clan, "_kingdom", Blank<Kingdom>());
            check(!BellumIntegration.CanSummonArmyParty(ruler, peer) && !BellumIntegration.IsRealmMarshal(clan)
                && records.Count == 1, "Foreign party rejected without creating a council");
            _relation = -100;
            check(!BellumIntegration.CanSummonArmyParty(ruler, target), "Hostility can prevent a royal summons");
            realm.StringId = "bc_feud_test";
            check(BellumIntegration.IsTemporaryWarRealm(realm) && BellumIntegration.CanSummonArmyParty(target, ruler),
                "Active feud sides waive ordinary hierarchy and hostility restrictions");
        }
        finally
        {
            h.UnpatchAll(h.Id); Leaders.Clear(); _main = null; Current(old);
        }
    }
}
