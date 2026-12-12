using System;
using System.Collections.Generic;
using System.Linq;
using BellumCivile.Behaviors;
using TaleWorlds.CampaignSystem;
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

        internal MarshalGoal Goal => (MarshalGoal)_goal;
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
            _goal = (int)plan.Goal;
            _targets = plan.Targets;
            _required = plan.Required;
            _raided = new List<string>();
            Issued = now;
            ScheduleReview();
        }

        protected override void SetDialogs() { }
        protected override void InitializeQuestOnGameLoad() { }

        private TextObject Instructions()
        {
            TextObject text;
            switch (Goal)
            {
                case MarshalGoal.Defend:
                    text = new TextObject("{=BC_MarshalQuest_Defend}See to the defence of our towns and castles. When peace comes, not one of them should remain in enemy hands.");
                    break;
                case MarshalGoal.Liberation:
                    text = new TextObject("{=BC_MarshalQuest_Free}We have bowed to foreign masters long enough. See that we emerge from this war a free people.");
                    break;
                case MarshalGoal.Raid:
                    text = new TextObject("{=BC_MarshalQuest_Raid}Lead your men into the enemy's lands and plunder the villages that supply their stronghold. I expect you to lead the raids in person.");
                    break;
                case MarshalGoal.Ancestral:
                    text = new TextObject("{=BC_MarshalQuest_Ancestral}Our enemies still hold the lands of our forefathers. Bring their strongholds under our banners and hold them until we treat for peace.");
                    break;
                case MarshalGoal.Reclaim:
                case MarshalGoal.Take:
                    text = _targets.Count == 1
                        ? new TextObject("{=BC_MarshalQuest_Take}See that {TARGET} is in our hands when the time comes to treat for peace.")
                            .SetTextVariable("TARGET", Settlement.Find(_targets[0]).Name)
                        : new TextObject("{=BC_MarshalQuest_Reclaim}Our claim to these lands has gone unanswered long enough. Secure the strongholds listed below and hold your gains until we treat for peace.");
                    break;
                default:
                    text = new TextObject("{=BC_MarshalQuest_Battle}Seek out the enemy in the field. I ask you to lead our men to three victories of consequence. A victory over a great host shall count for two.");
                    break;
            }
            if (Goal == MarshalGoal.Defend || _targets.Count == 0 ||
                (_targets.Count == 1 && (Goal == MarshalGoal.Take || Goal == MarshalGoal.Reclaim))) return text;
            return new TextObject("{=BC_MarshalQuest_Targets}{ORDERS}\n\nRequired: {COUNT} of the following: {NAMES}.")
                .SetTextVariable("ORDERS", text).SetTextVariable("COUNT", _required)
                .SetTextVariable("NAMES", string.Join(", ", _targets.Select(id => Settlement.Find(id)?.Name.ToString())));
        }

        protected override void OnStartQuest()
        {
            var text = new TextObject("{=BC_MarshalQuest_Opening}A messenger arrives bearing a letter from {RULER}.\n\n\"{?FEMALE}My lady{?}My lord{\\?}, as Marshal of the realm, I entrust the conduct of this campaign to you. {ORDERS}\n\nI am counting on you.\"")
                .SetTextVariable("RULER", QuestGiver.Name).SetTextVariable("FEMALE", Marshal.IsFemale ? 1 : 0)
                .SetTextVariable("ORDERS", Instructions());
            AddDiscreteLog(text, new TextObject("{=BC_MarshalQuest_Goal}Campaign objective"), Progress(), _required, hideInformation: true);
            ShowLetter(Title, text, new TextObject("{=BC_MarshalQuest_Accept}It shall be done."));
        }

        internal static void ShowLetter(TextObject title, TextObject body, TextObject button)
            => InformationManager.ShowInquiry(new InquiryData(title.ToString(), body.ToString(), true, false,
                button.ToString(), null, null, null), true);

        internal int Progress()
        {
            if (Goal == MarshalGoal.Liberation)
                return ClientKingdomBehavior.Instance?.GetSuzerain(Realm) == null ? 1 : 0;
            if (Goal == MarshalGoal.Battle || Goal == MarshalGoal.Raid) return Math.Min(_credit, _required);
            return Math.Min(_required, _targets.Count(id => Settlement.Find(id)?.MapFaction == Realm));
        }

        internal bool Achieved => Progress() >= _required;
        internal void Refresh()
        {
            if (!IsOngoing || JournalEntries.Count == 0 || (AwaitingLetter && Goal != MarshalGoal.Liberation)) return;
            int progress = Progress();
            if (JournalEntries[0].CurrentProgress != progress) JournalEntries[0].UpdateCurrentProgress(progress);
        }

        internal void Victory(int points)
        {
            if (Task == TaskKind.Battle) CreditTask();
            if (Goal != MarshalGoal.Battle) return;
            _credit += points;
            Refresh();
        }

        internal void Raid(string id)
        {
            if (Task == TaskKind.Raid && !_villages.Contains(id))
            {
                _villages.Add(id);
                CreditTask();
            }
            if (Goal != MarshalGoal.Raid || !_targets.Contains(id) || _raided.Contains(id)) return;
            _raided.Add(id);
            _credit++;
            Refresh();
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
            verdict.SetTextVariable("ENEMY", Enemy.InformalName ?? Enemy.Name);
            var text = new TextObject("{=BC_MarshalQuest_Close}A sealed message arrives from {RULER}:\n\n\"{VERDICT}\"\n\nRelations with {RULER}: {RELATION}\nMarshal controversy: {CHANGE}\nInfluence: {INFLUENCE}")
                .SetTextVariable("RULER", ruler.Name).SetTextVariable("VERDICT", verdict)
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
