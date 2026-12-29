using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;

namespace BellumCivile.Behaviors
{
    internal static class CompanionStories
    {
        // The original wanderer template identifies the recruitment story even after a rename.
        internal static string Opening(Hero hero)
        {
            string story = Story(hero.Template?.StringId);
            if (story != null) return story;
            if (hero.GetTraitLevel(DefaultTraits.Calculating) > 0)
                return "{=BC_Woo_Prudent}We know how to share a camp and divide the spoils. How well do you think we should fare sharing a home?";
            if (hero.GetTraitLevel(DefaultTraits.Valor) > 0)
                return "{=BC_Woo_Daring}I wondered which of us would have the nerve to speak first. Well, you have my attention.";
            return "{=BC_Woo_Unknown}There have been evenings by the fire when I thought you might ask me that. Now that you have, I scarcely know what to say.";
        }

        internal static string Story(string template)
        {
            switch (template)
            {
                case "spc_wanderer_empire_0": return "{=BC_WooStory_empire_0}If I see a crack in an arch, I say so, even if my own brother built it. You know what that cost me. Could you live with a husband who speaks as plainly at home?";
                case "spc_wanderer_empire_1": return "{=BC_WooStory_empire_1}Now there's a tale for the lads back home. For once I'd rather they didn't hear it until I knew it was true. You do mean it, don't you?";
                case "spc_wanderer_empire_2": return "{=BC_WooStory_empire_2}My father had a little land and a horse fit for a cataphract. I've spent years trying to win back that much. It never occurred to me that someone might want me as I am.";
                case "spc_wanderer_empire_3": return "{=BC_WooStory_empire_3}Twenty years in the legions, and I could tell you which of my fellows snored and which cried out in their sleep. Never thought to ask who might come to know me half so well.";
                case "spc_wanderer_empire_4": return "{=BC_WooStory_empire_4}I paid good silver once to have my name struck from a list. Now you want it written down beside yours, for all the world to see. That's a fair change in my fortunes.";
                case "spc_wanderer_empire_5": return "{=BC_WooStory_empire_5}I washed my hands of my own kin long ago. You'd have to tell me why I should want another lot of them.";
                case "spc_wanderer_empire_6": return "{=BC_WooStory_empire_6}Last time I took a solemn oath, it was in a temple up in the hills. We called the place the Kingdom of Truth. You know how much truth there was in it by the end.";
                case "spc_wanderer_empire_7": return "{=BC_WooStory_empire_7}I had to pass for a man to get a place in the spear line. I'd look a right fool if I gave it up now for the sake of a wedding.";
                case "spc_wanderer_empire_8": return "{=BC_WooStory_empire_8}Sometimes I still dream of our old house. In the dream my father leaves the strongbox behind and we all get out together. What would you save if our house caught fire?";
                case "spc_wanderer_empire_9": return "{=BC_WooStory_empire_9}The Centaurs used to tell me I was one of the family when they wanted a knife put in someone. I'd like to hear what the word means to you.";
                case "spc_wanderer_empire_10": return "{=BC_WooStory_empire_10}I took an oath once, at the academy. I thought it would be an easy thing to keep. You know why I am slow to take another.";
                case "spc_wanderer_empire_11": return "{=BC_WooStory_empire_11}My guardian had a husband picked out for me once. He wanted my father's estate. I haven't an acre of it today. What is it you see in me?";
                case "spc_wanderer_empire_0n": return "{=BC_WooStory_empire_0n}Would you have me tell your kinsfolk how I came to be exiled from Zeonica? Or shall I just say I was rather good at making slow ships go fast?";
                case "spc_wanderer_sturgia_0": return "{=BC_WooStory_sturgia_0}I made myself a promise the day I left my village. If ever I raised children, it would be somewhere a quarrel between neighbors could be brought before a king, instead of settled with an axe. Can we give them that?";
                case "spc_wanderer_sturgia_1": return "{=BC_WooStory_sturgia_1}If you think a wife can make me keep my place in the ranks, you'd best have a word with my old captain in the Vaegir guard. He tried for long enough.";
                case "spc_wanderer_sturgia_2": return "{=BC_WooStory_sturgia_2}I've been putting silver by for a ship, and after that, land enough to keep my kin. If we wed, would there be room by our fire for my old mother and father?";
                case "spc_wanderer_sturgia_3": return "{=BC_WooStory_sturgia_3}I had hoped to win back my good name before asking anyone to share it. You know what they say of us who stood guard the night the emperor died.";
                case "spc_wanderer_sturgia_4": return "{=BC_WooStory_sturgia_4}Three men's blood-money. That's what stands between me and my old farm. I can't take a bride home, if that's what you had in mind.";
                case "spc_wanderer_sturgia_5": return "{=BC_WooStory_sturgia_5}I've stood in many a man's place to settle his quarrels by the sword. Never thought to find a quarrel worth settling with a kiss. What a pair we'd make, eh?";
                case "spc_wanderer_sturgia_6": return "{=BC_WooStory_sturgia_6}Would you believe I first took up scouting to earn enough silver for a wedding? I thought I'd have to go looking for a wife once I'd earned it.";
                case "spc_wanderer_sturgia_7": return "{=BC_WooStory_sturgia_7}My own uncle would hardly give me a roof for fear of the mark on my shoulder. When the first misfortune befalls your house, whose fault will your kin say it is?";
                case "spc_wanderer_sturgia_8": return "{=BC_WooStory_sturgia_8}My family chose my first husband. You know how that ended. If I take another, I shall choose him myself. And I shall keep my sword.";
                case "spc_wanderer_sturgia_9": return "{=BC_WooStory_sturgia_9}You've seen me sober when the others were drunk and standing watch when they were asleep. I hope there's more to your liking for me than the certainty I'll always turn up.";
                case "spc_wanderer_battania_0": return "{=BC_WooStory_battania_0}It took a silk robe and a good deal of trouble to get me through the doors of a great house as a healer. And now you'd have me walk in as its mistress?";
                case "spc_wanderer_battania_1": return "{=BC_WooStory_battania_1}A hall of my own again, with you beside me! Mind, the rafters will look bare until I can get a few good heads to hang from them. You're not squeamish, are you?";
                case "spc_wanderer_battania_2": return "{=BC_WooStory_battania_2}I knew what to say when three champions came against me, one after another. Now one lone woman asks me a civil question and I can scarcely get a word out.";
                case "spc_wanderer_battania_3": return "{=BC_WooStory_battania_3}Twenty years I served the Empire. Some of my own folk call that treason these days. Will you still want me beside you when they call me that in your hall?";
                case "spc_wanderer_battania_4": return "{=BC_WooStory_battania_4}An old lord once promised me a fine horse. His heir offered me a goat instead. You'll understand why I like to know who else has a say in a bargain.";
                case "spc_wanderer_battania_5": return "{=BC_WooStory_battania_5}The Wolfskins taught me what it costs to speak my mind among the wellborn. I'd sooner sleep alone in the woods than hold my tongue at my own table.";
                case "spc_wanderer_battania_6": return "{=BC_WooStory_battania_6}The last time I sat drinking wine with a woman I fancied, I woke to the sound of the patrol riding up. Let's have this talk while we're both sober, eh?";
                case "spc_wanderer_battania_7": return "{=BC_WooStory_battania_7}When I kept cattle in the hills there was a chief's son who thought his father's name gave him a right to me. You're asking, at least. I want to know what happens if I say no.";
                case "spc_wanderer_battania_8": return "{=BC_WooStory_battania_8}Three men have asked for my hand, and three men lie beneath the earth. I had rather hoped that you, of all people, would have the good sense not to ask.";
                case "spc_wanderer_battania_9": return "{=BC_WooStory_battania_9}My uncle measured his wealth in cattle. I'd give every beast he ever owned to see my brothers sit beside me at my wedding. Do you know what it means to start a family all over again?";
                case "spc_wanderer_vlandia_0": return "{=BC_WooStory_vlandia_0}I left the monastery thinking I'd sleep better in the back of a cart. I did, too. Now here you are, offering me a better reason still to be glad I left.";
                case "spc_wanderer_vlandia_1": return "{=BC_WooStory_vlandia_1}Did I ever tell you about the time I stood against a dozen men? I did? Well, I wish I had half the courage now that I had then.";
                case "spc_wanderer_vlandia_2": return "{=BC_WooStory_vlandia_2}I stayed behind at that ford because there was no one at home to mourn me. I suppose I was wrong to think there never would be.";
                case "spc_wanderer_vlandia_3": return "{=BC_WooStory_vlandia_3}There's a thing I'd like to know first. If you knew the worst thing I'd ever done, would you still ask me to sit beside you at your table?";
                case "spc_wanderer_vlandia_4": return "{=BC_WooStory_vlandia_4}I've picked up all manner of secrets in the back alleys, but never a whisper of this one. How long have you had your eye on me?";
                case "spc_wanderer_vlandia_5": return "{=BC_WooStory_vlandia_5}I wish my brother were here. He'd have half the dockhands in town singing outside our door by sundown. I'd give a good deal to hear that racket again.";
                case "spc_wanderer_vlandia_6": return "{=BC_WooStory_vlandia_6}My father kept us ten years up in the hills for the sake of his pride. I've a fair share of it myself. Tell me, how do you settle a quarrel at home?";
                case "spc_wanderer_vlandia_7": return "{=BC_WooStory_vlandia_7}I spoke my mind to the Brotherhood and it cost my cousin his life. I won't learn to hold my tongue now, even for you.";
                case "spc_wanderer_vlandia_8": return "{=BC_WooStory_vlandia_8}You know what I did with my hammer that day in the street. If I saw the same thing tomorrow I'd do it again. Is that the sort of man you want for a husband?";
                case "spc_wanderer_vlandia_9": return "{=BC_WooStory_vlandia_9}My mother buried more husbands than most women have sweethearts. I used to think that if I ever took one he'd be a man who stayed well clear of a fight. And here we are.";
                case "spc_wanderer_vlandia_10": return "{=BC_WooStory_vlandia_10}My da would have wanted to know how you'd keep me in good oak and iron. He knew better than to think a wedding would keep me out of the workshop.";
                case "spc_wanderer_vlandia_11": return "{=BC_WooStory_vlandia_11}I spent so long sleeping with one eye open for fear of Alric that I'd forgotten what it was like to trust anyone. When you're on watch, I sleep soundly.";
                case "spc_wanderer_vlandia_12": return "{=BC_WooStory_vlandia_12}When the lord sent me after the Brothers I thought I was doing good work. Some nights I still see those lads hanging. You'd have to bear with me on those nights.";
                case "spc_wanderer_vlandia_0n": return "{=BC_WooStory_vlandia_0n}I used to think of growing old with a little boat and a stretch of coast to fish. Can you see yourself down on the shore mending nets with me?";
                case "spc_wanderer_aserai_0": return "{=BC_WooStory_aserai_0}When I first set up as a physician I dearly wished for a large family to send patients my way. I confess that is the last thing on my mind just now.";
                case "spc_wanderer_aserai_1": return "{=BC_WooStory_aserai_1}You do know I'll want to hear the names of your forebears, and who begat whom, back at least seven generations? Come, don't look at me like that. Six will do.";
                case "spc_wanderer_aserai_2": return "{=BC_WooStory_aserai_2}A poet in your hall could make a fine song of our wedding and never once put my name in it. Would you have him sing it all the same?";
                case "spc_wanderer_aserai_3": return "{=BC_WooStory_aserai_3}I've made a living out of knowing just what to say to make a man draw his sword. I find myself rather short of words for an occasion like this.";
                case "spc_wanderer_aserai_4": return "{=BC_WooStory_aserai_4}I took my whole family away rather than let the captain lay a hand on my father. I'd do as much again. What place would they have in your house?";
                case "spc_wanderer_aserai_5": return "{=BC_WooStory_aserai_5}I've never made any secret of how much I like a good fight. I hope you haven't set your heart on making a peaceable fellow of me.";
                case "spc_wanderer_aserai_6": return "{=BC_WooStory_aserai_6}A strange offer to make the lord of solitude. And stranger still that I should find myself wondering how the desert would look with you beside me.";
                case "spc_wanderer_aserai_7": return "{=BC_WooStory_aserai_7}My brothers were mocked because I fought for our grazing lands. What will you do when someone asks why you let your wife fight your battles?";
                case "spc_wanderer_aserai_8": return "{=BC_WooStory_aserai_8}I asked a hundred questions before I bought that pepper, and never thought to ask where the watchman kept his brazier. What have I forgotten to ask you, I wonder?";
                case "spc_wanderer_aserai_9": return "{=BC_WooStory_aserai_9}My father took his share of every purse my mother and I cut. I've had my fill of that sort of family. Tell me about yours.";
                case "spc_wanderer_aserai_10": return "{=BC_WooStory_aserai_10}Once I drew plans for a fine new academy. All anyone wanted of me was a better battering ram. Now you're asking me to build something that might still be standing after I'm gone.";
                case "spc_wanderer_aserai_0n": return "{=BC_WooStory_aserai_0n}Twice the sea has taken all I owned and left me my life. If I came home to you in rags a third time, what sort of welcome would I find?";
                case "spc_wanderer_khuzait_0": return "{=BC_WooStory_khuzait_0}My father learned his trade from captive engineers. He used to say you could tell a great deal about a man by the walls he built. What would you have us build together?";
                case "spc_wanderer_khuzait_1": return "{=BC_WooStory_khuzait_1}Last time I went looking for a bride I offered fifty sheep and got a blood feud for my trouble. A pleasant change to be asked, for once.";
                case "spc_wanderer_khuzait_2": return "{=BC_WooStory_khuzait_2}I lost my kin because I would not kill a man to please them. If I am to have kin again, I'd like to know what they will ask of me.";
                case "spc_wanderer_khuzait_3": return "{=BC_WooStory_khuzait_3}Fifteen years of taking walls for the horse lords and all I ever heard was how much better I'd be on horseback. You've a better opinion of me, it seems.";
                case "spc_wanderer_khuzait_4": return "{=BC_WooStory_khuzait_4}My own people sent me away for speaking up when a man insulted my forebears. Will you stand by me if some guest at our wedding makes the same mistake?";
                case "spc_wanderer_khuzait_5": return "{=BC_WooStory_khuzait_5}My father was a thief and a proud one, right up to the gallows. I should like to know how you mean to introduce me to your kin.";
                case "spc_wanderer_khuzait_6": return "{=BC_WooStory_khuzait_6}When I was young, a wedding meant a new tent and a little flock of your own out on the grass. I haven't dared think of such things since they took our sheep.";
                case "spc_wanderer_khuzait_7": return "{=BC_WooStory_khuzait_7}In the arena they paid good silver to see me fight and my master took it all. My life is my own now. I am in no hurry to give it away.";
                case "spc_wanderer_khuzait_8": return "{=BC_WooStory_khuzait_8}My mother would have asked how many enemies you'd slain and how fast you could ride. I wish she were here to ask you herself.";
                case "spc_wanderer_khuzait_9": return "{=BC_WooStory_khuzait_9}Da used to fret that I'd never find a husband on the road. I told him I'd sooner have a purse of my own and the freedom to go where I please. I still mean it.";
                case "spc_wanderer_khuzait_10": return "{=BC_WooStory_khuzait_10}I once rode off on a stolen horse, sure I'd be free by morning. It threw me before I'd gone a league. You'll forgive me if I take a good look at what's being offered this time.";
                case "spc_wanderer_nord_0n": return "{=BC_WooStory_nord_0n}My mother said I'd sail home one day aboard the finest ship in the north. She said nothing of bringing a wife. I wonder which would surprise my brother more.";
                case "spc_wanderer_nord_1n": return "{=BC_WooStory_nord_1n}My father could turn a dead whale on the beach into a quarrel fit to drown a man. Tell me, when two people in your house lay claim to the same thing, who gives way?";
                case "spc_wanderer_nord_2n": return "{=BC_WooStory_nord_2n}My brothers chose a husband for me and then wanted me to kill him. If ever I take another, there'll be no bargains made over my head.";
                case "spc_wanderer_nord_3n": return "{=BC_WooStory_nord_3n}After that business with Odig I found out just how many friends I had once my purse was empty. Are you quite sure you've had a good look inside it?";
                case "spc_wanderer_nord_4n": return "{=BC_WooStory_nord_4n}I've mended a good many ladies' rings in my time. Never thought I'd be asked to forge one for my own wedding. Have you a fancy for gold or silver?";
                case "spc_wanderer_nord_5n": return "{=BC_WooStory_nord_5n}I went from a ferry to the pride of the khan's fleet and ended up swimming for my life. You must give me a moment to get my bearings after a change of fortune like this.";
                case "spc_wanderer_nord_6n": return "{=BC_WooStory_nord_6n}My old captain cared little where a man came from so long as he did his share. I always thought that a good way to run a household as well as a ship. What say you?";
                case "spc_wanderer_nord_7n": return "{=BC_WooStory_nord_7n}I still wake sometimes thinking I can hear my shipmates singing down on that beach. I'd be glad to wake to the sound of your voice instead.";
                default: return null;
            }
        }

        internal static string Appeal(Hero hero)
        {
            switch (hero.Template?.StringId)
            {
                case "spc_wanderer_empire_0": return "{=BC_WooAppeal_empire_0}I'd sooner hear of the crack while there's time to mend it. I trust you to tell me when I'm in the wrong.";
                case "spc_wanderer_empire_7": return "{=BC_WooAppeal_empire_7}Keep your place in the line. I shall take the one beside you.";
                case "spc_wanderer_empire_8": return "{=BC_WooAppeal_empire_8}You. If I had to choose between you and all the gold in Calradia, I would take you by the hand and run.";
                case "spc_wanderer_empire_11": return "{=BC_WooAppeal_empire_11}You had the courage to walk away from a marriage you did not want. I hope you'll have the courage to choose one you do.";
                case "spc_wanderer_sturgia_0": return "{=BC_WooAppeal_sturgia_0}I cannot promise a world without quarrels. I can promise that in our house the first hand raised will be raised to make peace.";
                case "spc_wanderer_sturgia_2": return "{=BC_WooAppeal_sturgia_2}Bring them home to us. I should like to hear what you were like before you could grow a beard.";
                case "spc_wanderer_sturgia_6": return "{=BC_WooAppeal_sturgia_6}Keep your silver. I would sooner have a husband who could find his way home to me in the dark.";
                case "spc_wanderer_sturgia_8": return "{=BC_WooAppeal_sturgia_8}It was with a sword in your hand that I came to admire you. Why should I wish you to put it aside now?";
                case "spc_wanderer_battania_4": return "{=BC_WooAppeal_battania_4}It is my own hand I offer. No heir of mine can give you a goat in its stead.";
                case "spc_wanderer_battania_7": return "{=BC_WooAppeal_battania_7}If you say no, tomorrow you will find your place by my fire just as you left it. You have my word.";
                case "spc_wanderer_battania_8": return "{=BC_WooAppeal_battania_8}I risk my neck every time I ride to battle. I'd sooner have one happy year with you than forty wondering what might have been.";
                case "spc_wanderer_vlandia_2": return "{=BC_WooAppeal_vlandia_2}The next time there is a ford to hold, remember that someone is waiting for you to come home.";
                case "spc_wanderer_vlandia_6": return "{=BC_WooAppeal_vlandia_6}When we quarrel I shall sit down beside you and hear you out. Ten winters is too long for either of us to spend sulking.";
                case "spc_wanderer_aserai_7": return "{=BC_WooAppeal_aserai_7}I'd tell them to ask the last champion who stood against you. I doubt they'd have much else to say.";
                case "spc_wanderer_aserai_8": return "{=BC_WooAppeal_aserai_8}Ask what I would have done the morning after the fire. I'd have helped you sift the ashes for a handful of pepper to sell.";
                case "spc_wanderer_aserai_0n": return "{=BC_WooAppeal_aserai_0n}I'd meet you at the water's edge with a dry cloak, and thank the heavens for sending you back to me.";
                case "spc_wanderer_khuzait_2": return "{=BC_WooAppeal_khuzait_2}You chose exile rather than spill more blood. I would be proud to have our children learn such courage from their father.";
                case "spc_wanderer_khuzait_9": return "{=BC_WooAppeal_khuzait_9}Keep your purse and choose the road. I only ask that you let me ride it with you.";
                case "spc_wanderer_nord_2n": return "{=BC_WooAppeal_nord_2n}Your brothers have no say in this, nor do my kin. I will take my answer from your lips alone.";
                case "spc_wanderer_nord_4n": return "{=BC_WooAppeal_nord_4n}Work the ring in whatever metal pleases you. What matters to me is whose hands made it.";
                default: return null;
            }
        }

        internal static string Acceptance(Hero hero)
        {
            switch (hero.Template?.StringId)
            {
                case "spc_wanderer_empire_0": return "{=BC_WooYes_empire_0}Then let us begin as we mean to go on. In plain words, I love you, and I will marry you.";
                case "spc_wanderer_empire_7": return "{=BC_WooYes_empire_7}Very well. You shall have my hand. Just see that you keep your shield up.";
                case "spc_wanderer_empire_8": return "{=BC_WooYes_empire_8}I think I shall sleep more soundly tonight. Yes, my love. I will marry you.";
                case "spc_wanderer_empire_11": return "{=BC_WooYes_empire_11}I have waited a long time to be asked what I wanted. I want you.";
                case "spc_wanderer_sturgia_0": return "{=BC_WooYes_sturgia_0}Then I think I should like to raise my children in that house. Yes, I will marry you.";
                case "spc_wanderer_sturgia_2": return "{=BC_WooYes_sturgia_2}My mother will have stories enough to last us till spring. Let us give her the good news.";
                case "spc_wanderer_sturgia_6": return "{=BC_WooYes_sturgia_6}I'd find my way to you in a blizzard. Yes, and gladly.";
                case "spc_wanderer_sturgia_8": return "{=BC_WooYes_sturgia_8}Then I shall ride beside you as I always have. And when we come home, I shall be your wife, by my own choosing.";
                case "spc_wanderer_battania_4": return "{=BC_WooYes_battania_4}Ha! For once I think I have the better of the bargain. Let us be wed.";
                case "spc_wanderer_battania_7": return "{=BC_WooYes_battania_7}I wanted to know I could say no. Now that I know it, I find I want very much to say yes.";
                case "spc_wanderer_battania_8": return "{=BC_WooYes_battania_8}You are either the bravest man I have ever known or the greatest fool. Very well, then. Let us see whether fate can be cheated after all.";
                case "spc_wanderer_vlandia_2": return "{=BC_WooYes_vlandia_2}I shall remember. And I shall come back to you if I have to swim the river in my mail.";
                case "spc_wanderer_vlandia_6": return "{=BC_WooYes_vlandia_6}You've the right of it. I'd sooner spend those winters with you.";
                case "spc_wanderer_aserai_7": return "{=BC_WooYes_aserai_7}I should like to hear you tell my brothers that. Yes, I will take your hand.";
                case "spc_wanderer_aserai_8": return "{=BC_WooYes_aserai_8}I do believe you would. Well, I have weighed the risks. Come here, my love. You have my answer.";
                case "spc_wanderer_aserai_0n": return "{=BC_WooYes_aserai_0n}There is a sight to steer a course by. I will marry you.";
                case "spc_wanderer_khuzait_2": return "{=BC_WooYes_khuzait_2}Then here, at last, is a family I could be proud to call my own. I accept.";
                case "spc_wanderer_khuzait_9": return "{=BC_WooYes_khuzait_9}Da will laugh when he hears where I found a husband. Come then, let us ride together.";
                case "spc_wanderer_nord_2n": return "{=BC_WooYes_nord_2n}Then hear it from my lips. I choose you. Let our kin make what they will of that.";
                case "spc_wanderer_nord_4n": return "{=BC_WooYes_nord_4n}Gold, I think. Give me your hand a moment. I shall want to get the measure of it just right.";
            }
            if (hero.GetTraitLevel(DefaultTraits.Honor) > 0)
                return "{=BC_Woo_True}You had my word that I would stand by you in battle. Now you have it that I will stand by you all my days.";
            if (hero.GetTraitLevel(DefaultTraits.Valor) > 0)
                return "{=BC_Woo_Eager}Come, take my hand before I lose my nerve. I will marry you.";
            return "{=BC_Woo_Tender}I had grown so used to looking for you in every crowd, I hardly knew when it was I fell in love with you. Yes, I will marry you.";
        }
    }
}
