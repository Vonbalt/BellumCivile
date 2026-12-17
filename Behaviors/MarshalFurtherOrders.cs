using System;
using System.Collections.Generic;
using System.Linq;
using BellumCivile.Behaviors;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.Localization;
using TaleWorlds.SaveSystem;

namespace BellumCivile
{
    public sealed partial class MarshalCampaignQuest
    {
        private const int TaskDays = 15;
        internal enum TaskKind { None, Relief, Recovery, Rescue, Battle, Raid }
        [SaveableField(15)] private int _task;
        [SaveableField(16)] private int _lastTask;
        [SaveableField(17)] private Settlement _site;
        [SaveableField(18)] private Hero _captive;
        [SaveableField(19)] private double _due;
        [SaveableField(20)] private List<string> _villages;
        [SaveableField(21)] private int _taskProgress;
        [SaveableField(22)] private int _taskEntry;
        [SaveableField(26)] private List<Hero> _rescuable;
        private Settlement _personalSiege;
        private Settlement _releasedAt;
        internal bool Rescuing => Task == TaskKind.Rescue && !AwaitingLetter;

        private TaskKind Task => (TaskKind)_task;
        private int TaskCount => Task == TaskKind.Raid ? 2 : 1;
        private static double Today => CampaignTime.Now.ToDays;
        private void ScheduleReview() => ReviewDay = Today + MBRandom.RandomInt(5, 9);

        internal string DebugStatus(double review)
        {
            if (AwaitingLetter) return $"{Title}: success={Successful}; letter in {LetterDay - Today:0.0} days.";
            var task = Task == TaskKind.None ? $"shared review in {Math.Max(0, review - Today):0.0} days"
                : $"{Task} {_taskProgress}/{TaskCount}, {_due - Today:0.0} days left";
            return $"{Title}: {Goal} {Progress()}/{_required}; {task}.";
        }

        private bool Eligible(Hero hero) => hero != null && hero != Marshal && hero.IsAlive && hero.IsLord &&
            hero.Clan?.Kingdom == Realm && !HostageCustodyGuard.IsProtected(hero);

        private bool Captive(Hero hero) => Eligible(hero) && hero.IsPrisoner &&
            RetainedTreatyPrisonerBehavior.GetCaptorKingdom(hero) == Enemy;

        internal static int RescuePriority(bool sovereign, bool heir, bool family) =>
            sovereign ? 3 : heir ? 2 : family ? 1 : 0;

        private void SelectCaptive()
        {
            _rescuable = Realm.Clans.SelectMany(c => c.Heroes).Where(Captive).Distinct().ToList();
            if (_rescuable.Count == 0) return;
            Hero heir = DynasticHeirBehavior.Instance?.GetDynasticHeir(Realm);
            int best = 0;
            foreach (var hero in _rescuable)
            {
                int priority = RescuePriority(hero == Realm.Leader, hero == heir,
                    hero.Clan == Realm.RulingClan && !HouseholdMembership.IsRetainer(hero));
                if (priority <= best) continue;
                _captive = hero;
                best = priority;
            }
            if (_captive != null) _rescuable = null;
        }

        internal void TrackCaptive(Hero hero)
        {
            if (_rescuable != null && Captive(hero) && !_rescuable.Contains(hero))
            {
                _rescuable.Add(hero);
                RefreshCaptives();
            }
        }

        private bool RescueAvailable()
        {
            _personalSiege = _releasedAt = null;
            if (_captive != null) return Captive(_captive);
            if (_rescuable == null) return false;
            if (_rescuable.RemoveAll(h => !Captive(h)) != 0) RefreshCaptives();
            return _rescuable.Count != 0;
        }

        private TextObject CaptiveList() => new TextObject("{=BC_MarshalQuest_Prisoners}\nIn enemy hands: {NAMES}.")
            .SetTextVariable("NAMES", string.Join(", ", _rescuable.Select(h => h.Name.ToString())));

        private void RefreshCaptives()
        {
            if (_rescuable.Count != 0)
                JournalEntries[_taskEntry].LogText.SetTextVariable("CAPTIVES", CaptiveList());
        }

        internal static TaskKind SelectTask(TaskKind skip, bool siege, bool occupation, bool rescue, float battles, float raids)
        {
            if (siege && skip != TaskKind.Relief) return TaskKind.Relief;
            if (occupation && skip != TaskKind.Recovery) return TaskKind.Recovery;
            if (rescue && skip != TaskKind.Rescue) return TaskKind.Rescue;
            if (battles <= -20 && skip != TaskKind.Battle) return TaskKind.Battle;
            if (raids <= -10 && skip != TaskKind.Raid) return TaskKind.Raid;
            return TaskKind.None;
        }

        internal bool HasTask => Task != TaskKind.None;
        internal sealed class TaskOffer
        {
            internal int Priority;
            internal Action Issue;
        }

        internal static int Urgency(TaskKind kind, bool royal) =>
            kind == TaskKind.Rescue && royal ? 6 : kind == TaskKind.Relief ? 5 :
            kind == TaskKind.Recovery ? 4 : kind == TaskKind.Rescue ? 3 :
            kind == TaskKind.Battle ? 2 : kind == TaskKind.Raid ? 1 : 0;

        internal void MaintainTask()
        {
            if (Task != TaskKind.None)
            {
                if ((Task == TaskKind.Recovery && _site.MapFaction == Realm) ||
                    (Task == TaskKind.Relief && !_site.IsUnderSiege && _site.MapFaction == Realm))
                    CreditTask();
                else if ((Task == TaskKind.Rescue && !RescueAvailable()) ||
                    (Task == TaskKind.Recovery && _site.MapFaction != Enemy) ||
                    (Task == TaskKind.Relief && _site.MapFaction != Realm && _site.MapFaction != Enemy))
                    FinishTask(null);
                else if (Today >= _due || (Task == TaskKind.Relief && _site.MapFaction == Enemy))
                    FinishTask(false);
            }
        }

        internal TaskOffer ProposeTask(WarScoreRecord war)
        {
            int sign = war.AttackerKingdomId == Realm.StringId ? 1 : -1;
            var siege = Realm.Settlements.FirstOrDefault(s => s.IsFortification && s.SiegeEvent?.BesiegerCamp?.MapFaction == Enemy);
            var lost = war.FiefSnapshots.Where(s => s.OriginalOwnerKingdomId == Realm.StringId)
                .Select(s => Settlement.Find(s.SettlementId)).FirstOrDefault(s => s?.MapFaction == Enemy);
            var skip = (TaskKind)_lastTask;
            _lastTask = 0;
            if (skip != TaskKind.Rescue && sign * war.PrisonerScore <= -15) SelectCaptive();
            var named = _captive;
            var pool = _rescuable;
            _captive = null;
            _rescuable = null;
            bool canRaid = Goal != MarshalGoal.Raid && PoliticalContextBehavior.For(Realm.Leader).Plunder >= 0
                && (!Civil || Realm.Leader.GetTraitLevel(DefaultTraits.Mercy) <= 0);
            var kind = named != null ? TaskKind.Rescue : SelectTask(skip, siege != null, lost != null, pool?.Count > 0,
                PersonalCommitment ? 0 : war.BattleScore * sign, canRaid ? war.RaidScore * sign : 0);
            if (kind == TaskKind.None || (kind == TaskKind.Raid && (!Marshal.CanRaid ||
                Enemy.Settlements.Count(s => s.IsVillage && RoyalArmyOrdersBehavior.RaidAvailable(s.Village, Enemy)) < 2))) return null;
            return new TaskOffer
            {
                Priority = Urgency(kind, named != null),
                Issue = () =>
                {
                    if (kind == TaskKind.Rescue) { _captive = named; _rescuable = pool; }
                    IssueTask(kind, siege, lost);
                }
            };
        }

        private void IssueTask(TaskKind kind, Settlement siege, Settlement lost)
        {
            TextObject order;
            switch (kind)
            {
                case TaskKind.Relief:
                    _site = siege;
                    order = new TextObject("{=BC_MarshalQuest_Relief}Our people at {SITE} are besieged. See that the siege is lifted before the garrison is forced to yield.").SetTextVariable("SITE", siege.Name);
                    break;
                case TaskKind.Recovery:
                    _site = lost;
                    order = new TextObject("{=BC_MarshalQuest_Recovery}The loss of {SITE} weighs heavily upon us. See that it is brought back under our banners.").SetTextVariable("SITE", lost.Name);
                    break;
                case TaskKind.Rescue:
                    order = _captive == Realm.Leader
                        ? new TextObject("{=BC_MarshalQuest_RoyalRescue}Our sovereign, {CAPTIVE}, has fallen into enemy hands. The realm looks to you to secure our sovereign's freedom.")
                        : _captive != null
                            ? new TextObject("{=BC_MarshalQuest_Rescue}It grieves me that {CAPTIVE}, of my own house, languishes in captivity. I entrust you with securing their freedom.")
                            : new TextObject("{=BC_MarshalQuest_AnyRescue}Too many of our nobles languish in enemy captivity. Seek out their captors or storm the strongholds where they are held. I would have at least one of our own restored to freedom.");
                    if (_captive != null) order.SetTextVariable("CAPTIVE", _captive.Name);
                    break;
                case TaskKind.Battle:
                    order = new TextObject("{=BC_MarshalQuest_Victories}Our recent defeats have emboldened the enemy. Lead our men to victory in a major engagement and restore their confidence.");
                    break;
                case TaskKind.Raid:
                    _villages = new List<string>();
                    order = new TextObject("{=BC_MarshalQuest_Retaliate}Our villages have suffered greatly. Lead your men in raids upon two of the enemy's villages in return.");
                    break;
                default: return;
            }
            _task = (int)kind;
            _taskProgress = 0;
            _due = Today + TaskDays;
            var message = (Realm.Leader.IsPrisoner
                ? new TextObject("{=BC_MarshalQuest_Household}A messenger brings urgent word from the royal household:\n\n\"{ORDERS} You have {DAYS} days to see it done.\"\n\nDue by {DATE}.")
                : new TextObject("{=BC_MarshalQuest_Further}A messenger brings fresh orders from {RULER}:\n\n\"{ORDERS} I give you {DAYS} days to see it done.\"\n\nDue by {DATE}."))
                .SetTextVariable("RULER", Realm.Leader.Name).SetTextVariable("ORDERS", order)
                .SetTextVariable("DAYS", TaskDays).SetTextVariable("DATE", CampaignTime.Days((float)_due).ToString());
            var title = new TextObject("{=BC_MarshalQuest_FrontOrders}Fresh Orders: {FRONT}").SetTextVariable("FRONT", Title);
            _taskEntry = JournalEntries.Count;
            TextObject objective = null;
            if (kind == TaskKind.Battle) objective = BattleObjective(true);
            if (kind == TaskKind.Raid)
                objective = new TextObject("{=BC_MarshalQuest_TwoRaids}Personally raid 2 different villages belonging to {ENEMY}.").SetTextVariable("ENEMY", Enemy.Name);
            if (kind == TaskKind.Rescue)
                objective = _captive == null
                    ? new TextObject("{=BC_MarshalQuest_FreeAny}Personally rescue a noble of your realm through battle or siege.")
                    : new TextObject("{=BC_MarshalQuest_FreeNamed}Personally rescue {CAPTIVE} through battle or siege.").SetTextVariable("CAPTIVE", _captive.Name);
            var journal = objective == null ? message :
                new TextObject("{=BC_MarshalQuest_TaskJournal}{LETTER}\n\nObjective: {OBJECTIVE}{CAPTIVES}")
                    .SetTextVariable("LETTER", message).SetTextVariable("OBJECTIVE", objective)
                    .SetTextVariable("CAPTIVES", _rescuable == null ? TextObject.GetEmpty() : CaptiveList());
            AddDiscreteLog(journal, title, 0, TaskCount, hideInformation: true);
            ShowLetter(title, message, new TextObject("{=BC_MarshalQuest_Accept}It shall be done."));
        }

        // Dungeon releases and siege participation can arrive in either order within a campaign tick.
        internal void PersonalSiege(Settlement site)
        {
            if (!Rescuing || site == null) return;
            _personalSiege = site;
            if (_releasedAt == site) CreditTask();
        }

        private bool RescueTarget(Hero hero) =>
            hero != null && (_captive != null ? hero == _captive : _rescuable?.Contains(hero) == true);

        internal void Released(Hero hero, PartyBase formerParty, IFaction captor, EndCaptivityDetail detail)
        {
            if (!Rescuing || !RescueTarget(hero)) return;
            if (detail == EndCaptivityDetail.ReleasedAfterBattle && Eligible(hero))
            {
                if (formerParty?.IsSettlement == true)
                {
                    _releasedAt = formerParty.Settlement;
                    if (_personalSiege == _releasedAt) CreditTask();
                    return;
                }
                var battle = formerParty?.MapEvent;
                if ((captor == Enemy || (captor as Clan)?.Kingdom == Enemy) && battle != null &&
                    battle.Winner?.Parties.Any(p => p.Party == PartyBase.MainParty) == true)
                {
                    CreditTask();
                    return;
                }
            }
            if (_captive != null) FinishTask(null);
            else
            {
                _rescuable.Remove(hero);
                if (_rescuable.Count == 0) FinishTask(null);
                else RefreshCaptives();
            }
        }

        private void CreditTask()
        {
            if (Today > _due) { FinishTask(false); return; }
            JournalEntries[_taskEntry].UpdateCurrentProgress(++_taskProgress);
            if (_taskProgress >= TaskCount) FinishTask(true);
        }

        private void FinishTask(bool? success)
        {
            _lastTask = _task;
            _task = 0;
            _site = null;
            _captive = null;
            _rescuable = null;
            _personalSiege = _releasedAt = null;
            _villages = null;
            ScheduleReview();
            Campaign.Current.GetCampaignBehavior<MarshalCampaignBehavior>()?.DeferReview(ReviewDay);
            if (!success.HasValue || Realm.Leader == null)
            {
                AddLog(new TextObject("{=BC_MarshalQuest_Withdrawn}Circumstances have changed. The Crown has withdrawn its latest orders."));
                return;
            }
            var council = Campaign.Current.GetCampaignBehavior<PrivyCouncilBehavior>();
            council.AddControversy(Realm, PrivyCouncilOffice.Marshal, success.Value ? -5 : 3, "marshal assignment");
            RelationMemoryService.ApplyChangeWithDefaultDuration(Realm.Leader, Marshal, success.Value ? 2 : -2,
                false, RelationMemorySources.MarshalCampaign, RelationMemoryScope.Personal);
            if (success.Value)
            {
                ChangeClanInfluenceAction.Apply(Clan.PlayerClan, 25);
                var army = MobileParty.MainParty.Army;
                if (army?.LeaderParty == MobileParty.MainParty && army.Cohesion < 100)
                    army.Cohesion = Math.Min(100f, army.Cohesion + 10);
                AddLog(new TextObject("{=BC_MarshalQuest_TaskWon}You have carried out the Crown's latest orders. Your standing at court has improved."));
            }
            else AddLog(new TextObject("{=BC_MarshalQuest_TaskLost}You have failed to carry out the Crown's latest orders. Your conduct is questioned at court."));
        }
    }
}
