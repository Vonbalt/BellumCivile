using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;

namespace BellumCivile.Behaviors
{
    public partial class PartitionSuccessionBehavior
    {
        private static bool IsMinorPartitionHeir(Hero heir) =>
            heir != null && heir.Age < SuccessionLawHelper.GetAgeOfMajority();

        internal static Hero ResolvePartitionHead(Clan source, Hero predecessor)
        {
            Hero leader = source?.Leader;
            if (leader?.IsAlive != true || leader == predecessor || IsMinorPartitionHeir(leader)) return null;
            var regencies = RegencyBehavior.Instance;
            if (regencies?.TryGetRegency(source, out _) != true) return leader;
            Hero ward = regencies.GetWard(source);
            return ward != predecessor && regencies.MatchesMinorRegency(source, ward, leader) ? ward : null;
        }

        internal static bool IsOrdinaryPartitionHeir(Hero heir, Clan source, Hero deceased, Hero primary)
        {
            if (heir == null || source == null || deceased == null || heir == primary || heir == source.Leader
                || heir == Hero.MainHero || CrownAccessionBehavior.Instance?.HasInheritanceAdvance(deceased, heir) == true)
                return false;
            return SuccessionLawHelper.IsValidClanSuccessionCandidate(heir, source, deceased,
                    includeUnderage: BellumCivileOptions.AllowNewRegencies)
                && (IsMinorPartitionHeir(heir) || (heir.IsLord && !heir.IsChild))
                && SuccessionLawHelper.IsBloodRelative(heir, deceased)
                && SuccessionLawHelper.IsEligibleUnderSuccessionLaws(heir, deceased, SuccessionLawHelper.GetLawsForClan(source));
        }

        // A retry can only deliver the original share, and only from assets the source still holds.
        internal static FeudalInheritancePackage RestorePartitionPackage(CrossClanEstateShare share,
            List<Town> fiefs, List<FeudalTitleRecord> titles)
        {
            var unit = new FeudalInheritancePackage
            {
                RootTitle = titles.FirstOrDefault(t => t.TitleId == share.RootTitleId),
                DebugName = share.RootTitleId ?? share.PrimaryFiefId
            };
            unit.Fiefs.AddRange(fiefs.Where(f => share.Fiefs.Contains(f.Settlement.StringId)));
            unit.PrimaryFief = unit.Fiefs.FirstOrDefault(f => f.Settlement.StringId == share.PrimaryFiefId)
                ?? unit.Fiefs.FirstOrDefault();
            unit.Titles.AddRange(titles.Where(t => share.Titles.Contains(t.TitleId)
                && (t.TitleType > FeudalTitleType.Barony || t == unit.RootTitle)));
            return unit;
        }

        private bool PreparePartitionWards(PendingPartitionSuccessionRecord record, Clan source, Hero deceased,
            Hero primary, List<FeudalInheritancePackage> units)
        {
            int index = 0;
            foreach (var share in record.EstateShares.Where(s => !s.Primary))
            {
                var unit = units[index++];
                Hero heir = share.Heir;
                if (heir?.IsAlive != true || (!IsMinorPartitionHeir(heir) && share.CadetPlan == null)) continue;
                var cadet = share.CadetPlan?.Cadet;
                if (cadet == null)
                {
                    if (unit.PrimaryFief == null || !IsOrdinaryPartitionHeir(heir, source, deceased, primary)) continue;
                    if (share.CadetPlan == null || share.CadetPlan.CadetNamingSettlementId != unit.PrimaryFief.Settlement.StringId)
                        share.CadetPlan = PlanPartitionWard(source, deceased, heir, unit);
                }
                else if (cadet.IsEliminated || cadet.Kingdom != source.Kingdom
                    || (heir.Clan != source && heir.Clan != cadet))
                {
                    share.Recipient = null;
                    continue;
                }
                if (IsMinorPartitionHeir(heir) && !BellumCivileOptions.AllowNewRegencies
                    && !RegencyPolicy.HasContinuingRegency(heir))
                {
                    if (!TryRetireUnstaffedMinorCadet(share.CadetPlan)) return false;
                    share.Recipient = null;
                    share.CadetPlan = null;
                    continue;
                }
                if (share.Recipient == null || ResolvePartitionHead(share.Recipient, deceased) != heir)
                {
                    if (IsMinorPartitionHeir(heir) && RegencyBehavior.Instance == null) return false;
                    if (!PrepareCadetHousehold(share.CadetPlan, record)
                        || ResolvePartitionHead(share.CadetPlan.Cadet, deceased) != heir) return false;
                    share.Recipient = share.CadetPlan.Cadet;
                }
            }
            return true;
        }

        private CrownAccessionRecord PlanPartitionWard(Clan source, Hero deceased, Hero heir, FeudalInheritancePackage unit)
        {
            string seat = unit.PrimaryFief.Settlement.StringId;
            var draft = new CrownAccessionRecord
            {
                Realm = source.Kingdom, PreviousHouse = source, Predecessor = deceased, Heir = heir,
                CadetId = BuildUniqueClanIdFromSeed(source, seat, heir),
                Household = new List<string> { heir.StringId },
                EndowmentFiefs = unit.Fiefs.OrderByDescending(f => f == unit.PrimaryFief)
                    .Select(f => f.Settlement.StringId).ToList(),
                CadetNamingSettlementId = seat
            };
            draft.CadetName = PreviewAbdicationCadetName(draft);
            return draft;
        }
    }
}
