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
        [SaveableField(19)] internal Settlement Second;
        [SaveableField(20)] internal Settlement Third;
        [SaveableField(21)] internal int Completed;
        [SaveableField(22)] internal int Excused;
        [SaveableField(23)] internal int Load;
        internal bool Investigation => !string.IsNullOrEmpty(PlotId);
        internal bool Delivery => Duty == "seneschal_stockpile_provisions" || Duty == "seneschal_subsidize_infrastructure";
        internal bool Grain => Duty == "seneschal_stockpile_provisions";
        internal int Quantity => Load > 0 ? Load : Grain ? 20 : 10;

        // Keep the original destinations stable for old saves, callbacks and the quest journal.
        internal Settlement Stop(int bit) => bit == 1 ? Site : bit == 2 ? Second : bit == 4 ? Third : null;
        internal int Pending => ((Site != null ? 1 : 0) | (Second != null ? 2 : 0) | (Third != null ? 4 : 0))
            & ~(Completed | Excused);
        internal int StopAt(Settlement place)
        {
            if (place == null) return 0;
            return Pending & (place == Site ? 1 : place == Second ? 2 : place == Third ? 4 : 0);
        }

        internal TextObject Places()
        {
            TextObject first = null, second = null;
            for (int bit = 1; bit <= 4; bit <<= 1)
            {
                if ((Pending & bit) == 0) continue;
                var name = Stop(bit).Name;
                if (first == null) first = name;
                else if (second == null) second = name;
                else return new TextObject("{=BC_CouncilThreePlaces}{A}, {B} and {C}")
                    .SetTextVariable("A", first).SetTextVariable("B", second).SetTextVariable("C", name);
            }
            return second == null ? first ?? TextObject.GetEmpty()
                : new TextObject("{=BC_CouncilTwoPlaces}{A} and {B}").SetTextVariable("A", first).SetTextVariable("B", second);
        }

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
                    case "spymaster_counter_espionage": return new TextObject("{=BC_TaskSeals}Under the Royal Seal");
                    case Chaplaincy.Spread: return new TextObject("{=BC_TaskPreach}A Place to Preach");
                    case Chaplaincy.Devotion: return new TextObject("{=BC_TaskVows}Promises Made in Battle");
                    case Chaplaincy.Concord: return new TextObject("{=BC_TaskTruce}Peace Among the Faithful");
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
                    orders = new TextObject("{=BC_TaskBooksOrder}Our treasury is short of silver, yet every reeve swears he paid in full. Examine the accounts at {PLACE} and find where the money went.");
                    break;
                case "seneschal_subsidize_infrastructure":
                    orders = new TextObject("{=BC_TaskWorksOrder}The masons draw their wages while the walls stand unfinished. See that the works at {PLACE} receive {COUNT} loads of hardwood apiece.");
                    break;
                case "seneschal_stockpile_provisions":
                    orders = new TextObject("{=BC_TaskGrainOrder}Word has reached me that the granaries at {PLACE} are all but bare. See that each garrison receives {COUNT} sacks of grain before the men go hungry.");
                    break;
                case "seneschal_restore_order":
                    orders = new TextObject("{=BC_TaskPeaceOrder}Petitions from {PLACE} lie unanswered on my table. Hold court there in my stead and hear what the people have to say before they take up arms.");
                    break;
                case "chancellor_appease_nobles":
                    orders = new TextObject("{=BC_TaskAppealOrder}I would sooner welcome {LORD} to my table than hear of another meeting with my enemies. Speak on my behalf and see what it will take to mend this quarrel.");
                    break;
                case "chancellor_improve_foreign_relations":
                    orders = new TextObject("{=BC_TaskEmbassyOrder}Merchants on both sides of the border are paying dearly for our quarrels. Seek an audience with {LORD} and find a way to open the roads to honest trade.");
                    break;
                case "chancellor_fabricate_grievances":
                    orders = new TextObject("{=BC_TaskCharterOrder}My scribes disagree over the extent of our rights. Examine the charters kept at {PLACE}. I will not stake my name on a doubtful seal.");
                    break;
                case DefensivePactThreatRules.ChancellorAssignmentId:
                    orders = new TextObject("{=BC_TaskWordOrder}Our neighbours see a threat in every banner we muster. Give {LORD} my word that we have no designs on their lands.");
                    break;
                case "spymaster_uncover_dissent":
                    orders = new TextObject("{=BC_TaskWhispersOrder}Riders have been changing horses by night at {PLACE}. Speak with our informants there. Find out whose business takes these men abroad at such an hour.");
                    break;
                case "spymaster_sow_rumors":
                    orders = new TextObject("{=BC_TaskRumoursOrder}A whisper in the right ear may do us more good than a hundred spears. Visit our friends at {PLACE} and give them a tale worth carrying across the border.");
                    break;
                case "spymaster_counter_espionage":
                    orders = new TextObject("{=BC_TaskSealOrder}I am told a man need only show a scrap of wax to pass himself off as my courier. Inspect the watch at {PLACE} and see who can gain entry in my name.");
                    break;
                case Chaplaincy.Spread:
                    orders = new TextObject("{=BC_TaskPreachOrder}Those who carry our faith to {PLACE} have asked for my protection. Go and secure them a welcome. I would have the people hear them willingly.");
                    break;
                case Chaplaincy.Devotion:
                    orders = new TextObject("{=BC_TaskVowsOrder}Many a noble swore a solemn vow before battle. Now the fighting is over, few remember what they promised. Visit {PLACE} and see those vows honoured.");
                    break;
                case Chaplaincy.Concord:
                    orders = new TextObject("{=BC_TaskTruceOrder}I have subjects of many faiths, and all are entitled to my protection. Hear the grievances brought before you at {PLACE} and make peace between the worshippers.");
                    break;
                default:
                    orders = new TextObject("{=BC_TaskSpyOrder}A trusted friend in {PLACE} tells me that {PLOT}. The stranger we seek {SIGN}. Question the three travellers and take the guilty one into custody. My seal is your warrant.")
                        .SetTextVariable("PLOT", PlotClue()).SetTextVariable("SIGN", Sign(Clue));
                    break;
            }
            orders.SetTextVariable("PLACE", Places()).SetTextVariable("LORD", Contact?.Name ?? TextObject.GetEmpty())
                .SetTextVariable("COUNT", Quantity);
            return Contact != null && Pending != 0
                ? new TextObject("{=BC_TaskBriefing}First, hear the witnesses at {PLACE}. I would have you know the truth of the matter before you speak in my name.\n{ORDERS}")
                    .SetTextVariable("PLACE", Places()).SetTextVariable("ORDERS", orders) : orders;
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

        internal TextObject Letter() => new TextObject("{=BC_CouncilTaskLetter}A messenger brings a letter under the seal of {RULER}.\n\n\"My {NAME},\n\n{ORDERS}\n\nI shall expect word by {DATE}. Should your duties keep you elsewhere, say so now and I will send another.\"")
            .SetTextVariable("RULER", Ruler.Name).SetTextVariable("NAME", Officer.Name)
            .SetTextVariable("ORDERS", Instructions()).SetTextVariable("DATE", CampaignTime.Days(Due).ToString());
    }

    public sealed class CouncilErrandQuest : QuestBase
    {
        [SaveableField(1)] internal CouncilBrief Brief;
        internal CouncilErrandQuest(CouncilBrief brief) : base("bc_errand_" + Guid.NewGuid().ToString("N"),
            brief.Ruler, CampaignTime.Days(brief.Due), 0) { Brief = brief; }

        public override TextObject Title => Brief.Title;
        public override string SpecialQuestType => "BellumCouncilDuty";
        public override bool IsRemainingTimeHidden => false;
        protected override void SetDialogs() { }
        protected override void InitializeQuestOnGameLoad() => QuestDueTime = CampaignTime.Days(Brief.Due);
        // The council resolves the task before rolling the assignment. Spy cases await their actual mission.
        protected override void OnBeforeTimedOut(ref bool completeWithSuccess, ref bool doNotResolveTheQuest)
            => doNotResolveTheQuest = true;
        protected override void OnStartQuest()
        {
            AddLog(Brief.Letter(), true);
            for (int bit = 1; bit <= 4; bit <<= 1)
                if ((Brief.Pending & bit) != 0) AddTrackedObject(Brief.Stop(bit));
            if (Brief.Contact != null) AddTrackedObject(Brief.Contact);
        }

        internal void ReportStop(Settlement place, bool excused)
        {
            if (IsTracked(place)) RemoveTrackedObject(place);
            var entry = new TextObject(excused
                ? "{=BC_TaskWaived}The Crown no longer requires your presence at {PLACE}."
                : "{=BC_TaskVisited}Your business at {PLACE} is concluded.").SetTextVariable("PLACE", place.Name);
            if (Brief.Pending != 0)
                entry = new TextObject("{=BC_TaskOutstanding}{REPORT} Still to visit: {PLACES}.")
                    .SetTextVariable("REPORT", entry).SetTextVariable("PLACES", Brief.Places());
            else if (Brief.Contact != null)
                entry = new TextObject("{=BC_TaskSeekLord}{REPORT} Seek an audience with {LORD}.")
                    .SetTextVariable("REPORT", entry).SetTextVariable("LORD", Brief.Contact.Name);
            Record(entry);
        }

        internal void Record(TextObject text) => AddLog(text, true);

        internal void Report(bool success)
        {
            AddLog(new TextObject(success ? "{=BC_CouncilTaskDone}Your report has reached court. The Crown is pleased with your service."
                : "{=BC_CouncilTaskLost}The Crown has received word that you could not fulfil your charge."), true);
            if (success) CompleteQuestWithSuccess();
            else CompleteQuestWithFail();
        }
    }
}
