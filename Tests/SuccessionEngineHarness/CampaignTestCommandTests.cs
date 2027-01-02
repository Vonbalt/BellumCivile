using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using BellumCivile;
using TaleWorlds.CampaignSystem;

internal static class CampaignTestCommandTests
{
    internal static void Run(Action<bool, string> check)
    {
        var methods = typeof(CheatCommands).GetMethods(BindingFlags.Public | BindingFlags.Static);
        foreach (string command in new[] { "queue_parley", "hostage_pact", "royal_order", "grant_lordship" })
        {
            var method = methods.Single(m => m.CustomAttributes.Any(a => a.AttributeType.Name.StartsWith("CommandLineArgumentFunction")
                && a.ConstructorArguments[0].Value.Equals(command) && a.ConstructorArguments[1].Value.Equals("civilwars")));
            check(method.ReturnType == typeof(string) && method.GetParameters().Single().ParameterType == typeof(List<string>)
                && (string)method.Invoke(null, new object[] { null }) == "Load a campaign first.",
                command + " is registered once and fails safely outside a campaign");
        }
        foreach (string input in new[] { "Western Empire | Southern Empire 7", "Western Empire|Southern Empire|7",
            "Western Empire | Southern Empire" })
        {
            check(CheatCommands.TryTimedPair(input.Split(' ').ToList(), 3, out var a, out var b, out int days)
                && a == "Western Empire" && b == "Southern Empire" && days == (input.EndsWith("7") ? 7 : 3),
                "Parses multiword realms and duration: " + input);
        }
        foreach (string input in new[] { "", "a", "|b", "a||2", "a|b|2|4", "a|b 0", "a|b -1", "a|b 1001",
            "a|b 2.5", "a|b 999999999999999999999", "a|b|two" })
            check(!CheatCommands.TryTimedPair(new List<string> { input }, 3, out _, out _, out _), "Reject invalid input: " + input);
        foreach (var order in new[] { RoyalCommand.Besiege, RoyalCommand.Raid, RoyalCommand.Reinforce, RoyalCommand.Patrol })
            check(CheatCommands.TryTestOrder(order.ToString().ToUpperInvariant(), out var action) && action == order, "Recognize " + order);
        check(!CheatCommands.TryTestOrder("0", out _) && !CheatCommands.TryTestOrder("support", out _), "Reject non-settlement orders");

        Hero Person(string id)
        {
            var hero = (Hero)FormatterServices.GetUninitializedObject(typeof(Hero));
            hero.StringId = id;
            return hero;
        }
        var heroes = new[] { Person("one"), Person("two"), Person("three") };
        bool Resolve(string query, out Hero hero, out string error) =>
            CheatCommands.TryTestTarget(heroes, query, "hero", h => h == heroes[0] ? "Lord Eric" : "Eric", out hero, out error);
        check(Resolve("TWO", out var byId, out _) && byId == heroes[1], "IDs disambiguate names");
        check(Resolve("lord", out var partial, out _) && partial == heroes[0], "Unique partial name");
        check(!Resolve("Eric", out _, out var ambiguous) && ambiguous.Contains("two") && ambiguous.Contains("three"),
            "Duplicate exact names require an explicit ID");
        check(!Resolve("nobody", out _, out var absent) && absent.Contains("nobody"), "Missing targets report the query");

        foreach (var field in new[] { typeof(RoyalArmyOrder).GetField("IsTestOrder", BindingFlags.NonPublic | BindingFlags.Instance),
            typeof(TreatyProposalRecord).GetField("TestHoldDays", BindingFlags.NonPublic | BindingFlags.Instance) })
        {
            var saved = field.DeclaringType.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .SelectMany(f => f.CustomAttributes.Where(a => a.AttributeType.Name == "SaveableFieldAttribute")
                    .Select(a => new { Field = f, Id = a.ConstructorArguments[0].Value })).ToList();
            check(saved.Any(f => f.Field == field) && saved.Select(f => f.Id).Distinct().Count() == saved.Count,
                field.Name + " has its own save ID");
        }
    }
}
