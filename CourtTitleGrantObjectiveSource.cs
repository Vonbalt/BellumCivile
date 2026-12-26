using System.Collections.Generic;
using System.Linq;
using BellumCivile.Behaviors;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;

namespace BellumCivile
{
    // A right in either hierarchy establishes a connection. Only actual control of
    // the legal children counts towards a majority or recognition without a claim.
    internal sealed class TitleGrantHoldings
    {
        private readonly Dictionary<string, int> _control = new Dictionary<string, int>();
        private readonly HashSet<string> _connected = new HashSet<string>();
        private readonly HashSet<string> _nextRank = new HashSet<string>();
        private readonly int _total;
        private readonly FeudalTitleRecord _title;

        internal TitleGrantHoldings(FeudalTitleBehavior service, FeudalTitleRecord title)
        {
            _title = title;
            foreach (var child in service.GetChildTitles(title, FeudalHierarchyMode.DeJure))
            {
                if (!child.IsActive) continue;
                _total++;
                Connect(child);
                if (!string.IsNullOrEmpty(child.DeFactoHolderClanId))
                    _control[child.DeFactoHolderClanId] = Count(child.DeFactoHolderClanId) + 1;
            }
            foreach (var child in service.GetChildTitles(title, FeudalHierarchyMode.DeFacto))
                if (child.IsActive) Connect(child);
        }

        private void Connect(FeudalTitleRecord child)
        {
            _connected.Add(child.DeFactoHolderClanId);
            _connected.Add(child.DeJureHolderClanId);
            if ((int)child.TitleType + 1 == (int)_title.TitleType)
            {
                _nextRank.Add(child.DeFactoHolderClanId);
                _nextRank.Add(child.DeJureHolderClanId);
            }
        }

        private int Count(string id) => _control.TryGetValue(id, out int count) ? count : 0;
        internal bool Connected(Clan clan) => _connected.Contains(clan.StringId);
        internal int Fit(Clan crown, Clan clan) => CourtTitleGrantRules.Territory(Count(clan.StringId), _total,
            Count(crown.StringId), _title.TitleType > FeudalTitleType.County && !_nextRank.Contains(clan.StringId));
        internal bool CanRecognize(Clan crown, Clan clan) =>
            _title.DeJureHolderClanId == crown.StringId && _title.DeFactoHolderClanId == crown.StringId
            && _total > 0 && Count(clan.StringId) == _total
            && CourtTitleGrantRules.CanRecognize(Count(clan.StringId), _total, crown.Leader.GetRelation(clan.Leader));
    }

    internal sealed class CourtTitleGrantObjectiveSource : ICourtAgendaObjectiveSource
    {
        internal sealed class Option
        {
            internal CourtObjectiveCandidate Candidate;
            internal Clan Recipient;
            internal bool Claimed;
            internal float Score;
        }

        public string Kind { get; }
        internal CourtTitleGrantObjectiveSource(string kind) { Kind = kind; }
        internal static FeudalTitleBehavior Titles => Campaign.Current?.GetCampaignBehavior<FeudalTitleBehavior>();
        internal static FeudalTitleRecord Title(string id) => Titles?.GetTitle(id);
        internal static Clan ClanById(string id) => Clan.All.FirstOrDefault(c => c.StringId == id);
        private static bool Grantable(Kingdom realm, FeudalTitleRecord title, FeudalTitleBehavior service)
        {
            if (!CourtAgendaBehavior.ValidRealm(realm) || title?.IsActive != true || service == null
                || realm.Leader.IsDead || title.TitleType <= FeudalTitleType.Barony || title.IsDeliberatelyDissolved) return false;
            var sovereign = service.GetRealmSovereignTitle(realm, FeudalHierarchyMode.DeFacto) ?? service.GetKingdomPoliticalTitle(realm);
            if (sovereign == null || title.TitleType >= sovereign.TitleType || service.IsRealmSovereignTitle(realm, title)) return false;
            return title.DeJureHolderClanId == realm.RulingClan.StringId || title.DeFactoHolderClanId == realm.RulingClan.StringId;
        }
        internal static bool Eligible(Kingdom realm, FeudalTitleRecord title, Clan recipient, bool byPossession)
        {
            var service = Titles;
            if (!Grantable(realm, title, service) || !CourtAgendaBehavior.Eligible(recipient, realm)
                || recipient == realm.RulingClan || recipient.Leader.IsDead) return false;
            var holdings = new TitleGrantHoldings(service, title);
            return holdings.Connected(recipient) && (byPossession ? holdings.CanRecognize(realm.RulingClan, recipient)
                : service.HasActiveClaim(recipient, title));
        }
        internal static int ClaimWeight(FeudalTitleBehavior service, FeudalTitleRecord title, Clan recipient) =>
            title.DeJureHolderClanId == recipient.StringId ? 35
            : service.HasActiveClaim(recipient, title, FeudalClaimStrength.Strong) ? 25
            : service.HasActiveClaim(recipient, title) ? 10 : 0;
        internal static float Acceptance(Kingdom realm, FeudalTitleRecord title, Clan recipient) =>
            Score(realm, title, recipient, ClaimWeight(Titles, title, recipient), new TitleGrantHoldings(Titles, title));
        private static float Score(Kingdom realm, FeudalTitleRecord title, Clan recipient, int claim, TitleGrantHoldings holdings)
        {
            var leader = realm.RulingClan.Leader;
            var faction = Campaign.Current.GetCampaignBehavior<FactionManagerBehavior>()?.GetIdeologicalFaction(recipient);
            bool favored = faction != null && CourtAgendaBehavior.Current?.TitleFactionFavored(realm, faction.Type) == true;
            bool legal = title.DeJureHolderClanId == realm.RulingClan.StringId;
            bool practical = title.DeFactoHolderClanId == realm.RulingClan.StringId;
            return CourtTitleGrantRules.Score((int)title.TitleType, claim, leader.GetRelation(recipient.Leader),
                leader.GetTraitLevel(DefaultTraits.Generosity), leader.GetTraitLevel(DefaultTraits.Honor), favored, practical, legal && practical,
                holdings.Fit(realm.RulingClan, recipient));
        }
        internal static IReadOnlyList<Option> Discover(CourtTermContext c)
        {
            var result = new List<Option>();
            var service = Titles;
            if (!CourtAgendaBehavior.ValidRealm(c.Realm) || service == null) return result;
            var titles = service.GetTitlesHeldByClan(c.Realm.RulingClan).Concat(service.GetTitlesHeldByClan(c.Realm.RulingClan, false))
                .GroupBy(t => t.TitleId).Select(g => g.First()).Where(t => t.TitleType > FeudalTitleType.Barony).OrderBy(t => t.TitleId);
            var recipients = c.Voters.Where(v => v != c.Realm.RulingClan && CourtAgendaBehavior.Eligible(v, c.Realm)
                && !v.Leader.IsDead).OrderBy(v => v.StringId).ToList();
            foreach (var title in titles)
            {
                if (!Grantable(c.Realm, title, service)) continue;
                var holdings = new TitleGrantHoldings(service, title);
                foreach (var recipient in recipients)
                {
                    if (!holdings.Connected(recipient)) continue;
                    int claim = ClaimWeight(service, title, recipient);
                    if (claim == 0 && !holdings.CanRecognize(c.Realm.RulingClan, recipient)) continue;
                    result.Add(new Option { Candidate = new CourtObjectiveCandidate(title.TitleId, "grant", recipient.StringId),
                        Recipient = recipient, Claimed = claim > 0, Score = Score(c.Realm, title, recipient, claim, holdings) });
                }
            }
            return result;
        }
        private bool Owner(CourtTermContext c, CourtObjectiveOwner o) => Kind == CourtTitleGrantRules.Grant
            ? o.Faction == null && o.Sponsor == c.Realm.RulingClan
            : o.Faction?.Type == FactionType.Nobility && o.Faction.ParentKingdom == c.Realm && o.Faction.Mood > -60 && CourtAgendaBehavior.MemberCount(o.Faction) >= 2;
        private static bool Available(CourtTermContext c, CourtObjectiveOwner o, Option x) =>
            (o.Faction == null || x.Claimed && o.Faction.Members.Contains(x.Recipient))
            && CourtAgendaBehavior.Current?.ConflictingTitleMotion(c.Realm, x.Candidate.TargetId, x.Recipient, c.PlayerAgenda) != true;
        // Automated selection considers one candidate per title. Put the best eligible
        // house first, while keeping every choice available to the manual picker.
        public IEnumerable<CourtObjectiveCandidate> FindCandidates(CourtTermContext c, CourtObjectiveOwner o) => Owner(c, o)
            ? c.TitleGrantCandidates.Where(x => Available(c, o, x)).OrderByDescending(x => x.Score).Select(x => x.Candidate)
            : Enumerable.Empty<CourtObjectiveCandidate>();
        public CourtObjectiveEvaluation EvaluateCandidate(CourtTermContext c, CourtObjectiveOwner o, CourtObjectiveCandidate candidate)
        {
            var option = c.TitleGrantCandidates.FirstOrDefault(x => x.Candidate.TargetId == candidate.TargetId && x.Candidate.BeneficiaryId == candidate.BeneficiaryId);
            bool eligible = option != null && Owner(c, o) && Available(c, o, option);
            float score = eligible ? option.Score : 0;
            bool viable = eligible && (Kind != CourtTitleGrantRules.Grant || c.ManualSelection || score >= 60);
            return new CourtObjectiveEvaluation(eligible, viable, new CourtObjectiveWeight(.25 + score / 100), "claimed_higher_title; no_independence");
        }
        public void ApplySelection(CourtAgendaRecord a, CourtObjectiveChoice choice)
        {
            var old = a.GetObjective(); var title = Title(choice.Candidate.TargetId); var recipient = ClanById(choice.Candidate.BeneficiaryId);
            a.ObjectiveData = new CourtObjectiveRecord { Kind = Kind, TargetId = title.TitleId, ActionId = "grant" };
            if (old.HasTermSnapshot)
            {
                a.ObjectiveData.FreezeTerm(old.SelectedDay, old.DeadlineDay);
                a.SessionDate = CampaignTime.Days((float)CourtAgendaRules.EarlyObjectiveSession(old.SelectedDay, CourtAgendaRules.NominationDays(a.TermDays), CampaignTime.Now.ToDays, a.SessionDate.ToDays));
            }
            a.TitleGrant = Snapshot(a.Realm, title, recipient);
            a.TitleGrant.Deadline = old.DeadlineDay;
            a.TitleGrant.RelationGain = CourtTitleGrantRules.Reward((int)title.TitleType, a.TitleGrant.Legal && a.TitleGrant.Practical);
            a.PolicyId = null;
        }
        internal static CourtTitleGrantRecord Snapshot(Kingdom realm, FeudalTitleRecord title, Clan recipient) =>
            new CourtTitleGrantRecord { Realm = realm, TitleId = title.TitleId, Recipient = recipient, Beneficiary = recipient.Leader,
                Grantor = realm.RulingClan, Ruler = realm.Leader, OldLegal = title.DeJureHolderClanId, OldPractical = title.DeFactoHolderClanId,
                Legal = title.DeJureHolderClanId == realm.RulingClan.StringId, Practical = title.DeFactoHolderClanId == realm.RulingClan.StringId,
                ByPossession = !Titles.HasActiveClaim(recipient, title) };
    }
}
