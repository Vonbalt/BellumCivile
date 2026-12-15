using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;

namespace BellumCivile
{
    // Candidate previews share many nested holder lookups, but most small searches
    // need only one. Avoid building a map-wide index until there is repeated work.
    internal sealed class ClanReadScope : IDisposable
    {
        [ThreadStatic] private static ClanReadScope _current;
        private readonly ClanReadScope _previous;
        private CampaignIdIndex<Clan> _clans;
        private int _reads;

        internal ClanReadScope(CampaignIdIndex<Clan> clans = null)
        {
            _previous = _current;
            _clans = clans;
            _current = this;
        }

        internal static Clan Find(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            var scope = _current;
            if (scope?._clans != null) return scope._clans.Find(id);
            var all = Clan.All;
            if (all == null) return null;
            if (scope != null && ++scope._reads >= 4)
            {
                scope._clans = new CampaignIdIndex<Clan>(all, c => c.StringId);
                return scope._clans.Find(id);
            }
            foreach (Clan clan in all)
                if (clan?.StringId == id) return clan;
            return null;
        }

        public void Dispose() => _current = _previous;
    }

    // Short-lived snapshot matching FirstOrDefault, including duplicate IDs from other modules.
    internal sealed class CampaignIdIndex<T> where T : class
    {
        private readonly Dictionary<string, T> _items = new Dictionary<string, T>(StringComparer.Ordinal);

        internal CampaignIdIndex(IEnumerable<T> items, Func<T, string> id)
        {
            foreach (var item in items)
            {
                if (item == null) continue;
                var key = id(item);
                if (!string.IsNullOrWhiteSpace(key) && !_items.ContainsKey(key)) _items.Add(key, item);
            }
        }

        internal T Find(string id) => id != null && _items.TryGetValue(id, out var item) ? item : null;
    }
}
