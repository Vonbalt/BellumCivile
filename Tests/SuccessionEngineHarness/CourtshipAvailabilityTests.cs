using System;
using System.Collections.Generic;
using System.Linq;
using BellumCivile;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Conversation;
using TaleWorlds.CampaignSystem.Conversation.Persuasion;
using TaleWorlds.CampaignSystem.Party;
using Level = TaleWorlds.CampaignSystem.Romance.RomanceLevelEnum;

internal static partial class RetainerMarriageTests
{
    private static bool _courtshipWar;
    private static bool CourtshipWar(ref bool __result) { __result = _courtshipWar; return false; }

    private static void CheckCourtshipOptions(Action<bool, string> check, SpecificMarriageProposalBehavior proposal,
        Romance.RomanticState state, Hero noble)
    {
        var manager = AccessTools.Property(typeof(Campaign), "ConversationManager");
        var tracker = AccessTools.Property(typeof(Campaign), "MapTimeTracker");
        var ticks = AccessTools.Field(typeof(CampaignTime), "TimeTicksPerSeason");
        var leader = AccessTools.Field(typeof(Clan), "_leader");
        var status = AccessTools.Field(typeof(Hero), "_heroState");
        var party = AccessTools.Field(typeof(Hero), "_partyBelongedTo");
        var oldLeader = noble.Clan.Leader;
        var oldManager = manager.GetValue(Campaign.Current);
        var oldTracker = tracker.GetValue(Campaign.Current);
        var oldTicks = ticks.GetValue(null);
        int daysInWeek = CampaignTime.DaysInWeek;
        try
        {
            leader.SetValue(noble.Clan, noble.Father);
            HouseholdMembership.Invalidate(noble.Clan);
            var time = Activator.CreateInstance(tracker.PropertyType, true);
            tracker.SetValue(Campaign.Current, time);
            AccessTools.Field(tracker.PropertyType, "_numTicks").SetValue(time, (long)(_suitDay * 1000));
            ticks.SetValue(null, 21000L);

            var conversation = Blank<ConversationManager>();
            var lines = new List<ConversationSentence>();
            AccessTools.Field(typeof(ConversationManager), "_sentences").SetValue(conversation, lines);
            AccessTools.Field(typeof(ConversationManager), "stateMap").SetValue(conversation, new Dictionary<string, int>());
            manager.SetValue(Campaign.Current, conversation);
            var starter = new CampaignGameStarter(null, conversation);
            var romance = new RomanceCampaignBehavior();
            romance.OnSessionLaunched(starter);
            AccessTools.Method(typeof(SpecificMarriageProposalBehavior), "RegisterCourtship")
                .Invoke(proposal, new object[] { starter, "household" });
            var attempts = (List<PersuasionAttempt>)AccessTools.Field(typeof(RomanceCampaignBehavior),
                "_previousRomancePersuasionAttempts").GetValue(romance);
            ConversationSentence Line(string id) => lines.Single(x => x.Id == id);
            string Result(string id)
            {
                var line = Line(id);
                if (!line.OnCondition()) return "hidden";
                if (line.OnClickableCondition == null) return "native";
                return line.OnClickableCondition(out var hint) ? (hint == null ? "ready" : "stale") : hint?.GetID();
            }
            const string open = "lord_special_request_flirt", first = "hero_romance_task_pt1",
                second = "hero_romance_task_pt2", blocked = "hero_romance_task_blocked";
            state.Level = Level.Untested;
            check(Result(open) == "ready" && Result(first) == "hidden" && Result(second) == "hidden"
                && Line(open).OnConsequence.Target == romance, "The native approach remains the only opening line");
            status.SetValue(noble, Hero.CharacterStates.Prisoner);
            check(Result(open) == "BC_Marriage_CandidatePrisoner", "Captivity explains a hidden opening");
            _marriageEnabled = false;
            check(Result(open) == "hidden", "Disabling Bellum restores native courtship visibility");
            _marriageEnabled = true;
            status.SetValue(noble, Hero.CharacterStates.Active);
            _engaged = noble;
            check(Result(open) == "BC_Marriage_CandidateEngaged", "A pending offer explains the delay");
            _engaged = null;
            _barred = noble;
            check(Result(open) == "BC_Woo_Restricted", "An external veto never becomes a clickable approach");
            _barred = null;
            Ages[noble] = 15;
            check(Result(open) == "hidden", "A child is never a courtship option");
            Ages[noble] = 30;
            state.Level = Level.CourtshipStarted;
            _courtshipWar = true;
            check(Result(first) == "BC_Woo_War" && Result(blocked) == "hidden"
                && state.Level == Level.CourtshipStarted, "Viewing an interrupted courtship during war never rejects the match");
            _courtshipWar = false;
            var army = Blank<MobileParty>();
            AccessTools.PropertySetter(typeof(MobileParty), "Party").Invoke(army, new object[] { Blank<PartyBase>() });
            AccessTools.Field(typeof(MobileParty), "_army").SetValue(army, Blank<Army>());
            foreach (var member in new[] { _main, noble })
            {
                party.SetValue(member, army);
                check(Result(first) == "BC_Marriage_CandidateArmy" && Result(blocked) == "hidden"
                    && state.Level == Level.CourtshipStarted, "Military duty pauses the courtship without rejecting it");
                party.SetValue(member, null);
            }
            check(Result(first) == "ready" && Result(open) == "hidden", "The same stage resumes without a stale hint");
            state.Level = Level.CoupleDecidedThatTheyAreCompatible;
            void Attempt(float ago, PersuasionOptionResult result) =>
                attempts.Add(new PersuasionAttempt(noble, CampaignTime.Days(_suitDay - ago), null, result, 0));
            Attempt(1, PersuasionOptionResult.Success);
            check(Result(second) == "BC_Woo_NextVisit" && Result(first) == "hidden", "Native one-day boundary remains strict");
            attempts.Clear();
            Attempt(1.01f, PersuasionOptionResult.Success);
            check(Result(second) == "ready", "The second discussion unlocks after the native wait");
            state.Level = Level.FailedInPracticalities;
            Attempt(12, PersuasionOptionResult.Failure);
            check(Result(open) == "BC_Woo_RetryDays", "A rejected suit waits a season from the latest unsuccessful argument");
            attempts.Clear();
            Attempt(21, PersuasionOptionResult.CriticalFailure);
            check(Result(open) == "ready" && Line("lord_start_courtship_response_retry").OnCondition(),
                "A full season permits a native retry");
            CampaignTime.DaysInWeek = 2;
            ticks.SetValue(null, 6000L);
            attempts.Clear();
            Attempt(5.5f, PersuasionOptionResult.CriticalFailure);
            check(Result(open) == "BC_Woo_RetrySoon", "The last day of a fast-mode season has a short retry hint");
            attempts.Clear();
            Attempt(6, PersuasionOptionResult.Failure);
            check(Result(open) == "ready", "Fast mode uses its six-day season rather than a fixed twenty-one days");
            attempts.Clear();
            check(Result(open) == "ready" && Line("lord_start_courtship_response_retry").OnCondition(),
                "Old unrecorded refusals have a valid reply");
            state.Level = Level.CoupleAgreedOnMarriage;
            check(Result("bc_woo_terms") == "BC_Woo_AskHead" && Result(second) == "hidden",
                "The consenting partner directs the player to the house head");
            _conversationHero = noble.Clan.Leader;
            check(Result("bc_woo_family") == "ready", "The house head can negotiate the agreement");
            _courtshipWar = true;
            check(Result("bc_woo_family") == "BC_Woo_War" && state.Level == Level.CoupleAgreedOnMarriage,
                "War also pauses final negotiations without undoing consent");
            _courtshipWar = false;
            status.SetValue(noble, Hero.CharacterStates.Prisoner);
            check(Result("bc_woo_family") == "BC_Marriage_CandidatePrisoner",
                "The blessing remains visible while the agreed partner is captive");
        }
        finally
        {
            _courtshipWar = false;
            _marriageEnabled = true;
            _barred = _engaged = null;
            _conversationHero = noble;
            state.Level = Level.CoupleAgreedOnMarriage;
            Ages[noble] = 30;
            status.SetValue(noble, Hero.CharacterStates.Active);
            party.SetValue(noble, null);
            party.SetValue(_main, null);
            leader.SetValue(noble.Clan, oldLeader);
            HouseholdMembership.Invalidate(noble.Clan);
            ticks.SetValue(null, oldTicks);
            CampaignTime.DaysInWeek = daysInWeek;
            manager.SetValue(Campaign.Current, oldManager);
            tracker.SetValue(Campaign.Current, oldTracker);
        }
    }
}
