using System;
using System.Collections.Generic;
using System.Linq;
using BellumCivile.Behaviors;
using BellumCivile.WarPeace;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Localization;
using TaleWorlds.SaveSystem;

namespace BellumCivile
{
    public sealed class CourtExchangeRecord
    {
        [SaveableField(1)] internal Kingdom Target;
        [SaveableField(2)] internal bool Approved;
        [SaveableField(3)] internal Dictionary<string, int> Lobbying;
    }

    // Only the motion is saved. Rebuild its roster at filing, voting and delivery.
    internal sealed class PrisonerExchange
    {
        internal const string Kind = "court_prisoner_exchange";
        internal const int MinimumPairs = 3;
        internal static bool WillAccept(int relation, bool recoveringFamily) => relation > -60 || recoveringFamily;
        // Leave time for the daily tick, the native two-day ballot and the envoy.
        internal static double VoteDay(double session, double deliberation, double deadline) =>
            Math.Max(session, Math.Min(session + deliberation, deadline - 5));
        internal readonly Kingdom Realm, Target;
        internal readonly WarScoreRecord War;
        internal readonly List<Hero> Returning = new List<Hero>();
        internal readonly List<Hero> Released = new List<Hero>();
        internal int Count => Returning.Count;
        internal bool SameOffer(PrisonerExchange other) => other != null && Realm == other.Realm && Target == other.Target
            && War == other.War && Returning.SequenceEqual(other.Returning) && Released.SequenceEqual(other.Released);

        internal static double Weight(int pairs) => pairs < MinimumPairs ? 0 : CourtPeaceRules.SelectionWeight
            * (pairs >= 8 ? 2 : pairs >= 5 ? 1.5 : 1);

        internal static int Cost(Clan sponsor) => Campaign.Current?.GetCampaignBehavior<PrivyCouncilBehavior>()?
            .GetFactionMotionInfluenceCost(sponsor, 100) ?? 100;

        internal static TextObject Label(Kingdom target) =>
            new TextObject("{=BC_ExchangeLabel}Negotiate a prisoner exchange with {REALM}")
                .SetTextVariable("REALM", target?.Name ?? TextObject.GetEmpty());

        internal TextObject Names() => new TextObject("{=BC_ExchangeNames}Returning to {HOME} ({COUNT}): {OURS}\nReturning to {OTHER} ({COUNT}): {THEIRS}")
            .SetTextVariable("HOME", Realm.Name).SetTextVariable("OTHER", Target.Name).SetTextVariable("COUNT", Count)
            .SetTextVariable("OURS", string.Join(", ", Returning.Select(h => h.Name)))
            .SetTextVariable("THEIRS", string.Join(", ", Released.Select(h => h.Name)));

        private PrisonerExchange(Kingdom realm, Kingdom target, WarScoreRecord war)
        { Realm = realm; Target = target; War = war; }

        internal static bool ValidRealms(Kingdom realm, Kingdom target) => realm != target
            && WarPeaceRevampBehavior.IsRevampEnabled() && CourtPeaceObjectiveSource.Valid(realm)
            && CourtPeaceObjectiveSource.Valid(target);

        internal static bool Suspended(WarScoreRecord war) => war != null &&
            (war.ParleyPending || war.ResolutionPending || war.TerminalResolutionQueued);

        internal static bool CanUseRoster(bool atWar, WarScoreRecord war) => atWar
            ? war?.IsActive == true && war.ConflictType == WarScoreConflictType.ForeignWar && !Suspended(war)
            : war == null;

        internal static bool HeldBy(Hero hero, Kingdom home, Kingdom captor) =>
            hero != null && hero != Hero.MainHero && hero.IsAlive && hero.IsPrisoner && hero.IsLord
            && FeudingVassals.Realm(hero.Clan?.Kingdom) == home
            && FeudingVassals.Realm(RetainedTreatyPrisonerBehavior.GetCaptorKingdom(hero)) == captor
            && !HostageCustodyGuard.IsProtected(hero);

        internal static PrisonerExchange Match(Kingdom realm, Kingdom target, WarScoreRecord war,
            IEnumerable<Hero> ours, IEnumerable<Hero> theirs, Hero ourHeir, Hero theirHeir)
        {
            int Rank(Hero h, Kingdom home, Hero heir) => h == home.Leader ? 2 : h == heir ? 1 : 0;
            var plan = new PrisonerExchange(realm, target, war);
            var outgoing = theirs.ToLookup(h => Rank(h, target, theirHeir));
            foreach (var group in ours.GroupBy(h => Rank(h, realm, ourHeir)).OrderByDescending(g => g.Key))
            {
                int n = Math.Min(group.Count(), outgoing[group.Key].Count());
                plan.Returning.AddRange(Oldest(group, n));
                plan.Released.AddRange(Oldest(outgoing[group.Key], n));
            }
            return plan;
        }

        private static IEnumerable<Hero> Oldest(IEnumerable<Hero> heroes, int count) =>
            heroes.OrderBy(h => h.CaptivityStartTime.ToDays).ThenBy(h => h.StringId, StringComparer.Ordinal).Take(count);

        // Only treaty-retained nobles count at peace. At war use individual
        // custody entries, not the capped net prisoner score.
        internal static PrisonerExchange Read(Kingdom realm, Kingdom target, int minimum = 1)
        {
            if (!ValidRealms(realm, target)) return null;
            var prisoners = Campaign.Current?.GetCampaignBehavior<RetainedTreatyPrisonerBehavior>();
            var scores = Campaign.Current?.GetCampaignBehavior<WarScoreBehavior>();
            if (prisoners == null || scores == null) return null;
            var war = scores.GetActiveWar(realm, target);
            if (!CanUseRoster(realm.IsAtWarWith(target), war)
                || war != null && ClientKingdomBehavior.Instance?.IsAuxiliaryClientWar(realm, target) == true) return null;
            var pool = war == null ? prisoners.RetainedCaptives : war.CaptiveIds.Select(prisoners.Captive);
            var ours = new List<Hero>();
            var theirs = new List<Hero>();
            foreach (Hero h in pool)
            {
                if (HeldBy(h, realm, target)) ours.Add(h);
                else if (HeldBy(h, target, realm)) theirs.Add(h);
            }
            if (ours.Count < minimum || theirs.Count < minimum) return null;
            var plan = Match(realm, target, war, ours, theirs, TreatyDraftReadScope.GetHeir(realm), TreatyDraftReadScope.GetHeir(target));
            return plan.Count >= minimum ? plan : null;
        }

        internal static Dictionary<string, PrisonerExchange> Discover(Kingdom realm)
        {
            var plans = new Dictionary<string, PrisonerExchange>();
            var prisoners = Campaign.Current?.GetCampaignBehavior<RetainedTreatyPrisonerBehavior>();
            var scores = Campaign.Current?.GetCampaignBehavior<WarScoreBehavior>();
            if (prisoners == null || scores == null) return plans;
            var targets = new HashSet<Kingdom>();
            foreach (var hero in prisoners.RetainedCaptives)
                if (FeudingVassals.Realm(hero.Clan?.Kingdom) == realm)
                    targets.Add(FeudingVassals.Realm(RetainedTreatyPrisonerBehavior.GetCaptorKingdom(hero)));
            foreach (var war in scores.GetActiveWars())
            {
                if (war.ConflictType != WarScoreConflictType.ForeignWar || Suspended(war)) continue;
                string id = war.AttackerKingdomId == realm.StringId ? war.DefenderKingdomId
                    : war.DefenderKingdomId == realm.StringId ? war.AttackerKingdomId : null;
                if (id != null && war.CaptiveIds.Skip(MinimumPairs * 2 - 1).Any()) targets.Add(CourtPeaceObjectiveSource.Target(id));
            }
            foreach (var target in targets)
            {
                if (target == null || CourtAgendaBehavior.Current?.HasExchange(realm, target) == true) continue;
                var plan = Read(realm, target, MinimumPairs);
                if (plan != null) plans[target.StringId] = plan;
            }
            return plans;
        }
    }

    internal sealed class CourtExchangeSource : ICourtAgendaObjectiveSource
    {
        public string Kind => PrisonerExchange.Kind;
        private static bool Eligible(CourtTermContext context, CourtObjectiveOwner owner) =>
            owner.Faction?.Type == FactionType.Liberty && owner.Faction.ParentKingdom == context.Realm
            && owner.Faction.Mood > -60 && CourtAgendaBehavior.MemberCount(owner.Faction) >= 2
            && WarPeaceRevampBehavior.IsRevampEnabled();

        public IEnumerable<CourtObjectiveCandidate> FindCandidates(CourtTermContext context, CourtObjectiveOwner owner)
        {
            if (!Eligible(context, owner)) yield break;
            foreach (var target in context.Exchanges.Keys.OrderBy(id => id, StringComparer.Ordinal))
                yield return new CourtObjectiveCandidate(target, Kind);
        }

        public CourtObjectiveEvaluation EvaluateCandidate(CourtTermContext context, CourtObjectiveOwner owner, CourtObjectiveCandidate candidate)
        {
            if (!Eligible(context, owner) || candidate.ActionId != Kind || !context.Exchanges.TryGetValue(candidate.TargetId, out var plan))
                return new CourtObjectiveEvaluation(false, false, new CourtObjectiveWeight(0), "exchange_unavailable");
            var vote = new PrisonerExchangeDecision(owner.Sponsor, null, plan);
            bool viable = context.ManualSelection || context.Forecast(vote, vote.GetProposalInfluenceCost(),
                new PrisonerExchangeDecision.Outcome(true), new PrisonerExchangeDecision.Outcome(false)).Viable;
            return new CourtObjectiveEvaluation(true, viable, new CourtObjectiveWeight(PrisonerExchange.Weight(plan.Count)), "exchange_prisoners");
        }

        public void ApplySelection(CourtAgendaRecord agenda, CourtObjectiveChoice choice)
        {
            var previous = agenda.GetObjective();
            agenda.ObjectiveData = new CourtObjectiveRecord { Kind = Kind, TargetId = choice.Candidate.TargetId, ActionId = Kind };
            agenda.Exchange = new CourtExchangeRecord { Target = CourtPeaceObjectiveSource.Target(choice.Candidate.TargetId) };
            agenda.PolicyId = null;
            if (!previous.HasTermSnapshot) return;
            agenda.ObjectiveData.FreezeTerm(previous.SelectedDay, previous.DeadlineDay);
            agenda.SessionDate = CampaignTime.Days((float)CourtAgendaRules.EarlyObjectiveSession(previous.SelectedDay,
                CourtAgendaRules.NominationDays(agenda.TermDays), CampaignTime.Now.ToDays, agenda.SessionDate.ToDays));
            agenda.VoteDate = CampaignTime.Days((float)PrisonerExchange.VoteDay(agenda.SessionDate.ToDays,
                BellumCivileOptions.PoliticalDeliberationDays, previous.DeadlineDay));
        }
    }
}
