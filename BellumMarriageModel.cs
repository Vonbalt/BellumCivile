using BellumCivile.Behaviors;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.CampaignBehaviors;

namespace BellumCivile
{
    /// <summary>
    /// Uses the agreed household during weddings, with an explicit treaty exception.
    /// </summary>
    public class BellumMarriageModel : DefaultMarriageModel
    {
        public override int MinimumMarriageAgeMale => BellumCivileOptions.AdulthoodAge;

        public override int MinimumMarriageAgeFemale => BellumCivileOptions.AdulthoodAge;

        public override bool IsSuitableForMarriage(Hero hero)
        {
            if (BetrothalBehavior.BlocksParticipant(hero)) return false;
            if (CrownAccessionBehavior.Instance?.IsHouseholdReservedForMarriage(hero) == true) return false;
            var agreement = PlayerMarriageValidationScope.Current;
            bool allowCompanion = (BellumCivileOptions.EnableBellumStrategicMarriageLogic
                || agreement != null && (agreement.Player == hero || agreement.Other == hero)
                || BetrothalBehavior.IsWeddingRetainer(hero))
                && MarriageParticipantPolicy.IsCompanion(hero);
            if (!allowCompanion
                && (!MarriageProspectEvaluation.Active || BellumMarriageStrategyHelper.MarriageParticipantReady(hero)))
                return base.IsSuitableForMarriage(hero);
            if (hero?.IsAlive != true || !(hero.IsActive || hero.IsFugitive || hero.IsPrisoner)
                || hero.Spouse != null || !MarriageParticipantPolicy.IsParticipant(hero)
                || hero.IsMinorFactionHero || hero.IsNotable || hero.IsTemplate
                || RegencyBehavior.Instance?.IsGeneratedRegent(hero) == true)
                return false;
            if (!MarriageProspectEvaluation.Active && (!hero.IsActive
                || hero.PartyBelongedTo?.MapEvent != null || hero.PartyBelongedTo?.Army != null)) return false;
            var offers = Campaign.Current.GetCampaignBehavior<IMarriageOfferCampaignBehavior>();
            return offers?.IsHeroEngaged(hero) != true
                && hero.Age >= (hero.IsFemale ? MinimumMarriageAgeFemale : MinimumMarriageAgeMale);
        }

        public override bool IsCoupleSuitableForMarriage(Hero firstHero, Hero secondHero)
        {
            if (BetrothalBehavior.BlocksWedding(firstHero, secondHero)
                || CrownAccessionBehavior.Instance?.IsHouseholdReservedForMarriage(firstHero) == true
                || CrownAccessionBehavior.Instance?.IsHouseholdReservedForMarriage(secondHero) == true
                || RegencyBehavior.Instance?.IsGeneratedRegent(firstHero) == true
                || RegencyBehavior.Instance?.IsGeneratedRegent(secondHero) == true)
            {
                return false;
            }

            var agreement = PlayerMarriageAgreementBehavior.Instance?.Find(firstHero, secondHero);
            if (!MarriageParticipantPolicy.SameMarriageStanding(firstHero, secondHero)
                && !BetrothalBehavior.AllowsRetainerWedding(firstHero, secondHero)
                && PlayerMarriageValidationScope.Current?.AllowsRetainerElevation(firstHero, secondHero) != true
                && !(agreement?.Accepted == true && !agreement.StandingRequired)
                && !(agreement == null && (PlayerMarriageAgreementBehavior.Waiting?.TryGetValue(firstHero, out var firstPartner) == true && firstPartner == secondHero
                    || PlayerMarriageAgreementBehavior.Waiting?.TryGetValue(secondHero, out var secondPartner) == true && secondPartner == firstHero))) return false;
            if (agreement?.Accepted == true && !MarriageProspectEvaluation.Active
                && !PlayerMarriageAgreementBehavior.CanFund(agreement)) return false;
            using (agreement == null && PlayerMarriageValidationScope.Current == null
                ? null : new PlayerMarriageValidationScope(agreement))
                return base.IsCoupleSuitableForMarriage(firstHero, secondHero);
        }

        public override Clan GetClanAfterMarriage(Hero firstHero, Hero secondHero)
        {
            if (TreatyMarriageClanContext.TryResolve(firstHero, secondHero, out Clan treatyClan))
                return treatyClan;
            if (NpcMarriageClanContext.TryResolve(firstHero, secondHero, out Clan agreedClan)) return agreedClan;
            var agreement = PlayerMarriageAgreementBehavior.Instance?.Find(firstHero, secondHero);
            if (agreement != null) return agreement.Destination;
            return base.GetClanAfterMarriage(firstHero, secondHero);
        }
    }
}
