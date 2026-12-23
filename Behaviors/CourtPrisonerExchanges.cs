using System;
using System.Collections.Generic;
using System.Linq;
using BellumCivile.WarPeace;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    public sealed partial class CourtAgendaBehavior
    {
        private static bool IsExchange(CourtAgendaRecord agenda) => agenda?.ObjectiveData?.Kind == PrisonerExchange.Kind;

        internal bool HasExchange(Kingdom realm, Kingdom target) => _agendas.Any(a =>
            IsExchange(a) && !a.ResultApplied && (a.IsUnopened || a.IsFiled) && a.State != CourtAgendaState.Crisis
            && ((a.Realm == realm && a.Exchange?.Target == target) || (a.Realm == target && a.Exchange?.Target == realm)));

        private CourtAgendaRecord FindExchange(PrisonerExchangeDecision decision) => _agendas.FirstOrDefault(a =>
            IsExchange(a) && a.Realm == decision.Kingdom && a.Sponsor == decision.ProposerClan
            && a.IntegrationId == decision.MotionId && a.Exchange?.Target == decision.Target);

        private static bool ExchangeValid(CourtAgendaRecord a) => a.Exchange?.Target != null && !a.ResultApplied
            && a.Faction?.Type == FactionType.Liberty && a.Faction.ParentKingdom == a.Realm && Eligible(a.Sponsor, a.Realm)
            && CampaignTime.Now.ToDays < a.ObjectiveData.DeadlineDay && PrisonerExchange.ValidRealms(a.Realm, a.Exchange.Target);

        private static bool ExchangeSuspended(CourtAgendaRecord a) => a.Exchange?.Target != null &&
            PrisonerExchange.Suspended(Campaign.Current?.GetCampaignBehavior<WarScoreBehavior>()?.GetActiveWar(a.Realm, a.Exchange.Target));

        internal bool ExchangeBallotLive(PrisonerExchangeDecision decision)
        {
            var a = FindExchange(decision);
            return a?.State == CourtAgendaState.Voting && ExchangeValid(a) && !a.Exchange.Approved;
        }

        private void AdvanceExchange(CourtAgendaRecord a)
        {
            if (!ExchangeValid(a)) { Cancel(a, "exchange_lapsed"); return; }
            if (a.State == CourtAgendaState.Deliberating && a.VoteDate.IsFuture) return;
            if (ExchangeSuspended(a)) return;
            if (a.State == CourtAgendaState.Voting && !a.Exchange.Approved)
            {
                if (!a.Realm.UnresolvedDecisions.OfType<PrisonerExchangeDecision>().Any(d => d.MotionId == a.IntegrationId))
                    Cancel(a, "exchange_ballot_missing");
                return;
            }

            var plan = PrisonerExchange.Read(a.Realm, a.Exchange.Target);
            if (plan == null) { Cancel(a, "exchange_no_pairs"); return; }
            if (a.IsUnopened)
            {
                if (!CourtClientMotionRules.HasEmergencyVoteWindow(CampaignTime.Now.ToDays, 0, a.ObjectiveData.DeadlineDay))
                { Cancel(a, "exchange_too_late"); return; }
                if (!TryPay(a, PrisonerExchange.Cost(a.Sponsor))) { Cancel(a, "exchange_filing_cost"); return; }
                a.State = CourtAgendaState.Deliberating;
                a.ObjectiveData.Activate();
                // Preserve the announced vote unless peace talks delayed the entire session.
                if (a.VoteDate.IsPast)
                    a.VoteDate = CampaignTime.Days((float)PrisonerExchange.VoteDay(CampaignTime.Now.ToDays,
                        a.VoteDate.ToDays - a.SessionDate.ToDays, a.ObjectiveData.DeadlineDay));
                NotifyAgenda(a);
            }
            else if (a.Exchange.Approved)
            {
                var ruler = plan.Target.Leader;
                if (ruler != Hero.MainHero)
                    AnswerExchange(a, plan, PrisonerExchange.WillAccept(ruler.GetRelation(plan.Realm.Leader),
                        plan.Released.Any(h => h == ruler || h.Clan == ruler.Clan && HouseholdMembership.IsFamily(h))));
                return;
            }
            if (a.VoteDate.IsFuture) return;
            if (!CourtClientMotionRules.HasEmergencyVoteWindow(CampaignTime.Now.ToDays, 0, a.ObjectiveData.DeadlineDay))
            { Cancel(a, "exchange_too_late"); return; }
            a.State = CourtAgendaState.Voting;
            IdeologyBehavior.AddDecisionAsModAction(a.Realm, new PrisonerExchangeDecision(a.Sponsor, a.IntegrationId, plan));
        }

        internal bool RecordExchangeVote(PrisonerExchangeDecision decision, bool approve)
        {
            if (!ExchangeBallotLive(decision)) return false;
            var a = FindExchange(decision);
            ClearClientMotionPledges(a);
            if (!approve) FinishExchange(a, CourtObjectiveState.Failed, "exchange_vote_lost");
            else a.Exchange.Approved = true;
            return true;
        }

        private bool ProcessExchangeInquiry()
        {
            if (Clan.PlayerClan?.Kingdom?.Leader != Hero.MainHero) return false;
            var a = _agendas.FirstOrDefault(x => x.Exchange?.Approved == true && x.State == CourtAgendaState.Voting
                && x.Exchange.Target?.Leader == Hero.MainHero && ExchangeValid(x) && !ExchangeSuspended(x));
            if (a == null) return false;
            var plan = PrisonerExchange.Read(a.Realm, a.Exchange.Target);
            if (plan == null) { Cancel(a, "exchange_no_pairs"); return false; }
            Hero sender = plan.Realm.Leader;
            var message = new TextObject(plan.War == null
                ? "{=BC_ExchangeEnvoyPeace}An envoy from {RULER} brings word: \"Our swords are sheathed, yet our kin remain in chains. Let us send them home, one for one.\"\n\n{NAMES}"
                : "{=BC_ExchangeEnvoyWar}An envoy from {RULER} comes under a flag of truce. \"Though we remain at war, I offer to free one of your captives for each of mine you return.\"\n\n{NAMES}")
                .SetTextVariable("RULER", sender.Name).SetTextVariable("NAMES", plan.Names());
            void Reply(bool accept)
            {
                if (a.State != CourtAgendaState.Voting || !a.Exchange.Approved || !ExchangeValid(a)
                    || plan.Target.Leader != Hero.MainHero || sender != plan.Realm.Leader) return;
                // Never substitute a different prisoner behind the player's back.
                if (plan.SameOffer(PrisonerExchange.Read(plan.Realm, plan.Target))) AnswerExchange(a, plan, accept);
            }
            InformationManager.ShowInquiry(new InquiryData(new TextObject("{=BC_ExchangeTitle}An Exchange of Prisoners").ToString(),
                message.ToString(), true, true, new TextObject("{=BC_ExchangeYes}Agree to the exchange").ToString(),
                new TextObject("{=BC_ExchangeNo}Refuse the offer").ToString(), () => Reply(true), () => Reply(false)), true);
            return true;
        }

        private void AnswerExchange(CourtAgendaRecord a, PrisonerExchange plan, bool accept)
        {
            Hero sender = plan.Realm.Leader, recipient = plan.Target.Leader;
            int pairs = 0;
            if (accept)
            {
                var custody = Campaign.Current.GetCampaignBehavior<RetainedTreatyPrisonerBehavior>();
                var thanked = new HashSet<Clan>();
                Campaign.Current.GetCampaignBehavior<WarScoreBehavior>().WithPrisonerExchange(plan.War, () =>
                {
                    for (int i = 0; i < plan.Count; i++)
                    {
                        var ours = plan.Returning[i];
                        var theirs = plan.Released[i];
                        if (!PrisonerExchange.HeldBy(ours, plan.Realm, plan.Target)
                            || !PrisonerExchange.HeldBy(theirs, plan.Target, plan.Realm)) continue;
                        if (custody.ReleaseByExchange(ours, thanked) && custody.ReleaseByExchange(theirs, thanked)) pairs++;
                    }
                });
                if (pairs == 0) { Cancel(a, "exchange_no_pairs"); return; }
            }
            FinishExchange(a, accept ? CourtObjectiveState.Succeeded : CourtObjectiveState.Cancelled,
                accept ? "exchange_completed" : "exchange_refused", pairs);
            RelationMemoryService.ApplyChangeWithDefaultDuration(sender, recipient, accept ? 5 : -5,
                sender == Hero.MainHero || recipient == Hero.MainHero,
                accept ? RelationMemorySources.AcceptedPrisonerExchange : RelationMemorySources.RefusedPrisonerExchange,
                RelationMemoryScope.Personal);
        }

        private void FinishExchange(CourtAgendaRecord a, CourtObjectiveState result, string reason, int pairs = 0)
        {
            if (a.ResultApplied) return;
            bool success = result == CourtObjectiveState.Succeeded;
            bool defeated = result == CourtObjectiveState.Failed;
            float before = a.Faction.Mood;
            FinishExecutive(a, success ? CourtAgendaState.Passed : defeated ? CourtAgendaState.Defeated : CourtAgendaState.Cancelled, reason);
            if (!BellumCivileNotifications.ShouldPrepare(primaryKingdom: a.Realm, secondaryKingdom: defeated ? null : a.Exchange.Target)) return;
            var text = new TextObject(success
                ? "{=BC_ExchangeDone}{REALM} and {TARGET} have exchanged prisoners. Each side has welcomed home {COUNT} of its own."
                : defeated ? "{=BC_ExchangeLost}The council of {REALM} has voted against exchanging prisoners with {TARGET}."
                : "{=BC_ExchangeRefused}{RULER} has turned away the envoy from {REALM} and refused the exchange of prisoners.")
                .SetTextVariable("REALM", a.Realm.Name).SetTextVariable("TARGET", a.Exchange.Target.Name)
                .SetTextVariable("RULER", a.Exchange.Target.Leader.Name).SetTextVariable("COUNT", pairs);
            if (Clan.PlayerClan?.Kingdom == a.Realm)
                text = CourtObjectiveReports.WithMood(text, a.Faction.GetDisplayName(), a.Faction.Mood - before, result);
            BellumCivileNotifications.Show(text, CourtObjectiveReports.Color(result), primaryKingdom: a.Realm,
                secondaryKingdom: defeated ? null : a.Exchange.Target);
        }
    }
}
