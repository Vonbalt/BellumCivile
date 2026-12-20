using System;
using TaleWorlds.CampaignSystem;

namespace BellumCivile
{
    // Pin the accepted household through native wedding callbacks, which run before clan transfer.
    internal sealed class NpcMarriageClanContext : IDisposable
    {
        [ThreadStatic] private static NpcMarriageClanContext _current;
        private readonly NpcMarriageClanContext _previous;
        private readonly Hero _first, _second;
        private readonly Clan _destination;
        private readonly bool _separate;

        internal NpcMarriageClanContext(Hero first, Hero second, Clan destination)
            : this(first, second, destination, false) { }

        internal NpcMarriageClanContext(Hero first, Hero second, Clan destination, bool separate)
        {
            _first = first; _second = second; _destination = destination;
            _separate = separate;
            _previous = _current; _current = this;
        }

        internal static bool Separate(Hero first, Hero second) =>
            _current?._separate == true && TryResolve(first, second, out _);

        internal static bool RetainsHouse(Hero hero, Clan destination) =>
            hero?.Spouse != null && Separate(hero, hero.Spouse) && _current._destination == destination;

        internal static bool TryResolve(Hero first, Hero second, out Clan destination)
        {
            var current = _current;
            destination = current != null && (current._first == first && current._second == second
                || current._first == second && current._second == first) ? current._destination : null;
            return destination != null;
        }

        public void Dispose() { _current = _previous; }
    }
}
