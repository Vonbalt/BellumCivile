using System;
using System.Collections.Generic;
using System.Linq;
using BellumCivile.Behaviors;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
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

        private TaskKind Task => (TaskKind)_task;
        private int TaskCount => Task == TaskKind.Battle || Task == TaskKind.Raid ? 2 : 1;
        private static double Today => CampaignTime.Now.ToDays;
        private void ScheduleReview() => ReviewDay = Today + MBRandom.RandomInt(5, 9);

        internal string DebugStatus()
        {
            if (AwaitingLetter) return $"{Title}: success={Successful}; letter in {LetterDay - Today:0.0} days.";
            var task = Task == TaskKind.None ? $"review in {ReviewDay - Today:0.0} days"
                : $"{Task} {_taskProgress}/{TaskCount}, {_due - Today:0.0} days left";
            return $"{Title}: {Goal} {Progress()}/{_required}; {task}.";
        }

        private bool Captive(Hero hero) => hero?.IsPrisoner == true && hero.Clan?.Kingdom == Realm &&
            !HostageCustodyGuard.IsProtected(hero) && RetainedTreatyPrisonerBehavior.GetCaptorKingdom(hero) == Enemy;

        internal static TaskKind SelectTask(TaskKind skip, bool siege, bool occupation, bool rescue, float battles, float raids)
        {
            if (siege && skip != TaskKind.Relief) return TaskKind.Relief;
            if (occupation && skip != TaskKind.Recovery) return TaskKind.Recovery;
            if (rescue && skip != TaskKind.Rescue) return TaskKind.Rescue;
            if (battles <= -20 && skip != TaskKind.Battle) return TaskKind.Battle;
            if (raids <= -10 && skip != TaskKind.Raid) return TaskKind.Raid;
            return TaskKind.None;
        }

        internal void Review(WarScoreRecord war)
        {
            if (Task != TaskKind.None)
            {
                if ((Task == TaskKind.Recovery && _site.MapFaction == Realm) ||
                    (Task == TaskKind.Relief && !_site.IsUnderSiege && _site.MapFaction == Realm))
                    CreditTask();
                else if ((Task == TaskKind.Rescue && !Captive(_captive)) ||
                    (Task == TaskKind.Recovery && _site.MapFaction != Enemy) ||
                    (Task == TaskKind.Relief && _site.MapFaction != Realm && _site.MapFaction != Enemy))
                    FinishTask(null);
                else if (Today >= _due || (Task == TaskKind.Relief && _site.MapFaction == Enemy))
                    FinishTask(false);
                return;
            }
            if (Today < ReviewDay || war.ParleyPending || war.TerminalResolutionQueued || Realm.Leader == null) return;
            ScheduleReview();
            int sign = war.AttackerKingdomId == Realm.StringId ? 1 : -1;
            var siege = Realm.Settlements.FirstOrDefault(s => s.IsFortification && s.SiegeEvent?.BesiegerCamp?.MapFaction == Enemy);
            var lost = war.FiefSnapshots.Where(s => s.OriginalOwnerKingdomId == Realm.StringId)
                .Select(s => Settlement.Find(s.SettlementId)).FirstOrDefault(s => s?.MapFaction == Enemy);
            _captive = sign * war.PrisonerScore <= -15 ? Realm.Clans.SelectMany(c => c.Heroes)
                .FirstOrDefault(h => h != Marshal && h.IsLord && Captive(h)) : null;
            var kind = SelectTask((TaskKind)_lastTask, siege != null, lost != null, _captive != null,
                war.BattleScore * sign, war.RaidScore * sign);
            _lastTask = 0;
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
                    order = new TextObject("{=BC_MarshalQuest_Rescue}I have received word that {CAPTIVE} is in enemy hands. Lead your men to the rescue.").SetTextVariable("CAPTIVE", _captive.Name);
                    break;
                case TaskKind.Battle:
                    order = new TextObject("{=BC_MarshalQuest_Victories}Our recent defeats have emboldened the enemy. Lead our men to two victories in the field and restore their confidence.");
                    break;
                case TaskKind.Raid:
                    if (!Marshal.CanRaid || Enemy.Settlements.Count(s => s.IsVillage && RoyalArmyOrdersBehavior.RaidAvailable(s.Village, Enemy)) < 2) return;
                    _villages = new List<string>();
                    order = new TextObject("{=BC_MarshalQuest_Retaliate}Our villages have suffered greatly. Lead your men in raids upon two of the enemy's villages in return.");
                    break;
                default: return;
            }
            _task = (int)kind;
            _taskProgress = 0;
            _due = Today + TaskDays;
            var message = new TextObject("{=BC_MarshalQuest_Further}A messenger brings fresh orders from {RULER}:\n\n\"{ORDERS} I give you {DAYS} days to see it done.\"\n\nDue by {DATE}.")
                .SetTextVariable("RULER", Realm.Leader.Name).SetTextVariable("ORDERS", order)
                .SetTextVariable("DAYS", TaskDays).SetTextVariable("DATE", CampaignTime.Days((float)_due).ToString());
            var title = new TextObject("{=BC_MarshalQuest_FurtherTitle}Fresh Orders from the Crown");
            _taskEntry = JournalEntries.Count;
            AddDiscreteLog(message, title, 0, TaskCount, hideInformation: true);
            ShowLetter(title, message, new TextObject("{=BC_MarshalQuest_Accept}It shall be done."));
        }

        internal void Released(Hero hero, PartyBase formerParty, EndCaptivityDetail detail)
        {
            if (Task != TaskKind.Rescue || hero != _captive) return;
            if (detail == EndCaptivityDetail.ReleasedAfterBattle && formerParty?.MapEvent != null &&
                formerParty.MapEvent == MobileParty.MainParty.MapEvent) CreditTask();
            else FinishTask(null);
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
            _villages = null;
            ScheduleReview();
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
