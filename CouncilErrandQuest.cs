using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Localization;
using TaleWorlds.SaveSystem;

namespace BellumCivile
{
    // The offer is saved separately: declining an invitation must never start a native quest.
    public sealed class CouncilBrief
    {
        [SaveableField(1)] internal Kingdom Realm;
        [SaveableField(2)] internal Hero Ruler;
        [SaveableField(3)] internal Hero Officer;
        [SaveableField(4)] internal PrivyCouncilOffice Office;
        [SaveableField(5)] internal int Serial;
        [SaveableField(6)] internal string Duty;
        [SaveableField(7)] internal float Due;
        [SaveableField(8)] internal Settlement Site;
        [SaveableField(9)] internal Hero Contact;
        [SaveableField(10)] internal Kingdom Foreign;
        [SaveableField(11)] internal string PlotId;
        [SaveableField(12)] internal int Suspect;
        [SaveableField(13)] internal int Evidence;
        [SaveableField(14)] internal int Verdict;
        [SaveableField(15)] internal int PlotType;
        [SaveableField(16)] internal int Clue;
        [SaveableField(17)] internal int Accused;
        [SaveableField(18)] internal bool GuardReport;
        internal bool Investigation => !string.IsNullOrEmpty(PlotId);
        internal bool Delivery => Duty == "seneschal_stockpile_provisions" || Duty == "seneschal_subsidize_infrastructure";
        internal bool Grain => Duty == "seneschal_stockpile_provisions";
        internal int Quantity => Grain ? 20 : 10;

        internal TextObject Title
        {
            get
            {
                switch (Investigation ? null : Duty)
                {
                    case "seneschal_audit_vassals": return new TextObject("{=BC_TaskBooks}The Missing Tribute");
                    case "seneschal_subsidize_infrastructure": return new TextObject("{=BC_TaskWorks}The Crown's Works");
                    case "seneschal_stockpile_provisions": return new TextObject("{=BC_TaskGrain}Empty Granaries");
                    case "seneschal_restore_order": return new TextObject("{=BC_TaskPeace}A Restless Populace");
                    case "chancellor_appease_nobles": return new TextObject("{=BC_TaskAppeal}A Fragile Reconciliation");
                    case "chancellor_improve_foreign_relations": return new TextObject("{=BC_TaskEmbassy}An Embassy of Goodwill");
                    case "chancellor_fabricate_grievances": return new TextObject("{=BC_TaskCharter}A Question of Birthright");
                    case DefensivePactThreatRules.ChancellorAssignmentId: return new TextObject("{=BC_TaskWord}Assurances of Peace");
                    case "spymaster_uncover_dissent": return new TextObject("{=BC_TaskWhispers}Whispers of Treason");
                    case "spymaster_sow_rumors": return new TextObject("{=BC_TaskRumours}A Poisoned Reputation");
                    default: return new TextObject("{=BC_TaskSpy}A Stranger in Our Midst");
                }
            }
        }

        internal TextObject Instructions()
        {
            TextObject orders;
            switch (Investigation ? null : Duty)
            {
                case "seneschal_audit_vassals":
                    orders = new TextObject("{=BC_TaskBooksOrder}The reeve at {PLACE} swears he sent the full tribute. My clerk swears otherwise. Go there and examine the accounts before I call either man a liar.");
                    break;
                case "seneschal_subsidize_infrastructure":
                    orders = new TextObject("{=BC_TaskWorksOrder}The masons at {PLACE} are idle for want of scaffolding. Take them {COUNT} loads of hardwood and see the work resumed.");
                    break;
                case "seneschal_stockpile_provisions":
                    orders = new TextObject("{=BC_TaskGrainOrder}The granaries at {PLACE} are all but bare. Take {COUNT} sacks of grain there and see that they reach the storehouse.");
                    break;
                case "seneschal_restore_order":
                    orders = new TextObject("{=BC_TaskPeaceOrder}The people of {PLACE} have laid a grievance before me. Hear them in my stead and settle the matter before there is blood in the streets.");
                    break;
                case "chancellor_appease_nobles":
                    orders = new TextObject("{=BC_TaskAppealOrder}I would sooner have {LORD} at my table than in the company of my enemies. Speak to this vassal on my behalf and seek a reconciliation.");
                    break;
                case "chancellor_improve_foreign_relations":
                    orders = new TextObject("{=BC_TaskEmbassyOrder}Our merchants complain of the cold welcome they receive across the border. Seek an audience with {LORD} and speak of what both our realms stand to gain by friendship.");
                    break;
                case "chancellor_fabricate_grievances":
                    orders = new TextObject("{=BC_TaskCharterOrder}My scribes tell me an old charter lies among the records at {PLACE}. Examine the seals yourself. I will not press a claim on the strength of a worthless deed.");
                    break;
                case DefensivePactThreatRules.ChancellorAssignmentId:
                    orders = new TextObject("{=BC_TaskWordOrder}Our neighbours mistake every muster for a threat. Speak with {LORD} and give assurances that we mean to keep the peace.");
                    break;
                case "spymaster_uncover_dissent":
                    orders = new TextObject("{=BC_TaskWhispersOrder}Someone at {PLACE} has been paying messengers to ride by night. Meet our informant and learn whose business takes them out so late.");
                    break;
                case "spymaster_sow_rumors":
                    orders = new TextObject("{=BC_TaskRumoursOrder}At {PLACE} a merchant in our pay is about to leave for the frontier. Meet him and decide what tale he should carry abroad.");
                    break;
                default:
                    orders = new TextObject("{=BC_TaskSpyOrder}An informant in {PLACE} sends word that {PLOT}. The stranger you seek {SIGN}. Question the three travellers there and take the culprit into custody under my seal.")
                        .SetTextVariable("PLOT", PlotClue()).SetTextVariable("SIGN", Sign(Clue));
                    break;
            }
            return orders.SetTextVariable("PLACE", Site?.Name ?? TextObject.GetEmpty())
                .SetTextVariable("LORD", Contact?.Name ?? TextObject.GetEmpty()).SetTextVariable("COUNT", Quantity);
        }

        private TextObject PlotClue()
        {
            switch (PlotType)
            {
                case 0: return new TextObject("{=BC_PlotRobbers}foreign silver is finding its way to the highwaymen");
                case 1: return new TextObject("{=BC_PlotRevolt}an agent is stirring up the townsfolk against us");
                case 2: return new TextObject("{=BC_PlotCourt}someone is paying handsomely for scandal at court");
                case 3: return new TextObject("{=BC_PlotNames}a stranger is spreading lies about our nobles");
                case 4: return new TextObject("{=BC_PlotDissent}a stranger has been sounding out discontented lords");
                default: return new TextObject("{=BC_PlotRebels}an envoy from abroad is bringing aid to the rebels");
            }
        }

        internal static TextObject Sign(int clue) => new TextObject(clue == 0
            ? "{=BC_ClueMill}crossed the mill bridge after dusk and paid with a clipped silver coin"
            : clue == 1 ? "{=BC_ClueNorth}arrived by the north road at dawn and asked for the old ferryman"
            : "{=BC_ClueSalt}came in with the salt carts and asked to buy sealing wax");

        internal TextObject Letter() => new TextObject("{=BC_CouncilTaskLetter}A letter arrives bearing the seal of {RULER}.\n\n\"My {NAME},\n\n{ORDERS}\n\nSend word by {DATE}. If your other duties detain you, I shall leave the matter to my servants.\"")
            .SetTextVariable("RULER", Ruler.Name).SetTextVariable("NAME", Officer.Name)
            .SetTextVariable("ORDERS", Instructions()).SetTextVariable("DATE", CampaignTime.Days(Due).ToString());
    }

    public sealed class CouncilErrandQuest : QuestBase
    {
        [SaveableField(1)] internal CouncilBrief Brief;
        internal CouncilErrandQuest(CouncilBrief brief) : base("bc_errand_" + Guid.NewGuid().ToString("N"),
            brief.Ruler, CampaignTime.Never, 0) { Brief = brief; }

        public override TextObject Title => Brief.Title;
        public override string SpecialQuestType => "BellumCouncilDuty";
        public override bool IsRemainingTimeHidden => true;
        protected override void SetDialogs() { }
        protected override void InitializeQuestOnGameLoad() { }
        protected override void OnStartQuest()
        {
            AddLog(Brief.Letter(), true);
            if (Brief.Site != null) AddTrackedObject(Brief.Site);
            else if (Brief.Contact != null) AddTrackedObject(Brief.Contact);
        }

        internal void Record(TextObject text) => AddLog(text, true);

        internal void Report(bool success)
        {
            AddLog(new TextObject(success ? "{=BC_CouncilTaskDone}You have carried out the Crown's wishes. Word of your service has been sent to court."
                : "{=BC_CouncilTaskLost}The task you undertook for the Crown has come to nothing."), true);
            if (success) CompleteQuestWithSuccess();
            else CompleteQuestWithFail();
        }
    }
}
