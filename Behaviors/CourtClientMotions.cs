using System;
using System.Collections.Generic;
using System.Linq;
using BellumCivile.WarPeace;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    public sealed partial class CourtAgendaBehavior
    {
        private readonly Dictionary<Kingdom, CourtAgendaRecord> _clientIntegrationPressure = new Dictionary<Kingdom, CourtAgendaRecord>();

        private static bool IsClientMotion(CourtAgendaRecord a) => CourtClientMotionRules.IsClientMotion(a?.ObjectiveData?.Kind);
        private static bool IsIntegratingClient(CourtAgendaRecord a) => a?.ObjectiveData?.Kind == CourtClientMotionRules.Integrate;
        private static bool ClientMotionLive(CourtAgendaRecord a) => IsClientMotion(a) && !a.ResultApplied && (a.IsFiled || a.IsUnopened);

        private static bool ClientMotionRulers(Kingdom overlord, Kingdom client) => overlord != client
            && TryGetCourtRuler(overlord, out var crown, out _) && TryGetCourtRuler(client, out var clientHouse, out _)
            && RegencyBehavior.Instance?.TryGetRegency(crown, out _) != true
            && RegencyBehavior.Instance?.TryGetRegency(clientHouse, out _) != true
            && ElectiveSuccessionBehavior.Instance?.PendingDeposition(overlord) == null
            && ElectiveSuccessionBehavior.Instance?.PendingDeposition(client) == null;

        internal bool TryAssessClientMotion(Kingdom overlord, Kingdom client, bool integration, out CourtClientMotionRecord motion)
            => TryAssessClientMotionForWindow(overlord, client, integration, null, out motion);

        private bool TryAssessClientMotionForWindow(Kingdom overlord, Kingdom client, bool integration, double? punitiveDeadline, out CourtClientMotionRecord motion)
        {
            motion = null;
            if (!WarPeaceRevampBehavior.IsRevampEnabled() || !ClientMotionRulers(overlord, client) || overlord.IsAtWarWith(client)) return false;
            var service = ClientKingdomBehavior.Instance;
            var pair = service?.GetClientRecord(client);
            if (pair == null || pair.SuzerainKingdomId != overlord.StringId) return false;
            if (_agendas.Any(a => a.Realm == overlord && a.ClientMotion?.Client == client && (ClientMotionLive(a)
                || a.ObjectiveData?.HasTermSnapshot == true && a.ObjectiveData.DeadlineDay > CampaignTime.Now.ToDays))) return false;

            var titles = Campaign.Current?.GetCampaignBehavior<FeudalTitleBehavior>();
            var clientTitle = titles?.GetKingdomPoliticalTitle(client);
            var crownTitle = titles?.GetKingdomPoliticalTitle(overlord);
            var candidate = new CourtClientMotionRecord { Client = client, Clientage = pair, OverlordRuler = overlord.Leader,
                ClientRuler = client.Leader, ClientCrownId = clientTitle?.TitleId, OverlordCrownId = crownTitle?.TitleId };
            if (!ClientMotionConditions(overlord, candidate, integration)) return false;
            if (integration && !TryReadClientIntegrationHouses(overlord, candidate, out _)) return false;
            double now = CampaignTime.Now.ToDays, end = punitiveDeadline ?? NextEvaluation(overlord).ToDays;
            bool hasTime = integration
                ? CourtClientMotionRules.HasNotice(now, CourtClientMotionRules.IntegrationVoteDay(end, BellumCivileOptions.CourtTermDays))
                : punitiveDeadline.HasValue
                    ? CourtClientMotionRules.HasEmergencyVoteWindow(now, BellumCivileOptions.PoliticalDeliberationDays, end)
                    : now + BellumCivileOptions.PoliticalDeliberationDays < end;
            if (!hasTime) return false;
            motion = candidate;
            return true;
        }

        private static bool SameClientMotion(Kingdom overlord, CourtClientMotionRecord motion) => motion != null
            && ClientMotionRulers(overlord, motion.Client) && overlord.Leader == motion.OverlordRuler && motion.Client.Leader == motion.ClientRuler
            && !overlord.IsAtWarWith(motion.Client) && motion.Clientage != null
            && ClientKingdomBehavior.Instance?.GetClientRecord(motion.Client) == motion.Clientage
            && motion.Clientage.SuzerainKingdomId == overlord.StringId;

        private static bool ClientMotionConditions(Kingdom overlord, CourtClientMotionRecord motion, bool integration)
        {
            if (!WarPeaceRevampBehavior.IsRevampEnabled() || !SameClientMotion(overlord, motion)) return false;
            var client = motion.Client;
            var clients = ClientKingdomBehavior.Instance;
            int relations = client.Leader.GetRelation(overlord.Leader);
            if (integration)
                return CourtClientMotionRules.Integratable((CampaignTime.Now.ToDays - motion.Clientage.PairStartedDay) / CampaignTime.DaysInYear, relations)
                    && ClientIntegrationAvailable(overlord, motion);

            if (relations > CourtClientMotionRules.PunitiveRelation || CampaignTime.Now.ToDays < motion.Clientage.LiberationCooldownUntilDay
                || Current?.LiberationDesireBonus(client, motion.Clientage) <= 0
                || WarPeaceRevampBehavior.HasInternalConflict(overlord) || WarPeaceRevampBehavior.HasInternalConflict(client)) return false;
            var hostages = Campaign.Current?.GetCampaignBehavior<HostagePactBehavior>();
            var permission = Campaign.Current?.Models?.KingdomDecisionPermissionModel;
            if (hostages == null || hostages.HasPactBetween(overlord, client) || permission == null
                || !permission.IsWarDecisionAllowedBetweenKingdoms(overlord, client, out _)
                || Campaign.Current.Models.DiplomacyModel.GetShallowDiplomaticStance(overlord, client).HasValue) return false;
            if (!ModIntegrationHelper.TryReadDiplomacyNonAggressionPact(overlord, client, out bool pact) || pact
                || !ModIntegrationHelper.TryReadDiplomacyWarCooldown(overlord, client, out bool truce) || truce) return false;
            float peaceDays = overlord.GetStanceWith(client).PeaceDeclarationDate.ElapsedDaysUntilNow;
            if (BellumCivileOptions.MinimumPeaceBeforeRenewedWarDays > 0 && peaceDays <= BellumCivileOptions.MinimumPeaceBeforeRenewedWarDays) return false;
            return WarFrontReadinessService.Assess(overlord, client).CanPropose(overlord.RulingClan)
                && CourtClientMotionRules.Punishable(relations, clients.BaselineLibertyDesire(client, overlord, motion.Clientage), true, false);
        }

        internal float ClientMotionSharedSupport(Kingdom overlord, Kingdom client, bool integration)
            => ClientMotionSharedOpinion(overlord, client, integration).SharedSupport;

        private static CourtClientMotionOpinion ClientMotionSharedOpinion(Kingdom overlord, Kingdom client, bool integration)
        {
            var clients = ClientKingdomBehavior.Instance;
            var pair = clients?.GetClientRecord(client);
            if (pair == null) return new CourtClientMotionOpinion(50f);
            float desire = clients.BaselineLibertyDesire(client, overlord, pair);
            bool lawful = clients.IsLawfulClientage(client, overlord);
            return integration
                ? CourtClientMotionOpinion.Shared(true, lawful, overlord.Culture == client.Culture, client.Leader.GetRelation(overlord.Leader),
                    desire, client.Fiefs.Count / (float)Math.Max(1, overlord.Fiefs.Count), 0, 0)
                : CourtClientMotionOpinion.Shared(false, lawful, false, 0, desire, 0,
                    client.CurrentTotalStrength / Math.Max(1f, overlord.CurrentTotalStrength), overlord.FactionsAtWarWith.OfType<Kingdom>().Count());
        }

        internal CampaignTime ClientMotionVoteDate(CourtAgendaRecord agenda, bool integration)
            => !integration ? CampaignTime.Now + CampaignTime.Days(BellumCivileOptions.PoliticalDeliberationDays)
                : CampaignTime.Days((float)CourtClientMotionRules.IntegrationVoteDay(NextEvaluation(agenda.Realm).ToDays, agenda.TermDays));

        internal float ClientIntegrationDesireBonus(Kingdom client, ClientKingdomRecord record)
            => client != null && record != null && _clientIntegrationPressure.TryGetValue(client, out var a)
                && a.IsFiled && !a.ResultApplied && !a.ClientMotion.Approved && a.ClientMotion.Clientage == record
                && a.ObjectiveData.DeadlineDay > CampaignTime.Now.ToDays && WarPeaceRevampBehavior.IsRevampEnabled()
                ? CourtClientMotionRules.IntegrationDesire : 0f;

        private void RecoverClientIntegrationPressure()
        {
            _clientIntegrationPressure.Clear();
            foreach (var agenda in _agendas.Where(a => IsIntegratingClient(a) && a.IsFiled && a.ClientMotion?.Client != null && !a.ResultApplied))
                _clientIntegrationPressure[agenda.ClientMotion.Client] = agenda;
        }

        private void AdvanceClientMotion(CourtAgendaRecord agenda)
        {
            var motion = agenda.ClientMotion;
            bool integration = IsIntegratingClient(agenda);
            if (motion?.Approved == true)
            {
                AdvanceApprovedClientMotion(agenda, integration);
                return;
            }
            if (!ClientMotionLive(agenda)) return;
            if (!SameClientMotion(agenda.Realm, motion) || !WarPeaceRevampBehavior.IsRevampEnabled()
                || CampaignTime.Now.ToDays >= agenda.ObjectiveData.DeadlineDay)
            { FinishClientMotion(agenda, CourtAgendaState.Cancelled, "client_motion_changed"); return; }
            if (agenda.IsUnopened)
            {
                var date = ClientMotionVoteDate(agenda, integration);
                if (!ClientMotionConditions(agenda.Realm, motion, integration)
                    || integration && !CourtClientMotionRules.HasNotice(CampaignTime.Now.ToDays, date.ToDays)
                    || date.ToDays >= agenda.ObjectiveData.DeadlineDay || !TryFileClientMotion(agenda, date))
                { FinishClientMotion(agenda, CourtAgendaState.NotProposed, "client_motion_unavailable"); return; }
                NotifyAgenda(agenda);
                return;
            }
            if (!agenda.VoteDate.IsPast) return;
            if (!ClientMotionConditions(agenda.Realm, motion, integration)
                || integration && motion.ClientRuler == Hero.MainHero && !motion.NoticeShown)
            { FinishClientMotion(agenda, CourtAgendaState.Cancelled, "client_motion_no_longer_eligible"); return; }
            if (agenda.State == CourtAgendaState.Voting)
            {
                if (!agenda.Realm.UnresolvedDecisions.OfType<CourtClientMotionDecision>().Any(d => d.MotionId == agenda.IntegrationId))
                    FinishClientMotion(agenda, CourtAgendaState.Cancelled, "client_motion_ballot_missing");
                return;
            }
            if (integration && !TryReadClientIntegrationHouses(agenda.Realm, motion, out _))
            { FinishClientMotion(agenda, CourtAgendaState.Cancelled, "client_obligations_at_vote"); return; }
            var ballot = new CourtClientMotionDecision(agenda.Sponsor, agenda.IntegrationId, motion.Client, integration);
            agenda.State = CourtAgendaState.Voting;
            IdeologyBehavior.AddDecisionAsModAction(agenda.Realm, ballot);
        }

        private bool TryFileClientMotion(CourtAgendaRecord agenda, CampaignTime date)
        {
            if (!TryPay(agenda, CourtClientMotionRules.Cost)) return false;
            agenda.SessionDate = CampaignTime.Now;
            agenda.VoteDate = date;
            agenda.State = CourtAgendaState.Deliberating;
            agenda.ObjectiveData.Activate();
            if (IsIntegratingClient(agenda)) _clientIntegrationPressure[agenda.ClientMotion.Client] = agenda;
            return true;
        }

        private CourtAgendaRecord FindClientMotion(CourtClientMotionDecision decision) => _agendas.FirstOrDefault(a =>
            IsClientMotion(a) && a.Realm == decision.Kingdom && a.Sponsor == decision.ProposerClan && a.IntegrationId == decision.MotionId
            && a.ClientMotion?.Client == decision.Client && IsIntegratingClient(a) == decision.Integration);

        internal bool IsClientMotionBallotValid(CourtClientMotionDecision decision)
        {
            var agenda = FindClientMotion(decision);
            return agenda != null && agenda.State == CourtAgendaState.Voting && !agenda.ResultApplied && !agenda.ClientMotion.Approved
                && CampaignTime.Now.ToDays < agenda.ObjectiveData.DeadlineDay
                && ClientMotionConditions(agenda.Realm, agenda.ClientMotion, decision.Integration);
        }

        internal bool RecordClientMotionOutcome(CourtClientMotionDecision decision, bool approve)
        {
            var agenda = FindClientMotion(decision);
            if (agenda == null || agenda.ResultApplied || agenda.ClientMotion.Approved) return false;
            if (approve) { agenda.ClientMotion.Approved = true; ClearClientMotionPledges(agenda); }
            else FinishClientMotion(agenda, CourtAgendaState.Defeated, "client_motion_rejected", removeBallot: false);
            return true;
        }

        private void AdvanceApprovedClientMotion(CourtAgendaRecord agenda, bool integration)
        {
            var motion = agenda.ClientMotion;
            if (integration && motion.Integration != null)
            {
                if (TryAdvanceClientIntegration(agenda)) FinishClientMotion(agenda, CourtAgendaState.Completed, "client_integrated");
                return;
            }
            if (!ClientMotionConditions(agenda.Realm, motion, integration))
            { FinishClientMotion(agenda, CourtAgendaState.Cancelled, "client_motion_invalid_at_execution"); return; }
            if (integration)
            {
                if (!TryCaptureClientIntegration(agenda)) FinishClientMotion(agenda, CourtAgendaState.Cancelled, "client_integration_unsafe");
                else if (TryAdvanceClientIntegration(agenda)) FinishClientMotion(agenda, CourtAgendaState.Completed, "client_integrated");
                return;
            }
            bool war = ClientKingdomBehavior.Instance?.TryDeclarePunitiveWar(agenda.Realm, motion) == true;
            FinishClientMotion(agenda, war ? CourtAgendaState.Completed : CourtAgendaState.Cancelled,
                war ? "punitive_war_started" : "punitive_declaration_failed");
        }

        private void MaintainApprovedClientMotions()
        {
            foreach (var agenda in _agendas.Where(a => ClientMotionLive(a) && a.ClientMotion?.Approved == true).ToArray())
                AdvanceApprovedClientMotion(agenda, IsIntegratingClient(agenda));
        }

        private void RemoveClientMotionBallot(CourtAgendaRecord agenda)
        {
            if (agenda.ClientMotion?.Client is Kingdom client && _clientIntegrationPressure.TryGetValue(client, out var active) && active == agenda)
                _clientIntegrationPressure.Remove(client);
            foreach (var ballot in agenda.Realm.UnresolvedDecisions.OfType<CourtClientMotionDecision>()
                .Where(d => d.MotionId == agenda.IntegrationId).ToArray()) agenda.Realm.RemoveDecision(ballot);
        }

        private void FinishClientMotion(CourtAgendaRecord agenda, CourtAgendaState state, string reason, bool removeBallot = true)
        {
            if (agenda.ResultApplied) return;
            ClearClientMotionPledges(agenda);
            if (removeBallot) RemoveClientMotionBallot(agenda);
            else if (agenda.ClientMotion?.Client is Kingdom clientRealm) _clientIntegrationPressure.Remove(clientRealm);
            agenda.State = state;
            agenda.PaymentSettled = agenda.ResultApplied = true;
            agenda.ResultVisibleUntil = CampaignTime.Now + CampaignTime.Days(7);
            agenda.ObjectiveData.Finish(state == CourtAgendaState.Completed ? CourtObjectiveState.Succeeded
                : state == CourtAgendaState.Defeated ? CourtObjectiveState.Failed : CourtObjectiveState.Cancelled,
                state == CourtAgendaState.Completed ? CourtObjectiveCredit.Sponsor : CourtObjectiveCredit.None, reason);
            BellumCivileLogger.Log($"Client crown motion resolved; realm={agenda.Realm.StringId}; client={agenda.ObjectiveData.TargetId}; kind={agenda.ObjectiveData.Kind}; reason={reason}.");
            var client = agenda.ClientMotion?.Client;
            if (agenda.PaidInfluence > 0 && (Clan.PlayerClan?.Kingdom == agenda.Realm || agenda.ClientMotion?.ClientRuler == Hero.MainHero))
                BellumCivileNotifications.ShowPersonal(new TextObject(state == CourtAgendaState.Completed && IsIntegratingClient(agenda)
                    ? "{=BC_ClientMotionIntegrated}{CLIENT} now answers directly to the Crown of {REALM}. Its houses retain their lands."
                    : state == CourtAgendaState.Completed ? "{=BC_ClientMotionWarBegan}The Crown of {REALM} has cast off its compact with {CLIENT} and declared war."
                    : "{=BC_ClientMotionEnded}The Crown's motion concerning {CLIENT} has fallen. Its clientage has not changed by this vote.")
                    .SetTextVariable("CLIENT", client?.Name ?? TextObject.GetEmpty()).SetTextVariable("REALM", agenda.Realm.Name), BellumNotificationColors.Politics);
        }

        private bool ProcessClientIntegrationInquiry()
        {
            var agenda = _agendas.FirstOrDefault(a => IsIntegratingClient(a) && a.IsFiled && !a.ResultApplied && !a.ClientMotion.Approved
                && !a.ClientMotion.NoticeShown && a.ClientMotion.ClientRuler == Hero.MainHero && SameClientMotion(a.Realm, a.ClientMotion));
            if (agenda == null || !CourtClientMotionRules.HasNotice(CampaignTime.Now.ToDays, agenda.VoteDate.ToDays)) return false;
            var text = new TextObject("{=BC_ClientMotionMessenger}A messenger from {RULER} brings word that the Crown's lords are considering the union of your realm with {REALM}. The council will give its answer on {DATE}, in {DAYS} days.\n\nIf the motion passes, your realm will cease to stand apart. Your house will keep its lands, but you will hold them as a vassal. If you mean to stand for your independence, you must take up arms before the council gives its answer.")
                .SetTextVariable("RULER", agenda.ClientMotion.OverlordRuler.Name).SetTextVariable("REALM", agenda.Realm.Name)
                .SetTextVariable("DATE", agenda.VoteDate.ToString()).SetTextVariable("DAYS", (int)Math.Ceiling(agenda.VoteDate.RemainingDaysFromNow));
            InformationManager.ShowInquiry(new InquiryData(new TextObject("{=BC_ClientMotionMessengerTitle}The Crown Deliberates").ToString(),
                text.ToString(), true, false, new TextObject("{=BC_ClientMotionUnderstood}Understood").ToString(), null, null, null), true);
            agenda.ClientMotion.NoticeShown = true;
            return true;
        }
    }
}
