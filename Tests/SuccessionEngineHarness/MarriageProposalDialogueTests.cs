using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Conversation;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Localization;

internal static class MarriageProposalDialogueTests
{
    private sealed class Line
    {
        internal string Input, Output, Text, ContinueOutput;
        internal Delegate Condition, Consequence, Clickable;
    }
    private static readonly Dictionary<string, Line> Lines = new Dictionary<string, Line>();
    private static Hero _speaker;
    private static CharacterObject _current;
    private static TextObject _repeatLine;
    private static IReadOnlyList<object> _choices;
    private static bool Speaker(ref Hero __result) { __result = _speaker; return false; }
    private static bool Current(ref object __result) { __result = _current; return false; }
    private static bool RepeatLine(ref TextObject __result) { __result = _repeatLine; return false; }
    private static bool CaptureChoices(IReadOnlyList<object> __0) { _choices = __0; return false; }

    private static void CheckNativeCandidatePaging(Action<bool, string> check)
    {
        var manager = AccessTools.Field(typeof(Campaign), "<ConversationManager>k__BackingField");
        var original = manager.GetValue(Campaign.Current);
        var conversation = FormatterServices.GetUninitializedObject(typeof(ConversationManager));
        AccessTools.Field(typeof(ConversationManager), "_dialogRepeatObjects").SetValue(conversation, new List<List<object>>());
        var candidates = Enumerable.Range(1, 10).Cast<object>().ToList();
        try
        {
            manager.SetValue(Campaign.Current, conversation);
            AccessTools.Method(typeof(ConversationManager), "SetDialogRepeatCount")
                .Invoke(conversation, new object[] { candidates, 5 });
            var current = AccessTools.Method(typeof(ConversationManager), "GetCurrentProcessedRepeatObject");
            var next = AccessTools.Method(typeof(ConversationManager), "DialogRepeatContinueListing");
            check((int)current.Invoke(conversation, null) == 1, "The native candidate list starts at its first page");
            next.Invoke(null, null);
            check((int)current.Invoke(conversation, null) == 6, "The native continuation exposes the previously hidden candidates");
        }
        finally { manager.SetValue(Campaign.Current, original); }
    }

    private static void CheckInterestPricing(Action<bool, string> check)
    {
        var rules = typeof(SpecificMarriageProposalBehavior).Assembly.GetType("BellumCivile.Behaviors.DirectMarriageNegotiation");
        var interest = AccessTools.Method(rules, "Interest");
        var dowry = AccessTools.Method(rules, "AdjustDowry");
        string Band(float score, int threshold) => interest.Invoke(null, new object[] { score, threshold }).ToString();
        int Quote(float score, int threshold, bool incoming) =>
            (int)dowry.Invoke(null, new object[] { 10000, score, threshold, incoming });
        foreach (int threshold in new[] { 50, 95, 120, 150 })
        {
            float minimum = threshold * .75f;
            float midpoint = (threshold + minimum) / 2;
            check(Band(minimum - .01f, threshold) == "Unacceptable" && Band(minimum, threshold) == "Low"
                && Band(threshold, threshold) == "Medium" && Band(threshold * 1.25f, threshold) == "High",
                $"In-person negotiations start at 75% of the configured threshold ({threshold})");
            check(Quote(minimum, threshold, true) == 20000 && Quote(minimum, threshold, false) == 5000
                && Quote(midpoint, threshold, true) == 15000 && Quote(midpoint, threshold, false) == 7500
                && Quote(threshold, threshold, true) == 10000 && Quote(threshold + 1, threshold, false) == 10000,
                $"Both dowry directions scale linearly across the last quarter of the threshold ({threshold})");
        }
    }
    private static bool Register(MethodBase __originalMethod, object[] __args, ref ConversationSentence __result)
    {
        bool repeat = __originalMethod.Name == "AddRepeatablePlayerLine";
        Lines[(string)__args[0]] = new Line { Input = (string)__args[1], Output = (string)__args[2], Text = (string)__args[3],
            ContinueOutput = repeat ? (string)__args[5] : null,
            Condition = __args[repeat ? 6 : 4] as Delegate, Consequence = __args[repeat ? 7 : 5] as Delegate,
            Clickable = __args.Length > (repeat ? 9 : 7) ? __args[repeat ? 9 : 7] as Delegate : null };
        __result = null; return false;
    }

    internal static void Run(Action<bool, string> check, SpecificMarriageProposalBehavior proposal,
        Hero retainer, Hero other, Hero speaker, Hero otherNoble)
    {
        var h = new Harmony("bellum.tests.marriage-proposal-dialogue");
        CheckInterestPricing(check);
        CheckNativeCandidatePaging(check);
        try
        {
            foreach (string name in new[] { "AddPlayerLine", "AddDialogLine", "AddRepeatablePlayerLine" })
                foreach (var method in AccessTools.GetDeclaredMethods(typeof(CampaignGameStarter)))
                    if (method.Name == name && method.GetParameters()[0].ParameterType == typeof(string))
                        h.Patch(method, prefix: new HarmonyMethod(typeof(MarriageProposalDialogueTests), nameof(Register)));
            h.Patch(AccessTools.PropertyGetter(typeof(Hero), "OneToOneConversationHero"),
                prefix: new HarmonyMethod(typeof(MarriageProposalDialogueTests), nameof(Speaker)));
            foreach (string name in new[] { "CurrentProcessedRepeatObject", "SelectedRepeatObject" })
                h.Patch(AccessTools.PropertyGetter(typeof(ConversationSentence), name),
                    prefix: new HarmonyMethod(typeof(MarriageProposalDialogueTests), nameof(Current)));
            h.Patch(AccessTools.PropertyGetter(typeof(ConversationSentence), "SelectedRepeatLine"),
                prefix: new HarmonyMethod(typeof(MarriageProposalDialogueTests), nameof(RepeatLine)));
            h.Patch(AccessTools.Method(typeof(ConversationSentence), "SetObjectsToRepeatOver"),
                prefix: new HarmonyMethod(typeof(MarriageProposalDialogueTests), nameof(CaptureChoices)));
            AccessTools.Method(typeof(SpecificMarriageProposalBehavior), "OnSessionLaunched").Invoke(proposal,
                new[] { FormatterServices.GetUninitializedObject(typeof(CampaignGameStarter)) });
            var playerLine = Lines["bc_specific_marriage_choose_player_relative"];
            var npcLine = Lines["bc_specific_marriage_choose_other_relative"];
            var ownHand = Lines["bc_specific_marriage_choose_player_self"];
            check(Lines["bc_woo_terms"].Output == npcLine.Output && Lines["bc_woo_family"].Output == npcLine.Output
                && Lines["bc_woo_reaction"].Input == npcLine.Output,
                "Both courtship shortcuts reach the normal household choice, not a barter");
            check(Lines["bc_home_woo"].Input == "hero_main_options" && Lines["bc_home_woo"].Clickable != null
                && Lines["bc_home_woo_ask_early"].Output == "hero_main_options"
                && Lines["bc_home_woo_answer_consent"].Output == "bc_home_woo_vow" && Lines["bc_home_woo_vow"].Clickable != null
                && Lines.Count(pair => pair.Value.Input == "bc_home_woo_argue" && pair.Value.Clickable != null) == 4,
                "Personal proposals have an early answer, four persuasion options and a separate wedding confirmation");
            check(!Lines.ContainsKey("bc_betrothal_propose") && Lines.Count(pair => pair.Value.Input == "lord_talk_speak_diplomacy_2") == 1,
                "Both ages start from a single proposal entry");
            check(Lines.ContainsKey("bc_marriage_estates_cancel")
                && Lines.Count(pair => pair.Key.EndsWith("_cancel") && pair.Value.Output == "lord_pretalk") == 7,
                "Every choice screen has a way to leave without committing");
            check(playerLine.Clickable != null && npcLine.Clickable != null,
                "Both repeatable candidate lists register native disabled-option tooltips");
            check(new[] { playerLine, npcLine, Lines["bc_marriage_estates_village"] }.All(line =>
                Lines.TryGetValue(line.ContinueOutput, out Line reply) && reply.Input == line.ContinueOutput
                    && reply.Output == line.Input && reply.Consequence == null),
                "Native next-page links return to the selected lists without rebuilding the pages or auto-selecting a candidate");
            check(Lines[playerLine.Input + "_back"].Output == "bc_specific_marriage_choose_player_prompt"
                && Lines[npcLine.Input + "_back"].Output == "bc_specific_marriage_choose_other_prompt",
                "The candidate lists have separate links back to the household categories");
            _current = retainer.CharacterObject;
            var retainerLine = _repeatLine = new TextObject(playerLine.Text);
            playerLine.Condition.DynamicInvoke();
            check(new TextObject(ownHand.Text).ToString() == "My own hand." && retainerLine.ToString() == "The hand of " + retainer.Name + ".",
                "The shared dialogue keeps a fixed self line and named repeatable retainer lines");
            _speaker = speaker; _current = retainer.CharacterObject;
            object[] args = { null };
            check((bool)playerLine.Clickable.DynamicInvoke(args) && args[0] == null,
                "The actual player-choice callback enables a companion with a valid match");
            playerLine.Consequence.DynamicInvoke(); _current = other.CharacterObject;
            args[0] = null;
            check((bool)npcLine.Clickable.DynamicInvoke(args) && npcLine.Output == "bc_specific_marriage_household_prompt",
                "The NPC-choice callback uses the selected companion before proceeding to household terms");
            _current = otherNoble.CharacterObject; npcLine.Consequence.DynamicInvoke();
            var refusal = Lines["bc_specific_marriage_rank_refusal"];
            check((bool)refusal.Condition.DynamicInvoke() && refusal.Output == "lord_pretalk",
                "Offering a retainer to a noble leads to a spoken refusal, not household terms or barter");
            ownHand.Consequence.DynamicInvoke();
            _current = other.CharacterObject; npcLine.Consequence.DynamicInvoke();
            var surprised = Lines["bc_specific_marriage_retainer_reply"];
            check((bool)surprised.Condition.DynamicInvoke() && surprised.Output == "bc_specific_marriage_household",
                "Asking for a retainer to enter the player's family receives the special reply");
            string Reply(MarriageInterest interest, bool noble, MarriageStanding status) =>
                ((TextObject)AccessTools.Method(typeof(SpecificMarriageProposalBehavior), "SpokenInterest")
                    .Invoke(proposal, new object[] { interest, noble, status })).GetID();
            check(Reply(MarriageInterest.Unacceptable, false, MarriageStanding.Hired) == "BC_Suit_RetainerNo"
                && Reply(MarriageInterest.Unacceptable, true, MarriageStanding.Hired) == "BC_Suit_Foreign"
                && Reply(MarriageInterest.Low, true, MarriageStanding.Established) == "BC_Suit_Assurances"
                && Reply(MarriageInterest.High, true, MarriageStanding.Renowned) == "BC_Suit_Fame",
                "Refusals distinguish household security from service abroad; good names earn recognition");
            _speaker = other;
            check(Reply(MarriageInterest.Medium, true, MarriageStanding.Established) == "BC_Suit_FaithSelf"
                && Reply(MarriageInterest.Unacceptable, true, MarriageStanding.Unknown) == "BC_Suit_StrangerSelf",
                "A clan head discussing their own marriage speaks for themself");
            _speaker = speaker;
            var femaleHouse = Lines["bc_specific_marriage_household_True"];
            var maleHouse = Lines["bc_specific_marriage_household_False"];
            check(!(bool)femaleHouse.Clickable.DynamicInvoke(new object[] { null })
                && (bool)maleHouse.Clickable.DynamicInvoke(new object[] { null }),
                "Retainer elevation only allows the household in which the retainer moves");
            _current = retainer.CharacterObject; playerLine.Consequence.DynamicInvoke();
            _current = other.CharacterObject;
            AccessTools.Field(typeof(Hero), "_heroState").SetValue(other, Hero.CharacterStates.Prisoner);
            args[0] = null;
            check(!(bool)npcLine.Clickable.DynamicInvoke(args)
                && ((TextObject)args[0]).GetID() == "BC_Marriage_CandidatePrisoner",
                "A newly captured NPC candidate is disabled by the live dialogue callback");

            var state = AccessTools.Field(typeof(Hero), "_heroState");
            var partyField = AccessTools.Field(typeof(Hero), "_partyBelongedTo");
            var originalParty = partyField.GetValue(otherNoble);
            var unavailable = speaker.Clan.Heroes.Concat(speaker.Clan.Companions)
                .Where(hero => hero.IsFemale && hero != otherNoble).Distinct().ToDictionary(hero => hero, state.GetValue);
            try
            {
                foreach (var hero in unavailable.Keys) state.SetValue(hero, Hero.CharacterStates.Prisoner);
                var armyParty = (MobileParty)FormatterServices.GetUninitializedObject(typeof(MobileParty));
                AccessTools.Field(typeof(MobileParty), "_army").SetValue(armyParty,
                    FormatterServices.GetUninitializedObject(typeof(Army)));
                partyField.SetValue(otherNoble, armyParty);

                args[0] = null;
                check((bool)ownHand.Clickable.DynamicInvoke(args) && args[0] == null,
                    "My own hand stays clickable when every potential counterpart is unavailable");
                ownHand.Consequence.DynamicInvoke();
                Lines["bc_specific_marriage_choose_other_family"].Consequence.DynamicInvoke();
                Lines["bc_specific_marriage_choose_other_list_prompt"].Consequence.DynamicInvoke();
                check(_choices.Contains(otherNoble.CharacterObject), "The unavailable princess remains in the second dialogue list");
                _current = otherNoble.CharacterObject;
                args[0] = null;
                check(!(bool)npcLine.Clickable.DynamicInvoke(args) && ((TextObject)args[0]).GetID() == "BC_Marriage_CandidateArmy",
                    "The specific army tooltip appears on the princess's disabled row");
            }
            finally
            {
                partyField.SetValue(otherNoble, originalParty);
                foreach (var entry in unavailable) state.SetValue(entry.Key, entry.Value);
            }
        }
        finally
        {
            AccessTools.Field(typeof(Hero), "_heroState").SetValue(other, Hero.CharacterStates.Active);
            AccessTools.Method(typeof(SpecificMarriageProposalBehavior), "ClearSelection").Invoke(proposal, null);
            h.UnpatchAll(h.Id); Lines.Clear(); _speaker = null; _current = null; _repeatLine = null;
            _choices = null;
        }
    }
}
