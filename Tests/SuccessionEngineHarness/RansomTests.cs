using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using BellumCivile;
using BellumCivile.Behaviors;
using BellumCivile.Patches;
using HarmonyLib;
using SandBox.CampaignBehaviors;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.BarterSystem;
using TaleWorlds.CampaignSystem.BarterSystem.Barterables;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.CampaignBehaviors.BarterBehaviors;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Party.PartyComponents;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

internal static class RansomTests
{
    private sealed class Model : DefaultRansomValueCalculationModel
    {
        public override int PrisonerRansomValue(CharacterObject prisoner, Hero sellerHero = null) => 17778;
    }

    private static Hero _main, _hostage, _child;
    private static CharacterObject _rescued;
    private static Clan _captor;
    private static PartyBase _jail;
    private static Settlement _site;
    private static string _menu;
    private static float _weeks;
    private static bool _veto;
    private static readonly List<(Hero, Hero, int, string, float, RelationMemoryScope)> Memories =
        new List<(Hero, Hero, int, string, float, RelationMemoryScope)>();
    private static T Blank<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));
    private static void Field(object o, string name, object value) => AccessTools.Field(o.GetType(), name).SetValue(o, value);
    private static Hero Lord(Clan house, int gold = 0)
    {
        var hero = Blank<Hero>();
        Field(hero, "_clan", house);
        Field(hero, "_heroState", Hero.CharacterStates.Active);
        hero.Gold = gold;
        if (house.Leader == null)
        {
            Field(house, "_leader", hero);
            Field(house, "_aliveLordsCache", new MBList<Hero>());
        }
        ((MBList<Hero>)house.AliveLords).Add(hero);
        return hero;
    }

    private static void Hold(Hero hero, bool held = true)
    {
        Field(hero, "_heroState", held ? Hero.CharacterStates.Prisoner : Hero.CharacterStates.Released);
        AccessTools.Property(typeof(Hero), "PartyBelongedToAsPrisoner").SetValue(hero, held ? _jail : null);
    }

    private static bool MainHero(ref Hero __result) { __result = _main; return false; }
    private static bool CurrentSite(ref Settlement __result) { __result = _site; return false; }
    private static bool Menu(string __0) { _menu = __0; return false; }
    private static bool CaptiveHero(ref Hero __result) { __result = _rescued.HeroObject; return false; }
    private static bool CaptiveCharacter(ref CharacterObject __result) { __result = _rescued; return false; }
    private static bool Player(ref Clan __result) { __result = _main.Clan; return false; }
    private static bool Captor(ref Clan __result) { __result = _captor; return false; }
    private static bool JailFaction(ref IFaction __result) { __result = _captor.MapFaction; return false; }
    private static bool Protected(Hero __0, ref bool __result) { __result = __0 == _hostage; return false; }
    private static bool Child(Hero __instance, ref bool __result) { __result = __instance == _child; return false; }
    private static bool Weeks(ref float __result) { __result = _weeks; return false; }
    private static bool Skip() => false;
    private static bool Release(Hero __0)
    {
        if (!_veto) Hold(__0, false);
        return false;
    }
    private static bool Request(BarterData __0)
    {
        new GoldBarterBehavior().CheckForBarters(__0);
        return false;
    }
    private static bool Remember(Hero firstHero, Hero secondHero, int relationChange, string sourceId,
        float durationYears, RelationMemoryScope scope)
    {
        Memories.Add((firstHero, secondHero, relationChange, sourceId, durationYears, scope));
        return false;
    }

    public static void Run(Action<bool, string> check)
    {
        var h = new Harmony("bellum.test.ransom");
        var old = Campaign.Current;
        var config = AccessTools.Field(typeof(BellumCivileOptions), "_settings");
        var prior = config.GetValue(null);
        var settings = Blank<BellumCivileSettings>();
        void Hook(Type t, string method, string prefix, Type[] args = null) =>
            h.Patch(AccessTools.Method(t, method, args), prefix: new HarmonyMethod(typeof(RansomTests), prefix));
        try
        {
            var campaign = Blank<Campaign>();
            var models = Blank<GameModels>();
            Field(campaign, "_gameModels", models);
            Field(campaign, "<BarterManager>k__BackingField", new BarterManager());
            AccessTools.Property(typeof(GameModels), "DiplomacyModel").SetValue(models, new DefaultDiplomacyModel());
            AccessTools.Property(typeof(GameModels), "RansomValueCalculationModel").SetValue(models, new Model());
            AccessTools.Property(typeof(GameModels), "PrisonBreakModel").SetValue(models, new DefaultPrisonBreakModel());
            var dispatcher = AccessTools.Constructor(typeof(CampaignEventDispatcher), new[] { typeof(IEnumerable<CampaignEventReceiver>) })
                .Invoke(new object[] { Array.Empty<CampaignEventReceiver>() });
            AccessTools.Property(typeof(Campaign), "CampaignEventDispatcher").SetValue(campaign, dispatcher);
            campaign.AddCampaignBehaviorManager(new CrownPlayerDepartureTests.Manager());
            AccessTools.Property(typeof(Campaign), "Current").SetValue(null, campaign);
            config.SetValue(null, settings);
            settings.NobleRansomPercent = 500;
            Hook(typeof(Hero), "get_MainHero", nameof(MainHero));
            Hook(typeof(CharacterObject), "get_OneToOneConversationCharacter", nameof(CaptiveCharacter));
            Hook(typeof(Hero), "get_OneToOneConversationHero", nameof(CaptiveHero));
            Hook(typeof(EndCaptivityAction), "ApplyByReleasedAfterBattle", nameof(Release));
            Hook(typeof(Clan), "get_PlayerClan", nameof(Player));
            Hook(typeof(Hero), "get_IsChild", nameof(Child));
            Hook(typeof(CampaignTime), "get_Now", nameof(Skip));
            Hook(typeof(CampaignTime), "get_ElapsedWeeksUntilNow", nameof(Weeks));
            Hook(typeof(PartyBase), "get_MapFaction", nameof(JailFaction));
            Hook(typeof(HouseholdRansomBehavior), "ResolveCaptorClan", nameof(Captor));
            Hook(typeof(RansomOfferCampaignBehavior), "GetCaptorClanOfPrisoner", nameof(Captor));
            Hook(typeof(CampaignEventDispatcher), "OnBarterablesRequested", nameof(Request));
            Hook(typeof(HostageCustodyGuard), "IsProtected", nameof(Protected));
            Hook(typeof(EndCaptivityAction), "ApplyByRansom", nameof(Release));
            Hook(typeof(EndCaptivityAction), "ApplyByEscape", nameof(Release));
            Hook(typeof(SkillLevelingManager), "OnPrisonBreakEnd", nameof(Skip));
            Hook(typeof(EndCaptivityAction), "ApplyByReleasedByChoice", nameof(Release), new[] { typeof(Hero), typeof(Hero) });
            Hook(typeof(BellumCivileLogger), "Log", nameof(Skip));
            Hook(typeof(RelationMemoryService), "ApplyChange", nameof(Remember));
            Hook(typeof(BellumCivileNotifications), "ShowPersonal", nameof(Skip), new[] { typeof(TextObject), typeof(Color) });
            foreach (var patch in new[] { typeof(HostageRansomOfferGuardPatch), typeof(HostageRansomPaymentGuardPatch),
                typeof(NobleRansomPricePatch), typeof(NobleRansomBarterPatch), typeof(NobleRansomOfferPatch),
                typeof(NobleRansomNoticePatch), typeof(NobleRansomPaymentPatch), typeof(PrisonerFreedomMemoryPatch),
                typeof(PrisonBreakCustodyPatch), typeof(PrisonBreakRewardPatch), typeof(PrisonBreakRelationPatch) })
                check(h.CreateClassProcessor(patch).Patch().Count == (patch == typeof(PrisonerFreedomMemoryPatch) ? 4 :
                    patch == typeof(PrisonBreakCustodyPatch) ? 3 : patch == typeof(PrisonBreakRewardPatch) ? 2 :
                    patch == typeof(HostageRansomOfferGuardPatch) ? 2 : 1), "Installed game hooks: " + patch.Name);

            _main = Lord(Blank<Clan>(), 88000);
            _jail = Blank<PartyBase>();
            var jailer = Lord(_captor = Blank<Clan>());
            var house = Blank<Clan>();
            var ruler = Lord(house, 150000);
            var sponsor = Lord(house, 81000);
            _child = Lord(house, 200000);
            Hold(ruler);
            var item = new SetPrisonerFreeBarterable(ruler, jailer, _jail, sponsor);
            check(item.GetUnitValueForFaction(_captor) == -80000 && item.GetUnitValueForFaction(house) == 80000
                && item.GetUnitValueForFaction(_main.Clan) == 0, "Only the two sides value the release; 16k becomes 80k");
            check(NobleRansom.Quote(80000) == 88000 && NobleRansom.CanPay(_main, 88000) && !NobleRansom.CanPay(_main, 88001),
                "Player may pay the exact quote but never short");
            _weeks = 20;
            check(item.GetUnitValueForFaction(house) == 120000 && item.GetUnitValueForFaction(_captor) == -80000
                && NobleRansom.Quote(item.GetUnitValueForFaction(house)) == 132000, "Capped time premium does not raise the captor's demand");
            settings.NobleRansomPercent = 100;
            check(item.GetUnitValueForFaction(_captor) == -16000, "100% restores the model-based captor price");
            settings.NobleRansomPercent = 500;
            _weeks = 1;
            check(item.GetUnitValueForFaction(house) == 88000 && item.GetUnitValueForFaction(house) == 88000,
                "One week adds 10% without rerolling");
            check(NobleRansom.FindPayer(ruler, 80000) == sponsor && NobleRansom.FindPayer(ruler, 80001) == ruler,
                "An adult sponsor must keep 1,000; otherwise use the ruler's real purse");
            _hostage = ruler;
            check(!NobleRansom.MayRelease(ruler), "Treaty custody blocks release");
            _hostage = null;
            NobleRansom.Negotiate(_captor, ruler, sponsor);
            check(!ruler.IsPrisoner && jailer.Gold == 80000 && sponsor.Gold == 1000 && ruler.Gold == 150000,
                "Native AI barter balances a captured ruler against the paying relative's gold");
            check(Memories.Count == 1 && Memories[0] == (ruler, sponsor, 10, RelationMemorySources.PaidRansom, 8f, RelationMemoryScope.Personal),
                "The freed ruler thanks the actual sponsor personally");
            check(item.GetUnitValueForFaction(_captor) == 0 && item.GetUnitValueForFaction(house) == 80000,
                "War Sails post-release reads do not dereference an empty prison or reverse the levy");
            item.Apply();
            NobleRansom.Thank(ruler, ruler);
            check(Memories.Count == 1, "No duplicate or self gratitude");
            Hold(ruler);
            _veto = true;
            item.Apply();
            check(ruler.IsPrisoner && Memories.Count == 1, "Refused release grants nothing");
            _veto = false;
            var courier = new RansomOfferCampaignBehavior();
            var accept = AccessTools.Method(courier.GetType(), "AcceptRansomOffer");
            _captor = _main.Clan;
            courier.SetCurrentRansomHero(ruler, sponsor);
            accept.Invoke(courier, new object[] { 88000 });
            check(ruler.IsPrisoner && sponsor.Gold == 1000 && _main.Gold == 88000 && Memories.Count == 1,
                "Expired affordability cancels without creating gold");
            sponsor.Gold = 89000;
            _veto = true;
            courier.SetCurrentRansomHero(ruler, sponsor);
            accept.Invoke(courier, new object[] { 88000 });
            check(ruler.IsPrisoner && sponsor.Gold == 89000 && _main.Gold == 88000 && Memories.Count == 1,
                "A veto after acceptance of a valid quote does not charge the NPC");
            _veto = false;
            courier.SetCurrentRansomHero(ruler, sponsor);
            accept.Invoke(courier, new object[] { 88000 });
            check(!ruler.IsPrisoner && sponsor.Gold == 1000 && _main.Gold == 176000 && Memories.Count == 2
                && Memories[1].Item2 == sponsor, "Accepted offer pays once and credits the payer, not the captor");

            var peacemaker = Lord(Blank<Clan>());
            var home = Blank<Kingdom>();
            Field(house, "_kingdom", home);
            Field(home, "_rulingClan", peacemaker.Clan);
            var abroad = Blank<Kingdom>();
            Field(_captor, "_kingdom", abroad);
            Field(abroad, "_rulingClan", _captor);
            var prisoners = new RetainedTreatyPrisonerBehavior();
            var thanked = new HashSet<Clan>();
            Hold(sponsor);
            Hold(ruler);
            Memories.Clear();
            check(prisoners.ReleaseByExchange(sponsor, thanked) && prisoners.ReleaseByExchange(ruler, thanked)
                && Memories.Count == 3 && Memories[0] == (sponsor, peacemaker, 5, RelationMemorySources.ExchangeRelease, 8f, RelationMemoryScope.Personal)
                && Memories[1].Item4 == RelationMemorySources.ReleasedMyKinsman && Memories[1].Item6 == RelationMemoryScope.House
                && Memories[2].Item1 == ruler, "Exchanges credit each captive's ruler and the releasing ruler once per house");
            Hold(sponsor);
            _veto = true;
            check(!prisoners.ReleaseByTreaty(sponsor) && Memories.Count == 3, "A blocked treaty release earns no gratitude");
            _veto = false;
            check(prisoners.ReleaseByTreaty(sponsor) && !prisoners.ReleaseByTreaty(sponsor) && Memories.Count == 5
                && Memories[3] == (sponsor, peacemaker, 10, RelationMemorySources.PeaceRelease, 8f, RelationMemoryScope.Personal),
                "Treaty release grants personal and house gratitude exactly once");

            _captor = jailer.Clan;
            _weeks = 0;
            Memories.Clear();
            var relative = Lord(_main.Clan);
            Hold(relative);
            check(NobleRansom.FindPayer(relative, 88000) == _main, "A player household never offers another member's purse");
            courier.SetCurrentRansomHero(relative, _main);
            accept.Invoke(courier, new object[] { 88000 });
            check(!relative.IsPrisoner && _main.Gold == 88000 && jailer.Gold == 168000 && Memories.Count == 1
                && Memories[0] == (relative, _main, 10, RelationMemorySources.PaidRansom, 8f, RelationMemoryScope.Personal),
                "Paying a courier frees the relative and awards personal gratitude");
            Hold(relative);
            var broker = new HouseholdRansomBehavior();
            int quote = (int)AccessTools.Method(broker.GetType(), "CalculateRansomPrice")
                .Invoke(null, new object[] { relative, _captor, _jail });
            var candidate = Activator.CreateInstance(AccessTools.Inner(broker.GetType(), "HouseholdRansomCandidate"),
                relative, _captor, quote, "Dungeon", false);
            var selected = new List<InquiryElement> { new InquiryElement(candidate, "Relative", null, true, "") };
            void Confirm() => AccessTools.Method(broker.GetType(), "HandleHouseholdRansomSelection")
                .Invoke(broker, new object[] { selected });
            _veto = true;
            Confirm();
            check(quote == 88000 && relative.IsPrisoner && _main.Gold == quote && Memories.Count == 1,
                "Broker uses the courier quote and does not charge when release is vetoed");
            _veto = false;
            Confirm();
            Confirm();
            check(!relative.IsPrisoner && _main.Gold == 0 && jailer.Gold == 256000 && Memories.Count == 2
                && Memories[1] == Memories[0], "Exact-price broker payment and gratitude cannot recur from a stale selection");
            Hold(sponsor);
            new SetPrisonerFreeBarterable(sponsor, jailer, _jail, _main).Apply();
            check(!sponsor.IsPrisoner && Memories.Count == 3 && Memories[2].Item1 == sponsor && Memories[2].Item2 == _main,
                "Direct barter credits the player even for another house's noble and non-cash terms");

            Memories.Clear();
            Hold(sponsor);
            _rescued = Blank<CharacterObject>();
            Field(_rescued, "_heroObject", sponsor);
            Field(sponsor, "_characterObject", _rescued);
            Blank<LordConversationsCampaignBehavior>().conversation_player_liberates_prisoner_on_consequence();
            check(!sponsor.IsPrisoner && Memories.Count == 1
                && Memories[0] == (_main, sponsor, 15, RelationMemorySources.RescuedFromCaptivity, 8f, RelationMemoryScope.Personal),
                "The battlefield rescue dialogue replaces the native reward with a single +15 personal memory for eight years");

            Memories.Clear();
            var breakout = new PrisonBreakCampaignBehavior();
            Hook(typeof(Settlement), "get_CurrentSettlement", nameof(CurrentSite));
            Hook(typeof(GameMenu), "SwitchToMenu", nameof(Menu));
            _site = Blank<Settlement>();
            _site.Town = Blank<Town>();
            AccessTools.Property(typeof(Settlement), "Party").SetValue(_site, _jail);
            var target = AccessTools.Field(breakout.GetType(), "_prisonerHero");
            var finish = AccessTools.Method(breakout.GetType(), "prison_break_end_with_success_on_consequence");
            var entry = new InquiryElement(_rescued, "Prisoner", null, true, "Bribe");
            void Choose()
            {
                _menu = null;
                AccessTools.Method(breakout.GetType(), "StartPrisonBreak").Invoke(breakout,
                    new object[] { new List<InquiryElement> { entry } });
            }
            Hold(sponsor);
            check(ReferenceEquals(PrisonBreakCustodyPatch.CheckOption(entry), entry), "Ordinary prisoner keeps the native price and eligibility");
            Choose();
            check(_menu == "start_prison_break" && target.GetValue(breakout) == sponsor, "A local dungeon prisoner reaches the native confirmation");
            var garrison = Blank<MobileParty>();
            Field(garrison, "<Party>k__BackingField", _jail);
            _site.Town.GarrisonPartyComponent = Blank<GarrisonPartyComponent>();
            AccessTools.Property(typeof(PartyComponent), "MobileParty").SetValue(_site.Town.GarrisonPartyComponent, garrison);
            AccessTools.Property(typeof(Settlement), "Party").SetValue(_site, Blank<PartyBase>());
            Choose();
            check(_menu == "start_prison_break", "A local garrison prisoner is equally eligible");
            _site.Town.GarrisonPartyComponent = null;
            Choose();
            check(_menu == null && target.GetValue(breakout) == null, "A prisoner moved elsewhere cannot be selected");
            AccessTools.Property(typeof(Settlement), "Party").SetValue(_site, _jail);
            _hostage = sponsor;
            var blocked = PrisonBreakCustodyPatch.CheckOption(entry);
            check(!blocked.IsEnabled && blocked.Hint.Contains("treaty"), "Protected hostages are marked unavailable in the dungeon");
            Choose();
            check(target.GetValue(breakout) == null, "A stale selection cannot start a prison break for a hostage");
            _main.Gold = 1000;
            Field(breakout, "_bribeCost", 300);
            Field(breakout, "_previousMenuId", "town_keep_dungeon");
            target.SetValue(breakout, sponsor);
            AccessTools.Method(breakout.GetType(), "OpenPrisonBreakMission").Invoke(breakout, null);
            check(_main.Gold == 1000 && _menu == "town_keep_dungeon" && target.GetValue(breakout) == null,
                "Protection at confirmation returns to the dungeon without payment or mission launch");
            target.SetValue(breakout, sponsor);
            AccessTools.Method(breakout.GetType(), "prison_break_end_with_success_companion").Invoke(breakout, null);
            check(sponsor.IsPrisoner && Memories.Count == 0, "A protected captive cannot be recruited by the companion ending");
            _hostage = null;
            _veto = true;
            target.SetValue(breakout, sponsor);
            finish.Invoke(breakout, null);
            check(sponsor.IsPrisoner && Memories.Count == 0, "A vetoed escape does not earn a rescue memory");
            _veto = false;
            target.SetValue(breakout, sponsor);
            finish.Invoke(breakout, null);
            target.SetValue(breakout, sponsor);
            finish.Invoke(breakout, null);
            check(!sponsor.IsPrisoner && Memories.Count == 1
                && Memories[0] == (_main, sponsor, 15, RelationMemorySources.RescuedFromCaptivity, 8f, RelationMemoryScope.Personal),
                "A dungeon rescue uses the game's +15 once, even if the conversation is replayed");
        }
        finally
        {
            h.UnpatchAll(h.Id);
            config.SetValue(null, prior);
            AccessTools.Property(typeof(Campaign), "Current").SetValue(null, old);
        }
    }
}
