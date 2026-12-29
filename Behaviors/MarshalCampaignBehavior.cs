using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.SaveSystem;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    internal sealed class MarshalCampaignEntry
    {
        [SaveableField(1)] internal WarScoreRecord War;
        [SaveableField(2)] internal MarshalCampaignQuest Quest;
        [SaveableField(3)] internal float Appointment;
        [SaveableField(4)] internal double Arrival;
        [SaveableField(5)] internal Kingdom Realm;
        internal bool? BeforeTreaty;
        internal bool SanctuaryWithdrawn;
        internal bool PoliticalPeace;
    }

    public sealed class MarshalCampaignBehavior : CampaignBehaviorBase
    {
        private List<MarshalCampaignEntry> _fronts = new List<MarshalCampaignEntry>();
        private double _nextLetter;
        private double _nextReview;
        private static double Now => CampaignTime.Now.ToDays;
        private static PrivyCouncilBehavior Council => Campaign.Current.GetCampaignBehavior<PrivyCouncilBehavior>();
        private static WarScoreBehavior Scores => Campaign.Current.GetCampaignBehavior<WarScoreBehavior>();

        public override void SyncData(IDataStore store)
        {
            store.SyncData("BC_MarshalFronts", ref _fronts);
            store.SyncData("BC_MarshalNextLetter", ref _nextLetter);
            store.SyncData("BC_MarshalNextReview", ref _nextReview);
            if (!store.IsLoading) return;
            _fronts = _fronts ?? new List<MarshalCampaignEntry>();
            if (_fronts.Count != 0) return;

            // Old saves contain either an issued quest or a messenger, never both.
            var old = new MarshalCampaignEntry();
            store.SyncData("BC_MarshalQuest", ref old.Quest);
            store.SyncData("BC_MarshalPendingWar", ref old.War);
            store.SyncData("BC_MarshalAppointment", ref old.Appointment);
            store.SyncData("BC_MarshalIssueDay", ref old.Arrival);
            if (old.Quest != null || old.War != null) _fronts.Add(old);
        }

        public override void RegisterEvents()
        {
            CampaignEvents.HourlyTickEvent.AddNonSerializedListener(this, Tick);
            CampaignEvents.MakePeace.AddNonSerializedListener(this, OnPeace);
            CampaignEvents.MapEventEnded.AddNonSerializedListener(this, Battle);
            CampaignEvents.VillageStateChanged.AddNonSerializedListener(this, Raid);
            CampaignEvents.OnSiegeAftermathAppliedEvent.AddNonSerializedListener(this, Aftermath);
            CampaignEvents.HeroPrisonerTaken.AddNonSerializedListener(this, (party, hero) =>
            {
                foreach (var front in _fronts)
                {
                    var q = front.Quest;
                    if (q == null || q.AwaitingLetter) continue;
                    if (q.Rescuing) q.TrackCaptive(hero);
                    if (q.Wanted == hero && party?.MapFaction == q.Realm && Serving(q)) q.Captured();
                }
            });
            CampaignEvents.HeroPrisonerReleased.AddNonSerializedListener(this, (hero, party, captor, detail, show) =>
            {
                foreach (var front in _fronts)
                    if (front.Quest?.Rescuing == true && Serving(front.Quest)) front.Quest.Released(hero, party, captor, detail);
            });
            CampaignEvents.OnSettlementOwnerChangedEvent.AddNonSerializedListener(this,
                (s, open, owner, old, capturer, detail) =>
                {
                    if (s?.IsFortification != true) return;
                    foreach (var front in _fronts)
                    {
                        var q = front.Quest;
                        if (front.BeforeTreaty.HasValue || q == null || q.AwaitingLetter) continue;
                        if (detail == ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.BySiege)
                            q.SanctuaryTransferred(s, capturer ?? owner);
                        if (detail == ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.BySiege &&
                            old?.Clan?.Kingdom == q.Enemy && capturer == Hero.MainHero) q.PersonalSiege(s);
                        q.Refresh();
                    }
                });
        }

        internal void SanctuaryTaken(Kingdom realm, string settlement, string by, string choice)
        {
            foreach (var front in _fronts)
            {
                var q = front.Quest;
                if (q?.Goal == MarshalGoal.Sanctuary && q.Realm == realm && !front.BeforeTreaty.HasValue
                    && !q.AwaitingLetter && Serving(q)) q.SanctuaryTaken(settlement, by, choice);
            }
        }

        private static PrivyCouncilOfficeRecord Office(Kingdom realm)
        {
            var clan = Clan.PlayerClan;
            if (realm == null || realm.IsEliminated || clan?.Kingdom != realm || clan.Leader != Hero.MainHero ||
                realm.RulingClan == clan || Council?.HoldsExistingOffice(clan, PrivyCouncilOffice.Marshal) != true ||
                BellumKingdomVisibilityHelper.IsTemporaryBellumKingdom(realm))
                return null;
            return Council.GetOfficeRecord(realm, PrivyCouncilOffice.Marshal);
        }

        private static bool Serving(MarshalCampaignQuest q) => q.IsOngoing && q.Marshal == Hero.MainHero
            && Office(q.Realm)?.AppointedDay == q.Appointment;

        internal string DebugCampaign(bool advance)
        {
            if (!WarPeaceRevampBehavior.IsRevampEnabled()) return "War & Peace revamp is disabled.";
            if (_fronts.Count == 0 && Office(Clan.PlayerClan?.Kingdom) == null) return "You are not Marshal.";
            if (advance)
            {
                _nextLetter = _nextReview = 0;
                foreach (var f in _fronts)
                {
                    f.Arrival = Now;
                    if (f.Quest?.AwaitingLetter == true) f.Quest.LetterDay = Now;
                }
                Update(true);
            }
            return _fronts.Count == 0 ? "No campaign pending." : string.Join("\n", _fronts.Select(f =>
                f.Quest?.DebugStatus(_nextReview) ?? $"Pending {f.War.WarKey}; orders due in {Math.Max(0, f.Arrival - Now):0.0} days."));
        }

        private void Cancel(MarshalCampaignEntry front)
        {
            _fronts.Remove(front);
            if (front.Quest?.IsOngoing == true)
                front.Quest.CompleteQuestWithCancel(new TextObject("{=BC_MarshalQuest_Cancel}The Crown has released you from these orders."));
        }

        private static FactionObject Rebellion(Kingdom enemy) =>
            Campaign.Current.GetCampaignBehavior<FactionManagerBehavior>()?.GetFactionByRebelKingdom(enemy);

        private static bool Eligible(WarScoreRecord war, Kingdom realm, Kingdom enemy)
        {
            if (enemy == null || enemy.IsEliminated || !realm.IsAtWarWith(enemy)) return false;
            if (war.ConflictType == WarScoreConflictType.ForeignWar)
                return !BellumKingdomVisibilityHelper.IsTemporaryBellumKingdom(enemy);
            return war.ConflictType == WarScoreConflictType.CivilWar && war.DefenderKingdomId == realm.StringId
                && Rebellion(enemy)?.ParentKingdom == realm;
        }

        internal void CancelAllCampaigns()
        {
            while (_fronts.Count > 0) Cancel(_fronts[_fronts.Count - 1]);
            _nextReview = _nextLetter = 0;
        }

        private void Tick() => Update(false);

        private void Update(bool advance)
        {
            var realm = Clan.PlayerClan?.Kingdom;
            var office = WarPeaceRevampBehavior.IsRevampEnabled() ? Office(realm) : null;
            if (office == null)
            {
                CancelAllCampaigns();
                return;
            }

            foreach (var f in _fronts.ToArray())
            {
                var q = f.Quest;
                if (q != null && (!Serving(q) || q.Realm != realm || (q.Civil && q.QuestGiver != realm.Leader)))
                { Cancel(f); continue; }
                if (q?.AwaitingLetter == true) continue;
                if (q?.Enemy?.IsEliminated == true && q.Goal == MarshalGoal.Restore && q.EntireDomainHeldBy(realm))
                { FinishCampaign(f, true); continue; }
                if (q != null && f.War == null)
                {
                    var old = Scores.GetActiveWar(realm, q.Enemy);
                    if (old?.StartedDay == q.WarStart) f.War = old;
                    _nextReview = q.ReviewDay;
                }
                var enemy = f.War == null ? null : Scores.GetOpposingKingdom(f.War, realm);
                if (f.War?.IsActive != true || !Eligible(f.War, realm, enemy)
                    || (q == null && (f.Appointment != office.AppointedDay || (f.Realm != null && f.Realm != realm)))
                    || (q != null && q.Enemy != enemy))
                { Cancel(f); continue; }
                if (q == null) continue;
                q.MaintainTask();
                if (!f.War.ParleyPending && !f.War.TerminalResolutionQueued && Now >= _nextLetter && q.ReviewObjective(this, f.War)) SpaceLetters();
            }

            if (realm.FactionsAtWarWith.Count != 0)
                foreach (var war in Scores.GetDisplayableWars(realm))
                {
                    if (war.TerminalResolutionQueued || war.ParleyPending || _fronts.Any(f => f.War == war)
                        || !Eligible(war, realm, Scores.GetOpposingKingdom(war, realm))) continue;
                    _fronts.Add(new MarshalCampaignEntry { War = war, Realm = realm, Appointment = office.AppointedDay,
                        Arrival = Now + (advance ? 0 : RoyalMessenger.TravelDays(realm.Leader)) });
                }

            if (_fronts.Count == 0 || realm.Leader == null || Now < _nextLetter) return;
            var due = NextLetter(Now);
            if (due != null)
            {
                if (due.Quest == null) Issue(due, realm);
                else { _fronts.Remove(due); Assess(due.Quest); }
                SpaceLetters();
                return;
            }
            if (!ReviewDue(Now)) return;
            var candidates = _fronts.Where(f => f.Quest != null && !f.Quest.AwaitingLetter && !f.War.TerminalResolutionQueued && !f.War.ParleyPending)
                .Select(f => f.Quest.ProposeTask(f.War)).Where(p => p != null).OrderByDescending(p => p.Priority).ToList();
            _nextReview = Now + MBRandom.RandomInt(5, 9);
            if (candidates.Count > 0) { candidates[0].Issue(); SpaceLetters(); }
        }

        private MarshalCampaignEntry NextLetter(double day) => _fronts.Where(f => f.Quest == null
            ? !f.War.ParleyPending && !f.War.TerminalResolutionQueued && f.Arrival <= day
            : f.Quest.AwaitingLetter && f.Quest.LetterDay <= day).OrderBy(f => f.Quest?.LetterDay ?? f.Arrival).FirstOrDefault();

        private bool ReviewDue(double day) => day >= _nextReview && !_fronts.Any(f => f.Quest?.HasTask == true)
            && _fronts.Any(f => f.Quest?.AwaitingLetter == false);

        private void SpaceLetters() => _nextLetter = Now + MBRandom.RandomInt(6, 13) / 24d;

        internal void DeferReview(double day) => _nextReview = day;

        internal bool HasPersonalCommitment => _fronts.Any(other => other.Quest?.PersonalCommitment == true);

        private void Issue(MarshalCampaignEntry f, Kingdom realm)
        {
            var enemy = Scores.GetOpposingKingdom(f.War, realm);
            bool busy = HasPersonalCommitment;
            MarshalCampaignPlan plan;
            if (f.War.ConflictType == WarScoreConflictType.CivilWar)
                plan = MarshalCampaignPlan.Civil(realm, enemy, f.War, Rebellion(enemy), busy);
            else
            {
                var record = Campaign.Current.GetCampaignBehavior<ForeignPolicyBehavior>()?.GetActiveWar(realm, enemy);
                if (record?.HasPublicDeclarationMotive != true || record.AttackerKingdomId != realm.StringId) record = null;
                plan = MarshalCampaignPlan.Choose(realm, enemy, f.War, record?.PublicDeclarationMotiveType,
                    record?.PublicDeclarationSubjectId, record?.SiteFaithId);
                if (busy && plan.Goal == MarshalGoal.Battle)
                    plan = MarshalCampaignPlan.Delegable(enemy, f.War) ?? plan;
            }
            bool first = !_fronts.Any(x => x.Quest?.AwaitingLetter == false);
            f.Quest = new MarshalCampaignQuest(realm, enemy, f.Appointment, f.War, plan, Now);
            if (first) _nextReview = f.Quest.ReviewDay;
            f.Quest.StartQuest();
        }

        private void Battle(MapEvent battle)
        {
            if (_fronts.Count == 0 || battle?.Winner == null || !battle.Winner.Parties.Any(p => p.Party == PartyBase.MainParty)) return;
            var losers = battle.Winner == battle.AttackerSide ? battle.DefenderSide : battle.AttackerSide;
            foreach (var f in _fronts)
            {
                var q = f.Quest;
                if (q == null || q.AwaitingLetter || !Serving(q)) continue;
                if (battle.IsSiegeAssault && battle.Winner == battle.AttackerSide && losers.Parties.Any(p => p.Party?.MapFaction == q.Enemy))
                    q.PersonalSiege(battle.MapEventSettlement);
                if ((battle.IsFieldBattle || battle.IsSiegeOutside) &&
                    MajorEngagement(losers.Parties.Where(p => p.Party?.MapFaction == q.Enemy).Sum(p => p.HealthyManCountAtStart)))
                    q.Victory();
            }
        }

        internal const int MajorEnemyCount = 200;
        internal static bool MajorEngagement(int enemies) => enemies >= MajorEnemyCount;

        internal bool HasActiveOrders(Kingdom realm) => _fronts.Any(f =>
            f.Quest?.Realm == realm && f.Quest.IsOngoing && !f.Quest.AwaitingLetter);

        internal bool HasCivilAssignment(Kingdom realm) => _fronts.Any(f =>
            f.Quest?.Civil == true && f.Quest.Realm == realm && !f.Quest.AwaitingLetter && Serving(f.Quest));

        private MarshalCampaignEntry Find(Kingdom enemy) => enemy == null ? null : _fronts.FirstOrDefault(f =>
            f.Quest?.Enemy == enemy && !f.Quest.AwaitingLetter && Serving(f.Quest));

        private void Raid(Village village, Village.VillageStates previous, Village.VillageStates state, MobileParty attacker)
        {
            if (state != Village.VillageStates.Looted || _fronts.Count == 0) return;
            var q = Find(village?.Settlement?.MapFaction as Kingdom)?.Quest;
            if (q == null || attacker?.MapFaction != q.Realm) return;
            q.Raid(village.Settlement.StringId, attacker == MobileParty.MainParty ||
                attacker.MapEvent?.AttackerSide?.Parties.Any(p => p.Party == PartyBase.MainParty) == true);
        }

        private void Aftermath(MobileParty attacker, Settlement site, SiegeAftermathAction.SiegeAftermath choice,
            Clan previous, Dictionary<MobileParty, float> contributions)
        {
            var q = Find(previous?.Kingdom)?.Quest;
            if (q == null || attacker?.MapFaction != q.Realm) return;
            bool commanded = attacker == MobileParty.MainParty;
            if (commanded || contributions?.ContainsKey(MobileParty.MainParty) == true) q.PersonalSiege(site);
            q.Plunder(site, choice, commanded);
        }

        // Return unratified occupations only after taking the military snapshot.
        internal void BeforeTreaty(WarScoreRecord war)
        {
            var f = _fronts.FirstOrDefault(x => x.War == war && x.Quest?.AwaitingLetter == false && Serving(x.Quest));
            if (f == null) return;
            f.Quest.Refresh();
            f.BeforeTreaty = f.Quest.Achieved;
            f.SanctuaryWithdrawn = f.Quest.SanctuaryWithdrawn;
        }

        internal void AfterTreaty(WarScoreRecord war, bool absorbed)
        {
            var f = _fronts.FirstOrDefault(x => x.War == war && x.BeforeTreaty.HasValue);
            if (f == null) return;
            f.BeforeTreaty = null;
            if (f.PoliticalPeace && Serving(f.Quest)) FinishCampaign(f, PoliticalResult(f.Quest, absorbed));
            else f.Quest.Refresh();
            f.PoliticalPeace = false;
        }

        private static bool PoliticalResult(MarshalCampaignQuest q, bool absorbed)
        {
            var clients = ClientKingdomBehavior.Instance;
            if (q.Goal == MarshalGoal.Liberation)
                return !absorbed && !q.Realm.IsEliminated && clients != null && clients.GetSuzerain(q.Realm) == null
                    && (q.Realm.Fiefs.Count != 0 || !q.EntireDomainHeldBy(q.Enemy));
            if (absorbed || clients?.IsClientOf(q.Enemy, q.Realm) == true) return true;
            return q.Enemy.Fiefs.Count == 0 && q.EntireDomainHeldBy(q.Realm);
        }

        private void OnPeace(IFaction first, IFaction second, MakePeaceAction.MakePeaceDetail detail)
        {
            var realm = Clan.PlayerClan?.Kingdom;
            var f = Find((first == realm ? second : second == realm ? first : null) as Kingdom);
            if (f == null || f.Quest.Civil) return;
            var q = f.Quest;
            if (q.Political && f.BeforeTreaty.HasValue) { f.PoliticalPeace = true; return; }
            if (f.BeforeTreaty.HasValue ? f.SanctuaryWithdrawn : q.SanctuaryWithdrawn) { Cancel(f); return; }
            FinishCampaign(f, q.Political ? PoliticalResult(q, false) : f.BeforeTreaty ?? q.Achieved);
        }

        internal static void CivilResult(Kingdom rebels, bool withdraw, bool loyalistVictory = false)
        {
            var behavior = Campaign.Current?.GetCampaignBehavior<MarshalCampaignBehavior>();
            var f = behavior?.Find(rebels);
            if (f?.Quest?.Civil != true) return;
            if (withdraw || f.Quest.QuestGiver != f.Quest.Realm.Leader) { behavior.Cancel(f); return; }
            f.Quest.ReducedPenalty = loyalistVictory;
            behavior.FinishCampaign(f, f.Quest.CivilSnapshot ?? f.Quest.Achieved);
        }

        internal static void SnapshotClaim(Kingdom rebels)
        {
            var q = Campaign.Current?.GetCampaignBehavior<MarshalCampaignBehavior>()?.Find(rebels)?.Quest;
            if (q?.Civil == true && !q.CivilSnapshot.HasValue) q.CivilSnapshot = q.Achieved;
        }

        private void FinishCampaign(MarshalCampaignEntry f, bool success)
        {
            var q = f.Quest;
            if (!success && !q.Disobeyed && Now - q.Issued < 3) { Cancel(f); return; }
            q.Seal(success, Now + RoyalMessenger.TravelDays(q.Realm.Leader));
            if (q.Political) q.Refresh();
        }

        private static void Assess(MarshalCampaignQuest quest)
        {
            var ruler = quest.Realm.Leader;
            int relation = quest.Successful ? 10 : quest.ReducedPenalty ? -2 : -5;
            int influence = quest.Successful ? 100 : 0;
            float controversy = Council.AddControversyWithLimit(quest.Realm, PrivyCouncilOffice.Marshal,
                quest.Successful ? -15 : quest.ReducedPenalty ? 5 : 10, "marshal campaign", float.MaxValue);
            if (ruler != quest.Marshal)
                RelationMemoryService.ApplyChangeWithDefaultDuration(ruler, quest.Marshal, relation, false,
                    RelationMemorySources.MarshalCampaign, RelationMemoryScope.Personal);
            if (influence > 0) ChangeClanInfluenceAction.Apply(Clan.PlayerClan, influence);
            if (quest.Successful) DynamicRenownBehavior.Reward(quest.Marshal.Clan, 15);
            else DynamicRenownBehavior.Lose(quest.Marshal.Clan, quest.ReducedPenalty ? 5 : 10, RenownLoss.Campaign);
            quest.Deliver(ruler, relation, controversy, influence);
        }
    }
}
