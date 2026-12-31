using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Localization;
using TaleWorlds.SaveSystem;

namespace BellumCivile.Behaviors
{
    // Stored by number in the journal. Append new requests only.
    internal enum CampFavor { Spar, Train, Meal, History, Tactics, Relief, Wager, Home, Faith, Repair, Bandits }

    internal sealed class FavorStory
    {
        internal readonly string Title, Task, Ending;
        internal readonly CampExchange Offer;

        private FavorStory(string title, string opening, string accept, string pleased, string defer, string refuse,
            string task, string ending)
        {
            Title = title;
            Task = task;
            Ending = ending;
            Offer = new CampExchange(opening, accept, pleased, defer, refuse,
                "{=BC_Fire_Stung}I see. I'll know better than to ask again.",
                "{=BC_Fire_Later}Fair enough, Captain. Another time, perhaps.");
        }

        internal static FavorStory For(CampFavor favor)
        {
            switch (favor)
            {
                case CampFavor.Spar: return new FavorStory(
                    "{=BC_Fire_Spar_Title}A Friendly Bout",
                    "{=BC_Fire_Spar_Invite}I know that little turn you give your wrist before you strike, Captain. At least, I think I do. Care to let me try my luck in the next arena? Just the two of us.",
                    "{=BC_Fire_Spar_Yes}Aye. We'll see how well you've been watching.",
                    "{=BC_Fire_Spar_Glad}Then it's settled. I'll try to leave you in a fit state to ride.",
                    "{=BC_Fire_Spar_Defer}Another time. I've too much on my mind to give you a good bout.",
                    "{=BC_Fire_Spar_No}I've better things to do than knock you about in the sand.",
                    "{=BC_Fire_Spar_Task}Join {NAME} in a town arena for a sparring match. We agreed to a friendly bout, with nothing riding on the outcome.",
                    "{=BC_Fire_Spar_End}We left the sand laughing. The bruises will keep a little longer.");
                case CampFavor.Train: return new FavorStory(
                    "{=BC_Fire_Train_Title}The Measure of a Captain",
                    "{=BC_Fire_Train_Invite}A youngster asked me where to look when the line begins to give. I told him to watch the old hands. Could we take a few of the green ones in hand ourselves?",
                    "{=BC_Fire_Train_Yes}Pick three. You and I will see them ready for the ranks.",
                    "{=BC_Fire_Train_Glad}Good. You teach them to keep their feet. I'll teach them to keep their teeth.",
                    "{=BC_Fire_Train_Defer}They'll have to make do with the old hands for now.",
                    "{=BC_Fire_Train_No}I'm their captain, not their nurse.",
                    "{=BC_Fire_Train_Task}With {NAME} in your party, promote three soldiers of tier 1 or 2. We mean to give the new hands a good start.",
                    "{=BC_Fire_Train_End}The youngsters stood a little taller when we called them out before the company.");
                case CampFavor.Meal: return new FavorStory(
                    "{=BC_Fire_Meal_Title}An Evening in Good Company",
                    "{=BC_Fire_Meal_Invite}How long has it been since you and I sat down to a meal we didn't have to balance on our knees? There's a table and a hot pie waiting for us somewhere, Captain.",
                    "{=BC_Fire_Meal_Yes}Find us a table at the next tavern. I'll pay for supper.",
                    "{=BC_Fire_Meal_Glad}I'll find us a corner away from the door. Just for once I'd like to eat in peace.",
                    "{=BC_Fire_Meal_Defer}I can't spare the evening just now.",
                    "{=BC_Fire_Meal_No}Have you nothing on your mind but your belly?",
                    "{=BC_Fire_Meal_Task}Share supper with {NAME} in a town tavern. You offered to pay the bill of 100 denars.",
                    "{=BC_Fire_Meal_End}By the time the innkeeper brought the bill we were finishing each other's stories.");
                case CampFavor.History: return new FavorStory(
                    "{=BC_Fire_History_Title}A Question of History",
                    "{=BC_Fire_History_Invite}I heard a fine tale at the last fire. A city saved, an oath broken, and two men nearly at blows over which mattered more. Might I have your judgment when you have a moment?",
                    "{=BC_Fire_History_Yes}Gladly. I'll come and hear the case.",
                    "{=BC_Fire_History_Glad}I'll give you both sides, Captain. A singer seldom does.",
                    "{=BC_Fire_History_Defer}I'll leave that to the storytellers tonight.",
                    "{=BC_Fire_History_No}Find some other fool to waste an evening on dead men.",
                    "{=BC_Fire_History_Task}Speak with {NAME} about the price of saving a city.",
                    "{=BC_Fire_History_End}We parted with much to think on.");
                case CampFavor.Tactics: return new FavorStory(
                    "{=BC_Fire_Tactics_Title}The Art of War",
                    "{=BC_Fire_Tactics_Invite}It's a queer thing to fight beside someone and never know what they saw of the battle. Will you talk me through a little matter of tactics when you're free?",
                    "{=BC_Fire_Tactics_Yes}Aye. Find a patch of dirt and some stones for the men.",
                    "{=BC_Fire_Tactics_Glad}Good. I'll take the smaller stones for the horsemen. Easier to move.",
                    "{=BC_Fire_Tactics_Defer}I have enough battles to think about just now.",
                    "{=BC_Fire_Tactics_No}You'll know all you need when I give the order.",
                    "{=BC_Fire_Tactics_Task}Talk to {NAME} about holding a line in battle.",
                    "{=BC_Fire_Tactics_End}We had to draw the lines three times before we could agree where the danger lay.");
                case CampFavor.Relief: return new FavorStory(
                    "{=BC_Fire_Relief_Title}A Physician's Duty",
                    "{=BC_Fire_Relief_Invite}A fever is a wretched thing to face on an empty stomach. I'd like to make the rounds at {PLACE} with a little grain for the poorest households. Will you help me?",
                    "{=BC_Fire_Relief_Yes}I'll see you have five sacks to give them.",
                    "{=BC_Fire_Relief_Glad}Thank you. We'll start with those too weak to come to the door.",
                    "{=BC_Fire_Relief_Defer}I daren't spare the grain just now.",
                    "{=BC_Fire_Relief_No}If you mean to feed strays, do it out of your own bowl.",
                    "{=BC_Fire_Relief_Task}Bring five sacks of grain to {PLACE} and help {NAME} tend the poorest families.",
                    "{=BC_Fire_Relief_End}We left the last of the grain with a family who had been living on broth.");
                case CampFavor.Wager: return new FavorStory(
                    "{=BC_Fire_Wager_Title}A Merchant's Wager",
                    "{=BC_Fire_Wager_Invite}The talk round the fire is that you couldn't turn a profit on a cart of salt in a snowbound town. I took your side. Care to save my good name?",
                    "{=BC_Fire_Wager_Yes}Watch what I make on my next few bargains.",
                    "{=BC_Fire_Wager_Glad}I'd best keep a tally. I mean to have an apology out of them.",
                    "{=BC_Fire_Wager_Defer}You may have to swallow your pride for now.",
                    "{=BC_Fire_Wager_No}Mind your own purse and keep my name out of your wagers.",
                    "{=BC_Fire_Wager_Task}Earn 300 denars in trade profits with {NAME} in your party. Only profits from trading goods count.",
                    "{=BC_Fire_Wager_End}The accounts are settled. I am told a few of the company owe my friend an apology.");
                case CampFavor.Home: return new FavorStory(
                    "{=BC_Fire_Home_Title}The Old Country",
                    "{=BC_Fire_Home_Invite}I miss the sound of my own folk arguing over the price of a hen. At {PLACE} even the children speak the way I do. Could we stop for a while if we pass that way?",
                    "{=BC_Fire_Home_Yes}We'll make time for a visit.",
                    "{=BC_Fire_Home_Glad}You may have to drag me away once I get talking.",
                    "{=BC_Fire_Home_Defer}I can't promise which way we'll ride.",
                    "{=BC_Fire_Home_No}If you miss it so much, perhaps you should have stayed there.",
                    "{=BC_Fire_Home_Task}Visit {PLACE} with {NAME} and spend some time among the locals.",
                    "{=BC_Fire_Home_End}I lost the thread of the conversation early on. It was enough to see how readily my companion joined in.");
                case CampFavor.Faith: return new FavorStory(
                    "{=BC_Fire_Faith_Title}A Quiet Pilgrimage",
                    "{=BC_Fire_Faith_Invite}There's a holy place at {PLACE} where folk of my faith go to remember the dead. I've a few names to speak there. Would you come with me?",
                    "{=BC_Fire_Faith_Yes}I'll walk beside you. You can tell me their names if you wish.",
                    "{=BC_Fire_Faith_Glad}I'd like that, Captain.",
                    "{=BC_Fire_Faith_Defer}I can't promise a pilgrimage just now.",
                    "{=BC_Fire_Faith_No}If the dead want your company they can come and fetch you.",
                    "{=BC_Fire_Faith_Task}Accompany {NAME} to the holy place at {PLACE}.",
                    "{=BC_Fire_Faith_End}I stood beside my companion as the names were spoken. We walked back in silence.");
                case CampFavor.Repair: return new FavorStory(
                    "{=BC_Fire_Repair_Title}An Honest Day's Work",
                    "{=BC_Fire_Repair_Invite}They make do with precious little at {PLACE}. A few loads of good timber and two pairs of hands would mend a fair few roofs. What do you say, Captain?",
                    "{=BC_Fire_Repair_Yes}I'll bring the timber if you'll show me which end of a hammer to hold.",
                    "{=BC_Fire_Repair_Glad}The end with the fewest dents, Captain. We'll need three loads.",
                    "{=BC_Fire_Repair_Defer}I doubt we'll have time to stop and mend roofs.",
                    "{=BC_Fire_Repair_No}If they want a carpenter they can hire one.",
                    "{=BC_Fire_Repair_Task}Bring three loads of hardwood to {PLACE} and help {NAME} mend the villagers' roofs.",
                    "{=BC_Fire_Repair_End}We left the roofs sound and the tools with their owners. My hands will remember the work tomorrow.");
                case CampFavor.Bandits: return new FavorStory(
                    "{=BC_Fire_Bandits_Title}A Test of Nerve",
                    "{=BC_Fire_Bandits_Invite}A fine thing, riding in company. Little enough chance of robbers troubling us. I was thinking we might go looking for them instead, for the sake of the next poor fellow on the road.",
                    "{=BC_Fire_Bandits_Yes}Keep an eye out for a band. We'll run them down together.",
                    "{=BC_Fire_Bandits_Glad}I'll be the first to sing out when I spot them.",
                    "{=BC_Fire_Bandits_Defer}I'd rather keep to our road for now.",
                    "{=BC_Fire_Bandits_No}Let the poor fellow hire his own guards.",
                    "{=BC_Fire_Bandits_Task}Defeat a bandit party in the field with {NAME} riding in your company.",
                    "{=BC_Fire_Bandits_End}There is one less band waiting in ambush for the next traveller.");
                default: throw new ArgumentOutOfRangeException(nameof(favor));
            }
        }
    }

    public sealed class CompanionRequestQuest : QuestBase
    {
        [SaveableField(1)] internal Hero Captain;
        [SaveableField(2)] private int _favor;
        [SaveableField(3)] internal Settlement Site;
        [SaveableField(4)] internal int Progress;
        [SaveableField(5)] internal bool VisitedArena;
        internal CampFavor Favor => (CampFavor)_favor;
        internal int Goal => Favor == CampFavor.Train ? 3 : 300;
        internal CompanionRequestQuest(Hero hero, CampFavor favor, Settlement site)
            : base("bc_camp_" + Guid.NewGuid().ToString("N"), hero, CampaignTime.DaysFromNow(30), 0)
        {
            Captain = Hero.MainHero;
            _favor = (int)favor;
            Site = site;
        }

        public override TextObject Title => new TextObject(FavorStory.For(Favor).Title);
        public override string SpecialQuestType => "BellumCompanionRequest";
        public override bool IsRemainingTimeHidden => false;
        protected override void InitializeQuestOnGameLoad() { }
        protected override void SetDialogs() { }
        protected override void OnBeforeTimedOut(ref bool completeWithSuccess, ref bool doNotResolveTheQuest)
            => doNotResolveTheQuest = true;

        protected override void OnStartQuest()
        {
            var text = new TextObject(FavorStory.For(Favor).Task).SetTextVariable("NAME", QuestGiver.Name);
            if (Site != null)
            {
                text.SetTextVariable("PLACE", Site.Name);
                AddTrackedObject(Site);
            }
            AddLog(text, true);
        }

        internal void Advance(int amount)
        {
            Progress += Math.Min(Goal - Progress, amount);
            if (Progress < Goal)
                AddLog(new TextObject(Favor == CampFavor.Train
                    ? "{=BC_Fire_NewHands}Soldiers promoted: {COUNT}/3."
                    : "{=BC_Fire_Accounts}Profit so far: {COUNT}/300 denars.").SetTextVariable("COUNT", Progress), true);
        }

        internal void Finish(string ending)
        {
            AddLog(new TextObject(ending ?? FavorStory.For(Favor).Ending), true);
            CompleteQuestWithSuccess();
        }
    }
}
