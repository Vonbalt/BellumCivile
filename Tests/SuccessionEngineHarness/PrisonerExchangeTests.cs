using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using BellumCivile;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;

internal static class PrisonerExchangeTests
{
    private static readonly Dictionary<Kingdom, Hero> Leaders = new Dictionary<Kingdom, Hero>();
    private static bool Leader(Kingdom __instance, ref Hero __result)
    { __result = Leaders[__instance]; return false; }

    internal static void Run(Action<bool, string> check)
    {
        T Blank<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));
        var type = typeof(PrisonerExchangeDecision).Assembly.GetType("BellumCivile.PrisonerExchange");
        object Rule(string method, params object[] args) => AccessTools.Method(type, method).Invoke(null, args);
        double Weight(int pairs) => (double)Rule("Weight", pairs);
        check((double)Rule("VoteDay", 12d, 5d, 84d) == 17 && (double)Rule("VoteDay", 4d, 30d, 24d) == 19
            && (double)Rule("VoteDay", 4d, 0d, 24d) == 4, "Normal and short court terms leave a window for the ballot and reply");
        check(Weight(2) == 0 && Weight(3) > 0 && Weight(4) == Weight(3) && Weight(5) == Weight(3) * 1.5
            && Weight(8) == Weight(3) * 2, "Three pairs open the motion, with increased priority at five and eight");
        check((bool)Rule("WillAccept", -59, false) && !(bool)Rule("WillAccept", -60, false)
            && (bool)Rule("WillAccept", -100, true), "Hostility blocks consent unless the ruler can recover family");
        WarScoreRecord War(WarScoreConflictType kind) => new WarScoreRecord("a|b", "a", "b", 0, null, kind);
        bool Allowed(bool war, WarScoreRecord record) => (bool)Rule("CanUseRoster", war, record);
        var foreign = War(WarScoreConflictType.ForeignWar);
        check(Allowed(false, null) && Allowed(true, foreign) && !Allowed(false, foreign) && !Allowed(true, null),
            "Peacetime retention and wartime scores cannot be confused during a transition");
        check(!Allowed(true, War(WarScoreConflictType.ClaimFeud)) && !Allowed(true, War(WarScoreConflictType.CivilWar)),
            "Private and civil conflicts cannot supply exchange prisoners");
        foreach (string field in new[] { "_parleyPending", "_resolutionPending", "_terminalResolutionQueued" })
        {
            var pending = AccessTools.Field(typeof(WarScoreRecord), field);
            pending.SetValue(foreign, true);
            check(!Allowed(true, foreign) && (bool)Rule("Suspended", foreign), field + " suspends exchange");
            pending.SetValue(foreign, false);
        }
        var scores = new WarScoreBehavior();
        var batch = AccessTools.Method(typeof(WarScoreBehavior), "WithPrisonerExchange");
        var queue = AccessTools.Method(typeof(WarScoreBehavior), "QueueTerminalWarScoreResolution");
        var remove = AccessTools.Method(typeof(WarScoreRecord), "RemovePrisoner");
        var record = AccessTools.Method(typeof(WarScoreRecord), "RecordPrisoner");
        foreign.AddTickingScore(99, 100, 1);
        record.Invoke(foreign, new object[] { "ours", -2f, 25f });
        record.Invoke(foreign, new object[] { "theirs", 2f, 25f });
        Action release = () =>
        {
            remove.Invoke(foreign, new object[] { "ours", 25f });
            check(foreign.Score == 100 && !(bool)queue.Invoke(scores, new object[] { foreign, "mid-exchange" })
                && !foreign.TerminalResolutionQueued, "The first half of an exchange cannot force capitulation");
            remove.Invoke(foreign, new object[] { "theirs", 25f });
        };
        batch.Invoke(scores, new object[] { foreign, release });
        check(foreign.Score == 99 && !foreign.TerminalResolutionQueued && AccessTools.Field(typeof(WarScoreBehavior), "_exchangeWar").GetValue(scores) == null,
            "Terminal checks resume with the final custody score after both releases");

        float WeightOf(FactionType? faction, int mercy, float? score, bool family, bool friend, bool holding)
        {
            var opinion = AccessTools.Method(typeof(PrisonerExchangeDecision), "Weights").Invoke(null,
                new object[] { faction, mercy, score, family, friend, holding });
            return (float)AccessTools.Property(opinion.GetType(), "Support").GetValue(opinion);
        }
        check(WeightOf(FactionType.Liberty, 0, 0, false, false, false) == 70
            && WeightOf(FactionType.Glory, 0, 0, false, false, false) == 35, "Liberty and Glory lean in opposite directions");
        check(WeightOf(null, 0, 0, true, false, false) == 90 && WeightOf(null, 0, 0, false, true, true) == 55
            && WeightOf(null, -1, 0, false, false, false) == 40, "Kin, friendship, custody and mercy affect consent");
        check(WeightOf(null, 0, null, false, false, false) == 65 && WeightOf(null, 0, 80, false, false, false) == 38
            && WeightOf(null, 0, -80, false, false, false) == 62, "Peace and a losing war favor exchanges more than victory");

        var patch = new Harmony("bellum.tests.prisoner_exchange");
        var ticks = AccessTools.Field(typeof(CampaignTime), "TimeTicksPerDay");
        var oldTicks = ticks.GetValue(null);
        try
        {
            ticks.SetValue(null, 1000L);
            patch.Patch(AccessTools.PropertyGetter(typeof(Kingdom), "Leader"), prefix: new HarmonyMethod(typeof(PrisonerExchangeTests), nameof(Leader)));
            Hero Noble(string id)
            {
                var h = Blank<Hero>();
                h.StringId = id;
                h.CaptivityStartTime = CampaignTime.Days(id.EndsWith("5") ? 1 : 2);
                return h;
            }
            var a = Blank<Kingdom>(); a.StringId = "a";
            var b = Blank<Kingdom>(); b.StringId = "b";
            var ours = Enumerable.Range(1, 5).Select(i => Noble("a" + i)).ToArray();
            var theirs = Enumerable.Range(1, 5).Select(i => Noble("b" + i)).ToArray();
            Leaders[a] = Noble("king_a"); Leaders[b] = Noble("king_b");
            var heirA = Noble("heir_a"); var heirB = Noble("heir_b");
            object Match(IEnumerable<Hero> left, IEnumerable<Hero> right) => Rule("Match", a, b, foreign, left, right, heirA, heirB);
            List<Hero> List(object plan, string field) => (List<Hero>)AccessTools.Field(type, field).GetValue(plan);
            int Count(object plan) => List(plan, "Returning").Count;
            var original = Match(ours, theirs);
            var fewer = Match(ours.Take(3), theirs);
            check(Count(original) == 5 && Count(fewer) == 3 && List(fewer, "Released").SequenceEqual(new[] { theirs[4], theirs[0], theirs[1] }),
                "A five-to-three change releases three each, oldest first with stable ties");
            check(Count(Match(ours, theirs.Take(1))) == 1 && Count(Match(ours, Array.Empty<Hero>())) == 0,
                "One pair can finish an existing motion, none cannot");
            check(Count(Match(new[] { Leaders[a], heirA }, theirs)) == 0 && Count(Match(new[] { heirA }, new[] { Leaders[b] })) == 0,
                "Rulers and heirs never trade down or for each other");
            var ranks = Match(new[] { heirA, ours[2], Leaders[a] }, new[] { theirs[0], Leaders[b], heirB });
            check(List(ranks, "Returning").SequenceEqual(new[] { Leaders[a], heirA, ours[2] })
                && List(ranks, "Released").SequenceEqual(new[] { Leaders[b], heirB, theirs[0] }), "Rulers, heirs and nobles are matched in separate groups");
            bool Same(object next) => (bool)AccessTools.Method(type, "SameOffer").Invoke(fewer, new[] { next });
            check(Same(Match(ours.Take(3), theirs.Reverse())) && !Same(Match(ours.Skip(1).Take(3), theirs)),
                "A changed name invalidates an open offer even when the number is unchanged");

            var custody = new RetainedTreatyPrisonerBehavior();
            var index = new Dictionary<string, Hero>();
            AccessTools.Field(custody.GetType(), "_captives").SetValue(custody, index);
            var captive = ours[0];
            var lookup = AccessTools.Method(custody.GetType(), "Captive");
            Hero Read() => (Hero)lookup.Invoke(custody, new object[] { captive.StringId });
            AccessTools.Method(custody.GetType(), "OnPrisonerTaken").Invoke(custody, new object[] { null, captive });
            check(Read() == captive, "Capture updates the live prisoner index");
            AccessTools.Method(custody.GetType(), "OnHeroPrisonerReleased").Invoke(custody, new object[] { captive, null, null, null, false });
            check(Read() == null, "Release drops a captive without a world scan");
            var court = new CourtAgendaBehavior();
            var agenda = new CourtAgendaRecord { Realm = a, State = CourtAgendaState.Announced,
                ObjectiveData = new CourtObjectiveRecord { Kind = "court_prisoner_exchange" } };
            var exchange = new CourtExchangeRecord();
            AccessTools.Field(exchange.GetType(), "Target").SetValue(exchange, b);
            AccessTools.Field(agenda.GetType(), "Exchange").SetValue(agenda, exchange);
            ((List<CourtAgendaRecord>)AccessTools.Field(court.GetType(), "_agendas").GetValue(court)).Add(agenda);
            bool Exists(Kingdom x, Kingdom y) => (bool)AccessTools.Method(court.GetType(), "HasExchange").Invoke(court, new object[] { x, y });
            check(Exists(a, b) && Exists(b, a), "The first motion prevents a reciprocal motion");
            agenda.State = CourtAgendaState.Voting;
            AccessTools.Field(exchange.GetType(), "Approved").SetValue(exchange, true);
            check(Exists(b, a), "A pending foreign reply still blocks duplicate proposals");
            agenda.State = CourtAgendaState.Completed;
            check(!Exists(a, b), "A resolved exchange does not block future negotiations");
            agenda.State = CourtAgendaState.Deliberating;
            agenda.PaidInfluence = 82;
            check(agenda.SettleCancellation("exchange_no_pairs") == 82 && agenda.SettleCancellation("exchange_no_pairs") == 0,
                "Losing the last pair refunds the actual filing payment exactly once");
        }
        finally { patch.UnpatchAll(patch.Id); ticks.SetValue(null, oldTicks); Leaders.Clear(); }
    }
}
