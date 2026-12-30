using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using BellumCivile;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.Library;
using TaleWorlds.Localization;

internal static partial class RetainerMarriageTests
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

    private static readonly Dictionary<Hero, float> Ages = new Dictionary<Hero, float>();
    private static Hero _engaged, _barred, _main, _legalHead;
    private static bool _marriageEnabled;
    private static Clan _player, _changedFrom;
    private static int _events, _clanEvents;
    private static Hero _conversationHero, _changedOccupation;
    private static RemoveCompanionAction.RemoveCompanionDetail? _removedAs;
    private static CampaignEventDispatcher _dispatcher;
    private static IReadOnlyCollection<FeudalTitleRecord> _held;
    private static T Blank<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));
    private static Type Type(string name) => typeof(BellumMarriageModel).Assembly.GetType("BellumCivile." + name, true);
    private static bool Age(Hero __instance, ref float __result) { __result = Ages[__instance]; return false; }
    private static bool Child(Hero __instance, ref bool __result) { __result = Ages[__instance] < 18; return false; }
    private static bool Engaged(Hero hero, ref bool __result) { __result = hero == _engaged; return false; }
    private static bool CanMarry(Hero hero, ref bool result) { _events++; if (hero == _barred) result = false; return false; }
    private static bool Changed(Hero hero, Clan oldClan) { _changedFrom = oldClan; _clanEvents++; return false; }
    private static bool OccupationChanged(Hero hero, Occupation oldOccupation)
    { if (oldOccupation == Occupation.Wanderer) _changedOccupation = hero; return false; }
    private static bool CompanionRemoved(RemoveCompanionAction.RemoveCompanionDetail __1)
    { _removedAs = __1; return false; }
    private static bool ConversationHero(ref Hero __result) { __result = _conversationHero; return false; }
    private static bool ConversationCharacter(ref CharacterObject __result) { __result = _conversationHero?.CharacterObject; return false; }
    private static bool Dispatcher(ref CampaignEventDispatcher __result) { __result = _dispatcher; return false; }
    private static bool Main(ref Hero __result) { __result = _main; return false; }
    private static bool Player(ref Clan __result) { __result = _player; return false; }
    private static bool No(ref bool __result) { __result = false; return false; }
    private static bool MarriageEnabled(ref bool __result) { __result = _marriageEnabled; return false; }
    private static bool Zero(ref int __result) { __result = 0; return false; }
    private static bool Day(ref float __result) { __result = 100; return false; }
    private static bool Ambition(ref float __result) { __result = 1; return false; }
    private static bool NoCourt(ref Hero __result) { __result = null; return false; }
    private static bool Held(ref IReadOnlyCollection<FeudalTitleRecord> __result) { __result = _held; return false; }
    private static bool LegalHead(ref Hero __result) { if (_legalHead == null) return true; __result = _legalHead; return false; }
    private static bool Skip() => false;
    private static bool Name(Hero __instance, ref TextObject __result) { __result = new TextObject("{=!}" + __instance.StringId); return false; }

    internal static void Run(Action<bool, string> check)
    {
        var h = new Harmony("bellum.tests.retainer_marriage");
        var oldCampaign = Campaign.Current;
        var household = Type("HouseholdMembership");
        var policy = Type("MarriageParticipantPolicy");
        void Invalidate() => AccessTools.Method(household, "Invalidate").Invoke(null, new object[] { null });
        void Patch(MethodBase method, string prefix) => h.Patch(method, prefix: new HarmonyMethod(typeof(RetainerMarriageTests), prefix));
        Clan House(string id)
        {
            var c = Blank<Clan>(); c.StringId = id;
            foreach (string field in new[] { "_heroesCache", "_companionsCache", "_aliveLordsCache", "_deadLordsCache" })
                AccessTools.Field(typeof(Clan), field).SetValue(c, new MBList<Hero>());
            return c;
        }
        Hero Person(Clan c, string id, bool female = false, bool companion = false)
        {
            var hero = Blank<Hero>(); hero.StringId = id; hero.IsFemale = female; Ages[hero] = 30;
            AccessTools.Field(typeof(Hero), "_children").SetValue(hero, new MBList<Hero>());
            AccessTools.Field(typeof(Hero), "_exSpouses").SetValue(hero, new MBList<Hero>());
            AccessTools.Field(typeof(Hero), "_heroState").SetValue(hero, Hero.CharacterStates.Active);
            AccessTools.PropertySetter(typeof(Hero), "Occupation").Invoke(hero,
                new object[] { companion ? Occupation.Wanderer : Occupation.Lord });
            var character = Blank<CharacterObject>();
            AccessTools.Field(typeof(CharacterObject), "_heroObject").SetValue(character, hero);
            AccessTools.Field(typeof(Hero), "_characterObject").SetValue(hero, character);
            if (companion) hero.CompanionOf = c; else hero.Clan = c;
            return hero;
        }
        bool Birthright(Hero hero, Clan c) => (bool)AccessTools.Method(typeof(FeudalTitleBehavior), "IsCloseBloodClaimantOfClan")
            .Invoke(null, new object[] { hero, c });
        float Cost(Hero member, Hero spouse) => (float)AccessTools.Method(policy, "RetainerCost")
            .Invoke(null, new object[] { member, spouse });
        try
        {
            var campaign = Blank<Campaign>(); var models = Blank<GameModels>();
            var model = new BellumMarriageModel();
            AccessTools.PropertySetter(typeof(GameModels), "MarriageModel").Invoke(models, new object[] { model });
            AccessTools.Field(typeof(Campaign), "_gameModels").SetValue(campaign, models);
            campaign.AddCampaignBehaviorManager(new Manager());
            AccessTools.PropertySetter(typeof(Campaign), "Current").Invoke(null, new object[] { campaign });
            _dispatcher = Blank<CampaignEventDispatcher>(); _legalHead = _barred = _engaged = null;
            _marriageEnabled = true;
            Patch(AccessTools.PropertyGetter(Type("BellumCivileOptions"), "EnableBellumStrategicMarriageLogic"), nameof(MarriageEnabled));
            Patch(AccessTools.PropertyGetter(typeof(CampaignEventDispatcher), "Instance"), nameof(Dispatcher));
            Patch(AccessTools.Method(typeof(CampaignEventDispatcher), "OnHeroChangedClan"), nameof(Changed));
            Patch(AccessTools.Method(typeof(CampaignEventDispatcher), "CanHeroMarry"), nameof(CanMarry));
            Patch(AccessTools.PropertyGetter(typeof(Hero), "MainHero"), nameof(Main));
            // Patch before the first dialogue call can inline the getter, but let dialogue-specific speakers take priority.
            h.Patch(AccessTools.PropertyGetter(typeof(Hero), "OneToOneConversationHero"),
                prefix: new HarmonyMethod(typeof(RetainerMarriageTests), nameof(ConversationHero)) { priority = Priority.Last });
            Patch(AccessTools.PropertyGetter(typeof(Clan), "PlayerClan"), nameof(Player));
            Patch(AccessTools.Method(typeof(FactionManager), "IsAtWarAgainstFaction"), nameof(CourtshipWar));
            Patch(AccessTools.PropertyGetter(typeof(Hero), "Age"), nameof(Age));
            Patch(AccessTools.PropertyGetter(typeof(Hero), "Name"), nameof(Name));
            Patch(AccessTools.PropertyGetter(typeof(Hero), "IsChild"), nameof(Child));
            Patch(AccessTools.Method(typeof(Romance), "GetCourtedHeroInOtherClan"), nameof(NoCourt));
            Patch(AccessTools.Method(typeof(Hero), "UpdateHomeSettlement"), nameof(Skip));
            Patch(AccessTools.Method(typeof(BellumCivileLogger), "Log"), nameof(Skip));
            Patch(AccessTools.PropertyGetter(typeof(FeudalTitleBehavior), "CurrentDay"), nameof(Day));
            Patch(AccessTools.Method(typeof(FeudalTitleBehavior), "GetTitlesHeldByClan"), nameof(Held));
            Patch(AccessTools.Method(Type("MarriageHouseholdPolicy"), "LegalHead"), nameof(LegalHead));
            _player = House("retainer_player"); var other = House("retainer_other");
            _main = Person(_player, "player_head"); var head = Person(other, "other_head");
            AccessTools.Field(typeof(Clan), "_leader").SetValue(_player, _main);
            AccessTools.Field(typeof(Clan), "_leader").SetValue(other, head);
            var son = Person(_player, "son"); son.Father = _main;
            var daughter = Person(other, "daughter", true); daughter.Father = head;
            var companion = Person(_player, "companion", companion: true);
            var existingChild = Person(_player, "companion_child"); existingChild.Father = companion;
            var retainer = Person(other, "retainer", true);
            var retainerChild = Person(other, "retainer_child", true); retainerChild.Mother = retainer;
            var widow = Person(other, "widow", true); head.Spouse = widow;
            Invalidate();
            check(Cost(son, daughter) == 0 && Cost(son, retainer) == 25
                && Cost(companion, daughter) == 0 && Cost(companion, retainer) == 0,
                "Only the family side of a mixed match has status reluctance; retainer pairs have no blanket penalty");
            check(Cost(son, widow) == 0, "Married-in family receives the same priority as blood relatives");
            var helper = Type("Behaviors.BellumMarriageStrategyHelper");
            object health = AccessTools.Method(helper, "AssessHouseHealth").Invoke(null, new object[] { other });
            check((int)AccessTools.Field(health.GetType(), "Adults").GetValue(health) == 3,
                "Unrelated retainers do not conceal a ruling family's actual demographic health");
            check(model.IsSuitableForMarriage(companion) && companion.CanMarry(),
                "An enrolled player companion is eligible without becoming a noble");
            check(companion.IsWanderer && !companion.IsLord && companion.CompanionOf == _player,
                "Eligibility preserves native occupation and companion membership");
            check(model.IsCoupleSuitableForMarriage(companion, retainer) && model.IsCoupleSuitableForMarriage(retainer, companion)
                && !model.IsCoupleSuitableForMarriage(companion, daughter) && !model.IsCoupleSuitableForMarriage(daughter, companion),
                "Companion marriages require a retainer partner in either proposal orientation");
            var proposal = new SpecificMarriageProposalBehavior();
            _marriageEnabled = false;
            try
            {
                check(model.IsSuitableForMarriage(companion) == new DefaultMarriageModel().IsSuitableForMarriage(companion),
                    "Disabled strategic marriage uses native suitability for a new companion match");
                check(!(bool)AccessTools.Method(typeof(SpecificMarriageProposalBehavior), "CanOpenSpecificMarriageProposal")
                    .Invoke(proposal, null), "Disabled strategic marriage hides Bellum's proposal dialogue");
            }
            finally { _marriageEnabled = true; }
            var playerCandidates = (List<Hero>)AccessTools.Method(typeof(SpecificMarriageProposalBehavior), "GetPlayerCandidates")
                .Invoke(proposal, new object[] { other });
            check(playerCandidates.Contains(companion) && playerCandidates.Contains(son),
                "The shared candidate pool includes both player companions and family");
            var otherCandidates = (List<Hero>)AccessTools.Method(typeof(SpecificMarriageProposalBehavior), "GetOtherCandidates")
                .Invoke(proposal, new object[] { companion, other });
            check(otherCandidates.Contains(retainer) && otherCandidates.Contains(daughter),
                "Both groups stay visible; an attempted retainer-to-noble proposal leads to a spoken refusal");
            List<Hero> Players() => (List<Hero>)AccessTools.Method(typeof(SpecificMarriageProposalBehavior), "GetPlayerCandidates")
                .Invoke(proposal, new object[] { other });
            List<Hero> Others(Hero hero) => (List<Hero>)AccessTools.Method(typeof(SpecificMarriageProposalBehavior), "GetOtherCandidates")
                .Invoke(proposal, new object[] { hero, other });
            string Reason(Hero hero)
            {
                object[] args = { hero, other, null };
                bool enabled = (bool)AccessTools.Method(typeof(SpecificMarriageProposalBehavior), "CanSelectPlayerCandidate").Invoke(null, args);
                check(!enabled && args[2] is TextObject, "A disabled candidate has an explanatory tooltip: " + hero.StringId);
                return ((TextObject)args[2]).GetID();
            }
            string PairReason(Hero hero, Hero partner)
            {
                object[] args = { hero, partner, other, null };
                bool enabled = (bool)AccessTools.Method(typeof(SpecificMarriageProposalBehavior), "CanSelectPair").Invoke(null, args);
                return enabled ? null : ((TextObject)args[3]).GetID();
            }
            var femaleCompanion = Person(_player, "female_companion", true, true);
            Invalidate();
            object[] browseArgs = { femaleCompanion, other, null };
            check(Players().Contains(femaleCompanion)
                && (bool)AccessTools.Method(typeof(SpecificMarriageProposalBehavior), "CanSelectPlayerCandidate").Invoke(null, browseArgs)
                && browseArgs[2] == null, "An eligible companion can browse the other household without a compatible spouse");
            var otherMale = Person(other, "other_male"); Invalidate();
            check(PairReason(femaleCompanion, otherMale) == null && Others(femaleCompanion).First() == otherMale,
                "A female companion becomes selectable when a valid groom exists, ahead of unavailable nobles");
            Ages[companion] = 12;
            check(Players().Contains(companion) && Reason(companion) == "BC_Marriage_CandidateMinor"
                && Players().IndexOf(femaleCompanion) < Players().IndexOf(companion),
                "A minor stays visible but disabled after an available companion");
            Ages[companion] = 30;
            AccessTools.Field(typeof(Hero), "_heroState").SetValue(companion, Hero.CharacterStates.Prisoner);
            check(Reason(companion) == "BC_Marriage_CandidatePrisoner", "Captivity gets a specific player-candidate explanation");
            AccessTools.Field(typeof(Hero), "_heroState").SetValue(companion, Hero.CharacterStates.Active);
            AccessTools.Field(typeof(Hero), "_heroState").SetValue(retainer, Hero.CharacterStates.Prisoner);
            check(Others(companion).Contains(retainer) && PairReason(companion, retainer) == "BC_Marriage_CandidatePrisoner",
                "An imprisoned retainer keeps their availability hint");
            AccessTools.Field(typeof(Hero), "_heroState").SetValue(retainer, Hero.CharacterStates.Active);
            check(PairReason(companion, daughter) == null, "A retainer-to-noble attempt can reach a spoken refusal");
            check(PairReason(son, retainer) == null && !model.IsCoupleSuitableForMarriage(son, retainer),
                "Only direct dialogue can preview bringing a retainer into a noble family");
            companion.Spouse = femaleCompanion;
            check(Players().Contains(companion) && Reason(companion) == "BC_Marriage_CandidateMarried",
                "Already married household members remain visible with an explicit reason");
            companion.Spouse = null;
            _barred = retainer;
            check(PairReason(companion, retainer) == "BC_Marriage_CandidateUnavailable",
                "Another mod's individual marriage veto remains disabled without inventing a reason for it");
            _barred = null;
            check(PairReason(companion, otherMale) == "BC_Marriage_CandidateSameSex",
                "The opposite household explains an incompatible bride/groom selection");
            var deadMember = Person(_player, "dead_companion", companion: true);
            AccessTools.Field(typeof(Hero), "_heroState").SetValue(deadMember, Hero.CharacterStates.Dead);
            Invalidate();
            check(!Players().Contains(deadMember), "Dead members are not offered as disabled marriage candidates");
            MarriageProposalDialogueTests.Run(check, proposal, companion, retainer, head, daughter);
            AccessTools.Field(typeof(Clan), "_kingdom").SetValue(_player, Blank<Kingdom>());
            object rejection = AccessTools.Method(helper, "GetOfferParticipantRejectionReason")
                .Invoke(null, new object[] { companion, true, false });
            AccessTools.Field(typeof(Clan), "_kingdom").SetValue(_player, null);
            check(Convert.ToInt32(rejection) == 0, "The automatic player-offer participant filter accepts an eligible companion");
            int before = _events; _barred = companion;
            check(!model.IsCoupleSuitableForMarriage(companion, retainer) && _events > before,
                "Companion marriage still honors another mod's CanHeroMarry veto");
            _barred = null;
            var offers = Blank<MarriageOfferCampaignBehavior>(); campaign.CampaignBehaviorManager.AddBehavior(offers);
            Patch(AccessTools.Method(typeof(MarriageOfferCampaignBehavior), "IsHeroEngaged"), nameof(Engaged));
            _engaged = companion;
            check(!model.IsSuitableForMarriage(companion), "An existing engagement still blocks companion proposals");
            check(Reason(companion) == "BC_Marriage_CandidateEngaged", "An engagement has its own candidate tooltip");
            _engaged = null;
            Ages[companion] = 12;
            check(!model.IsSuitableForMarriage(companion), "Companion eligibility does not bypass adulthood");
            Ages[companion] = 30;
            retainer.Father = companion;
            check(!model.IsCoupleSuitableForMarriage(companion, retainer), "Native blood-kinship rejection remains active");
            retainer.Father = null;
            var unattached = Person(null, "unattached", companion: true);
            check(!model.IsSuitableForMarriage(unattached), "Unrecruited wanderers are not enabled as house candidates");
            check(Birthright(daughter, other) && !Birthright(retainerChild, other) && !Birthright(widow, other),
                "Royal children carry birthrights; retainer children and married-in spouses do not gain the employer's claims");
            AccessTools.Field(typeof(Clan), "_leader").SetValue(other, retainer);
            _legalHead = daughter;
            check(!Birthright(retainerChild, other) && Birthright(daughter, other),
                "A regent's children do not acquire the legal ward's dynastic birthrights");
            _legalHead = null;
            AccessTools.Field(typeof(Clan), "_leader").SetValue(other, head);
            var titles = new FeudalTitleBehavior();
            var land = new FeudalTitleRecord("retainer_royal_title", "Royal title", FeudalTitleType.Kingdom,
                other.StringId, other.StringId, "", "", "realm", 0, 0);
            _held = new[] { land };
            titles.RegisterMarriageFounderBirthrightClaims(other, _player, retainerChild, "marriage_birthright");
            check(!titles.GetActiveClaims().Any(), "The real wedding birthright hook creates no employer-house claims for a retainer");
            titles.RegisterMarriageFounderBirthrightClaims(other, _player, daughter, "marriage_birthright");
            check(titles.GetAllClaims().Single().CarrierHeroId == daughter.StringId && !titles.HasActiveClaim(_player, land),
                "The wedding hook records a royal child's birthright before the household transfer, without granting it early");
            var ancestral = new FeudalTitleRecord("retainer_ancestral", "Ancestral title", FeudalTitleType.Barony,
                "third_house", "third_house", "", "", "realm", 0, 0);
            var personal = titles.RegisterClaim(other, ancestral, FeudalClaimStrength.Strong, "inherited_blood_claim",
                retainerChild, other, carrierHero: retainerChild);
            titles.RegisterMarriageFounderBirthrightClaims(other, _player, retainerChild, "marriage_birthright");
            check(personal.IsActive && personal.CarrierHeroId == retainerChild.StringId
                && personal.Strength == FeudalClaimStrength.Strong,
                "Blocking employer birthrights does not erase genuine personal ancestral claims");
            Patch(AccessTools.Method(helper, "CalculateTitleAmbitionMultiplier"), nameof(Ambition));
            var cacheType = helper.GetNestedType("MarriageTitleClaimCache", BindingFlags.NonPublic);
            var cache = AccessTools.Method(cacheType, "Build").Invoke(null, new object[] { null, 100 });
            var indexed = (Dictionary<string, FeudalTitleRecord>)AccessTools.Property(cacheType, "TitlesById").GetValue(cache);
            indexed[land.TitleId] = land; indexed[ancestral.TitleId] = ancestral;
            ((Dictionary<string, List<FeudalTitleRecord>>)AccessTools.Field(cacheType, "_heldTitlesByClan").GetValue(cache))
                [other.StringId] = new List<FeudalTitleRecord> { land };
            var reasons = new List<string>();
            float Forecast(Hero carrier) => (float)AccessTools.Method(helper, "CalculateDirectionalTitleClaimMarriageValue")
                .Invoke(null, new object[] { _player, _main, other, carrier, cache, reasons, 1f, true });
            check(Forecast(retainerChild) == 0 && Forecast(daughter) > 0,
                "The real claim forecast and real wedding hook agree on retainer versus royal birthrights");
            ((Dictionary<string, List<FeudalClaimRecord>>)AccessTools.Property(cacheType, "ClaimsByClan").GetValue(cache))
                [other.StringId] = new List<FeudalClaimRecord> { personal };
            reasons.Clear();
            check(Forecast(retainerChild) > 0 && reasons.Any(r => r.Contains("conditional inherited claim")),
                "A retainer's genuine personal ancestral claim retains its normal discounted descendant forecast");
            var realm = Blank<Kingdom>(); AccessTools.Field(typeof(Kingdom), "_rulingClan").SetValue(realm, other);
            bool Royal(Hero hero) => (bool)AccessTools.Method(Type("TreatyRoyalMarriageService"), "IsEligibleRoyalRelative")
                .Invoke(null, new object[] { hero, realm, new HashSet<Hero>() });
            check(Royal(daughter) && !Royal(retainerChild), "A treaty royal marriage requires actual royal blood, not employment");
            Patch(AccessTools.Method(typeof(DefaultMarriageModel), "GetEffectiveRelationIncrease"), nameof(Zero));
            Patch(AccessTools.Method(typeof(ChangeRelationAction), "ApplyRelationChangeBetweenHeroes"), nameof(Skip));
            Patch(AccessTools.Method(typeof(CampaignEventDispatcher), "OnBeforeHeroesMarried"), nameof(Skip));
            Patch(AccessTools.Method(typeof(Romance), "EndAllCourtships"), nameof(Skip));
            Patch(AccessTools.Method(typeof(ChangeRomanticStateAction), "Apply"), nameof(Skip));
            Patch(AccessTools.Method(typeof(CampaignEventDispatcher), "OnHeroOccupationChanged"), nameof(OccupationChanged));
            Patch(AccessTools.Method(typeof(CampaignEventDispatcher), "OnCompanionRemoved"), nameof(CompanionRemoved));
            Patch(AccessTools.Method(typeof(CampaignEventDispatcher), "OnNewCompanionAdded"), nameof(Joined));
            Patch(AccessTools.PropertyGetter(typeof(Clan), "CompanionLimit"), nameof(Limit));
            _limit = 50;
            _companionEvents = 0;
            Patch(AccessTools.PropertyGetter(typeof(CharacterObject), "OneToOneConversationCharacter"), nameof(ConversationCharacter));
            check(h.CreateClassProcessor(Type("Patches.CompanionMarriageTransferPatch")).Patch().Count == 1
                && h.CreateClassProcessor(Type("Patches.CompanionWeddingClanChangedPatch")).Patch().Count == 1,
                "Installed game binds the wedding-only clan transfer and source event correction");
            var hire = AccessTools.Method(typeof(TaleWorlds.CampaignSystem.CampaignBehaviors.LordConversationsCampaignBehavior),
                "conversation_hero_hire_on_condition");
            bool CanHire(Hero hero)
            {
                _conversationHero = hero;
                return (bool)hire.Invoke(Blank<TaleWorlds.CampaignSystem.CampaignBehaviors.LordConversationsCampaignBehavior>(), null);
            }
            check(CanHire(Person(null, "ordinary_wanderer", companion: true)), "The original hiring dialogue still accepts an ordinary wanderer");
            var scope = Type("NpcMarriageClanContext");
            _clanEvents = 0; _changedOccupation = null; _removedAs = null;
            var personalName = new TextObject("{=!}Edward the Robber");
            companion.SetName(personalName, new TextObject("{=!}Edward"));
            using ((IDisposable)Activator.CreateInstance(scope, BindingFlags.Instance | BindingFlags.NonPublic,
                null, new object[] { companion, retainer, other }, null)) MarriageAction.Apply(companion, retainer, false);
            check(companion.Spouse == retainer && retainer.Spouse == companion && companion.Clan == other
                && companion.CompanionOf == null && _changedFrom == _player && _clanEvents == 1,
                "A real native wedding moves a departing companion and reports the correct previous house once");
            check(!_player.Heroes.Contains(companion) && !_player.Companions.Contains(companion)
                && other.Heroes.Count(x => x == companion) == 1 && !other.Companions.Contains(companion)
                && other.AliveLords.Count(x => x == companion) == 1 && companion.IsLord && !companion.IsWanderer,
                "An outgoing companion becomes a regular member on exactly one destination roster");
            check(_changedOccupation == companion && _removedAs == RemoveCompanionAction.RemoveCompanionDetail.ByTurningToLord
                && ReferenceEquals(AccessTools.Field(typeof(Hero), "_name").GetValue(companion), personalName) && !CanHire(companion),
                "Marriage uses native non-dismissal departure, preserves the adult name, and removes the native hiring option");
            check(existingChild.Clan == _player, "A companion's existing children do not follow their parent's wedding transfer");
            Invalidate();
            check(!(bool)AccessTools.Method(household, "IsFamily").Invoke(null, new object[] { companion })
                && (bool)AccessTools.Method(household, "IsRetainer").Invoke(null, new object[] { companion }),
                "A companion marrying a retainer remains a retainer in the new household");
            var dualRoster = Person(_player, "companion_with_existing_lord_membership", companion: true);
            dualRoster.Clan = other;
            dualRoster.SetNewOccupation(Occupation.Lord);
            _changedOccupation = null;
            _clanEvents = 0;
            AccessTools.Method(Type("Patches.CompanionMarriageTransferPatch"), "SetWeddingClan")
                .Invoke(null, new object[] { dualRoster, other });
            check(dualRoster.Clan == other && dualRoster.CompanionOf == null && dualRoster.IsLord
                && other.Heroes.Count(x => x == dualRoster) == 1 && _changedFrom == _player && _clanEvents == 1
                && _changedOccupation == null,
                "A companion already marked as Lord still detaches and reuses a pre-existing destination roster entry");
            var staying = Person(_player, "staying_companion", companion: true);
            var incoming = Person(other, "incoming_companion", true, true);
            using ((IDisposable)Activator.CreateInstance(scope, BindingFlags.Instance | BindingFlags.NonPublic,
                null, new object[] { staying, incoming, _player }, null)) MarriageAction.Apply(staying, incoming, false);
            check(staying.Spouse == incoming && staying.CompanionOf == _player && incoming.CompanionOf == _player
                && staying.IsWanderer && incoming.IsWanderer
                && !other.Companions.Contains(incoming) && _player.Companions.Count(x => x == incoming) == 1
                && _companionEvents == 1,
                "Companion-to-companion marriage supports an incoming spouse while the player companion stays home");
            var elevated = Person(other, "elevated_retainer", true, true);
            _limit = _player.Companions.Count;
            Invalidate();
            var direct = new PlayerMarriageAgreement { Player = son, Other = elevated, PlayerHouse = _player,
                OtherHouse = other, Destination = _player, Negotiated = true };
            AccessTools.Property(typeof(PlayerMarriageAgreement), "RetainerElevationNegotiated").SetValue(direct, true);
            check(direct.Validate(out _), "A full companion roster does not block a match into the family");
            check(!model.IsCoupleSuitableForMarriage(son, elevated), "Automatic marriage remains prohibited for this same mixed-rank pair");
            using ((IDisposable)Activator.CreateInstance(Type("PlayerMarriageValidationScope"),
                BindingFlags.Instance | BindingFlags.NonPublic, null, new object[] { direct }, null))
            using ((IDisposable)Activator.CreateInstance(scope, BindingFlags.Instance | BindingFlags.NonPublic,
                null, new object[] { son, elevated, _player }, null))
            {
                check(model.IsCoupleSuitableForMarriage(son, elevated), "A direct agreement permits precisely the incoming retainer match");
                MarriageAction.Apply(son, elevated, false);
            }
            check(elevated.Clan == _player && son.Spouse == elevated && elevated.CompanionOf == null
                && elevated.IsLord && _player.AliveLords.Contains(elevated) && !other.Companions.Contains(elevated)
                && _player.Companions.Count == _limit && _companionEvents == 1
                && (bool)AccessTools.Method(household, "IsFamily").Invoke(null, new object[] { elevated }),
                "A spouse joining the family becomes a regular clan member without using a slot");

            var local = Person(_player, "local_retainer", companion: true);
            var foreign = Person(other, "foreign_retainer", true);
            Invalidate();
            CheckMarriageCapacity(check, h, local, foreign, head);
            int afterWedding = _player.Companions.Count;
            var newborn = Person(_player, "newborn"); newborn.Father = local; newborn.Mother = foreign; Ages[newborn] = 0;
            Invalidate();
            check(HouseholdMembership.IsRetainer(newborn) && _player.Companions.Count == afterWedding,
                "Retainer children are not new recruits");
            Ages[newborn] = 19;
            check(HouseholdMembership.IsRetainer(newborn) && _player.Companions.Count == afterWedding,
                "Coming of age does not use a slot");
            var prospective = Person(other, "second_retainer", true);
            var next = PlayerMarriageAgreement.Create(newborn, prospective, _player, true);
            check(!next.Validate(out var full) && full.GetID() == "BC_Marriage_CompanionLimit",
                "A second retainer cannot reuse the last slot after the first wedding");
            var away = Person(other, "other_groom");
            var departure = PlayerMarriageAgreement.Create(femaleCompanion, away, other, true);
            check(departure.Validate(out _), "A companion can marry out even at the limit");
            using (new NpcMarriageClanContext(femaleCompanion, away, other))
                MarriageAction.Apply(femaleCompanion, away, false);
            check(femaleCompanion.Clan == other && _player.Companions.Count == afterWedding - 1
                && next.Validate(out _), "An outgoing wedding releases the place for the next match");

            var noble = Person(_player, "marrying_son"); noble.Father = _main;
            daughter.Clan = _player;
            noble.Spouse = daughter;
            Invalidate();
            check(titles.GetActiveClaims().Single().CarrierHeroId == daughter.StringId && titles.HasActiveClaim(_player, land),
                "The royal spouse's legitimate birthright is available to the family after the wedding");
            var hired = Person(_player, "retainer_husband", companion: true);
            var mother = Person(other, "executed_mother", true);
            var wife = Person(_player, "retainer_wife", true); wife.Spouse = hired; wife.Mother = mother;
            var child = Person(_player, "retainer_son"); child.Father = hired; child.Mother = wife; Ages[child] = 4;
            Invalidate();
            CheckRetainerRoster(check, h, son, elevated, hired, wife, child);
            CheckRetainerClaims(check, h, titles, other, mother, wife, child, ancestral);
            var courted = Person(other, "courted", true);
            courted.Father = head;
            CheckCourtship(check, h, proposal, Person(_player, "bride", true, true), Person(_player, "born", true), courted);
        }
        finally
        {
            _legalHead = _conversationHero = _changedOccupation = null; Invalidate(); h.UnpatchAll(h.Id);
            AccessTools.PropertySetter(typeof(Campaign), "Current").Invoke(null, new object[] { oldCampaign });
        }
    }
}
