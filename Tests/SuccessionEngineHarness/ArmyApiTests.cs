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
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.Core;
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
    private static int _marchCalls;
    private static Kingdom _ally, _enemy;
    private static bool _sharedWar;
    private static bool Allies(ref MBReadOnlyList<Kingdom> __result)
    {
        __result = new MBReadOnlyList<Kingdom>(new[] { _ally });
        return false;
    }
    private static bool Enemies(ref MBReadOnlyList<IFaction> __result)
    {
        __result = new MBReadOnlyList<IFaction>(new IFaction[] { _enemy });
        return false;
    }
    private static bool War(Kingdom __instance, IFaction __0, ref bool __result)
    {
        __result = _ally == null || (__0 == _enemy && (__instance != _ally || _sharedWar));
        return false;
    }
    private static bool SimulateEscort(MobileParty __instance, MobileParty __0)
    {
        _marchCalls++;
        Set(__instance, "_targetParty", __0);
        Set(__instance, "_defaultBehavior", AiBehavior.GoAroundParty);
        return false;
    }
    private static bool SimulateDefense(MobileParty __instance, Settlement __0)
    {
        SimulateMovement(__instance, __0);
        Set(__instance, "_defaultBehavior", AiBehavior.DefendSettlement);
        return false;
    }
    private static bool SimulateVisit(MobileParty __instance, Settlement __0)
    {
        SimulateMovement(__instance, __0);
        Set(__instance, "_defaultBehavior", AiBehavior.GoToSettlement);
        return false;
    }
    private static bool SimulatePatrol(MobileParty __instance, Settlement __0)
    {
        SimulateMovement(__instance, __0);
        Set(__instance, "_defaultBehavior", AiBehavior.PatrolAroundPoint);
        return false;
    }
    private static bool SimulateHold(MobileParty __instance)
    {
        Set(__instance, "_defaultBehavior", AiBehavior.Hold);
        return false;
    }
    private static bool SimulateRaid(MobileParty __instance, Settlement __0)
    {
        SimulateMovement(__instance, __0);
        Set(__instance, "_defaultBehavior", AiBehavior.RaidSettlement);
        return false;
    }
    private static bool SimulateMovement(MobileParty __instance, Settlement __0)
    {
        _marchCalls++;
        Set(__instance, "_defaultBehavior", AiBehavior.BesiegeSettlement);
        Set(__instance, "_targetSettlement", __0);
        return false;
    }
    private static bool Leader(MobileParty __instance, ref Hero __result) { __result = Leaders[__instance]; return false; }
    private static bool Player(ref Hero __result) { __result = _main; return false; }
    private static bool Relation(ref int __result) { __result = _relation; return false; }
    private static bool Enabled(ref bool __result) { __result = true; return false; }
    private static bool Disabled(ref bool __result) { __result = false; return false; }
    private static bool ArmyRealm(Army __instance, ref Kingdom __result) { __result = __instance.LeaderParty.LeaderHero.Clan.Kingdom; return false; }
    private static bool PartyOf(Hero __instance, ref MobileParty __result) { __result = Leaders.First(p => p.Value == __instance).Key; return false; }
    private static bool Owner(ref IFaction __result) { __result = _enemy; return false; }
    private static bool Now(ref CampaignTime __result) { __result = CampaignTime.Zero; return false; }
    private static bool Label(ref TaleWorlds.Localization.TextObject __result)
    { __result = new TaleWorlds.Localization.TextObject("{=!}Test"); return false; }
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

    internal static void Run(Action<bool, string> check, string game)
    {
        var assembly = typeof(BellumIntegration).Assembly;
        var behavior = assembly.GetType("BellumCivile.Behaviors.RoyalArmyOrdersBehavior", true);
        var commandType = assembly.GetType("BellumCivile.RoyalCommand", true);
        var brief = AccessTools.Method(assembly.GetType("BellumCivile.ViewModelMixin.RoyalArmyOrdersMixin", true), "PendingObjective");
        var notice = AccessTools.Method(behavior, "DispersalNotice");
        foreach (object kind in Enum.GetValues(commandType))
        {
            var objective = (TaleWorlds.Localization.TextObject)brief.Invoke(null, new[] { kind, new TaleWorlds.Localization.TextObject("TestTarget") });
            check(objective.ToString().Contains("TestTarget"), "Pending destination: " + kind);
            var failure = (TaleWorlds.Localization.TextObject)notice.Invoke(null, new[] { kind, false });
            check(failure.Value.Contains("{COMMANDER}") && failure.Value.Contains("{TARGET}") == (kind.ToString() != "Support"),
                "Dispersal notice uses only available targets: " + kind);
        }
        var lost = (TaleWorlds.Localization.TextObject)notice.Invoke(null, new[] { Enum.Parse(commandType, "Support"), true });
        check(lost.Value.Contains("BC_Orders_EscortLost") && !lost.Value.Contains("{TARGET}"), "Supported army disperses first");
        var travel = AccessTools.Method(assembly.GetType("BellumCivile.RoyalMessenger", true), "Duration");
        double Days(float distance, int cap) => (double)travel.Invoke(null, new object[] { distance, cap });
        check(Days(0, 3) == 0 && Days(300, 3) == 2.5 && Days(900, 3) == 3, "Messenger travel scales with distance up to cap");
        check(Days(-1, 3) == 3 && Days(900, 0) == 0 && Days(900, 10) == 7.5, "Unknown location and custom messenger caps");
        var waiting = AccessTools.Method(behavior, "Waiting");
        bool Waiting(double now, bool busy) => (bool)waiting.Invoke(null, new object[] { now, 12.5d, busy });
        check(Waiting(12.49, false) && !Waiting(12.5, false), "No action before arrival; free commander responds on delivery");
        check(Waiting(12.5, true) && !Waiting(13, false) && Waiting(15.49, true) && !Waiting(15.5, true),
            "Busy grace runs from delivery and ends early when free");
        var price = AccessTools.Method(behavior, "Price");
        int Cost(bool marshal, float? mood) => (int)price.Invoke(null, new object[] { marshal, mood });
        check(Cost(true, -100) == 50 && Cost(true, null) == 50, "Marshal orders ignore faction mood");
        bool CanBoost(float value) => (bool)AccessTools.Method(behavior, "CanBoost").Invoke(null, new object[] { value });
        check(CanBoost(0) && CanBoost(90) && CanBoost(90.5f) && !CanBoost(91) && !CanBoost(100),
            "Support follows the native displayed cohesion cutoff for a ten-point boost");
        check(Cost(false, 60) == 75 && Cost(false, 20) == 90 && Cost(false, null) == 100
            && Cost(false, -20) == 100 && Cost(false, -21) == 125 && Cost(false, -60) == 150,
            "Ordinary army orders use the five court mood bands");
        var doc = new System.Xml.XmlDocument();
        doc.Load(System.IO.Path.Combine(game, @"Modules\SandBox\GUI\Prefabs\KingdomManagement\Army\ArmiesPanel.xml"));
        const string native = "//ButtonWidget[@Command.Click='ExecuteDisbandCurrentArmy' or @Command.Click='ExecuteManageArmy']";
        var buttons = doc.SelectNodes(native).Cast<System.Xml.XmlNode>().Select(n => n.OuterXml).ToArray();
        var patch = Activator.CreateInstance(assembly.GetType("BellumCivile.ViewModelMixin.RoyalArmyOrdersPatch", true));
        for (int i = 0; i < 2; i++) AccessTools.Method(patch.GetType(), "Apply", new[] { typeof(System.Xml.XmlDocument) })
            .Invoke(patch, new object[] { doc });
        check(doc.SelectNodes("//Widget[@Id='BellumArmyOrders' and not(@DataSource)]//ButtonWidget[@Command.Click='ExecuteBellumOrders']").Count == 1
            && buttons.SequenceEqual(doc.SelectNodes(native).Cast<System.Xml.XmlNode>().Select(n => n.OuterXml)),
            "Armies panel adds one Orders button and preserves Disband and Manage");
        var actions = doc.SelectNodes("//Widget[@Id='KingdomArmyDisbandButton']/../../..//ButtonWidget[@Command.Click]")
            .Cast<System.Xml.XmlElement>().Select(n => n.GetAttribute("Command.Click")).Take(4);
        check(actions.SequenceEqual(new[] { "ExecuteBellumSupport", "ExecuteDisbandCurrentArmy", "ExecuteBellumOrders", "ExecuteBellumRelease" }),
            "Support, Disband, Orders and Release appear in order without duplicate buttons");
        check(doc.SelectNodes("//Widget[@Id='KingdomArmyDisbandButton']/../../../ListPanel/Children/TextWidget" +
            "[@HeightSizePolicy='Fixed' and @SuggestedHeight='48' and @Brush.TextVerticalAlignment='Bottom']").Count == 4,
            "All four army captions reserve the same two-line space above the buttons");
        foreach (string action in new[] { "Support", "Orders", "Release" })
        {
            var column = doc.SelectSingleNode("//Widget[@Id='BellumArmy" + action + "']/../..");
            check(column?.SelectSingleNode("Children/TextWidget[@Text='@Bellum" + action + "Caption']") != null
                && column.SelectSingleNode(".//*[@DataSource='{..}' or @IsHidden='@IsMainArmy']") == null
                && (action == "Release" ? column.SelectSingleNode(".//*[@IntText]") == null
                    : column.SelectSingleNode(".//*[@IntText='@Bellum" + action + "Cost']") != null),
                action + " has its own caption and correct influence display");
        }
        var status = doc.SelectSingleNode("//ListPanel[@IsVisible='@BellumArmyStatusVisible']/Children");
        check(status?.SelectSingleNode("RichTextWidget[@Text='@Behavior' and @Command.LinkClick='ExecuteLink']") != null
            && status.SelectSingleNode("ButtonWidget[@Command.Click='ExecuteShowOnMap' and @IsEnabled='@CanShowLocationOfCurrentArmy']") != null,
            "Orders can show activity without changing settlement links or native map button eligibility");
        var think = new PartyThinkParams(Blank<MobileParty>());
        var fort = Blank<TaleWorlds.CampaignSystem.Settlements.Settlement>();
        think.AddBehaviorScore((AIBehaviorData.Invalid, 12f));
        for (int i = 0; i < 2; i++) AccessTools.Method(behavior, "PreferOrder").Invoke(null, new object[] { think, fort, AiBehavior.BesiegeSettlement });
        check(think.AIBehaviorScores.Count == 2 && think.AIBehaviorScores[1].Item1.Party == fort
            && think.AIBehaviorScores[1].Item2 > 12 && think.AIBehaviorScores[0].Item2 == 12,
            "Royal siege takes priority without duplicating the target or deleting native choices");
        var old = Campaign.Current;
        var h = new Harmony("bellum.tests.army-api");
        var dayTicks = AccessTools.Field(typeof(CampaignTime), "TimeTicksPerDay");
        var oldDayTicks = dayTicks.GetValue(null);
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
            Patch(AccessTools.Method(typeof(Kingdom), "IsAtWarWith"), nameof(War));
            Current(null);
            check(Rejected(), "Requires an active campaign");
            var campaign = Blank<Campaign>(); Current(campaign);
            var manager = new Manager(); campaign.AddCampaignBehaviorManager(manager);
            manager.Items.Add(new BellumIntegrationBehavior());
            manager.Items.Add((CampaignBehaviorBase)Activator.CreateInstance(behavior));
            check(!BellumIntegration.HasActiveRoyalOrders(null) && !BellumIntegration.HasActiveRoyalOrders(Blank<Army>()),
                "Missing armies and orders do not reserve command");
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
            // Exercise native SetPartyAiAction, substituting only the map movement itself.
            Patch(AccessTools.Method(typeof(MobileParty), "SetMoveBesiegeSettlement"), nameof(SimulateMovement));
            Patch(AccessTools.Method(typeof(MobileParty), "SetMoveGoToSettlement"), nameof(SimulateVisit));
            Patch(AccessTools.Method(typeof(MobileParty), "SetMoveDefendSettlement"), nameof(SimulateDefense));
            Patch(AccessTools.Method(typeof(MobileParty), "SetMovePatrolAroundSettlement"), nameof(SimulatePatrol));
            Patch(AccessTools.Method(typeof(MobileParty), "SetMoveModeHold"), nameof(SimulateHold));
            Patch(AccessTools.Method(typeof(BellumCivileLogger), "Log"), nameof(SkipLog));
            var army = Blank<Army>();
            Set(army, "<LeaderParty>k__BackingField", peer);
            var order = Activator.CreateInstance(assembly.GetType("BellumCivile.RoyalArmyOrder", true));
            Set(order, "Army", army);
            Set(order, "Commander", Leaders[peer]);
            Set(order, "Target", fort);
            var original = Blank<Settlement>();
            SimulateMovement(peer, original);
            _marchCalls = 0;
            void March() => AccessTools.Method(behavior, "March").Invoke(null, new[] { order });
            March();
            check(peer.TargetSettlement == fort && _marchCalls == 1, "Royal orders replace an existing native siege destination");
            March();
            check(_marchCalls == 1, "Hourly review does not restart an unchanged march");
            Set(order, "Target", original);
            March();
            check(peer.TargetSettlement == original && _marchCalls == 2, "A replacement order redirects the marching party");
            var partyBase = Blank<PartyBase>();
            Set(peer, "<Party>k__BackingField", partyBase);
            var camp = Blank<BesiegerCamp>();
            var siege = Blank<SiegeEvent>();
            Set(siege, "BesiegedSettlement", original);
            Set(camp, "<SiegeEvent>k__BackingField", siege);
            Set(peer, "_besiegerCamp", camp);
            bool AtObjective() => (bool)AccessTools.Method(behavior, "AtObjective").Invoke(null, new[] { peer, order });
            void CheckProtection(Settlement site, AiBehavior movement)
            {
                var decision = new PartyThinkParams(peer);
                decision.AddBehaviorScore((new AIBehaviorData(fort, AiBehavior.BesiegeSettlement,
                    MobileParty.NavigationType.Default, false, false, false), 99f));
                int before = _marchCalls;
                AccessTools.Method(behavior, "ProtectObjective").Invoke(null, new[] { decision, order });
                var best = decision.AIBehaviorScores.OrderByDescending(p => p.Item2).First().Item1;
                check(decision.DoNotChangeBehavior && best.Party == site && best.AiBehavior == movement && before == _marchCalls,
                    "Protect " + movement + " against a competing castle without restarting movement");
            }
            check(AtObjective(), "Recognize an active siege before the assault");
            CheckProtection(original, AiBehavior.BesiegeSettlement);
            Set(siege, "BesiegedSettlement", fort);
            check(!AtObjective(), "Do not lock an unrelated siege");
            Set(peer, "_besiegerCamp", null);
            Patch(AccessTools.Method(typeof(MobileParty), "SetMoveRaidSettlement"), nameof(SimulateRaid));
            var first = Blank<Settlement>(); first.StringId = "village1";
            var second = Blank<Settlement>(); second.StringId = "village2";
            var remaining = new List<string> { first.StringId, second.StringId };
            Set(order, "RemainingVillages", remaining);
            Set(order, "RaidTarget", first);
            March();
            check(peer.TargetSettlement == first && peer.DefaultBehavior == AiBehavior.RaidSettlement,
                "Changing a siege to a raid targets the village, not its bound castle");
            var battle = Blank<MapEvent>();
            var attacker = Blank<MapEventSide>();
            Set(attacker, "_mapEvent", battle);
            Set(attacker, "<LeaderParty>k__BackingField", partyBase);
            Set(battle, "_sides", new[] { Blank<MapEventSide>(), attacker });
            Set(partyBase, "_mapEventSide", attacker);
            var raid = Blank<RaidEventComponent>();
            Set(battle, "<Component>k__BackingField", raid);
            Set(raid, "<MapEventSettlement>k__BackingField", first);
            check(AtObjective(), "Recognize the attacker's raid at the assigned village");
            CheckProtection(first, AiBehavior.RaidSettlement);
            Set(raid, "<MapEventSettlement>k__BackingField", second);
            check(!AtObjective(), "Do not lock an unrelated village raid");
            Set(partyBase, "_mapEventSide", null);
            var instance = manager.Items.Single(b => b.GetType() == behavior);
            var orders = (System.Collections.IDictionary)AccessTools.Field(behavior, "_orders").GetValue(instance);
            orders.Add(army, order);
            var village = Blank<Village>();
            var owner = Blank<PartyBase>();
            Set(village, "_owner", owner);
            Set(owner, "<Settlement>k__BackingField", first);
            void Loot() => AccessTools.Method(behavior, "OnLooted").Invoke(instance, new object[] { village });
            Set(village, "_bound", fort);
            Loot();
            check(remaining.Count == 2, "A raid outside the ordered region leaves the objective intact");
            Set(village, "_bound", original);
            Loot();
            Loot();
            check(remaining.SequenceEqual(new[] { second.StringId }) && peer.TargetSettlement == first,
                "Looting removes one village only once without moving the army during its encounter");
            Set(order, "RaidTarget", second);
            March();
            March();
            check(peer.TargetSettlement == second && _marchCalls == 4, "The next village receives a single march command");
            Set(owner, "<Settlement>k__BackingField", second);
            Loot();
            check(remaining.Count == 0, "The last village completes the regional objective");
            orders.Clear();
            // CampaignUiStartupProbe installs the support tooltip only after GameTexts is ready.
            foreach (var patchName in new[] { "RoyalArmyDutyInactivityPatch", "RoyalArmyReinforcementPatch",
                "RoyalArmySupportPositionPatch", "RoyalArmySupportInitiativePatch", "RoyalArmySiegeReliefPatch" })
                check(h.CreateClassProcessor(assembly.GetType("BellumCivile.Patches." + patchName, true)).Patch().Count == 1,
                    patchName + " installs on the native game");
            var formation = assembly.GetType("BellumCivile.Patches.RoyalArmyFormation", true);
            float Radius(float joining) => (float)AccessTools.Method(formation, "FormationRadius").Invoke(null, new object[] { joining });
            bool Stay(float distance, bool common) => (bool)AccessTools.Method(formation, "StayTogether")
                .Invoke(null, new object[] { distance * distance, 3f, common });
            check(Radius(3f) > 0 && Radius(3f) < 1.5f && Radius(6f) == 2 * Radius(3f),
                "Support keeps inside half the encounter radius and scales with the encounter model");
            check(Stay(3.45f, true) && Stay(6f, true) && !Stay(6.1f, true) && !Stay(1f, false),
                "Close support holds formation against shared enemies, not distant or unrelated threats");
            bool ReliefRange(float distance, float radius) => (bool)AccessTools.Method(behavior, "WithinReliefRange")
                .Invoke(null, new object[] { distance, radius });
            check(ReliefRange(3.45f, 3f) && ReliefRange(6f, 3f) && !ReliefRange(6.1f, 3f)
                && !ReliefRange(3.45f, 1.5f), "Siege relief support stays within two current encounter radii");
            var begin = AccessTools.Method(behavior, "BeginDuty");
            Set(order, "Deadline", 15d);
            begin.Invoke(null, new[] { order, (object)5d });
            double Deadline() => (double)AccessTools.Field(order.GetType(), "Deadline").GetValue(order);
            check(Deadline() == 15d, "Offensive orders never gain a watch extension");
            Set(order, "RemainingVillages", null);
            Set(order, "FriendlyRealm", realm);
            Set(order, "Relieving", true);
            March();
            begin.Invoke(null, new[] { order, (object)3d });
            check(peer.DefaultBehavior == AiBehavior.DefendSettlement && peer.TargetSettlement == original
                && Deadline() == 15d, "Relief uses native defense without starting the garrison clock");
            Set(order, "Relieving", false);
            March();
            check(peer.DefaultBehavior == AiBehavior.GoToSettlement && peer.TargetSettlement == original,
                "Reinforce uses native settlement entry, not besiege or defend outside");
            Set(peer, "_currentSettlement", original);
            March();
            check(peer.DefaultBehavior == AiBehavior.Hold, "Reinforce holds inside the assigned settlement");
            begin.Invoke(null, new[] { order, (object)5d });
            begin.Invoke(null, new[] { order, (object)8d });
            check(Deadline() == 20d, "Duty lasts fifteen days from first arrival without refreshing");
            Set(order, "Patrol", true);
            March();
            check(peer.DefaultBehavior == AiBehavior.PatrolAroundPoint && peer.TargetSettlement == original,
                "Patrol uses native patrol movement around the selected settlement");
            CheckProtection(original, AiBehavior.PatrolAroundPoint);
            Set(peer, "_currentSettlement", null);
            bool WatchComplete(double day, bool arrived) => (bool)AccessTools.Method(behavior, "WatchComplete")
                .Invoke(null, new object[] { order, day, arrived });
            check(!WatchComplete(5, false) && !WatchComplete(6, true) && !WatchComplete(6.9, true)
                && WatchComplete(7, false), "Stronghold patrol lasts a day from arrival, not from departure");
            void Advance(Func<Settlement, bool> reachable)
            {
                AccessTools.Method(behavior, "AdvanceCircuit").Invoke(null, new object[] { order, new[] { first, second }, reachable });
                March();
            }
            Advance(v => true);
            check(peer.TargetSettlement == first && peer.DefaultBehavior == AiBehavior.PatrolAroundPoint,
                "Regional patrol moves from the stronghold to the nearest village");
            CheckProtection(first, AiBehavior.PatrolAroundPoint);
            Set(order, "Relieving", true);
            int beforeRelief = _marchCalls;
            March();
            March();
            CheckProtection(original, AiBehavior.DefendSettlement);
            check(peer.TargetSettlement == original && peer.DefaultBehavior == AiBehavior.DefendSettlement
                && _marchCalls == beforeRelief + 1, "A village patrol redirects to the besieged keep only once");
            Set(order, "Relieving", false);
            March();
            check(peer.TargetSettlement == first && peer.DefaultBehavior == AiBehavior.PatrolAroundPoint
                && Deadline() == 20d, "Relief returns to the interrupted village without extending duty");
            check(!WatchComplete(8, true) && !WatchComplete(8.99, false) && WatchComplete(9, true),
                "Each village receives a full day of patrol without resetting on another pass");
            Advance(v => true);
            check(peer.TargetSettlement == second, "Regional patrol skips visited villages");
            Advance(v => true);
            check(peer.TargetSettlement == original && Deadline() == 20d, "Patrol returns to the stronghold without extending duty");
            Advance(v => v != first);
            check(peer.TargetSettlement == second, "A new circuit skips disconnected villages");
            Advance(v => true);
            Advance(v => true);
            Advance(v => false);
            check(peer.TargetSettlement == original, "No reachable villages leaves the army patrolling its designated stronghold");
            Patch(AccessTools.Method(typeof(MobileParty), "SetMoveGoAroundParty"), nameof(SimulateEscort));
            var escort = AccessTools.Method(behavior, "Escort");
            int beforeEscort = _marchCalls;
            var supportThink = new PartyThinkParams(peer);
            supportThink.AddBehaviorScore((new AIBehaviorData(ruler, AiBehavior.EscortParty,
                MobileParty.NavigationType.Default, false, false, false), 10f));
            escort.Invoke(null, new object[] { peer, ruler, null });
            escort.Invoke(null, new object[] { peer, ruler, supportThink });
            var preferred = supportThink.AIBehaviorScores.OrderByDescending(p => p.Item2).First().Item1;
            check(preferred.Party == ruler && preferred.AiBehavior == AiBehavior.GoAroundParty,
                "Support selects an army-safe strategic objective over disbanding EscortParty");
            check(peer.DefaultBehavior == AiBehavior.GoAroundParty && peer.TargetParty == ruler && _marchCalls == beforeEscort + 1,
                "Support follows the moving army leader without restarting movement");
            escort.Invoke(null, new object[] { peer, target, null });
            check(peer.TargetParty == target, "Support can redirect to a different army");
            var supported = Blank<Army>();
            var third = Blank<Army>();
            Set(order, "SupportedArmy", supported);
            orders.Add(army, order);
            bool Loop(Army source, Army destination) => (bool)AccessTools.Method(behavior, "WouldLoop")
                .Invoke(instance, new object[] { source, destination });
            check(Loop(army, army) && Loop(supported, army) && !Loop(third, army),
                "Support rejects self and reciprocal orders while permitting another escort");
            var link = Activator.CreateInstance(order.GetType());
            Set(link, "SupportedArmy", third);
            orders.Add(supported, link);
            check(Loop(third, army), "Support rejects circular chains of three armies");
            orders.Clear();
            _ally = Blank<Kingdom>();
            _enemy = Blank<Kingdom>();
            Patch(AccessTools.PropertyGetter(typeof(Kingdom), "AlliedKingdoms"), nameof(Allies));
            Patch(AccessTools.PropertyGetter(typeof(Kingdom), "FactionsAtWarWith"), nameof(Enemies));
            bool Protect(Kingdom host, bool patrol) => (bool)AccessTools.Method(behavior, "CanProtect")
                .Invoke(null, new object[] { realm, host, patrol });
            _sharedWar = true;
            check(Protect(realm, true) && Protect(realm, false), "Own realm accepts both defensive orders");
            check(Protect(_ally, false) && !Protect(_ally, true), "Allies may request reinforcement but not home patrols");
            bool Relieve(IFaction besieger) => (bool)AccessTools.Method(behavior, "CanRelieve")
                .Invoke(null, new object[] { realm, besieger });
            check(Relieve(_enemy) && !Relieve(Blank<Kingdom>()) && !Relieve(null),
                "A shared war does not authorize relief against a neutral or unknown besieger");
            _sharedWar = false;
            check(!Protect(_ally, false) && !Protect(_enemy, false), "Separate peace ends allied duty and enemies cannot receive relief");
            _ally = _enemy = null;
            var clan = Leaders[peer].Clan;
            Set(realm, "_rulingClan", Leaders[ruler].Clan);
            bool Direct(Kingdom host) => (bool)AccessTools.Method(behavior, "CanDirect").Invoke(null, new object[] { host });
            _main = Leaders[ruler];
            check(Direct(realm), "Ruler may issue marching orders");
            _relation = 60;
            check(!BellumIntegration.IsTemporaryWarRealm(realm) && BellumIntegration.HasRealmArmyCommand(Leaders[ruler].Clan)
                && BellumIntegration.CanSummonArmyParty(ruler, target), "Ruling clan has ordinary realm command");
            check(!BellumIntegration.CanSummonArmyParty(null, target) && !BellumIntegration.CanSummonArmyParty(peer, peer)
                && BellumIntegration.CanSummonArmyParty(peer, Party("kinsman", clan)), "Invalid pairs rejected; own house allowed");
            check(!BellumIntegration.CanSummonArmyParty(peer, target)
                && BellumIntegration.GetArmySummonsRefusalReason(peer, target) == "NotLegalVassal",
                "NPC friendship cannot bypass hierarchy");
            _main = Leaders[peer];
            check(!Direct(realm), "Ordinary vassal cannot issue marching orders");
            check(BellumIntegration.CanSummonArmyParty(peer, target)
                && BellumIntegration.GetArmySummonsRefusalReason(peer, target) == null, "Player friendship allows a personal summons");
            _relation = 0;
            check(!BellumIntegration.CanSummonArmyParty(peer, target), "Ordinary peer cannot summon an unrelated house");
            office.Appoint(clan.StringId, 1);
            check(Direct(realm) && !Direct(_ally), "Marshal may direct only the realm's own armies");
            bool RulerLed(Hero commander) => (bool)AccessTools.Method(behavior, "IsRulerLed").Invoke(null, new object[] { realm, commander });
            check(RulerLed(Leaders[ruler]) && !RulerLed(Leaders[target]), "Marshal cannot direct the ruler's personal army");
            check(BellumIntegration.IsRealmMarshal(clan) && BellumIntegration.HasRealmArmyCommand(clan)
                && BellumIntegration.CanSummonArmyParty(peer, target), "Serving Marshal may call across the hierarchy");
            Set(_main, "_heroState", Hero.CharacterStates.Prisoner);
            check(!Direct(realm), "Captive Marshal loses marching authority");
            check(BellumIntegration.IsRealmMarshal(clan) && !BellumIntegration.HasRealmArmyCommand(clan), "Captivity suspends authority but preserves office");
            Set(clan, "_kingdom", Blank<Kingdom>());
            check(!BellumIntegration.CanSummonArmyParty(ruler, peer) && !BellumIntegration.IsRealmMarshal(clan)
                && records.Count == 1, "Foreign party rejected without creating a council");
            _relation = -100;
            check(!BellumIntegration.CanSummonArmyParty(ruler, target)
                && BellumIntegration.GetArmySummonsRefusalReason(ruler, target) == "SouredRelations",
                "Hostility can prevent a royal summons");
            _relation = 0;
            var claimant = Party("claimant"); var holder = Party("holder");
            CampaignPlannerTests.Run(check, manager.Items, realm, ruler, target, Leaders[claimant].Clan, Leaders[holder].Clan);
            _relation = -100;
            realm.StringId = "bc_feud_test";
            check(BellumIntegration.IsTemporaryWarRealm(realm) && BellumIntegration.CanSummonArmyParty(target, ruler),
                "Active feud sides waive ordinary hierarchy and hostility restrictions");

            // No live map or supplies in this fixture. Keep order acceptance, registration and revalidation real.
            dayTicks.SetValue(null, 1000L);
            realm.StringId = "realm";
            _enemy = Blank<Kingdom>();
            Patch(AccessTools.PropertyGetter(options, "EnableRoyalArmyCommands"), nameof(Enabled));
            Patch(AccessTools.PropertyGetter(typeof(CampaignTime), "Now"), nameof(Now));
            Patch(AccessTools.PropertyGetter(typeof(Hero), "PartyBelongedTo"), nameof(PartyOf));
            Patch(AccessTools.PropertyGetter(typeof(Hero), "Name"), nameof(Label));
            Patch(AccessTools.PropertyGetter(typeof(Settlement), "Name"), nameof(Label));
            Patch(AccessTools.PropertyGetter(typeof(Settlement), "MapFaction"), nameof(Owner));
            Patch(AccessTools.PropertyGetter(typeof(Settlement), "IsFortification"), nameof(Enabled));
            Patch(AccessTools.PropertyGetter(typeof(Army), "Kingdom"), nameof(ArmyRealm));
            foreach (var method in new[] { "ActiveArmy", "Supplied", "StrongEnough", "Reachable" })
                Patch(AccessTools.Method(behavior, method), nameof(Enabled));
            foreach (var method in new[] { "Locked", "ReadyToMarch" })
                Patch(AccessTools.Method(behavior, method), nameof(Disabled));
            Set(army, "<LeaderParty>k__BackingField", ruler);
            Set(ruler, "_army", army);
            AccessTools.PropertySetter(typeof(MobileParty), "Ai").Invoke(ruler, new object[] { Blank<MobilePartyAi>() });
            var royal = (RoyalArmyOrdersBehavior)instance;
            var report = royal.IssueTestOrder(Leaders[ruler], RoyalCommand.Besiege, fort);
            check(!report.StartsWith("Error:") && BellumIntegration.HasActiveRoyalOrders(army)
                && royal.Find(army).Target == fort && royal.Find(army).ReservedInfluence == 0 && royal.Pending(army) == null,
                "An immediate free test order is visible to an AI planner outside the player's realm: " + report);
            var active = royal.Find(army);
            check(royal.IssueTestOrder(Leaders[ruler], RoyalCommand.Patrol, fort).StartsWith("Error:")
                && royal.Find(army) == active, "An active order cannot be overwritten by the console");
            active.IsTestOrder = false;
            check(!BellumIntegration.HasActiveRoyalOrders(army), "Normal orders still require player authority");
            active.IsTestOrder = true;
            _enemy = Blank<Kingdom>();
            check(!BellumIntegration.HasActiveRoyalOrders(army), "A change of ownership invalidates even a test order");
        }
        finally
        {
            h.UnpatchAll(h.Id); dayTicks.SetValue(null, oldDayTicks);
            Leaders.Clear(); _main = null; _ally = _enemy = null; Current(old);
        }
    }
    private static bool SkipLog() => false;
}
