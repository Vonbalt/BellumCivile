using System.Collections.Generic;

namespace BellumCivile
{
    internal static class TraditionRules
    {
        // Every sworn house counts, including houses whose faith is temporarily unknown.
        internal static string TermFaith(string current, IEnumerable<string> houses)
        {
            int total = 0;
            var votes = new Dictionary<string, int>();
            foreach (string faith in houses)
            {
                total++;
                if (string.IsNullOrEmpty(faith) || faith == current) continue;
                votes.TryGetValue(faith, out int count);
                votes[faith] = count + 1;
            }
            foreach (var vote in votes)
                if (vote.Value >= 2 && vote.Value > total / 2) return vote.Key;
            return current;
        }

        internal static int Affiliation(int honor, int calculating, int mercy, string devotion, int observance) =>
            Disposition(honor, calculating, mercy, devotion, observance).Total;

        internal static CourtDisposition Disposition(int honor, int calculating, int mercy, string devotion, int observance)
        {
            int piety = devotion == "devout" ? 9 : devotion == "practising" ? 5 : devotion == "sceptical" ? -6 : 0;
            return new CourtDisposition
            {
                Honor = 6 * honor, Calculating = -2 * calculating, Mercy = 2 * mercy, Devotion = piety, Observance = observance
            };
        }

        internal static int Standing(int rank, bool localCulture, FaithAffinity affinity) =>
            Standing(rank, localCulture, affinity, out _, out _, out _);

        internal static int Standing(int rank, bool localCulture, FaithAffinity affinity,
            out int peerage, out int culture, out int faith)
        {
            peerage = System.Math.Min(4, rank * 2);
            culture = localCulture ? 1 : 0;
            faith = affinity == FaithAffinity.Same ? 1 : affinity == FaithAffinity.Hostile ? -3
                : affinity == FaithAffinity.Different ? -1 : 0;
            return peerage + culture + faith;
        }

        internal static int RulerFaith(FaithAffinity affinity) =>
            affinity == FaithAffinity.Same ? 8 : affinity == FaithAffinity.Communion ? 3
            : affinity == FaithAffinity.Hostile ? -15 : affinity == FaithAffinity.Different ? -8 : 0;

        internal static int RulerDevotion(FaithAffinity affinity, string devotion, bool excommunicated) =>
            affinity != FaithAffinity.Same ? 0 : excommunicated ? -10 : devotion == "devout" ? 6
            : devotion == "practising" ? 2 : devotion == "sceptical" ? -5 : 0;

        internal static float OffensiveMomentum(FaithAffinity affinity) =>
            affinity == FaithAffinity.Same ? .5f : affinity == FaithAffinity.Communion ? .75f
            : affinity == FaithAffinity.Hostile ? 1.5f : 1f;

        internal static float DailyWarStep(FaithAffinity affinity, bool? sameCulture)
        {
            float step = affinity == FaithAffinity.Same ? -1f : affinity == FaithAffinity.Communion ? -.85f
                : affinity == FaithAffinity.Hostile ? -.35f : -.65f;
            return step + (sameCulture == true ? -.15f : sameCulture == false ? .1f : 0f);
        }

        internal static double PeaceWeight(FaithAffinity affinity, bool prolonged) =>
            affinity == FaithAffinity.Same ? (prolonged ? 2d : 1.5d)
            : affinity == FaithAffinity.Communion ? (prolonged ? 1.5d : 1.25d) : 1d;

        internal static int WarPreference(FaithAffinity affinity, bool? sameCulture, int personalFaith = 0)
        {
            int faith = affinity == FaithAffinity.Same ? -6 : affinity == FaithAffinity.Communion ? -3
                : affinity == FaithAffinity.Hostile ? 6 : 0;
            return System.Math.Max(-8, System.Math.Min(8, faith + personalFaith)) + (sameCulture == true ? -2 : sameCulture == false ? 2 : 0);
        }
    }
}
