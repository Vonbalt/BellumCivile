using System.Linq;
using BellumCivile.Behaviors;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Localization;
using Context = BellumCivile.Behaviors.PoliticalContextBehavior;

namespace BellumCivile
{
    internal static class TraditionCourt
    {
        internal static bool CanJoin(Clan clan, FactionObject existing) =>
            Context.HasFaith && !string.IsNullOrEmpty(Context.Faith(clan?.Leader))
            && (existing == null || !string.IsNullOrEmpty(existing.TraditionFaith));

        internal static TextObject Block(Clan clan, FactionObject existing) =>
            CanJoin(clan, existing) ? null
                : new TextObject("{=BC_TraditionNoFaith}Your house must profess a faith before it can take up this cause.");

        internal static void ReviewFaith(FactionObject faction)
        {
            if (!Context.HasFaith || string.IsNullOrEmpty(faction.TraditionFaith)) return;
            var realm = faction.ParentKingdom;
            string previous = faction.TraditionFaith;
            faction.ReviewTraditionFaith(faction.Members
                .Where(c => CourtMembershipEligibility.CanBelong(c, realm)).Distinct().Select(c => Context.Faith(c.Leader)));
            if (previous == faction.TraditionFaith) return;
            string name = Context.FaithName(faction.TraditionFaith);
            if (!string.IsNullOrEmpty(name))
                BellumCivileNotifications.Show(
                    new TextObject("{=BC_TraditionNewFaith}The houses of the {FACTION} have pledged to uphold a new faith: {FAITH}.")
                        .SetTextVariable("FACTION", faction.GetProseName()).SetTextVariable("FAITH", name),
                    BellumNotificationColors.Politics, primaryKingdom: realm);
        }

        internal static bool? SameCulture(FactionObject faction, Kingdom opponent)
        {
            var culture = faction.ParentKingdom?.Culture;
            return culture != null && opponent.Culture != null ? (bool?)(culture == opponent.Culture) : null;
        }

        internal static int WarPreference(FactionObject faction, Kingdom opponent)
        {
            if (faction?.Type != FactionType.Tradition || !Context.HasFaith || opponent == null
                || BellumKingdomVisibilityHelper.IsTemporaryBellumKingdom(opponent)) return 0;
            return TraditionRules.WarPreference(Context.Compare(faction.TraditionFaith, opponent.RulingClan?.Leader), SameCulture(faction, opponent));
        }

        internal static void Reconcile(FactionObject faction, FactionManagerBehavior manager)
        {
            if (!Context.Started) return;
            if (Context.FaithUnavailable || string.IsNullOrEmpty(faction.TraditionFaith))
                foreach (var member in faction.Members.ToList()) faction.RemoveMember(member);
            if (faction.Members.Count == 0) manager.RemoveFaction(faction);
        }
    }
}
