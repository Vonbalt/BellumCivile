using System;
using System.Reflection;
using System.Collections.Generic;
using System.Collections;
using TaleWorlds.CampaignSystem;
using System.Runtime.Serialization;
using BellumCivile;
using BellumCivile.Behaviors;

internal static class MarshalCampaignTests
{
    internal sealed class Store : IDataStore
    {
        internal readonly Dictionary<string, object> Values = new Dictionary<string, object>();
        public bool IsLoading { get; set; }
        public bool IsSaving => !IsLoading;
        public bool SyncData<T>(string key, ref T value)
        {
            if (IsLoading)
            {
                if (!Values.TryGetValue(key, out var saved)) return false;
                value = (T)saved;
            }
            else Values[key] = value;
            return true;
        }
    }

    internal static void Run(Action<bool, string> check)
    {
        var quest = typeof(MarshalCampaignQuest);
        foreach (string invalid in new[] { "unknown", "0", "Marshal,Chancellor" })
            check(CheatCommands.AppointCouncil(new System.Collections.Generic.List<string> { invalid })
                .StartsWith("Usage:"), "Reject invalid council office: " + invalid);
        var plan = quest.Assembly.GetType("BellumCivile.Behaviors.MarshalCampaignPlan", true);
        var motive = quest.Assembly.GetType("BellumCivile.WarPeace.WarTargetMotiveType", true);
        var goal = quest.Assembly.GetType("BellumCivile.Behaviors.MarshalGoal", true);
        var task = quest.GetNestedType("TaskKind", BindingFlags.NonPublic);
        object Call(Type type, string method, params object[] args)
            => type.GetMethod(method, BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, args);
        string Goal(bool defender, string name) => Call(plan, "GoalFor", defender,
            name == null ? null : Enum.Parse(motive, name)).ToString();
        foreach (string group in new [] {
            "Reclaim StrongClaim WeakClaim DeJureReclamation",
            "Take LocalLandFrontier RealmLandFrontier LocalMaritimeFrontier RealmMaritimeReach RichFrontierPrize",
            "Ancestral CulturalUnification", "Raid RealmPlunderOpportunity", "Liberation Liberation",
            "Sanctuary HolySiteRecovery WarAgainstHeresy ReligiousEnmity",
            "Battle MilitaryVulnerability HostileRuler ForeignRival" })
        {
            var parts = group.Split(' ');
            for (int i = 1; i < parts.Length; ++i)
                check(Goal(false, parts[i]) == parts[0] && Goal(true, parts[i]) == "Defend", "Marshal motive " + parts[i]);
        }
        check(Goal(false, null) == "Battle" && Goal(true, null) == "Defend", "Unknown declaration fallback");
        foreach (bool punitive in new[] { false, true })
        {
            var war = new WarScoreRecord("a|b", punitive ? "a" : "b", punitive ? "b" : "a", 1, null);
            typeof(WarScoreRecord).GetMethod("RecordClientWar", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(war, new object[] { "a", "b", punitive });
            string Campaign(string realm) => Call(plan, "CampaignGoal", war, realm, null).ToString();
            check(Campaign("a") == (punitive ? "Punish" : "Restore") && Campaign("b") == (punitive ? "Defend" : "Liberation"),
                "Marshal objectives for both sides, punitive=" + punitive);
            int Price(WarScoreRecord record, string from, string to, int price) =>
                (int)typeof(WarScoreRecord).GetMethod("ClientageCost", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(record, new object[] { to, from, price });
            check(Price(war, "b", "a", 45) == 45 && Price(war, "b", "a", 80) == 80 && Price(war, "b", "a", 135) == 80,
                "Restore clientage caps rather than replaces the normal price");
            check(Price(war, "a", "b", 135) == 135 && Price(war, "c", "a", 135) == 135
                && Price(new WarScoreRecord("a|b", "a", "b", 50, null), "b", "a", 135) == 135,
                "No discount for reverse, unrelated or later wars");
        }
        var zealous = new PoliticalTraits { Observance = 3, Severity = 1 };
        check(PoliticalContextBehavior.ChooseTreatment(default, 0, 0, false, 0) == SanctuaryOrder.Hold &&
            PoliticalContextBehavior.ChooseTreatment(zealous, 1, -1, true, 0) == SanctuaryOrder.Protect &&
            PoliticalContextBehavior.ChooseTreatment(zealous, 0, 0, false, .8f) == SanctuaryOrder.Profane &&
            PoliticalContextBehavior.ChooseTreatment(new PoliticalTraits { Plunder = 2 }, 0, 0, false, 0) == SanctuaryOrder.Sack,
            "The ruler's personality changes sanctuary orders; mercy takes precedence over zeal and greed");
        check(MarshalCampaignQuest.DeedCredit(SanctuaryOrder.Protect, "respect", false) == SanctuaryDeed.Obeyed &&
            MarshalCampaignQuest.DeedCredit(SanctuaryOrder.Sack, "sack", false) == SanctuaryDeed.Obeyed &&
            MarshalCampaignQuest.DeedCredit(SanctuaryOrder.Sack, "profane", true) == SanctuaryDeed.Obeyed &&
            MarshalCampaignQuest.DeedCredit(SanctuaryOrder.Profane, "profane", true) == SanctuaryDeed.Obeyed &&
            MarshalCampaignQuest.DeedCredit(SanctuaryOrder.Profane, "sack", true) == SanctuaryDeed.Disobeyed &&
            MarshalCampaignQuest.DeedCredit(SanctuaryOrder.Profane, "sack", false) == SanctuaryDeed.Overruled &&
            MarshalCampaignQuest.DeedCredit(SanctuaryOrder.Protect, "other", true) == SanctuaryDeed.Pending,
            "Only the Marshal's own contrary choice is disobedience; unknown events are ignored");
        int Required(string name, int count) => (int)Call(plan, "RequiredCount", Enum.Parse(goal, name), count);
        check(Required("Reclaim", 1) == 1 && Required("Reclaim", 2) == 2 && Required("Reclaim", 3) == 2
            && Required("Reclaim", 20) == 3, "Majority of disputed territory capped at three");
        check(Required("Ancestral", 1) == 1 && Required("Ancestral", 6) == 3, "Ancestral objectives respect available land");
        check(Required("Raid", 1) == 1 && Required("Raid", 5) == 5, "Plunder requires the entire region");
        int Count(int n) => (int)Call(plan, "Occupations", n);
        check(Count(1) == 1 && Count(2) == 1 && Count(3) == 2 && Count(4) == 2 && Count(5) == 3 && Count(18) == 3,
            "Independence scales to three objectives");
        int[] Weights(FactionType kind, int mercy = 0, bool busy = false) =>
            (int[])Call(plan, "Weights", kind, mercy, 0, 0, 0, busy);
        check(Weights(FactionType.InstallRuler)[0] == 70 && Weights(FactionType.Independence)[1] == 65
            && Weights(FactionType.Abdication)[2] == 45 && Weights(FactionType.CrownTitleClaim)[4] == 65,
            "Cause determines preferred objective");
        check(Weights(FactionType.Abdication, 1)[2] == 0 && Weights(FactionType.Abdication, -1)[2] == 90
            && Weights(FactionType.Abdication, 0, true)[3] < 25, "Mercy, cruelty and competing personal duties");
        int Urgency(string name, bool royal = false) => (int)Call(quest, "Urgency", Enum.Parse(task, name), royal);
        check(Urgency("Rescue", true) > Urgency("Relief") && Urgency("Relief") > Urgency("Recovery")
            && Urgency("Recovery") > Urgency("Rescue") && Urgency("Rescue") > Urgency("Battle")
            && Urgency("Battle") > Urgency("Raid"), "Cross-front urgency");
        bool Major(int troops) => (bool)Call(typeof(MarshalCampaignBehavior), "MajorEngagement", troops);
        check(!Major(199) && Major(200) && Major(1000), "Major engagement begins at 200 enemies");
        int Rank(bool ruler, bool heir, bool family) => (int)Call(quest, "RescuePriority", ruler, heir, family);
        check(Rank(true,false,true) > Rank(false,true,true) && Rank(false,true,true) > Rank(false,false,true)
            && Rank(false,false,true) > Rank(false,false,false) && Rank(false,false,false) == 0,
            "Rescue priority: sovereign, heir, ruling family, then any noble");
        string Task(string skip, bool siege, bool lost, bool captive, float battles, float raids)
            => Call(quest, "SelectTask", Enum.Parse(task, skip), siege, lost, captive, battles, raids).ToString();
        check(Task("None",true,true,true,-25,-10) == "Relief", "Relief takes priority");
        check(Task("Relief",true,true,true,-25,-10) == "Recovery", "Avoid immediate repeat orders");
        check(Task("None",false,false,true,-25,-10) == "Rescue", "Rescue before retaliation");
        check(Task("None",false,false,false,-20,-10) == "Battle", "Battle trigger");
        check(Task("None",false,false,false,-19,-10) == "Raid", "Raid trigger");
        check(Task("None",false,false,false,-19,-9) == "None", "No task when ahead of thresholds");
        var empty = (MarshalCampaignQuest)FormatterServices.GetUninitializedObject(quest);
        check(empty.IsSpecialQuest && empty.IsRemainingTimeHidden, "Standalone campaign quest survives native issue check without a fixed expiry");
        const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
        var store = new Store { IsLoading = true };
        var scheduler = new MarshalCampaignBehavior();
        var first = new WarScoreRecord("a|b", "a", "b", 1, null);
        store.Values["BC_MarshalPendingWar"] = first;
        store.Values["BC_MarshalIssueDay"] = 5d;
        scheduler.SyncData(store);
        var schedulerType = scheduler.GetType();
        IList Fronts(MarshalCampaignBehavior instance) => (IList)schedulerType.GetField("_fronts", fields).GetValue(instance);
        var fronts = Fronts(scheduler);
        object Next(double day) => schedulerType.GetMethod("NextLetter", fields).Invoke(scheduler, new object[] { day });
        bool Review(double day) => (bool)schedulerType.GetMethod("ReviewDue", fields).Invoke(scheduler, new object[] { day });
        check(fronts.Count == 1 && Next(4) == null && Next(5) == fronts[0], "Legacy messenger retains arrival day");
        var entry = fronts[0].GetType();
        var second = Activator.CreateInstance(entry, true);
        entry.GetField("War", fields).SetValue(second, new WarScoreRecord("a|c", "c", "a", 1, null, WarScoreConflictType.CivilWar));
        entry.GetField("Arrival", fields).SetValue(second, 3d);
        fronts.Add(second);
        check(Next(5) == second && !Review(5), "Earliest letter first without choosing one war over another");
        entry.GetField("Quest", fields).SetValue(second, empty);
        check(Next(5) == fronts[0] && Review(5), "An issued campaign leaves the other messenger pending");
        quest.GetField("_task", fields).SetValue(empty, (int)Enum.Parse(task, "Battle"));
        check(!Review(5), "One outstanding assignment blocks another across all fronts");
        quest.GetField("_task", fields).SetValue(empty, 0);
        store.IsLoading = false;
        scheduler.SyncData(store);
        store.IsLoading = true;
        scheduler = new MarshalCampaignBehavior();
        scheduler.SyncData(store);
        check(Fronts(scheduler).Count == 2 && Next(5) == fronts[0], "Multiple saved entries supersede legacy data");
        var otherQuest = (MarshalCampaignQuest)FormatterServices.GetUninitializedObject(quest);
        entry.GetField("Quest", fields).SetValue(fronts[0], otherQuest);
        quest.GetField("LetterDay", fields).SetValue(empty, 8d);
        check(Next(7) == null && Next(8) == second && Review(8), "Only the settled campaign receives a verdict");
        Fronts(scheduler).Remove(Next(8));
        check(Fronts(scheduler).Count == 1 && entry.GetField("Quest", fields).GetValue(Fronts(scheduler)[0]) == otherQuest
            && Next(9) == null && Review(9), "Delivering a verdict preserves the other active campaign");
        quest.GetField("LetterDay", fields).SetValue(empty, 0d);
        store.Values.Clear();
        store.Values["BC_MarshalQuest"] = empty;
        scheduler = new MarshalCampaignBehavior();
        scheduler.SyncData(store);
        check(Fronts(scheduler).Count == 1 && entry.GetField("Quest", fields).GetValue(Fronts(scheduler)[0]) == empty,
            "Old issued quest keeps its saved progress");
        var entries = quest.BaseType.GetField("_journalEntries", fields);
        entries.SetValue(empty, Activator.CreateInstance(entries.FieldType));
        void Set(string field, object value) => quest.GetField(field, fields).SetValue(empty, value);
        object Act(string method, params object[] values) => quest.GetMethod(method, fields).Invoke(empty, values);
        Set("_goal", (int)Enum.Parse(goal, "Capture"));
        Set("_required", 1);
        Act("Captured");
        Act("Captured");
        check((int)Act("Progress") == 1, "Repeated captures only credit the rebel leader once");
        Set("_credit", 0);
        foreach (string name in new[] { "Restore", "Liberation" })
        {
            Set("_goal", (int)Enum.Parse(goal, name));
            Set("Successful", true);
            check((int)Act("Progress") == 0, name + " remains pending during hostilities");
            Set("LetterDay", 100d);
            check((int)Act("Progress") == 1, name + " credits the final settlement");
            Set("LetterDay", 0d);
        }
        Set("_goal", (int)Enum.Parse(goal, "Battle"));
        Set("_required", Required("Battle", 0));
        foreach (int size in new[] { 199, 200, 900 })
            if (Major(size)) Act("Victory");
        check((int)Act("Progress") == 2, "A great host still counts only once");
        Act("Victory");
        check((int)Act("Progress") == 3, "Three engagements complete the campaign");
        Set("_task", (int)Enum.Parse(task, "Battle"));
        check((int)quest.GetProperty("TaskCount", fields).GetValue(empty) == 1, "Secondary battle requires one engagement");
        Set("_task", 0);
        Set("_goal", (int)Enum.Parse(goal, "Raid"));
        Set("_credit", 0);
        Set("_targets", new System.Collections.Generic.List<string> { "a", "b", "c" });
        Set("_raided", new System.Collections.Generic.List<string>());
        Act("Raid", "a", false);
        Act("Raid", "a", true);
        Act("Raid", "elsewhere", false);
        check((int)Act("Progress") == 1, "Realm raids count once per designated village");
        var site = FormatterServices.GetUninitializedObject(typeof(TaleWorlds.CampaignSystem.Settlements.Settlement));
        Set("_plunderSite", site);
        var aftermath = typeof(TaleWorlds.CampaignSystem.Actions.SiegeAftermathAction.SiegeAftermath);
        Act("Plunder", site, Enum.Parse(aftermath, "ShowMercy"), false);
        check((int)Act("Progress") == 1, "Another lord's mercy does not complete plunder");
        foreach (var choice in new[] { "Pillage", "Devastate" })
        {
            Set("_credit", 1);
            Act("Plunder", site, Enum.Parse(aftermath, choice), false);
            check((int)Act("Progress") == 3, "Realm capture with " + choice + " completes plunder");
        }
        TaleWorlds.CampaignSystem.Hero HeroStub() => (TaleWorlds.CampaignSystem.Hero)
            FormatterServices.GetUninitializedObject(typeof(TaleWorlds.CampaignSystem.Hero));
        var captive = HeroStub();
        var other = HeroStub();
        Set("_captive", captive);
        check((bool)Act("RescueTarget", captive) && !(bool)Act("RescueTarget", other), "Named rescue accepts only the designated captive");
        Set("Marshal", captive);
        check(!(bool)Act("RescueAvailable"), "An ineligible named target invalidates the order");
        Set("_captive", null);
        Set("_rescuable", new System.Collections.Generic.List<TaleWorlds.CampaignSystem.Hero> { captive });
        check((bool)Act("RescueTarget", captive) && !(bool)Act("RescueTarget", other), "General rescue only credits tracked captives");
        check(!(bool)Act("RescueAvailable") && !(bool)Act("RescueTarget", captive), "No eligible captives left invalidates the general order");
    }
}
