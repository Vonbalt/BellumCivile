using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BellumCivile.Behaviors;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.ObjectSystem;

namespace BellumCivile
{
    public static partial class CheatCommands
    {
        private static string TestCampaignBlock()
        {
            if (Campaign.Current == null || Hero.MainHero == null) return "Load a campaign first.";
            return Game.Current?.CheatMode == true ? null : "Enable cheat mode first.";
        }

        private static string[] TestFields(List<string> args) =>
            string.Join(" ", args ?? new List<string>()).Split('|').Select(s => s.Trim()).ToArray();

        // Resolve IDs first. Do not silently pick one of several lords with the same name.
        internal static bool TryTestTarget<T>(IEnumerable<T> choices, string query, string kind, Func<T, string> name,
            out T target, out string error) where T : MBObjectBase
        {
            const StringComparison comparison = StringComparison.OrdinalIgnoreCase;
            error = null;
            target = choices.FirstOrDefault(c => c != null && string.Equals(c.StringId, query, comparison));
            if (target != null) return true;

            var matches = choices.Where(c => c != null).Select(c => new { Item = c, Name = name(c) ?? "" })
                .Where(c => c.Name.IndexOf(query, comparison) >= 0)
                .OrderByDescending(c => c.Name.Equals(query, comparison)).Take(6).ToList();
            if (matches.Count == 1 || matches.Count > 1 && matches[0].Name.Equals(query, comparison)
                && !matches[1].Name.Equals(query, comparison))
            {
                target = matches[0].Item;
                return true;
            }
            error = matches.Count == 0 ? $"Error: No {kind} found for '{query}'."
                : $"Error: Ambiguous {kind} '{query}'. Use an ID: " + string.Join(", ", matches.Select(c => $"{c.Name} ({c.Item.StringId})"));
            return false;
        }

        internal static bool TryTimedPair(List<string> args, int defaultDays, out string first, out string second, out int days)
        {
            var parts = TestFields(args);
            first = second = null;
            days = defaultDays;
            if (parts.Length < 2 || parts.Length > 3 || parts.Any(string.IsNullOrEmpty)) return false;
            first = parts[0];
            second = parts[1];
            string duration = parts.Length == 3 ? parts[2] : null;
            int space = second.LastIndexOf(' ');
            if (duration == null && space > 0)
            {
                string last = second.Substring(space + 1);
                if (char.IsDigit(last[0]) || last[0] == '-' || last[0] == '+')
                {
                    duration = last;
                    second = second.Substring(0, space).TrimEnd();
                }
            }
            return (duration == null || int.TryParse(duration, NumberStyles.None, CultureInfo.InvariantCulture, out days))
                && days > 0 && days <= 1000;
        }

        private static string TestRealmPair(List<string> args, string command, int defaultDays, out Kingdom first,
            out Kingdom second, out int days)
        {
            first = second = null;
            days = 0;
            string block = TestCampaignBlock();
            if (block != null) return block;
            if (!TryTimedPair(args, defaultDays, out var a, out var b, out days))
                return $"Usage: civilwars.{command} [Kingdom] | [Kingdom] [days, 1-1000, default {defaultDays}]";
            var realms = Kingdom.All.Where(k => k != null && !k.IsEliminated);
            if (!TryTestTarget(realms, a, "kingdom", k => k.Name?.ToString(), out first, out var error)
                || !TryTestTarget(realms, b, "kingdom", k => k.Name?.ToString(), out second, out error)) return error;
            return first == second ? "Error: Choose two different kingdoms." : null;
        }

        [CommandLineFunctionality.CommandLineArgumentFunction("queue_parley", "civilwars")]
        public static string QueueParley(List<string> args)
        {
            string error = TestRealmPair(args, "queue_parley", 3, out var first, out var second, out var days);
            return error ?? Campaign.Current.GetCampaignBehavior<ForeignTreatyBehavior>()?.QueueTestParley(first, second, days)
                ?? "Error: Bellum's foreign treaty system is unavailable.";
        }

        [CommandLineFunctionality.CommandLineArgumentFunction("hostage_pact", "civilwars")]
        public static string HostagePact(List<string> args)
        {
            string error = TestRealmPair(args, "hostage_pact", BellumCivileOptions.HostagePactMinimumDurationDays,
                out var first, out var second, out var days);
            return error ?? Campaign.Current.GetCampaignBehavior<HostagePactBehavior>()?.EstablishTestPact(first, second, days)
                ?? "Error: Bellum's hostage system is unavailable.";
        }

        private static bool TestHeroAndSettlement(string heroName, string settlementName, out Hero hero,
            out Settlement settlement, out string error)
        {
            settlement = null;
            return TryTestTarget(Hero.AllAliveHeroes, heroName, "living hero", h => h.Name?.ToString(), out hero, out error)
                && TryTestTarget(Settlement.All, settlementName, "settlement", s => s.Name?.ToString(), out settlement, out error);
        }

        internal static bool TryTestOrder(string value, out RoyalCommand command)
        {
            switch (value.ToLowerInvariant())
            {
                case "besiege": command = RoyalCommand.Besiege; return true;
                case "raid": command = RoyalCommand.Raid; return true;
                case "reinforce": command = RoyalCommand.Reinforce; return true;
                case "patrol": command = RoyalCommand.Patrol; return true;
                default: command = default; return false;
            }
        }

        [CommandLineFunctionality.CommandLineArgumentFunction("royal_order", "civilwars")]
        public static string RoyalOrder(List<string> args)
        {
            string block = TestCampaignBlock();
            if (block != null) return block;
            var parts = TestFields(args);
            if (parts.Length != 3 || parts.Any(string.IsNullOrEmpty) || !TryTestOrder(parts[1], out var command))
                return "Usage: civilwars.royal_order [Army leader] | [besiege/raid/reinforce/patrol] | [Settlement]";
            if (!TestHeroAndSettlement(parts[0], parts[2], out var hero, out var settlement, out var error)) return error;
            return Campaign.Current.GetCampaignBehavior<RoyalArmyOrdersBehavior>()?.IssueTestOrder(hero, command, settlement)
                ?? "Error: Bellum's royal army orders are unavailable.";
        }

        [CommandLineFunctionality.CommandLineArgumentFunction("grant_lordship", "civilwars")]
        public static string GrantLordship(List<string> args)
        {
            string block = TestCampaignBlock();
            if (block != null) return block;
            var parts = TestFields(args);
            if (parts.Length != 2 || parts.Any(string.IsNullOrEmpty))
                return "Usage: civilwars.grant_lordship [Lord] | [Village]";
            if (!TestHeroAndSettlement(parts[0], parts[1], out var hero, out var village, out var error)) return error;
            var registry = LordshipBehavior.Instance;
            if (registry?.Ready != true) return "Error: Bellum's lordship registry is not ready.";
            var source = village.Village?.Bound?.OwnerClan;
            if (!village.IsVillage || source?.Leader == null) return "Error: Choose a village bound to a clan's town or castle.";
            if (hero == Hero.MainHero || !hero.IsLord || hero.Clan == null || hero.IsChild || hero.IsDisabled || hero.IsPrisoner)
                return "Error: Choose an adult NPC noble who is not a prisoner.";
            if (registry.GetGrant(village) != null) return $"Error: {village.Name} already has a holder.";
            if (registry.GetGrant(hero) != null) return $"Error: {hero.Name} already holds a lordship.";
            if (MarriageEstate.Reserved(village)) return $"Error: {village.Name} is promised in a marriage settlement.";
            if (FeudalTitleBehavior.Instance?.IsHeldForAllocation(village.Village.Bound, source) == true)
                return "Error: The parent barony is awaiting allocation.";
            if (hero.Clan == source)
            {
                if (hero == source.Leader) return "Error: A clan leader cannot grant a village to themselves.";
                if (!registry.TryGrant(source, village, hero, out var reason)) return $"Error: {reason}";
            }
            else if (!registry.TryGrantVassal(source, village, hero, source.Leader, out _, allowAiGrant: true))
                return $"Error: Choose a member of {source.Name} or the head of a vassal house under its authority.";
            return $"{source.Leader.Name} granted the lordship of {village.Name} ({village.StringId}) to {hero.Name} ({hero.StringId}).";
        }
    }
}
