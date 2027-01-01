using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;

namespace BellumCivile.Behaviors
{
    public partial class PartitionSuccessionBehavior
    {
        private static IEnumerable<Hero> ProtectedHouseHeirs(Clan house)
        {
            yield return SuccessionLawHelper.GetLegalSuccessionLine(house).FirstOrDefault();
            if (house == Clan.PlayerClan)
                yield return SuccessionLawHelper.GetVisibleSuccessionLine(house).FirstOrDefault();
        }

        // The marriage agreement determines the birth house, not the place where either parent lives.
        // Snapshot it before death can remove the wedding record. The other parent may already be dead.
        internal static void ProjectMaritalBranch(CrossClanEstateRecord record, CrossClanEstateShare share,
            FeudalTitleBehavior titles)
        {
            Hero heir = share.Heir;
            Clan family = heir?.Clan;
            Hero other = heir?.Father == record.Deceased ? heir.Mother
                : heir?.Mother == record.Deceased ? heir.Father : null;
            if (other == null || family == null || heir.OriginClan == null
                || (heir.OriginClan != family && Campaign.Current.GetCampaignBehavior<PartitionSuccessionBehavior>()
                    ?.SharesDynasty(family, heir.OriginClan) != true)
                || family == record.Source || !MayFoundMaritalBranch(record, share, family)) return;
            Clan agreed = MarriageAllianceBehavior.AgreedLineage(record.Deceased, other);
            if (agreed != null ? agreed != family : other.Clan != family && other.OriginClan != family) return;
            string seat = ChooseBranchSeat(record, share, titles);
            if (seat == null) return;
            share.BranchFamily = family;
            share.BranchSeatId = seat;
        }

        private static bool MayFoundMaritalBranch(CrossClanEstateRecord record, CrossClanEstateShare share, Clan family)
        {
            Hero founder = share.Heir;
            return share.Primary && share.DomesticOnly && !share.IsEscheat && !share.BeneficiaryReconciled
                && founder?.IsAlive == true && founder.Clan == family && family.Leader?.IsAlive == true
                && founder != family.Leader && founder != Hero.MainHero && founder != Hero.MainHero?.Spouse
                && founder.CompanionOf == null && RegencyBehavior.Instance?.IsActingRegent(founder) != true
                && RegencyBehavior.Instance?.GetLegalClanHead(family) != founder
                && HouseholdMembership.IsBloodRelative(RegencyBehavior.Instance?.GetLegalClanHead(family) ?? family.Leader, founder)
                && CrownAccessionBehavior.Instance?.IsPendingCrownHeir(founder) != true
                && record.Realm.RulingClan != record.Source && family.Kingdom == record.Realm
                && record.Source.Kingdom == record.Realm && EstateInheritancePolicy.IsDomesticHouse(family, record.Realm)
                && !ProtectedHouseHeirs(family).Contains(founder);
        }

        private static string ChooseBranchSeat(CrossClanEstateRecord record, CrossClanEstateShare share,
            FeudalTitleBehavior titles)
        {
            var lands = new HashSet<string>(share.Fiefs.Where(id => Settlement.Find(id)?.OwnerClan == record.Source));
            if (lands.Count == 0) return null;
            var roots = share.Titles.Select(titles.GetTitle).Where(t => t?.IsActive == true).ToList();
            if (roots.Any(t => t.TitleType >= FeudalTitleType.Kingdom)) return null;
            return roots.Where(t => lands.Contains(t.CapitalSettlementId))
                .OrderByDescending(t => t.TitleType).ThenBy(t => t.TitleId, System.StringComparer.Ordinal)
                .Select(t => t.CapitalSettlementId).FirstOrDefault()
                ?? (lands.Contains(share.PrimaryFiefId) ? share.PrimaryFiefId : share.Fiefs.First(lands.Contains));
        }

        // Never change course after registration, even if the heir has already moved or the game
        // was saved between founding the house and delivering the first holding.
        internal static void ReviewMaritalBranch(CrossClanEstateRecord record, CrossClanEstateShare share,
            FeudalTitleBehavior titles)
        {
            if (share.BranchFamily == null || share.Recipient != null) return;
            var draft = share.CadetPlan;
            if (draft != null && draft.Cadet == null && !string.IsNullOrEmpty(draft.CadetId))
                draft.Cadet = Clan.All.FirstOrDefault(h => h.StringId == draft.CadetId);
            if (draft?.Cadet != null || draft?.CadetInitialized == true) return;
            string seat = MayFoundMaritalBranch(record, share, share.BranchFamily)
                && !HasCommittedEstateShare(record, share) ? ChooseBranchSeat(record, share, titles) : null;
            if (seat != share.BranchSeatId || seat == null) share.CadetPlan = null;
            share.BranchSeatId = seat;
            if (seat == null) share.BranchFamily = null;
        }
    }
}
