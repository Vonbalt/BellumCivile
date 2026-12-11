using System;
using System.Linq;
using BellumCivile.Behaviors;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Localization;
using TaleWorlds.SaveSystem;

namespace BellumCivile
{
    internal static class CourtClientMotionRules
    {
        internal const string Integrate = "client_integration", Punish = "client_punitive_expedition";
        internal const int Cost = 100, MinimumNoticeDays = 14, IntegrationDesire = 25;
        internal const int IntegrationYears = 10, IntegrationRelation = 60, PunitiveRelation = -60, PunitiveDesire = 75;

        internal static bool IsClientMotion(string kind) => kind == Integrate || kind == Punish;
        internal static double IntegrationVoteDay(double end, double length) => end - Math.Max(1, Math.Floor(length / 8));
        internal static bool HasNotice(double now, double vote) => vote - now >= MinimumNoticeDays;
        internal static bool Integratable(double years, int relation) => years >= IntegrationYears && relation >= IntegrationRelation;
        internal static bool Punishable(int relation, float baseline, bool preparing, bool grace) =>
            !grace && preparing && relation <= PunitiveRelation && baseline >= PunitiveDesire;
        // Allow the native two-day ballot and the next daily court tick to carry out its result.
        internal static bool HasEmergencyVoteWindow(double now, int deliberationDays, double deadline)
            => now + deliberationDays + 3 < deadline;

        internal static double EmergencyExpeditionChance(float readiness, int fronts, int mercy, int calculating, int valor)
        {
            if (float.IsNaN(readiness) || readiness < 100f) return 0;
            double margin = Math.Min(50, readiness - 100);
            double urgency = 35 + .6 * margin - 10 * mercy + 5 * valor - 10 * fronts;
            urgency += calculating * (margin / 5 - 5 - 3 * fronts);
            return Math.Max(5, Math.Min(90, urgency));
        }
        internal static int FactionLean(bool integration, FactionType? faction) => integration
            ? faction == FactionType.Liberty ? 12 : faction == FactionType.Nobility ? -12 : 0
            : faction == FactionType.Glory ? 12 : faction == FactionType.Liberty ? -12 : 0;

        internal static TextObject Label(bool integration, Kingdom client) => new TextObject(integration
            ? "{=BC_ClientMotionIntegrate}Integrate {CLIENT}" : "{=BC_ClientMotionPunish}Punitive expedition against {CLIENT}")
            .SetTextVariable("CLIENT", client?.Name ?? TextObject.GetEmpty());
    }

    public sealed class CourtClientMotionRecord
    {
        [SaveableField(1)] internal Kingdom Client;
        [SaveableField(2)] internal ClientKingdomRecord Clientage;
        [SaveableField(3)] internal Hero OverlordRuler;
        [SaveableField(4)] internal Hero ClientRuler;
        [SaveableField(5)] internal bool NoticeShown;
        [SaveableField(6)] internal bool Approved;
        [SaveableField(7)] internal RealmUnionRecord Integration;
        [SaveableField(8)] internal string ClientCrownId;
        [SaveableField(9)] internal string OverlordCrownId;
        [SaveableField(10)] internal System.Collections.Generic.Dictionary<string, int> Lobbying;
    }

    internal sealed class CourtClientMotionObjectiveSource : ICourtAgendaObjectiveSource
    {
        public string Kind { get; }
        internal CourtClientMotionObjectiveSource(string kind) { Kind = kind; }

        public System.Collections.Generic.IEnumerable<CourtObjectiveCandidate> FindCandidates(CourtTermContext context, CourtObjectiveOwner owner)
        {
            if (owner.Faction != null || owner.Sponsor != context.Realm.RulingClan || !WarPeaceRevampBehavior.IsRevampEnabled()) yield break;
            var clients = ClientKingdomBehavior.Instance;
            if (clients == null) yield break;
            foreach (var client in clients.GetClients(context.Realm))
                yield return new CourtObjectiveCandidate(client.StringId, Kind);
        }

        public CourtObjectiveEvaluation EvaluateCandidate(CourtTermContext context, CourtObjectiveOwner owner, CourtObjectiveCandidate candidate)
        {
            var court = CourtAgendaBehavior.Current;
            var client = ClientKingdomBehavior.Instance?.GetClients(context.Realm).FirstOrDefault(k => k.StringId == candidate.TargetId);
            bool integration = Kind == CourtClientMotionRules.Integrate;
            if (court == null || owner.Faction != null || owner.Sponsor != context.Realm.RulingClan || candidate.ActionId != Kind
                || !court.TryAssessClientMotion(context.Realm, client, integration, out _))
                return new CourtObjectiveEvaluation(false, false, new CourtObjectiveWeight(0), "client_motion_unavailable");

            var vote = new CourtClientMotionDecision(owner.Sponsor, null, client, integration);
            var forecast = context.ManualSelection ? null : context.Forecast(vote, vote.GetProposalInfluenceCost(),
                new CourtClientMotionDecision.MotionOutcome(true), new CourtClientMotionDecision.MotionOutcome(false));
            return new CourtObjectiveEvaluation(true, context.ManualSelection || forecast?.Viable == true,
                new CourtObjectiveWeight(integration ? 1.25 : 1.0), integration ? "client_integration" : "client_open_defiance");
        }

        public void ApplySelection(CourtAgendaRecord agenda, CourtObjectiveChoice choice)
        {
            var previous = agenda.GetObjective();
            var client = ClientKingdomBehavior.Instance?.GetClients(agenda.Realm).FirstOrDefault(k => k.StringId == choice.Candidate.TargetId);
            bool integration = Kind == CourtClientMotionRules.Integrate;
            agenda.ObjectiveData = new CourtObjectiveRecord { Kind = Kind, TargetId = choice.Candidate.TargetId, ActionId = Kind };
            var court = CourtAgendaBehavior.Current;
            if (previous.HasTermSnapshot) agenda.ObjectiveData.FreezeTerm(previous.SelectedDay,
                agenda.Manual && court != null ? court.NextEvaluation(agenda.Realm).ToDays : previous.DeadlineDay);
            if (court?.TryAssessClientMotion(agenda.Realm, client, integration, out var facts) == true)
                agenda.ClientMotion = facts;
            agenda.PolicyId = null;
        }
    }
}
