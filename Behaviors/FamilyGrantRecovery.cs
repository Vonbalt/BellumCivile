using System;
using System.Linq;
using TaleWorlds.CampaignSystem;

namespace BellumCivile.Behaviors
{
    public partial class PartitionSuccessionBehavior
    {
        private bool _grantHouseholdsReviewed;

        // Older grants recorded the founder's children but omitted their households.
        // Only revisit a settled grant, never replay its property transfers or rewards.
        private void RepairLegacyGrantHouseholds()
        {
            bool retry = false;
            foreach (var grant in _familyGrants)
            {
                if (grant?.CreatesCadet != true || !grant.EndowmentSettled || !grant.CadetAnnounced
                    || grant.GrantedRank <= 0 || grant.GrantAudienceId != (int)GrantAudience.Family
                    || grant.Household == null || grant.Heir?.IsAlive != true) continue;
                var source = grant.EndowmentHouse;
                var branch = grant.Cadet;
                if (source?.IsEliminated != false || branch?.IsEliminated != false || source == branch
                    || source.Kingdom == null || source.Kingdom != branch.Kingdom || grant.Heir.Clan != branch
                    || grant.CadetId != branch.StringId || source.Leader != grant.EndowmentDonor
                    || (RegencyBehavior.Instance?.GetLegalClanHead(branch) ?? branch.Leader) != grant.Heir) continue;

                foreach (var child in grant.Heir.Children.ToList())
                {
                    var spouse = child?.Spouse;
                    if (child?.IsAlive != true || child.Clan != branch || !grant.Household.Contains(child.StringId)
                        || spouse?.IsAlive != true || spouse.Spouse != child || spouse.Clan != source
                        || grant.Household.Contains(spouse.StringId) || !spouse.IsLord || spouse.CompanionOf != null
                        || !HouseholdMembership.IsRetainer(spouse)
                        || MarriageAllianceBehavior.Instance?.MarriedIntoHouseBeforeGrant(child, spouse, source) != true)
                        continue;
                    if (HasActivePartition(source) || HasActivePartition(branch)
                        || CrownAccessionBehavior.Instance?.IsPending(source.Kingdom) == true)
                    { retry = true; continue; }

                    // Do not bring along children from other marriages or the main line's heir.
                    var reserved = child.Children.Where(h => h.Father != spouse && h.Mother != spouse)
                        .Concat(SuccessionLawHelper.GetLegalSuccessionLine(source).Take(1));
                    var movers = CadetHousehold(source, child, reserved).Where(h => h.Clan == source).ToList();
                    if (!movers.Contains(spouse)) continue;
                    if (movers.Any(h => CadetMemberBusy(h) || h.PartyBelongedTo?.Army != null
                        || h.GovernorOf?.Settlement?.IsUnderSiege == true))
                    { retry = true; continue; }

                    try
                    {
                        // Leave the spouse until last so a retry still has the original evidence.
                        foreach (var member in movers.OrderBy(h => h == spouse))
                            TransferHeroToClan(member, source, branch, preserveNonLeaderArmy: true);
                        BellumCivileLogger.Log($"Reunited household after family grant; child={child.StringId}; cadet={branch.StringId}; moved={movers.Count}.");
                    }
                    catch (Exception ex)
                    {
                        retry = true;
                        BellumCivileLogger.Log($"Family grant household repair deferred; cadet={branch.StringId}: {ex}");
                    }
                    finally
                    {
                        HouseholdMembership.Invalidate(source);
                        HouseholdMembership.Invalidate(branch);
                        HereditaryLoyaltyBehavior.Instance?.Invalidate();
                    }
                }
            }
            _grantHouseholdsReviewed = !retry;
        }
    }
}
