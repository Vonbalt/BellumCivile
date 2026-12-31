using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using BellumCivile;
using BellumCivile.Behaviors;
using BellumCivile.Patches;
using BellumCivile.ViewModelMixin;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.Issues;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using Outcome = TaleWorlds.CampaignSystem.QuestBase.QuestCompleteDetails;

internal static class DynamicRenownTests
{
    private sealed class PriorTierModel : DefaultClanTierModel
    {
        public override int CalculateInitialRenown(Clan clan) => 625;
        public override int CalculateInitialInfluence(Clan clan) => 87;
        public override int GetCompanionLimit(Clan clan) => 11;
    }

    private sealed class Manager : ICampaignBehaviorManager
    {
        internal readonly List<CampaignBehaviorBase> Items = new List<CampaignBehaviorBase>();
        public T GetBehavior<T>() => Items.OfType<T>().FirstOrDefault();
        public IEnumerable<T> GetBehaviors<T>() => Items.OfType<T>();
        public void AddBehavior(CampaignBehaviorBase b) => Items.Add(b);
        public void RemoveBehavior<T>() where T : CampaignBehaviorBase => Items.RemoveAll(b => b is T);
        public void ClearBehaviors() => Items.Clear();
        public void InitializeCampaignBehaviors(IEnumerable<CampaignBehaviorBase> b) => Items.AddRange(b);
        public void LoadBehaviorData() { }
        public void RegisterEvents() { }
    }
    private sealed class Store : IDataStore
    {
        internal readonly Dictionary<string, object> Values = new Dictionary<string, object>();
        public bool IsLoading { get; set; }
        public bool IsSaving => !IsLoading;
        public bool SyncData<T>(string key, ref T value)
        {
            if (IsLoading) { if (!Values.TryGetValue(key, out var saved)) return false; value = (T)saved; }
            else Values[key] = value;
            return true;
        }
    }

    private static int _day;
    private static Clan _player;
    private static T Blank<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));
    private static bool Now(ref CampaignTime __result) { __result = CampaignTime.Days(_day); return false; }
    private static bool Player(ref Clan __result) { __result = _player; return false; }
    private static bool Limit(ref int __result) { __result = _player.Tier + 3; return false; }
    private static string _red;
    private static bool Chat(TextObject message, Color color)
    {
        if (color.Equals(Colors.Red)) _red = message.ToString();
        return false;
    }
    private static Clan _other;
    private static bool _cheats;
    private static bool Cheat(ref bool __result) { __result = _cheats; return false; }
    private static bool All(ref MBReadOnlyList<Clan> __result) { __result = new MBList<Clan> { _other }; return false; }
    private static bool Name(ref TextObject __result) { __result = new TextObject("dey Meroc"); return false; }
    private static bool Date(ref string __result) { __result = "Spring 15"; return false; }
    private static MapEvent.BattleTypes _type;
    private static BattleSideEnum _side;
    private static Settlement _fort;
    private static bool Side(ref BattleSideEnum __result) { __result = _side; return false; }
    private static bool Fort(ref Settlement __result) { __result = _fort; return false; }
    private static bool Owner(ref Clan __result) { __result = _player; return false; }
    private static bool BattleType(ref MapEvent.BattleTypes __result) { __result = _type; return false; }

    private static MapEvent Battle(params Clan[] houses)
    {
        var battle = Blank<MapEvent>();
        var attackers = Blank<MapEventSide>();
        var defenders = Blank<MapEventSide>();
        AccessTools.Field(typeof(MapEvent), "_sides").SetValue(battle, new[] { defenders, attackers });
        AccessTools.Field(typeof(MapEvent), "_battleState").SetValue(battle, BattleState.DefenderVictory);
        var list = new MBList<MapEventParty>();
        AccessTools.Field(typeof(MapEventSide), "_battleParties").SetValue(attackers, list);
        AccessTools.Field(typeof(MapEventSide), "_battleParties").SetValue(defenders, new MBList<MapEventParty>());
        attackers.StrengthRatio = 0.5f;
        foreach (var house in houses)
        {
            var party = Blank<PartyBase>();
            var mobile = Blank<MobileParty>();
            AccessTools.Field(typeof(MobileParty), "_actualClan").SetValue(mobile, house);
            AccessTools.PropertySetter(typeof(MobileParty), "IsLordParty").Invoke(mobile, new object[] { true });
            AccessTools.PropertySetter(typeof(PartyBase), "MobileParty").Invoke(party, new object[] { mobile });
            var entry = Blank<MapEventParty>();
            AccessTools.PropertySetter(typeof(MapEventParty), "Party").Invoke(entry, new object[] { party });
            AccessTools.Field(typeof(MapEventParty), "_healthyManCountAtStart").SetValue(entry, 100);
            list.Add(entry);
        }
        AccessTools.PropertySetter(typeof(MapEventSide), "LeaderParty").Invoke(attackers, new object[] { list[0].Party });
        return battle;
    }

    private static IEnumerable<Type> NativeRenownContracts()
    {
        foreach (var assembly in new[] { typeof(QuestBase).Assembly, Assembly.Load("SandBox") })
        using (var module = Mono.Cecil.ModuleDefinition.ReadModule(assembly.Location))
        {
            foreach (var type in module.GetTypes())
            {
                if (type.BaseType?.FullName != typeof(QuestBase).FullName) continue;
                if (type.Methods.Where(m => m.HasBody).SelectMany(m => m.Body.Instructions)
                    .Any(i => i.Operand is Mono.Cecil.MethodReference call &&
                        ((call.DeclaringType.FullName == typeof(Clan).FullName && call.Name == "AddRenown")
                        || (call.DeclaringType.FullName == typeof(GainRenownAction).FullName && call.Name == "Apply"))))
                    yield return assembly.GetType(type.FullName.Replace('/', '+'), true);
            }
        }
    }

    private static void TestQuestLosses(Action<bool, string> check, Action<QuestBase, Outcome> resolve,
        BellumCivileSettings settings, List<string> notices)
    {
        var costs = (Dictionary<Type, int>)AccessTools.Field(typeof(DynamicRenownBehavior), "ContractLosses").GetValue(null);
        var contracts = new HashSet<Type>(NativeRenownContracts());
        check(contracts.Count == 26 && contracts.SetEquals(costs.Keys),
            "Personal contract losses match the installed CampaignSystem and SandBox quest awards");
        float before = _player.Renown;
        QuestBase Contract(Type type) => (QuestBase)FormatterServices.GetUninitializedObject(type);
        foreach (var type in contracts)
        {
            resolve(Contract(type), Outcome.Success);
            resolve(Contract(type), Outcome.Cancel);
            check(_player.Renown == before && notices.Count == 0, type.Name + " honors success and cancellation");
            foreach (var outcome in new[] { Outcome.Fail, Outcome.Timeout })
            {
                var quest = Contract(type);
                resolve(quest, outcome);
                resolve(quest, Outcome.Timeout);
                check(_player.Renown == before - costs[type] && notices.Count == 1,
                    type.Name + " charges once for " + outcome);
                _player.Renown = before;
                notices.Clear();
            }
        }
        void EndWithLog(QuestBase quest, string id)
        {
            var entries = new MBList<JournalLog> { new JournalLog(CampaignTime.Now, new TextObject("{=" + id + "}Translated")) };
            AccessTools.Field(typeof(QuestBase), "_journalEntries").SetValue(quest, entries);
            resolve(quest, Outcome.Fail);
        }
        EndWithLog(Blank<NearbyBanditBaseIssueBehavior.NearbyBanditBaseIssueQuest>(), "4Bub0GY6");
        EndWithLog(Blank<LordsNeedsTutorIssueBehavior.LordsNeedsTutorIssueQuest>(), "JiD05yDw");
        resolve(Blank<MarshalCampaignQuest>(), Outcome.Fail);
        check(_player.Renown == before && notices.Count == 0, "No loss for another party clearing a hideout, an inherited office or Bellum quests");
        EndWithLog(Blank<BettingFraudIssueBehavior.BettingFraudQuest>(), "nb0wqaGA");
        check(_player.Renown == before - 3, "A tournament counteroffer is betrayal despite vanilla reporting Fail");
        resolve(Blank<LordWantsRivalCapturedIssueBehavior.LordWantsRivalCapturedIssueQuest>(), Outcome.FailWithBetrayal);
        check(_player.Renown == before - 12, "Betraying a capture contract costs nine rather than six");
        _player.Renown = before;
        notices.Clear();
        settings.DynamicRenown = false;
        resolve(Blank<ScoutEnemyGarrisonsIssueBehavior.ScoutEnemyGarrisonsQuest>(), Outcome.Timeout);
        settings.DynamicRenown = true;
        check(_player.Renown == before && notices.Count == 0, "Quest losses respect the feature switch");
        settings.RenownLossPercent = 50;
        resolve(Blank<CaravanAmbushIssueBehavior.CaravanAmbushIssueQuest>(), Outcome.Timeout);
        settings.RenownLossPercent = 100;
        check(_player.Renown == before - 1.5f && notices.Single().Contains(1.5f.ToString("0.0"))
            && notices.Single().Contains((before - 1.5f).ToString("0.0")), "Quest loss and remaining renown reflect scaling once");
        _player.Renown = before;
        notices.Clear();
    }

    internal static void Run(Action<bool, string> check)
    {
        var h = new Harmony("bellum.test.renown");
        var notices = new List<string>();
        void Banner(string line, int delay, BasicCharacterObject speaker, Equipment equipment, string sound) => notices.Add(line);
        MBInformationManager.FiringQuickInformation += Banner;
        var old = Campaign.Current;
        var current = AccessTools.Field(typeof(Game), "_current");
        var oldGame = current.GetValue(null);
        var ticks = AccessTools.Field(typeof(CampaignTime), "TimeTicksPerDay");
        object oldTicks = ticks.GetValue(null);
        var config = AccessTools.Field(typeof(BellumCivileOptions), "_settings");
        var prior = config.GetValue(null);
        var settings = Blank<BellumCivileSettings>();
        var model = Blank<DefaultClanTierModel>();
        var manager = new Manager();
        var behavior = new DynamicRenownBehavior();
        void Hook(Type t, string method, string prefix) =>
            h.Patch(AccessTools.Method(t, method), prefix: new HarmonyMethod(typeof(DynamicRenownTests), prefix));
        void Invoke(string method, params object[] args) =>
            AccessTools.Method(typeof(DynamicRenownBehavior), method).Invoke(behavior, args);
        Clan House(int tier, float renown, bool noble = true)
        {
            Clan c = Blank<Clan>();
            AccessTools.Field(typeof(Clan), "_companionsCache").SetValue(c, new MBList<Hero>());
            AccessTools.Field(typeof(Clan), "_tier").SetValue(c, tier);
            AccessTools.PropertySetter(typeof(Clan), "IsNoble").Invoke(c, new object[] { noble });
            c.Renown = renown;
            return c;
        }
        void Reload()
        {
            var store = new Store();
            behavior.SyncData(store);
            manager.ClearBehaviors();
            behavior = new DynamicRenownBehavior();
            store.IsLoading = true;
            behavior.SyncData(store);
            manager.AddBehavior(behavior);
        }
        try
        {
            var campaign = Blank<Campaign>();
            ticks.SetValue(null, 1000L);
            var models = Blank<GameModels>();
            AccessTools.PropertySetter(typeof(GameModels), "ClanTierModel").Invoke(models, new object[] { model });
            AccessTools.Field(typeof(Campaign), "_gameModels").SetValue(campaign, models);
            var dispatcher = AccessTools.Constructor(typeof(CampaignEventDispatcher), new[] { typeof(IEnumerable<CampaignEventReceiver>) })
                .Invoke(new object[] { Array.Empty<CampaignEventReceiver>() });
            AccessTools.PropertySetter(typeof(Campaign), "CampaignEventDispatcher").Invoke(campaign, new[] { dispatcher });
            campaign.AddCampaignBehaviorManager(manager);
            manager.AddBehavior(behavior);
            AccessTools.PropertySetter(typeof(Campaign), "Current").Invoke(null, new object[] { campaign });
            config.SetValue(null, settings);
            settings.DynamicRenown = true;
            settings.DynamicRenownForNpcs = true;
            settings.RenownGainPercent = 100;
            settings.RenownLossPercent = 100;
            settings.RenownGraceDays = 14;
            Hook(typeof(CampaignTime), "get_Now", nameof(Now));
            Hook(typeof(Clan), "get_PlayerClan", nameof(Player));
            Hook(typeof(Clan), "get_CompanionLimit", nameof(Limit));
            Hook(typeof(DynamicRenownBehavior), "Notify", nameof(Chat));
            Hook(typeof(Clan), "get_Name", nameof(Name));
            h.Patch(AccessTools.Method(typeof(CampaignTime), "ToString", Type.EmptyTypes),
                prefix: new HarmonyMethod(typeof(DynamicRenownTests), nameof(Date)));
            check(h.CreateClassProcessor(typeof(RenownCompanionProtectionPatch)).Patch().Count == 1,
                "Companion protection binds to the installed daily removal check");
            foreach (var patch in new[] { typeof(ClanRenownGainPatch), typeof(RenownActionGainPatch),
                typeof(FixedRenownPatch), typeof(BattleRenownPreviewPatch), typeof(TournamentRenownPreviewPatch),
                typeof(FractionalRenownNoticePatch) })
                check(h.CreateClassProcessor(patch).Patch().Count == (patch == typeof(FixedRenownPatch) ? 6 : 1),
                    "Installed award hooks: " + patch.Name);
            _player = House(4, 925);
            _day = 1;
            DynamicRenownBehavior.Debit(_player, 50);
            check(_player.Renown == 875 && _player.Tier == 4 && behavior.IsDeclining(_player, out var due)
                && due == CampaignTime.Days(15), "A loss starts a 14-day warning, not an immediate demotion");
            var rows = new List<TooltipProperty> { new TooltipProperty("Renown", "875", 0) };
            ClanRenownMixin.AddStanding(rows, _player, behavior);
            check(rows.Count == 4 && rows[1].ValueLabel == "900" && rows[3].ValueLabel.Contains("25")
                && rows[3].ValueLabel.Contains("14"), "Native tooltip keeps renown and displays minimum, shortfall and time left");
            _day = 14;
            DynamicRenownBehavior.Lose(_player, 2);
            check(notices.Single().Contains("2 renown"), "A further loss reports only the amount during the grace period");
            notices.Clear();
            Reload();
            Invoke("Hourly");
            check(_player.Tier == 4 && behavior.IsDeclining(_player, out due) && due == CampaignTime.Days(15),
                "Further losses and save/load do not extend the warning");
            _player.AddRenown(27);
            Invoke("Hourly");
            check(!behavior.IsDeclining(_player, out _) && _player.Tier == 4, "Native renown restores standing at the exact threshold");
            settings.RenownGraceDays = 0;
            for (int t = 1; t <= 6; t++)
            {
                var c = House(t, model.GetRequiredRenownForTier(t), false);
                DynamicRenownBehavior.Debit(c, 0.25f);
                check(c.Tier == t - 1, $"Immediate demotion from tier {t}");
                c.AddRenown(0.25f);
                check(c.Tier == t, $"Vanilla promotion back to tier {t}");
            }
            var noble = House(5, 2500);
            check(DynamicRenownBehavior.Debit(noble, 9000) == 2500 && noble.Tier == 1 && noble.Renown == 0,
                "Loss is capped by available renown, established nobles keep tier one");
            var mismatch = House(3, 220);
            DynamicRenownBehavior.Lose(mismatch, 1);
            check(mismatch.Tier == 3, "No retroactive demotion of mismatched clans");
            var created = House(2, 0);
            Invoke("OnCreated", created, true);
            Invoke("Hourly");
            check(created.Renown == 150, "Ennobled companions start at the minimum of their assigned tier");
            var head = Blank<Hero>();
            AccessTools.Field(typeof(Clan), "_leader").SetValue(_player, head);
            AccessTools.Field(typeof(Hero), "_clan").SetValue(head, _player);
            var companions = (MBList<Hero>)AccessTools.Field(typeof(Clan), "_companionsCache").GetValue(_player);
            for (int n = 0; n < 7; n++) companions.Add(Blank<Hero>());
            settings.RenownGraceDays = 14;
            DynamicRenownBehavior.Debit(_player, 1);
            check(notices.Count == 0, "Neither an NPC demotion nor the player's grace period announces a tier drop");
            _day = 28;
            Invoke("Hourly");
            check(notices.Count == 1 && notices[0].Contains("dey Meroc") && notices[0].Contains("Tier 3")
                && notices[0] == _red, "Demotion sends the same named message to the vanilla banner and red chat");
            Reload();
            check(_player.Tier == 3 && behavior.ProtectCompanions(_player) && companions.Count == 7 && _player.CompanionLimit == 6,
                "Expired warning reduces capacity without removing existing companions, including after a reload");
            companions.RemoveAt(0);
            check(!behavior.ProtectCompanions(_player), "Capacity protection ends once the roster fits");
            settings.RenownLossPercent = 50;
            _player.Renown = 550;
            behavior.CaptureHead(head);
            Invoke("OnDeath", head, null, KillCharacterAction.KillCharacterActionDetail.DiedOfOldAge, false);
            Invoke("OnDeath", head, null, KillCharacterAction.KillCharacterActionDetail.DiedOfOldAge, false);
            check(_player.Renown == 522.5f, "One succession costs a scaled tenth of total renown, once");
            behavior.CaptureHead(head);
            Invoke("OnDeath", head, null, KillCharacterAction.KillCharacterActionDetail.Lost, false);
            check(_player.Renown == 522.5f, "Removal without death does not cost family renown");
            _player.Renown = 540;
            check(DynamicRenownBehavior.DissolutionLoss(_player, FeudalTitleType.Duchy) == 12.5f
                && DynamicRenownBehavior.DissolutionLoss(_player, FeudalTitleType.Barony) == 0,
                "Dissolution preview scales costs only for upper titles");
            check(DynamicRenownBehavior.MarriageGap(2, 2) == 3 && DynamicRenownBehavior.MarriageGap(-2, -2) == -3
                && DynamicRenownBehavior.MarriageGap(1, -1) == 0 && DynamicRenownBehavior.MarriageGap(5, 3) == 4,
                "Marriage scores are symmetric, offset opposing gaps, and cap large disparities");
            settings.RenownLossPercent = 100;
            _other = House(1, 145);
            DynamicRenownBehavior.Wedding(_player, _other);
            check(_player.Renown == 535 && _other.Renown == 155 && _other.Tier == 2,
                "Wedding rewards lower house through native promotion and costs the higher house renown");
            Hook(typeof(MapEvent), "get_EventType", nameof(BattleType));
            Hook(typeof(MapEvent), "get_PlayerSide", nameof(Side));
            // Install before the first scoreboard call so the release JIT cannot inline the native getters.
            Hook(typeof(MapEvent), "get_MapEventSettlement", nameof(Fort));
            Hook(typeof(Settlement), "get_OwnerClan", nameof(Owner));
            Hook(typeof(Settlement), "get_Name", nameof(Name));
            _side = BattleSideEnum.Attacker;
            var battle = Battle(_player, _player, _other);
            notices.Clear();
            // Exercise the installed Sandbox result builder, including its clearing and repopulation.
            GameTexts.Initialize(new GameTextManager());
            var vmType = Assembly.Load("SandBox.ViewModelCollection").GetType("SandBox.ViewModelCollection.SPScoreboardVM", true);
            RenownScoreboardPatch.Initialize(h, 1);
            RenownScoreboardPatch.Initialize(h, 1);
            var rewards = AccessTools.Method(vmType, "GetBattleRewards");
            check(Harmony.GetPatchInfo(rewards)?.Postfixes.Count(p => p.owner == h.Id) == 1,
                "Campaign scoreboard hook binds only once");
            var vm = FormatterServices.GetUninitializedObject(vmType);
            var results = new MBBindingList<BattleResultVM>();
            AccessTools.Field(vmType, "_battleResults").SetValue(vm, results);
            foreach (string which in new[] { "_attackers", "_defenders" })
            {
                var field = AccessTools.Field(vmType, which);
                var side = FormatterServices.GetUninitializedObject(field.FieldType);
                var parties = AccessTools.Field(field.FieldType, "_parties");
                parties.SetValue(side, Activator.CreateInstance(parties.FieldType));
                field.SetValue(vm, side);
            }
            var encounter = Blank<PlayerEncounter>();
            AccessTools.PropertySetter(typeof(Campaign), "PlayerEncounter").Invoke(campaign, new object[] { encounter });
            AccessTools.Field(typeof(PlayerEncounter), "_mapEvent").SetValue(encounter, battle);
            void Defeat() => rewards.Invoke(vm, new object[] { false });
            _type = MapEvent.BattleTypes.FieldBattle;
            Defeat();
            check(results.Count == 0, "No loss row for a bloodless encounter");
            Invoke("OnBattle", battle);
            check(_player.Renown == 535, "A bloodless encounter costs nothing");
            battle.AttackerSide.TroopCasualties = 30;
            settings.RenownLossPercent = 0;
            Defeat();
            check(results.Count == 0, "Zero multiplier hides the result");
            settings.RenownLossPercent = 50;
            Defeat();
            check(results.Single().Text.Contains(12.5f.ToString("0.0")), "The native result shows scaled losses: " + results.Single().Text);
            settings.RenownLossPercent = 100;
            Defeat();
            Defeat();
            check(results.Single().Text.Contains("25") && _player.Renown == 535,
                "Rebuilding the defeat screen neither stacks rows nor charges the player");
            Invoke("OnBattle", battle);
            check(notices.Count == 0, "No second notification after a displayed loss");
            check(_player.Renown == 510 && _other.Renown == 142.5f && behavior.IsDeclining(_other, out _),
                "Major upset charges the commander once, allies half, and tracks NPC decline");
            _type = MapEvent.BattleTypes.Siege;
            Defeat();
            check(results.Single().Text.Contains("15"), "Failed assaults show their own cost on the scoreboard");
            Invoke("OnBattle", battle);
            check(_player.Renown == 495 && DynamicRenownBehavior.DefeatCost(2, 100, false) == 1,
                "Failed assaults have a separate cap and a small underdog defeat is minor");
            _type = MapEvent.BattleTypes.Raid;
            Defeat();
            check(results.Count == 0, "Unsupported encounters leave native results untouched");
            Invoke("OnBattle", battle);
            check(_player.Renown == 495, "A raid is not a field defeat");
            _day += 14;
            Invoke("Hourly");
            check(_other.Tier == 1, "An NPC house also falls when the warning expires");
            var former = House(3, 355);
            var lord = Blank<Hero>();
            AccessTools.Field(typeof(Hero), "_clan").SetValue(lord, former);
            var fief = Blank<Settlement>();
            fief.Town = Blank<Town>();
            void Capture() => Invoke("OnFiefChanged", fief, true, head, lord, head,
                ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.BySiege);
            BellumTreatyTransferContext.Run(Capture);
            check(former.Renown == 355 && !behavior.IsDeclining(former, out _), "Treaty handovers do not count as lost sieges");
            Capture();
            check(former.Renown == 335 && behavior.IsDeclining(former, out _), "Losing a town costs 20 and can endanger a tier");
            AccessTools.Field(typeof(Town), "_isCastle").SetValue(fief.Town, true);
            Capture();
            check(former.Renown == 325, "Losing a castle costs 10");
            check(notices.Count == 0, "NPC losses do not trigger player notices");
            _fort = fief;
            _type = MapEvent.BattleTypes.Siege;
            _side = BattleSideEnum.Defender;
            AccessTools.Field(typeof(MapEvent), "_battleState").SetValue(battle, BattleState.AttackerVictory);
            Defeat();
            Invoke("OnBattle", battle);
            check(results.Single().Text.Contains("10") && _player.Renown == 495,
                "The garrison's defeat previews the owning house's loss without charging for the assault");
            Invoke("OnFiefChanged", fief, true, lord, head, lord, ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.BySiege);
            check(_player.Renown == 485 && notices.Count == 0, "The transfer applies that siege loss once without a repeat banner");
            _player.AddRenown(10);
            TestQuestLosses(check, (quest, outcome) => Invoke("OnQuest", quest, outcome), settings, notices);
            var originalHouse = _player;
            _player = House(1, 3);
            _type = MapEvent.BattleTypes.FieldBattle;
            _side = BattleSideEnum.Attacker;
            var setback = Battle(_player);
            setback.AttackerSide.TroopCasualties = 10;
            AccessTools.Field(typeof(PlayerEncounter), "_mapEvent").SetValue(encounter, setback);
            Defeat();
            check(results.Single().Text.Contains(3f.ToString("0.0")), "The scoreboard cannot announce a loss larger than the clan's renown");
            Invoke("OnBattle", setback);
            check(_player.Renown == 0 && notices.Count == 0, "A capped loss is charged once");
            Defeat();
            check(results.Count == 0, "No loss announced with nothing left to lose");
            _player = originalHouse;
            var distant = Battle(_player);
            distant.AttackerSide.TroopCasualties = 10;
            Invoke("OnBattle", distant);
            check(notices.Single().Contains("10 renown") && notices.Single().Contains("485"),
                "Off-screen battles issue the campaign banner without requiring the scoreboard");
            _player.AddRenown(10);
            notices.Clear();
            Invoke("OnFiefChanged", fief, true, lord, head, lord, ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.BySiege);
            check(notices.Single().Contains("castle") && notices.Single().Contains("10 renown"),
                "A later loss of the same castle is not suppressed");
            _player.AddRenown(10);
            var minor = House(3, 375);
            AccessTools.PropertySetter(typeof(Clan), "IsMinorFaction").Invoke(minor, new object[] { true });
            AccessTools.PropertySetter(typeof(Clan), "IsMinorFaction").Invoke(_player, new object[] { true });
            check(!DynamicRenownBehavior.Eligible(minor) && DynamicRenownBehavior.Eligible(_player),
                "The player participates despite the native minor flag, unrelated minor factions do not");
            current.SetValue(null, Blank<Game>());
            Hook(typeof(Game), "get_CheatMode", nameof(Cheat));
            Hook(typeof(Clan), "get_All", nameof(All));
            _other.StringId = "vlandia_1";
            _cheats = false;
            string Command(params string[] args) => CheatCommands.RemoveRenown(args.ToList());
            check(Command("150").Contains("cheat mode") && _player.Renown == 495, "Command requires cheats");
            _cheats = true;
            settings.RenownLossPercent = 0;
            check(Command("-10").Contains("Usage") && Command("0").Contains("Usage") && _player.Renown == 495,
                "Console refuses negative and zero inputs");
            check(Command("150").Contains("Restore to 350") && _player.Renown == 345,
                "Exact console loss defaults to player and reports deadline even with scaling set to zero");
            float before = _other.Renown;
            Command("1", "dey", "Meroc");
            Command("2", "vlandia_1");
            check(_other.Renown == before - 3 && _player.Renown == 345, "Multiword and ID commands affect only the intended house");
            settings.DynamicRenown = false;
            settings.RenownLossPercent = 100;
            behavior.RefreshSettings();
            _day += 14;
            Invoke("Hourly");
            DynamicRenownBehavior.Lose(_player, 30);
            check(_player.Renown == 345 && _player.Tier == 3, "Disabling cancels pending demotions and applies no optional penalty");

            var high = House(6, 6500);
            var ruler = Blank<Hero>();
            AccessTools.Field(typeof(Clan), "_leader").SetValue(high, ruler);
            AccessTools.Field(typeof(Hero), "_clan").SetValue(ruler, high);
            settings.DynamicRenown = true;
            behavior.CaptureHead(ruler);
            Invoke("OnDeath", ruler, null, KillCharacterAction.KillCharacterActionDetail.DiedOfOldAge, false);
            check(high.Renown == 5850 && high.Tier == 6 && behavior.IsDeclining(high, out _),
                "A tier-six succession costs 650, crosses its minimum and starts the grace period");
            _day += 14;
            Invoke("Hourly");
            check(high.Tier == 5, "Failure to recover from succession lowers the actual tier");

            settings.RenownGainPercent = 150;
            _player.Renown = 400;
            _player.AddRenown(10);
            check(_player.Renown == 415, "Direct awards scale once");
            GainRenownAction.Apply(head, 10);
            check(_player.Renown == 430, "Action awards scale once even though they call AddRenown internally");
            DynamicRenownBehavior.Reward(_player, 10);
            check(_player.Renown == 445, "Bellum awards share the same scaling");
            FixedRenownPatch.Transfer(head, 10);
            check(_player.Renown == 455, "Treaty payments are not multiplied");
            var originalReward = new ExplainedNumber(10, true, new TextObject("{=!}Base award"));
            originalReward.AddFactor(.2f, new TextObject("{=!}Perk"));
            var preview = originalReward;
            BattleRenownPreviewPatch.Postfix(ref preview);
            check(Math.Abs(preview.ResultNumber - 18) < .001 && Math.Abs(originalReward.ResultNumber - 12) < .001
                && preview.GetLines().Count == originalReward.GetLines().Count + 1, "Victory preview applies after perks without mutating the actual reward");

            settings.RenownGainPercent = 0;
            _player.AddRenown(10);
            GainRenownAction.Apply(head, 10);
            check(_player.Renown == 455, "Zero percent suppresses both ordinary reward paths");
            CampaignAdvancedStartingPlayerOptionsCampaignBehavior.EnsureMinimumClanTier(4);
            check(_player.Renown == 900 && _player.Tier == 4, "Advanced starts still award the exact minimum with zero gains");
            var rival = House(3, 350);
            DynamicRenownBehavior.Lose(rival, 10);
            check(behavior.IsDeclining(rival, out _), "NPC has a pending warning before the switch");
            settings.DynamicRenownForNpcs = false;
            behavior.RefreshSettings();
            settings.RenownGainPercent = 200;
            rival.AddRenown(1);
            DynamicRenownBehavior.Reward(rival, 10);
            DynamicRenownBehavior.Lose(rival, 10);
            check(!behavior.IsDeclining(rival, out _) && rival.Renown == 341, "NPCs keep native earnings but neither Bellum rewards nor losses");
            _player.Renown = 950;
            DynamicRenownBehavior.Wedding(_player, rival);
            check(_player.Renown == 948 && rival.Renown == 341, "Marrying down still charges only the participating player");
            DynamicRenownBehavior.Wedding(_player, high);
            check(_player.Renown == 958 && high.Renown == 5850, "Marrying up rewards the player without charging the exempt house");
            check(DynamicRenownBehavior.Debit(rival, 5, RenownLoss.Treaty) == 5 && !behavior.IsDeclining(rival, out _),
                "NPC treaties remain exact without forcing demotion");
            settings.DynamicRenownForNpcs = true;
            _day += 15;
            Invoke("Hourly");
            check(rival.Tier == 3, "Re-enabling NPC changes never resurrects an old warning");

            var tiers = new BellumClanTierModel();
            tiers.Initialize(model);
            AccessTools.PropertySetter(typeof(GameModels), "ClanTierModel").Invoke(models, new object[] { tiers });
            settings.RenownTier1 = 100;
            settings.RenownTier2 = 200;
            settings.RenownTier3 = 400;
            settings.RenownTier4 = 1000;
            settings.RenownTier5 = 2500;
            settings.RenownTier6 = 50000;
            check(!tiers.Custom && tiers.GetRequiredRenownForTier(4) == 900, "Inactive overrides preserve the previous model");
            settings.CustomClanTiers = true;
            check(tiers.Custom && tiers.GetRequiredRenownForTier(6) == 50000, "The highest slider accepts 50,000");
            settings.RenownTier3 = 200;
            check(!tiers.Custom && tiers.GetRequiredRenownForTier(4) == 900, "Duplicate requirements reject the whole table");
            settings.RenownTier3 = 400;
            behavior.RefreshSettings();
            check(_player.Tier == 4 && !behavior.IsDeclining(_player, out _), "Raising a threshold alone does not revoke an existing tier");
            DynamicRenownBehavior.Lose(_player, 1);
            check(behavior.IsDeclining(_player, out _), "Next genuine loss starts the custom minimum's grace period");
            _player.AddRenown(21.5f);
            check(_player.Renown == 1000 && !behavior.IsDeclining(_player, out _), "A scaled gain can immediately clear a warning");
            var founding = House(3, 0);
            var initial = new BellumClanTierModel();
            initial.Initialize(Blank<PriorTierModel>());
            check(initial.CalculateInitialRenown(founding) == 700 && initial.CalculateInitialInfluence(founding) == 87
                && initial.GetCompanionLimit(founding) == 11, "Starting roll preserves relative progress, prior influence and prior perks");
            settings.RenownGraceDays = 0;
            var demoted = House(4, 1001);
            DynamicRenownBehavior.Lose(demoted, 2);
            check(demoted.Tier == 3 && demoted.Renown == 999, "Demotion uses the custom 1000 minimum, not vanilla 900");
            settings.RenownTier1 = 1;
            settings.RenownTier2 = 2;
            settings.RenownTier3 = 3;
            settings.RenownTier4 = 4;
            founding.IsRebelClan = true;
            FixedRenownPatch.Active = true;
            try { founding.AddRenown(230); }
            finally { FixedRenownPatch.Active = false; }
            check(founding.Tier == 3 && founding.Renown == 3, "Rebel founding preserves the assigned tier even on a very cheap scale");
            settings.DynamicRenown = false;
            for (int tier = 1; tier <= 6; tier++)
            {
                int required = tiers.GetRequiredRenownForTier(tier);
                var next = House(tier - 1, required - 1, false);
                check(tiers.CalculateTier(next) == tier - 1, "Just below custom tier " + tier);
                next.AddRenown(1);
                check(next.Tier == tier && next.Renown == required, "Custom promotion works independently of Dynamic Renown at " + tier);
            }
        }
        finally
        {
            MBInformationManager.FiringQuickInformation -= Banner;
            h.UnpatchAll(h.Id);
            current.SetValue(null, oldGame);
            config.SetValue(null, prior);
            ticks.SetValue(null, oldTicks);
            AccessTools.PropertySetter(typeof(Campaign), "Current").Invoke(null, new object[] { old });
        }
    }
}
