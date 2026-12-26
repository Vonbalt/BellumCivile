using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    public sealed partial class CourtAgendaBehavior
    {
        private const int ClientMotionPersuasionFailed = 2;

        private static bool CanLobbyClientMotionSpeaker(Hero speaker, Kingdom realm)
            => realm != null && WarPeaceRevampBehavior.IsRevampEnabled() && VotePledgeService.IsEligible(Clan.PlayerClan, realm)
                && speaker != null && speaker != Hero.MainHero && !speaker.IsPrisoner && !speaker.IsDead
                && speaker.Clan != Clan.PlayerClan && speaker == speaker.Clan?.Leader && VotePledgeService.IsEligible(speaker.Clan, realm);

        private static bool IsClientMotionOpenForLobby(CourtAgendaRecord agenda, Clan voter, Kingdom realm)
        {
            if (agenda?.Realm != realm || agenda.Sponsor == voter || agenda.State != CourtAgendaState.Deliberating
                || agenda.ResultApplied || !AwaitingLobbyVote(agenda)) return false;
            double day = CampaignTime.Now.ToDays;
            return day < agenda.VoteDate.ToDays && day < agenda.ObjectiveData.DeadlineDay
                && (IsExchange(agenda) ? ExchangeValid(agenda) && !ExchangeSuspended(agenda) : SameClientMotion(realm, agenda.ClientMotion));
        }

        private IEnumerable<CourtAgendaRecord> ClientMotionsForLobby(Hero speaker)
        {
            var realm = Clan.PlayerClan?.Kingdom;
            if (!CanLobbyClientMotionSpeaker(speaker, realm)) return Enumerable.Empty<CourtAgendaRecord>();
            var voter = speaker.Clan;
            return _agendas.Where(a => IsClientMotionOpenForLobby(a, voter, realm))
                .OrderBy(a => a.VoteDate.ToDays).ThenBy(a => a.ObjectiveData.TargetId, StringComparer.Ordinal);
        }

        private bool CanLobbyClientMotion(CourtAgendaRecord agenda, Hero speaker)
        {
            var realm = Clan.PlayerClan?.Kingdom;
            return CanLobbyClientMotionSpeaker(speaker, realm)
                && IsClientMotionOpenForLobby(agenda, speaker.Clan, realm) && _agendas.Contains(agenda);
        }

        private static bool AwaitingLobbyVote(CourtAgendaRecord a) => IsExchange(a)
            ? a.Exchange?.Approved == false : IsClientMotion(a) && a.ClientMotion?.Approved == false;

        private static Dictionary<string, int> LobbyPledges(CourtAgendaRecord a) =>
            IsExchange(a) ? a.Exchange?.Lobbying : a?.ClientMotion?.Lobbying;

        private static int ClientMotionPledge(CourtAgendaRecord agenda, Clan voter)
            => voter != null && LobbyPledges(agenda)?.TryGetValue(voter.StringId, out int value) == true ? value : 0;

        private static bool IsClientMotionPromise(int pledge) => pledge == 1 || pledge == -1;

        internal bool TryReadClientMotionVote(CourtClientMotionDecision decision, Clan voter, out bool approve)
        {
            approve = false;
            if (decision == null || decision.OutcomeRecorded) return false;
            var agenda = FindClientMotion(decision);
            if (agenda?.State != CourtAgendaState.Voting || agenda.ResultApplied || agenda.ClientMotion?.Approved != false) return false;
            int pledge = ClientMotionPledge(agenda, voter);
            approve = pledge == 1;
            return IsClientMotionPromise(pledge);
        }

        internal bool TryReadExchangeVote(PrisonerExchangeDecision decision, Clan voter, out bool approve)
        {
            approve = false;
            if (decision.OutcomeRecorded || !ExchangeBallotLive(decision)) return false;
            int pledge = ClientMotionPledge(FindExchange(decision), voter);
            approve = pledge == 1;
            return IsClientMotionPromise(pledge);
        }

        internal IEnumerable<string> ClientMotionPledgeKeys(Clan voter)
            => _agendas.Where(a => a.Realm == voter.Kingdom && a.IsFiled && !a.ResultApplied
                && AwaitingLobbyVote(a) && IsClientMotionPromise(ClientMotionPledge(a, voter)))
                .Select(a => VotePledgeService.ClientMotionKey(a.Realm, a.IntegrationId, voter));

        private static void ClearClientMotionPledges(CourtAgendaRecord agenda)
        {
            var pledges = LobbyPledges(agenda);
            if (pledges?.Count > 0)
            {
                pledges.Clear();
                VotePledgeService.Invalidate();
            }
        }

        private void ClearDepartedClientMotionVoter(Clan voter, Kingdom realm)
        {
            if (voter == null || realm == null) return;
            bool removed = false;
            foreach (var agenda in _agendas.Where(a => a.Realm == realm && a.IsFiled))
                removed |= LobbyPledges(agenda)?.Remove(voter.StringId) == true;
            if (removed) VotePledgeService.Invalidate();
        }

        private static CourtClientMotionOpinion ClientMotionOpinionFor(CourtAgendaRecord agenda, Clan voter)
        {
            if (IsExchange(agenda)) return PrisonerExchangeDecision.Opinion(PrisonerExchange.Read(agenda.Realm, agenda.Exchange.Target), voter);
            bool integration = IsIntegratingClient(agenda);
            Kingdom client = agenda.ClientMotion.Client;
            return CourtClientMotionDecision.AddVoterOpinion(ClientMotionSharedOpinion(agenda.Realm, client, integration), voter, client, integration);
        }

        internal static double ClientMotionResistance(CourtAgendaRecord agenda, Hero speaker, bool approve)
        {
            float support = ClientMotionOpinionFor(agenda, speaker.Clan).Support;
            return CourtMandateRules.Resistance(approve ? support : 100 - support);
        }

        internal static int ClientMotionBribePrice(CourtAgendaRecord agenda, Hero speaker, bool approve) =>
            BellumCivileOptions.ApplyBribeCostMultiplier(CourtMandateRules.Price(ClientMotionResistance(agenda, speaker, approve),
                Hero.MainHero.GetRelation(speaker), speaker.GetTraitLevel(DefaultTraits.Honor), speaker.GetTraitLevel(DefaultTraits.Generosity)));

        private bool CanSeekClientMotionPledge(CourtAgendaRecord agenda, Hero speaker, bool approve, bool barter, out TextObject hint)
        {
            hint = new TextObject("{=BC_ClientLobbyClosed}That motion is no longer open to negotiation.");
            if (Hero.MainHero == null || !CanLobbyClientMotion(agenda, speaker)
                || (IsExchange(agenda) ? PrisonerExchange.Read(agenda.Realm, agenda.Exchange.Target) == null
                    : !ClientMotionConditions(agenda.Realm, agenda.ClientMotion, IsIntegratingClient(agenda)))) return false;
            int pledge = ClientMotionPledge(agenda, speaker.Clan);
            if (IsClientMotionPromise(pledge))
            { hint = new TextObject("{=BC_ClientLobbyAlreadyPledged}This house has already given its word on this motion."); return false; }
            if (!VotePledgeService.CanPromise(speaker.Clan, agenda.Realm, VotePledgeService.ClientMotionKey(agenda.Realm, agenda.IntegrationId, speaker.Clan), out hint)) return false;

            int relation = Hero.MainHero.GetRelation(speaker);
            if (barter)
            {
                double resistance = ClientMotionResistance(agenda, speaker, approve);
                bool willing = CourtMandateRules.Openness(resistance, relation,
                    speaker.GetTraitLevel(DefaultTraits.Honor), speaker.GetTraitLevel(DefaultTraits.Mercy),
                    speaker.GetTraitLevel(DefaultTraits.Generosity), speaker.GetTraitLevel(DefaultTraits.Calculating))
                    + PoliticalContextBehavior.VoteChange(speaker, resistance > 0) >= BellumCivileConstants.FiefBribeOpennessThreshold;
                return DeliberationDialogueHelper.Clickable(willing, out hint,
                    "{=BC_ClientLobbyBribeRefused}This lord will not bargain over their vote.");
            }
            if (pledge == ClientMotionPersuasionFailed)
            { hint = new TextObject("{=BC_PolicyDelib_PersuasionAlreadyFailed}They have already rejected your argument in this matter."); return false; }
            return DeliberationDialogueHelper.Clickable(relation >= 30, out hint,
                "{=BC_PolicyDelib_PersuasionLowRelation}They do not trust you enough to be swayed by argument. Relation required: 30.");
        }

        internal bool CommitClientMotionPledge(CourtAgendaRecord agenda, Hero speaker, bool approve, bool barter, bool failed = false)
        {
            if (!CanSeekClientMotionPledge(agenda, speaker, approve, barter, out _)) return false;
            var voter = speaker.Clan;
            var lobby = LobbyPledges(agenda);
            if (lobby == null)
            {
                lobby = new Dictionary<string, int>(StringComparer.Ordinal);
                if (IsExchange(agenda)) agenda.Exchange.Lobbying = lobby;
                else agenda.ClientMotion.Lobbying = lobby;
            }
            if (failed)
            { lobby[voter.StringId] = ClientMotionPersuasionFailed; return true; }
            return VotePledgeService.TryCommit(voter, agenda.Realm, VotePledgeService.ClientMotionKey(agenda.Realm, agenda.IntegrationId, voter), () =>
            {
                lobby[voter.StringId] = approve ? 1 : -1;
                VotePledgeService.Invalidate();
            });
        }

        private void OnClientMotionBallotCancelled(KingdomDecision decision, bool involved)
        {
            if (decision is CourtClientMotionDecision motion) ClearClientMotionPledges(FindClientMotion(motion));
            if (decision is PrisonerExchangeDecision exchange && !exchange.OutcomeRecorded)
            {
                var agenda = FindExchange(exchange);
                if (agenda?.State != CourtAgendaState.Voting || agenda.Exchange?.Approved != false) return;
                if (ExchangeValid(agenda) && ExchangeSuspended(agenda)) agenda.State = CourtAgendaState.Deliberating;
                else Cancel(agenda, "exchange_ballot_cancelled");
            }
        }
    }
}
