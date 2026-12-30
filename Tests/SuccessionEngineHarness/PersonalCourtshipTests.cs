using System;
using System.Linq;
using BellumCivile;
using BellumCivile.Behaviors;
using BellumCivile.Patches;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Conversation;
using TaleWorlds.CampaignSystem.Conversation.Persuasion;
using Level = TaleWorlds.CampaignSystem.Romance.RomanceLevelEnum;
using Proposal = BellumCivile.Behaviors.SpecificMarriageProposalBehavior;

internal static partial class RetainerMarriageTests
{
    private static float _personal;
    private static bool Personal(ref float __result) { __result = _personal; return false; }
    private static bool _notified;
    private static bool WeddingNotice(bool __2) { _notified = __2; return false; }
    private static float _suitDay;
    private static bool SuitTime(ref CampaignTime __result) { __result = CampaignTime.Days(_suitDay); return false; }

    private static void CheckSuitDates(Action<bool, string> check, Harmony h, Proposal proposal, Hero bride, Hero born, Hero noble)
    {
        var ticks = AccessTools.Field(typeof(CampaignTime), "TimeTicksPerDay");
        object old = ticks.GetValue(null);
        int weeks = CampaignTime.WeeksInSeason, days = CampaignTime.DaysInWeek;
        var campaignRomance = AccessTools.Field(typeof(Campaign), "<Romance>k__BackingField");
        var before = campaignRomance.GetValue(Campaign.Current);
        try
        {
            ticks.SetValue(null, 1000L);
            CampaignTime.WeeksInSeason = 3;
            CampaignTime.DaysInWeek = 7;
            campaignRomance.SetValue(Campaign.Current, new Romance());
            h.Patch(AccessTools.PropertyGetter(typeof(CampaignTime), "Now"), prefix: new HarmonyMethod(typeof(RetainerMarriageTests), nameof(SuitTime)));
            _suitDay = 120;
            object Call(string name, params object[] args) => AccessTools.Method(typeof(Proposal), name).Invoke(proposal, args);
            double Service(Hero member) => (double)Call("ServiceDays", member);
            float Interest(Hero partner) => (float)Call("CourtshipInterest", partner, 95);
            Call("IndexHousehold");
            check(Service(bride) == 50 && Service(born) == 50, "An existing adult servant gets the minimum credit on upgrade");
            Call("LeaveService", bride);
            Call("EnterService", bride);
            _suitDay += 49;
            Call("EnterService", bride);
            check(Service(bride) == 49 && Service(born) == 99, "Rehiring resets only that companion; duplicate events do not reset service");
            var state = new Romance.RomanticState { Person1 = noble, Person2 = _main, Level = Level.FailedInCompatibility };
            Romance.RomanticStateList.Add(state);
            proposal.RecordRebuff(noble, false);
            check(Interest(noble) == -5, "An ordinary refusal costs five points");
            proposal.RecordRebuff(noble, true);
            var store = new CrownPlayerDepartureTests.Store();
            proposal.SyncData(store);
            store.IsLoading = true;
            proposal = new Proposal();
            proposal.SyncData(store);
            _suitDay++;
            Call("IndexHousehold");
            check(Service(bride) == 50 && Interest(noble) == -10 && Interest(born) == 0,
                "A critical refusal replaces the first penalty, persists alongside service, and affects only this pair");
            _suitDay += 20;
            check(Interest(noble) == 0, "The refusal expires at the turn of one season");
            state.Level = Level.CoupleAgreedOnMarriage;
            _conversationHero = noble.Clan.Leader;
            check(Interest(noble) == 15 && (Hero)Call("CourtshipPartner", false) == noble,
                "The current family head can discuss the exact completed courtship");
            var native = new RomanceCampaignBehavior();
            var final = AccessTools.Method(typeof(RomanceCampaignBehavior), "conversation_finalize_courtship_for_other_on_condition");
            check(!(bool)final.Invoke(native, null), "There is no second, unpriced vanilla shortcut");
            _marriageEnabled = false;
            check(Interest(noble) == 0 && Call("CourtshipPartner", false) == null && (bool)final.Invoke(native, null),
                "Disabling the overhaul restores the native final barter");
            _marriageEnabled = true;
            _conversationHero = noble;
            CheckCourtshipOptions(check, proposal, state, noble);
            var leader = AccessTools.Field(typeof(Clan), "_leader");
            var former = noble.Clan.Leader;
            leader.SetValue(noble.Clan, noble);
            HouseholdMembership.Invalidate(noble.Clan);
            try
            {
                var court = AccessTools.Method(typeof(RomanceCampaignBehavior), "MarriageCourtshipPossibility");
                check((bool)court.Invoke(native, new object[] { _main, noble }) && (Hero)Call("CourtshipPartner", true) == noble
                    && !Campaign.Current.Models.MarriageModel.IsCoupleSuitableForMarriage(_main, noble),
                    "A noble becoming clan head preserves personal courtship but cannot bypass the separate-household agreement");
                _barred = noble;
                check(!(bool)court.Invoke(native, new object[] { _main, noble }), "Courtship between leaders still respects a quest veto");
            }
            finally
            {
                _barred = null;
                leader.SetValue(noble.Clan, former);
                HouseholdMembership.Invalidate(noble.Clan);
            }
            _conversationHero = bride;
            _personal = 10;
            Call("OpenHouseholdTalk");
            var argument = Blank<PersuasionOptionArgs>();
            AccessTools.Field(typeof(Proposal), "_appeals").SetValue(proposal, new[] { argument });
            var session = Blank<Persuasion>();
            var choices = new System.Collections.Generic.List<Tuple<PersuasionOptionArgs, PersuasionOptionResult>>
                { Tuple.Create(argument, PersuasionOptionResult.Success) };
            AccessTools.Field(typeof(Persuasion), "_chosenOptions").SetValue(session, choices);
            AccessTools.Field(typeof(Persuasion), "GoalValue").SetValue(session, 2f);
            AccessTools.Field(typeof(ConversationManager), "_persuasion").SetValue(null, session);
            _personal = 50;
            check(!(bool)Call("HasConsent"), "High relations alone cannot bypass persuasion");
            AccessTools.PropertySetter(typeof(Persuasion), "Progress").Invoke(session, new object[] { 2f });
            _personal = 10;
            check(!(bool)Call("HasConsent"), "Persuasion alone cannot force an early match with weak relations");
            _personal = 30;
            check((bool)Call("HasConsent"), "Goodwill and successful persuasion together permit consent");
            Call("AcceptHouseholdSuit");
            check(!ConversationManager.GetPersuasionIsActive() && _main.Spouse == null && bride.CompanionOf == _player,
                "Consent ends persuasion without charging or marrying before the final confirmation");
            Call("EndHouseholdTalk");
        }
        finally
        {
            _marriageEnabled = true;
            ConversationManager.EndPersuasion();
            _conversationHero = null;
            campaignRomance.SetValue(Campaign.Current, before);
            CampaignTime.DaysInWeek = days;
            CampaignTime.WeeksInSeason = weeks;
            ticks.SetValue(null, old);
            h.Unpatch(AccessTools.PropertyGetter(typeof(CampaignTime), "Now"), HarmonyPatchType.Prefix, h.Id);
        }
    }

    private static void CheckCourtship(Action<bool, string> check, Harmony h, Proposal proposal, Hero bride, Hero born, Hero noble)
    {
        check(h.CreateClassProcessor(typeof(PersonalCourtshipPatches)).Patch().Count >= 5,
            "The installed RomanceCampaignBehavior binds the Bellum courtship hooks");
        check(Proposal.InterestFor(Level.CoupleDecidedThatTheyAreCompatible, 95, 0) == 5
            && Proposal.InterestFor(Level.CoupleAgreedOnMarriage, 95, -10) == 15
            && Proposal.InterestFor(Level.CoupleAgreedOnMarriage, 190, 0) == 15
            && Proposal.InterestFor(Level.CoupleAgreedOnMarriage, 38, 0) == 6,
            "Courtship stages replace rather than stack and scale down at low thresholds");
        check(Proposal.InterestFor(Level.FailedInCompatibility, 95, -5) == -5
            && Proposal.InterestFor(Level.FailedInPracticalities, 95, -10) == -10
            && Proposal.InterestFor(Level.FailedInPracticalities, 95, 0) == 0
            && Proposal.InterestFor(Level.Untested, 95, -10) == 0, "Only recent personal refusals count against the suit");
        check(Proposal.HouseholdInterest(100, 49.99, true) == 0 && Proposal.HouseholdInterest(9, 150, true) == 0
            && Proposal.HouseholdInterest(10, 50, false) < Proposal.HouseholdConsent
            && Proposal.HouseholdInterest(30, 50, false) == Proposal.HouseholdConsent
            && Proposal.HouseholdInterest(10, 100, true) == Proposal.HouseholdConsent
            && Proposal.HouseholdInterest(10, 150, false) == Proposal.HouseholdConsent
            && Proposal.HouseholdInterest(100, 300, false) == 100,
            "The personal proposal respects both minimums, service progression and capped goodwill");
        check(Enumerable.Range(0, 8).Select(HouseholdWedding.Cost).SequenceEqual(new[] { 0, 2, 5, 10, 15, 20, 25, 25 }),
            "A commoner wedding has a bounded tier cost");
        var stories = new[] { ("empire", 12), ("sturgia", 10), ("battania", 10), ("vlandia", 13), ("aserai", 11), ("khuzait", 11) }
            .SelectMany(pair => Enumerable.Range(0, pair.Item2).Select(i => pair.Item1 + "_" + i))
            .Concat(new[] { "vlandia_0n", "empire_0n", "aserai_0n" })
            .Concat(Enumerable.Range(0, 8).Select(i => "nord_" + i + "n"))
            .Select(id => CompanionStories.Story("spc_wanderer_" + id)).ToList();
        check(stories.All(s => s != null) && stories.Distinct().Count() == 78 && CompanionStories.Story("custom_sturgia_8") == null,
            "All base and naval stories have distinct replies; custom templates use the fallback");

        HouseholdMembership.Invalidate(_player);
        var model = Campaign.Current.Models.MarriageModel;
        var can = AccessTools.Method(typeof(Proposal), "CanWooAtHome");
        bool CanAsk(Hero hero) => (bool)can.Invoke(null, new object[] { hero });
        var match = AccessTools.Method(typeof(Proposal), "IsHouseholdMatch");
        bool Visible(Hero hero) => (bool)match.Invoke(null, new object[] { hero });
        var clickable = AccessTools.Method(typeof(Proposal), "HouseholdTalkHint");
        object[] hint = { null };
        h.Patch(AccessTools.Method(typeof(Hero), "GetRelationWithPlayer"), prefix: new HarmonyMethod(typeof(RetainerMarriageTests), nameof(Personal)));
        CheckSuitDates(check, h, proposal, bride, born, noble);
        foreach (Hero partner in new[] { bride, born })
        {
            _conversationHero = partner;
            _personal = 9;
            check(Visible(partner) && !CanAsk(partner) && !(bool)clickable.Invoke(null, hint)
                && hint[0]?.ToString().Contains("10") == true && hint[0].ToString().Contains(partner.StringId),
                "At 9 relation the proposal stays visible but explains the minimum for " + partner.StringId);
            _personal = 10;
            check(Visible(partner) && CanAsk(partner) && (bool)clickable.Invoke(null, hint) && hint[0] == null,
                "At 10 relation the proposal opens without a stale warning for " + partner.StringId);
        }
        _conversationHero = null;
        _marriageEnabled = false;
        check(!Visible(bride) && !CanAsk(bride), "Turning the marriage overhaul off hides household proposals");
        _marriageEnabled = true;
        _barred = bride;
        check(!Visible(bride) && !CanAsk(bride) && !HouseholdWedding.Celebrate(_main, bride), "The quest veto still hides the proposal and prevents the wedding");
        _barred = null;
        check(!model.IsCoupleSuitableForMarriage(_main, bride), "No permanent exemption for a companion");
        using (new HouseholdWedding(_main, bride))
            check(model.IsCoupleSuitableForMarriage(bride, _main) && !model.IsCoupleSuitableForMarriage(_main, born),
                "A personal proposal admits only the selected couple");
        int slots = _player.Companions.Count;
        _removedAs = null;
        _notified = false;
        var hook = AccessTools.Method(typeof(CampaignEventDispatcher), "OnBeforeHeroesMarried");
        h.Unpatch(hook, HarmonyPatchType.Prefix, h.Id);
        h.Patch(hook, prefix: new HarmonyMethod(typeof(RetainerMarriageTests), nameof(WeddingNotice)));
        check(HouseholdWedding.Celebrate(_main, bride) && _notified && _main.Spouse == bride && bride.Spouse == _main,
            "A native same-household marriage dispatches its wedding notification");
        check(_player.Companions.Count == slots - 1 && bride.Clan == _player && bride.CompanionOf == null
            && _player.AliveLords.Count(x => x == bride) == 1 && bride.IsLord && HouseholdMembership.IsFamily(bride)
            && _removedAs == RemoveCompanionAction.RemoveCompanionDetail.ByTurningToLord
            && !HouseholdWedding.Celebrate(_main, bride), "One family entry, one free slot and no second wedding");
    }
}
