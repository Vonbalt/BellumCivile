using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.Core;

namespace BellumCivile.Behaviors
{
    public sealed partial class CourtAgendaBehavior
    {
        private readonly List<CourtAgendaRecord> _pendingPunitiveReviews = new List<CourtAgendaRecord>();

        private void QueuePunitiveReview(CourtAgendaRecord agenda)
        {
            if (IsLiberation(agenda) && agenda.IsOngoingObjective && !agenda.ResultApplied
                && agenda.Liberation?.Activated == true && !agenda.Liberation.PunitiveReviewHandled)
                _pendingPunitiveReviews.Add(agenda);
        }

        private void RecoverPunitiveReviews()
        {
            _pendingPunitiveReviews.Clear();
            foreach (var agenda in _agendas) QueuePunitiveReview(agenda);
        }

        private void MaintainPunitiveReviews()
        {
            if (_pendingPunitiveReviews.Count == 0) return;
            var reviews = _pendingPunitiveReviews.ToArray();
            _pendingPunitiveReviews.Clear();
            foreach (var preparation in reviews)
            {
                if (preparation.Liberation.PunitiveReviewHandled) continue;
                preparation.Liberation.PunitiveReviewHandled = true;
                if (IsActiveLiberationPreparation(preparation)) ReviewPunitiveEmergency(preparation);
            }
        }

        private static bool CanSetAsideCrownAgenda(CourtAgendaRecord agenda)
            => agenda.Faction == null && !agenda.Manual && !agenda.ResultApplied && !agenda.PaymentSettled
                && agenda.PaidInfluence == 0 && agenda.SubstitutionInfluencePaid == 0 && !agenda.CrisisInterventionPending
                && (agenda.State == CourtAgendaState.Announced || agenda.State == CourtAgendaState.NotProposed)
                && !IsRoyalPeace(agenda) && !IsCouncil(agenda) && !IsClientMotion(agenda)
                && agenda.ObjectiveData?.Kind != CourtExecutiveRules.Decree && agenda.ObjectiveData?.Kind != CourtExecutiveRules.Treason;

        private bool TryGetPunitiveCrownSlot(Kingdom realm, out Clan crown, out Hero ruler, out CourtAgendaRecord replaced)
        {
            replaced = null;
            if (!TryGetCourtRuler(realm, out crown, out ruler) || crown == Clan.PlayerClan) return false;
            var sponsor = crown;
            if (HasPendingRoyalPeace(realm)
                || _decreeCases.Any(c => c.Realm == realm && !c.Closed)
                || realm.UnresolvedDecisions.Any(d => d.ProposerClan == sponsor)
                || _agendas.Any(a => a.Realm == realm && a.Faction == null && (a.IsFiled || a.IsOngoingObjective))) return false;
            var current = GetAgenda(realm, null);
            if (current != null && (current.IsUnopened || current.State == CourtAgendaState.NotProposed && !current.PaymentSettled))
            {
                if (!CanSetAsideCrownAgenda(current)) return false;
                replaced = current;
            }
            return true;
        }

        private void ReviewPunitiveEmergency(CourtAgendaRecord preparation)
        {
            var overlord = preparation.Liberation.Suzerain;
            var client = preparation.Realm;
            double deadline = preparation.ObjectiveData.DeadlineDay;
            if (!CourtClientMotionRules.HasEmergencyVoteWindow(CampaignTime.Now.ToDays, BellumCivileOptions.PoliticalDeliberationDays, deadline)
                || !TryGetPunitiveCrownSlot(overlord, out var crown, out var ruler, out var replaced)
                || !NpcInfluenceBudgetService.CanAfford(crown, CourtClientMotionRules.Cost, NpcInfluenceExpenseKind.Discretionary)
                || !TryAssessClientMotionForWindow(overlord, client, false, deadline, out var motion)
                || ClientKingdomBehavior.Instance?.TryGetLiberationThreat(client.RulingClan, out float readiness) != true) return;

            int fronts = overlord.FactionsAtWarWith.OfType<Kingdom>().Count();
            double chance = CourtClientMotionRules.EmergencyExpeditionChance(readiness, fronts, ruler.GetTraitLevel(DefaultTraits.Mercy),
                ruler.GetTraitLevel(DefaultTraits.Calculating), ruler.GetTraitLevel(DefaultTraits.Valor));
            double roll = MBRandom.RandomFloat * 100;
            BellumCivileLogger.Log($"Punitive expedition reviewed; overlord={overlord.StringId}; client={client.StringId}; readiness={readiness:0.0}; chance={chance:0.0}; roll={roll:0.0}.");
            if (roll >= chance) return;

            var vote = new CourtClientMotionDecision(crown, null, client, false);
            if (!CourtPolicyForecast.Calculate(vote, CourtClientMotionRules.Cost,
                new CourtClientMotionDecision.MotionOutcome(true), new CourtClientMotionDecision.MotionOutcome(false)).Viable) return;

            FileEmergencyExpedition(overlord, crown, motion, deadline, replaced);
        }

        private void FileEmergencyExpedition(Kingdom overlord, Clan crown, CourtClientMotionRecord motion, double deadline, CourtAgendaRecord replaced)
        {
            var agenda = new CourtAgendaRecord { Realm = overlord, Sponsor = crown, ClientMotion = motion, State = CourtAgendaState.Announced,
                ObjectiveData = new CourtObjectiveRecord { Kind = CourtClientMotionRules.Punish, TargetId = motion.Client.StringId, ActionId = CourtClientMotionRules.Punish } };
            agenda.ObjectiveData.FreezeTerm(CampaignTime.Now.ToDays, deadline);
            var voteDate = ClientMotionVoteDate(agenda, false);
            agenda.FreezeSchedule(BellumCivileOptions.CourtTermDays, BellumCivileOptions.PoliticalDeliberationDays, voteDate);
            if (!TryFileClientMotion(agenda, voteDate)) return;
            _agendas.Add(agenda);
            if (replaced != null) Cancel(replaced, "crown_agenda_set_aside_for_punitive_expedition");
            NotifyAgenda(agenda);
        }
    }
}
