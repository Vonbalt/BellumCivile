using System;
using BellumCivile.Behaviors;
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
                    orders = new TextObject("{=BC_TaskSpyOrder}An informant in {PLACE} tells me that {PLOT}. The man we seek {SIGN}. Three travellers have drawn the watch's suspicion. Seek them out in the streets, question them and arrest the man who fits that account. My seal is your warrant.")
                        .SetTextVariable("PLOT", PlotClue()).SetTextVariable("SIGN", Sign(Clue));
                    break;
            }
            orders.SetTextVariable("PLACE", Places()).SetTextVariable("LORD", Contact?.Name ?? TextObject.GetEmpty())
                .SetTextVariable("COUNT", Quantity);
            return Contact != null && Pending != 0
                ? new TextObject("{=BC_TaskBriefing}First, hear the witnesses at {PLACE}. I would have you know the truth of the matter before you speak in my name.\n{ORDERS}")
                    .SetTextVariable("PLACE", Places()).SetTextVariable("ORDERS", orders) : orders;
        }

        internal const int TaskControversy = 5;
        internal static int TaskRelation(bool success) => success ? 2 : -2;
        internal bool CreditsAssignment(PrivyCouncilOfficeRecord seat) => !Investigation
            || (Duty == "spymaster_counter_espionage" && seat.Preparing && seat.Serial == Serial);

        private TextObject Service()
        {
            switch (Duty)
            {
                case "seneschal_audit_vassals":
                    return new TextObject("{=BC_TaskBooksService}As {OFFICE}, you answer to {RULER} for every coin owed to the Crown. A careful reckoning here may tell you which other accounts bear a closer look.");
                case "seneschal_subsidize_infrastructure":
                    return new TextObject("{=BC_TaskWorksService}{RULER} has left the royal works in your hands as {OFFICE}. Once the timber arrives, the builders will have little excuse for further delay.");
                case "seneschal_stockpile_provisions":
                    return new TextObject("{=BC_TaskGrainService}{RULER} has charged you, as {OFFICE}, with keeping the garrisons supplied. A few carts of grain sent where they are most needed may see a whole garrison through a siege.");
                case "seneschal_restore_order":
                    return new TextObject("{=BC_TaskPeaceService}{RULER} has sent you as {OFFICE} to hear the people's grievances. A fair hearing now may spare the Crown the trouble of sending soldiers later.");
                case "chancellor_appease_nobles":
                    return new TextObject("{=BC_TaskAppealService}As {OFFICE}, you speak for {RULER} in this quarrel. If you can bring one discontented lord back to court, others may be willing to follow.");
                case "chancellor_improve_foreign_relations":
                    return new TextObject("{=BC_TaskEmbassyService}{RULER} has entrusted you, as {OFFICE}, with winning the goodwill of a neighbouring court. Settling a dispute over tolls would give both sides good reason to meet again.");
                case "chancellor_fabricate_grievances":
                    return new TextObject("{=BC_TaskCharterService}As {OFFICE}, you must see that the claims of {RULER} stand up to scrutiny. A single charter that rings true is worth a chest full of doubtful ones.");
                case DefensivePactThreatRules.ChancellorAssignmentId:
                    return new TextObject("{=BC_TaskWordService}As {OFFICE}, you carry the word of {RULER} abroad. If you can put the rumours of invasion to rest, neighbouring rulers may think twice before taking up arms against us.");
                case "spymaster_uncover_dissent":
                    return new TextObject("{=BC_TaskWhispersService}{RULER} relies on you as {OFFICE} to learn what passes behind closed doors. Find out who pays these riders and you may uncover the names of the conspirators.");
                case "spymaster_sow_rumors":
                    return new TextObject("{=BC_TaskRumoursService}As {OFFICE}, you have been asked by {RULER} to spread a tale abroad. A whisper that passes for idle gossip can reach places no royal envoy ever will.");
                case "spymaster_counter_espionage":
                    return new TextObject("{=BC_TaskSealsService}{RULER} has charged you, as {OFFICE}, with keeping foreign agents out of the realm. By inspecting the watch yourself, you can learn just how far a false seal will take a spy.");
                case Chaplaincy.Spread:
                    return new TextObject("{=BC_TaskPreachService}As {OFFICE}, you have been asked by {RULER} to carry the faith to new congregations. A welcome from the elders will do more for your preachers than an armed escort.");
                case Chaplaincy.Devotion:
                    return new TextObject("{=BC_TaskVowsService}{RULER} looks to you as {OFFICE} to remind the nobility of their vows. When one house honours its word, others will find it harder to forget their own.");
                case Chaplaincy.Concord:
                    return new TextObject("{=BC_TaskTruceService}As {OFFICE}, you have the trust of {RULER} in matters of faith. A quarrel settled fairly here may show other congregations how to live in peace.");
                default: return TextObject.GetEmpty();
            }
        }

        private TextObject AtCourt(TextObject text) => text.SetTextVariable("RULER", Ruler.Name)
            .SetTextVariable("OFFICE", PrivyCouncilBehavior.GetOfficeName(Office, Realm));

        private TextObject WithRelation(TextObject entry, bool success) => Ruler == Officer ? entry :
            new TextObject("{=BC_CouncilTaskRelation}{ENTRY}\nRelations with {RULER}: {RELATION}")
                .SetTextVariable("ENTRY", entry).SetTextVariable("RULER", Ruler.Name)
                .SetTextVariable("RELATION", TaskRelation(success).ToString("+0;-0;0"));

        internal TextObject Reward(PrivyCouncilOfficeRecord seat) => WithRelation(DescribeReward(seat), true);

        private TextObject DescribeReward(PrivyCouncilOfficeRecord seat)
        {
            var duty = PrivyCouncilAssignmentRegistry.GetAssignment(Duty)?.Name;
            if (Investigation)
            {
                var reward = AtCourt(new TextObject("{=BC_CouncilSpyReward}As {OFFICE}, you bear the seal of {RULER}. Bring the foreign agent to justice and the plot will be exposed.\nControversy: -{CHANGE}."))
                    .SetTextVariable("CHANGE", TaskControversy);
                // The plot has its own deadline and may outlast this commission.
                if (seat == null || duty == null || !CreditsAssignment(seat)) return reward;
                return new TextObject("{=BC_CouncilSpyCredit}{REWARD}\nIf {DUTY} is still in preparation when the plot comes to light, your work will also count towards that assignment.")
                    .SetTextVariable("REWARD", reward).SetTextVariable("DUTY", duty);
            }

            var service = AtCourt(Service());
            if (seat == null || duty == null) return service;
            int before = (int)Math.Round(seat.FullChance * 100);
            int after = (int)Math.Round(seat.FullChanceWithEffort(1) * 100);
            return new TextObject(before == after
                ? "{=BC_CouncilTaskCertain}{SERVICE}\n{DUTY}: Complete this task to secure full success. Controversy: -{CHANGE}."
                : "{=BC_CouncilTaskReward}{SERVICE}\n{DUTY}: Complete this task to raise the chance of full success from {BEFORE}% to {AFTER}% and rule out a setback. Controversy: -{CHANGE}.")
                .SetTextVariable("SERVICE", service).SetTextVariable("DUTY", duty)
                .SetTextVariable("BEFORE", before).SetTextVariable("AFTER", after)
                .SetTextVariable("CHANGE", TaskControversy);
        }

        internal TextObject Outcome(bool success) => WithRelation(DescribeOutcome(success), success);

        private TextObject DescribeOutcome(bool success)
        {
            if (Investigation)
                return AtCourt(new TextObject(success
                    ? "{=BC_CouncilSpyDone}The evidence you gathered has laid the plot bare. {RULER} commends your vigilance as {OFFICE}."
                    : Verdict == 0 ? "{=BC_CouncilSpyLost}The warrant has expired. You have failed to bring the foreign agent to justice."
                    : "{=BC_CouncilSpyFailed}Word of the affair has reached {RULER}. You must answer for the failure of your investigation."));
            return AtCourt(new TextObject(success
                ? "{=BC_CouncilTaskDone}Your report has reached court. {RULER} is pleased with your service as {OFFICE}. Your efforts now stand a better chance of success."
                : "{=BC_CouncilTaskLost}The Crown has received word that you could not fulfil your charge."));
        }

        private TextObject PlotClue()
        {
            switch (PlotType)
            {
                case 0: return new TextObject("{=BC_PlotRobbers}foreign silver is finding its way to the highwaymen");
                case 1: return new TextObject("{=BC_PlotRevolt}an agent is stirring up the townsfolk against my rule");
                case 2: return new TextObject("{=BC_PlotCourt}someone is paying handsomely for scandal at my court");
                case 3: return new TextObject("{=BC_PlotNames}a stranger is spreading lies about my vassals");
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
            var council = Campaign.Current.GetCampaignBehavior<PrivyCouncilBehavior>();
            AddLog(Brief.Reward(council?.GetOfficeRecord(Brief.Realm, Brief.Office)), true);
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
            AddLog(Brief.Outcome(success), true);
            if (success) CompleteQuestWithSuccess();
            else CompleteQuestWithFail();
        }
    }
}
