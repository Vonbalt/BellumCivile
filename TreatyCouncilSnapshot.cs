using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;

namespace BellumCivile
{
    /// <summary>
    /// Runtime-only parley context. A treaty is negotiated against the political situation present
    /// when the session opens, rather than repeatedly sampling War Will and influence while UI controls change.
    /// </summary>
    internal sealed class TreatyCouncilSnapshot
    {
        private readonly Dictionary<string, TreatyCouncilClanSnapshot> _clans;

        private TreatyCouncilSnapshot(IEnumerable<TreatyCouncilClanSnapshot> clans)
        {
            _clans = (clans ?? Enumerable.Empty<TreatyCouncilClanSnapshot>())
                .Where(snapshot => snapshot != null && !string.IsNullOrWhiteSpace(snapshot.ClanId))
                .ToDictionary(snapshot => snapshot.ClanId, snapshot => snapshot);
        }

        public static TreatyCouncilSnapshot Capture(Kingdom attacker, Kingdom defender, Func<Clan, float> warWillProvider,
            bool ordinaryWar, Clan sponsor = null, int filingCost = 0)
        {
            List<TreatyCouncilClanSnapshot> clans = new List<TreatyCouncilClanSnapshot>();
            bool preferences = ordinaryWar && Behaviors.PoliticalContextBehavior.HasTraits && attacker != null && defender != null
                && !BellumKingdomVisibilityHelper.IsTemporaryBellumKingdom(attacker)
                && !BellumKingdomVisibilityHelper.IsTemporaryBellumKingdom(defender);
            foreach (Clan clan in new[] { attacker, defender }
                .Where(kingdom => kingdom != null)
                .SelectMany(kingdom => kingdom.Clans)
                .Where(clan => clan != null && !clan.IsEliminated && clan.Leader != null && !clan.IsUnderMercenaryService)
                .Distinct())
            {
                int raids = 0, devotion = 0;
                if (preferences)
                    TraditionCourt.PersonalWarPreference(clan.Leader, clan.Kingdom == attacker ? defender : attacker,
                        out raids, out devotion);
                clans.Add(new TreatyCouncilClanSnapshot(
                    clan.StringId,
                    warWillProvider?.Invoke(clan) ?? 50f,
                    clan.CurrentTotalStrength,
                    clan.Influence - (clan == sponsor ? filingCost : 0), raids, devotion));
            }
            return new TreatyCouncilSnapshot(clans);
        }

        internal TreatyCouncilClanSnapshot GetClan(Clan clan) =>
            !string.IsNullOrWhiteSpace(clan?.StringId) && _clans.TryGetValue(clan.StringId, out var row) ? row : null;
    }

    internal sealed class TreatyCouncilClanSnapshot
    {
        public string ClanId { get; }
        public float Enthusiasm { get; }
        public float Strength { get; }
        public float Influence { get; }

        internal int RaidPreference { get; }
        internal int FaithPreference { get; }

        public TreatyCouncilClanSnapshot(string clanId, float enthusiasm, float strength, float influence,
            int raidPreference, int faithPreference)
        {
            ClanId = clanId ?? string.Empty;
            Enthusiasm = Math.Max(0f, Math.Min(100f, enthusiasm));
            Strength = Math.Max(0f, strength);
            Influence = Math.Max(0f, influence);
            RaidPreference = raidPreference;
            FaithPreference = faithPreference;
        }
    }
}
