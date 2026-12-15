using System;
using System.Collections.Generic;

namespace BellumCivile.Behaviors
{
    public partial class FeudalTitleBehavior
    {
        // Configured aliases are stable for a bootstrap. Resolved names are not: a later
        // title can become the first match for a name or supersede a settlement alias.
        private sealed class RepairLookups
        {
            internal readonly Dictionary<string, FeudalTitleConfig.ConfiguredTitle> Aliases =
                new Dictionary<string, FeudalTitleConfig.ConfiguredTitle>(StringComparer.OrdinalIgnoreCase);
            private Dictionary<string, FeudalTitleRecord> _live;
            private Dictionary<string, string> _names;

            internal RepairLookups(IReadOnlyList<FeudalTitleConfig.ConfiguredTitle> titles)
            {
                if (titles == null) return;
                foreach (var title in titles)
                    if (!string.IsNullOrWhiteSpace(title?.Id) && !Aliases.ContainsKey(title.Id))
                        Aliases.Add(title.Id, title);
            }

            internal void Invalidate()
            {
                _live = null;
                _names = null;
            }

            internal FeudalTitleRecord FindLive(Dictionary<string, FeudalTitleRecord> registry, string query)
            {
                if (_live == null)
                {
                    _live = new Dictionary<string, FeudalTitleRecord>(StringComparer.OrdinalIgnoreCase);
                    foreach (var title in registry.Values)
                    {
                        if (title?.IsActive != true) continue;
                        AddReferenceIfMissing(_live, title.TitleId, title);
                        AddReferenceIfMissing(_live, title.Name, title);
                    }
                }
                return _live.TryGetValue(query, out var match) ? match : null;
            }

            internal string NameFor(FeudalTitleBehavior owner, IReadOnlyDictionary<string, string> overrides,
                string id, string fallback)
            {
                if (overrides.Count == 0) return fallback;
                if (_names == null)
                {
                    _names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var entry in overrides)
                    {
                        if (string.IsNullOrWhiteSpace(entry.Key) || string.IsNullOrWhiteSpace(entry.Value)) continue;
                        var resolved = owner.ResolveTitleIdReference(entry.Key);
                        if (!string.IsNullOrWhiteSpace(resolved)) _names[resolved] = entry.Value.Trim();
                    }
                }
                return _names.TryGetValue(id, out var name) ? name : fallback;
            }
        }
    }
}
