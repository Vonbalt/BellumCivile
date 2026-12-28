using System.Collections.Generic;
using System.Linq;
using BellumCivile.UI.Grants;
using TaleWorlds.CampaignSystem;

namespace BellumCivile.Behaviors
{
    public partial class PartitionSuccessionBehavior
    {
        private bool _grantAccepted;
        private FeudalTitleType _offeredRank;

        internal static IEnumerable<FeudalTitleRecord> GrantableRank(FeudalTitleType rank)
        {
            var titles = Campaign.Current.GetCampaignBehavior<FeudalTitleBehavior>();
            return titles.GetTitlesHeldByClan(Clan.PlayerClan, true, rank)
                .Where(t => t.DeFactoHolderClanId == Clan.PlayerClan.StringId && FeudalGrantPlan.OpenBlock(t) == null);
        }

        private bool CanDiscussFamilyGrant(bool newHouse)
        {
            var hero = Hero.OneToOneConversationHero;
            var clan = Clan.PlayerClan;
            if (hero == null || hero == Hero.MainHero || (hero.Clan == clan) != newHouse
                || clan?.Kingdom == null || clan.Leader != Hero.MainHero || clan.IsUnderMercenaryService
                || hero.IsChild || hero.IsPrisoner || !HouseholdMembership.IsBloodRelative(Hero.MainHero, hero)
                || !FeudalGrantPlan.Candidates(GrantAudience.Family).Contains(hero)
                || hero == SuccessionLawHelper.GetLegalSuccessionLine(clan).FirstOrDefault()
                || hero == SuccessionLawHelper.GetVisibleSuccessionLine(clan).FirstOrDefault()) return false;
            return GrantableRank(FeudalTitleType.Barony).Any() || GrantableRank(FeudalTitleType.County).Any()
                || GrantableRank(FeudalTitleType.Duchy).Any() || GrantableRank(FeudalTitleType.Kingdom).Any();
        }

        private void RegisterFamilyGrants(CampaignGameStarter starter)
        {
            starter.AddPlayerLine("bc_grant_found", "hero_main_options", "bc_grant_new",
                "{=BC_Grant_FoundLine}It is time you had lands and a household of your own.",
                () => CanDiscussFamilyGrant(true), null, 123);
            starter.AddPlayerLine("bc_grant_enlarge", "hero_main_options", "bc_grant_more",
                "{=BC_Grant_EnlargeLine}I would see the lands of your house enlarged.",
                () => CanDiscussFamilyGrant(false), null, 123);
            starter.AddDialogLine("bc_grant_new", "bc_grant_new", "bc_grant_rank",
                "{=BC_Grant_NewReply}A household of my own? I had hoped for this day. What lands have you in mind?", null, null);
            starter.AddDialogLine("bc_grant_more", "bc_grant_more", "bc_grant_rank",
                "{=BC_Grant_MoreReply}You have my ear. Which lands would you entrust to me?", null, null);
            AddGrantRank(starter, FeudalTitleType.Kingdom, "{=BC_Grant_Kingdom}I would grant you a kingdom.");
            AddGrantRank(starter, FeudalTitleType.Duchy, "{=BC_Grant_Duchy}I would grant you a duchy.");
            AddGrantRank(starter, FeudalTitleType.County, "{=BC_Grant_County}I would grant you a county.");
            AddGrantRank(starter, FeudalTitleType.Barony, "{=BC_Grant_Barony}I would grant you a barony.");
            starter.AddPlayerLine("bc_grant_back", "bc_grant_rank", "lord_pretalk",
                "{=BC_Grant_NotNow}Let us speak of this another time.", null, null, 90);
            starter.AddDialogLine("bc_grant_show", "bc_grant_show", "bc_grant_end",
                "{=BC_Grant_Terms}Then let us settle what will pass into my keeping.", null, OpenFamilyGrant);
            starter.AddDialogLine("bc_grant_done", "bc_grant_end", "close_window",
                "{=BC_Grant_Thanks}I shall remember what you have done for me. I will see that our house has cause to be proud.", () => _grantAccepted, null, 120);
            starter.AddDialogLine("bc_grant_cancel", "bc_grant_end", "hero_main_options",
                "{=BC_Grant_Wait}Of course. There is much to weigh before dividing the lands of our house.", null, null, 100);
        }

        private void AddGrantRank(CampaignGameStarter starter, FeudalTitleType rank, string line)
        {
            starter.AddPlayerLine("bc_grant_rank_" + rank, "bc_grant_rank", "bc_grant_show", line,
                () => GrantableRank(rank).Any(), () => _offeredRank = rank, 110 + (int)rank);
        }

        private void OpenFamilyGrant()
        {
            _grantAccepted = false;
            if (!HouseGrantWindow.Show(null, Hero.OneToOneConversationHero, _offeredRank, success =>
            {
                _grantAccepted = success;
                Campaign.Current?.ConversationManager?.ContinueConversation();
            })) Campaign.Current?.ConversationManager?.ContinueConversation();
        }
    }
}
