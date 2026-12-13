using System;
using System.Collections.Generic;
using System.Linq;
using BellumCivile.WarPeace;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    public sealed class MarshalCampaignBehavior : CampaignBehaviorBase
    {
        private MarshalCampaignQuest _quest;
        private WarScoreRecord _pending;
        private float _appointment;
        private double _issueDay;
        private bool? _beforeTreaty;
        private bool _politicalPeace;
        private static double Now => CampaignTime.Now.ToDays;
        private static PrivyCouncilBehavior Council => Campaign.Current.GetCampaignBehavior<PrivyCouncilBehavior>();
        private static WarScoreBehavior Scores => Campaign.Current.GetCampaignBehavior<WarScoreBehavior>();

        public override void SyncData(IDataStore store)
        {
            store.SyncData("BC_MarshalQuest", ref _quest);
            store.SyncData("BC_MarshalPendingWar", ref _pending);
            store.SyncData("BC_MarshalAppointment", ref _appointment);
            store.SyncData("BC_MarshalIssueDay", ref _issueDay);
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
                if (_quest?.Rescuing == true && Active) _quest.TrackCaptive(hero);
            });
            CampaignEvents.HeroPrisonerReleased.AddNonSerializedListener(this, (hero, party, captor, detail, show) =>
            {
                if (_quest?.Rescuing == true && Active) _quest.Released(hero, party, captor, detail);
            });
            CampaignEvents.OnSettlementOwnerChangedEvent.AddNonSerializedListener(this,
                (s, open, owner, old, capturer, detail) =>
                {
                    if (_beforeTreaty.HasValue || s?.IsFortification != true || _quest == null) return;
                    if (detail == ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.BySiege &&
                        old?.Clan?.Kingdom == _quest.Enemy && capturer == Hero.MainHero)
                        _quest.PersonalSiege(s);
                    _quest.Refresh();
                });
        }

        private static PrivyCouncilOfficeRecord Office(Kingdom realm)
        {
            var clan = Clan.PlayerClan;
            if (realm == null || realm.IsEliminated || clan?.Kingdom != realm || clan.Leader != Hero.MainHero ||
                realm.RulingClan == clan || Council?.HoldsExistingOffice(clan, PrivyCouncilOffice.Marshal) != true)
                return null;
            return Council.GetOfficeRecord(realm, PrivyCouncilOffice.Marshal);
        }

        private bool Serving() => _quest.Marshal == Hero.MainHero && Office(_quest.Realm)?.AppointedDay == _quest.Appointment;

        internal string DebugCampaign(bool advance)
        {
            if (!WarPeaceRevampBehavior.IsRevampEnabled()) return "War & Peace revamp is disabled.";
            if (_quest == null && Office(Clan.PlayerClan?.Kingdom) == null) return "You are not Marshal.";
            if (advance)
            {
                if (_quest == null && _pending == null) Tick();
                if (_quest == null) _issueDay = Now;
                else if (_quest.AwaitingLetter) _quest.LetterDay = Now;
                else _quest.ReviewDay = Now;
                Tick();
            }
            if (_quest != null) return _quest.DebugStatus();
            return _pending == null ? "No campaign pending." :
                $"Pending {_pending.WarKey}; orders due in {Math.Max(0, _issueDay - Now):0.0} days.";
        }

        private void Cancel()
        {
            _pending = null;
            var old = _quest;
            _quest = null;
            if (old?.IsOngoing == true)
                old.CompleteQuestWithCancel(new TextObject("{=BC_MarshalQuest_Cancel}The Crown has released you from these orders."));
        }

        private void Tick()
        {
            var realm = Clan.PlayerClan?.Kingdom;
            if (!WarPeaceRevampBehavior.IsRevampEnabled())
            {
                if (_pending != null || _quest != null) Cancel();
                return;
            }
            if (_quest != null)
            {
                if (!_quest.IsOngoing || _quest.Marshal != Hero.MainHero || realm == null ||
                    realm != _quest.Realm || realm.IsEliminated || realm.Leader == Hero.MainHero)
                { Cancel(); return; }
                if (_quest.AwaitingLetter)
                {
                    if (Now >= _quest.LetterDay && realm.Leader != null) Assess();
                    return;
                }
                if (_quest.Enemy.IsEliminated && Serving() && _quest.Goal == MarshalGoal.Restore)
                {
                    if (_quest.EntireDomainHeldBy(realm)) FinishCampaign(true);
                    else Cancel();
                    return;
                }
                var current = Scores.GetActiveWar(realm, _quest.Enemy);
                if (!Serving() || current == null || current.StartedDay != _quest.WarStart ||
                    current.ConflictType != WarScoreConflictType.ForeignWar || !realm.IsAtWarWith(_quest.Enemy))
                { Cancel(); return; }
                _quest.Review(current);
                return;
            }

            var office = Office(realm);
            if (office == null) { _pending = null; return; }
            if (_pending != null && (!_pending.IsActive || _appointment != office.AppointedDay ||
                _pending.ConflictType != WarScoreConflictType.ForeignWar || Scores.GetOpposingKingdom(_pending, realm) == null))
                _pending = null;
            if (_pending == null)
            {
                if (realm.FactionsAtWarWith.Count == 0) return;
                _pending = Scores.GetDisplayableWars(realm).Where(w => w.ConflictType == WarScoreConflictType.ForeignWar &&
                    !w.TerminalResolutionQueued && !w.ParleyPending && !BellumKingdomVisibilityHelper.IsTemporaryBellumKingdom(Scores.GetOpposingKingdom(w, realm)))
                    .OrderByDescending(w => Priority(realm, w)).FirstOrDefault();
                if (_pending == null) return;
                _appointment = office.AppointedDay;
                _issueDay = Now + RoyalMessenger.TravelDays(realm.Leader);
            }
            if (Now < _issueDay || realm.Leader == null || _pending.ParleyPending || _pending.TerminalResolutionQueued) return;
            var war = _pending;
            _pending = null;
            var enemy = Scores.GetOpposingKingdom(war, realm);
            if (enemy == null || enemy.IsEliminated || !realm.IsAtWarWith(enemy)) return;
            var context = Declaration(realm, enemy);
            var plan = MarshalCampaignPlan.Choose(realm, enemy, war, context?.PublicDeclarationMotiveType, context?.PublicDeclarationSubjectId);
            _quest = new MarshalCampaignQuest(realm, enemy, _appointment, war, plan, Now);
            _quest.StartQuest();
        }

        private static ActiveForeignWarRecord Declaration(Kingdom realm, Kingdom enemy)
        {
            var record = Campaign.Current.GetCampaignBehavior<ForeignPolicyBehavior>()?.GetActiveWar(realm, enemy);
            return record?.HasPublicDeclarationMotive == true && record.AttackerKingdomId == realm.StringId ? record : null;
        }

        private static int Priority(Kingdom realm, WarScoreRecord war)
        {
            bool defender = war.DefenderKingdomId == realm.StringId;
            var motive = Declaration(realm, Scores.GetOpposingKingdom(war, realm))?.PublicDeclarationMotiveType;
            var goal = MarshalCampaignPlan.CampaignGoal(war, realm.StringId, motive);
            return MarshalCampaignPlan.Priority(goal == MarshalGoal.Liberation, defender, war.OccupationScore > 0,
                defender ? -war.Score : war.Score, goal == MarshalGoal.Take || goal == MarshalGoal.Reclaim || goal == MarshalGoal.Ancestral || goal == MarshalGoal.Punish);
        }

        private bool Active => _quest?.IsOngoing == true && !_quest.AwaitingLetter && Serving();

        private void Battle(MapEvent battle)
        {
            if (battle?.Winner == null || !Active || !battle.Winner.Parties.Any(p => p.Party == PartyBase.MainParty)) return;
            if (battle.IsSiegeAssault && battle.Winner == battle.AttackerSide)
                _quest.PersonalSiege(battle.MapEventSettlement);
            if (!battle.IsFieldBattle && !battle.IsSiegeOutside) return;
            var losers = battle.Winner == battle.AttackerSide ? battle.DefenderSide : battle.AttackerSide;
            int troops = losers.Parties.Where(p => p.Party?.MapFaction == _quest.Enemy).Sum(p => p.HealthyManCountAtStart);
            if (MajorEngagement(troops)) _quest.Victory();
        }

        internal const int MajorEnemyCount = 200;
        internal static bool MajorEngagement(int enemies) => enemies >= MajorEnemyCount;

        private void Raid(Village village, Village.VillageStates previous, Village.VillageStates state, MobileParty attacker)
        {
            if (state != Village.VillageStates.Looted || !Active || village?.Settlement?.MapFaction != _quest.Enemy ||
                attacker?.MapFaction != _quest.Realm) return;
            _quest.Raid(village.Settlement.StringId, attacker == MobileParty.MainParty ||
                attacker.MapEvent?.AttackerSide?.Parties.Any(p => p.Party == PartyBase.MainParty) == true);
        }

        private void Aftermath(MobileParty attacker, Settlement site, SiegeAftermathAction.SiegeAftermath choice,
            Clan previous, Dictionary<MobileParty, float> contributions)
        {
            if (!Active || previous?.Kingdom != _quest.Enemy || attacker?.MapFaction != _quest.Realm) return;
            bool commanded = attacker == MobileParty.MainParty;
            if (commanded || contributions?.ContainsKey(MobileParty.MainParty) == true)
                _quest.PersonalSiege(site);
            _quest.Plunder(site, choice, commanded);
        }

        // The treaty returns unratified occupations before MakePeace fires. Only consume
        // this snapshot if that same peace actually goes through.
        internal void BeforeTreaty(WarScoreRecord war)
        {
            if (Active && Scores.GetActiveWar(_quest.Realm, _quest.Enemy) == war)
            {
                _quest.Refresh();
                _beforeTreaty = _quest.Achieved;
            }
        }

        internal void AfterTreaty(bool absorbed)
        {
            if (!_beforeTreaty.HasValue) return;
            _beforeTreaty = null;
            bool settled = _politicalPeace;
            _politicalPeace = false;
            if (_quest == null) return;
            if (settled)
            {
                if (Active) FinishCampaign(PoliticalResult(absorbed));
            }
            else _quest.Refresh();
        }

        private bool PoliticalResult(bool absorbed)
        {
            var clients = ClientKingdomBehavior.Instance;
            if (_quest.Goal == MarshalGoal.Liberation)
                return !absorbed && !_quest.Realm.IsEliminated && clients != null && clients.GetSuzerain(_quest.Realm) == null
                    && (_quest.Realm.Fiefs.Count != 0 || !_quest.EntireDomainHeldBy(_quest.Enemy));
            if (absorbed || clients?.IsClientOf(_quest.Enemy, _quest.Realm) == true) return true;
            return _quest.Enemy.Fiefs.Count == 0 && _quest.EntireDomainHeldBy(_quest.Realm);
        }

        private void OnPeace(IFaction first, IFaction second, MakePeaceAction.MakePeaceDetail detail)
        {
            if (!Active || !((_quest.Realm == first && _quest.Enemy == second) ||
                (_quest.Realm == second && _quest.Enemy == first))) return;
            // MakePeace precedes the execution of political terms. Do not judge a pledge from the draft.
            if (_quest.Political && _beforeTreaty.HasValue) { _politicalPeace = true; return; }
            FinishCampaign(_quest.Political ? PoliticalResult(false) : _beforeTreaty ?? _quest.Achieved);
        }

        private void FinishCampaign(bool success)
        {
            if (!success && Now - _quest.Issued < 3) { Cancel(); return; }
            _quest.Seal(success, Now + RoyalMessenger.TravelDays(_quest.Realm.Leader));
            if (_quest.Political) _quest.Refresh();
        }

        private void Assess()
        {
            var quest = _quest;
            bool sameOffice = Serving();
            _quest = null;
            var ruler = quest.Realm.Leader;
            int relation = quest.Successful ? 10 : -5;
            int influence = quest.Successful ? 100 : 0;
            float controversy = sameOffice ? Council.AddControversyWithLimit(quest.Realm, PrivyCouncilOffice.Marshal,
                quest.Successful ? -15 : 10, "marshal campaign", float.MaxValue) : 0;
            if (ruler != quest.Marshal)
                RelationMemoryService.ApplyChangeWithDefaultDuration(ruler, quest.Marshal, relation, false,
                    RelationMemorySources.MarshalCampaign, RelationMemoryScope.Personal);
            if (influence > 0) ChangeClanInfluenceAction.Apply(Clan.PlayerClan, influence);
            quest.Deliver(ruler, relation, controversy, influence);
        }
    }
}
