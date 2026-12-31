using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using BellumCivile;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Conversation;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;
using TaleWorlds.Localization;

internal static class KingdomServiceDialogueTests
{
    private static Hero _player, _speaker, _ruler;
    private static Kingdom _enemy;
    private static int _rulerRelation, _lordRelation;
    private static T Blank<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));
    private static void Set(object target, string field, object value) => AccessTools.Field(target.GetType(), field).SetValue(target, value);
    private static bool Player(ref Hero __result) { __result = _player; return false; }
    private static bool Speaker(ref Hero __result) { __result = _speaker; return false; }
    private static bool Relation(Hero __instance, ref float __result)
    { __result = __instance == _ruler ? _rulerRelation : _lordRelation; return false; }
    private static bool AtWar(IFaction __0, ref bool __result)
    { __result = __0 == _enemy; return false; }
    private static bool Strength(ref float __result) { __result = 100f; return false; }
    private static bool Skip() => false;
    private static bool Variation(ConversationSentence __instance, ref ConversationSentence __result)
    { __result = __instance; return false; }

    internal static void Run(Action<bool, string> check)
    {
        var harmony = new Harmony("bellum.tests.kingdom_service");
        var previous = Campaign.Current;
        void Patch(MethodBase method, string prefix) => harmony.Patch(method,
            prefix: new HarmonyMethod(typeof(KingdomServiceDialogueTests), prefix));
        Hero Noble(string name, Kingdom realm)
        {
            var hero = Blank<Hero>();
            var clan = Blank<Clan>();
            Set(hero, "_name", new TextObject(name));
            Set(hero, "_clan", clan);
            Set(clan, "_leader", hero);
            Set(clan, "_kingdom", realm);
            Set(clan, "_settlementsCache", new MBList<Settlement>());
            return hero;
        }

        try
        {
            var campaign = Blank<Campaign>();
            AccessTools.Property(typeof(Campaign), "Current").SetValue(null, campaign);
            var manager = Blank<ConversationManager>();
            var lines = new List<ConversationSentence>();
            Set(manager, "_sentences", lines);
            Set(manager, "stateMap", new Dictionary<string, int>());
            Set(campaign, "<ConversationManager>k__BackingField", manager);
            var models = Blank<GameModels>();
            Set(campaign, "_gameModels", models);
            Set(models, "<ClanTierModel>k__BackingField", Blank<DefaultClanTierModel>());
            Set(models, "<DiplomacyModel>k__BackingField", Blank<DefaultDiplomacyModel>());
            var objects = Blank<CampaignObjectManager>();
            var kingdoms = new MBList<Kingdom>();
            Set(objects, "_kingdoms", kingdoms);
            Set(campaign, "<CampaignObjectManager>k__BackingField", objects);
            var realm = Blank<Kingdom>();
            Set(realm, "_clans", new MBList<Clan>());
            Set(realm, "<Name>k__BackingField", new TextObject("Vlandia"));
            Set(realm, "<InformalName>k__BackingField", new TextObject("Vlandia"));
            _player = Noble("Captain", null);
            _ruler = Noble("King Derthert", realm);
            var lord = _speaker = Noble("Count Ingalther", realm);
            Set(realm, "_rulingClan", _ruler.Clan);
            var clan = _player.Clan;
            Set(campaign, "<PlayerDefaultFaction>k__BackingField", clan);
            Patch(AccessTools.PropertyGetter(typeof(Hero), "MainHero"), nameof(Player));
            Patch(AccessTools.PropertyGetter(typeof(Hero), "OneToOneConversationHero"), nameof(Speaker));
            Patch(AccessTools.Method(typeof(Hero), "GetRelationWithPlayer"), nameof(Relation));
            Patch(AccessTools.Method(typeof(Clan), "IsAtWarWith"), nameof(AtWar));
            Patch(AccessTools.Method(typeof(Kingdom), "IsAtWarWith"), nameof(Skip));
            Patch(AccessTools.PropertyGetter(typeof(Kingdom), "CurrentTotalStrength"), nameof(Strength));
            Patch(AccessTools.Method(typeof(Hero), "SetTextVariables"), nameof(Skip));
            Patch(AccessTools.Method(typeof(ConversationSentence), "Variation"), nameof(Variation));
            Patch(AccessTools.Method(typeof(Hero).Assembly.GetType("TaleWorlds.CampaignSystem.Extensions.TextObjectExtensions"),
                "SetCharacterProperties", new[] { typeof(TextObject), typeof(string), typeof(CharacterObject), typeof(bool) }), nameof(Skip));
            harmony.CreateClassProcessor(typeof(BellumClanTierModel).Assembly.GetType("BellumCivile.Patches.KingdomServiceDialoguePatch")).Patch();
            AccessTools.Method(typeof(LordConversationsCampaignBehavior), "AddHeroGeneralConversations")
                .Invoke(Blank<LordConversationsCampaignBehavior>(), new object[] { new CampaignGameStarter(null, manager) });

            ConversationSentence Line(string suffix) => lines.Single(l => l.Id == "player_is_offering_" + suffix);
            var contract = Line("mercenary");
            var oath = Line("vassalage");
            var promotion = Line("vassalage_while_mercenary");
            Set(clan, "_tier", 2);
            _lordRelation = 30;
            _rulerRelation = -20;
            check(!contract.OnClickableCondition(out var hint) && hint.GetID() == "BC_Oath_Relation"
                && ReferenceEquals(hint.Attributes["HERO"], _ruler.Name) && hint.Attributes["CURRENT"].ToString() == "-20"
                && hint.Attributes["MINIMUM"].ToString() == "-10", "Ingalther's contract names Derthert and reports his actual relation");
            check(!oath.OnClickableCondition(out hint) && ReferenceEquals(hint.Attributes["RULER"], _ruler.Name),
                "The ordinary oath names the ruler through an intermediary");
            _speaker = _ruler;
            check(!oath.OnClickableCondition(out hint) && hint.GetID() == "BC_Oath_Requirements", "Direct oath has the same requirements");
            _speaker = lord;
            _lordRelation = -30;
            _rulerRelation = -10;
            check(contract.OnClickableCondition(out hint) && hint == null && oath.OnClickableCondition(out hint) && hint == null,
                "Exactly -10 with the ruler unlocks both offers despite a hostile intermediary");
            kingdoms.Add(_enemy = Blank<Kingdom>());
            check(!contract.OnClickableCondition(out hint) && hint.GetID() == "BC_Oath_Wars"
                && !oath.OnClickableCondition(out hint) && hint.GetID() == "BC_Oath_Wars",
                "A hostile intermediary cannot conceal an incompatible war on either offer");
            _lordRelation = 30;
            check(!contract.OnClickableCondition(out hint) && hint.GetID() == "5Que0iuJ",
                "The native war explanation remains when already correct");
            kingdoms.Clear();
            _lordRelation = -30;
            Set(clan, "_tier", 0);
            check(!contract.OnClickableCondition(out hint) && hint.GetID() == "kXcUbkEW", "Native mercenary tier explanation remains");
            Set(clan, "_tier", 1);
            ((MBList<Settlement>)clan.Settlements).Add(Blank<Settlement>());
            check(!contract.OnClickableCondition(out hint) && hint.GetID() == "fJxnOIHS", "A hostile intermediary cannot conceal settlement ownership");
            ((MBList<Settlement>)clan.Settlements).Clear();
            check(!promotion.OnCondition(), "No promotion outside an existing contract");
            Set(clan, "_kingdom", realm);
            Set(clan, "<IsUnderMercenaryService>k__BackingField", true);
            check(promotion.OnCondition() && !promotion.OnClickableCondition(out hint) && hint.GetID() == "D1JTdYt6",
                "Promotion remains visible below tier two");
            Set(clan, "_tier", 2);
            check(promotion.OnCondition() && !promotion.OnClickableCondition(out hint) && ReferenceEquals(hint.Attributes["HERO"], lord.Name),
                "Promotion correctly checks the speaking lord");
            _lordRelation = -10;
            _rulerRelation = -20;
            check(promotion.OnCondition() && promotion.OnClickableCondition(out hint) && hint == null,
                "Promotion preserves the native boundary and clears an earlier hint");
            Set(lord, "_heroState", Hero.CharacterStates.Prisoner);
            check(!promotion.OnCondition(), "A captive lord cannot discuss promotion");
            Set(lord, "_heroState", Hero.CharacterStates.Active);
            Set(clan, "_tier", 1);
            Set(lord.Clan, "<IsUnderMercenaryService>k__BackingField", true);
            check(!promotion.OnCondition(), "A fellow mercenary cannot discuss promotion");
            _speaker = _player;
            check(!promotion.OnCondition(), "The player's own clan cannot discuss promotion");
            _speaker = _ruler;
            Set(clan, "_kingdom", Blank<Kingdom>());
            check(!promotion.OnCondition(), "Low tier does not reveal a foreign employer's promotion");
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
            AccessTools.Property(typeof(Campaign), "Current").SetValue(null, previous);
        }
    }
}
