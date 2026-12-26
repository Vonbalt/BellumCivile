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

        internal static int CouncilWarPreference(Clan voter, Kingdom opponent, bool ordinaryWar)
        {
            if ((!Context.HasTraits && !Context.HasFaith) || opponent == null
                || BellumKingdomVisibilityHelper.IsTemporaryBellumKingdom(opponent)) return 0;

            int raids = 0, devotion = 0;
            if (ordinaryWar && Context.HasTraits && !BellumKingdomVisibilityHelper.IsTemporaryBellumKingdom(voter.Kingdom))
                PersonalWarPreference(voter.Leader, opponent, out raids, out devotion);

            var faction = Context.HasFaith ? FactionManagerBehavior.Instance?.GetIdeologicalFaction(voter) : null;
            if (faction?.Type != FactionType.Tradition) return raids + devotion;
            return raids + TraditionRules.WarPreference(Context.Compare(faction.TraditionFaith, opponent.RulingClan?.Leader),
                SameCulture(faction, opponent), devotion);
        }

        internal static void PersonalWarPreference(Hero lord, Kingdom opponent, out int raids, out int devotion)
        {
            var traits = Context.For(lord);
            raids = traits.RaidPreference;
            devotion = traits.Observance != 0 && Context.HasFaith
                ? traits.ReligiousWarPreference(Context.Relationship(lord, opponent.RulingClan?.Leader)) : 0;
        }

        internal static void Reconcile(FactionObject faction, FactionManagerBehavior manager)
        {
            if (!Context.Started) return;
            bool retired = Context.FaithUnavailable || string.IsNullOrEmpty(faction.TraditionFaith);
            if (retired)
                foreach (var member in faction.Members.ToList()) faction.RemoveMember(member);
            if (faction.Members.Count == 0 && (retired || !faction.HasAbsentHouses)) manager.RemoveFaction(faction);
        }
    }
}
