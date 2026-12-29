using System;
using System.Collections.Generic;
using System.Linq;
using BellumCivile.Behaviors;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.Core.ImageIdentifiers;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.SaveSystem;

namespace BellumCivile
{
    public sealed class CourtClientMotionDecision : KingdomDecision
    {
        public sealed class MotionOutcome : DecisionOutcome
        {
            [SaveableField(100)] internal bool Approve;
            internal MotionOutcome(bool approve) { Approve = approve; }
            public override TextObject GetDecisionTitle() => new TextObject(Approve
                ? "{=BC_ClientMotionApprove}Approve" : "{=BC_ClientMotionReject}Reject");
            public override TextObject GetDecisionDescription() => new TextObject(Approve
                ? "{=BC_ClientMotionApproveHint}The Crown should proceed with the motion."
                : "{=BC_ClientMotionRejectHint}The client should remain under the present terms.");
            public override string GetDecisionLink() => null;
            public override ImageIdentifier GetDecisionImageIdentifier() => null;
        }

        [SaveableField(100)] internal string MotionId;
        [SaveableField(101)] internal Kingdom Client;
        [SaveableField(102)] internal bool Integration;
        [SaveableField(103)] internal bool OutcomeRecorded;
        [SaveableField(104)] private float _sharedSupport;

        internal CourtClientMotionDecision(Clan sponsor, string motionId, Kingdom client, bool integration) : base(sponsor)
        {
            MotionId = motionId; Client = client; Integration = integration;
            _sharedSupport = CourtAgendaBehavior.Current?.ClientMotionSharedSupport(sponsor.Kingdom, client, integration) ?? 50f;
        }

        public override bool IsAllowed() => !OutcomeRecorded && CourtAgendaBehavior.Current?.IsClientMotionBallotValid(this) == true;
        protected override bool ShouldBeCancelledInternal() => !IsAllowed();
        protected override bool CanProposerClanChangeOpinion() => true;
        public override bool IsKingsVoteAllowed => true;
        public override Clan DetermineChooser() => Kingdom?.RulingClan;
        public override int GetProposalInfluenceCost() => CourtClientMotionRules.Cost;
        public override TextObject GetGeneralTitle() => CourtClientMotionRules.Label(Integration, Client);
        public override TextObject GetSupportTitle() => GetGeneralTitle();
        public override TextObject GetChooseTitle() => GetGeneralTitle();
        public override TextObject GetSupportDescription() => GetSecondaryEffects();
        public override TextObject GetChooseDescription() => GetSecondaryEffects();
        public override TextObject GetSecondaryEffects() => Integration
            ? CourtAgendaBehavior.Current?.ClientIntegrationTerms(Kingdom, Client)
                ?? new TextObject("{=BC_ClientMotionIntegrateTerms}The client realm will be absorbed. Its houses will keep their existing lands.")
            : new TextObject("{=BC_ClientMotionPunishTerms}End clientage and its protected agreements, and declare war. No land changes hands by this vote.");

        public override IEnumerable<DecisionOutcome> DetermineInitialCandidates() => new DecisionOutcome[] { new MotionOutcome(true), new MotionOutcome(false) };
        public override DecisionOutcome GetQueriedDecisionOutcome(MBReadOnlyList<DecisionOutcome> outcomes) => outcomes.OfType<MotionOutcome>().FirstOrDefault(o => o.Approve);
        public override void DetermineSponsors(MBReadOnlyList<DecisionOutcome> outcomes)
        {
            GetQueriedDecisionOutcome(outcomes)?.SetSponsor(ProposerClan);
        }

        public override float DetermineSupport(Clan clan, DecisionOutcome outcome)
        {
            if (!(outcome is MotionOutcome choice) || clan?.Leader == null || Client?.Leader == null) return 0;
            // Native GetAiChoice only considers overriding after a substantial utility difference.
            if (clan == ProposerClan) return choice.Approve ? 1000f : 0f;
            float support = AddVoterOpinion(new CourtClientMotionOpinion(_sharedSupport), clan, Client, Integration).Support;
            return choice.Approve ? support : 100f - support;
        }

        internal static CourtClientMotionOpinion AddVoterOpinion(CourtClientMotionOpinion opinion, Clan voter, Kingdom client, bool integration)
        {
            var faction = Campaign.Current?.GetCampaignBehavior<FactionManagerBehavior>()?.GetIdeologicalFaction(voter);
            opinion.AddVoterWeights(integration, faction?.Type, voter.Leader.GetRelation(client.Leader),
                MarriageAllianceHelper.HasMarriageAlliance(voter, client.RulingClan));
            if (!integration) opinion.Add(PoliticalContextBehavior.For(voter.Leader).PunitiveSupport, ClientMotionMotive.Punishment);
            return opinion;
        }

        public override void ApplyChosenOutcome(DecisionOutcome chosenOutcome)
        {
            if (!OutcomeRecorded && chosenOutcome is MotionOutcome choice && IsAllowed())
                OutcomeRecorded = CourtAgendaBehavior.Current.RecordClientMotionOutcome(this, choice.Approve);
        }

        public override TextObject GetChosenOutcomeText(DecisionOutcome outcome, SupportStatus status, bool isShortVersion = false) =>
            new TextObject(!OutcomeRecorded ? "{=BC_ClientMotionInvalid}The circumstances have changed. The motion can no longer proceed."
                : outcome is MotionOutcome choice && choice.Approve ? "{=BC_ClientMotionApproved}The Crown has adopted the motion."
                : "{=BC_ClientMotionRejected}The Crown has set the motion aside.");

        public override void ApplySecondaryEffects(MBReadOnlyList<DecisionOutcome> outcomes, DecisionOutcome chosen) { }
    }
}
