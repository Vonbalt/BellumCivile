using System;
using System.Reflection;
using System.Runtime.Serialization;
using BellumCivile;
using BellumCivile.Behaviors;

internal static class MarshalCampaignTests
{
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
            "Battle MilitaryVulnerability HostileRuler ForeignRival" })
        {
            var parts = group.Split(' ');
            for (int i = 1; i < parts.Length; ++i)
                check(Goal(false, parts[i]) == parts[0] && Goal(true, parts[i]) == "Defend", "Marshal motive " + parts[i]);
        }
        check(Goal(false, null) == "Battle" && Goal(true, null) == "Defend", "Unknown declaration fallback");
        int Required(string name, int count) => (int)Call(plan, "RequiredCount", Enum.Parse(goal, name), count);
        check(Required("Reclaim", 1) == 1 && Required("Reclaim", 2) == 2 && Required("Reclaim", 3) == 2
            && Required("Reclaim", 20) == 3, "Majority of disputed territory capped at three");
        check(Required("Ancestral", 1) == 1 && Required("Ancestral", 6) == 3, "Ancestral objectives respect available land");
        check(Required("Raid", 1) == 1 && Required("Raid", 5) == 2, "Raid requirement never exceeds available villages");
        int Priority(bool free, bool defending, bool occupied, float score, bool land)
            => (int)Call(plan, "Priority", free, defending, occupied, score, land);
        check(Priority(true,false,false,0,false) > Priority(false,true,true,-50,false)
            && Priority(false,true,true,0,false) > Priority(false,false,false,-25,true)
            && Priority(false,false,false,-25,false) > Priority(false,false,false,0,true), "Campaign priority");
        int Credit(int troops) => (int)Call(typeof(MarshalCampaignBehavior), "BattleCredit", troops);
        check(Credit(49) == 0 && Credit(50) == 1 && Credit(300) == 2, "Battle size bands");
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
    }
}
