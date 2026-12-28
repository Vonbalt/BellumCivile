using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;

namespace BellumCivile.Behaviors
{
    public sealed partial class SuccessionChallengeBehavior
    {
        internal IEnumerable<CrownAccessionRecord> DeliveredHouseholdEstates(Hero donor)
        {
            foreach (var dispute in _records)
            {
                if (dispute == null || donor != null && dispute.Sovereign != donor) continue;
                yield return dispute.Estate;
                yield return dispute.CrownEstate;
                yield return dispute.WarEstate;
            }
        }
    }

    public sealed partial class CrownAccessionBehavior
    {
        internal IEnumerable<CrownAccessionRecord> LivingEstates(Hero donor) =>
            _accessions.Where(r => r != null && r.CreatesCadet && (donor == null || r.EndowmentDonor == donor)
                && (r.IncomingHousePrepared ? r.HasLivingEndowment : r.IsAbdication));
    }

    // Read settled transactions directly. A promise, a seizure during war and a
    // death-estate delivery are not new advances. Never infer gifts from present ownership.
    internal static class InheritanceAdvances
    {
        internal static IEnumerable<CrownAccessionRecord> For(Hero donor)
            => donor == null ? Enumerable.Empty<CrownAccessionRecord>() : Settled(donor);

        internal static IEnumerable<CrownAccessionRecord> ReceivedBy(Hero heir) =>
            Settled(null).Where(r => r.Heir == heir);

        private static IEnumerable<CrownAccessionRecord> Settled(Hero donor)
        {
            if (Campaign.Current == null) yield break;
            var empty = Enumerable.Empty<CrownAccessionRecord>();
            var source = Campaign.Current.GetCampaignBehavior<PartitionSuccessionBehavior>();
            foreach (var r in (CrownAccessionBehavior.Instance?.LivingEstates(donor) ?? empty)
                .Concat(SuccessionChallengeBehavior.Instance?.DeliveredHouseholdEstates(donor) ?? empty)
                .Concat(source?.FamilyGrants ?? empty).Distinct())
                if (r?.EndowmentSettled == true && r.EndowmentDonor != null
                    && (donor == null || r.EndowmentDonor == donor) && r.Heir != null)
                    yield return r;
        }

        internal static int Rank(CrownAccessionRecord receipt)
        {
            if (receipt.GrantedRank > 0) return receipt.GrantedRank - 1;
            int rank = receipt.DeliveredFiefs?.Count > 0 ? (int)FeudalTitleType.Barony : -1;
            var titles = Campaign.Current?.GetCampaignBehavior<FeudalTitleBehavior>();
            if (titles != null && receipt.DeliveredTitles != null)
                foreach (string id in receipt.DeliveredTitles)
                    if (titles.GetTitle(id) is FeudalTitleRecord title)
                        rank = Math.Max(rank, (int)title.TitleType);
            return rank;
        }

        internal static bool ProvidedFor(Hero donor, Hero heir) =>
            For(donor).Any(r => r.Heir == heir && Rank(r) >= 0);

        internal static int GoldDue(Hero donor, Hero heir, int share)
        {
            foreach (var receipt in For(donor))
                if (receipt.Heir == heir)
                    share = Math.Max(0, share - Math.Max(0, receipt.DeliveredGold));
            return share;
        }
    }

    public partial class PartitionSuccessionBehavior
    {
        private List<CrownAccessionRecord> _familyGrants = new List<CrownAccessionRecord>();
        internal IEnumerable<CrownAccessionRecord> FamilyGrants => _familyGrants;
    }
}
