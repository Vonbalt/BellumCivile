using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using BellumCivile;
using BellumCivile.Behaviors;
using BellumCivile.Patches;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

internal static class CompanionOffspringTests
{
    private static Hero _player, _newborn, _removed;
    private static Clan _playerHouse;
    private static MBReadOnlyList<Hero> _visible;
    private static CampaignEventDispatcher _dispatcher;
    private static Clan _birthHouse;
    private static Occupation _birthOccupation;
    private static Hero _birthMother, _birthFather;
    private static CharacterObject _wandererTemplate;
    private static CultureObject _namingCulture;
    private static MethodInfo _beforeNaming;
    private static bool _checkNaming;
    private static int _occupationChanges;
    private static T Blank<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));
    private static bool MainHero(ref Hero __result) { __result = _player; return false; }
    private static bool PlayerHouse(ref Clan __result) { __result = _playerHouse; return false; }
    private static bool Dispatcher(ref CampaignEventDispatcher __result) { __result = _dispatcher; return false; }
    private static bool Skip() => false;
    private static int _weaponSkill;
    private static bool WeaponSkill(ref int __result) { __result = _weaponSkill; return false; }
    private static bool BirthDates(ref ValueTuple<CampaignTime, CampaignTime> __result)
    { __result = default; return false; }
    private static bool CreateBaby(CharacterObject character, ref Hero __result)
    {
        AccessTools.Field(typeof(CharacterObject), "_originCharacter").SetValue(_newborn.CharacterObject,
            character.OriginalCharacter ?? character);
        AccessTools.PropertySetter(typeof(Hero), "Occupation").Invoke(_newborn, new object[] { character.GetDefaultOccupation() });
        __result = _newborn;
        return false;
    }
    private static bool BirthArgs(object __instance, Hero hero, bool isOffspring)
    {
        AccessTools.Field(__instance.GetType(), "<Hero>k__BackingField").SetValue(__instance, hero);
        AccessTools.Field(__instance.GetType(), "<IsOffspring>k__BackingField").SetValue(__instance, isOffspring);
        return false;
    }
    private static bool InitializeBaby(Hero hero, object initializationArgs)
    {
        object Read(string property) => AccessTools.Property(initializationArgs.GetType(), property).GetValue(initializationArgs);
        _birthHouse = (Clan)Read("Clan");
        _birthOccupation = (Occupation)Read("Occupation");
        _birthMother = (Hero)Read("Mother"); _birthFather = (Hero)Read("Father");
        hero.Mother = _birthMother; hero.Father = _birthFather; hero.IsFemale = (bool)Read("IsFemale");
        hero.Clan = _birthHouse;
        if (_checkNaming)
        {
            hero.Culture = _namingCulture;
            _beforeNaming?.Invoke(null, new[] { (object)hero, Read("IsOffspring"), _birthOccupation });
            var firstName = new TextObject("{=!}Edward");
            var fullName = (TextObject)AccessTools.Method(typeof(NameGenerator), "GenerateHeroFullName")
                .Invoke(Blank<NameGenerator>(), new object[] { hero, firstName, false });
            hero.SetName(fullName, firstName);
        }
        AccessTools.PropertySetter(typeof(Hero), "Occupation").Invoke(hero, new object[] { _birthOccupation });
        return false;
    }
    private static bool AllAlive(ref MBReadOnlyList<Hero> __result) { __result = _visible; return false; }
    private static readonly List<Hero> Removed = new List<Hero>();
    private static bool Remove(Hero __0) { Removed.Add(__0); _removed = __0; return false; }
    private static bool NoSettlement(Hero __instance, ref Settlement __result)
    { __result = __instance?.StayingInSettlement; return false; }
    private static CompanionLoyaltyBehavior _service;
    private static Hero _minor;
    private static double _now;
    private static bool Loyalty(ref CompanionLoyaltyBehavior __result) { __result = _service; return false; }
    private static bool Child(Hero __instance, ref bool __result) { __result = __instance == _minor; return false; }
    private static bool Day(ref double __result) { __result = _now; return false; }
    private static bool Enter(Hero __0, Settlement __1)
    { AccessTools.Field(typeof(Hero), "_stayingInSettlement").SetValue(__0, __1); return false; }
    private static bool Leave(Hero __0) => Enter(__0, null);
    private static bool EnterChild(Hero __instance, Settlement __0) => Enter(__instance, __0);
    private static bool State(Hero __instance, Hero.CharacterStates __0)
    { AccessTools.Field(typeof(Hero), "_heroState").SetValue(__instance, __0); return false; }
    private static bool Quests(ref QuestManager __result) { __result = Blank<QuestManager>(); return false; }
    private static Hero _speaker;
    private static MobileParty _party;
    private static int _limit;
    private static int _paid;
    private static bool Speaker(ref Hero __result) { __result = _speaker; return false; }
    private static bool Party(ref MobileParty __result) { __result = _party; return false; }
    private static bool Limit(ref int __result) { __result = _limit; return false; }
    private static bool Price(Hero __0, ref int __result) { __result = __0 == _speaker ? 90 : 60; return false; }
    private static bool Pay(int __2) { _paid += __2; return false; }
    private static bool Rich(ref int __result) { __result = 300; return false; }
    private static bool Town(ref bool __result) { __result = true; return false; }
    private static bool Roll(ref float __result) { __result = 0f; return false; }
    private static bool TemplateName(object __instance, ref TextObject __result)
    {
        if (__instance != _wandererTemplate) return true;
        __result = new TextObject("{=!}{FIRSTNAME} the Robber");
        return false;
    }
    private static bool OccupationChanged() { _occupationChanges++; return false; }

    internal static void Run(Action<bool, string> check)
    {
        var harmony = new Harmony("bellum.tests.companion_offspring");
        var oldCampaign = Campaign.Current;
        var current = AccessTools.PropertySetter(typeof(Campaign), "Current");
        void Patch(MethodBase method, string prefix) => harmony.Patch(method,
            prefix: new HarmonyMethod(typeof(CompanionOffspringTests), prefix));
        Hero Person(Clan house, Occupation occupation = Occupation.Lord, bool companion = false)
        {
            var hero = Blank<Hero>();
            AccessTools.Field(typeof(Hero), "_children").SetValue(hero, new MBList<Hero>());
            AccessTools.Field(typeof(Hero), "_heroState").SetValue(hero, Hero.CharacterStates.Active);
            AccessTools.PropertySetter(typeof(Hero), "Occupation").Invoke(hero, new object[] { occupation });
            var character = Blank<CharacterObject>();
            AccessTools.Field(typeof(CharacterObject), "_occupation").SetValue(character, occupation);
            AccessTools.Field(typeof(CharacterObject), "_heroObject").SetValue(character, hero);
            AccessTools.Field(typeof(Hero), "_characterObject").SetValue(hero, character);
            if (companion) hero.CompanionOf = house;
            else AccessTools.Field(typeof(Hero), "_clan").SetValue(hero, house);
            return hero;
        }
        Clan House()
        {
            var clan = Blank<Clan>();
            foreach (string name in new[] { "_heroesCache", "_companionsCache", "_aliveLordsCache", "_deadLordsCache" })
                AccessTools.Field(typeof(Clan), name).SetValue(clan, new MBList<Hero>());
            AccessTools.Field(typeof(Clan), "_leader").SetValue(clan, Person(clan));
            return clan;
        }
        Hero Birth(Hero mother, Hero father, bool female)
        {
            _newborn = Person(null);
            return HeroCreator.DeliverOffSpring(mother, father, female);
        }
        bool CleanupSelects(Hero child)
        {
            var behavior = Blank<CompanionsCampaignBehavior>();
            AccessTools.Field(typeof(CompanionsCampaignBehavior), "_aliveCompanionTemplates")
                .SetValue(behavior, new HashSet<CharacterObject>());
            AccessTools.Method(typeof(CompanionsCampaignBehavior), "OnHeroCreated")
                .Invoke(behavior, new object[] { child, true });
            _visible = new MBList<Hero> { child }; _removed = null;
            AccessTools.Method(typeof(CompanionsCampaignBehavior), "TryKillCompanion").Invoke(behavior, null);
            return _removed == child;
        }
        try
        {
            var campaign = Blank<Campaign>(); var models = Blank<GameModels>();
            AccessTools.Field(typeof(Campaign), "_gameModels").SetValue(campaign, models);
            current.Invoke(null, new object[] { campaign });
            AccessTools.PropertySetter(typeof(GameModels), "HeroCreationModel")
                .Invoke(models, new object[] { Blank<DefaultHeroCreationModel>() });
            _dispatcher = Blank<CampaignEventDispatcher>(); _player = null; _playerHouse = null;
            Patch(AccessTools.PropertyGetter(typeof(Hero), "MainHero"), nameof(MainHero));
            Patch(AccessTools.PropertyGetter(typeof(Clan), "PlayerClan"), nameof(PlayerHouse));
            Patch(AccessTools.PropertyGetter(typeof(CampaignEventDispatcher), "Instance"), nameof(Dispatcher));
            Patch(AccessTools.Method(typeof(CampaignEventDispatcher), "OnHeroChangedClan"), nameof(Skip));
            Patch(AccessTools.Method(typeof(DefaultHeroCreationModel), "GetBirthAndDeathDay"), nameof(BirthDates));
            Patch(AccessTools.Method(typeof(HeroCreator), "CreateHero"), nameof(CreateBaby));
            Patch(AccessTools.Constructor(typeof(HeroCreator).GetNestedType("HeroInitializationArgs", BindingFlags.NonPublic),
                new[] { typeof(Hero), typeof(bool) }), nameof(BirthArgs));
            Patch(AccessTools.Method(typeof(HeroCreator), "InitializeHeroFromSettings"), nameof(InitializeBaby));
            Patch(AccessTools.PropertyGetter(typeof(Hero), "AllAliveHeroes"), nameof(AllAlive));
            Patch(AccessTools.PropertyGetter(typeof(Hero), "CurrentSettlement"), nameof(NoSettlement));
            Patch(AccessTools.PropertyGetter(typeof(MBRandom), "RandomFloat"), nameof(Roll));
            Patch(AccessTools.Method(typeof(KillCharacterAction), "ApplyByRemove"), nameof(Remove));
            var house = House(); var other = House();
            var mother = Person(house, Occupation.Wanderer, true); mother.IsFemale = true;
            var father = Person(house); mother.Spouse = father;
            Hero baseline = Birth(mother, father, true);
            check(baseline.Clan == house && baseline.IsWanderer && baseline.CompanionOf == null,
                "Unmodified native birth gives a companion's daughter a clan but inherits Wanderer occupation");
            check(CleanupSelects(baseline), "Native wanderer cleanup can remove that uncorrected clan-born child");
            check(harmony.CreateClassProcessor(typeof(SeparateSpouseBirthClanPatch)).Patch().Count == 1,
                "The installed birth method accepts both household and offspring occupation hooks");
            foreach (bool female in new[] { true, false })
            {
                Hero child = Birth(mother, father, female);
                check(child.Clan == house && child.IsLord && !child.IsWanderer && child.CompanionOf == null,
                    "Companion/noble offspring are ordinary clan-born members; female=" + female);
                check(_birthOccupation == Occupation.Lord && _birthHouse == house
                    && _birthMother == mother && _birthFather == father && child.IsFemale == female,
                    "Corrected occupation and unchanged parentage reach initialization before publication; female=" + female);
                check(!CleanupSelects(child), "Corrected offspring never enter native wanderer cleanup; female=" + female);
            }
            var companionFather = Person(house, Occupation.Wanderer, true);
            var nobleMother = Person(house); nobleMother.IsFemale = true;
            foreach (Hero woman in new[] { mother, nobleMother })
                foreach (bool female in new[] { true, false })
                    check(Birth(woman, companionFather, female).IsLord,
                        "A companion father does not pass Wanderer occupation to clan-born children; mother_wanderer="
                        + woman.IsWanderer + "; female=" + female);
            check(mother.IsWanderer && mother.CompanionOf == house && companionFather.IsWanderer
                && companionFather.CompanionOf == house && father.IsLord && mother.Spouse == father,
                "Birth correction leaves adult occupations, companion membership and marriage unchanged");
            check(baseline.IsWanderer, "The birth-time correction does not silently rewrite pre-existing characters");
            var foreign = Person(other, Occupation.Wanderer, true);
            check(Birth(mother, foreign, false).Clan == house && _birthOccupation == Occupation.Lord,
                "Separate-clan offspring use the same maternal household for occupation and clan selection");
            foreach (bool playerMother in new[] { true, false })
            {
                _player = playerMother ? mother : foreign; _playerHouse = _player.Clan;
                foreach (bool female in new[] { true, false })
                    check(Birth(mother, foreign, female).Clan == house && _birthOccupation == Occupation.Lord,
                        "Player-parent births preserve maternal household selection; player_mother=" + playerMother + "; female=" + female);
            }
            _player = null; _playerHouse = null;
            foreach (Occupation occupation in new[] { Occupation.Lord, Occupation.Special, Occupation.Headman })
            {
                var parent = Person(house, occupation);
                check(Birth(parent, father, true).Occupation == occupation,
                    "Non-Wanderer inherited occupations remain native: " + occupation);
            }
            var clanlessMother = Person(null, Occupation.Wanderer);
            var clanlessFather = Person(null, Occupation.Wanderer);
            check(Birth(clanlessMother, clanlessFather, true).Clan == null && _birthOccupation == Occupation.Wanderer,
                "Clanless births retain native occupation without inventing a household");
            foreach (string property in new[] { "IsMinorFaction", "IsBanditFaction", "IsEliminated" })
            {
                var excluded = House();
                if (property == "IsEliminated") AccessTools.Field(typeof(Clan), "_isEliminated").SetValue(excluded, true);
                else AccessTools.PropertySetter(typeof(Clan), property).Invoke(excluded, new object[] { true });
                var first = Person(excluded, Occupation.Wanderer); var second = Person(excluded, Occupation.Wanderer);
                check(Birth(first, second, true).Occupation == Occupation.Wanderer,
                    "Unsupported households retain native offspring occupation: " + property);
            }
            var noHead = House(); AccessTools.Field(typeof(Clan), "_leader").SetValue(noHead, null);
            check(Birth(Person(noHead, Occupation.Wanderer), Person(noHead), true).Occupation == Occupation.Wanderer,
                "A household without a living head is not implicitly normalized");
            var native = PatchProcessor.GetOriginalInstructions(AccessTools.Method(typeof(HeroCreator), "DeliverOffSpring")).ToList();
            var getter = AccessTools.PropertyGetter(typeof(Hero), "Occupation");
            var resolver = AccessTools.Method(typeof(SeparateSpouseBirthClanPatch), "ResolveBirthOccupation");
            var modified = SeparateSpouseBirthClanPatch.Transpiler(native).ToList();
            check(native.Count(c => c.Calls(getter)) == 2 && modified.Count(c => c.Calls(resolver)) == 2
                && !modified.Any(c => c.Calls(getter)), "Both same-sex native occupation branches use the scoped birth resolver");
            bool rejected = false;
            try { SeparateSpouseBirthClanPatch.Transpiler(native.Where(c => !c.Calls(getter))).ToList(); }
            catch (InvalidOperationException) { rejected = true; }
            check(rejected, "Changed native occupation anchors fail explicitly instead of partially patching birth");

            var namingType = typeof(SeparateSpouseBirthClanPatch).Assembly.GetType("BellumCivile.Patches.ClanBornOffspringNamePatch", true);
            var initialize = AccessTools.Method(typeof(HeroCreator), "InitializeHeroFromSettings");
            check(harmony.CreateClassProcessor(namingType).Patch().Count == 1,
                "The installed native hero initializer accepts the newborn naming hook");
            var generateName = AccessTools.Method(typeof(HeroCreationModel), "GenerateFirstAndFullName");
            var beforeNaming = AccessTools.Method(namingType, "ApplyBirthOccupationBeforeNaming");
            var initializeCode = PatchProcessor.GetCurrentInstructions(initialize).ToList();
            int nameIndex = initializeCode.FindIndex(c => c.Calls(generateName));
            check(nameIndex > 0 && initializeCode[nameIndex - 1].Calls(beforeNaming)
                && initializeCode.Count(c => c.Calls(beforeNaming)) == 1,
                "The real initializer applies the scoped occupation immediately before native name generation");

            _wandererTemplate = Blank<CharacterObject>();
            _namingCulture = Blank<CultureObject>(); _namingCulture.StringId = "vlandia";
            Patch(AccessTools.PropertyGetter(typeof(CharacterObject), "Name"), nameof(TemplateName));
            Patch(AccessTools.Method(typeof(CampaignEventDispatcher), "OnHeroOccupationChanged"), nameof(OccupationChanged));
            _checkNaming = true;
            foreach (var parent in new[] { mother, companionFather })
                AccessTools.Field(typeof(CharacterObject), "_originCharacter").SetValue(parent.CharacterObject, _wandererTemplate);
            _beforeNaming = null;
            Hero oldNamedChild = Birth(mother, companionFather, false);
            check(oldNamedChild.IsLord && oldNamedChild.Name.ToString() == "Edward the Robber",
                "The previous order can leave a template epithet on a child even though he ultimately becomes a Lord");
            _beforeNaming = beforeNaming;
            foreach (bool female in new[] { true, false })
            {
                _occupationChanges = 0;
                Hero namedChild = Birth(mother, companionFather, female);
                check(namedChild.IsLord && namedChild.Name.ToString() == "Edward" && namedChild.FirstName.ToString() == "Edward"
                    && namedChild.Template == _wandererTemplate && _occupationChanges == 1 && namedChild.Clan == house
                    && namedChild.Mother == mother && namedChild.Father == companionFather,
                    "Native naming keeps the given name without altering the body template or household; female=" + female);
            }
            companionFather.SetNewOccupation(Occupation.Lord);
            check(companionFather.CharacterObject.GetDefaultOccupation() == Occupation.Wanderer
                && Birth(mother, companionFather, false).Name.ToString() == "Edward",
                "A converted parent's underlying wanderer template no longer gives its child a nickname");
            var ordinaryWanderer = Person(house, Occupation.Wanderer);
            beforeNaming.Invoke(null, new object[] { ordinaryWanderer, false, Occupation.Lord });
            beforeNaming.Invoke(null, new object[] { ordinaryWanderer, true, Occupation.Wanderer });
            check(ordinaryWanderer.IsWanderer && oldNamedChild.Name.ToString() == "Edward the Robber",
                "Non-birth creation, unchanged occupations, and characters already named are left alone");

            // Characterize the unmodified native handler before allowing unemployed households.
            // A real player clan is needed: otherwise the native null == null shortcut hides the fault.
            _playerHouse = house;
            foreach (string skill in new[] { "OneHanded", "TwoHanded", "Polearm", "Throwing", "Crossbow", "Bow" })
                Patch(AccessTools.PropertyGetter(typeof(DefaultSkills), skill), nameof(Skip));
            Patch(AccessTools.Method(typeof(Hero), nameof(Hero.GetSkillValue)), nameof(WeaponSkill));
            var travel = Blank<TeleportationCampaignBehavior>();
            var mature = AccessTools.Method(typeof(TeleportationCampaignBehavior), "OnHeroComesOfAge");
            var displaced = Person(null, Occupation.Wanderer);
            _weaponSkill = 99;
            mature.Invoke(travel, new object[] { displaced });
            check(displaced.IsNoncombatant, "Native coming of age skips a clanless noncombatant below 100 weapon skill");
            _weaponSkill = 100;
            mature.Invoke(travel, new object[] { Person(house) });
            bool missingClan = false;
            try { mature.Invoke(travel, new object[] { displaced }); }
            catch (TargetInvocationException ex) when (ex.InnerException is NullReferenceException
                && ex.InnerException.TargetSite == mature) { missingClan = true; }
            check(!displaced.IsNoncombatant && missingClan,
                "Native teleportation dereferences a missing clan for a combatant at 100");

            _service = new CompanionLoyaltyBehavior();
            _player = Person(house);
            _now = 10;
            Patch(AccessTools.PropertyGetter(typeof(CompanionLoyaltyBehavior), "Current"), nameof(Loyalty));
            Patch(AccessTools.PropertyGetter(typeof(CompanionLoyaltyBehavior), "Now"), nameof(Day));
            Patch(AccessTools.PropertyGetter(typeof(Hero), "IsChild"), nameof(Child));
            Patch(AccessTools.PropertyGetter(typeof(Hero), "OneToOneConversationHero"), nameof(Speaker));
            Patch(AccessTools.Method(typeof(Hero), "ChangeState"), nameof(State));
            Patch(AccessTools.Method(typeof(CampaignEventDispatcher), "OnCompanionRemoved"), nameof(Skip));
            Patch(AccessTools.Method(typeof(CampaignEventDispatcher), "OnNewCompanionAdded"), nameof(Skip));
            Patch(AccessTools.Method(typeof(EnterSettlementAction), "ApplyForCharacterOnly"), nameof(Enter));
            Patch(AccessTools.Method(typeof(LeaveSettlementAction), "ApplyForCharacterOnly"), nameof(Leave));
            Patch(AccessTools.PropertySetter(typeof(Hero), "StayingInSettlement"), nameof(EnterChild));
            Patch(AccessTools.PropertyGetter(typeof(Campaign), "QuestManager"), nameof(Quests));
            Patch(AccessTools.Method(typeof(QuestManager), "IsQuestGiver"), nameof(Skip));
            foreach (var hook in new[] { typeof(HouseholdPartyCommand), typeof(HouseholdBirthTown),
                typeof(HouseholdTavernCleanup), typeof(HouseholdTownSwap), typeof(HouseholdSharedTemplate) })
                harmony.CreateClassProcessor(hook).Patch();

            var town = Blank<Settlement>();
            var next = Blank<Settlement>();
            var lead = Person(house, Occupation.Wanderer, true);
            var mate = Person(house, Occupation.Lord);
            lead.Spouse = mate;
            var dependent = _minor = Person(house);
            dependent.Mother = mate;
            dependent.ChangeState(Hero.CharacterStates.NotSpawned);
            var family = new List<Hero> { lead, mate, dependent };
            AccessTools.Method(typeof(CompanionLoyaltyBehavior), "ReleaseHousehold")
                .Invoke(_service, new object[] { family, town, Parting.Dismissed });
            var home = _service.Wandering(lead);
            check(home.Together && home.Adults.SequenceEqual(family.Take(2)) && dependent.IsSpecial
                && dependent.HeroState == Hero.CharacterStates.NotSpawned && family.All(x => x.Clan == null)
                && lead.Spouse == mate && mate.Children.Contains(dependent),
                "Both kinds of adult leave as wanderers, preserving a dependent's age state and family links");
            check(BellumIntegration.GetRetainerHousehold(mate).SequenceEqual(new[] { mate, lead, dependent })
                && BellumIntegration.IsPlayerRehireBlocked(lead) && BellumIntegration.IsPlayerRehireBlocked(mate)
                && !BellumIntegration.IsPlayerRehireBlocked(dependent), "The unemployed household is visible from either parent");
            check(_service.CanLead(lead) && !_service.CanLead(mate) && !_service.CanLead(dependent),
                "Only the lead wanderer enters town swap selection");
            AccessTools.Method(typeof(HouseholdTownSwap), "Enter").Invoke(null, new object[] { lead, next });
            check(home.Town == next && family.All(h => h.CurrentSettlement == next), "Spouse and child move to the same town");
            check(!CleanupSelects(lead) && !CleanupSelects(mate), "Native cleanup respects family protection");
            _now = 40;
            check(!BellumIntegration.IsPlayerRehireBlocked(mate), "Rehire opens at thirty days, not when cleanup opens");
            _minor = null;
            mature.Invoke(travel, new object[] { dependent });
            AccessTools.Method(typeof(HeroSpawnCampaignBehavior), "OnHeroComesOfAge")
                .Invoke(Blank<HeroSpawnCampaignBehavior>(), new object[] { dependent });
            check(!dependent.IsActive && !_service.IsFreeDependent(displaced) && !dependent.IsNoncombatant,
                "The tracked combatant avoids both native relocations without preempting education");
            AccessTools.Method(typeof(HouseholdAdulthood), "Postfix").Invoke(null, new object[] { dependent });
            check(dependent.IsActive && dependent.IsWanderer && dependent.CurrentSettlement == next
                && _service.Wandering(dependent).Head == dependent && home.Dependents.Count == 0,
                "A grown child can seek work independently in the family's current town");
            _now = 94;
            Removed.Clear();
            check(!CleanupSelects(mate) && Removed.Count == 0, "Secondary adult cannot trigger cleanup");
            check(CleanupSelects(lead) && Removed.SequenceEqual(new[] { mate, lead })
                && _service.Wandering(mate) == null && _service.Wandering(dependent) != null,
                "Native cleanup retires the household once, without a now independent child");
            check(CleanupSelects(displaced), "Unrelated vanilla wanderer cleanup still runs");
            var nativePool = Blank<CompanionsCampaignBehavior>();
            var templates = new HashSet<CharacterObject> { _wandererTemplate };
            AccessTools.Field(typeof(CompanionsCampaignBehavior), "_aliveCompanionTemplates").SetValue(nativePool, templates);
            var forget = AccessTools.Method(typeof(CompanionsCampaignBehavior), "RemoveFromAliveCompanions");
            foreach (var h in new[] { mate, dependent })
                AccessTools.Field(typeof(CharacterObject), "_originCharacter").SetValue(h.CharacterObject, _wandererTemplate);
            forget.Invoke(nativePool, new object[] { mate });
            check(templates.Contains(_wandererTemplate), "A grown child still occupies the shared template after a parent leaves the pool");
            dependent.ChangeState(Hero.CharacterStates.Dead);
            forget.Invoke(nativePool, new object[] { mate });
            check(!templates.Contains(_wandererTemplate), "The last departing wanderer frees the template");

            var hiring = typeof(CompanionLoyaltyBehavior);
            Patch(AccessTools.PropertyGetter(typeof(MobileParty), "MainParty"), nameof(Party));
            Patch(AccessTools.PropertyGetter(typeof(Clan), "CompanionLimit"), nameof(Limit));
            Patch(AccessTools.PropertyGetter(typeof(PartyBase), "PartySizeLimit"), nameof(Limit));
            Patch(AccessTools.PropertyGetter(typeof(Hero), "Gold"), nameof(Rich));
            Patch(AccessTools.PropertyGetter(typeof(Settlement), "IsTown"), nameof(Town));
            Patch(AccessTools.Method(hiring, "HiringPrice"), nameof(Price));
            Patch(AccessTools.Method(typeof(GiveGoldAction), "ApplyBetweenCharacters"), nameof(Pay));
            Patch(AccessTools.Method(typeof(AddHeroToPartyAction), "Apply"), nameof(Skip));
            _party = Blank<MobileParty>();
            AccessTools.Field(typeof(MobileParty), "_currentSettlement").SetValue(_party, town);
            AccessTools.PropertySetter(typeof(MobileParty), "Party").Invoke(_party, new object[] { Blank<PartyBase>() });
            AccessTools.PropertySetter(typeof(PartyBase), "MemberRoster").Invoke(_party.Party, new object[] { Blank<TroopRoster>() });
            _playerHouse = House();
            lead = Person(_playerHouse, Occupation.Wanderer, true);
            mate = _speaker = Person(_playerHouse, Occupation.Wanderer, true);
            mate.IsFemale = true;
            lead.Spouse = mate;
            dependent = _minor = Person(_playerHouse);
            dependent.Mother = mate;
            dependent.ChangeState(Hero.CharacterStates.NotSpawned);
            family = new List<Hero> { lead, mate, dependent };
            AccessTools.Method(hiring, "ReleaseHousehold").Invoke(_service, new object[] { family, town, Parting.Peaceful });
            check(DynamicRelationBehavior.KeepExistingRelation(_player, lead) && _playerHouse.Companions.Count == 0,
                "Between employers, existing personal relation history survives a save");
            _now += 30;
            _paid = 0;
            _limit = 2;
            AccessTools.Method(hiring, "Quote").Invoke(_service, null);
            _limit = 1;
            AccessTools.Method(hiring, "Hire").Invoke(_service, null);
            check(_paid == 0 && family.All(h => h.Clan == null), "A lost slot invalidates the whole offer without payment");
            _limit = 2;
            AccessTools.Method(hiring, "Quote").Invoke(_service, null);
            AccessTools.Method(hiring, "Hire").Invoke(_service, null);
            check(_paid == 150 && _playerHouse.Companions.Count == 2 && dependent.CompanionOf == null && dependent.IsLord
                && family.All(h => h.Clan == _playerHouse && _service.Wandering(h) == null),
                "Hiring from the second spouse pays both fees and restores the minor without a companion slot");
            _service.ShelterDependents(_playerHouse);
            check(dependent.Clan == null && dependent.IsSpecial && !_playerHouse.Heroes.Contains(dependent)
                && _playerHouse.Companions.Count == 2, "Before clan destruction only dependent children are sheltered");
            lead.CompanionOf = null;
            mate.CompanionOf = null;
            Enter(lead, next);
            Enter(mate, next);
            AccessTools.Method(hiring, "ReviewHouseholds").Invoke(_service, null);
            check(dependent.CurrentSettlement == next && _service.Wandering(lead).Together,
                "Children follow parents who reach their town later");
            lead.CompanionOf = other;
            _service.RejoinEmployer(lead);
            check(dependent.Clan == null && !_service.CanLead(mate)
                && !(bool)AccessTools.Method(hiring, "CanOfferWork").Invoke(_service, null),
                "An external hire in progress cannot take the child early or allow a separate hire of the spouse");
            mate.CompanionOf = other;
            _service.RejoinEmployer(mate);
            _service.RejoinEmployer(lead);
            check(dependent.Clan == other && dependent.IsLord && dependent.CompanionOf == null
                && _service.Wandering(dependent) == null && other.Heroes.Count(h => h == dependent) == 1,
                "The last adult's notification reunites the household once, even if repeated");
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id); current.Invoke(null, new object[] { oldCampaign });
            _player = _newborn = _removed = null; _playerHouse = _birthHouse = null; _visible = null;
            _service = null; _minor = null; _party = null; _speaker = null; Removed.Clear();
            _checkNaming = false; _beforeNaming = null; _wandererTemplate = null; _namingCulture = null;
        }
    }
}
