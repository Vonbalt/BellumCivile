using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Conversation;
using TaleWorlds.CampaignSystem.Conversation.Persuasion;

internal static class PersuasionFeedbackTests
{
    private static readonly List<object[]> Lines = new List<object[]>();
    private static bool Capture(object[] __args) { Lines.Add(__args); return false; }
    private static bool Skip() => false;
    private static T Blank<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));

    internal static void Run(Action<bool, string> check)
    {
        var h = new Harmony("bellum.tests.persuasion.feedback");
        var starter = Blank<CampaignGameStarter>();
        try
        {
            foreach (var m in typeof(CampaignGameStarter).GetMethods().Where(m => m.Name == "AddPlayerLine"
                || m.Name == "AddDialogLine" || m.Name == "AddRepeatablePlayerLine"))
                h.Patch(m, prefix: new HarmonyMethod(typeof(PersuasionFeedbackTests), nameof(Capture)));
            h.Patch(AccessTools.PropertyGetter(typeof(Clan), "PlayerClan"),
                prefix: new HarmonyMethod(typeof(PersuasionFeedbackTests), nameof(Skip)));

            void Register(CampaignBehaviorBase behavior, string method = "OnSessionLaunched")
            {
                var repair = AccessTools.Method(behavior.GetType(), "RunReliabilityRepair");
                if (repair != null) h.Patch(repair, prefix: new HarmonyMethod(typeof(PersuasionFeedbackTests), nameof(Skip)));
                AccessTools.Method(behavior.GetType(), method).Invoke(behavior, new object[] { starter });
            }
            Register(new CompanionLoyaltyBehavior(), "Dialogues");
            Register(new SpecificMarriageProposalBehavior(), "RegisterHouseholdCourtship");
            Register(new PrivyCouncilBehavior(), "RegisterCouncilAudiences");
            Register(new IdeologyBehavior(), "RegisterCourtAppeals");
            Register(new CourtAgendaBehavior(), "RegisterClientMotionDialogues");
            Register(new CourtAgendaBehavior(), "RegisterMandateDialogues");
            Register(new ElectionLobbyingBehavior(), "AddDialogues");
            Register(new CouncilAppointmentDeliberationBehavior());
            Register(new AppeasementBehavior());
            Register(new FiefDeliberationBehavior());
            Register(new PolicyDeliberationBehavior());
            Register(new ExpulsionDeliberationBehavior());

            // Native AddPlayerLine has a ninth argument, the persuasion option delegate.
            var rolls = Lines.Where(l => l.Length == 9 && l[8] != null).GroupBy(l => (string)l[2]).ToList();
            check(rolls.Count == 15, "Persuasion branches registered: " + string.Join(", ", rolls.Select(r => r.Key)));
            check(rolls.Single(r => r.Key == "council_appointment_persuasion_result").Count() == 4,
                "Four council appeals use the native persuasion minigame");
            check(Lines.Count(l => ((string)l[0]).EndsWith("_sound_court") && l.Length == 9 && l[7] != null) == 4,
                "Policy, expulsion, mandate and shared foreign motion dialogues all register the court survey and tooltip");
            foreach (var group in rolls)
            {
                var replies = Lines.Where(l => l.Length == 8 && (string)l[1] == group.Key).ToList();
                var reaction = replies.Single(l => (string)l[0] == group.Key + "_reaction");
                check(reaction[5] == null && replies.Any(l => (int)l[6] < (int)reaction[6] && group.Any(a => (string)a[1] == (string)l[2])),
                    group.Key + ": feedback has no consequences and takes priority over the next round");
                check(Lines.Count(l => l.Length == 8 && (string)l[1] == (string)reaction[2] && l[5] != null) >= 2,
                    group.Key + ": success and failure resolve after feedback");
            }

            bool exhausted = false;
            DeliberationDialogueHelper.AddFinalReaction(starter, "test", () => exhausted);
            var react = (ConversationSentence.OnConditionDelegate)Lines.Last()[4];
            check(!react(), "No reaction outside persuasion");
            var session = Blank<Persuasion>();
            var rollsMade = new List<Tuple<PersuasionOptionArgs, PersuasionOptionResult>>();
            AccessTools.Field(typeof(Persuasion), "_chosenOptions").SetValue(session, rollsMade);
            AccessTools.Field(typeof(Persuasion), "GoalValue").SetValue(session, 2f);
            AccessTools.Field(typeof(ConversationManager), "_persuasion").SetValue(null, session);
            exhausted = true;
            check(!react(), "No reaction without a roll");
            foreach (var result in new[] { PersuasionOptionResult.Success, PersuasionOptionResult.CriticalSuccess,
                PersuasionOptionResult.Failure, PersuasionOptionResult.CriticalFailure })
            {
                rollsMade.Add(Tuple.Create(Blank<PersuasionOptionArgs>(), result));
                exhausted = false;
                check(!react(), "An ongoing negotiation still uses the ordinary reply");
                exhausted = true;
                check(react() && ConversationManager.GetPersuasionIsActive(), result + ": the last roll stays visible even below the goal");
            }
            exhausted = false;
            rollsMade.Add(Tuple.Create(Blank<PersuasionOptionArgs>(), PersuasionOptionResult.Success));
            AccessTools.PropertySetter(typeof(Persuasion), "Progress").Invoke(session, new object[] { 2f });
            check(react() && ConversationManager.GetPersuasionIsActive(), "Reaching the goal early also keeps persuasion active for feedback");
        }
        finally
        {
            ConversationManager.EndPersuasion();
            Lines.Clear();
            h.UnpatchAll(h.Id);
        }
    }
}
