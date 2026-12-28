using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BellumCivile;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Settlements;

internal static partial class MarriageHouseholdTests
{
    private static int _pledgeDay, _pledgeRelation, _pledgeMemoryHits, _pledgeMemoryAmount;
    private static float _pledgeMemoryYears;
    private static bool _pledgeAvailable;
    private static bool BetrothalDay(ref int __result) { __result = _pledgeDay; return false; }
    private static Clan _estateOwner;
    private static Settlement _estateParent;
    private static bool EstateOwner(ref Clan __result) { __result = _estateOwner; return false; }
    private static bool EstateParent(ref Settlement __result) { __result = _estateParent; return false; }
    private static bool EstateRent(ref int __result) { __result = 180; return false; }
    private static bool EstateName(ref TaleWorlds.Localization.TextObject __result)
    { __result = new TaleWorlds.Localization.TextObject("{=!}Test Village"); return false; }
    private static bool EstateDay(ref float __result) { __result = _pledgeDay; return false; }
    private static bool EstateTrait(ref TraitObject __result) { __result = null; return false; }
    private static bool EstateNeutral(ref int __result) { __result = 0; return false; }
    private static bool BetrothalRelation(ref int __result) { __result = _pledgeRelation; return false; }
    private static bool BetrothalAvailable(ref bool __result) { __result = _pledgeAvailable; return false; }
    private static bool BetrothalBirth(Hero __instance, ref CampaignTime __result)
    { __result = CampaignTime.Years(__instance.IsFemale ? 1068 : 1065); return false; }
    private static bool NoCourtship(ref Hero __result) { __result = null; return false; }
    private static bool RecordBetrothalMemory(Hero firstHero, Hero secondHero, int relationChange, string sourceId, float durationYears)
    {
        if (sourceId == "broke_betrothal")
        { _pledgeMemoryHits++; _pledgeMemoryAmount = relationChange; _pledgeMemoryYears = durationYears; }
        return false;
    }

    private static void RunBetrothalLifecycle(Action<bool, string> check, Campaign campaign, Hero first, Hero second, Hero spare)
    {
        var assembly = typeof(BellumMarriageModel).Assembly;
        var type = assembly.GetType("BellumCivile.Behaviors.BetrothalBehavior");
        var rules = assembly.GetType("BellumCivile.BetrothalRules");
        var recordType = assembly.GetType("BellumCivile.BetrothalRecord");
        var helper = assembly.GetType("BellumCivile.Behaviors.BellumMarriageStrategyHelper");
        var manager = (OfferManager)campaign.CampaignBehaviorManager;
        var harmony = new Harmony("bellum.test.betrothal");
        var firstHouse = first.Clan;
        var secondHouse = second.Clan;
        var dayBefore = Ages[first]; var secondAgeBefore = Ages[second];
        var field = AccessTools.Field(type, "_pledges");
        var oldPlayer = _player;
        var oldRegistry = LordshipBehavior.Instance;
        var oldSecondHeir = Heirs[secondHouse];
        var oldCrown = new System.Collections.Generic.Dictionary<Kingdom, Hero>(Crowns);
        var dayTicks = AccessTools.Field(typeof(CampaignTime), "TimeTicksPerDay");
        var yearTicks = AccessTools.Field(typeof(CampaignTime), "TimeTicksPerYear");
        var oldDayTicks = dayTicks.GetValue(null); var oldYearTicks = yearTicks.GetValue(null);
        CampaignBehaviorBase behavior = null;
        object Call(string name, params object[] args) => AccessTools.Method(type, name).Invoke(behavior, args);
        bool Creation(bool offer = false) => (bool)Call("Create", first, second, firstHouse, offer);
        bool Reserved(Hero hero) => (bool)Call("IsReserved", hero);
        IList Records() => (IList)field.GetValue(behavior);
        object Pledge() => Records()[0];
        bool Accepted() => (bool)AccessTools.Field(recordType, "Accepted").GetValue(Pledge());
        void Review() => Call("ReviewPledges");
        void Patch(MethodBase target, string prefix) => harmony.Patch(target,
            prefix: new HarmonyMethod(typeof(MarriageHouseholdTests), prefix));
        void UseBehavior(CampaignBehaviorBase replacement = null)
        {
            manager.Items.Remove(behavior);
            behavior = replacement ?? (CampaignBehaviorBase)Activator.CreateInstance(type, nonPublic: true);
            manager.Items.Add(behavior);
        }
        try
        {
            UseBehavior();
            dayTicks.SetValue(null, 100L); yearTicks.SetValue(null, 8400L);
            Patch(AccessTools.PropertyGetter(type, "Day"), nameof(BetrothalDay));
            Patch(AccessTools.PropertyGetter(typeof(CampaignOptions), "IsLifeDeathCycleDisabled"), nameof(No));
            Patch(AccessTools.PropertyGetter(typeof(Clan), "Kingdom"), nameof(CommandKingdom));
            Patch(AccessTools.PropertyGetter(typeof(Hero), "BirthDay"), nameof(BetrothalBirth));
            Patch(AccessTools.Method(typeof(Hero), "GetRelation", new[] { typeof(Hero) }), nameof(BetrothalRelation));
            Patch(AccessTools.Method(typeof(Romance), "GetCourtedHeroInOtherClan"), nameof(NoCourtship));
            Patch(AccessTools.Method(helper, "MarriageParticipantReady"), nameof(BetrothalAvailable));
            Patch(AccessTools.Method(typeof(RelationMemoryService), "ApplyChange"), nameof(RecordBetrothalMemory));
            Patch(AccessTools.Method(type, "ShowPledgeLapsed"), nameof(Skip));
            Patch(AccessTools.Method(type, "ShowBetrothalOutcome"), nameof(Skip));
            Patch(AccessTools.Method(type, "ShowBetrothalSettlement"), nameof(Skip));
            Patch(AccessTools.Method(type, "ShowBetrothalWeddingPayment"), nameof(Skip));
            _pledgeDay = 500; _pledgeRelation = 40; _pledgeAvailable = true; _pledgeMemoryHits = 0;
            Spouses.Clear(); _moves = 0;
            var oldSave = new OfferStore { IsLoading = true };
            behavior.SyncData(oldSave);
            check(Records().Count == 0, "Old saves start without fabricated betrothals");

            check(!Creation(), "Two adults still use the ordinary marriage system");
            Ages[first] = 14; Ages[second] = 16;
            Outsiders.Add(second);
            check(!Creation(), "Retainers are excluded even if they come from a noble clan");
            Outsiders.Remove(second);
            CheckBetrothalOfferCommand(check, behavior, first, second);
            CheckBetrothalProposalDialogue(check, behavior, first, second);
            var payer = firstHouse.Leader;
            var payee = secondHouse.Leader;
            int held = 0;
            int payerStart = payer.Gold, payeeStart = payee.Gold;
            payer.Gold = 9999;
            check(!Creation(true) && Records().Count == 0, "A tier-four betrothal cannot be offered with less than the 10,000-denar deposit");
            payer.Gold = 10000;
            check(Creation(true) && payer.Gold == 10000, "Exactly enough for the deposit is sufficient to send an offer");
            Call("ResolveIncomingOffer", Pledge(), false);

            check(Creation(true), "A stored offer is available for the repricing regression check");
            var olderQuote = Pledge();
            AccessTools.Field(recordType, "Dowry").SetValue(olderQuote, 20000);
            Call("ResolveIncomingOffer", olderQuote, true);
            check(Accepted() && payer.Gold == 5000 && (int)AccessTools.Field(recordType, "HeldDeposit").GetValue(olderQuote) == 5000,
                "Accepting a previously quoted offer still uses its original deposit rather than repricing it");
            Call("End", olderQuote, "fixture_previous_price", null);
            check(payer.Gold == 10000 && payee.Gold == payeeStart, "Refunds also use the previously quoted deposit");

            var settingsField = AccessTools.Field(assembly.GetType("BellumCivile.BellumCivileOptions"), "_settings");
            object previousSettings = settingsField.GetValue(null);
            var settingsType = assembly.GetType("BellumCivile.BellumCivileSettings");
            object settings = Activator.CreateInstance(settingsType, nonPublic: true);
            var costSetting = AccessTools.Property(settingsType, "MarriageCostPercent");
            try
            {
                settingsField.SetValue(null, settings);
                costSetting.SetValue(settings, 50);
                payer.Gold = 5000;
                check(Creation(true) && (int)AccessTools.Field(recordType, "Dowry").GetValue(Pledge()) == 20000,
                    "A new betrothal scales the full dowry and its deposit");
                var discountedOffer = Pledge();
                costSetting.SetValue(settings, 200);
                Call("ResolveIncomingOffer", discountedOffer, true);
                check(Accepted() && payer.Gold == 0 && (int)AccessTools.Field(recordType, "HeldDeposit").GetValue(discountedOffer) == 5000,
                    "Changing the MCM multiplier does not reprice a previously offered betrothal");
                Call("End", discountedOffer, "fixture_previous_multiplier", null);
            }
            finally { settingsField.SetValue(null, previousSettings); }

            var ageSetting = AccessTools.Property(settingsType, "NpcBetrothalMinimumAge");
            var adulthoodSetting = AccessTools.Property(settingsType, "AdulthoodAge");
            var customAgeToggle = AccessTools.Property(settingsType, "EnableCustomAdulthoodAge");
            int ConfiguredAge() => (int)ageSetting.GetValue(settings);
            try
            {
                settingsField.SetValue(null, settings);
                costSetting.SetValue(settings, 100);
                check(ConfiguredAge() == 12, "New NPC betrothals default to a minimum age of twelve");
                ageSetting.SetValue(settings, 20);
                check(ConfiguredAge() == 15, "Adulthood at sixteen limits the betrothal minimum to fifteen");
                adulthoodSetting.SetValue(settings, 21);
                check(ConfiguredAge() == 20, "Adulthood at twenty-one permits a minimum of twenty");
                customAgeToggle.SetValue(settings, false);
                check(ConfiguredAge() == 17, "Turning off custom adulthood limits the betrothal minimum to seventeen");
                customAgeToggle.SetValue(settings, true);
                adulthoodSetting.SetValue(settings, 16);
                ageSetting.SetValue(settings, -1);
                check(ConfiguredAge() == 0, "The betrothal minimum cannot fall below zero");

                _player = null;
                payer.Gold = payerStart;
                int before = payer.Gold;
                Ages[first] = 11.99f; Ages[second] = 14;
                ageSetting.SetValue(settings, 12);
                check(!Creation() && Records().Count == 0 && payer.Gold == before,
                    "An NPC pair just below the minimum cannot be pledged or charged");
                Ages[first] = 14; Ages[second] = 11;
                check(!Creation() && Records().Count == 0, "The minimum also applies when the second NPC is too young");
                Ages[first] = 12; Ages[second] = 12;
                check(Creation() && Accepted(), "Both NPC candidates become eligible on their twelfth birthday");
                var ageLimited = Pledge();
                int originalDeposit = (int)AccessTools.Field(recordType, "HeldDeposit").GetValue(ageLimited);
                ageSetting.SetValue(settings, 15);
                Review();
                var ageSave = new OfferStore(); behavior.SyncData(ageSave); ageSave.IsLoading = true;
                var afterAgeChange = (CampaignBehaviorBase)Activator.CreateInstance(type, nonPublic: true);
                afterAgeChange.SyncData(ageSave);
                UseBehavior(afterAgeChange);
                check(Records().Count == 1 && Accepted() && Reserved(first) && Reserved(second)
                    && payer.Gold == before - originalDeposit,
                    "Raising the minimum leaves existing NPC pledges and their deposits intact through review and save/load");
                Call("End", Pledge(), "fixture_age_limit_changed", null);

                Ages[first] = 11; Ages[second] = 11;
                ageSetting.SetValue(settings, 0);
                check(Creation(), "Zero restores NPC betrothal eligibility below age twelve");
                Call("End", Pledge(), "fixture_no_age_limit", null);
                _player = oldPlayer;
                ageSetting.SetValue(settings, 15);
                check(Creation(true), "The NPC-only cutoff does not block an offer involving the player clan");
                Call("ResolveIncomingOffer", Pledge(), false);
            }
            finally
            {
                Ages[first] = 14; Ages[second] = 16;
                _player = oldPlayer;
                settingsField.SetValue(null, previousSettings);
            }

            payer.Gold = payerStart;
            var service = new LordshipBehavior();
            AccessTools.Property(typeof(LordshipBehavior), "Instance").SetValue(null, service);
            AccessTools.Field(typeof(LordshipBehavior), "_ready").SetValue(service, true);
            AccessTools.Field(typeof(LordshipBehavior), "_campaign").SetValue(service, campaign);
            var village = Blank<Settlement>();
            AccessTools.Field(typeof(Settlement), "Village").SetValue(village, Blank<Village>());
            _estateOwner = firstHouse;
            _estateParent = Blank<Settlement>();
            Patch(AccessTools.PropertyGetter(typeof(Settlement), "OwnerClan"), nameof(EstateOwner));
            Patch(AccessTools.PropertyGetter(typeof(Settlement), "Name"), nameof(EstateName));
            Patch(AccessTools.PropertyGetter(typeof(Village), "Bound"), nameof(EstateParent));
            Patch(AccessTools.PropertyGetter(typeof(LordshipBehavior), "Now"), nameof(EstateDay));
            Patch(AccessTools.Method(typeof(MarriageEstate), "Income"), nameof(EstateRent));
            bool Promised() => MarriageEstate.PromisedTo(village) == second;
            bool WithEstate(bool offer) => (bool)Call("CreateWithTerms", first, second, firstHouse, offer, null, false, null, village);
            check(!MarriageEstate.Valid(village, firstHouse, second, first, true),
                "A couple remaining in separate foreign realms cannot promise a village rent");
            Outsiders.Add(second);
            check(!MarriageEstate.Valid(village, firstHouse, second, first, false), "A retainer cannot receive a marriage estate");
            Outsiders.Remove(second);
            var contextType = helper.GetNestedType("EvaluationContext", BindingFlags.NonPublic);
            var context = System.Runtime.Serialization.FormatterServices.GetUninitializedObject(contextType);
            AccessTools.Field(contextType, "_estates").SetValue(context, new Dictionary<Clan, List<(Settlement, int)>>
                { [firstHouse] = new List<(Settlement, int)> { (village, 180) } });
            var generosity = AccessTools.PropertyGetter(typeof(DefaultTraits), "Generosity");
            var traitLevel = AccessTools.Method(typeof(Hero), "GetTraitLevel");
            Patch(generosity, nameof(EstateTrait)); Patch(traitLevel, nameof(EstateNeutral));
            int Inducement(float donor, float family, int price = 0)
            {
                object[] args = { first, second, firstHouse, false, donor, family, 95f, price, 0 };
                var choice = (Settlement)AccessTools.Method(contextType, "Sweeten").Invoke(context, args);
                return choice == village ? (int)args[8] : 0;
            }
            check(Inducement(110, 90) == 5 && Inducement(110, 89) == 0 && Inducement(110, 95) == 0
                && Inducement(96, 90) == 0 && Inducement(110, 90, payer.Gold) == 0,
                "An NPC endows only a close match it wants and can afford, not an accepted or hopeless offer");
            _player = firstHouse;
            check(Inducement(110, 90) == 0, "Matchmaking cannot promise the player's land on their behalf");
            _player = oldPlayer;
            harmony.Unpatch(generosity, HarmonyPatchType.Prefix, harmony.Id);
            harmony.Unpatch(traitLevel, HarmonyPatchType.Prefix, harmony.Id);
            check(WithEstate(true) && !Accepted() && Reserved(first) && Reserved(second) && !Creation(),
                "An unanswered incoming offer reserves its candidates without becoming a pledge or permitting a duplicate");
            check(Promised() && !service.CanGrant(firstHouse, village, first, out _) && service.GetGrant(village) == null,
                "A promise prevents another grant but pays no rent before the marriage");
            check(payer.Gold == payerStart && payee.Gold == payeeStart, "An unanswered offer never reserves gold");
            check(!(bool)Call("HasAcceptedPledge", firstHouse, secondHouse), "An unanswered offer has no political benefit");
            ResolveBetrothalThroughPopup(check, Pledge(), first, second, accept: true);
            held = (int)AccessTools.Field(recordType, "HeldDeposit").GetValue(Pledge());
            int dowry = (int)AccessTools.Field(recordType, "Dowry").GetValue(Pledge());
            check(dowry == 40000 && held == 10000 && dowry - held == 30000
                && payer.Gold == payerStart - held && payee.Gold == payeeStart,
                "A new tier-four betrothal escrows 10,000 of the 40,000-denar dowry, leaving 30,000 due");
            check(Accepted() && (bool)Call("HasAcceptedPledge", secondHouse, firstHouse)
                && Spouses.Count == 0 && first.Clan == firstHouse && second.Clan == secondHouse && _moves == 0,
                "Giving your word creates a temporary house tie with no wedding or transfer");
            check(!_model.IsCoupleSuitableForMarriage(first, second) && !_model.IsCoupleSuitableForMarriage(first, spare),
                "The reservation blocks both a premature ceremony and competing marriages");
            var date = AccessTools.Method(recordType, "ExpectedDate");
            var expected16 = (CampaignTime)date.Invoke(Pledge(), new object[] { 16 });
            var expected18 = (CampaignTime)date.Invoke(Pledge(), new object[] { 18 });
            check(Math.Abs(expected16.ToYears - 1084) < .001 && Math.Abs(expected18.ToYears - 1086) < .001,
                "Expected dates follow the younger hero's birthday and the active age, not a fixed number of days");
            var saved = new OfferStore(); behavior.SyncData(saved); saved.IsLoading = true;
            var restored = (CampaignBehaviorBase)Activator.CreateInstance(type, nonPublic: true); restored.SyncData(saved);
            UseBehavior(restored);
            check(Promised() && ((BetrothalRecord)Pledge()).EstateIncome == 180, "Reload indexes the pledged estate and retains the original rent");
            _estateOwner = secondHouse;
            check(!MarriageEstate.Reserved(village) && !MarriageEstate.Valid(village, firstHouse, second, first, false),
                "A conqueror is not bound by a former owner's unfulfilled pledge");
            _estateOwner = firstHouse;
            check(Records().Count == 1 && Accepted() && Reserved(first)
                && AccessTools.Field(recordType, "Destination").GetValue(Pledge()) == firstHouse
                && (int)AccessTools.Field(recordType, "HeldDeposit").GetValue(Pledge()) == held && payer.Gold == payerStart - held,
                "Save/load restores both reservations and the originally agreed household");

            var cancelled = Pledge();
            check(!(bool)Call("BreakWithPlayer", cancelled, secondHouse), "A different house cannot end the player's pledge");
            check((bool)Call("BreakWithPlayer", cancelled, firstHouse) && !(bool)Call("BreakWithPlayer", cancelled, firstHouse)
                && _pledgeMemoryHits == 1 && _pledgeMemoryAmount == -30 && _pledgeMemoryYears == 10
                && !Reserved(first) && !(bool)Call("HasAcceptedPledge", firstHouse, secondHouse),
                "Deliberate renunciation removes reservation and political benefit and applies one -30 ten-year memory");
            check(!Promised() && service.GetGrant(village) == null, "Breaking the pledge releases the reserved village");
            int premium = (held + 1) / 2;
            check(payer.Gold == payerStart + premium && payee.Gold == payeeStart - premium,
                "The sending clan refunds the full deposit and funds the 50-percent premium itself");

            payerStart = payer.Gold; payeeStart = payee.Gold;
            check(Creation(), "A funded pledge can be used to test a paying house renouncing");
            check((bool)Call("End", Pledge(), "fixture_payer_renounced", firstHouse)
                && payer.Gold == payerStart - held && payee.Gold == payeeStart + held,
                "When the payer breaks its word, the other house receives the deposit without a premium");
            _pledgeMemoryHits = 1;

            payerStart = payer.Gold; payeeStart = payee.Gold;
            check(Creation(), "A pledge can outlast a temporary deterioration in relations");
            _pledgeRelation = -60;
            Review();
            _pledgeDay += 30;
            Review();
            check(Records().Count == 0 && _pledgeMemoryHits == 1 && payer.Gold == payerStart && payee.Gold == payeeStart,
                "Sustained hostility without a deliberate renunciation only refunds the deposit");
            _pledgeRelation = 40;

            check(Creation(offer: true), "Another incoming offer can be reviewed after the earlier pledge ends");
            ResolveBetrothalThroughPopup(check, Pledge(), first, second, accept: false);
            check(Records().Count == 0 && !Reserved(first) && _pledgeMemoryHits == 1,
                "Declining an unaccepted offer clears its reservation without a broken-pledge memory");

            check(WithEstate(false), "Family members can make a new pledge after an earlier one ends");
            var wedding = Pledge();
            payerStart = payer.Gold + held; payeeStart = payee.Gold;
            Ages[first] = 17; Ages[second] = 18;
            Call("HonorPlayerPledge", wedding);
            check(Spouses.Count == 0, "Player consent cannot bypass the younger partner's adulthood");
            Ages[first] = 18; _pledgeDay += 3; Review();
            check(Spouses.Count == 0 && Records().Count == 1, "Both adults still wait for the player's explicit wedding decision");
            _pledgeAvailable = false; Call("HonorPlayerPledge", wedding);
            check(Spouses.Count == 0 && Records().Count == 1, "Player consent is retained while a temporary blocker postpones the ceremony");
            check(Promised() && service.GetGrant(village) == null, "A delayed ceremony does not pay the lifetime rent early");
            _pledgeDay += 2; _pledgeAvailable = true; Review();
            check(Spouses.Count == 0, "A temporary blocker cannot retry before the saved three-day interval");
            _pledgeDay++; Review(); Review();
            check(Spouses[first] == second && Spouses[second] == first && second.Clan == firstHouse && _moves == 1
                && _callbackHouse == firstHouse && Records().Count == 0
                && payer.Gold == payerStart - dowry && payee.Gold == payeeStart + dowry,
                "One real native wedding joins the recorded household and the pledge cannot fire twice");
            check(!Promised() && service.GetGrant(village)?.Holder == second && service.GetGrant(second).IsMarriageSettlement,
                "The wedding settles the village personally on the arriving spouse and clears the promise");
            Spouses.Clear(); Houses[second] = secondHouse; Ages[first] = 17; Ages[second] = 18;
            service = new LordshipBehavior();
            AccessTools.Property(typeof(LordshipBehavior), "Instance").SetValue(null, service);
            AccessTools.Field(typeof(LordshipBehavior), "_ready").SetValue(service, true);
            AccessTools.Field(typeof(LordshipBehavior), "_campaign").SetValue(service, campaign);
            payerStart = payer.Gold; payeeStart = payee.Gold;
            check(WithEstate(false), "A protected heir test begins with a valid direction");
            var alliances = new MarriageAllianceBehavior();
            Heirs[secondHouse] = second; Ages[first] = 18; Review();
            check(Records().Count == 1 && ((BetrothalRecord)Pledge()).Separate && payer.Gold == payerStart - held,
                "An heir's promotion preserves the pledge, the original deposit and player consent");
            check(Promised() && !(bool)Call("EstateValid", Pledge()) && Spouses.Count == 0,
                "An heir obliged to remain abroad waits for revised terms instead of silently losing the promised rent");
            Call("AmendEstate", Pledge(), default((Settlement, int)));
            check(!Promised() && ((BetrothalRecord)Pledge()).HeldDeposit == held && ((BetrothalRecord)Pledge()).Dowry == dowry,
                "Waiving an undeliverable estate restores the original cash-only agreement without touching escrow");
            AccessTools.Property(typeof(LordshipBehavior), "Instance").SetValue(null, oldRegistry);
            Call("HonorPlayerPledge", Pledge());
            check(Spouses[first] == second && Spouses[second] == first && Records().Count == 0 && _pledgeMemoryHits == 1
                && first.Clan == firstHouse && second.Clan == secondHouse && _moves == 1
                && payer.Gold == payerStart - dowry && payee.Gold == payeeStart + dowry,
                "An accepted pledge honors the original price and both households after succession");
            var savedLines = new OfferStore();
            alliances.SyncData(savedLines);
            savedLines.IsLoading = true;
            new MarriageAllianceBehavior().SyncData(savedLines);
            var mother = first.IsFemale ? first : second;
            var father = first.IsFemale ? second : first;
            check(BellumCivile.Patches.SeparateSpouseBirthClanPatch.ResolveBirthClan(second, mother, father) == firstHouse,
                "After reload the newborn follows the agreed house, not the native destination");
            Spouses.Clear();
            Heirs[secondHouse] = oldSecondHeir;

            Ages[first] = 17;
            check(Creation(), "A new pledge can be made before a cadet succession");
            var cadet = Blank<Clan>(); cadet.StringId = "succession_cadet";
            Houses[second] = cadet; Leaders[cadet] = second;
            Call("FollowSuccession", second, secondHouse, cadet);
            check(Reserved(second) && (bool)Call("HasAcceptedPledge", cadet, firstHouse)
                && !(bool)Call("HasAcceptedPledge", secondHouse, firstHouse)
                && ((BetrothalRecord)Pledge()).Separate && ((BetrothalRecord)Pledge()).Destination == firstHouse,
                "The founder's pledge follows a verified succession and preserves the agreed lineage");
            Houses[second] = secondHouse;
            Review();
            check(Records().Count == 0 && !Reserved(first) && !Reserved(second),
                "A subsequent unrelated clan change still invalidates the agreement");

            check(Creation(), "A pledge can precede both successions");
            var pledgedTerms = (BetrothalRecord)Pledge();
            int originalBalance = pledgedTerms.Balance;
            int originalPrice = pledgedTerms.Dowry;
            Patch(AccessTools.Method(typeof(Hero), "CanMarry"), nameof(BetrothalAvailable));
            Leaders[firstHouse] = first; Leaders[secondHouse] = second;
            first.Gold = originalBalance; second.Gold = 0;
            Ages[first] = 18;
            Review();
            check(pledgedTerms.Separate && Records().Count == 1 && !pledgedTerms.PlayerConsentedToWedding,
                "Two new rulers keep the old pledge and still require the player's consent");
            Call("HonorPlayerPledge", pledgedTerms);
            check(first.Spouse == second && second.Spouse == first && firstHouse.Leader == first && secondHouse.Leader == second
                && first.Clan == firstHouse && second.Clan == secondHouse && Records().Count == 0
                && first.Gold == 0 && second.Gold == originalPrice,
                "The two rulers keep their crowns and settle the original deposit plus balance exactly once");
            Leaders[firstHouse] = payer; Leaders[secondHouse] = payee;
            Spouses.Clear();

            Ages[first] = 17; Ages[second] = 18; _player = null;
            check(Creation(), "Two NPC houses can seal a valid dynastic pledge");
            _enabled = false; Ages[first] = 18; _pledgeAvailable = false; _pledgeDay++; Review();
            _pledgeDay += 30; Review();
            check(Records().Count == 0 && Spouses.Count == 0 && _pledgeMemoryHits == 1,
                "A wedding unavailable throughout the thirty-day grace period lapses without a renunciation penalty");
            _enabled = true; _pledgeAvailable = true; Ages[first] = 17;
            check(Creation(), "Another NPC pledge can be made while strategic logic is on");
            _enabled = false; Ages[first] = 18; Review();
            check(Records().Count == 0 && Spouses[first] == second, "Toggling strategic matchmaking off does not erase or block an existing pledge");

            var mark = AccessTools.Method(rules, "TrackHostility");
            var expired = AccessTools.Method(rules, "MayEndForHostility");
            check((int)mark.Invoke(null, new object[] { -1, 10, -60f }) == 10
                && (int)mark.Invoke(null, new object[] { 10, 25, -59f }) == -1
                && !(bool)expired.Invoke(null, new object[] { 10, 39 }) && (bool)expired.Invoke(null, new object[] { 10, 40 }),
                "Hostility must remain at -60 or worse for thirty days, and recovers immediately above the threshold");
            var fields = recordType.GetFields(BindingFlags.NonPublic | BindingFlags.Instance)
                .Select(f => new { f.Name, Save = f.CustomAttributes.SingleOrDefault(a => a.AttributeType.Name == "SaveableFieldAttribute") })
                .Where(f => f.Save != null).ToDictionary(f => f.Name, f => Convert.ToInt32(f.Save.ConstructorArguments[0].Value));
            check(fields.Values.OrderBy(id => id).SequenceEqual(Enumerable.Range(1, 20))
                && fields["Separate"] == 18 && fields["Estate"] == 19 && fields["EstateIncome"] == 20,
                "Marriage settlements append the village and its income after existing betrothal save fields");
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id); manager.Items.Remove(behavior);
            AccessTools.Property(typeof(LordshipBehavior), "Instance").SetValue(null, oldRegistry);
            _estateOwner = null; _estateParent = null;
            dayTicks.SetValue(null, oldDayTicks); yearTicks.SetValue(null, oldYearTicks);
            _enabled = true; _player = oldPlayer; _offerReady = true;
            Spouses.Clear(); Houses[first] = firstHouse; Houses[second] = secondHouse;
            Ages[first] = dayBefore; Ages[second] = secondAgeBefore; Outsiders.Remove(second);
            Heirs[secondHouse] = oldSecondHeir;
            Crowns.Clear(); foreach (var entry in oldCrown) Crowns.Add(entry.Key, entry.Value);
        }
    }
}
