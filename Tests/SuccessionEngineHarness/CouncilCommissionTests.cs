using System;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using BellumCivile;
using BellumCivile.Behaviors;
using TaleWorlds.SaveSystem;

internal static class CouncilCommissionTests
{
    internal static void Run(Action<bool, string> check)
    {
        bool Near(float a, float b) => Math.Abs(a - b) < .001f;
        check(Near(PrivyCouncilBehavior.GetDailyRecovery(-1), .02f)
            && Near(PrivyCouncilBehavior.GetDailyRecovery(4), .0264f)
            && Near(PrivyCouncilBehavior.GetDailyRecovery(50), .10f)
            && Near(PrivyCouncilBehavior.GetDailyRecovery(101), .18f),
            "Daily recovery is continuous across competence and bounded at both ends");
        check(Near(7 * PrivyCouncilBehavior.WeeklyControversyScale(3), 3 * PrivyCouncilBehavior.WeeklyControversyScale(7))
            && Near(PrivyCouncilBehavior.WeeklyControversyScale(0), 1),
            "Three-day and seven-day weeks deliver the same pressure and mediation over 21 days");
        var trial = new PrivyCouncilOfficeRecord("realm", PrivyCouncilOffice.Seneschal, 0);
        float Result(float skill, float roll, CouncilAdvice advice = default)
        {
            trial.BeginWork("holder", 1, skill, roll);
            trial.Advise(advice);
            trial.ResolveWork(trial.DueDay);
            return PrivyCouncilBehavior.CommissionControversy(trial);
        }
        check(Near(Result(4, .99f), 15) && Near(Result(20, .99f), 13.2f) && Near(Result(40, .99f), 12)
            && Near(Result(60, .99f), 10.8f) && Near(Result(80, .99f), 9),
            "Assignment setbacks use the saved competence band once");
        check(Near(Result(4, .99f, CouncilAdvice.Trial), 7.5f) && Near(Result(50, .99f, CouncilAdvice.Decline), 9)
            && Near(Result(50, .99f, CouncilAdvice.Endorse), 15) && Near(Result(50, .6f), 0)
            && Near(Result(50, .2f), -8) && Near(Result(50, .2f, CouncilAdvice.Endorse), -10),
            "The scope of the commission scales rewards and penalties but limited progress stays neutral");
        check(Result(4, .99f) - 50 * PrivyCouncilBehavior.GetDailyRecovery(4) > 13,
            "A four-competence officer cannot recover from a setback before the next ordinary result");
        var spy = new CouncilBrief { Duty = "spymaster_sow_rumors", PlotId = "inbound" };
        check(spy.Title.ToString() != new CouncilBrief { Duty = "spymaster_counter_espionage" }.Title.ToString()
            && spy.Instructions().ToString().Contains("travellers"), "A real investigation takes precedence over the standing duty in the journal");
        check(new CouncilBrief { Duty = "seneschal_stockpile_provisions" }.Quantity == 20
            && new CouncilBrief { Duty = "seneschal_subsidize_infrastructure" }.Quantity == 10,
            "Old accepted deliveries retain their original quantities");
        check(Chaplaincy.DevotionAward(1, 14) == 1 && Chaplaincy.DevotionAward(1, 28) == 1
            && Chaplaincy.DevotionAward(.25f, 28) == 1 && Chaplaincy.DevotionAward(1.25f, 28) == 2
            && Chaplaincy.DevotionAward(1, 13) == 0, "Devotion awards follow work days, including trial and endorsement");
        foreach (var type in new[] { typeof(CouncilBrief), typeof(CouncilErrandQuest), typeof(PrivyCouncilOfficeRecord) })
        {
            var fields = type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            var ids = fields.SelectMany(f => f.GetCustomAttributesData().Where(a => a.AttributeType == typeof(SaveableFieldAttribute)))
                .Select(a => Convert.ToInt32(a.ConstructorArguments[0].Value)).Distinct();
            check(fields.Length == ids.Count(), "Persisted fields have individual IDs: " + type.Name);
        }
        check(Near(PrivyCouncilOfficeRecord.TaskChance(0), .10f) && Near(PrivyCouncilOfficeRecord.TaskChance(50), .35f)
            && Near(PrivyCouncilOfficeRecord.TaskChance(100), .60f), "Competence increases the chance of personal service");
        for (int clue = 0; clue < 3; clue++)
        {
            var accounts = Enumerable.Range(0, 3).Select(i => PrivyCouncilBehavior.Testimony(clue, 0, i).ToString()).ToList();
            check(accounts.Distinct().Count() == 3 && Enumerable.Range(0, 3).All(s =>
                Enumerable.Range(0, 3).Single(i => PrivyCouncilBehavior.Testimony(clue, s, i).ToString() == accounts[0]) == s),
                "Exactly one suspect has the matching account for clue " + clue);
        }
        foreach (var office in new[] { PrivyCouncilOffice.Marshal, PrivyCouncilOffice.Chancellor, PrivyCouncilOffice.Seneschal, PrivyCouncilOffice.Spymaster })
            foreach (var duty in PrivyCouncilAssignmentRegistry.GetAssignments(office).Where(d => !d.Id.EndsWith("_none")))
                check(CouncilIncidentRegistry.GetEligibleDefinitions(office, duty.Id).Count == 3, "Three petitions: " + duty.Id);
        var seat = new PrivyCouncilOfficeRecord("realm", PrivyCouncilOffice.Seneschal, 0);
        seat.Appoint("house", 1);
        seat.SetAssignment("seneschal_restore_order", 2);
        check(PrivyCouncilBehavior.DistressPressure(3, 6) == 3 && Near(PrivyCouncilBehavior.DistressPressure(3, 60), .3f)
            && PrivyCouncilBehavior.DistressPressure(1, 1) == 1, "Pressure respects realm size and small-realm floor");
        check(!seat.RecordProsperity("a|b", 100) && !seat.RecordProsperity("a|c", 60)
            && seat.RecordProsperity("a|c", 55), "Only equivalent holdings count toward decline");
        seat.ChangeControversy(3, "hunger", 4);
        seat.RecordPressure(3, "hunger");
        seat.ChangeControversy(-.2f, "competent administration", 6);
        seat.ChangeControversy(2, "other", 7);
        seat.CloseWeek();
        check(seat.PreviousPressure == 3 && Near(seat.PreviousRecovery, -.2f) && Near(seat.PreviousEvents, 2),
            "Pressure, actual recovery and events are counted separately");
        check(PrivyCouncilOfficeRecord.DaysToPrepare(0) == 20 && PrivyCouncilOfficeRecord.DaysToPrepare(100) == 10,
            "Competence controls preparation duration");
        seat.BeginWork("holder", 20, 50, .95f);
        check(seat.Benefit == 0 && seat.DueDay == 35 && !seat.CheckPetition(27) && seat.CheckPetition(28),
            "Halfway intervention window and no early effects");
        seat.MarkPetitionChecked();
        seat.Advise(CouncilAdvice.Endorse);
        seat.ReportTask(true);
        seat.PauseWork(30, true);
        var restored = (PrivyCouncilOfficeRecord)FormatterServices.GetUninitializedObject(typeof(PrivyCouncilOfficeRecord));
        foreach (var field in typeof(PrivyCouncilOfficeRecord).GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
            .Where(x => x.IsDefined(typeof(SaveableFieldAttribute), false))) field.SetValue(restored, field.GetValue(seat));
        restored.PauseWork(43, false);
        check(restored.DueDay == 48 && restored.Effort == 1 && restored.Officer == "holder" && !restored.CheckPetition(44)
            && restored.Serial == seat.Serial, "Saved fields preserve paused work and intervention identity");
        restored.ResolveWork(48);
        restored.ResolveWork(50);
        check(restored.Stage == CommissionStage.Limited && restored.DueDay == 78 && restored.Benefit == .625f,
            "Personal success prevents failure, no second resolution, petition scales benefit");
        restored.BeginWork("holder", 90, 50, .85f);
        restored.ResolveWork(105);
        check(restored.Benefit == 0 && restored.Setback == 1 && restored.Effort == 0, "No inherited task credit on next undertaking");
        restored.Vacate(106);
        check(restored.Stage == CommissionStage.Standing && restored.Officer == null, "Vacancy clears timed work");
        foreach (int skill in new[] { 0, 20, 50, 70, 100 })
        {
            int won = 0, failed = 0;
            for (int i = 0; i < 10000; i++)
            {
                seat.BeginWork("holder", 20, skill, (i + .5f) / 10000f);
                seat.ResolveWork(50);
                if (seat.Stage == CommissionStage.Success) won++;
                if (seat.Stage == CommissionStage.Setback) failed++;
            }
            check(won == skill * 100 && failed == (100 - skill) * (100 - skill), "Outcome distribution: " + skill);
        }
    }
}
