using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.BarterSystem;
using TaleWorlds.CampaignSystem.BarterSystem.Barterables;
using TaleWorlds.CampaignSystem.Conversation;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;
using TaleWorlds.Localization;

internal static partial class MarriageHouseholdTests
{
    private sealed class BetrothalDialogueLine
    {
        internal string Input, Output, Text;
        internal Delegate Condition, Consequence, Clickable;
    }

    private static readonly Dictionary<string, BetrothalDialogueLine> BetrothalLines = new Dictionary<string, BetrothalDialogueLine>();
    private static Hero _betrothalSpeaker, _betrothalSelected;
    private static IReadOnlyList<object> _betrothalCandidates;
    private static BarterData _betrothalBarter;
    private static int _directMarriageThreshold = 95;
    private static Action _betrothalDialogueContinuation;
    private static PartyBase _betrothalMainParty;

    private static bool RegisterBetrothalLine(MethodBase __originalMethod, object[] __args, ref ConversationSentence __result)
    {
        bool repeat = __originalMethod.Name == "AddRepeatablePlayerLine";
        BetrothalLines[(string)__args[0]] = new BetrothalDialogueLine {
            Input = (string)__args[1], Output = (string)__args[2], Text = (string)__args[3], Condition = __args[repeat ? 6 : 4] as Delegate,
            Consequence = __args[repeat ? 7 : 5] as Delegate, Clickable = __args.ElementAtOrDefault(repeat ? 9 : 7) as Delegate
        };
        __result = null;
        return false;
    }

    private static bool BetrothalSpeaker(ref Hero __result) { __result = _betrothalSpeaker; return false; }
    private static bool BetrothalSelected(ref object __result) { __result = _betrothalSelected?.CharacterObject; return false; }
    private static bool CaptureBetrothalCandidates(IReadOnlyList<object> __0) { _betrothalCandidates = __0; return false; }
    private static bool CaptureBetrothalBarter(BarterData __0) { _betrothalBarter = __0; return false; }
    private static bool BetrothalTestParty(ref PartyBase __result) { __result = _betrothalMainParty; return false; }
    private static bool DirectMarriageThreshold(ref int __result) { __result = _directMarriageThreshold; return false; }
    private static bool ContinueBetrothalDialogue() { _betrothalDialogueContinuation?.Invoke(); return false; }

    private static void CheckBetrothalProposalDialogue(Action<bool, string> check, CampaignBehaviorBase behavior, Hero first, Hero second)
    {
        var type = behavior.GetType();
        var campaign = Campaign.Current;
        var barterManager = AccessTools.Field(typeof(Campaign), "<BarterManager>k__BackingField");
        var conversationManager = AccessTools.Field(typeof(Campaign), "<ConversationManager>k__BackingField");
        var diplomacy = AccessTools.Property(typeof(GameModels), "DiplomacyModel");
        var barterModel = AccessTools.Property(typeof(GameModels), "BarterModel");
        var oldBarterModel = barterModel.GetValue(campaign.Models);
        var oldBarter = barterManager.GetValue(campaign);
        var oldConversation = conversationManager.GetValue(campaign);
        var oldDiplomacy = diplomacy.GetValue(campaign.Models);
        float originalFirstAge = Ages[first];
        float originalAge = Ages[second];
        var harmony = new Harmony("bellum.tests.betrothal_proposal_dialogue");
        void Patch(MethodBase target, string prefix) =>
            harmony.Patch(target, prefix: new HarmonyMethod(typeof(MarriageHouseholdTests), prefix));
        BetrothalDialogueLine Line(string suffix) => BetrothalLines["bc_specific_marriage_" + suffix];
        string Words(string suffix) => new TextObject(Line(suffix).Text).ToString();
        bool CanSay(string line) => (bool)(Line(line).Condition?.DynamicInvoke() ?? true);
        void SayLine(string line) => Line(line).Consequence?.DynamicInvoke();
        var pledges = (IList)AccessTools.Field(type, "_pledges").GetValue(behavior);
        void ReachCandidates()
        {
            SayLine("start");
            SayLine(Outsiders.Contains(second) ? "choose_player_retainers" : "choose_player_family");
            SayLine("choose_player_list_prompt");
            _betrothalSelected = second; SayLine("choose_player_relative");
            SayLine(Outsiders.Contains(first) ? "choose_other_retainers" : "choose_other_family");
            SayLine("choose_other_list_prompt");
        }
        void ReachHousehold() { ReachCandidates(); _betrothalSelected = first; SayLine("choose_other_relative"); }
        const string ours = "household_False", theirs = "household_True", barter = "confirm_pledge";
        string AdvanceResult()
        {
            string result = new[] { "barter_result_pledged", "barter_result_stale", "barter_result_cancelled" }
                .FirstOrDefault(CanSay);
            if (result != null) SayLine(result);
            return result;
        }
        try
        {
            foreach (var method in AccessTools.GetDeclaredMethods(typeof(CampaignGameStarter)))
                if (new[] { "AddPlayerLine", "AddDialogLine", "AddRepeatablePlayerLine" }.Contains(method.Name)
                    && method.GetParameters()[0].ParameterType == typeof(string))
                    Patch(method, nameof(RegisterBetrothalLine));
            Patch(AccessTools.PropertyGetter(typeof(Hero), "OneToOneConversationHero"), nameof(BetrothalSpeaker));
            Patch(AccessTools.PropertyGetter(typeof(ConversationSentence), "SelectedRepeatObject"), nameof(BetrothalSelected));
            Patch(AccessTools.PropertyGetter(typeof(ConversationSentence), "CurrentProcessedRepeatObject"), nameof(BetrothalSelected));
            Patch(AccessTools.Method(typeof(ConversationSentence), "SetObjectsToRepeatOver"), nameof(CaptureBetrothalCandidates));
            Patch(AccessTools.Method(typeof(BarterManager), "BeginPlayerBarter"), nameof(CaptureBetrothalBarter));
            Patch(AccessTools.Method(typeof(BarterManager), "HandleHeroCooldown"), nameof(Skip));
            Patch(AccessTools.Method(typeof(ConversationManager), "ContinueConversation"), nameof(ContinueBetrothalDialogue));
            foreach (var method in AccessTools.GetDeclaredMethods(typeof(TaleWorlds.Core.MBInformationManager)).Where(m => m.Name == "AddQuickInformation"))
                Patch(method, nameof(Skip));
            foreach (string callback in new[] { "OnBarterAccepted", "OnBarterCanceled" })
                Patch(AccessTools.Method(typeof(CampaignEventDispatcher), callback), nameof(Skip));
            foreach (string name in new[] { "PlayerMarriageBarterCommitPatch", "PlayerMarriageBarterAtomicPatch", "BetrothalBarterCancelPatch" })
                check(harmony.CreateClassProcessor(type.Assembly.GetType("BellumCivile.Patches." + name)).Patch().Count == 1,
                    name + " binds to the native barter lifecycle");
            Patch(AccessTools.PropertyGetter(typeof(PartyBase), "MainParty"), nameof(BetrothalTestParty));
            Patch(AccessTools.Method(typeof(CampaignTime), nameof(CampaignTime.ToString), Type.EmptyTypes), nameof(FormatPledgeDate));
            Patch(AccessTools.Method(type.Assembly.GetType("BellumCivile.Behaviors.BellumMarriageStrategyHelper"),
                "DirectProposalScore"), nameof(BetrothalCommandScore));
            Patch(AccessTools.PropertyGetter(type.Assembly.GetType("BellumCivile.BellumCivileOptions"), "MarriageAcceptanceThreshold"),
                nameof(DirectMarriageThreshold));
            Patch(AccessTools.PropertyGetter(typeof(Hero), "Name"), nameof(OfferName));
            Patch(AccessTools.PropertyGetter(typeof(Clan), "Name"), nameof(HouseName));
            Patch(AccessTools.Method(typeof(Hero), "CanMarry"), nameof(Yes));
            barterManager.SetValue(campaign, new BarterManager());
            var conversation = Blank<ConversationManager>();
            AccessTools.PropertySetter(typeof(ConversationManager), "IsConversationInProgress").Invoke(conversation, new object[] { true });
            conversationManager.SetValue(campaign, conversation);
            diplomacy.SetValue(campaign.Models, new DefaultDiplomacyModel());
            barterModel.SetValue(campaign.Models, new DefaultBarterModel());
            _betrothalMainParty = Blank<PartyBase>();
            var inventory = new ItemRoster();
            AccessTools.Property(typeof(PartyBase), "ItemRoster").SetValue(_betrothalMainParty, inventory);
            var proposal = new SpecificMarriageProposalBehavior();
            AccessTools.Method(proposal.GetType(), "OnSessionLaunched").Invoke(proposal, new[] { Blank<CampaignGameStarter>() });
            _betrothalSpeaker = first.Clan.Leader;
            foreach (Hero hero in Houses.Keys)
            {
                var character = Blank<CharacterObject>();
                AccessTools.Field(typeof(CharacterObject), "_heroObject").SetValue(character, hero);
                AccessTools.Field(typeof(Hero), "_characterObject").SetValue(hero, character);
                AccessTools.Field(typeof(Hero), "_heroState").SetValue(hero, Hero.CharacterStates.Active);
            }
            Ages[second] = 24;
            ReachCandidates();
            check(CanSay("choose_other_prompt") && _betrothalCandidates.Contains(first.CharacterObject)
                && !_betrothalCandidates.Contains(second.CharacterObject) && !_betrothalCandidates.Contains(_betrothalSpeaker.CharacterObject),
                "The household category offers the minor separately from the speaker even when the selected player relative is an adult");
            _betrothalSelected = first;
            SayLine("choose_other_relative");
            object[] args = { null };
            check(CanSay("household_prompt") && !(bool)Line(ours).Clickable.DynamicInvoke(args)
                && ((TextObject)args[0]).GetID() == "BC_Betrothal_HouseholdBlocked"
                && (bool)Line(theirs).Clickable.DynamicInvoke(new object[] { null }),
                "Both household choices are shown in dialogue, with a hint for the protected heiress");

            _betrothalCommandScore = 71.24f;
            SayLine(theirs);
            check(CanSay("terms_refused") && !CanSay("confirm_pledge") && _betrothalBarter == null && pledges.Count == 0,
                "Just below 75% interest the lord refuses without opening barter or creating a pledge");
            _betrothalCommandScore = 71.25f;
            SayLine(theirs);
            var quote = AccessTools.Field(proposal.GetType(), "_betrothal").GetValue(proposal);
            check(CanSay(barter) && !CanSay("confirm_terms") && Line(barter).Input == Line("confirm_prompt").Output && pledges.Count == 0,
                "An adult and a minor take the pledge route, including at low interest");
            check(CanSay("confirm_prompt") && Words("confirm_prompt").Contains("I would pledge")
                && Words("confirm_prompt").Contains("at the wedding") && Words("confirm_prompt").Contains("Winter 2, 1085"),
                "The other leader describes the surety in person and distinguishes it from payment at the wedding");

            _betrothalCommandScore = 120;
            SayLine(barter);
            check(AdvanceResult() == null, "The initial conversation continuation must not clear the pending pledge while barter is open");
            var items = _betrothalBarter.GetOfferedBarterables();
            check(items.Count == 2 && items[0].StringID == "bc_betrothal_pledge"
                && items[0].IsContextDependent && !(items[0] is MarriageBarterable)
                && items[1] is GoldBarterable && items[1].OriginalOwner == first.Clan.Leader
                && _betrothalBarter.GetBarterables().Count == 2 && pledges.Count == 0,
                "Native barter displays the pledge and deposit in the receiving house's column without trade goods or a wedding");
            check(items[0].Group == _betrothalBarter.GetBarterGroup<OtherBarterGroup>()
                && _betrothalBarter.ContextInitializer(items[0], _betrothalBarter)
                && campaign.BarterManager.IsOfferAcceptable(_betrothalBarter, _betrothalSpeaker, null),
                "Native barter accepts the fully funded pledge");
            var pledgeVM = MakeMarriageBarterVM(_betrothalBarter);
            int deposit = items[1].CurrentAmount;
            check(deposit == (int)AccessTools.Property(quote.GetType(), "Deposit").GetValue(quote)
                && (int)AccessTools.Field(quote.GetType(), "Dowry").GetValue(quote) == 20000,
                "At the cutoff the NPC offers half the usual dowry and barter keeps the spoken deposit");
            var depositRow = pledgeVM.LeftOfferList.Concat(pledgeVM.RightOfferList).Single(row => row.Barterable == items[1]);
            depositRow.CurrentOfferedAmount = deposit - 1;
            pledgeVM.ExecuteAutoBalance();
            check(items[1].CurrentAmount == deposit && !pledgeVM.IsOfferDisabled && pledges.Count == 0,
                "Auto Offer restores the fixed betrothal deposit without committing it");
            depositRow.CurrentOfferedAmount = deposit - 1;
            pledgeVM.ExecuteReset();
            check(items[1].CurrentAmount == deposit && _betrothalBarter.GetOfferedBarterables().SequenceEqual(items),
                "Reset restores both original betrothal terms");
            string nativeResult = null;
            _betrothalDialogueContinuation = () => nativeResult = AdvanceResult();
            pledgeVM.ExecuteCancel();
            items[0].Apply();
            items[1].Apply();
            check(nativeResult == "barter_result_cancelled" && pledges.Count == 0,
                "Native cancellation publishes the reply before resuming dialogue and leaves no pledge");

            ReachHousehold(); SayLine(theirs); SayLine(barter);
            Outsiders.Add(first);
            MakeMarriageBarterVM(_betrothalBarter).ExecuteOffer();
            Outsiders.Remove(first);
            Ages[second] = originalAge;
            check(nativeResult == "barter_result_stale" && pledges.Count == 0, "Native rejection of an ineligible pair shows the stale reply");

            ReachHousehold(); SayLine(theirs); SayLine(barter);
            var item = _betrothalBarter.GetOfferedBarterables().First();
            MakeMarriageBarterVM(_betrothalBarter).ExecuteOffer();
            item.Apply();
            check(nativeResult == "barter_result_pledged" && pledges.Count == 1 && Spouses.Count == 0 && _moves == 0,
                "Accepting twice creates exactly one pledge, never a wedding or household move");
            AccessTools.Method(type, "End").Invoke(behavior, new[] { pledges[0], "fixture_cleanup", null });

            Ages[first] = Ages[second] = 24;
            _betrothalCommandScore = 71.24f;
            ReachHousehold(); SayLine(ours);
            check(CanSay("terms_refused") && !CanSay("confirm_terms") && !CanSay(barter),
                "An adult marriage just below the same cutoff cannot enter barter");
            _betrothalCommandScore = 71.25f;
            ReachHousehold(); SayLine(ours);
            var wedding = (BellumCivile.PlayerMarriageAgreement)AccessTools.Field(proposal.GetType(), "_agreement").GetValue(proposal);
            var pricing = type.Assembly.GetType("BellumCivile.PlayerMarriagePricing");
            var negotiatedQuote = AccessTools.Method(pricing, "NegotiatedQuote");
            var ordinary = new BellumCivile.PlayerMarriageAgreement { Player = second, Other = first,
                PlayerHouse = second.Clan, OtherHouse = first.Clan, Destination = second.Clan };
            int ordinaryQuote = (int)negotiatedQuote.Invoke(null, new object[] { ordinary });
            _betrothalCommandScore = 120;
            _directMarriageThreshold = 140;
            check(wedding != null && wedding.Destination == second.Clan && CanSay("confirm_terms") && !CanSay(barter)
                && (int)negotiatedQuote.Invoke(null, new object[] { wedding }) == ordinaryQuote * 2
                && pledges.Count == 0, "At the cutoff adult marriage barter retains the player's double quote even after the threshold changes");
            _directMarriageThreshold = 95;
            var formerHeir = Heirs[second.Clan];
            bool changedSpeaker = Women.Add(_betrothalSpeaker);
            try
            {
                Heirs[second.Clan] = second;
                _betrothalCommandScore = 120;
                void CheckPerspective(bool player, bool speaker, string choice, string reply)
                {
                    SayLine("start");
                    _betrothalSelected = second;
                    SayLine(player ? "choose_player_self" : "choose_player_relative");
                    _betrothalSelected = first;
                    SayLine(speaker ? "choose_other_self" : "choose_other_relative");
                    check(CanSay("household_prompt") && Words("household_prompt").Contains("What do you propose?"),
                        "The leader invites a proposal without assuming who is marrying");
                    SayLine("household_prompt");
                    check(Words(ours).Contains(choice + " children would belong to " + second.Clan.Name)
                        && Words(theirs).Contains(choice + " children would belong to " + first.Clan.Name),
                        "Both lineage choices use the player's perspective: " + choice);
                    SayLine(ours);
                    check(CanSay("confirm_prompt") && Words("confirm_prompt").Contains(reply + " children would belong to " + second.Clan.Name),
                        "The separate-household reply uses the other leader's perspective: " + reply);
                }
                CheckPerspective(false, false, "Their", "Their");
                CheckPerspective(false, true, "Your", "My");
                CheckPerspective(true, false, "My", "Your");
                CheckPerspective(true, true, "Our", "Our");
                check(Words("confirm_prompt").Contains("at the head of our own house")
                    && Words("confirm_prompt").Contains("marrying you") && Words("confirm_prompt").Contains("in gold or goods"),
                    "Two leaders negotiate their own wedding and the dowry without giving up either house");
                SayLine(theirs);
                check(CanSay("confirm_prompt") && Words("confirm_prompt").Contains("Our children would belong to " + first.Clan.Name)
                    && Words("confirm_prompt").Contains("offer a dowry of up to"),
                    "Changing the lineage also changes the payer in the leader's spoken terms");

                string Pledge(Hero a, Hero b)
                {
                    var record = Activator.CreateInstance(quote.GetType(), true);
                    AccessTools.Field(record.GetType(), "First").SetValue(record, a);
                    AccessTools.Field(record.GetType(), "Second").SetValue(record, b);
                    return AccessTools.Method(type, "PledgeChoice").Invoke(null, new[] { record }).ToString();
                }
                check(Pledge(first, Hero.MainHero) == "My betrothal to " + first.Name + "."
                    && Pledge(Hero.MainHero, first) == Pledge(first, Hero.MainHero)
                    && Pledge(second, _betrothalSpeaker) == "Your betrothal to " + second.Name + "."
                    && Pledge(_betrothalSpeaker, second) == Pledge(second, _betrothalSpeaker)
                    && Pledge(Hero.MainHero, _betrothalSpeaker) == "Our betrothal."
                    && Pledge(first, second).Contains(first.Name + " and " + second.Name),
                    "Pledge choices identify each speaker regardless of the order in which the couple was saved");

                Outsiders.Add(second);
                ReachHousehold();
                SayLine("choose_other_self");
                check(CanSay("rank_refusal") && Words("rank_refusal").Contains("have me wed"),
                    "The leader declines a retainer personally when asked for her own hand");
            }
            finally
            {
                Outsiders.Remove(second);
                if (changedSpeaker) Women.Remove(_betrothalSpeaker);
                Heirs[second.Clan] = formerHeir;
                SayLine("start");
            }
            Ages[first] = originalFirstAge; Ages[second] = originalAge;

            var foreignHouse = first.Clan;
            var playerHouse = second.Clan;
            var originalHeirs = Heirs.ToArray();
            var originalCrowns = Crowns.ToArray();
            int originalPlayerGold = playerHouse.Leader.Gold, originalForeignGold = foreignHouse.Leader.Gold;
            int originalMoveCount = _moves;
            var originalCallbackHouse = _callbackHouse;
            var saveableField = AccessTools.Field(type.Assembly.GetType("BellumCivile.BetrothalRecord"), "RetainerElevation");
            try
            {
                Heirs.Remove(foreignHouse);
                foreach (var crown in originalCrowns.Where(entry => entry.Value == first)) Crowns.Remove(crown.Key);
                Outsiders.Add(second);
                ReachHousehold();
                check(CanSay("rank_refusal") && Words("rank_refusal").Contains("my own kin")
                    && !CanSay("household_prompt") && !CanSay("retainer_reply") && !CanSay("retainers_wait"),
                    "Offering the player's retainer to a noble relative of the other house remains invalid");
                Outsiders.Add(first);
                check(!(bool)AccessTools.Method(type, "Potential").Invoke(null, new object[] { first })
                    && !(bool)AccessTools.Method(type, "Create").Invoke(behavior, new object[] { first, second, playerHouse, true }),
                    "Automated matchmaking and incoming offers remain family-only");

                ReachHousehold();
                check(CanSay("retainers_wait") && !CanSay("retainer_reply") && !CanSay("household_prompt")
                    && !((bool)Line(ours).Clickable.DynamicInvoke(new object[] { null })) && pledges.Count == 0
                    && Line("retainers_wait").Output == "lord_pretalk",
                    "A retainer asking for a minor retainer gets a spoken refusal without a path to barter");

                Outsiders.Remove(second);
                SayLine("start"); SayLine("choose_player_family"); SayLine("choose_player_list_prompt");
                check(_betrothalCandidates.Contains(second.CharacterObject) && !_betrothalCandidates.Contains(Hero.MainHero.CharacterObject)
                    && CanSay("choose_player_self"), "The player has a distinct own-hand choice next to the family category");
                ReachHousehold();
                object[] householdHint = { null };
                check(CanSay("retainer_reply") && Words("retainer_reply").Contains("into your family") && !CanSay("retainers_wait")
                    && (bool)Line(ours).Clickable.DynamicInvoke(new object[] { null })
                    && !(bool)Line(theirs).Clickable.DynamicInvoke(householdHint)
                    && ((TextObject)householdHint[0]).GetID() == "BC_Marriage_RetainerJoinsPlayer",
                    "The surprised lord hears the match only with the receiving house set to the player");
                Ages[first] = 24;
                object[] waitHint = { null };
                check(!(bool)Line("choose_other_relative").Clickable.DynamicInvoke(waitHint)
                    && ((TextObject)waitHint[0]).GetID() == "BC_Betrothal_AdultRetainerWait",
                    "An adult retainer unavailable to a minor shows a specific explanation");
                SayLine("choose_player_self"); SayLine("choose_other_relative");
                check(CanSay("retainer_reply") && Words("retainer_reply").Contains("You would wed"),
                    "The lord addresses the player directly when asked to marry a retainer personally");
                Ages[first] = originalFirstAge;
                ReachHousehold();

                playerHouse.Leader.Gold = 0;
                SayLine(ours);
                check(CanSay("confirm_prompt") && Words("confirm_prompt").Contains("gold or goods pledged now")
                    && Words("confirm_prompt").Contains("no pledge of alliance"),
                    "A retainer betrothal explains the player's deposit without promising an alliance");
                SayLine(barter);
                var emptyDraft = MakeMarriageBarterVM(_betrothalBarter);
                check(AdvanceResult() == null && emptyDraft.IsOfferDisabled && !_betrothalBarter.GetBarterables().OfType<GoldBarterable>().Any(),
                    "The dialogue quotes and opens barter even at zero gold; only the empty draft is disabled");
                emptyDraft.ExecuteCancel();

                var jewel = Blank<ItemObject>();
                AccessTools.Property(typeof(ItemObject), "Value").SetValue(jewel, 4000);
                var equipment = new EquipmentElement(jewel);
                inventory.AddToCounts(equipment, 2);
                ReachHousehold(); SayLine(ours); SayLine(barter);
                var valuable = _betrothalBarter.GetBarterables().OfType<ItemBarterable>().Single();
                var goodsDraft = MakeMarriageBarterVM(_betrothalBarter);
                goodsDraft.ExecuteAutoBalance();
                check(!goodsDraft.IsOfferDisabled && valuable.IsOffered && inventory.GetItemNumber(jewel) == 2,
                    "Goods alone can cover the deposit without spending anything before confirmation");
                goodsDraft.ExecuteReset();
                check(!valuable.IsOffered && goodsDraft.IsOfferDisabled, "Reset clears pledged goods without closing the betrothal");
                goodsDraft.ExecuteAutoBalance();
                int credit = valuable.CurrentAmount * valuable.GetUnitValueForFaction(foreignHouse);
                goodsDraft.ExecuteOffer();
                var heldField = AccessTools.Field(type.Assembly.GetType("BellumCivile.BetrothalRecord"), "HeldDeposit");
                check(pledges.Count == 1 && (int)heldField.GetValue(pledges[0]) == credit && inventory.GetItemNumber(jewel) == 1,
                    "Goods are removed once and their full value is credited toward the wedding balance");
                AccessTools.Method(type, "End").Invoke(behavior, new[] { pledges[0], "fixture_refund_goods", null });
                check(playerHouse.Leader.Gold == credit && foreignHouse.Leader.Gold == originalForeignGold && pledges.Count == 0,
                    "An invalidated betrothal refunds the escrow value in denars");

                playerHouse.Leader.Gold = 500;
                ReachHousehold(); SayLine(ours); SayLine(barter);
                var mixedDraft = MakeMarriageBarterVM(_betrothalBarter);
                mixedDraft.ExecuteAutoBalance();
                inventory.AddToCounts(equipment, -1);
                mixedDraft.ExecuteOffer();
                check(nativeResult == "barter_result_stale" && pledges.Count == 0 && playerHouse.Leader.Gold == 500,
                    "Goods removed before confirmation invalidate the offer without charging cash");
                inventory.AddToCounts(equipment, 1);
                ReachHousehold(); SayLine(ours); SayLine(barter);
                mixedDraft = MakeMarriageBarterVM(_betrothalBarter);
                mixedDraft.ExecuteAutoBalance();
                mixedDraft.ExecuteOffer();
                check(nativeResult == "barter_result_pledged" && pledges.Count == 1 && playerHouse.Leader.Gold == 0
                    && inventory.GetItemNumber(jewel) == 0 && (int)heldField.GetValue(pledges[0]) == 500 + credit,
                    "A short cash offer can combine with goods and commits both exactly once");
                AccessTools.Method(type, "End").Invoke(behavior, new[] { pledges[0], "fixture_refund_mixed", null });

                // Reproduce adding one indivisible item after the full cash deposit is already offered.
                AccessTools.Property(typeof(ItemObject), "Value").SetValue(jewel, 20000);
                inventory.AddToCounts(equipment, 1);
                playerHouse.Leader.Gold = 1500;
                ReachHousehold(); SayLine(ours); SayLine(barter);
                var expensiveDraft = MakeMarriageBarterVM(_betrothalBarter);
                var expensiveRow = expensiveDraft.RightItemList.Single();
                check(!expensiveDraft.IsOfferDisabled && expensiveRow.Barterable.GetUnitValueForFaction(foreignHouse) > 6000,
                    "The opening cash deposit is valid and the item is worth more than the full dowry");
                expensiveRow.ExecuteAction();
                check(expensiveRow.Barterable.IsOffered && !expensiveDraft.IsOfferDisabled
                    && campaign.BarterManager.GetOfferValue(_betrothalSpeaker, null, _betrothalMainParty,
                        _betrothalBarter.GetOfferedBarterables()) == 0,
                    "Adding an expensive item to the confirmed cash draft stays acceptable without a native overpay bonus");
                expensiveDraft.ExecuteOffer();
                check(nativeResult == "barter_result_pledged" && pledges.Count == 1 && playerHouse.Leader.Gold == 1500
                    && inventory.GetItemNumber(jewel) == 0 && (int)heldField.GetValue(pledges[0]) == 6000,
                    "The expensive item covers the full price with no redundant cash debit or excess escrow");
                AccessTools.Method(type, "End").Invoke(behavior, new[] { pledges[0], "fixture_refund_expensive", null });
                check(playerHouse.Leader.Gold == 7500, "An invalidated pledge cannot refund more than the agreed price");

                inventory.AddToCounts(equipment, 1);
                playerHouse.Leader.Gold = 0;
                ReachHousehold(); SayLine(ours); SayLine(barter);
                expensiveDraft = MakeMarriageBarterVM(_betrothalBarter);
                expensiveDraft.ExecuteAutoBalance();
                check(!expensiveDraft.IsOfferDisabled && expensiveDraft.RightOfferList.Any(row => row.Barterable is ItemBarterable),
                    "Auto Offer also accepts a single indivisible item when the player has no cash");
                expensiveDraft.ExecuteCancel();
                inventory.AddToCounts(equipment, -1);

                playerHouse.Leader.Gold = originalPlayerGold;
                ReachHousehold(); SayLine(ours); SayLine(barter);
                var playerDeposit = _betrothalBarter.GetOfferedBarterables().OfType<GoldBarterable>().Single();
                int playerPaid = playerDeposit.CurrentAmount;
                MakeMarriageBarterVM(_betrothalBarter).ExecuteOffer();
                check(nativeResult == "barter_result_pledged" && pledges.Count == 1 && (bool)saveableField.GetValue(pledges[0])
                    && playerHouse.Leader.Gold == originalPlayerGold - playerPaid && foreignHouse.Leader.Gold == originalForeignGold
                    && first.Clan == foreignHouse && Spouses.Count == 0 && _moves == originalMoveCount,
                    "Clicking Confirm records the mixed betrothal and escrows the player's deposit once without a wedding");
                var save = new OfferStore(); behavior.SyncData(save); save.IsLoading = true; behavior.SyncData(save);
                var mixedPledge = pledges[0];
                var reserved = AccessTools.Method(type, "IsReserved");
                var honor = AccessTools.Method(type, "HonorPlayerPledge");
                var review = AccessTools.Method(type, "ReviewPledges");
                check((bool)reserved.Invoke(null, new object[] { first })
                    && !(bool)AccessTools.Method(type, "HasAcceptedPledge").Invoke(behavior, new object[] { playerHouse, foreignHouse }),
                    "Reloaded mixed pledges reserve the couple without creating a dynasty-to-dynasty tie");
                Ages[second] = 18;
                honor.Invoke(behavior, new[] { mixedPledge }); review.Invoke(behavior, null);
                check(Spouses.Count == 0 && pledges.Count == 1 && first.Clan == foreignHouse,
                    "Even player consent cannot bring a minor retainer into the house before adulthood");
                Ages[first] = 18;
                review.Invoke(behavior, null);
                check(Spouses.Count == 0 && !_model.IsCoupleSuitableForMarriage(first, second),
                    "The mixed pledge still waits for consent and cannot authorize a different wedding path");
                honor.Invoke(behavior, new[] { mixedPledge });
                check(Spouses[first] == second && first.Clan == playerHouse && _moves == originalMoveCount + 1 && pledges.Count == 0,
                    "The ordinary wedding lifecycle honors the saved mixed pledge once both are adults and the player consents");
            }
            finally
            {
                Houses[first] = foreignHouse;
                playerHouse.Leader.Gold = originalPlayerGold;
                foreignHouse.Leader.Gold = originalForeignGold;
                Spouses.Clear(); Outsiders.Remove(second);
                _moves = originalMoveCount; _callbackHouse = originalCallbackHouse;
                Heirs.Clear(); foreach (var heir in originalHeirs) Heirs.Add(heir.Key, heir.Value);
                Crowns.Clear(); foreach (var crown in originalCrowns) Crowns.Add(crown.Key, crown.Value);
            }
        }
        finally
        {
            Outsiders.Remove(first); Ages[first] = originalFirstAge; Ages[second] = originalAge;
            barterManager.SetValue(campaign, oldBarter);
            conversationManager.SetValue(campaign, oldConversation);
            diplomacy.SetValue(campaign.Models, oldDiplomacy);
            barterModel.SetValue(campaign.Models, oldBarterModel);
            harmony.UnpatchAll(harmony.Id);
            BetrothalLines.Clear();
            _betrothalSpeaker = _betrothalSelected = null;
            _betrothalCandidates = null;
            _betrothalBarter = null;
            _directMarriageThreshold = 95;
            _betrothalDialogueContinuation = null;
            _betrothalMainParty = null;
        }
    }
}
