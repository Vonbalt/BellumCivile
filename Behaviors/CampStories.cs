namespace BellumCivile.Behaviors
{
    internal static class CampStories
    {
        internal static CampExchange General(PoliticalTraits traits, int mercy, int valor, int honor)
        {
            int voice = traits.Scholar ? 1 : traits.Ambition > 0 || traits.Commander ? 2 :
                mercy > 0 ? 3 : valor > 0 ? 4 : honor > 0 || traits.Fidelity > 0 ? 5 :
                traits.Suspicion > 0 || traits.Shy || honor < 0 || mercy < 0 ? 6 : 0;
            switch (voice)
            {
                case 0: return new CampExchange(
                    "{=BC_Fire_other_0_Tell}There's a man by the fire who saves me the end of the loaf because he knows I like the crust. A little thing, Captain. When did you first feel you belonged somewhere?",
                    "{=BC_Fire_other_0_Kind}When someone noticed I was missing before they counted the horses.",
                    "{=BC_Fire_other_0_Glad}Aye. That's a good measure of a company.",
                    "{=BC_Fire_other_0_Hear}I can't put a day to it.",
                    "{=BC_Fire_other_0_Blunt}I try not to get attached. There are always fresh hands to hire.",
                    "{=BC_Fire_other_0_Hurt}And always another captain, I suppose.",
                    "{=BC_Fire_other_0_Answer}No, I suppose it creeps up on most of us.");
                case 1: return new CampExchange(
                    "{=BC_Fire_other_1_Tell}I keep a scrap of parchment with one line for each place we've been. It was meant to be a record of our travels. Somehow it's become a list of questions.",
                    "{=BC_Fire_other_1_Kind}Leave room for a second hand. I might have a question or two.",
                    "{=BC_Fire_other_1_Glad}Then we'll need a good deal more parchment.",
                    "{=BC_Fire_other_1_Hear}Where do you find ink on the road?",
                    "{=BC_Fire_other_1_Blunt}Spend that time on something useful.",
                    "{=BC_Fire_other_1_Hurt}I find it useful, Captain.",
                    "{=BC_Fire_other_1_Answer}Soot from the pot and a little gum. Best read it before the rain comes.");
                case 2: return new CampExchange(
                    "{=BC_Fire_other_2_Tell}One day I'd like to ride at the head of a company of my own. Do you look at those of us who follow you and see anyone you'd follow in turn?",
                    "{=BC_Fire_other_2_Kind}I do. Start by learning the names of the ones who march at the back.",
                    "{=BC_Fire_other_2_Glad}I'll begin at supper. Thank you for speaking plainly.",
                    "{=BC_Fire_other_2_Hear}Ask me again after the next campaign.",
                    "{=BC_Fire_other_2_Blunt}I see a good many who ought to be grateful for their wages.",
                    "{=BC_Fire_other_2_Hurt}Then I'd best look elsewhere for instruction.",
                    "{=BC_Fire_other_2_Answer}I'll hold you to that. Gives me time to think what I'd do with the command.");
                case 3: return new CampExchange(
                    "{=BC_Fire_other_3_Tell}I've had men ask me for a drink after a fight who'd have killed me an hour before. I'll tell you something. I find it easier to sleep on the nights I give them one.",
                    "{=BC_Fire_other_3_Kind}Pass me the second skin next time. I'll take the far end of the field.",
                    "{=BC_Fire_other_3_Glad}I'd welcome the company. It gets lonely out there.",
                    "{=BC_Fire_other_3_Hear}Does anyone go with you?",
                    "{=BC_Fire_other_3_Blunt}Save the water for our own. Let theirs beg elsewhere.",
                    "{=BC_Fire_other_3_Hurt}Thirst is a wretched way to die, Captain.",
                    "{=BC_Fire_other_3_Answer}Sometimes. It's easier to carry a man between two.");
                case 4: return new CampExchange(
                    "{=BC_Fire_other_4_Tell}I used to think courage meant a steady hand. Mine shakes something fierce when we're waiting to go in. Once we're moving it's steady as yours looks to me.",
                    "{=BC_Fire_other_4_Kind}Watch my hand before I give the order some time.",
                    "{=BC_Fire_other_4_Glad}You too? Well, I'll keep your secret if you keep mine.",
                    "{=BC_Fire_other_4_Hear}Waiting is the worst of it.",
                    "{=BC_Fire_other_4_Blunt}Remind me to put you well back next time.",
                    "{=BC_Fire_other_4_Hurt}You'll have to look for me in front, as usual.",
                    "{=BC_Fire_other_4_Answer}Whoever first thought to sound a horn did us all a kindness.");
                case 5: return new CampExchange(
                    "{=BC_Fire_other_5_Tell}My old master used to say an oath cost nothing till the day you wanted to break it. Did you ever give your word and wish the next morning you hadn't?",
                    "{=BC_Fire_other_5_Kind}Often. Those are the promises I take most care to keep.",
                    "{=BC_Fire_other_5_Glad}Then your word is worth having.",
                    "{=BC_Fire_other_5_Hear}A night's sleep changes a great deal.",
                    "{=BC_Fire_other_5_Blunt}A fool keeps a promise when the other fellow can't hold him to it.",
                    "{=BC_Fire_other_5_Hurt}I shall remember that when next we strike a bargain.",
                    "{=BC_Fire_other_5_Answer}So does an empty purse. I've learnt not to swear anything before breakfast.");
                default: return new CampExchange(
                    "{=BC_Fire_other_6_Tell}I've learnt to keep a coin stitched into the hem of my coat. Enough to get me a bed and a meal if I ever have to leave in a hurry. Does that trouble you?",
                    "{=BC_Fire_other_6_Kind}No. I'd sooner you stayed because you wished to.",
                    "{=BC_Fire_other_6_Glad}Then I think that coin can stay where it is awhile.",
                    "{=BC_Fire_other_6_Hear}One coin won't go far in a town.",
                    "{=BC_Fire_other_6_Blunt}Are you laying plans to desert me?",
                    "{=BC_Fire_other_6_Hurt}I was hoping you knew me better.",
                    "{=BC_Fire_other_6_Answer}Then I'll have to find a cheaper town.");
            }
        }

        internal static CampExchange Personal(string template)
        {
            switch (template)
            {
                case "spc_wanderer_empire_0": return new CampExchange(
                    "{=BC_Fire_empire_0_Tell}A boy came to me once with a plumb line. His master's wall leant out a finger's breadth and he dared not tell him. Do you know what troubles me, Captain? I sent the lad back to speak up, knowing full well what it cost me to do the same.",
                    "{=BC_Fire_empire_0_Kind}You should have gone with him. Two men are harder to silence.",
                    "{=BC_Fire_empire_0_Glad}So I should. Next time I shall take my own line along.",
                    "{=BC_Fire_empire_0_Hear}Did the wall ever fall?",
                    "{=BC_Fire_empire_0_Blunt}I'd have put the boy out of my yard.",
                    "{=BC_Fire_empire_0_Hurt}Then best we stand well clear of any wall you build.",
                    "{=BC_Fire_empire_0_Answer}Last I heard it was standing. I hope that's the boy's doing.");
                case "spc_wanderer_empire_1": return new CampExchange(
                    "{=BC_Fire_empire_1_Tell}There's a tale going round that I killed three men in an alley with a broken bottle. Between us, Captain, there were two, and one ran. Should I put the lads straight?",
                    "{=BC_Fire_empire_1_Kind}Only if they ask. I'd sooner have a third man think twice.",
                    "{=BC_Fire_empire_1_Glad}Ha! A man I never killed may yet save my life.",
                    "{=BC_Fire_empire_1_Hear}Buy them a drink and see how many there are by morning.",
                    "{=BC_Fire_empire_1_Blunt}I shall tell them myself. You've had us all for fools long enough.",
                    "{=BC_Fire_empire_1_Hurt}I told you because I took you for a friend, not a town crier.",
                    "{=BC_Fire_empire_1_Answer}With enough wine I might have put a whole cohort to flight by dawn.");
                case "spc_wanderer_empire_2": return new CampExchange(
                    "{=BC_Fire_empire_2_Tell}As a boy I thought our little estate was ours by right. Then Father showed me the accounts. Every furrow went to keeping one horse under one soldier. If I ever have a field to my name, I know what I'll sow first.",
                    "{=BC_Fire_empire_2_Kind}Barley, I wager. A cataphract is little use afoot.",
                    "{=BC_Fire_empire_2_Glad}Barley it is. You'd have got on with my father.",
                    "{=BC_Fire_empire_2_Hear}What does an acre fetch in your country?",
                    "{=BC_Fire_empire_2_Blunt}Sell the horse. Hire a dozen spearmen with the proceeds.",
                    "{=BC_Fire_empire_2_Hurt}A dozen men, and not one to carry on my father's service.",
                    "{=BC_Fire_empire_2_Answer}Good river land? More than a man can earn riding guard for a season.");
                case "spc_wanderer_empire_3": return new CampExchange(
                    "{=BC_Fire_empire_3_Tell}I used to curse the fever that kept me abed when my comrades marched away. Of late I wake up glad of it. Twenty years in the ranks, Captain, and that's what I'm ashamed of.",
                    "{=BC_Fire_empire_3_Kind}Teach the young ones what those men taught you. That's a debt you can pay.",
                    "{=BC_Fire_empire_3_Glad}Aye. And I'll begin with the way they lace their boots.",
                    "{=BC_Fire_empire_3_Hear}Do you still know anyone from the old ranks?",
                    "{=BC_Fire_empire_3_Blunt}A fine thing to confess to the one who pays you to stand fast.",
                    "{=BC_Fire_empire_3_Hurt}Ask any man who's stood beside me whether I do.",
                    "{=BC_Fire_empire_3_Answer}A few. We write to the same innkeeper and he passes the letters on.");
                case "spc_wanderer_empire_4": return new CampExchange(
                    "{=BC_Fire_empire_4_Tell}Found myself counting the guards on a passing cart today. Old habits. Only now I was thinking where I'd put another man, had the cart been mine to guard. What do you make of that?",
                    "{=BC_Fire_empire_4_Kind}I make it we've hired the right man to watch our baggage.",
                    "{=BC_Fire_empire_4_Glad}Then put another fellow at the rear. I mean it.",
                    "{=BC_Fire_empire_4_Hear}I expect the carter counts them too.",
                    "{=BC_Fire_empire_4_Blunt}I make it I'd best have someone watch you.",
                    "{=BC_Fire_empire_4_Hurt}Well, there's gratitude for an honest word.",
                    "{=BC_Fire_empire_4_Answer}He'd do better to count the bends in the road. That's where I'd be waiting.");
                case "spc_wanderer_empire_5": return new CampExchange(
                    "{=BC_Fire_empire_5_Tell}I used to sleep with my boots on. Saves time getting clear when your own friends decide to slit your throat. Took them off last night. Slept till the pot was boiling.",
                    "{=BC_Fire_empire_5_Kind}I hope you wore clean stockings, for the sake of the man beside you.",
                    "{=BC_Fire_empire_5_Glad}He complained. First time in my life I've been glad of a complaint.",
                    "{=BC_Fire_empire_5_Hear}A sound night's sleep is worth a good deal on the march.",
                    "{=BC_Fire_empire_5_Blunt}Put them back on. I'd not trust this lot with a bent nail.",
                    "{=BC_Fire_empire_5_Hurt}And here I was beginning to think you knew them.",
                    "{=BC_Fire_empire_5_Answer}Worth a pair of boots, at any rate.");
                case "spc_wanderer_empire_6": return new CampExchange(
                    "{=BC_Fire_empire_6_Tell}Ladimos promised us the heavens would open. In the end it was merchants opening their purses. I still catch myself looking up when it thunders, Captain. Foolish, eh?",
                    "{=BC_Fire_empire_6_Kind}You were looking for something better than silver. There's no shame in that.",
                    "{=BC_Fire_empire_6_Glad}No. The shame came a little later, down by the road.",
                    "{=BC_Fire_empire_6_Hear}Thunder puts me in mind of wet blankets.",
                    "{=BC_Fire_empire_6_Blunt}A preacher and a robber. You picked the wrong trade of the two.",
                    "{=BC_Fire_empire_6_Hurt}I'd sooner you left the preaching to him.",
                    "{=BC_Fire_empire_6_Answer}Those too. We did a good deal of sleeping under hedges.");
                case "spc_wanderer_empire_7": return new CampExchange(
                    "{=BC_Fire_empire_7_Tell}I could bind my chest and pass for a lad easily enough. The hard part was cheering when some lord promised us glory. I never did learn to do that. What do you want to hear before a fight?",
                    "{=BC_Fire_empire_7_Kind}Tell me where my plan will get good soldiers killed.",
                    "{=BC_Fire_empire_7_Glad}That I can do. Best ask me before the men are listening.",
                    "{=BC_Fire_empire_7_Hear}I'd sooner hear the enemy's numbers.",
                    "{=BC_Fire_empire_7_Blunt}A cheer will do. Leave the thinking to me.",
                    "{=BC_Fire_empire_7_Hurt}I've heard that order before. Precious few came back.",
                    "{=BC_Fire_empire_7_Answer}Count the spears yourself. When you're in the front rank the last thing you want to do is count them.");
                case "spc_wanderer_empire_8": return new CampExchange(
                    "{=BC_Fire_empire_8_Tell}I can still lay out every room of the house we lost. Yet for the life of me I can't remember the face of the woman who brought my breakfast every morning. I wonder where she went when they turned us out.",
                    "{=BC_Fire_empire_8_Kind}Perhaps she remembers you. Ask about her when next you're home.",
                    "{=BC_Fire_empire_8_Glad}I shall. She had a sister by the baths. That's a start.",
                    "{=BC_Fire_empire_8_Hear}A house scatters quickly in bad times.",
                    "{=BC_Fire_empire_8_Blunt}She found a richer master, I've no doubt. Why trouble yourself?",
                    "{=BC_Fire_empire_8_Hurt}Because she had a life before she carried my tray.",
                    "{=BC_Fire_empire_8_Answer}Aye. Pots and pans, silver and servants, all out the same door.");
                case "spc_wanderer_empire_9": return new CampExchange(
                    "{=BC_Fire_empire_9_Tell}When I took that silver from the Centaurs I meant to buy a door with a bolt on the inside. Funny, isn't it? All this open country and I sleep better here than I ever did behind a door.",
                    "{=BC_Fire_empire_9_Kind}Here you choose who comes near you. That's worth more than a bolt.",
                    "{=BC_Fire_empire_9_Glad}Aye. And who I'd let stand at my back.",
                    "{=BC_Fire_empire_9_Hear}Do you ever miss the noise of the alleys?",
                    "{=BC_Fire_empire_9_Blunt}I'd sleep better if you told me where you keep your share of our silver.",
                    "{=BC_Fire_empire_9_Hurt}Still a little thief to you, am I?",
                    "{=BC_Fire_empire_9_Answer}Only at dawn. There was a woman with a tray of hot bread you could hear three streets off.");
                case "spc_wanderer_empire_10": return new CampExchange(
                    "{=BC_Fire_empire_10_Tell}When the Bureau came for me the first time, I told myself a physician must go wherever there is pain. By the last time, I knew I was there to prolong it. If you ever take a man who knows something you need, what will you ask of me?",
                    "{=BC_Fire_empire_10_Kind}To tend his wounds. I'll do my own questioning.",
                    "{=BC_Fire_empire_10_Glad}Then I may yet keep what remains of my oath.",
                    "{=BC_Fire_empire_10_Hear}Have you ever heard from those men again?",
                    "{=BC_Fire_empire_10_Blunt}To keep him breathing until I have my answer.",
                    "{=BC_Fire_empire_10_Hurt}I ought to have asked you sooner.",
                    "{=BC_Fire_empire_10_Answer}No. Every time a man in a good coat asks for a physician, I wonder.");
                case "spc_wanderer_empire_11": return new CampExchange(
                    "{=BC_Fire_empire_11_Tell}The archon called me a horse thief for riding away on my own horse. If I could have my day before a magistrate, Captain, I think I'd ask for a single coin in damages. Can you guess why?",
                    "{=BC_Fire_empire_11_Kind}Because he'd have to put that coin in your hand before witnesses.",
                    "{=BC_Fire_empire_11_Glad}Just so! I'd have a hole bored in it and wear it round my neck.",
                    "{=BC_Fire_empire_11_Hear}I'd ask for the cost of the journey too.",
                    "{=BC_Fire_empire_11_Blunt}A husband might have been cheaper than a lawsuit.",
                    "{=BC_Fire_empire_11_Hurt}I was not shopping for one.",
                    "{=BC_Fire_empire_11_Answer}And the horse's oats, I suppose. Might as well give him a proper reckoning.");
                case "spc_wanderer_sturgia_0": return new CampExchange(
                    "{=BC_Fire_sturgia_0_Tell}I've bound up enough men who curse their king. Sometimes I want to take one by the ear and show him the ashes of my village across the gulf. Tell me, Captain, how much would you put up with for a quiet hearth?",
                    "{=BC_Fire_sturgia_0_Kind}A great deal. A child should be able to sleep through the sound of hoofbeats.",
                    "{=BC_Fire_sturgia_0_Glad}You know, then. That was the sound we listened for.",
                    "{=BC_Fire_sturgia_0_Hear}I suppose it depends on the king.",
                    "{=BC_Fire_sturgia_0_Blunt}I'd see my roof burn before I bent my knee.",
                    "{=BC_Fire_sturgia_0_Hurt}It's a cheaper boast when you've only your own bed under it.",
                    "{=BC_Fire_sturgia_0_Answer}Aye. I suppose the one I picture is always a long way off.");
                case "spc_wanderer_sturgia_1": return new CampExchange(
                    "{=BC_Fire_sturgia_1_Tell}I dreamed last night I was back in the guard. There I was, the enemy breaking before me, and my old captain shouting to get back in line. I woke up laughing. Where would you have put me?",
                    "{=BC_Fire_sturgia_1_Kind}At the head of the men I send through the breach.",
                    "{=BC_Fire_sturgia_1_Glad}There now! A man needs a little room to swing.",
                    "{=BC_Fire_sturgia_1_Hear}That depends on the ground.",
                    "{=BC_Fire_sturgia_1_Blunt}Behind two steady fellows with orders to sit on you.",
                    "{=BC_Fire_sturgia_1_Hurt}I might as well have stayed with the guard.",
                    "{=BC_Fire_sturgia_1_Answer}Flat, firm, and room enough for two fools to run at each other. That's my favourite ground.");
                case "spc_wanderer_sturgia_2": return new CampExchange(
                    "{=BC_Fire_sturgia_2_Tell}When I count my silver I see my father's hands. After his leg went bad he learnt to mend nets. Always hid them when his old comrades came calling. I wish he knew what I thought of that.",
                    "{=BC_Fire_sturgia_2_Kind}A man who feeds his kin owes no one an apology.",
                    "{=BC_Fire_sturgia_2_Glad}I'll tell him that, next I see him. Whether he hides the nets or not.",
                    "{=BC_Fire_sturgia_2_Hear}Is there good fishing where you come from?",
                    "{=BC_Fire_sturgia_2_Blunt}Better to fall in battle while men still remember you fondly.",
                    "{=BC_Fire_sturgia_2_Hurt}I'd rather have my father.",
                    "{=BC_Fire_sturgia_2_Answer}Good enough that no man with a sound net need go hungry.");
                case "spc_wanderer_sturgia_3": return new CampExchange(
                    "{=BC_Fire_sturgia_3_Tell}I've asked myself a hundred times what I'd have done had I been at the emperor's door that night. It's the days after that I ought to think on. A guard with no emperor left to guard, and a city crying out for help.",
                    "{=BC_Fire_sturgia_3_Kind}There were still people to protect. Remember them next time.",
                    "{=BC_Fire_sturgia_3_Glad}That's the oath I'd swear again, if I could.",
                    "{=BC_Fire_sturgia_3_Hear}I doubt any two men remember those days alike.",
                    "{=BC_Fire_sturgia_3_Blunt}A dead master owes no wages. I'd have taken my share.",
                    "{=BC_Fire_sturgia_3_Hurt}That's just what some of the lads said. I can still hear them.",
                    "{=BC_Fire_sturgia_3_Answer}Even the ones who stood the same watch tell it differently now.");
                case "spc_wanderer_sturgia_4": return new CampExchange(
                    "{=BC_Fire_sturgia_4_Tell}I work out the blood money every spring. Three lives. I can reckon it in cattle, silver, even lengths of good cloth. Then I try to picture myself walking past their doors on the way to my field.",
                    "{=BC_Fire_sturgia_4_Kind}Start with one door. A widow could use that silver now.",
                    "{=BC_Fire_sturgia_4_Glad}One door. That's a thing I could do.",
                    "{=BC_Fire_sturgia_4_Hear}Do the elders still set the price?",
                    "{=BC_Fire_sturgia_4_Blunt}Keep your money. You've sent enough men to join them since.",
                    "{=BC_Fire_sturgia_4_Hurt}You think that makes the first three easier?",
                    "{=BC_Fire_sturgia_4_Answer}They reckon it up each year. I hear the price of a good cow has risen again.");
                case "spc_wanderer_sturgia_5": return new CampExchange(
                    "{=BC_Fire_sturgia_5_Tell}I once stood champion for a man who'd stolen a hive. Won him his case, too. That winter he sent me a crock of honey. I spent a long while looking at it, Captain.",
                    "{=BC_Fire_sturgia_5_Kind}Did you at least save the other fellow a spoonful?",
                    "{=BC_Fire_sturgia_5_Glad}Half the crock! And a fine black eye, which he'd had already.",
                    "{=BC_Fire_sturgia_5_Hear}Hard to tell one man's honey from another's.",
                    "{=BC_Fire_sturgia_5_Blunt}A hired sword ought to leave justice to better men.",
                    "{=BC_Fire_sturgia_5_Hurt}Better men keep hiring me.",
                    "{=BC_Fire_sturgia_5_Answer}That's what the fellow who hired me said.");
                case "spc_wanderer_sturgia_6": return new CampExchange(
                    "{=BC_Fire_sturgia_6_Tell}I can read a trail in broken twigs, yet for years I couldn't tell whether a certain lass wanted me or the price of a wedding feast. How do you know when someone wants your company?",
                    "{=BC_Fire_sturgia_6_Kind}See who still sits beside you when the jug's empty.",
                    "{=BC_Fire_sturgia_6_Glad}Well, ours has been empty a fair while now.",
                    "{=BC_Fire_sturgia_6_Hear}Sometimes you have to ask.",
                    "{=BC_Fire_sturgia_6_Blunt}Bring a full purse and it hardly matters.",
                    "{=BC_Fire_sturgia_6_Hurt}I'd best ask someone who knows the difference.",
                    "{=BC_Fire_sturgia_6_Answer}I'd sooner walk barefoot through brambles. But you may be right.");
                case "spc_wanderer_sturgia_7": return new CampExchange(
                    "{=BC_Fire_sturgia_7_Tell}Father taught me to draw a tower before I could write my name. If ever I build one, I'll carve my mark over the gate. The very mark on my shoulder that frightened my kin so.",
                    "{=BC_Fire_sturgia_7_Kind}Make it big enough for them to see from the road.",
                    "{=BC_Fire_sturgia_7_Glad}I shall. In white stone against the black.",
                    "{=BC_Fire_sturgia_7_Hear}Where would you set the tower?",
                    "{=BC_Fire_sturgia_7_Blunt}Why invite ill fortune into a good stronghold?",
                    "{=BC_Fire_sturgia_7_Hurt}You'd have found a warm welcome at my uncle's.",
                    "{=BC_Fire_sturgia_7_Answer}High enough that I could see the first dust of riders a day away.");
                case "spc_wanderer_sturgia_8": return new CampExchange(
                    "{=BC_Fire_sturgia_8_Tell}As a girl I knew a dozen songs of shield-maidens. I knew whom they slew and where they fell. Never once did I wonder who fed them. Tell me, Captain, is there honour in a sword that must be bought?",
                    "{=BC_Fire_sturgia_8_Kind}I pay you for your sword. The honour with which you wield it is your own.",
                    "{=BC_Fire_sturgia_8_Glad}Ha! I'll remember that. Those songs might have spared a verse for the likes of us.",
                    "{=BC_Fire_sturgia_8_Hear}I've known good and wicked folk who fought for nothing.",
                    "{=BC_Fire_sturgia_8_Blunt}Honour is a pretty word for those who can afford it. We deal in killing.",
                    "{=BC_Fire_sturgia_8_Hurt}Aye. I suppose I ought to have known better than to ask.",
                    "{=BC_Fire_sturgia_8_Answer}Aye. I've met a few of both sorts myself.");
                case "spc_wanderer_sturgia_9": return new CampExchange(
                    "{=BC_Fire_sturgia_9_Tell}When a man gets drunk and starts a fight they tell the tale for weeks. When I get him home in one piece and take his watch, no one remembers by morning. Do you, Captain?",
                    "{=BC_Fire_sturgia_9_Kind}I know whose watch I can sleep through.",
                    "{=BC_Fire_sturgia_9_Glad}Good. That's all I wanted to hear.",
                    "{=BC_Fire_sturgia_9_Hear}The man on the next watch might remember.",
                    "{=BC_Fire_sturgia_9_Blunt}I pay you to turn up sober. What more do you want?",
                    "{=BC_Fire_sturgia_9_Hurt}Little enough, apparently.",
                    "{=BC_Fire_sturgia_9_Answer}He'd have to be awake when I went to fetch him.");
                case "spc_wanderer_battania_0": return new CampExchange(
                    "{=BC_Fire_battania_0_Tell}When I first knocked on a rich man's door in my old dress, his servants laughed. When I came back in fine cloth, they let me lay hands on his child. Same hands, mind. What would you have done?",
                    "{=BC_Fire_battania_0_Kind}Asked the poor folk you'd already cured.",
                    "{=BC_Fire_battania_0_Glad}And they'd have told you my mother was better. They'd be right.",
                    "{=BC_Fire_battania_0_Hear}I'd have asked what a visit cost.",
                    "{=BC_Fire_battania_0_Blunt}I'd have sent you round to the kitchen door.",
                    "{=BC_Fire_battania_0_Hurt}Then I hope your cook knows something of fevers.",
                    "{=BC_Fire_battania_0_Answer}Quite right too. A cure's little comfort if you have to sell the bed from under the patient.");
                case "spc_wanderer_battania_1": return new CampExchange(
                    "{=BC_Fire_battania_1_Tell}If I had my hall again I know just where I'd hang the first head. Above the lintel, low enough for tall guests to brush noses with it. Would you come and drink with me then?",
                    "{=BC_Fire_battania_1_Kind}Gladly. Give me a seat where I can watch them come in.",
                    "{=BC_Fire_battania_1_Glad}Beside me at the high table, then!",
                    "{=BC_Fire_battania_1_Hear}How high is this lintel to be?",
                    "{=BC_Fire_battania_1_Blunt}I'd sooner drink in a charnel house.",
                    "{=BC_Fire_battania_1_Hurt}The company there would suit you.",
                    "{=BC_Fire_battania_1_Answer}Take your measure on the way in and I'll tell the builder to allow a hand less.");
                case "spc_wanderer_battania_2": return new CampExchange(
                    "{=BC_Fire_battania_2_Tell}My father was called Cynan the Brave. At that ford I kept thinking how pleased he'd be, right up until I saw the faces of our kin. Would he have been prouder had I stepped aside?",
                    "{=BC_Fire_battania_2_Kind}You held the ford and walked away from a blood feud. Both took courage.",
                    "{=BC_Fire_battania_2_Glad}I hope he'd have seen it so. He was a hard man to please.",
                    "{=BC_Fire_battania_2_Hear}Only those who knew him could say.",
                    "{=BC_Fire_battania_2_Blunt}A famous name is a poor excuse for spilling kin's blood.",
                    "{=BC_Fire_battania_2_Hurt}And a poor reason to let them spill mine.",
                    "{=BC_Fire_battania_2_Answer}There are precious few of them left who'll speak to me.");
                case "spc_wanderer_battania_3": return new CampExchange(
                    "{=BC_Fire_battania_3_Tell}It's twenty years of imperial drill I hear in my head when arrows start falling. Still, I count the beats in the tongue my mother taught me. Which side of me do you reckon keeps me alive?",
                    "{=BC_Fire_battania_3_Kind}The one with sense enough to learn from both.",
                    "{=BC_Fire_battania_3_Glad}Ha! Now if only I could drill a few chiefs.",
                    "{=BC_Fire_battania_3_Hear}Whichever one gets your shield up first.",
                    "{=BC_Fire_battania_3_Blunt}Twenty years in a legion and still a wild hillman underneath.",
                    "{=BC_Fire_battania_3_Hurt}You sound just like my first centurion.",
                    "{=BC_Fire_battania_3_Answer}In that case it's my mother's voice, for certain.");
                case "spc_wanderer_battania_4": return new CampExchange(
                    "{=BC_Fire_battania_4_Tell}Sometimes I fancy riding back to the old lord's stable. I'd put a fine saddle on a goat and lead it up to his door. Remember what he offered me in place of my first horse?",
                    "{=BC_Fire_battania_4_Kind}Give him the goat. Keep your word better than he kept his.",
                    "{=BC_Fire_battania_4_Glad}With a ribbon round its neck. I'd pay to see his face.",
                    "{=BC_Fire_battania_4_Hear}Can a goat be taught to take a bit?",
                    "{=BC_Fire_battania_4_Blunt}You stole a horse. I'd say you owe him rather more.",
                    "{=BC_Fire_battania_4_Hurt}Then you can carry him the difference.",
                    "{=BC_Fire_battania_4_Answer}With enough patience, perhaps. I doubt the saddle would stay put.");
                case "spc_wanderer_battania_5": return new CampExchange(
                    "{=BC_Fire_battania_5_Tell}I can make a fire in the wet and find supper in a bare wood. Would you believe the first thing I'd teach a lad going out with a pack of his fellows is how to bind a cut?",
                    "{=BC_Fire_battania_5_Kind}Show our youngsters too. One pair of hands might have saved that boy.",
                    "{=BC_Fire_battania_5_Glad}I'd like that. I'll start with how to press the cloth down hard.",
                    "{=BC_Fire_battania_5_Hear}A useful thing on a long march.",
                    "{=BC_Fire_battania_5_Blunt}Better teach them where to put a knife so there's no need of a bandage.",
                    "{=BC_Fire_battania_5_Hurt}I was a boy with a knife once. I know how that ends.",
                    "{=BC_Fire_battania_5_Answer}Aye. A day's march can be a long time to bleed.");
                case "spc_wanderer_battania_6": return new CampExchange(
                    "{=BC_Fire_battania_6_Tell}I've told the tale of that hanging a hundred times. Always gets a laugh when I get to my escape. Some nights I'd rather someone asked me about poor Aed.",
                    "{=BC_Fire_battania_6_Kind}What was he like, before it all went wrong?",
                    "{=BC_Fire_battania_6_Glad}Gods, he could sing. Knew every verse of the miller's wedding, even the foul ones.",
                    "{=BC_Fire_battania_6_Hear}I remember the name.",
                    "{=BC_Fire_battania_6_Blunt}Leave the dead out of it. You'll spoil a good tale.",
                    "{=BC_Fire_battania_6_Hurt}Well, I wouldn't want to spoil your evening.",
                    "{=BC_Fire_battania_6_Answer}Then that's two of us here who do.");
                case "spc_wanderer_battania_7": return new CampExchange(
                    "{=BC_Fire_battania_7_Tell}I used to give every cow a name. When I had to leave home I worried who'd take them up the hill. Ridiculous, with all the things I had to fear. Do you ever miss an ordinary day's work?",
                    "{=BC_Fire_battania_7_Kind}Aye. You knew at dusk if you'd brought everyone home.",
                    "{=BC_Fire_battania_7_Glad}That's just it. Even the stubborn old red one.",
                    "{=BC_Fire_battania_7_Hear}The hills look peaceful from down here.",
                    "{=BC_Fire_battania_7_Blunt}You had a knife and a quick hand. You were wasted on a hillside.",
                    "{=BC_Fire_battania_7_Hurt}I was happy there, Captain.",
                    "{=BC_Fire_battania_7_Answer}They were, most days. I'd sing to hear my own voice come back off the rocks.");
                case "spc_wanderer_battania_8": return new CampExchange(
                    "{=BC_Fire_battania_8_Tell}Three men, Captain. A spear, a fever, a fall from a horse. Sometimes I think the woman with the Sight did me one great wrong. Without her words I'd have grieved for them and been done. Now I count.",
                    "{=BC_Fire_battania_8_Kind}Tell me their names instead. I'd like to hear what you loved about them.",
                    "{=BC_Fire_battania_8_Glad}Their names. Aye, I can give you those.",
                    "{=BC_Fire_battania_8_Hear}Did you ever meet that woman again?",
                    "{=BC_Fire_battania_8_Blunt}Three is enough for me. I'd heed the warning.",
                    "{=BC_Fire_battania_8_Hurt}I do. Every day.",
                    "{=BC_Fire_battania_8_Answer}No. I've thought of looking for her. Then I wonder what else she might see.");
                case "spc_wanderer_battania_9": return new CampExchange(
                    "{=BC_Fire_battania_9_Tell}My uncle could tell you the descent of every cow in his herd. Now that he's gone, the only one left to recite it is the woman who sold every beast she took. A queer inheritance, eh?",
                    "{=BC_Fire_battania_9_Kind}A herd can be bought. It takes a lifetime to know what he taught you.",
                    "{=BC_Fire_battania_9_Glad}I can still pick a sound calf at fifty paces. Perhaps I'll buy one.",
                    "{=BC_Fire_battania_9_Hear}How far back could he go?",
                    "{=BC_Fire_battania_9_Blunt}Silver spends better than a dead man's tales.",
                    "{=BC_Fire_battania_9_Hurt}I've plenty of tales I'd not sell you.",
                    "{=BC_Fire_battania_9_Answer}Three generations without pausing. Four if you'd filled his cup.");
                case "spc_wanderer_vlandia_0": return new CampExchange(
                    "{=BC_Fire_vlandia_0_Tell}At the monastery we said prayers for the king's health every dawn. Last night a fellow with a bad tooth slept for the first time in days after I pulled it. I wonder which service the heavens set the greater store by.",
                    "{=BC_Fire_vlandia_0_Kind}Ask the fellow with the tooth. He may have been praying for you.",
                    "{=BC_Fire_vlandia_0_Glad}An answer to a prayer! Wait till I tell my old brothers.",
                    "{=BC_Fire_vlandia_0_Hear}I should think a king gets toothache too.",
                    "{=BC_Fire_vlandia_0_Blunt}A king's little finger is worth a whole mouthful of his teeth.",
                    "{=BC_Fire_vlandia_0_Hurt}Then I pray his finger never needs pulling.",
                    "{=BC_Fire_vlandia_0_Answer}And no doubt he has a man whose sole duty is to pray for that tooth.");
                case "spc_wanderer_vlandia_1": return new CampExchange(
                    "{=BC_Fire_vlandia_1_Tell}I can bear a scar. I can bear defeat. What still galls me is that some greybeard thought the second rank good enough for my father's son. When next the horns sound, how shall I earn the first?",
                    "{=BC_Fire_vlandia_1_Kind}Bring the second rank home with you, and they'll ask to follow you in the first.",
                    "{=BC_Fire_vlandia_1_Glad}By my spurs, there's glory enough in that!",
                    "{=BC_Fire_vlandia_1_Hear}We'll see how many horses we have that morning.",
                    "{=BC_Fire_vlandia_1_Blunt}You might begin by finding a more illustrious father.",
                    "{=BC_Fire_vlandia_1_Hurt}Take care, Captain. He is not here to answer you.",
                    "{=BC_Fire_vlandia_1_Answer}One will suffice, provided I have my pick.");
                case "spc_wanderer_vlandia_2": return new CampExchange(
                    "{=BC_Fire_vlandia_2_Tell}When I volunteered to stay behind I thought there was no one to mourn me. It made the choice an easy one. Of late I've come to wonder whether I'd be quite so quick to offer.",
                    "{=BC_Fire_vlandia_2_Kind}Good. I'd miss you, and I want you back.",
                    "{=BC_Fire_vlandia_2_Glad}I had rather hoped you'd say that. It seems I have something to lose.",
                    "{=BC_Fire_vlandia_2_Hear}No one knows until the hour comes.",
                    "{=BC_Fire_vlandia_2_Blunt}I hope I can still count on you to be the last man out.",
                    "{=BC_Fire_vlandia_2_Hurt}Aye. There's always a use for a man without kin.",
                    "{=BC_Fire_vlandia_2_Answer}So I thought the first time. There was precious little time to think when it came.");
                case "spc_wanderer_vlandia_3": return new CampExchange(
                    "{=BC_Fire_vlandia_3_Tell}If the worst man in your company fell wounded, would you go back for him? Even knowing what he'd do to the folk of the next village? I've spent a good many nights trying to answer that.",
                    "{=BC_Fire_vlandia_3_Kind}I'd carry him back to face the people he'd wronged.",
                    "{=BC_Fire_vlandia_3_Glad}I'd never thought of bringing him back for that.",
                    "{=BC_Fire_vlandia_3_Hear}I pray I'm never faced with the choice.",
                    "{=BC_Fire_vlandia_3_Blunt}What he does in a village is no affair of mine so long as he fights.",
                    "{=BC_Fire_vlandia_3_Hurt}So my old comrades would have it.",
                    "{=BC_Fire_vlandia_3_Answer}So do I. It comes upon you quicker than you'd think.");
                case "spc_wanderer_vlandia_4": return new CampExchange(
                    "{=BC_Fire_vlandia_4_Tell}The first time a lord paid me for a name, I thought how little he knew of his own streets. Now I wonder how much you know of the talk round our fires. Would you pay to hear it?",
                    "{=BC_Fire_vlandia_4_Kind}I'd sooner hear what you think than who said what.",
                    "{=BC_Fire_vlandia_4_Glad}That's a little dearer, mind. But for you I'll make an exception.",
                    "{=BC_Fire_vlandia_4_Hear}How much do they say I can afford?",
                    "{=BC_Fire_vlandia_4_Blunt}I'd pay well to know who speaks ill of me. Start with your friends.",
                    "{=BC_Fire_vlandia_4_Hurt}Ah. And whose purse do you suppose will buy your name?",
                    "{=BC_Fire_vlandia_4_Answer}That depends on whether we're speaking of your purse or your patience.");
                case "spc_wanderer_vlandia_5": return new CampExchange(
                    "{=BC_Fire_vlandia_5_Tell}Sometimes when we pass a wharf I catch myself weighing up every length of chain. I can picture the men who drowned my brother as plain as I see you. His face is getting harder to recall.",
                    "{=BC_Fire_vlandia_5_Kind}Tell me something you used to do together. Start there.",
                    "{=BC_Fire_vlandia_5_Glad}We used to race each other up the rigging. He always let me win the first climb.",
                    "{=BC_Fire_vlandia_5_Hear}I can give you a little time alone.",
                    "{=BC_Fire_vlandia_5_Blunt}Keep their faces clear. His won't help you kill them.",
                    "{=BC_Fire_vlandia_5_Hurt}I wanted to remember him alive for a moment.",
                    "{=BC_Fire_vlandia_5_Answer}Thank you. I'll walk a little way with the baggage.");
                case "spc_wanderer_vlandia_6": return new CampExchange(
                    "{=BC_Fire_vlandia_6_Tell}Father took us up into the snow so he'd never have to take his cap off to another man. I doff mine to you often enough. Sometimes I wonder what he'd say if he saw me.",
                    "{=BC_Fire_vlandia_6_Kind}Tell him you can put it back on and ride away whenever you please.",
                    "{=BC_Fire_vlandia_6_Glad}Aye. I think he'd understand that much.",
                    "{=BC_Fire_vlandia_6_Hear}It gets cold up there without a cap.",
                    "{=BC_Fire_vlandia_6_Blunt}Tell him his child learnt obedience at last.",
                    "{=BC_Fire_vlandia_6_Hurt}He'd sooner have left me up there.",
                    "{=BC_Fire_vlandia_6_Answer}Cold enough to teach a man to choose his quarrels.");
                case "spc_wanderer_vlandia_7": return new CampExchange(
                    "{=BC_Fire_vlandia_7_Tell}Near Usanc a tenant owes a third of his crop. I've seen a landlord take more and a robber take the lot, both swearing it was their due. If you held that land, who'd measure the grain?",
                    "{=BC_Fire_vlandia_7_Kind}One measure, in the open, with both men watching.",
                    "{=BC_Fire_vlandia_7_Glad}My cousin would have liked that. He died for wanting much the same.",
                    "{=BC_Fire_vlandia_7_Hear}I'd have to see the land first.",
                    "{=BC_Fire_vlandia_7_Blunt}The man who owns the field owns the grain.",
                    "{=BC_Fire_vlandia_7_Hurt}Then I know which side of your gate I'd be standing on.",
                    "{=BC_Fire_vlandia_7_Answer}Look for the field with the old pear tree. That was ours.");
                case "spc_wanderer_vlandia_8": return new CampExchange(
                    "{=BC_Fire_vlandia_8_Tell}When I set up a forge again I want it down a narrow lane, too narrow for a rider to come thundering through. A poor spot for a smith, you'll say. I've seen enough of what a horse can do in a crowded street.",
                    "{=BC_Fire_vlandia_8_Kind}Put a rail across the entrance. Let the riders come to you on foot.",
                    "{=BC_Fire_vlandia_8_Glad}A rail. I could forge one myself. Funny I never thought of that.",
                    "{=BC_Fire_vlandia_8_Hear}You'll want water close by too.",
                    "{=BC_Fire_vlandia_8_Blunt}You threw away a good shop over a stranger's child. Don't throw away another.",
                    "{=BC_Fire_vlandia_8_Hurt}I'd do it again, Captain. Every time.",
                    "{=BC_Fire_vlandia_8_Answer}A good well and a neighbour who doesn't mind being woken before dawn.");
                case "spc_wanderer_vlandia_9": return new CampExchange(
                    "{=BC_Fire_vlandia_9_Tell}When I was little I thought a fine death in a brawl was the best end a person could hope for. Now I fancy growing old with a loaf, a jug and a jar of anchovy sauce. Am I losing my nerve?",
                    "{=BC_Fire_vlandia_9_Kind}It takes nerve to grow old in our trade. Save a place at the table for me.",
                    "{=BC_Fire_vlandia_9_Glad}Bring your own sauce. I'm not sharing mine.",
                    "{=BC_Fire_vlandia_9_Hear}Depends what sort of wine you mean.",
                    "{=BC_Fire_vlandia_9_Blunt}I hired the fighter. Spare me the housewife.",
                    "{=BC_Fire_vlandia_9_Hurt}You may yet find out how hard a housewife hits.",
                    "{=BC_Fire_vlandia_9_Answer}The sort you pour from a bottle, for a start.");
                case "spc_wanderer_vlandia_10": return new CampExchange(
                    "{=BC_Fire_vlandia_10_Tell}Da could tell a crooked wheel by the sound it made halfway down a street. I've caught myself listening for it in the baggage train. Sometimes I think I'll hear him curse a moment before I do.",
                    "{=BC_Fire_vlandia_10_Kind}Teach one of the lads to hear it too. Give him your father's curses while you're at it.",
                    "{=BC_Fire_vlandia_10_Glad}That'll take a while. Da knew some splendid ones.",
                    "{=BC_Fire_vlandia_10_Hear}Which cart makes the worst racket?",
                    "{=BC_Fire_vlandia_10_Blunt}Keep your mind on the engines. Any fool can mend a wheel.",
                    "{=BC_Fire_vlandia_10_Hurt}Give the next broken one to a fool, then.",
                    "{=BC_Fire_vlandia_10_Answer}The one that goes quiet on a bend. That axle wants seeing to.");
                case "spc_wanderer_vlandia_11": return new CampExchange(
                    "{=BC_Fire_vlandia_11_Tell}In the Company of the Boar I learnt to mend a man's mail while wondering if he'd stick a bolt in my back. If I ever have that fear here, would you hear me before one of us gets to a ladder?",
                    "{=BC_Fire_vlandia_11_Kind}Come straight to me. I'll hear you both with your weapons put aside.",
                    "{=BC_Fire_vlandia_11_Glad}That's all I ever wanted of a captain.",
                    "{=BC_Fire_vlandia_11_Hear}Is there someone you have in mind?",
                    "{=BC_Fire_vlandia_11_Blunt}Settle it as you did last time. Just see no one looks up.",
                    "{=BC_Fire_vlandia_11_Hurt}I came here to be done with that.",
                    "{=BC_Fire_vlandia_11_Answer}No. I'd just as soon settle the matter while I can say that.");
                case "spc_wanderer_vlandia_12": return new CampExchange(
                    "{=BC_Fire_vlandia_12_Tell}I can follow a man's tracks a week and never think of his face. It's when he puts his hands up that I see it. The ones I tracked for my old lord thought they'd be spared. What does surrender buy a man here?",
                    "{=BC_Fire_vlandia_12_Kind}My protection while he's in my keeping.",
                    "{=BC_Fire_vlandia_12_Glad}Then I'll have no fear of calling on a man to yield.",
                    "{=BC_Fire_vlandia_12_Hear}That depends on what he's done.",
                    "{=BC_Fire_vlandia_12_Blunt}Whatever his kin can afford to pay, if they're quick.",
                    "{=BC_Fire_vlandia_12_Hurt}I'll think twice before I lead you to another trail.",
                    "{=BC_Fire_vlandia_12_Answer}Then I'd best ask before I give him my word.");
                case "spc_wanderer_aserai_0": return new CampExchange(
                    "{=BC_Fire_aserai_0_Tell}My master judged disputes in a cool courtyard. I learnt medicine in the belly of a stinking ship. Yet when a sailor put his feverish child in my arms he didn't ask whose son I was. Strange that I miss that part of the sea.",
                    "{=BC_Fire_aserai_0_Kind}Nor would I ask for a pedigree when I could have your hands.",
                    "{=BC_Fire_aserai_0_Glad}You have them, Captain. Preferably on dry land.",
                    "{=BC_Fire_aserai_0_Hear}Does the smell ever leave your clothes?",
                    "{=BC_Fire_aserai_0_Blunt}A fine physician should still have a name worth hearing.",
                    "{=BC_Fire_aserai_0_Hurt}Then pray your next fever waits for one.",
                    "{=BC_Fire_aserai_0_Answer}Only when you burn them. Even then I have my doubts.");
                case "spc_wanderer_aserai_1": return new CampExchange(
                    "{=BC_Fire_aserai_1_Tell}I have told you who begat my father, and his father before him. I haven't told you why I repeat their names. When no one will give a man his proper place, he must at least keep a place for the dead.",
                    "{=BC_Fire_aserai_1_Kind}Aytham, son of Thamuq, son of Munbilas. You see, I was listening.",
                    "{=BC_Fire_aserai_1_Glad}The elder son! You remember! Come, there is a matter of his mother's line...",
                    "{=BC_Fire_aserai_1_Hear}How far back can you reckon them?",
                    "{=BC_Fire_aserai_1_Blunt}I pay one man's wages. The rest may stay buried.",
                    "{=BC_Fire_aserai_1_Hurt}Some of them kept better company than I.",
                    "{=BC_Fire_aserai_1_Answer}On my father's side? How long is it till we halt?");
                case "spc_wanderer_aserai_2": return new CampExchange(
                    "{=BC_Fire_aserai_2_Tell}I've been composing a verse or two about our exploits. There's a difficulty. By the time I've given you your due there's scarcely room for my name. What would you have me do?",
                    "{=BC_Fire_aserai_2_Kind}Begin with your own name. I'll have a song of my own soon enough.",
                    "{=BC_Fire_aserai_2_Glad}A generous patron! I can work that into the second verse.",
                    "{=BC_Fire_aserai_2_Hear}You might have to hire a better poet.",
                    "{=BC_Fire_aserai_2_Blunt}Leave it out. Men pay to hear of captains.",
                    "{=BC_Fire_aserai_2_Hurt}So they told me under the Sultan's banner.",
                    "{=BC_Fire_aserai_2_Answer}A better poet would want paying before he heard the tale.");
                case "spc_wanderer_aserai_3": return new CampExchange(
                    "{=BC_Fire_aserai_3_Tell}A man can refuse to draw against me and hide behind three servants. It has happened. Tell me honestly, if I stood before you alone and called you out, what would you do?",
                    "{=BC_Fire_aserai_3_Kind}Hear your grievance. If you still wanted steel, I'd give you mine in person.",
                    "{=BC_Fire_aserai_3_Glad}Well spoken. I'd rather keep you as a friend.",
                    "{=BC_Fire_aserai_3_Hear}I'd want to know what we'd quarrelled over.",
                    "{=BC_Fire_aserai_3_Blunt}I'd set six men on you. Three sounds rather chancy.",
                    "{=BC_Fire_aserai_3_Hurt}A prudent answer. Now I know the worth of your word.",
                    "{=BC_Fire_aserai_3_Answer}A fair question. Better to settle that before we measure the ground.");
                case "spc_wanderer_aserai_4": return new CampExchange(
                    "{=BC_Fire_aserai_4_Tell}In my old alley every man with a stick called himself a protector. My father had his reasons. So did I. How do you tell when the man at the gate has become the very thing he's meant to keep out?",
                    "{=BC_Fire_aserai_4_Kind}Watch the faces of the people when he comes to collect his due.",
                    "{=BC_Fire_aserai_4_Glad}Aye. Children are the first to give it away.",
                    "{=BC_Fire_aserai_4_Hear}I'd ask the folk either side of the gate.",
                    "{=BC_Fire_aserai_4_Blunt}As long as he pays me my share, I don't ask.",
                    "{=BC_Fire_aserai_4_Hurt}I've moved my family once over just such an answer.",
                    "{=BC_Fire_aserai_4_Answer}Ask them separately. A man will praise a guard who can hear him.");
                case "spc_wanderer_aserai_5": return new CampExchange(
                    "{=BC_Fire_aserai_5_Tell}A fellow asked me after supper whether the faces of the men I've killed ever trouble my sleep. I told him I sleep like a babe. He moved his blanket. Would you have had me lie?",
                    "{=BC_Fire_aserai_5_Kind}No. I'd rather know exactly who stands beside me.",
                    "{=BC_Fire_aserai_5_Glad}Then put your blanket where you please. I'll take first watch.",
                    "{=BC_Fire_aserai_5_Hear}Perhaps he just wanted a warmer spot.",
                    "{=BC_Fire_aserai_5_Blunt}I would have you feel a little shame for once.",
                    "{=BC_Fire_aserai_5_Hurt}You knew what I was when you hired me.",
                    "{=BC_Fire_aserai_5_Answer}He found one a good thirty paces away.");
                case "spc_wanderer_aserai_6": return new CampExchange(
                    "{=BC_Fire_aserai_6_Tell}A stranger once offered me gold for the way to a hidden spring. I took him there blindfolded and gave him his fill. He called me a thief. Tell me, whose water was I selling?",
                    "{=BC_Fire_aserai_6_Kind}None of it. He paid for your footsteps, and the next traveller will still find water.",
                    "{=BC_Fire_aserai_6_Glad}You have the beginnings of wisdom, Captain. Now learn to read the sand.",
                    "{=BC_Fire_aserai_6_Hear}How did he find his way back?",
                    "{=BC_Fire_aserai_6_Blunt}Take his gold and sell him the spring next time.",
                    "{=BC_Fire_aserai_6_Hurt}Even a rich man must drink tomorrow.",
                    "{=BC_Fire_aserai_6_Answer}The way he came, with my hand on his sleeve. Would you have had me leave him there?");
                case "spc_wanderer_aserai_7": return new CampExchange(
                    "{=BC_Fire_aserai_7_Tell}When my kin were mocked for letting women fight, the men drew blades to defend our honour. Two feuds came of it. I sometimes wonder whether to send home word of what I do here.",
                    "{=BC_Fire_aserai_7_Kind}Send the tale in your own name. Let them learn to boast of you.",
                    "{=BC_Fire_aserai_7_Glad}I'll give them something worth boasting of first.",
                    "{=BC_Fire_aserai_7_Hear}Who carries letters that far south?",
                    "{=BC_Fire_aserai_7_Blunt}Best keep quiet. Your brothers have enough to live down.",
                    "{=BC_Fire_aserai_7_Hurt}You sound very like the men who started it.",
                    "{=BC_Fire_aserai_7_Answer}The salt merchants, if you know which wells they mean to visit.");
                case "spc_wanderer_aserai_8": return new CampExchange(
                    "{=BC_Fire_aserai_8_Tell}I caught myself smelling a pinch of pepper at supper and reckoning the price of a whole warehouse. One lamp in the straw took my fortune. Do you think I'd be a fool to buy pepper again?",
                    "{=BC_Fire_aserai_8_Kind}I'd put it in two warehouses. And pay for better lamps.",
                    "{=BC_Fire_aserai_8_Glad}Three warehouses, Captain. I've had a long time to think about it.",
                    "{=BC_Fire_aserai_8_Hear}What price did you reckon?",
                    "{=BC_Fire_aserai_8_Blunt}Your brothers were right. Leave trade to men.",
                    "{=BC_Fire_aserai_8_Hurt}A man left the lamp burning.",
                    "{=BC_Fire_aserai_8_Answer}Twice what I'd have paid before the fire. Isn't that always the way?");
                case "spc_wanderer_aserai_9": return new CampExchange(
                    "{=BC_Fire_aserai_9_Tell}When I see a child working a crowd I watch where the purse goes next. In our alley the big man took his cut even from my mother. If a child lifted your purse, who would you look for?",
                    "{=BC_Fire_aserai_9_Kind}The one waiting at the corner with empty hands.",
                    "{=BC_Fire_aserai_9_Glad}You'd have lasted longer in our alley than I thought.",
                    "{=BC_Fire_aserai_9_Hear}I'd count the coins before I did anything else.",
                    "{=BC_Fire_aserai_9_Blunt}The child. Make an example of one and the rest learn.",
                    "{=BC_Fire_aserai_9_Hurt}They learn to run faster. That's all.",
                    "{=BC_Fire_aserai_9_Answer}Then you'd need to catch the child first. Good luck to you.");
                case "spc_wanderer_aserai_10": return new CampExchange(
                    "{=BC_Fire_aserai_10_Tell}My father weighed the rulings of dead judges. I weigh stones for throwing over walls. Yet the drawing I'm proudest of is the one the emir laughed at. I'd give a great deal to build something people wanted to keep.",
                    "{=BC_Fire_aserai_10_Kind}Show me the drawing. Let's see what the emir missed.",
                    "{=BC_Fire_aserai_10_Glad}Give me a stick and a patch of level ground. I'll show you now.",
                    "{=BC_Fire_aserai_10_Hear}Do you still carry it with you?",
                    "{=BC_Fire_aserai_10_Blunt}The emir knew what he needed. So do I.",
                    "{=BC_Fire_aserai_10_Hurt}Very well. More stones.",
                    "{=BC_Fire_aserai_10_Answer}In my head. I've drawn it often enough to know every span.");
                case "spc_wanderer_khuzait_0": return new CampExchange(
                    "{=BC_Fire_khuzait_0_Tell}Father learnt his trade from prisoners. All those clever engines, and I don't know the name of a single man who taught him. If ever I take an apprentice, what ought I to tell him?",
                    "{=BC_Fire_khuzait_0_Kind}Tell him how the men behind the walls taught us to bring them down.",
                    "{=BC_Fire_khuzait_0_Glad}A fine first lesson in respect for an enemy.",
                    "{=BC_Fire_khuzait_0_Hear}Begin with a small engine. Let him see how it works.",
                    "{=BC_Fire_khuzait_0_Blunt}Tell him the khan invented it all. That's what he'll want to hear.",
                    "{=BC_Fire_khuzait_0_Hurt}I hope you never have occasion to teach my trade.",
                    "{=BC_Fire_khuzait_0_Answer}My father began with a spoon and a date stone. My mother put an end to that lesson.");
                case "spc_wanderer_khuzait_1": return new CampExchange(
                    "{=BC_Fire_khuzait_1_Tell}My brothers made peace with the kin of the fellow I struck dead. I still dream of riding home and finding them saddled, ready to stand by me after all. How far would you go for one of your own?",
                    "{=BC_Fire_khuzait_1_Kind}I'd ride out to meet the accusers beside you. I'd expect you to answer them.",
                    "{=BC_Fire_khuzait_1_Glad}Beside me. That's all I ever asked of my brothers.",
                    "{=BC_Fire_khuzait_1_Hear}I'd need to hear both sides first.",
                    "{=BC_Fire_khuzait_1_Blunt}Over a drunken blow? I'd have tied you up and handed you over.",
                    "{=BC_Fire_khuzait_1_Hurt}Then I know how far your loyalty goes.",
                    "{=BC_Fire_khuzait_1_Answer}My brothers heard both. I suppose you know how much good that did me.");
                case "spc_wanderer_khuzait_2": return new CampExchange(
                    "{=BC_Fire_khuzait_2_Tell}Some days I think of the man who killed my father. If he'd been the one to walk away from the feud, as I did, I'd have called him a coward. How do you reckon he'll speak of me to his son?",
                    "{=BC_Fire_khuzait_2_Kind}Whatever he says, his son still has a father to tell him stories.",
                    "{=BC_Fire_khuzait_2_Glad}I hadn't thought of the boy. That's a comfort.",
                    "{=BC_Fire_khuzait_2_Hear}Perhaps he'll never speak of it.",
                    "{=BC_Fire_khuzait_2_Blunt}A son who leaves his father unavenged deserves no kinder name.",
                    "{=BC_Fire_khuzait_2_Hurt}I've heard that from my own mother. It hurt more then.",
                    "{=BC_Fire_khuzait_2_Answer}Perhaps. Silence is a rare thing in a family like mine.");
                case "spc_wanderer_khuzait_3": return new CampExchange(
                    "{=BC_Fire_khuzait_3_Tell}I've marched behind three khans and taken more walls than most riders have seen. Still, when the songs begin, it's always a man on a horse at the gate. Who do you see first, Captain?",
                    "{=BC_Fire_khuzait_3_Kind}The poor devil who had to climb up and open it for him.",
                    "{=BC_Fire_khuzait_3_Glad}Aye! Buy that fellow a pair of sound boots before the singer gets a coin.",
                    "{=BC_Fire_khuzait_3_Hear}Usually I'm watching the men on the wall.",
                    "{=BC_Fire_khuzait_3_Blunt}A man ought to buy himself a horse if he wants to be remembered.",
                    "{=BC_Fire_khuzait_3_Hurt}He ought to learn to climb if he wants to get inside.",
                    "{=BC_Fire_khuzait_3_Answer}Sensible. An ill time to take your eyes off them.");
                case "spc_wanderer_khuzait_4": return new CampExchange(
                    "{=BC_Fire_khuzait_4_Tell}I used to think our elders were cowards for accepting protection. Now when I look at a camp I find myself counting the very old and the little ones before I count the riders. Is that how it starts?",
                    "{=BC_Fire_khuzait_4_Kind}Aye. You begin to reckon what a victory might cost them.",
                    "{=BC_Fire_khuzait_4_Glad}Then perhaps I owe the old men an apology.",
                    "{=BC_Fire_khuzait_4_Hear}A camp tells you much if you take the time.",
                    "{=BC_Fire_khuzait_4_Blunt}That's how a free people learn to kneel.",
                    "{=BC_Fire_khuzait_4_Hurt}Easy to say when there's no one at your stirrup begging you to stay.",
                    "{=BC_Fire_khuzait_4_Answer}Aye. More than the men who ride out to speak for it.");
                case "spc_wanderer_khuzait_5": return new CampExchange(
                    "{=BC_Fire_khuzait_5_Tell}Father paid the guards regular as rent till the new captain doubled his tax. You know what came of that. I've a question for you. If a thief pays you to leave him be, which of you is the thief?",
                    "{=BC_Fire_khuzait_5_Kind}Both. Only one of you has to work for it.",
                    "{=BC_Fire_khuzait_5_Glad}Ha! Father would have had that cut on his grave.",
                    "{=BC_Fire_khuzait_5_Hear}That depends on who hears the case.",
                    "{=BC_Fire_khuzait_5_Blunt}The one who ends up on the rope.",
                    "{=BC_Fire_khuzait_5_Hurt}You'd have made a fine captain of the watch.",
                    "{=BC_Fire_khuzait_5_Answer}If it's the captain of the watch I'd want my father to have a good long start.");
                case "spc_wanderer_khuzait_6": return new CampExchange(
                    "{=BC_Fire_khuzait_6_Tell}The far grass looks free from a city wall. Then you remember the price of a flock. If I had the sheep tomorrow, I wonder how long before I'd be missing the alleys.",
                    "{=BC_Fire_khuzait_6_Kind}Take a friend from the alleys with you. The grass is a lonely place.",
                    "{=BC_Fire_khuzait_6_Glad}I know just who. Though I'd have to teach them which end to milk.",
                    "{=BC_Fire_khuzait_6_Hear}Would you know the way back to the old pastures?",
                    "{=BC_Fire_khuzait_6_Blunt}Without a flock you're a beggar in either place.",
                    "{=BC_Fire_khuzait_6_Hurt}A beggar who's earned every coin you've paid me.",
                    "{=BC_Fire_khuzait_6_Answer}I know the stars to follow. Whether I'd know the grass when I got there is another matter.");
                case "spc_wanderer_khuzait_7": return new CampExchange(
                    "{=BC_Fire_khuzait_7_Tell}I once heard two rich men arguing over what name to give me in the ring. Something out of an old imperial tale about wild women. Neither thought to ask mine. Why do you suppose I told you my own so readily?",
                    "{=BC_Fire_khuzait_7_Kind}Because here you can walk away when the bout is over.",
                    "{=BC_Fire_khuzait_7_Glad}And choose whether to fight at all. That's the part I like.",
                    "{=BC_Fire_khuzait_7_Hear}I thought it was a fair exchange for mine.",
                    "{=BC_Fire_khuzait_7_Blunt}A grander name might have earned you more silver.",
                    "{=BC_Fire_khuzait_7_Hurt}It would have earned them more silver.",
                    "{=BC_Fire_khuzait_7_Answer}A fair exchange. I hadn't had many of those.");
                case "spc_wanderer_khuzait_8": return new CampExchange(
                    "{=BC_Fire_khuzait_8_Tell}Mother could lie awake and count the flock by the sound of the bells. I used to laugh at her. Now, when a horse slips its tether in the dark, I'm on my feet before the watch. Funny what she left me.",
                    "{=BC_Fire_khuzait_8_Kind}She taught you to hear when something in your care is missing.",
                    "{=BC_Fire_khuzait_8_Glad}Aye. I'd like to have told her I was listening.",
                    "{=BC_Fire_khuzait_8_Hear}You'd make a good night watch.",
                    "{=BC_Fire_khuzait_8_Blunt}A pity she didn't hear the raiders.",
                    "{=BC_Fire_khuzait_8_Hurt}I won't speak of my mother with you again.",
                    "{=BC_Fire_khuzait_8_Answer}So long as no one hangs a bell on the cook's mule.");
                case "spc_wanderer_khuzait_9": return new CampExchange(
                    "{=BC_Fire_khuzait_9_Tell}I thought I'd buy Da a farm when I'd made my fortune. Now I picture him sitting at his gate, watching the caravans go by, and I wonder how long he'd last. Where would you settle an old guard?",
                    "{=BC_Fire_khuzait_9_Kind}At a good caravanserai, with a stool by the gate and a share of the takings.",
                    "{=BC_Fire_khuzait_9_Glad}Oh, he'd know every driver by name! And every trick with a set of scales.",
                    "{=BC_Fire_khuzait_9_Hear}Have you ever asked him?",
                    "{=BC_Fire_khuzait_9_Blunt}Find him a quiet corner and leave him there. He's had his turn.",
                    "{=BC_Fire_khuzait_9_Hurt}He never left me in a corner when I was a burden.",
                    "{=BC_Fire_khuzait_9_Answer}He'd say he wanted whatever cost the least. That's Da.");
                case "spc_wanderer_khuzait_10": return new CampExchange(
                    "{=BC_Fire_khuzait_10_Tell}I used to curse the horse that threw me when I rode off to find the Karakhuzaits. Lately I think he did me a kindness. Imagine me turning up among those riders, clinging to the mane with both hands.",
                    "{=BC_Fire_khuzait_10_Kind}You'd have learnt. You've got back up after worse falls.",
                    "{=BC_Fire_khuzait_10_Glad}True. And the next horse I take will know me first.",
                    "{=BC_Fire_khuzait_10_Hear}Did the master ever find out who took him?",
                    "{=BC_Fire_khuzait_10_Blunt}Even the horse knew you had no business among them.",
                    "{=BC_Fire_khuzait_10_Hurt}Then you and he can congratulate one another.",
                    "{=BC_Fire_khuzait_10_Answer}I never went back to ask. One of us had sense enough to stay away.");
                case "spc_wanderer_nord_0n": return new CampExchange(
                    "{=BC_Fire_nord_0_Tell}Mother said I'd own the finest ship afloat. I still see the first one burning, and the backs of the men I'd chosen to defend her. How do you choose a crew, Captain?",
                    "{=BC_Fire_nord_0_Kind}Watch who stays to haul a stranger's boat clear of the tide.",
                    "{=BC_Fire_nord_0_Glad}A better trial than the boasts I listened to over ale.",
                    "{=BC_Fire_nord_0_Hear}I'd ask a shipmaster I trusted.",
                    "{=BC_Fire_nord_0_Blunt}I'd begin by finding a captain who could keep a ship.",
                    "{=BC_Fire_nord_0_Hurt}I've told you of my worst day. I hope yours is kinder.",
                    "{=BC_Fire_nord_0_Answer}So would I, now. I was rather taken with a good singing voice in those days.");
                case "spc_wanderer_nord_1n": return new CampExchange(
                    "{=BC_Fire_nord_1_Tell}In Svalfjord you can hear the ice complain all night. Since my uncle drowned, it's the quiet just before the boat went under that I hear. Would you go out again, knowing the sound of it?",
                    "{=BC_Fire_nord_1_Kind}With someone I trusted at the oar beside me, aye.",
                    "{=BC_Fire_nord_1_Glad}I'd take the other oar for you.",
                    "{=BC_Fire_nord_1_Hear}I've never seen ice that thick.",
                    "{=BC_Fire_nord_1_Blunt}A man afraid of quiet had best stay ashore.",
                    "{=BC_Fire_nord_1_Hurt}I swam to shore once. I know the way.",
                    "{=BC_Fire_nord_1_Answer}Then I hope you see it from shore the first time.");
                case "spc_wanderer_nord_2n": return new CampExchange(
                    "{=BC_Fire_nord_2_Tell}My brothers and my husband would have had me choose between them. In the end I chose the woods. Sometimes when I bind a stranger's wound I wonder which side he'd have taken back on the Jumne.",
                    "{=BC_Fire_nord_2_Kind}Whichever side it was, he was fortunate to find you first.",
                    "{=BC_Fire_nord_2_Glad}It's a relief to be asked only where it hurts.",
                    "{=BC_Fire_nord_2_Hear}You needn't ask him.",
                    "{=BC_Fire_nord_2_Blunt}Blood comes first. Your brothers had the better claim.",
                    "{=BC_Fire_nord_2_Hurt}They had my blood. They wanted his too.",
                    "{=BC_Fire_nord_2_Answer}No. And I never do.");
                case "spc_wanderer_nord_3n": return new CampExchange(
                    "{=BC_Fire_nord_3_Tell}The Thing gave me judgment. My chief gave me a price for the men to enforce it. If the price of justice is all a man owns, Captain, what exactly has he won?",
                    "{=BC_Fire_nord_3_Kind}The right to call his chief a robber in front of witnesses.",
                    "{=BC_Fire_nord_3_Glad}Ha! I'd have paid a sheep for that alone.",
                    "{=BC_Fire_nord_3_Hear}Did you try another chief?",
                    "{=BC_Fire_nord_3_Blunt}The chief has men to feed. You should have paid.",
                    "{=BC_Fire_nord_3_Hurt}And lived on the taste of victory all winter?",
                    "{=BC_Fire_nord_3_Answer}Aye. It seems justice costs much the same all along that coast.");
                case "spc_wanderer_nord_4n": return new CampExchange(
                    "{=BC_Fire_nord_4_Tell}I sometimes think of going back to Grykka's hall one day. Suppose there's a young fellow sitting there with my nose and his mother's eyes. What's the first thing I ought to say?",
                    "{=BC_Fire_nord_4_Kind}Ask him whether his mother's well before you start calling him son.",
                    "{=BC_Fire_nord_4_Glad}Good counsel. And best I ask whether his grandfather's still about.",
                    "{=BC_Fire_nord_4_Hear}I'd let him speak first.",
                    "{=BC_Fire_nord_4_Blunt}I'd keep running. You've left them to manage well enough without you.",
                    "{=BC_Fire_nord_4_Hurt}I have wondered about that. More than I'd care to admit.",
                    "{=BC_Fire_nord_4_Answer}And find out whether his mother has told him anything about me? A brave course.");
                case "spc_wanderer_nord_5n": return new CampExchange(
                    "{=BC_Fire_nord_5_Tell}Da used to take folk across the Jumne for a handful of coppers. One day on Laconis we took two laden ships and I thought I'd earned more than he had in a lifetime. He kept his coppers. Mine went to the bottom.",
                    "{=BC_Fire_nord_5_Kind}A good ferryman knows when to make for shore. There's a lesson in that.",
                    "{=BC_Fire_nord_5_Glad}Aye. He could read the water better than I could count silver.",
                    "{=BC_Fire_nord_5_Hear}How deep was the water?",
                    "{=BC_Fire_nord_5_Blunt}I'd say your father had the better head for command.",
                    "{=BC_Fire_nord_5_Hurt}I'd say you've never seen a sail go up in flames.",
                    "{=BC_Fire_nord_5_Answer}Deep enough that I never felt the bottom. I've often wished I had.");
                case "spc_wanderer_nord_6n": return new CampExchange(
                    "{=BC_Fire_nord_6_Tell}Dry strings, full bolt chests, every man at his post. I saw to it all. And all the while little worms were eating the ship out from under us. If I tell you a sound-looking hull must be hauled out, will you listen?",
                    "{=BC_Fire_nord_6_Kind}Show me where to put the point of my knife. We'll look together.",
                    "{=BC_Fire_nord_6_Glad}Below the waterline, by the sternpost. Bring a stout blade.",
                    "{=BC_Fire_nord_6_Hear}How long would you need ashore?",
                    "{=BC_Fire_nord_6_Blunt}I'll listen when I can see daylight through the planks.",
                    "{=BC_Fire_nord_6_Hurt}Then I hope you swim well.",
                    "{=BC_Fire_nord_6_Answer}A tide to look her over. If I ask for another, you'll know why.");
                case "spc_wanderer_nord_7n": return new CampExchange(
                    "{=BC_Fire_nord_7_Tell}When we boarded a ship we'd swear to drink from the crew's skulls. They'd pay, we'd leave, and we'd laugh ourselves sick. I haven't told that jest since I found my fellows on the beach. Do you reckon anyone remembers us kindly?",
                    "{=BC_Fire_nord_7_Kind}Someone whose life you spared may yet speak well of you.",
                    "{=BC_Fire_nord_7_Glad}I hope so. There was a boy on one boat, no older than I was.",
                    "{=BC_Fire_nord_7_Hear}Sailors have long memories.",
                    "{=BC_Fire_nord_7_Blunt}Ask the men who took their heads. They seem to have enjoyed the jest.",
                    "{=BC_Fire_nord_7_Hurt}That'll do, Captain.",
                    "{=BC_Fire_nord_7_Answer}Then perhaps the best I can hope is that they remember which of us was ashore.");
                case "spc_wanderer_aserai_0n": return new CampExchange(
                    "{=BC_Fire_aserai_0n_Tell}I can name every rock in the Gulf of Charas that ever cost me a fortune. When I tell the tale in Quyaz the young sailors laugh. What would you give a man who's been wrecked so often?",
                    "{=BC_Fire_aserai_0n_Kind}The helm in foul weather. You've seen what the lucky men have yet to learn.",
                    "{=BC_Fire_aserai_0n_Glad}At last! Someone who understands the value of an expensive education.",
                    "{=BC_Fire_aserai_0n_Hear}A good stout length of timber to cling to.",
                    "{=BC_Fire_aserai_0n_Blunt}A wide berth, and no passage on my ship.",
                    "{=BC_Fire_aserai_0n_Hurt}May your luck be a better pilot than mine.",
                    "{=BC_Fire_aserai_0n_Answer}Ha! Make it cedar. I can tell you from experience what the cheaper woods are worth.");
                case "spc_wanderer_empire_0n": return new CampExchange(
                    "{=BC_Fire_empire_0n_Tell}They put our names on a list of exiles in Zeonica. A splendid list, really. You could build a fleet with the men on it. Do you think the archon ever stops to wonder whose fleet we're building?",
                    "{=BC_Fire_empire_0n_Kind}He will when he sees the towers coming over the horizon.",
                    "{=BC_Fire_empire_0n_Glad}And he'll know the workmanship at once!",
                    "{=BC_Fire_empire_0n_Hear}I wonder how many of you are still at sea.",
                    "{=BC_Fire_empire_0n_Blunt}You should have stuck to honest repairs.",
                    "{=BC_Fire_empire_0n_Hurt}Ask an honest shipwright who pays for the repairs.",
                    "{=BC_Fire_empire_0n_Answer}Fewer every winter. A good carpenter can always find work ashore.");
                case "spc_wanderer_vlandia_0n": return new CampExchange(
                    "{=BC_Fire_vlandia_0n_Tell}When I was small I thought the Sea-Victuallers knew every secret on the coast. One informant sent us fleeing to the islands. I learnt more at the helm in one hard winter there than in all my father's warehouses.",
                    "{=BC_Fire_vlandia_0n_Kind}I'd trust you between the rocks before I'd trust a guildsman on a clear reach.",
                    "{=BC_Fire_vlandia_0n_Glad}Give me a stiff breeze and I'll show you why.",
                    "{=BC_Fire_vlandia_0n_Hear}Do you ever miss the warehouses?",
                    "{=BC_Fire_vlandia_0n_Blunt}You owe that informant a debt of thanks, then.",
                    "{=BC_Fire_vlandia_0n_Hurt}If we meet, I have a payment in mind.",
                    "{=BC_Fire_vlandia_0n_Answer}When it rains. There was a loft above the sailcloth where you could sleep all afternoon.");
                default: return null;
            }
        }
    }
}
