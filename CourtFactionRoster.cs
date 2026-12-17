using System.Collections.Generic;

namespace BellumCivile
{
    internal static class CourtFactionRoster
    {
        internal static readonly IReadOnlyList<FactionType> Types = new[]
        {
            FactionType.Nobility, FactionType.Glory, FactionType.Liberty
        };

        // Optional factions are valid save/XML identities, not part of the three-way training baseline.
        internal static readonly IReadOnlyList<FactionType> KnownTypes = new[]
        {
            FactionType.Nobility, FactionType.Glory, FactionType.Liberty, FactionType.Tradition
        };
    }
}
