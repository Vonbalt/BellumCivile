using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Xml;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;

internal static class LivingHandoverTests
{
    private static T Blank<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));
    private static readonly Clan House = Blank<Clan>();
    private static readonly MobileParty Party = Blank<MobileParty>();
    private static readonly CampaignEventDispatcher Events = Blank<CampaignEventDispatcher>();
    private static readonly Type Transfer = typeof(RegencyBehavior).Assembly.GetType("BellumCivile.Behaviors.LivingHouseholdHandover", true);
    private static Hero _player, _leader;
    private static int _notifications;
    private static bool _fail, _available, _guarded, _lateFailure;
    private static bool ClanGetter(ref Clan __result) { __result = House; return false; }
    private static bool HeroGetter(ref Hero __result) { __result = _player; return false; }
    private static bool PartyGetter(ref MobileParty __result) { __result = Party; return false; }
    private static bool PartyLeader(ref Hero __result) { __result = _leader; return false; }
    private static bool Command(ref bool __result) { __result = _available; return false; }
    private static bool Lead(Hero __0) { _leader = __0; return false; }
    private static bool Dispatcher(ref CampaignEventDispatcher __result) { __result = Events; return false; }
    private static bool Notify() { _notifications++; return false; }
    private static bool Pay(Hero __0, Hero __1, int __2)
    { __0.Gold -= __2; __1.Gold += __2; return false; }
    private static bool Call(string name, params object[] args) =>
        (bool)AccessTools.Method(Transfer, name).Invoke(null, args);
    private static bool Switch(Hero __0)
    {
        _guarded = !Call("Prefix", _player, __0) && Call("Prefix", __0, _player)
            && !Call("TryTransfer", _player, __0);
        if (_fail) throw new InvalidOperationException("Simulated switch failure");
        _player = __0;
        if (_lateFailure) throw new InvalidOperationException("Simulated listener failure after control changed");
        return false;
    }

    internal static void Run(Action<bool, string> check, string game)
    {
        Assembly.LoadFrom(Path.Combine(game, "Modules", "SandBox", "bin", "Win64_Shipping_Client", "SandBox.dll"));
        var patches = new Harmony("bellum.tests.living-handover");
        void Replace(MethodInfo method, string prefix) =>
            patches.Patch(method, prefix: new HarmonyMethod(typeof(LivingHandoverTests), prefix));
        Hero Person(string id)
        {
            var hero = Blank<Hero>();
            hero.StringId = id;
            AccessTools.Field(typeof(Hero), "_clan").SetValue(hero, House);
            AccessTools.Field(typeof(Hero), "_heroState").SetValue(hero, Hero.CharacterStates.Active);
            return hero;
        }
        try
        {
            check(!Call("Supported"), "Missing inheritance hooks fail closed");
            patches.CreateClassProcessor(Transfer).Patch();
            check(Call("Supported"), "Both installed Sandbox heir callbacks accept the guard");
            Replace(AccessTools.PropertyGetter(typeof(Clan), "PlayerClan"), nameof(ClanGetter));
            Replace(AccessTools.PropertyGetter(typeof(Hero), "MainHero"), nameof(HeroGetter));
            Replace(AccessTools.PropertyGetter(typeof(MobileParty), "MainParty"), nameof(PartyGetter));
            Replace(AccessTools.PropertyGetter(typeof(MobileParty), "LeaderHero"), nameof(PartyLeader));
            Replace(AccessTools.Method(typeof(MobileParty), "ChangePartyLeader"), nameof(Lead));
            Replace(AccessTools.PropertyGetter(typeof(CampaignEventDispatcher), "Instance"), nameof(Dispatcher));
            Replace(AccessTools.Method(typeof(CampaignEventDispatcher), "OnClanLeaderChanged"), nameof(Notify));
            Replace(AccessTools.Method(typeof(GiveGoldAction), "ApplyBetweenCharacters"), nameof(Pay));
            Replace(AccessTools.Method(typeof(ChangePlayerCharacterAction), "Apply"), nameof(Switch));
            Replace(AccessTools.Method(Transfer, "CanShareCommand"), nameof(Command));

            Hero parent = _player = _leader = Person("parent"), child = Person("child");
            House.SetLeader(parent);
            parent.Gold = 940;
            child.Gold = 10;
            bool Attempt() => Call("TryTransfer", parent, child);
            check(!Attempt(), "Unready party cannot change leaders");
            _available = true;
            _fail = true;
            check(!Attempt() && House.Leader == parent && _leader == parent && _player == parent
                && parent.Gold == 940 && child.Gold == 10 && _notifications == 0, "Rejected native switch restores both leaders and keeps the treasury");
            check(Call("Prefix", parent, child), "Failed transfer restores ordinary inheritance");
            _fail = false;
            check(Attempt() && _player == child && House.Leader == child && _leader == child,
                "Player, household and party leadership agree");
            check(_guarded && Call("Prefix", parent, child), "Inventory guard is pair-specific, temporary and blocks reentry");
            check(parent.IsActive && parent.Clan == House && child.Clan == House, "Former leader remains an active family member");
            check(!Attempt() && _notifications == 1 && parent.Gold == 0 && child.Gold == 950, "Treasury and leader notification delivered once");

            var grandchild = Person("grandchild");
            _lateFailure = true;
            check(Call("TryTransfer", child, grandchild) && _player == grandchild && grandchild.Gold == 950
                && child.Gold == 0 && _notifications == 2, "A failed listener after the switch cannot strand the treasury");

            var partition = new PartitionSuccessionBehavior();
            var remember = AccessTools.Method(typeof(PartitionSuccessionBehavior), "RecordCadetDescent");
            var shares = AccessTools.Method(typeof(PartitionSuccessionBehavior), "SharesDynasty");
            bool Related(Clan a, Clan b) => (bool)shares.Invoke(partition, new object[] { a, b });
            void Record(Clan source, Clan branch, Clan born)
            {
                var founder = Person("founder");
                AccessTools.Field(typeof(Hero), "_clan").SetValue(founder, branch);
                AccessTools.Field(typeof(Hero), "_originClan").SetValue(founder, born);
                remember.Invoke(partition, new object[] { source, branch, founder });
            }
            House.StringId = "original";
            var branch1 = Blank<Clan>(); branch1.StringId = "branch";
            var branch2 = Blank<Clan>(); branch2.StringId = "branch_two";
            var foreign = Blank<Clan>(); foreign.StringId = "foreign";
            var outsider = Blank<Clan>(); outsider.StringId = "unrelated";
            Record(House, branch1, House);
            Record(branch1, branch2, branch1);
            check(Related(branch2, House) && Related(branch1, branch2),
                "A cadet of a cadet still belongs to the original dynasty");
            Record(House, outsider, foreign);
            check(!Related(House, outsider), "Marrying into a clan does not create a branch of its dynasty");
            Record(foreign, branch1, foreign);
            check(Related(branch1, House) && !Related(branch1, foreign), "A repeated settlement cannot overwrite a branch's origin");
            var store = new CrownPlayerDepartureTests.Store();
            partition.SyncData(store);
            partition = new PartitionSuccessionBehavior();
            store.IsLoading = true;
            partition.SyncData(store);
            check(Related(House, branch2) && !Related(House, foreign), "Descent survives loading without inferring missing ties");

            var extension = Transfer.Assembly.GetType("BellumCivile.ViewModelMixin.ClanHouseholdSuccessionExtension", true);
            var target = extension.GetCustomAttributesData().Single(a => a.AttributeType.Name == "PrefabExtensionAttribute");
            var prefab = new XmlDocument();
            prefab.Load(Path.Combine(game, "Modules", "SandBox", "GUI", "Prefabs", "Clan",
                target.ConstructorArguments[0].Value + ".xml"));
            var matches = prefab.SelectNodes((string)target.ConstructorArguments[1].Value);
            check(matches.Count == 1 && matches[0].SelectSingleNode("ancestor::Widget[@Id='TopPanel']") != null
                && matches[0].SelectSingleNode("ancestor::*[@DataSource]") == null,
                "The installed clan name panel has a unique screen-level insertion point beside the clan name");
            var instance = Activator.CreateInstance(extension);
            var addition = (XmlDocument)extension.GetMethod("GetPrefabExtension").Invoke(instance, null);
            check(extension.GetProperty("Type").GetValue(instance).ToString() == "Append",
                "Appending the action preserves the native header and member controls");
            var panel = matches[0].ParentNode.InsertAfter(prefab.ImportNode(addition.DocumentElement, true), matches[0]);
            var button = panel.SelectSingleNode("Children/ButtonWidget[@Command.Click='ExecuteRelinquish' and @IsEnabled='@CanRelinquish']");
            var kingdom = new XmlDocument();
            kingdom.Load(Path.Combine(game, "Modules", "SandBox", "GUI", "Prefabs", "KingdomManagement", "KingdomManagement.xml"));
            var native = kingdom.SelectSingleNode("//Widget[@Id='AbdicateLeadershipButton']/Children/ButtonWidget");
            check(button.Attributes["Brush"].Value == native.Attributes["Brush"].Value
                && button.SelectSingleNode("Children/TextWidget[@Text='@RelinquishText']").Attributes["Brush"].Value ==
                    native.SelectSingleNode("Children/TextWidget").Attributes["Brush"].Value
                && panel.SelectSingleNode("Children/HintWidget[@DataSource='{RelinquishHint}']") != null,
                "The header action matches the native abdication style and keeps the disabled hint");
            var nativePanel = native.ParentNode.ParentNode;
            check(panel.Attributes["HorizontalAlignment"].Value == nativePanel.Attributes["HorizontalAlignment"].Value
                && panel.Attributes["MarginRight"].Value == nativePanel.Attributes["MarginRight"].Value
                && panel.Attributes["PositionXOffset"] == null
                && panel.Attributes["SuggestedWidth"].Value == native.Attributes["SuggestedWidth"].Value
                && panel.Attributes["SuggestedHeight"].Value == native.Attributes["SuggestedHeight"].Value,
                "The succession action uses the Leave Kingdom button's right anchor and size, clear of the name frame");
            var mixin = Transfer.Assembly.GetType("BellumCivile.ViewModelMixin.ClanHouseholdSuccessionMixin", true);
            check(mixin.BaseType.GetGenericArguments().Single().Name == "ClanManagementVM"
                && mixin.GetMethod("ExecuteRelinquish") != null && mixin.GetProperty("RelinquishHint") != null,
                "The action uses the clan screen, not the member currently selected");
        }
        finally { patches.UnpatchAll(patches.Id); }
    }
}
