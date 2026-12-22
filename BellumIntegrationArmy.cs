using BellumCivile.Behaviors;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;

namespace BellumCivile
{
    public static partial class BellumIntegration
    {
        /// <summary>True while a ruler's or Marshal's order reserves this formation, including gathering and resupply.</summary>
        public static bool HasActiveRoyalOrders(Army army)
        {
            BellumIntegrationBehavior.RequireCampaignThread();
            return Campaign.Current.GetCampaignBehavior<RoyalArmyOrdersBehavior>()?.HasOrder(army) == true;
        }

        /// <summary>Bellum's political permission only. Check native readiness, range and cost separately.</summary>
        public static bool CanSummonArmyParty(MobileParty leaderParty, MobileParty candidateParty)
            => GetArmySummonsRefusalReason(leaderParty, candidateParty) == null;

        /// <summary>Stable political refusal code, or null if Bellum permits this call.</summary>
        public static string GetArmySummonsRefusalReason(MobileParty leaderParty, MobileParty candidateParty)
        {
            BellumIntegrationBehavior.RequireCampaignThread();
            if (leaderParty == null || candidateParty == null || leaderParty == candidateParty)
                return "InvalidParties";

            Hero caller = leaderParty.LeaderHero;
            Hero called = candidateParty.LeaderHero;
            if (caller == called || !IsArmyRealmClan(caller?.Clan) || !IsArmyRealmClan(called?.Clan))
                return "InvalidParties";
            if (caller.Clan.Kingdom != called.Clan.Kingdom)
                return "DifferentRealms";
            switch (ArmySummonsEligibilityHelper.ArmyMenuRefusal(caller, called, out _, existingCouncilOnly: true))
            {
                case ArmySummonsRefusalKind.None: return null;
                case ArmySummonsRefusalKind.NotLegalVassal: return "NotLegalVassal";
                case ArmySummonsRefusalKind.SouredRelations: return "SouredRelations";
                case ArmySummonsRefusalKind.RebelliousFaction: return "RebelliousFaction";
                default: return "Refused";
            }
        }

        /// <summary>Ruling clan or serving Marshal. Individual parties may still refuse.</summary>
        public static bool HasRealmArmyCommand(Clan clan)
        {
            BellumIntegrationBehavior.RequireCampaignThread();
            return IsArmyRealmClan(clan)
                && ArmySummonsEligibilityHelper.HasRoyalArmyCommand(clan, existingCouncilOnly: true);
        }

        /// <summary>Office membership, including a captive Marshal unable to exercise command.</summary>
        public static bool IsRealmMarshal(Clan clan)
        {
            BellumIntegrationBehavior.RequireCampaignThread();
            return IsArmyRealmClan(clan) && Campaign.Current.GetCampaignBehavior<PrivyCouncilBehavior>()
                ?.HoldsExistingOffice(clan, PrivyCouncilOffice.Marshal) == true;
        }

        /// <summary>Whether Bellum waives normal summons restrictions for this temporary war side.</summary>
        public static bool IsTemporaryWarRealm(Kingdom realm)
        {
            BellumIntegrationBehavior.RequireCampaignThread();
            return ArmySummonsEligibilityHelper.IsTemporaryWarRealm(realm);
        }

        private static bool IsArmyRealmClan(Clan clan) =>
            clan?.Kingdom != null && !clan.IsEliminated && !clan.Kingdom.IsEliminated;
    }
}
