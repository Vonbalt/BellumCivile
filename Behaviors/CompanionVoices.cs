using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    public sealed partial class CompanionLoyaltyBehavior
    {
        private static TextObject Line(CompanionService s, string line) => new TextObject(line)
            .SetTextVariable("NAME", s.Member.Name).SetTextVariable("CAPTAIN", Hero.MainHero.Name)
            .SetTextVariable("RIVAL", s.Rival?.Name ?? TextObject.GetEmpty())
            .SetTextVariable("FRIEND", s.Friend?.Name ?? TextObject.GetEmpty());

        private static TextObject Promise(CompanionService s, CampIssue issue)
        {
            switch (issue)
            {
                case CampIssue.Raid: return Line(s, "{=BC_CL_WordRaid}The villagers have suffered enough. We'll leave them in peace for now. You have my word.");
                case CampIssue.Sack: return Line(s, "{=BC_CL_WordSack}I'll give the order myself. When a town or castle yields to us, there'll be no looting or burning.");
                case CampIssue.Devastation: return Line(s, "{=BC_CL_WordFire}No town or castle we take shall be put to the torch. You have my word.");
                case CampIssue.Execution: return Line(s, "{=BC_CL_WordAxe}I'll stay the axe for now. No prisoner shall die by my order.");
                case CampIssue.Hunger: return Line(s, "{=BC_CL_WordBread}I'll see to the provisions myself. You'll soon have a full belly again.");
                case CampIssue.Pay: return Line(s, "{=BC_CL_WordPay}The men have earned their silver. I'll see they're paid, and soon.");
                case CampIssue.Abandon: return Line(s, "{=BC_CL_WordRear}We march together, and if we must fall back, we fall back together. No more leaving men behind.");
                case CampIssue.Gamble: return Line(s, "{=BC_CL_WordOdds}You're right. I won't lead the company against twice our number again.");
                case CampIssue.Quarrel: return Line(s, "{=BC_CL_WordApart}I'll find other duties for one of you. You and {RIVAL} needn't serve side by side.");
                default: return Line(s, "{=BC_CL_WordMorale}Give me a little time. I'll put some heart back into this company.");
            }
        }

        private static TextObject PromiseHint(CompanionService s)
        {
            int days = Patience(s.Subject);
            return Line(s, s.Subject == CampIssue.Spirits
                ? "{=BC_CL_PledgeMorale}Raise party morale to {MORALE} within {DAYS} days."
                : days == RestraintDays ? "{=BC_CL_PledgeKeep}{NAME} will hold you to your word for {DAYS} days."
                : "{=BC_CL_PledgeDue}{NAME} expects you to keep this promise within {DAYS} days.")
                .SetTextVariable("DAYS", days).SetTextVariable("MORALE", PromisedMorale);
        }

        private string Objection(CompanionService s)
        {
            var h = s.Member;
            var traits = PoliticalContextBehavior.For(h);
            bool frank = Trait(h, DefaultTraits.PersonaCurt) > 0 || Trait(h, DefaultTraits.Valor) > 0 || traits.Resolve > 0;
            bool wry = Trait(h, DefaultTraits.PersonaIronic) > 0;
            bool prudent = Trait(h, DefaultTraits.Calculating) > 0;
            string origin = h.Template?.StringId;
            switch (s.Subject)
            {
                case CampIssue.Raid:
                    if (origin == "spc_wanderer_sturgia_0") return "{=BC_CL_RaidHome}I left home to get away from men who settled their quarrels by burning a neighbor's roof. Today I rode with them.";
                    if (origin == "spc_wanderer_aserai_7") return "{=BC_CL_RaidGrazing}I took up a sword to keep my family's grazing lands. Tell me, Captain, what were those villagers to do when they saw us coming?";
                    if (traits.Severity < 0) return "{=BC_CL_RaidGentle}An old fellow took me by the sleeve and asked where he was to go now. I hadn't the heart to tell him we'd be riding that way too.";
                    return wry ? "{=BC_CL_RaidWry}A glorious victory, Captain. I hear the last sack of barley put up quite a fight."
                        : frank ? "{=BC_CL_RaidBold}The next time you want a village stripped bare, leave me out of it. I've no quarrel with folk who work the land."
                        : prudent ? "{=BC_CL_RaidPrudent}A farmer with grain to sell will tell you which way the enemy rode. A farmer whose barn you burned will tell the enemy which way we went."
                        : "{=BC_CL_Raid}Captain, the last thing they brought out was a sack of seed grain. What do you suppose those folk will sow in the spring?";
                case CampIssue.Sack:
                    return prudent ? "{=BC_CL_SackWise}One day we may have to hold those walls. I'd sooner the folk inside remembered us for something better than emptying their houses."
                        : "{=BC_CL_Sack}I saw a woman buy her own wedding cup back from one of our lads. Is that what we promised the men when we sent them over the wall?";
                case CampIssue.Devastation:
                    if (origin == "spc_wanderer_aserai_10" || origin == "spc_wanderer_khuzait_0") return "{=BC_CL_FireBuilder}I know how many hands it takes to raise a roof, Captain. It takes just one to light a torch. Was it for this you wanted an engineer?";
                    return frank ? "{=BC_CL_FireBold}We had the gates. We had their arms. Tell me what victory there was in burning their homes as well."
                        : "{=BC_CL_Fire}I thought the worst was over when the fighting stopped. Then came the order to fire the houses. I can still hear them calling to one another in the smoke.";
                case CampIssue.Mercy:
                    return traits.Plunder > 0 ? "{=BC_CL_MercyRaid}First up the ladder and last to be paid. A fine bargain you've struck for us, Captain. Next time let the garrison buy your mercy."
                        : "{=BC_CL_Mercy}What do I tell the men who took those walls? That the folk who dropped stones on their heads have more need of the spoils than they do?";
                case CampIssue.Execution:
                    if (origin == "spc_wanderer_khuzait_2") return "{=BC_CL_AxeKin}I gave up my place among my kin rather than kill a man at their bidding. Don't think I'll swallow it any more easily for a captain's pay.";
                    if (origin == "spc_wanderer_vlandia_12") return "{=BC_CL_AxeBrothers}I'd hoped I'd seen the last of men led out to die with their hands tied. It seems I chose the wrong company.";
                    if (traits.Severity < 0) return "{=BC_CL_AxeGentle}I kept thinking you'd raise a hand at the last moment, Captain. I watched you, right up until I heard the stroke.";
                    return Trait(h, DefaultTraits.Honor) > 0 ? "{=BC_CL_AxeHonor}When I call on a foe to yield, I stake my good name on it. What is my word worth now that you've put a prisoner to death?"
                        : "{=BC_CL_Axe}I can bear the sight of blood well enough in battle. It's the time between the sentence and the stroke I can't abide.";
                case CampIssue.Release:
                    return traits.Retribution > 0 ? "{=BC_CL_ReleaseGrudge}I wish you'd asked the wounded what to do with that captive before you gave leave to go. I'd have liked to hear their answer."
                        : "{=BC_CL_Release}Did I miss the counting out of the ransom, Captain? Or have we taken to catching lords for the pleasure of turning them loose?";
                case CampIssue.Abandon:
                    if (origin == "spc_wanderer_vlandia_2") return "{=BC_CL_Ford}I held a ford once so the others could get away. I'd have liked to think my captain at least looked back.";
                    return frank ? "{=BC_CL_RearBold}Next time you need someone to die buying you a little time, put my name down. I'd rather be with the rearguard than ride away like that again."
                        : "{=BC_CL_Rear}They stood where you told them to stand, Captain. Did they know when you gave the order that we weren't coming back for them?";
                case CampIssue.Gamble:
                    if (traits.WarLean < 0) return "{=BC_CL_OddsPeace}We could have let them pass. I wish I could get that thought out of my head each time I look at the empty places round the fire.";
                    return "{=BC_CL_Odds}Two of theirs for every one of ours, and we gave them battle of our own choosing. I can count, Captain. So can the men who came back.";
                case CampIssue.FieldAttack:
                    return "{=BC_CL_AttackPeace}A fine victory, the men are saying. I spent the evening carrying water to the wounded on both sides. Tell me, Captain, did we have to give battle?";
                case CampIssue.SiegeWorks:
                    return "{=BC_CL_WorksLazy}When I took your silver I thought I'd be carrying a sword. Had I known how much timber went into one of those contraptions, I'd have asked for a carpenter's wages besides.";
                case CampIssue.ForeignTown:
                    return "{=BC_CL_TravelHome}I heard someone in the market speaking as they do back home. Followed the sound halfway down the street before I caught myself. When do you reckon we'll turn back, Captain?";
                case CampIssue.Pay:
                    if (origin == "spc_wanderer_sturgia_2") return "{=BC_CL_PayShip}I've been putting by a little silver for my folks. A hard thing to do when the pay chest holds nothing but promises.";
                    return wry ? "{=BC_CL_PayWry}I counted my wages twice this morning, Captain. It took no longer the second time."
                        : Trait(h, DefaultTraits.Generosity) > 0 ? "{=BC_CL_PayKind}I've been lending a few coins here and there to the younger lads. My purse is near empty now. When will they have their pay?"
                        : "{=BC_CL_Pay}I kept my end of the bargain. Where's the silver you promised for it?";
                case CampIssue.Hunger:
                    if (origin == "spc_wanderer_aserai_0" || origin == "spc_wanderer_battania_0") return "{=BC_CL_HungryHealer}You ask me to get the wounded back on their feet. Shall I tell you what physic they need most? A loaf of bread.";
                    return frank ? "{=BC_CL_HungerBold}Try standing the last watch on an empty belly. Then tell me how much farther we can march without provisions."
                        : "{=BC_CL_Hunger}Captain, I went round the fires last night. Plenty of pots on the boil, but precious little in them but water.";
                case CampIssue.Favor:
                    return "{=BC_CL_Favor}A lordship for one of us, eh? Remind me, Captain, was it long service that earned it, or knowing which ear to whisper in?";
                case CampIssue.Quarrel:
                    var r = s.Rival;
                    var rival = Find(r);
                    if (rival != null && SharedExperience(s, rival, Now) < 0)
                    {
                        if (s.LastAct == CampIssue.FieldAttack) return s.Approved
                            ? "{=BC_CL_RowAttackBold}I drank to our victory. {RIVAL} said I might as well drink to the next funeral. Tell me, Captain, how much of that am I expected to take?"
                            : "{=BC_CL_RowAttackPeace}I was washing the blood out of my shirt when {RIVAL} asked if I was hungry for another fight. I said one of us ought to have had enough by now.";
                        if (s.LastAct == CampIssue.SiegeWorks) return s.Approved
                            ? "{=BC_CL_RowWorksBusy}I marked a beam with charcoal to see how far {RIVAL} would carry it before slipping away. It didn't move a finger's breadth all afternoon."
                            : "{=BC_CL_RowWorksTired}I put down my end of a beam to catch my breath. {RIVAL} called out for a cushion and a cup of wine for me. The whole work gang heard it.";
                        if (s.LastAct == CampIssue.ForeignTown) return s.Approved
                            ? "{=BC_CL_RowRoadFar}Every time I ask a merchant where the road leads, {RIVAL} wants to know why I can't go there alone. I'm beginning to wonder myself."
                            : "{=BC_CL_RowRoadHome}I made the mistake of saying I missed home. Now every time we pass a cart going the other way, {RIVAL} hails it and asks the fare for one.";
                        if (s.LastAct == CampIssue.Raid && !s.Approved) return "{=BC_CL_RowRaid}I knew what I thought of that raid. Then {RIVAL} came round the fire boasting of the spoils. I won't sit at the same fire again.";
                        if (s.LastAct == CampIssue.Execution && !s.Approved) return "{=BC_CL_RowAxe}I said the prisoner deserved a hearing. {RIVAL} offered to fetch a block for me as well. Was I meant to laugh?";
                        if (s.LastAct == CampIssue.Mercy && s.Approved) return "{=BC_CL_RowMercy}I said you did right to spare the place. Now {RIVAL} wants me to pay for the plunder you denied us. A jest the first time, perhaps. Not the third.";
                    }
                    if (Trait(h, DefaultTraits.Mercy) > 0 && Trait(r, DefaultTraits.Mercy) < 0)
                        return "{=BC_CL_RivalMercy}{RIVAL} had half the camp laughing last night with a tale about tormenting a prisoner. I walked away. Next time I may do worse.";
                    if (Trait(h, DefaultTraits.Mercy) < 0 && Trait(r, DefaultTraits.Mercy) > 0)
                        return "{=BC_CL_RivalHard}If {RIVAL} wants to weep over every broken head, so be it. But I'd be obliged if the sermons could wait until I've finished my supper.";
                    if (Trait(h, DefaultTraits.Honor) > 0 && Trait(r, DefaultTraits.Honor) < 0)
                        return "{=BC_CL_RivalHonest}{RIVAL} says an oath sworn to a fool doesn't bind an honest soul. I'd sooner have someone else watching my back.";
                    if (Trait(h, DefaultTraits.Generosity) > 0 && Trait(r, DefaultTraits.Generosity) < 0)
                        return "{=BC_CL_RivalSilver}A man asks for an advance to send home and {RIVAL} offers him a loan at interest. In our own company, Captain!";
                    if (traits.Observance > 0 && PoliticalContextBehavior.Relationship(h, r) == FaithAffinity.Hostile)
                        return "{=BC_CL_RivalFaith}I can hear {RIVAL} snickering every time I kneel to pray. There's room enough in this camp for us to keep apart, surely?";
                    return frank ? "{=BC_CL_RivalBold}{RIVAL} called me a fool in front of the recruits. I said we'd settle it after watch. You've until then to tell me otherwise."
                        : "{=BC_CL_Rival}Captain, put me on any watch you like, but not with {RIVAL}. We disagree even on which of us ought to wake the other.";
                default: return "{=BC_CL_Spirits}There's little singing on the march these days, Captain. Plenty of talk, mind you, but it stops the moment you come near.";
            }
        }

        private static string Praise(CompanionService s)
        {
            bool bold = Trait(s.Member, DefaultTraits.Valor) > 0;
            var traits = PoliticalContextBehavior.For(s.Member);
            switch (s.Subject)
            {
                case CampIssue.Raid: return "{=BC_CL_RaidYes}Let the enemy come looking for their supper in that village. We've already eaten it.";
                case CampIssue.Sack: return "{=BC_CL_SackYes}The men will remember that you let them have their share. You'll have no want of volunteers for the next assault.";
                case CampIssue.Devastation: return "{=BC_CL_FireYes}They'll see that smoke from the next stronghold. I wager they'll have the gates open before we get there.";
                case CampIssue.Mercy: return "{=BC_CL_MercyYes}A child came out to fetch water while we were marching in. Walked right past us, bold as brass. I was glad of the order you gave.";
                case CampIssue.Execution: return "{=BC_CL_AxeYes}No ransom, no fine speeches, no coming back next spring at the head of an army. A hard sentence, Captain, but a lasting one.";
                case CampIssue.Release: return traits.Severity < 0
                    ? "{=BC_CL_ReleaseGentle}Somewhere a household is setting a place at supper they feared would stand empty. I'm glad you let that prisoner go."
                    : "{=BC_CL_ReleaseYes}Should I ever have to give up my sword, I hope the one who takes it has heard how you treat a beaten foe.";
                case CampIssue.Rescue: return "{=BC_CL_RescueYes}I saw the look on that prisoner's face when the irons came off. A fine thing to know someone will come looking for you.";
                case CampIssue.Abandon: return "{=BC_CL_RearYes}Some of the lads are muttering about the rearguard. I told them to count how many of us are still here to do the muttering.";
                case CampIssue.Favor: return "{=BC_CL_FavorYes}There's talk all round the fires of that grant you made. Does the men good to know what faithful service can come to.";
                case CampIssue.FieldAttack: return "{=BC_CL_AttackBold}I saw their banners and thought we'd spend the day watching one another across a field. Then you gave the order. By the gods, Captain, that's the way to win a war!";
                case CampIssue.SiegeWorks: return "{=BC_CL_WorksBusy}There's a pleasure in seeing the last peg driven home, Captain. Especially when you look up and see the faces of the fellows on the wall.";
                case CampIssue.ForeignTown: return "{=BC_CL_TravelFar}I spent a copper on a cake in the market. Couldn't tell you what was in it, or a word of what the baker said. I hope the next town has a dozen more like him.";
                case CampIssue.Fellowship:
                    if (traits.Shy) return "{=BC_CL_FriendShy}I don't much care for talk after a long march. {FRIEND} seems to understand that. We sat together all evening. It was good.";
                    if (traits.Sociable) return "{=BC_CL_FriendSocial}If you heard the racket round our fire last night, that was my doing. I got {FRIEND} telling tales of home. I've half a mind to ask for the same watch tonight.";
                    return bold
                        ? "{=BC_CL_FriendBold}If ever I'm first through a breach, look for {FRIEND} just behind me. Unless, of course, I have to race to catch up."
                        : "{=BC_CL_FriendQuiet}I came off watch to find my supper still warm. {FRIEND} had sat up half the night to see to it. That's a friend worth keeping.";
                default: return bold
                    ? "{=BC_CL_Triumph}When I saw how many there were, I started counting what I'd left to my kin. Now I have to work out how to tell the tale so they'll believe me!"
                    : "{=BC_CL_TriumphQuiet}I'd have given a good deal to be elsewhere when I saw their numbers. I'm glad now I was here.";
            }
        }

        private static string Cause(CompanionService s)
        {
            if (s.DishonoredUntil > Now) return "{=BC_CL_ReasonWord}I took you at your word once. You know what came of that.";
            switch (s.Subject)
            {
                case CampIssue.Hunger: return "{=BC_CL_ReasonBread}I can go hungry just as well at home.";
                case CampIssue.Pay: return "{=BC_CL_ReasonPay}The folk I send my pay to cannot live on promises.";
                case CampIssue.Raid:
                case CampIssue.Devastation:
                case CampIssue.Sack: return "{=BC_CL_ReasonRaid}I still see the faces of the folk we left with nothing.";
                case CampIssue.Execution: return "{=BC_CL_ReasonAxe}Ever since that execution I've wondered whose neck comes next.";
                case CampIssue.FieldAttack: return "{=BC_CL_ReasonAttack}I can defend myself well enough. It's going out looking for a fight that wears on me.";
                case CampIssue.SiegeWorks: return "{=BC_CL_ReasonWorks}If I wanted to spend my days hauling timber, I'd have stayed at home.";
                case CampIssue.ForeignTown: return "{=BC_CL_ReasonTravel}Every road you take seems to lead farther from home.";
                case CampIssue.Gamble:
                case CampIssue.Abandon: return "{=BC_CL_ReasonOdds}I know what you'll risk to win, and what you'll leave behind to get away.";
                case CampIssue.Quarrel: return "{=BC_CL_ReasonQuarrel}There's no peace for me serving alongside {RIVAL}.";
                case CampIssue.Favor: return "{=BC_CL_ReasonFavor}I've seen well enough where your favor falls.";
                default:
                    if (Trait(s.Member, DefaultTraits.PersonaSoftspoken) > 0)
                        return "{=BC_CL_ReasonQuiet}I've held my tongue so long I suppose you thought I was content.";
                    if (Trait(s.Member, DefaultTraits.PersonaEarnest) > 0)
                        return "{=BC_CL_ReasonEarnest}I meant to give you the best years of my life. I'm beginning to wish I had them back.";
                    return "{=BC_CL_Reason}There was a time I was proud to tell folk whose colors I wore.";
            }
        }

        private string PartingTerms(CompanionService s)
        {
            var h = s.Member;
            var going = Household(h).Skip(1).ToList();
            var staying = Children(h).Where(child => !child.IsChild).ToList();
            string Names(System.Collections.Generic.IEnumerable<Hero> people) => string.Join(", ", people.Select(x => x.Name.ToString()));
            string terms = going.Count == 0 ? string.Empty : new TextObject("{=BC_CL_GoWith}Leaving with me: {KIN}.")
                .SetTextVariable("KIN", Names(going)).ToString();
            if (staying.Count > 0) terms += "\n" + new TextObject("{=BC_CL_StayWith}Remaining in your service: {KIN}.")
                .SetTextVariable("KIN", Names(staying));
            if (Household(h).Any(x => LordshipBehavior.Instance?.GetGrant(x) != null))
                terms += "\n" + new TextObject("{=BC_CL_ReturnLand}Our lordships will be returned.");
            if (Contract(h) != null) terms += "\n" + new TextObject("{=BC_CL_ReleaseBond}Parting now will end our indentures.");
            terms += "\n" + new TextObject(going.Count == 0 ? "{=BC_CL_SeekWork}I shall seek my fortune with another company."
                : "{=BC_CL_SeekKin}We'll make for town and find work there, together.");
            return terms.Trim();
        }
    }
}
