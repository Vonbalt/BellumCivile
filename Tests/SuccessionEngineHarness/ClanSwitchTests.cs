using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization;
using BellumCivile;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Party.PartyComponents;
using TaleWorlds.CampaignSystem.Naval;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

internal static partial class ClanSwitchTests
{
    private static readonly Type Guard = typeof(CrownAccessionBehavior).Assembly.GetType("BellumCivile.Behaviors.LivingHouseholdHandover", true);
    private static readonly CampaignEventDispatcher Events = Blank<CampaignEventDispatcher>();
    private static readonly MBList<Clan> Houses = new MBList<Clan>();
    private static bool _cheat, _ironman, _failBefore, _failLate, _guarded, _correctEvent;
    private static int _before, _after;
    private static T Blank<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));
    private static void Field(object o, string name, object value) => AccessTools.Field(o.GetType(), name).SetValue(o, value);
    private static void Set(object o, string name, object value) => AccessTools.Property(o.GetType(), name).SetValue(o, value);
    private static bool Cheat(ref bool __result) { __result = _cheat; return false; }
    private static bool Ironman(ref bool __result) { __result = _ironman; return false; }
    private static bool All(ref MBReadOnlyList<Clan> __result) { __result = Houses; return false; }
    private static bool Kingdoms(ref MBReadOnlyList<Kingdom> __result) { __result = new MBList<Kingdom>(); return false; }
    private static bool Dispatcher(ref CampaignEventDispatcher __result) { __result = Events; return false; }
    private static bool Skip() => false;
    private static bool Yes(ref bool __result) { __result = true; return false; }
    private static bool IsMinor(Hero hero) => hero == _minor || hero == _secondMinor;
    private static bool Child(Hero __instance, ref bool __result) { __result = IsMinor(__instance); return false; }
    private static bool Adult(Hero __instance, ref float __result)
    {
        __result = IsMinor(__instance) ? 8f : __instance == _younger ? 25f : 40f;
        return false;
    }
    private static bool HeroName(Hero __instance, ref TextObject __result) { __result = new TextObject(__instance.StringId); return false; }
    private static bool HouseName(Clan __instance, ref TextObject __result) { __result = new TextObject(__instance.StringId); return false; }
    private static bool Before(Hero __0, Hero __1)
    {
        _before++;
        _guarded = !(bool)AccessTools.Method(Guard, "Prefix").Invoke(null, new object[] { __0, __1 })
            && (bool)AccessTools.Method(Guard, "Prefix").Invoke(null, new object[] { __1, __0 });
        return false;
    }
    private static bool Bind(Campaign __instance, ref bool __0)
    {
        __0 = true;
        var hero = Hero.MainHero;
        var party = hero.PartyBelongedTo;
        if (party == null)
        {
            Field(hero, "_stayingInSettlement", null);
            if (hero.IsFugitive) Field(hero, "_heroState", Hero.CharacterStates.Active);
            party = CommandParty(hero.Clan, hero, 0);
            if (hero.IsPrisoner)
            {
                party.IsActive = false;
                Field(hero, "_partyBelongedTo", null);
                Field(party.LordPartyComponent, "_leader", null);
            }
        }
        else Field(party, "_currentSettlement", null);
        Set(__instance, "MainParty", party);
        __instance.MainParty.SetWagePaymentLimit(999999);
        if (_failBefore) throw new InvalidOperationException("Interrupted while binding main party");
        return false;
    }
    private static bool After(Hero __0, Hero __1, MobileParty __2, bool __3)
    {
        _after++;
        _correctEvent = __3 && __0.Clan != __1.Clan && __1 == Hero.MainHero && __1.Clan == Clan.PlayerClan
            && __2 == MobileParty.MainParty && __2 == __1.PartyBelongedTo;
        if (_failLate) throw new InvalidOperationException("Interrupted after notifying listeners");
        return false;
    }

    private static Clan House(string id, int gold)
    {
        var clan = Blank<Clan>(); clan.StringId = id; Houses.Add(clan);
        Field(clan, "_fiefsCache", new MBList<Town>());
        var hero = Blank<Hero>(); hero.StringId = id + "_head"; hero.Gold = gold;
        var troop = Blank<CharacterObject>();
        Field(troop, "_heroObject", hero); Field(hero, "_characterObject", troop);
        Field(hero, "_heroState", Hero.CharacterStates.Active);
        Field(hero, "_clan", clan); clan.SetLeader(hero);
        CommandParty(clan, hero, gold);
        return clan;
    }

    private static MobileParty CommandParty(Clan clan, Hero hero, int gold)
    {
        var party = Blank<MobileParty>(); party.StringId = clan.StringId + "_party"; party.IsActive = true;
        var component = Blank<LordPartyComponent>();
        Field(component, "_leader", hero); Set(component, "Owner", hero);
        Field(party, "_partyComponent", component); Field(party, "_actualClan", clan);
        Set(party, "Party", Blank<PartyBase>()); Set(party, "Ai", Blank<MobilePartyAi>());
        Field(hero, "_partyBelongedTo", party); party.SetWagePaymentLimit(gold);
        Set(party.Party, "MemberRoster", TroopRoster.CreateDummyTroopRoster());
        Set(party.Party, "PrisonRoster", TroopRoster.CreateDummyTroopRoster());
        Set(party.Party, "ItemRoster", new ItemRoster());
        if (!hero.IsPrisoner) party.MemberRoster.AddToCounts(hero.CharacterObject, 1);
        if (gold > 0) party.PrisonRoster.AddToCounts(Blank<CharacterObject>(), gold / 100);
        Field(party.Party, "_ships", new MBList<Ship> { Blank<Ship>() });
        return party;
    }

    private static int _leadershipChanges;
    private static bool CountLeadership() { _leadershipChanges++; return false; }
    private static bool PayTreasury(Hero __0, Hero __1, int __2)
    {
        __0.Gold -= __2;
        __1.Gold += __2;
        return false;
    }

    private static void RunSeparateCommand(Action<bool, string> check, Action<MethodInfo, string> replace)
    {
        replace(AccessTools.Method(typeof(CampaignEventDispatcher), "OnClanLeaderChanged"), nameof(CountLeadership));
        replace(AccessTools.Method(typeof(GiveGoldAction), "ApplyBetweenCharacters"), nameof(PayTreasury));
        var house = House("living_house", 800);
        var player = house.Leader;
        var oldParty = player.PartyBelongedTo;
        var heir = House("living_heir", 100).Leader;
        Houses.Remove(heir.Clan);
        Field(heir, "_clan", house);
        var incoming = heir.PartyBelongedTo;
        Field(incoming, "_actualClan", house);
        Game.Current.PlayerTroop = player.CharacterObject;
        Set(Campaign.Current, "PlayerDefaultFaction", house);
        Set(Campaign.Current, "MainParty", oldParty);
        bool Transfer() => (bool)AccessTools.Method(Guard, "TryTransfer").Invoke(null, new object[] { player, heir });
        incoming.IsDisbanding = true;
        check(!Transfer() && house.Leader == player, "A disbanding command is not offered to a living successor");
        incoming.IsDisbanding = false;
        _ironman = true;
        check(!Transfer() && Hero.MainHero == player, "Ironman cannot use a separate-party handover");
        _ironman = false;
        _failBefore = true;
        int before = _before;
        check(!Transfer() && _before == before + 1 && player.Gold == 800 && heir.Gold == 100
            && MobileParty.MainParty == oldParty && house.Leader == player && Hero.MainHero == player
            && _leadershipChanges == 0, "An interrupted separate command restores control before moving the treasury");
        _failBefore = false;
        check(Transfer() && _guarded && Hero.MainHero == heir && house.Leader == heir && Clan.PlayerClan == house
            && MobileParty.MainParty == incoming && oldParty.Owner == player && oldParty.LeaderHero == player
            && incoming.Owner == heir && incoming.LeaderHero == heir && !oldParty.Ai.IsDisabled,
            "A living heir can take command of a separate party while the former head keeps their own");
        check(!Transfer() && _leadershipChanges == 1 && player.Gold == 0 && heir.Gold == 900
            && oldParty.PrisonRoster.TotalManCount == 8 && incoming.PrisonRoster.TotalManCount == 1
            && oldParty.Ships.Count == 1 && incoming.Ships.Count == 1 && incoming.PaymentLimit == 100,
            "Only the household treasury changes hands, once, without merging prisoners, ships or wage limits");
    }

    internal static void Run(Action<bool, string> check, string gameFolder)
    {
        Assembly.LoadFrom(Path.Combine(gameFolder, "Modules", "SandBox", "bin", "Win64_Shipping_Client", "SandBox.dll"));
        var hooks = new Harmony("bellum.tests.clan_switch");
        void Replace(MethodInfo target, string prefix) => hooks.Patch(target, prefix: new HarmonyMethod(typeof(ClanSwitchTests), prefix));
        var current = AccessTools.Field(typeof(Game), "_current");
        var oldGame = current.GetValue(null);
        var oldCampaign = Campaign.Current;
        string Confirm(string house = "new", string leader = "new_head") =>
            CheatCommands.TestClanSwitch(new List<string> { "confirm", house, leader });
        try
        {
            var campaign = Blank<Campaign>();
            var behaviors = new CrownPlayerDepartureTests.Manager();
            behaviors.AddBehavior(new PartitionSuccessionBehavior());
            behaviors.AddBehavior(new CrownAccessionBehavior());
            campaign.AddCampaignBehaviorManager(behaviors);
            var game = Blank<Game>();
            current.SetValue(null, game);
            AccessTools.Property(typeof(Campaign), "Current").SetValue(null, campaign);
            Set(game, "GameType", campaign);
            Set(campaign, "QuestManager", new QuestManager());
            Replace(AccessTools.PropertyGetter(typeof(Hero), "IsWounded"), nameof(Wounded));
            Clan a = House("old", 300), b = House("new", 900);
            var first = a.Leader; var second = b.Leader;
            var firstParty = first.PartyBelongedTo; var secondParty = second.PartyBelongedTo;
            game.PlayerTroop = first.CharacterObject; Set(campaign, "PlayerDefaultFaction", a); Set(campaign, "MainParty", firstParty);
            bool Bound(Clan c) => Clan.PlayerClan == c && Hero.MainHero == c.Leader && MobileParty.MainParty == c.Leader.PartyBelongedTo;
            bool Intact() => first.Clan == a && second.Clan == b && a.Leader == first && b.Leader == second
                && first.IsActive && second.IsActive && first.Gold == 300 && second.Gold == 900
                && firstParty.Owner == first && secondParty.Owner == second && firstParty.PaymentLimit == 300
                && secondParty.PaymentLimit == 900 && firstParty.ActualClan == a && secondParty.ActualClan == b;

            Replace(AccessTools.PropertyGetter(typeof(Game), "CheatMode"), nameof(Cheat));
            Replace(AccessTools.PropertyGetter(typeof(CampaignOptions), "IsIronmanMode"), nameof(Ironman));
            check(Bound(a) && Confirm().Contains("cheat mode"), "Switch is inaccessible with cheats disabled");
            _cheat = _ironman = true;
            check(Confirm().Contains("Ironman") && Bound(a), "Ironman cannot be used as a switch test");
            _ironman = false;
            hooks.CreateClassProcessor(Guard).Patch();
            var keeperGuards = hooks.CreateClassProcessor(Guard.Assembly.GetType("BellumCivile.Patches.DynastyCaretakerPatch", true)).Patch();
            check(keeperGuards.Count == 10, "Caretaker restrictions attach to all ten native entry points");
            Replace(AccessTools.PropertyGetter(typeof(Clan), "All"), nameof(All));
            Replace(AccessTools.Method(typeof(CrownAccessionBehavior), "CanPresentCrownDeparture"), nameof(Yes));
            Replace(AccessTools.PropertyGetter(typeof(Hero), "IsLord"), nameof(Yes));
            Replace(AccessTools.PropertyGetter(typeof(Hero), "Age"), nameof(Adult));
            Replace(AccessTools.PropertyGetter(typeof(CampaignEventDispatcher), "Instance"), nameof(Dispatcher));
            Replace(AccessTools.Method(typeof(CampaignEventDispatcher), "OnBeforePlayerCharacterChanged"), nameof(Before));
            Replace(AccessTools.Method(typeof(CampaignEventDispatcher), "OnPlayerCharacterChanged"), nameof(After));
            Replace(AccessTools.Method(typeof(Campaign), "OnPlayerCharacterChanged"), nameof(Bind));
            Replace(AccessTools.Method(typeof(PartyBase), "SetAsCameraFollowParty"), nameof(Skip));
            Replace(AccessTools.Method(typeof(PartyBase), "SetVisualAsDirty"), nameof(Skip));
            Replace(AccessTools.Method(typeof(MobileParty), "SetMoveModeHold"), nameof(Skip));
            Replace(AccessTools.Method(typeof(MobilePartyAi), "EnableAi"), nameof(Skip));
            Replace(AccessTools.PropertyGetter(typeof(Hero), "Name"), nameof(HeroName));
            Replace(AccessTools.PropertyGetter(typeof(Clan), "Name"), nameof(HouseName));
            var firstShip = firstParty.Ships[0]; var secondShip = secondParty.Ships[0];
            var firstCargo = firstParty.ItemRoster; var secondCargo = secondParty.ItemRoster;
            Set(a, "IsMinorFaction", true);
            string listing = CheatCommands.TestClanSwitch(new List<string>());
            check(listing.Contains("[new]"), "A player house flagged as minor can list targets: " + listing);
            Set(a, "IsUnderMercenaryService", true);
            check(Confirm().Contains("Your clan") && _before == 0, "An actual player mercenary contract still blocks the switch");
            Set(a, "IsUnderMercenaryService", false);
            Set(b, "IsMinorFaction", true);
            check(Confirm().Contains("minor faction") && _before == 0, "Ordinary NPC minor factions stay excluded");
            Set(b, "IsMinorFaction", false);
            Set(b, "IsUnderMercenaryService", true);
            check(Confirm().Contains("mercenary service") && _before == 0, "A target under contract stays excluded");
            Set(b, "IsUnderMercenaryService", false);
            a.StringId = "player_faction";
            var preview = CheatCommands.TestClanSwitch(new List<string> { "new" });
            check(preview.Contains("confirm new new_head") && preview.Contains("test override") && Bound(a) && _before == 0,
                "Preview is read-only and identifies an unrelated test target: " + preview);
            check(CheatCommands.TestClanSwitch(new List<string>()).Contains("[new]"), "Discovery lists eligible houses");
            Field(secondParty, "_isCurrentlyAtSea", true);
            check(Confirm().Contains("land") && _before == 0, "No switching at sea");
            Field(secondParty, "_isCurrentlyAtSea", false);
            secondParty.IsDisbanding = true;
            check(Confirm().Contains("active party") && _before == 0, "Disbanding parties cannot receive the player");
            secondParty.IsDisbanding = false;
            secondParty.Ai.SetDoNotMakeNewDecisions(true);
            check(Confirm().Contains("scripted") && _before == 0, "A scripted party cannot be commandeered");
            secondParty.Ai.SetDoNotMakeNewDecisions(false);
            Field(firstParty, "_currentSettlement", Blank<Settlement>());
            check(Confirm().Contains("open map") && _before == 0, "Both commanders must be on the open map");
            Field(firstParty, "_currentSettlement", null);
            check(Confirm("ne").Contains("No unique") && Confirm("new", "stale").Contains("No unique") && _before == 0,
                "Partial IDs and stale leader IDs cannot commit");
            check(Confirm("player_faction", "old_head").Contains("different") && _before == 0, "Cannot select the current clan");
            _failBefore = true;
            check(Confirm().Contains("interrupted") && Bound(a) && Intact() && _after == 0,
                "Failure after binding restores all original references and wage cap");
            _failBefore = false;
            string result = Confirm();
            check(result.Contains("Now playing") && Bound(b) && Intact(), "Changes player references without moving either household or treasury: " + result);
            check(firstParty.Ships[0] == firstShip && secondParty.Ships[0] == secondShip
                && firstParty.ItemRoster == firstCargo && secondParty.ItemRoster == secondCargo
                && firstParty.PrisonRoster.TotalManCount == 3 && secondParty.PrisonRoster.TotalManCount == 9
                && firstParty.MemberRoster.Contains(first.CharacterObject) && secondParty.MemberRoster.Contains(second.CharacterObject),
                "Both parties retain their own ships, troops, inventory and prisoners");
            check(a.IsMinorFaction && CheatCommands.TestClanSwitch(new List<string>()).Contains("[player_faction]"),
                "An unlanded, unaffiliated starting house keeps its native flag and remains selectable");
            string status = CheatCommands.ClanSwitchStatus(new List<string> { "player_faction" });
            check(status.Contains("control=player") && status.Contains("control=NPC") && status.Contains("prisoners=9"),
                "Post-transfer status identifies the new player and the previous party");
            Set(firstParty.LordPartyComponent, "Owner", second);
            check(CheatCommands.ClanSwitchStatus(new List<string> { "player_faction" }).Contains("MISMATCH"),
                "A party owned by the wrong leader cannot report a successful AI handback");
            Set(firstParty.LordPartyComponent, "Owner", first);
            check(_guarded && _correctEvent && _after == 1 && firstParty.Ai.RethinkAtNextHourlyTick,
                "Pair-specific guard, new main party event and AI handback");
            check(Confirm().Contains("different") && _after == 1, "A repeated confirmation does not fire events again");
            _failLate = true;
            check(Confirm("player_faction", "old_head").Contains("Reload without saving") && Bound(a) && Intact() && _after == 2,
                "Post-change failure warns without replaying events or duplicating property");
            check((bool)AccessTools.Method(Guard, "Prefix").Invoke(null, new object[] { second, first }),
                "The inheritance guard is released after a failed listener");

            _failLate = false;
            Replace(AccessTools.PropertyGetter(typeof(Kingdom), "All"), nameof(Kingdoms));
            Replace(AccessTools.PropertyGetter(typeof(Hero), "IsChild"), nameof(Child));
            Replace(AccessTools.PropertyGetter(typeof(Hero), "IsNotable"), nameof(Skip));
            Replace(AccessTools.PropertyGetter(typeof(Hero), "IsWanderer"), nameof(Skip));
            bool Rule(string type, string method, params object[] args) =>
                (bool)AccessTools.Method(Guard.Assembly.GetType("BellumCivile." + type, true), method).Invoke(null, args);
            var realm = Blank<Kingdom>();
            Field(a, "_kingdom", realm);
            a.IsNoble = true;
            _failBefore = true;
            check(Confirm().Contains("interrupted") && Bound(a) && a.IsMinorFaction,
                "An interrupted switch leaves the original vassal's player flag intact");
            _failBefore = false;
            result = Confirm();
            check(result.Contains("Now playing") && Bound(b) && Intact() && a.Kingdom == realm,
                "A player vassal hands the same house back to the AI: " + result);
            check(!Rule("FeudalTitleDisplayHelper", "IsMercenaryLeader", first)
                && Rule("FeudalTitleDisplayHelper", "IsEligibleStyledHero", first),
                "The former vassal uses landed titles rather than the mercenary captain style");
            check(!a.IsMinorFaction && a.IsNoble && NobleClanEligibilityHelper.IsLiveNobleClan(a)
                && Rule("CourtMembershipEligibility", "CanBelong", a, realm)
                && Rule("FiefNominationHelper", "IsValidVoter", a, realm)
                && Rule("FiefNominationHelper", "IsValidCandidate", a, realm, null),
                "The former house is a noble vassal for the encyclopedia, court and fief votes");
            status = CheatCommands.ClanSwitchStatus(new List<string> { "player_faction" }).Split('\n')[1];
            check(status.Contains("minor=False, mercenary service=False") && status.Contains("control=NPC"),
                "The switch diagnostics report faction and contract status");

            var store = new CrownPlayerDepartureTests.Store();
            CrownAccessionBehavior.Instance.SyncData(store);
            behaviors.RemoveBehavior<CrownAccessionBehavior>();
            behaviors.AddBehavior(new CrownAccessionBehavior());
            store.IsLoading = true;
            CrownAccessionBehavior.Instance.SyncData(store);
            check(Confirm("player_faction", "old_head").Contains("Now playing") && Bound(a)
                && a.IsMinorFaction && a.IsNoble && !b.IsMinorFaction && Intact(),
                "Returning after a reload restores only the original player house's minor flag");
            Set(a, "IsMinorFaction", false);
            check(Confirm().Contains("Now playing") && Confirm("player_faction", "old_head").Contains("Now playing")
                && Bound(a) && !a.IsMinorFaction, "A starting house without the native flag never acquires it");
            Set(b, "IsMinorFaction", true);
            check(Rule("FeudalTitleDisplayHelper", "IsMercenaryLeader", second)
                && !NobleClanEligibilityHelper.IsLiveNobleClan(b), "Genuine minor factions still use captain styling");
            Set(b, "IsMinorFaction", false);
            RunTransferConditions(check, Replace, a);
            RunDynasticContinuation(check, behaviors, a, b, Replace);
            RunSeparateCommand(check, Replace);
        }
        finally
        {
            hooks.UnpatchAll(hooks.Id);
            current.SetValue(null, oldGame);
            AccessTools.Property(typeof(Campaign), "Current").SetValue(null, oldCampaign);
        }
    }
}
