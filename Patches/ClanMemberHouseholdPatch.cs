using System.Linq;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection.ClanManagement.Categories;
using TaleWorlds.Localization;

namespace BellumCivile.Patches
{
    [HarmonyPatch(typeof(ClanMembersVM), nameof(ClanMembersVM.RefreshMembersList))]
    internal static class ClanMemberHouseholdPatch
    {
        internal static int OutsideLimit(Clan clan, ClanMembersVM roster) =>
            roster.Companions.Count(row => row.GetHero() is Hero hero && !clan.Companions.Contains(hero));

        [HarmonyPostfix]
        internal static void Refresh(ClanMembersVM __instance)
        {
            var clan = Clan.PlayerClan;
            if (!HouseholdMembership.Supports(clan)) return;

            // Native sorts and selects through these two lists. Move the existing rows,
            // not the heroes: a retainer's dependants are not hired companions.
            var family = __instance.Family;
            var retainers = __instance.Companions;
            var toRetainers = family.Where(row => row.GetHero()?.Clan == clan
                && HouseholdMembership.IsRetainer(row.GetHero())).ToList();
            var toFamily = retainers.Where(row => row.GetHero()?.Clan == clan
                && HouseholdMembership.IsFamily(row.GetHero())).ToList();
            foreach (var row in toRetainers)
            {
                family.Remove(row);
                retainers.Add(row);
            }
            foreach (var row in toFamily)
            {
                retainers.Remove(row);
                family.Add(row);
            }

            __instance.FamilyText = new TextObject("{=BC_ClanRoster_Family}Family ({COUNT})")
                .SetTextVariable("COUNT", family.Count).ToString();
            int extra = OutsideLimit(clan, __instance);
            __instance.CompanionsText = new TextObject(extra > 0
                ? "{=BC_ClanRoster_RetainersExtra}Retainers ({USED}/{LIMIT}) +{EXTRA}"
                : "{=BC_ClanRoster_Retainers}Retainers ({USED}/{LIMIT})")
                .SetTextVariable("USED", clan.Companions.Count)
                .SetTextVariable("LIMIT", clan.CompanionLimit)
                .SetTextVariable("EXTRA", extra).ToString();
        }
    }
}
