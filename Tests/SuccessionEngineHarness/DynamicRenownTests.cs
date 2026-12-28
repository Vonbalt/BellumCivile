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

internal static class DynamicRenownTests
{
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
            check(_player.Renown == 540, "One succession costs only a scaled tenth of the surplus");
            behavior.CaptureHead(head);
            Invoke("OnDeath", head, null, KillCharacterAction.KillCharacterActionDetail.Lost, false);
            check(_player.Renown == 540, "Removal without death does not cost family renown");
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
            Hook(typeof(MapEvent), "get_MapEventSettlement", nameof(Fort));
            Hook(typeof(Settlement), "get_OwnerClan", nameof(Owner));
            Hook(typeof(Settlement), "get_Name", nameof(Name));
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
            var contract = Blank<CaravanAmbushIssueBehavior.CaravanAmbushIssueQuest>();
            Invoke("OnQuest", contract, QuestBase.QuestCompleteDetails.Cancel);
            Invoke("OnQuest", contract, QuestBase.QuestCompleteDetails.Success);
            check(_player.Renown == 495, "Cancellation and success are not quest failures");
            Invoke("OnQuest", contract, QuestBase.QuestCompleteDetails.Timeout);
            check(_player.Renown == 493.5f, "Timeout of a selected contract costs half the ordinary award");
            check(notices.Single().Contains(1.5f.ToString("0.0")) && notices.Single().Contains(493.5f.ToString("0.0")),
                "Other losses announce the amount and remaining renown: " + notices.Single());
            _player.AddRenown(1.5f);
            notices.Clear();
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
