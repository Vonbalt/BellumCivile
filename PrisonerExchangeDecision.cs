using System;
using System.Collections.Generic;
using System.Linq;
using BellumCivile.Behaviors;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.Core.ImageIdentifiers;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.SaveSystem;

namespace BellumCivile
{
    public sealed class PrisonerExchangeDecision : KingdomDecision
    {
        public sealed class Outcome : DecisionOutcome
        {
            [SaveableField(100)] internal bool Approve;
            internal Outcome(bool approve) { Approve = approve; }
            public override TextObject GetDecisionTitle() => new TextObject(Approve
                ? "{=BC_ExchangeFor}Offer an exchange" : "{=BC_ExchangeAgainst}Keep the prisoners");
            public override TextObject GetDecisionDescription() => new TextObject(Approve
                ? "{=BC_ExchangeForHint}Send an envoy to seek the return of our captives."
                : "{=BC_ExchangeAgainstHint}Leave each house to negotiate its own ransoms.");
            public override string GetDecisionLink() => null;
            public override ImageIdentifier GetDecisionImageIdentifier() => null;
        }

        [SaveableField(100)] internal string MotionId;
        [SaveableField(101)] internal Kingdom Target;
        [SaveableField(102)] internal bool OutcomeRecorded;
        private PrisonerExchange _plan;

        internal PrisonerExchangeDecision(Clan sponsor, string id, PrisonerExchange plan) : base(sponsor)
        { MotionId = id; Target = plan.Target; _plan = plan; }

        public override bool IsAllowed()
        {
            if (OutcomeRecorded || CourtAgendaBehavior.Current?.ExchangeBallotLive(this) != true) return false;
            _plan = PrisonerExchange.Read(Kingdom, Target);
            return _plan != null;
        }
        protected override bool ShouldBeCancelledInternal() => !IsAllowed();
        protected override bool CanProposerClanChangeOpinion() => true;
        public override bool IsKingsVoteAllowed => true;
        public override Clan DetermineChooser() => Kingdom?.RulingClan;
        public override int GetProposalInfluenceCost() => PrisonerExchange.Cost(ProposerClan);
        public override TextObject GetGeneralTitle() => PrisonerExchange.Label(Target);
        public override TextObject GetSupportTitle() => GetGeneralTitle();
        public override TextObject GetChooseTitle() => GetGeneralTitle();
        public override TextObject GetSupportDescription() => GetSecondaryEffects();
        public override TextObject GetChooseDescription() => GetSecondaryEffects();
        public override TextObject GetSecondaryEffects()
        {
            _plan = PrisonerExchange.Read(Kingdom, Target);
            return _plan == null ? new TextObject("{=BC_ExchangeInvalid}The proposed exchange can no longer take place.")
                : new TextObject("{=BC_ExchangeBallot}Shall we offer to return a prisoner for each of our own? The other ruler must agree. Only those still in captivity can be exchanged.\n\n{NAMES}")
                    .SetTextVariable("NAMES", _plan.Names());
        }

        public override IEnumerable<DecisionOutcome> DetermineInitialCandidates() => new DecisionOutcome[] { new Outcome(true), new Outcome(false) };
        public override DecisionOutcome GetQueriedDecisionOutcome(MBReadOnlyList<DecisionOutcome> outcomes) =>
            outcomes.OfType<Outcome>().FirstOrDefault(o => o.Approve);
        public override void DetermineSponsors(MBReadOnlyList<DecisionOutcome> outcomes) =>
            GetQueriedDecisionOutcome(outcomes)?.SetSponsor(ProposerClan);

        public override float DetermineSupport(Clan clan, DecisionOutcome outcome)
        {
            if (!(outcome is Outcome choice) || clan?.Leader == null) return 0;
            if (clan == ProposerClan) return choice.Approve ? 100f : 0f;
            if (_plan == null) _plan = PrisonerExchange.Read(Kingdom, Target);
            if (_plan == null) return 0;
            float support = Opinion(_plan, clan).Support;
            return choice.Approve ? support : 100f - support;
        }

        internal static CourtClientMotionOpinion Opinion(PrisonerExchange plan, Clan voter)
        {
            if (plan == null) return new CourtClientMotionOpinion(50);
            var faction = Campaign.Current?.GetCampaignBehavior<FactionManagerBehavior>()?.GetIdeologicalFaction(voter);
            float? score = plan.War == null ? (float?)null :
                plan.War.AttackerKingdomId == plan.Realm.StringId ? plan.War.Score : -plan.War.Score;
            var opinion = Weights(faction?.Type, voter.Leader.GetTraitLevel(DefaultTraits.Mercy), score,
                plan.Returning.Any(h => h.Clan == voter && HouseholdMembership.IsFamily(h)),
                plan.Returning.Any(h => h != voter.Leader && voter.Leader.GetRelation(h) >= 60),
                plan.Released.Any(h => RetainedTreatyPrisonerBehavior.GetHoldingSettlement(h)?.OwnerClan == voter
                    || h.PartyBelongedToAsPrisoner?.MobileParty?.ActualClan == voter));
            opinion.Add(PoliticalContextBehavior.For(voter.Leader).ExchangeSupport, ClientMotionMotive.ExchangeMercy);
            return opinion;
        }

        internal static CourtClientMotionOpinion Weights(FactionType? faction, int mercy, float? score, bool family, bool friend, bool custodian)
        {
            var opinion = new CourtClientMotionOpinion(50);
            if (family) opinion.Add(40, ClientMotionMotive.ExchangeFamily);
            if (friend) opinion.Add(15, ClientMotionMotive.ExchangeFriend);
            if (custodian) opinion.Add(-10, ClientMotionMotive.ExchangeCaptor);
            opinion.Add(faction == FactionType.Liberty ? 20 : faction == FactionType.Glory ? -15 : 0, ClientMotionMotive.CourtFaction);
            opinion.Add(10 * mercy, ClientMotionMotive.ExchangeMercy);
            if (score.HasValue) opinion.Add(Math.Max(-15f, Math.Min(15f, -score.Value * .15f)), ClientMotionMotive.ExchangeFront);
            else opinion.Add(15, ClientMotionMotive.ExchangePeace);
            return opinion;
        }

        public override void ApplyChosenOutcome(DecisionOutcome outcome)
        {
            if (outcome is Outcome choice && IsAllowed())
                OutcomeRecorded = CourtAgendaBehavior.Current.RecordExchangeVote(this, choice.Approve);
        }
        public override TextObject GetChosenOutcomeText(DecisionOutcome outcome, SupportStatus status, bool isShortVersion = false) =>
            new TextObject(!OutcomeRecorded ? "{=BC_ExchangeInvalid}The proposed exchange can no longer take place."
                : outcome is Outcome choice && choice.Approve ? "{=BC_ExchangeApproved}The council has agreed to send an envoy to arrange the exchange."
                : "{=BC_ExchangeDefeated}The council has refused to offer an exchange.");
        public override void ApplySecondaryEffects(MBReadOnlyList<DecisionOutcome> outcomes, DecisionOutcome chosen) { }
    }
}
