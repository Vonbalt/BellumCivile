using System;
using System.Collections.Generic;
using System.Linq;
using BellumCivile.Behaviors;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.SaveSystem;

namespace BellumCivile
{
    public sealed partial class MarshalCampaignQuest : QuestBase
    {
        [SaveableField(1)] internal Kingdom Realm;
        [SaveableField(2)] internal Kingdom Enemy;
        [SaveableField(3)] internal Hero Marshal;
        [SaveableField(4)] internal float Appointment;
        [SaveableField(5)] internal float WarStart;
        [SaveableField(6)] private int _goal;
        [SaveableField(7)] private List<string> _targets;
        [SaveableField(8)] private int _required;
        [SaveableField(9)] private int _credit;
        [SaveableField(10)] internal double Issued;
        [SaveableField(11)] internal double LetterDay;
        [SaveableField(12)] internal bool Successful;
        [SaveableField(13)] private List<string> _raided;
        [SaveableField(14)] internal double ReviewDay;
        [SaveableField(23)] private Settlement _plunderSite;
        [SaveableField(24)] private bool _spared;
        [SaveableField(25)] private int _goalEntry;

        [SaveableField(27)] internal bool Civil;
        [SaveableField(28)] internal Hero Wanted;
        [SaveableField(29)] private string _disputed;
        [SaveableField(30)] internal bool ReducedPenalty;
        [SaveableField(31)] private int _civilSnapshot;
        internal bool? CivilSnapshot
        {
            get => _civilSnapshot == 0 ? (bool?)null : _civilSnapshot > 0;
            set => _civilSnapshot = value == null ? 0 : value.Value ? 1 : -1;
        }

        internal bool PersonalCommitment => !AwaitingLetter && (Goal == MarshalGoal.Battle || Goal == MarshalGoal.Punish) && !Achieved;
        internal MarshalGoal Goal => (MarshalGoal)_goal;
        internal bool Political => Goal == MarshalGoal.Liberation || Goal == MarshalGoal.Restore;
        internal bool EntireDomainHeldBy(Kingdom victor) => _targets.Count > 0
            && _targets.All(id => Settlement.Find(id)?.MapFaction == victor);
        internal bool AwaitingLetter => LetterDay > 0;
        public override bool IsRemainingTimeHidden => true;
        // The native quest manager otherwise cancels quests without an associated Issue on reload.
        public override string SpecialQuestType => "BellumMarshalCampaign";
        public override TextObject Title => new TextObject("{=BC_MarshalQuest_Title}The Campaign Against {ENEMY}")
            .SetTextVariable("ENEMY", Enemy?.InformalName ?? Enemy?.Name ?? TextObject.GetEmpty());

        internal MarshalCampaignQuest(Kingdom realm, Kingdom enemy, float appointment, WarScoreRecord war,
            MarshalCampaignPlan plan, double now) : base("bc_marshal_" + Guid.NewGuid().ToString("N"),
                realm.Leader, CampaignTime.Never, 0)
        {
            Realm = realm;
            Enemy = enemy;
            Marshal = Hero.MainHero;
            Appointment = appointment;
            WarStart = war.StartedDay;
            Civil = plan.CivilWar;
            Wanted = plan.Wanted;
            _disputed = plan.Disputed;
            _goal = (int)plan.Goal;
            _siteFaithId = plan.SiteFaithId;
            _sanctuaryOrder = (int)plan.Order;
            _targets = plan.Targets;
            _plunderSite = plan.PlunderSite;
            _required = plan.Required;
            _raided = new List<string>();
            Issued = now;
            ScheduleReview();
        }

        protected override void SetDialogs() { }
        protected override void InitializeQuestOnGameLoad() { }

        private TextObject Instructions()
        {
            if (Goal == MarshalGoal.Sanctuary) return SanctuaryText(false);
            TextObject text;
            if (!Civil && Goal == MarshalGoal.Occupy)
                return new TextObject("{=BC_MarshalQuest_Delegate}While you attend to the other fronts, send one of our commanders to seize a foothold in enemy lands.");
            if (Civil)
            {
                switch (Goal)
                {
                    case MarshalGoal.Capture:
                        return new TextObject("{=BC_MarshalQuest_Capture}So long as {REBEL} rides free, there will be those willing to rally to the rebel cause. Have our men bring me this traitor in chains.").SetTextVariable("REBEL", Wanted.Name);
                    case MarshalGoal.Occupy:
                        return new TextObject("{=BC_MarshalQuest_Occupy}The rebels believe themselves beyond my reach. Seize their strongholds and they may yet remember the oaths they swore.");
                    case MarshalGoal.Guard:
                        return new TextObject("{=BC_MarshalQuest_Guard}I shall not surrender {TITLE} to those who take up arms against me. Defend these lands and recover what has been lost.")
                            .SetTextVariable("TITLE", DisputedName());
                    case MarshalGoal.Raid:
                        return new TextObject("{=BC_MarshalQuest_RebelRaid}Let the ringleaders pay dearly for their defiance. Lay waste to the villages of {SITE}, or take the stronghold and give it over to plunder.")
                            .SetTextVariable("SITE", _plunderSite.Name);
                    case MarshalGoal.Battle:
                        return new TextObject("{=BC_MarshalQuest_RebelBattle}Break the rebel host in the field. I would have you lead our men to victory in person.");
                    case MarshalGoal.Take:
                        return new TextObject("{=BC_MarshalQuest_Seat}Strike at the very seat of this rebellion. Take {SITE} and hold it for the Crown.").SetTextVariable("SITE", Settlement.Find(_targets[0]).Name);
                }
            }
            switch (Goal)
            {
                case MarshalGoal.Punish:
                    return new TextObject("{=BC_MarshalQuest_Punish}These lords have mistaken our forbearance for weakness. Lead our men to victory against their host and see that we hold at least one of their strongholds when we come to terms.");
                case MarshalGoal.Restore:
                    return new TextObject("{=BC_MarshalQuest_Restore}They swore us allegiance and now take up arms against us. Bring them to heel, that they may once more answer to our Crown.");
                case MarshalGoal.Defend:
                    text = new TextObject("{=BC_MarshalQuest_Defend}See to the defence of our towns and castles. When peace comes, not one of them should remain in enemy hands.");
                    break;
                case MarshalGoal.Liberation:
                    text = new TextObject("{=BC_MarshalQuest_Free}We have bowed to foreign masters long enough. See that we emerge from this war a free people.");
                    break;
                case MarshalGoal.Raid:
                    return new TextObject("{=BC_MarshalQuest_Raid}Strike at the lands around {SITE}. Put every village to the torch, or take the stronghold itself and give it over to plunder.")
                        .SetTextVariable("SITE", _plunderSite.Name);
                case MarshalGoal.Ancestral:
                    text = new TextObject("{=BC_MarshalQuest_Ancestral}Our enemies still hold the lands of our forefathers. Bring {COUNT} of their strongholds under our banners and hold them until we treat for peace.")
                        .SetTextVariable("COUNT", _required);
                    break;
                case MarshalGoal.Reclaim:
                case MarshalGoal.Take:
                    text = _targets.Count == 1
                        ? new TextObject("{=BC_MarshalQuest_Take}See that {TARGET} is in our hands when the time comes to treat for peace.")
                            .SetTextVariable("TARGET", Settlement.Find(_targets[0]).Name)
                        : new TextObject("{=BC_MarshalQuest_Reclaim}Our claim to these lands has gone unanswered long enough. Secure at least {COUNT} of the strongholds named below and hold them until we treat for peace.")
                            .SetTextVariable("COUNT", _required);
                    break;
                default:
                    text = new TextObject("{=BC_MarshalQuest_Battle}Seek out the enemy in the field. Lead our men to victory in three major engagements before this war is over.");
                    break;
            }
            if (Political || Goal == MarshalGoal.Defend || _targets.Count == 0 ||
                (_targets.Count == 1 && (Goal == MarshalGoal.Take || Goal == MarshalGoal.Reclaim))) return text;
            return new TextObject("{=BC_MarshalQuest_Targets}{ORDERS}\n\nRequired: {COUNT} of the following: {NAMES}.")
                .SetTextVariable("ORDERS", text).SetTextVariable("COUNT", _required)
                .SetTextVariable("NAMES", string.Join(", ", _targets.Select(id => Settlement.Find(id)?.Name.ToString())));
        }

        protected override void OnStartQuest()
        {
            var text = new TextObject("{=BC_MarshalQuest_Opening}A messenger arrives bearing a letter from {RULER}.\n\n\"My {MARSHAL},\n\nAs Marshal of the realm, you have command of our armies. I entrust this campaign to you. {ORDERS}\n\nI am counting on you.\"")
                .SetTextVariable("RULER", QuestGiver.Name).SetTextVariable("MARSHAL", Marshal.Name)
                .SetTextVariable("ORDERS", Instructions());
            LogObjective(text);
            ShowLetter(Title, text, new TextObject("{=BC_MarshalQuest_Accept}It shall be done."));
        }

        private string DisputedName() => FeudalTitleBehavior.Instance?.GetTitle(_disputed) is FeudalTitleRecord title
            ? FeudalTitleDisplayHelper.FormatTitleName(title) : _disputed;

        private TextObject BattleObjective(bool secondary) =>
            (secondary
                ? new TextObject("{=BC_MarshalQuest_OneBattle}Personally win 1 major engagement ({MIN}+ enemies) against {ENEMY}.")
                : Civil ? new TextObject("{=BC_MarshalQuest_TwoBattles}Personally win 2 major engagements ({MIN}+ enemies) against {ENEMY}.")
                : new TextObject("{=BC_MarshalQuest_ThreeBattles}Personally win 3 major engagements ({MIN}+ enemies) against {ENEMY}."))
                .SetTextVariable("MIN", MarshalCampaignBehavior.MajorEnemyCount).SetTextVariable("ENEMY", Enemy.Name);

        private TextObject Objective()
        {
            if (Goal == MarshalGoal.Sanctuary) return SanctuaryText(true);
            if (Goal == MarshalGoal.Capture)
                return new TextObject("{=BC_MarshalQuest_CaptureGoal}Have any loyalist force capture {REBEL}.").SetTextVariable("REBEL", Wanted.Name);
            if (!Civil && Goal == MarshalGoal.Occupy)
                return new TextObject("{=BC_MarshalQuest_Foothold}Hold one enemy town or castle when peace is negotiated.");
            if (Goal == MarshalGoal.Occupy)
                return new TextObject("{=BC_MarshalQuest_OccupyGoal}Hold at least {COUNT} of the rebels' original strongholds when the rebellion ends.").SetTextVariable("COUNT", _required);
            if (Goal == MarshalGoal.Guard)
                return new TextObject("{=BC_MarshalQuest_GuardGoal}Hold all the Crown's original strongholds in {TITLE} when the rebellion ends.").SetTextVariable("TITLE", DisputedName());
            if (Goal == MarshalGoal.Battle) return BattleObjective(false);
            if (Goal == MarshalGoal.Punish)
                return new TextObject("{=BC_MarshalQuest_PunishGoal}Personally win a major engagement ({COUNT}+ enemies) against {ENEMY} and hold at least one of their towns or castles when peace is negotiated.")
                    .SetTextVariable("COUNT", MarshalCampaignBehavior.MajorEnemyCount).SetTextVariable("ENEMY", Enemy.Name);
            if (Goal == MarshalGoal.Restore)
                return new TextObject("{=BC_MarshalQuest_RestoreGoal}Restore {ENEMY} to our clientage or bring the realm under our direct rule.").SetTextVariable("ENEMY", Enemy.Name);
            if (Goal == MarshalGoal.Raid && _plunderSite != null)
                return new TextObject("{=BC_MarshalQuest_Plunder}Raid every village bound to {SITE}, or capture and pillage or devastate the stronghold.")
                    .SetTextVariable("SITE", _plunderSite.Name);
            if (Goal == MarshalGoal.Defend)
                return new TextObject("{=BC_MarshalQuest_Defence}Hold or recover all our original strongholds before peace is made.");
            if (Goal == MarshalGoal.Liberation)
                return new TextObject("{=BC_MarshalQuest_Independence}Secure a peace that preserves our independence from {ENEMY}.").SetTextVariable("ENEMY", Enemy.Name);
            return new TextObject("{=BC_MarshalQuest_Hold}Strongholds to hold when peace is negotiated: {COUNT}.").SetTextVariable("COUNT", _required);
        }

        private TextObject Outstanding()
        {
            if (Goal == MarshalGoal.Punish && !Achieved)
            {
                if (_credit > 0) return new TextObject("{=BC_MarshalQuest_PunishHold}\nWe have won the battle. We must still hold a stronghold.");
                if (Progress() > 0) return new TextObject("{=BC_MarshalQuest_PunishFight}\nWe hold a stronghold. You must still win a major engagement.");
            }
            if (Civil && (Goal == MarshalGoal.Occupy || Goal == MarshalGoal.Guard))
                return new TextObject("{=BC_MarshalQuest_RebelLands}\nStrongholds: {NAMES}.").SetTextVariable("NAMES",
                    string.Join(", ", _targets.OrderBy(id => Settlement.Find(id)?.MapFaction == Realm).Select(id => Settlement.Find(id)?.Name?.ToString() ?? id)));
            if (_spared || Achieved || (Goal != MarshalGoal.Defend && Goal != MarshalGoal.Raid)) return TextObject.GetEmpty();
            var names = _targets.Where(id => Goal == MarshalGoal.Raid ? !_raided.Contains(id) : Settlement.Find(id)?.MapFaction != Realm)
                .Select(id => Settlement.Find(id)?.Name?.ToString() ?? id);
            return (Goal == MarshalGoal.Raid
                ? new TextObject("{=BC_MarshalQuest_Remaining}\nVillages still to raid: {NAMES}.")
                : new TextObject("{=BC_MarshalQuest_Missing}\nStrongholds to recover: {NAMES}."))
                .SetTextVariable("NAMES", string.Join(", ", names));
        }

        private void LogObjective(TextObject orders)
        {
            _goalEntry = JournalEntries.Count;
            var entry = new TextObject("{=BC_MarshalQuest_Journal}{ORDERS}\n\nObjective: {OBJECTIVE}{REMAINING}")
                .SetTextVariable("ORDERS", orders).SetTextVariable("OBJECTIVE", Objective())
                .SetTextVariable("REMAINING", Outstanding());
            AddDiscreteLog(entry, new TextObject("{=BC_MarshalQuest_Goal}Campaign objective"), Progress(), _required, hideInformation: true);
        }

        internal static void ShowLetter(TextObject title, TextObject body, TextObject button)
            => InformationManager.ShowInquiry(new InquiryData(title.ToString(), body.ToString(), true, false,
                button.ToString(), null, null, null), true);

        internal int Progress()
        {
            if (Goal == MarshalGoal.Sanctuary && NeedsDeed && Deed != SanctuaryDeed.Obeyed) return 0;
            if (Goal == MarshalGoal.Capture) return _credit;
            if (Political) return AwaitingLetter && Successful ? 1 : 0;
            if (Goal == MarshalGoal.Punish)
                return (_credit > 0 ? 1 : 0) + (_targets.Any(id => Settlement.Find(id)?.MapFaction == Realm) ? 1 : 0);
            if (Goal == MarshalGoal.Battle || Goal == MarshalGoal.Raid) return Math.Min(_credit, _required);
            return Math.Min(_required, _targets.Count(id => Settlement.Find(id)?.MapFaction == Realm));
        }

        internal bool Achieved => Progress() >= _required;
        internal void Refresh()
        {
            if (!IsOngoing || JournalEntries.Count == 0 || (AwaitingLetter && !Political)) return;
            int progress = Progress();
            var entry = JournalEntries[_goalEntry];
            if (Goal == MarshalGoal.Defend || Goal == MarshalGoal.Raid || Goal == MarshalGoal.Punish)
                entry.LogText.SetTextVariable("REMAINING", Outstanding());
            if (entry.CurrentProgress != progress) entry.UpdateCurrentProgress(progress);
        }

        internal void Captured()
        {
            if (Goal != MarshalGoal.Capture || _credit != 0) return;
            _credit = 1;
            Refresh();
        }

        internal void Victory()
        {
            if (Task == TaskKind.Battle) CreditTask();
            if (Goal != MarshalGoal.Battle && Goal != MarshalGoal.Punish) return;
            _credit++;
            Refresh();
        }

        internal void Raid(string id, bool personal)
        {
            if (personal && Task == TaskKind.Raid && !_villages.Contains(id))
            {
                _villages.Add(id);
                CreditTask();
            }
            if (Goal != MarshalGoal.Raid || _spared || Achieved || !_targets.Contains(id) || _raided.Contains(id)) return;
            _raided.Add(id);
            _credit++;
            Refresh();
        }

        internal void Plunder(Settlement site, SiegeAftermathAction.SiegeAftermath choice, bool commanded)
        {
            if (Goal != MarshalGoal.Raid || _plunderSite != site || _spared || Achieved) return;
            if (choice == SiegeAftermathAction.SiegeAftermath.Pillage || choice == SiegeAftermathAction.SiegeAftermath.Devastate)
            {
                _credit = _required;
                Refresh();
            }
            else if (commanded && choice == SiegeAftermathAction.SiegeAftermath.ShowMercy)
            {
                _spared = true;
                JournalEntries[_goalEntry].LogText.SetTextVariable("REMAINING", TextObject.GetEmpty());
                AddLog(new TextObject("{=BC_MarshalQuest_Spared}You spared {SITE} against the Crown's orders. The campaign objective has failed.")
                    .SetTextVariable("SITE", site.Name), true);
            }
        }

        // Wait for the siege aftermath before replacing an order on ownership change.
        internal bool ReviewObjective(MarshalCampaignBehavior campaigns, WarScoreRecord war)
        {
            if (CivilSnapshot.HasValue) return false;
            if (Goal == MarshalGoal.Sanctuary) return ReviewSanctuary(campaigns, war);
            if (Goal == MarshalGoal.Capture && !Achieved)
            {
                if (Wanted?.IsPrisoner == true && RetainedTreatyPrisonerBehavior.GetCaptorKingdom(Wanted) == Realm)
                { Captured(); return false; }
                if (Wanted?.IsAlive == true && !Wanted.IsPrisoner && Wanted.Clan?.Kingdom == Enemy &&
                    Campaign.Current.GetCampaignBehavior<FactionManagerBehavior>()?.GetFactionByRebelKingdom(Enemy)?.Leader?.Leader == Wanted) return false;
                Wanted = null;
                RedirectToBattle();
                var message = new TextObject("{=BC_MarshalQuest_WithdrawHunt}The Crown has called off the hunt for the rebel. {ORDERS}").SetTextVariable("ORDERS", Instructions());
                LogObjective(message);
                ShowLetter(Title, message,
                    new TextObject("{=BC_MarshalQuest_Accept}It shall be done."));
                return true;
            }
            if (Goal != MarshalGoal.Raid || _plunderSite == null || _plunderSite.MapFaction == Enemy || _spared || Achieved) return false;
            RedirectToBattle();
            var orders = new TextObject("{=BC_MarshalQuest_Redirect}{SITE} has changed hands. The Crown withdraws its orders to plunder the region. {ORDERS}")
                .SetTextVariable("SITE", _plunderSite.Name).SetTextVariable("ORDERS", Instructions());
            LogObjective(orders);
            ShowLetter(Title, orders, new TextObject("{=BC_MarshalQuest_Accept}It shall be done."));
            return true;
        }

        private void RedirectToBattle()
        {
            if (Task == TaskKind.Battle) FinishTask(null);
            _goal = (int)MarshalGoal.Battle;
            _targets.Clear();
            _required = Civil ? 2 : MarshalCampaignPlan.RequiredCount(Goal, 0);
            _credit = 0;
        }

        internal void Seal(bool success, double delivery)
        {
            if (Task != TaskKind.None) FinishTask(null);
            Successful = success;
            LetterDay = delivery;
            AddLog(new TextObject("{=BC_MarshalQuest_Peace}Peace has been concluded. You await word from the Crown."), true);
        }

        internal void Deliver(Hero ruler, int relation, float controversy, int influence)
        {
            var heading = Successful ? new TextObject("{=BC_MarshalQuest_Praise}A Campaign Well Fought")
                : new TextObject("{=BC_MarshalQuest_Blame}A Disappointing Campaign");
            var verdict = Successful
                ? new TextObject("{=BC_MarshalQuest_Won}You have done all I asked of you in the war against {ENEMY}. Before the assembled court I gave you command of our armies, and before that same court I shall speak of your service with pride. You have my gratitude.")
                : new TextObject("{=BC_MarshalQuest_Lost}Peace has been made with {ENEMY}, yet the task I entrusted to you remains unfinished. I expected better of my Marshal, as did many of the lords of this realm. I trust you will give us greater cause for satisfaction when next we go to war.");
            if (Disobeyed)
                verdict = new TextObject("{=BC_Shrine_Blame}The war with {ENEMY} is over, yet I have not forgotten how you set my word aside at the sanctuary. What worth is a Marshal who will not heed the Crown?");
            verdict.SetTextVariable("ENEMY", Enemy.InformalName ?? Enemy.Name);
            var text = new TextObject("{=BC_MarshalQuest_Close}A sealed message arrives from {RULER}:\n\n\"My {MARSHAL},\n\n{VERDICT}\"\n\nRelations with {RULER}: {RELATION}\nMarshal controversy: {CHANGE}\nInfluence: {INFLUENCE}")
                .SetTextVariable("RULER", ruler.Name).SetTextVariable("MARSHAL", Marshal.Name).SetTextVariable("VERDICT", verdict)
                .SetTextVariable("RELATION", relation.ToString("+0;-0;0"))
                .SetTextVariable("CHANGE", controversy.ToString("+0.#;-0.#;0"))
                .SetTextVariable("INFLUENCE", influence.ToString("+0;-0;0"));
            AddLog(text, true);
            if (Successful) CompleteQuestWithSuccess();
            else CompleteQuestWithFail();
            ShowLetter(heading, text, Successful ? new TextObject("{=BC_MarshalQuest_Duty}It was my duty.")
                : new TextObject("{=BC_Orders_Ok}Understood"));
        }
    }
}
