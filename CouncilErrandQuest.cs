using System;
using BellumCivile.Behaviors;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Localization;
using TaleWorlds.SaveSystem;

namespace BellumCivile
{
    // The offer is saved separately: declining an invitation must never start a native quest.
    public sealed partial class CouncilBrief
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
        [SaveableField(24)] internal int Missteps;
        [SaveableField(25)] internal float FirstReview;
        [SaveableField(26)] internal float SecondReview;
        [SaveableField(27)] internal int Progress;
        [SaveableField(28)] internal int PatrolHours;
        [SaveableField(29)] internal FactionObject Conspiracy;

        internal const string Highway = "marshal_organize_patrols";
        internal const string Muster = "marshal_train_militia";
        internal const string Logistics = "marshal_oversee_logistics";
        internal const int Bands = 2, Trainees = 8, PackAnimals = 3, PatrolRange = 40, WatchHours = 24;
        internal bool HasProof => Completed != 0 && Missteps == 0;
        internal float ReviewDay(Settlement site) => site == Second ? SecondReview : FirstReview;
        internal void Defer(Settlement site, float day)
        {
            if (site == Second) SecondReview = day + 1;
            else FirstReview = day + 1;
        }

        internal TextObject ReviewNotice(Settlement site) => new TextObject("{=BC_TaskReviewDate}Return to {PLACE} on {DATE} after {HOUR}:00 to settle the matter.")
            .SetTextVariable("PLACE", site.Name)
            .SetTextVariable("DATE", CampaignTime.Days(ReviewDay(site)).ToString())
            .SetTextVariable("HOUR", CampaignTime.Days(ReviewDay(site)).GetHourOfDay);
        internal bool Finished => Pending == 0 && Contact == null
            && (Duty != Highway || Progress >= Bands) && (Duty != Muster || Progress >= Trainees);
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
                    case Highway: return new TextObject("{=BC_TaskHighway}The King's Highway");
                    case Muster: return new TextObject("{=BC_TaskMuster}The Muster");
                    case Logistics: return new TextObject("{=BC_TaskBaggage}An Army Marches on Its Stomach");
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
                case Highway:
                    orders = new TextObject("{=BC_TaskHighwayOrder}A carter came to my hall on foot yesterday. He had lost his team, his load and even his boots on the road to {PLACE}. Hear what the watch knows, then break up two bands of robbers nearby or put their hideout to the torch.");
                    break;
                case Muster:
                    orders = new TextObject("{=BC_TaskMusterOrder}The captains at {PLACE} send me fine long lists of names. I would sooner know how many of those men can hold a gate. Inspect the levies and train eight of your own green soldiers to set them an example.");
                    break;
                case Logistics:
                    orders = new TextObject("{=BC_TaskBaggageOrder}There is flour enough in my stores, yet my men went hungry on the last march. Find out what became of the baggage train at {PLACE}. Take three pack animals to each depot to make good the losses.");
                    break;
                case "seneschal_audit_vassals":
                    orders = new TextObject("{=BC_TaskBooksOrder}The reeves at {PLACE} swear they sent every penny of my tribute. My treasurer swears just as stoutly that they did not. Have the chests opened and the books brought out. I would know which man to believe.");
                    break;
                case "seneschal_subsidize_infrastructure":
                    orders = new TextObject("{=BC_TaskWorksOrder}The masons blame the carpenters, the carpenters blame the masons, and I pay both to stand idle. Take {COUNT} loads of hardwood to each of the works at {PLACE} and see for yourself what holds them up.");
                    break;
                case "seneschal_stockpile_provisions":
                    orders = new TextObject("{=BC_TaskGrainOrder}The bakers at {PLACE} have begun cutting the loaves smaller, hoping the men will not notice. They will. Take {COUNT} sacks of grain to each garrison and see them put under the keeper's seal.");
                    break;
                case "seneschal_restore_order":
                    orders = new TextObject("{=BC_TaskPeaceOrder}I have a bundle of complaints from {PLACE}, all against the very men I pay to keep the peace. Hold court in my stead. Let the people speak before you hear the officers.");
                    break;
                case "chancellor_appease_nobles":
                    orders = new TextObject("{=BC_TaskAppealOrder}{LORD} has scarcely spoken a civil word to me of late. I am told three petitions went unanswered. I have seen none of them. Make inquiries at {PLACE}, then speak to {LORD} in my name.");
                    break;
                case "chancellor_improve_foreign_relations":
                    orders = new TextObject("{=BC_TaskEmbassyOrder}Merchants who cross our bridge complain of paying twice for the privilege. Hear their account at {PLACE}, then seek out {LORD}. I would hate to lose a neighbour's friendship over a handful of coppers.");
                    break;
                case "chancellor_fabricate_grievances":
                    orders = new TextObject("{=BC_TaskCharterOrder}Our neighbours have begun collecting rents on land my forebears called their own. Search the records at {PLACE}. Bring me a claim I can defend before witnesses, even if it falls short of all we hoped for.");
                    break;
                case DefensivePactThreatRules.ChancellorAssignmentId:
                    orders = new TextObject("{=BC_TaskWordOrder}Word has reached {LORD} that I have three armies at the ford. I should be glad to know where I found the men! Speak to the watch at {PLACE}, then give {LORD} my word that I have no designs on those lands.");
                    break;
                case "spymaster_uncover_dissent":
                    orders = new TextObject("{=BC_TaskWhispersOrder}Some of my lords have taken to sending letters by night. Their riders change horses at {PLACE} and pay in fresh silver. Find out whose purse it comes from. I want the name of their master, not a stable full of prisoners.");
                    break;
                case "spymaster_sow_rumors":
                    orders = new TextObject("{=BC_TaskRumoursOrder}I should like our neighbours to hear that their paymaster keeps a second purse. Whether he does or not, it will give his captains something to talk about. See our friends at {PLACE}. Keep my name out of it.");
                    break;
                case "spymaster_counter_espionage":
                    orders = new TextObject("{=BC_TaskSealOrder}Yesterday a man rode through my gates with a letter I never wrote. Inspect the watch at {PLACE}. I would know whether a scrap of wax is all a stranger needs to learn my secrets.");
                    break;
                case Chaplaincy.Spread:
                    orders = new TextObject("{=BC_TaskPreachOrder}Our preachers have asked for soldiers to clear a place for them at {PLACE}. I would rather send you. Speak to the elders and find a way for the people to hear them willingly.");
                    break;
                case Chaplaincy.Devotion:
                    var divinity = PoliticalContextBehavior.Divinity(Ruler);
                    if (divinity != null)
                        orders = new TextObject(Contact == null
                            ? "{=BC_TaskSacredVows}Many a noble made promises to {DIVINITY} when the enemy drew near. Now that the danger has passed, few remember them. Visit {PLACE} and see those vows honored."
                            : "{=BC_TaskSacredVow}Before the battle, {LORD} swore before {DIVINITY} that the families of the fallen would never lack bread. Hear the widows at {PLACE}, then remind {LORD} of that vow.")
                            .SetTextVariable("DIVINITY", divinity);
                    else orders = new TextObject(Contact == null
                        ? "{=BC_TaskVowsOrder}Many a noble swore a solemn vow before battle. Now the fighting is over, few remember what they promised. Visit {PLACE} and see those vows honoured."
                        : "{=BC_TaskVowOrder}On the eve of battle, {LORD} promised bread to the families of those who fell. Their children still go hungry. Hear the widows at {PLACE}, then remind {LORD} of that vow.");
                    break;
                case Chaplaincy.Concord:
                    orders = new TextObject("{=BC_TaskTruceOrder}The elders at {PLACE} have written to me, each asking that I silence the other. They have lived side by side for generations. Hear both sides and find a peace they can live with.");
                    break;
                default:
                    orders = new TextObject("{=BC_TaskSpyOrder}An informant in {PLACE} tells me that {PLOT}. The man we seek {SIGN}. Three travellers have drawn the watch's suspicion. Seek them out in the streets, question them and arrest the man who fits that account. My seal is your warrant.")
                        .SetTextVariable("PLOT", PlotClue()).SetTextVariable("SIGN", Sign(Clue));
                    break;
            }
            orders.SetTextVariable("PLACE", Places()).SetTextVariable("LORD", Contact?.Name ?? TextObject.GetEmpty())
                .SetTextVariable("COUNT", Quantity);
            return orders;
        }

        internal const int TaskControversy = 5;
        internal static int TaskRelation(bool success) => success ? 2 : -2;
        internal bool CreditsAssignment(PrivyCouncilOfficeRecord seat) => !Investigation
            || (Duty == "spymaster_counter_espionage" && seat.Preparing && seat.Serial == Serial);

        private TextObject Service()
        {
            switch (Duty)
            {
                case Highway:
                    return new TextObject("{=BC_TaskHighwayService}{RULER} has put the roads in your care as {OFFICE}. Once the carriers dare to travel again, your patrols will know where they are needed most.");
                case Muster:
                    return new TextObject("{=BC_TaskMusterService}As {OFFICE}, you answer to {RULER} for the levies. A few steady hands in the front rank can keep a whole line from breaking.");
                case Logistics:
                    return new TextObject("{=BC_TaskBaggageService}As {OFFICE}, you have promised {RULER} that the baggage will keep pace with the army on its next march.");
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
            var ending = Ending(success);
            return success ? AtCourt(new TextObject("{=BC_CouncilTaskCommended}{ENDING} {RULER} commends your service as {OFFICE}.")
                .SetTextVariable("ENDING", ending)) : ending;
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
            if (!Brief.Investigation) AddLog(Brief.Objective(), true);
            var council = Campaign.Current.GetCampaignBehavior<PrivyCouncilBehavior>();
            AddLog(Brief.Reward(council?.GetOfficeRecord(Brief.Realm, Brief.Office)), true);
            for (int bit = 1; bit <= 4; bit <<= 1)
                if ((Brief.Pending & bit) != 0) AddTrackedObject(Brief.Stop(bit));
            if (Brief.Contact != null) AddTrackedObject(Brief.Contact);
        }

        internal void ReportStop(Settlement place, bool excused)
        {
            if ((excused || Brief.Duty != CouncilBrief.Highway) && IsTracked(place)) RemoveTrackedObject(place);
            var entry = excused
                ? new TextObject("{=BC_TaskWaived}The Crown no longer requires your presence at {PLACE}.")
                : Brief.Finding(place == Brief.Second);
            entry.SetTextVariable("PLACE", place.Name);
            Record(Brief.Finished || excused && Brief.Pending == 0 && Brief.Completed == 0 && Brief.Contact == null
                ? entry : new TextObject("{=BC_TaskNextStep}{REPORT}\n{NEXT}")
                    .SetTextVariable("REPORT", entry).SetTextVariable("NEXT", Brief.Objective()));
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
