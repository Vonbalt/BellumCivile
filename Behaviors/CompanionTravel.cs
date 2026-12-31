using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace BellumCivile.Behaviors
{
    public sealed partial class CompanionLoyaltyBehavior
    {
        private Vec2? _lastRoad;
        private enum Trade { Scholar, Trader, Soldier, Scout, Builder, Healer }

        private sealed class Tale
        {
            internal readonly Trade Voice;
            internal readonly CampExchange Lines;
            internal readonly string[] Entries;
            internal Tale(Trade voice, CampExchange lines, params string[] entries)
            { Voice = voice; Lines = lines; Entries = entries; }
        }

        // Castles lack encyclopedia entries, so use their native name keys. Conversions often recycle IDs.
        private static readonly Dictionary<string, Tale[]> Landmarks = new Dictionary<string, Tale[]>
        {
            ["castle_B8"] = new[] { new Tale(Trade.Soldier, new CampExchange("{=BC_Fire_Uthelaim}Look down at the farms below Uthelaim, Captain. Nothing much between them and a raiding party from the east. A sharp pair of eyes up there is worth a hundred spears arriving a day too late."), "Settlements.Settlement.name.castle_B8") },
            ["castle_N3"] = new[] { new Tale(Trade.Builder, new CampExchange("{=BC_Fire_Ykerslund}The herdsmen at Hoeksten turned up a great stone in a field. Their jarl thought it lucky and had it laid beneath Ykerslund Castle. A mason would call any stone that size a blessing, provided someone else had to move it."), "Settlements.Settlement.name.castle_N3") },
            ["castle_ES4"] = new[] { new Tale(Trade.Scout, new CampExchange("{=BC_Fire_Lavenia}If I had to get past Lavenia unseen I'd spend my last coin on a fisherman. A man on that wall can see a rider coming a long way off, but who counts the little boats going out at dawn?"), "Settlements.Settlement.name.castle_ES4") },
            ["town_V1"] = new[] { new Tale(Trade.Scholar, new CampExchange("{=BC_Fire_Road_V1_Scholar_0}Ever wonder why half the hills in the west seem to be called Sargot? The Massa pitched their camps on them. Folk remembered the name long after they'd forgotten the name of the town that stood here before."), "aOn6pa0D") },
            ["town_V2"] = new[] { new Tale(Trade.Builder, new CampExchange("{=BC_Fire_Road_V2_Builder_0}Oca drained a pool here to make fields. The Battanians say there was a queen at the bottom. I'd give a week's pay to know what the ditch diggers brought up with the last of the mud."), "nhmBQIC4") },
            ["town_V3"] = new[] { new Tale(Trade.Scholar, new CampExchange("{=BC_Fire_Road_V3_Scholar_0}Pravend was Paravenos once, Captain. Men came from all over the Empire to hear what its senators had decreed. Then Osric came, and the senators bargained away the gates. I wonder what you'd have done in their sandals?",
                    "{=BC_Fire_Road_V3_Scholar_1}Saved the town. A gate can be won back. The dead stay dead.",
                    "{=BC_Fire_Road_V3_Scholar_2}Aye. I'll wager there were mothers in those streets who blessed them.",
                    "{=BC_Fire_Road_V3_Scholar_3}I'd have wanted to know how much grain was left.",
                    "{=BC_Fire_Road_V3_Scholar_4}Hanged the first man who spoke of terms.",
                    "{=BC_Fire_Road_V3_Scholar_5}Then I hope you had a way of beating Osric.",
                    "{=BC_Fire_Road_V3_Scholar_6}Aye, the grain merchant could probably have given a better account of that day than any senator."), "Nx0qK2g6"),
                new Tale(Trade.Soldier, new CampExchange("{=BC_Fire_Road_V3_Soldier_0}Old Osric had the right of it here at Pravend. Burn the place and you can fill a purse once. Leave the shops standing and your grandchildren will still be collecting the rents."), "Nx0qK2g6"),
                new Tale(Trade.Healer, new CampExchange("{=BC_Fire_Road_V3_Healer_0}They sing about the towns Osric stormed. Give me the day he sat down with the senators of Paravenos instead. Think how many beds stood empty in the surgeons' halls that night."), "Nx0qK2g6") },
            ["town_V5"] = new[] { new Tale(Trade.Trader, new CampExchange("{=BC_Fire_Road_V5_Trader_0}When the mist lifts at Galend, count the boats coming in. When it settles again, listen for the sheep up on the hills. There's a fortune in wool here even when the sea gives them nothing."), "79R6gi4l", "UCrwAaba") },
            ["town_V7"] = new[] { new Tale(Trade.Scholar, new CampExchange("{=BC_Fire_Road_V7_Scholar_0}The old families used to spend the summer sailing among those islands. Imagine telling them their grandsons would come to Charas as strangers and pay customs to a Vlandian."), "0cZmKO76") },
            ["town_B1"] = new[] { new Tale(Trade.Scout, new CampExchange("{=BC_Fire_Road_B1_Scout_0}Marunath means the Horse of the Ford. Looking for the river? The bards say Ochlaigan made his last ford with the blood of his own horse. A bard can find a crossing anywhere."), "Jm2uZiwV") },
            ["town_B2"] = new[] { new Tale(Trade.Scholar, new CampExchange("{=BC_Fire_Road_B2_Scholar_0}Queen Glanys married five high kings, so the tale goes. All five needed her to make them kings. Ask a singer at Dunglanys which of the six ruled Battania.",
                    "{=BC_Fire_Road_B2_Scholar_1}Glanys, surely. Five men came to her for a crown.",
                    "{=BC_Fire_Road_B2_Scholar_2}And it's her name the rock bears to this day.",
                    "{=BC_Fire_Road_B2_Scholar_3}I'd pay to hear how the singer puts it.",
                    "{=BC_Fire_Road_B2_Scholar_4}A wife lends her name. The men did the ruling.",
                    "{=BC_Fire_Road_B2_Scholar_5}Five husbands, and you can name how many of them?",
                    "{=BC_Fire_Road_B2_Scholar_6}He'll tell you it was the one who paid him for the song."), "YERtiSUn") },
            ["town_B3"] = new[] { new Tale(Trade.Scout, new CampExchange("{=BC_Fire_Road_B3_Scout_0}From Car Banseth the faithful still look for the ships of High King Mon, come at last to save his people. I wonder how many times a lookout has raised a cheer only to see a Nord sail come out of the haze."), "QD3oaaNK") },
            ["town_B4"] = new[] { new Tale(Trade.Healer, new CampExchange("{=BC_Fire_Road_B4_Healer_0}They say the grief of Algana of Seonon moved even the spirits beneath the lake. They gave her one more day and night with her dead love. I wonder which farewell was the harder."), "X3MsaG39") },
            ["town_B5"] = new[] { new Tale(Trade.Scout, new CampExchange("{=BC_Fire_Road_B5_Scout_0}In the Etircomb they blame the spring maidens for drawing men over the edge. Keep to the uphill side, Captain. Even a deaf man can slip on wet stone."), "4OAz8urz") },
            ["town_S1"] = new[] { new Tale(Trade.Soldier, new CampExchange("{=BC_Fire_Road_S1_Soldier_0}A Battanian king hired Sturgians to turn his faithless Nord vassal out of Varcheg. They did the work and took the town for wages. You'd have to admire the wording of that bargain."), "i2VkRLBg") },
            ["town_S2"] = new[] { new Tale(Trade.Trader, new CampExchange("{=BC_Fire_Road_S2_Trader_0}Gundar came ashore here to settle a quarrel over the spoils of his own defeated kin. By the time the last shirt of mail had changed hands, he'd made himself lord of Balgard. There's a man who knew what to charge for his trouble."), "Xom9DeXZ") },
            ["town_S4"] = new[] { new Tale(Trade.Scholar, new CampExchange("{=BC_Fire_Road_S4_Scholar_0}A senator once had to offend someone very important to be sent to Varnovapol. Then came Nords hunting furs and steppe lords hunting a capital. I'd like to know how the exiles took all that excitement."), "aTMypBiY") },
            ["town_S5"] = new[] { new Tale(Trade.Trader, new CampExchange("{=BC_Fire_Road_S5_Trader_0}The great folk of Tyal can reckon up a surprising number of khans among their grandfathers. A marriage across those hills used to mean a safe road for the fur traders."), "F5HlQdgf") },
            ["town_S7"] = new[] { new Tale(Trade.Soldier, new CampExchange("{=BC_Fire_Road_S7_Soldier_0}In Revyl they tell how Princess Arkina barred the doors on her wedding night and set the hall alight to avenge her first husband. I'd wager the guests at the next wedding sat close by the windows."), "T2E4xKVn") },
            ["town_N1"] = new[] { new Tale(Trade.Healer, new CampExchange("{=BC_Fire_Road_N1_Healer_0}Beinland. The land of bones. A trader from Hvalvik will tell you it means ivory. A widow might point you to the shallow graves along the shore."), "Zn9NwSTf") },
            ["town_N2"] = new[] { new Tale(Trade.Builder, new CampExchange("{=BC_Fire_Road_N2_Builder_0}Gretysfjord was a market men packed away at summer's end. Then a chief put a wall round it and called himself jarl. Strange how a wall can turn a stallholder into a subject."), "nxmX99pO") },
            ["town_N3"] = new[] { new Tale(Trade.Soldier, new CampExchange("{=BC_Fire_Road_N3_Soldier_0}Once the clans gathered here in spring and chose who'd lead them raiding come summer. Imagine if we all had a say in who gave the orders, Captain.",
                    "{=BC_Fire_Road_N3_Soldier_1}I'd stand before you and make my case like any other.",
                    "{=BC_Fire_Road_N3_Soldier_2}Good. I'd like to hear what you'd promise us.",
                    "{=BC_Fire_Road_N3_Soldier_3}How long did they spend arguing?",
                    "{=BC_Fire_Road_N3_Soldier_4}I'd have the first man who suggested it flogged.",
                    "{=BC_Fire_Road_N3_Soldier_5}Well, I can guess how you'd fare at Thronderlag.",
                    "{=BC_Fire_Road_N3_Soldier_6}Long enough to be thoroughly in the mood for a fight by summer, I'd imagine."), "Lg5rbZse") },
            ["town_N4"] = new[] { new Tale(Trade.Trader, new CampExchange("{=BC_Fire_Road_N4_Trader_0}On the Jumne below Hargard you can hear a bargain start in the tongue of the Vakken and finish in Sturgian. The fellow weighing the silver understands both well enough."), "zh2tG1MX") },
            ["town_A1"] = new[] { new Tale(Trade.Trader, new CampExchange("{=BC_Fire_Road_A1_Trader_0}There was a time when the merchants of Quyaz governed themselves. Their captains spoke Kannic from one sea to the other. A curious thing, Captain, to lose a whole tongue and still know the price of everything."), "1ImuW3My") },
            ["town_A2"] = new[] { new Tale(Trade.Soldier, new CampExchange("{=BC_Fire_Road_A2_Soldier_0}Fulq sold the use of this pass to one side, then the other, for twenty years. They say he sailed home with a ship full of gold. Every storyteller in the bazaar seems to have earned a little of it since."), "bnl7Va4c") },
            ["town_A4"] = new[] { new Tale(Trade.Scholar, new CampExchange("{=BC_Fire_Road_A4_Scholar_0}Look for a twist of vine leaves on the prows at Razih. The old Kannic sailors trusted a goddess with their fortunes. Her name's nearly gone, but few men care to put to sea without her mark."), "jXBnf2hQ") },
            ["town_A5"] = new[] { new Tale(Trade.Scout, new CampExchange("{=BC_Fire_Road_A5_Scout_0}If you smell jasmine on the evening breeze at Hubyar, think of poor Nimr. A stolen night with a girl of the Qild cost him the rest of his days in a cage in the market."), "IIMWPVhU") },
            ["town_A6"] = new[] { new Tale(Trade.Trader, new CampExchange("{=BC_Fire_Road_A6_Trader_0}If ever you wonder why the legions marched so far for Sanala, ask a shipmaster how many mouths he can feed on one cargo of Damar grain. Then ask how many hungry men there are in a legion."), "uO4dxCl8") },
            ["town_A7"] = new[] { new Tale(Trade.Builder, new CampExchange("{=BC_Fire_Road_A7_Builder_0}At Askar you can build on the foundations of an imperial camp. Dig deeper and who knows what you'd find? The Damar has changed its bed often enough to bury a dozen towns."), "GChIoZdd") },
            ["town_K1"] = new[] { new Tale(Trade.Soldier, new CampExchange("{=BC_Fire_Road_K1_Soldier_0}Winter kept the legions from Baltakhand. It didn't keep Urkhun's riders out. I'd sooner stand watch in a snowstorm here than trust the cold to do it for me."), "YNm9vaHw") },
            ["town_K2"] = new[] { new Tale(Trade.Scholar, new CampExchange("{=BC_Fire_Road_K2_Scholar_0}Once a great flame burnt on the citadel of Akkalat for Padishah Hoshtar. Every herdsman who saw it knew to whom he owed tribute. How much firewood do you reckon it took to hold the steppe?"), "4UNOQQRa") },
            ["town_K3"] = new[] { new Tale(Trade.Trader, new CampExchange("{=BC_Fire_Road_K3_Trader_0}At Makeb you used to pay a lord to drag your boat past the rapids. The last one refused to pay Urkhun in turn. Lost his head over it. A curious blind spot in a man who made his living from tolls."), "bPDqyqkb") },
            ["town_K4"] = new[] { new Tale(Trade.Scout, new CampExchange("{=BC_Fire_Road_K4_Scout_0}Come here in spring and you'll see how Ortongard grew rich. Grass for miles. The old Darshi merchants bought up whole herds and drove them west. Imagine trying to hide the dust of a drove like that from raiders."), "Dxnj5JQE", "jlLJSudl") },
            ["town_K5"] = new[] { new Tale(Trade.Trader, new CampExchange("{=BC_Fire_Road_K5_Trader_0}They used to send hides and salt out through those reeds at Chaikand and bring silk back across the lake. I'll wager the men who poled the boats home liked the return journey better."), "SUnaVliN") },
            ["town_K6"] = new[] { new Tale(Trade.Healer, new CampExchange("{=BC_Fire_Road_K6_Healer_0}In the hills above Odokh they tell of a king with serpents growing from his shoulders. I'd dearly like to know what his physician wrote down."), "ygJkPxyc") },
            ["town_EN1"] = new[] { new Tale(Trade.Soldier, new CampExchange("{=BC_Fire_Road_EN1_Soldier_0}Sarapios broke a Battanian host and they named Epicrotea for his victory. Ask a soldier about him and the first thing you'll hear is how long he wore his hair."), "n9WMUuSp") },
            ["town_EN2"] = new[] { new Tale(Trade.Healer, new CampExchange("{=BC_Fire_Road_EN2_Healer_0}Diathma stands above an old shrine. They say the last of the Dryatics fought knee-deep in the lake below it, until they could no longer lift their arms. I wish I knew what they called the place."), "wKMo2CUP") },
            ["town_EN5"] = new[] { new Tale(Trade.Scholar, new CampExchange("{=BC_Fire_Road_EN5_Scholar_0}Senator Litos taught the hill folk round Myzea to love the Republic. Then he tried to give them a republic of their own. That, it seems, was carrying the lesson a little too far for the Senate."), "8UJ3cPrZ") },
            ["town_EW1"] = new[] { new Tale(Trade.Scholar, new CampExchange("{=BC_Fire_Road_EW1_Scholar_0}The man who gave Lageta to the Empire murdered his employer for it. The Senate condemned him and kept the town. Was that justice, Captain?",
                    "{=BC_Fire_Road_EW1_Scholar_1}They ought to have given back what he stole.",
                    "{=BC_Fire_Road_EW1_Scholar_2}Aye. A fine speech costs a senator very little.",
                    "{=BC_Fire_Road_EW1_Scholar_3}I'd like to hear the other side of it.",
                    "{=BC_Fire_Road_EW1_Scholar_4}A town for the price of one speech? I'd have taken it too.",
                    "{=BC_Fire_Road_EW1_Scholar_5}Then I'd best read the small hand on your treaties.",
                    "{=BC_Fire_Road_EW1_Scholar_6}You'd have to ask the heirs of the man who lost the town. The senators wrote both accounts I've read."), "ZAGUIKOn") },
            ["town_EW2"] = new[] { new Tale(Trade.Scholar, new CampExchange("{=BC_Fire_Road_EW2_Scholar_0}Zeonica bears the name of Lady Zeona. She ruled for her son, yet it's her name the sailors curse when the hot wind blows up from the Nahasa. An odd sort of immortality."), "kghCLS9q") },
            ["town_EW3"] = new[] { new Tale(Trade.Soldier, new CampExchange("{=BC_Fire_Road_EW3_Soldier_0}They mocked the speech of men from Jalmarys until General Carsos took power. When a senator asked him to repeat himself, he drew his sword. I imagine the general's accent gave no more trouble."), "TI3fS2xN") },
            ["town_EW4"] = new[] { new Tale(Trade.Scout, new CampExchange("{=BC_Fire_Road_EW4_Scout_0}After a passage through the pirate waters off Charas, a sailor used to give thanks at the first sight of Ortysia. Funny to name a place that meant so much to men at sea after a little marsh bird."), "JhBSnWAe") },
            ["town_ES1"] = new[] { new Tale(Trade.Healer, new CampExchange("{=BC_Fire_Road_ES1_Healer_0}You could learn every curse in a legion reading the walls of Danustica. Bad water, biting flies, the heat. Ask a local which plague was worst and I reckon he'd say the legionaries."), "xkkI7ejQ") },
            ["town_ES2"] = new[] { new Tale(Trade.Builder, new CampExchange("{=BC_Fire_Road_ES2_Builder_0}The legions smashed every statue of the god-kings of Vostrum. A mason hates to waste good stone. I wonder how many doorsteps here have the face of a god underneath."), "ytBRXqt8") },
            ["town_ES3"] = new[] { new Tale(Trade.Soldier, new CampExchange("{=BC_Fire_Road_ES3_Soldier_0}The herdsmen round Poros used to settle their own feuds. A lord could judge between two houses only if both asked him. Would you wait to be asked?",
                    "{=BC_Fire_Road_ES3_Soldier_1}Aye. Both sides are more likely to abide by a judgment they sought.",
                    "{=BC_Fire_Road_ES3_Soldier_2}So they say the custom worked here.",
                    "{=BC_Fire_Road_ES3_Soldier_3}I'd want to know how the quarrel began.",
                    "{=BC_Fire_Road_ES3_Soldier_4}I'd ride in and take cattle from both until they stopped.",
                    "{=BC_Fire_Road_ES3_Soldier_5}Then you'd have united them against you, at least.",
                    "{=BC_Fire_Road_ES3_Soldier_6}Some of the older feuds have outlived the last man who knew."), "rGXdJybe") },
            ["town_ES4"] = new[] { new Tale(Trade.Builder, new CampExchange("{=BC_Fire_Road_ES4_Builder_0}There's silver near Lycaron. A blessing if you're a miner, less so if you have to mend that wall every time some fellow decides he'd look well in the purple."), "WGtzBswe") },
            ["town_ES5"] = new[] { new Tale(Trade.Healer, new CampExchange("{=BC_Fire_Road_ES5_Healer_0}In the old song, Sarpea begs the legions to leave Onira lest her husband kill their little boy. The singers always hurry on to his great deeds as a man. I'd have ended it when the soldiers turned away and the mother got her child back."), "4ENGzVaC") },
            ["village_V3_3"] = new[] { new Tale(Trade.Trader, new CampExchange("{=BC_Fire_Road_village_V3_3_Trader_0}See the fields at Larnac? Men go to Pravend to see where the wealth of the west lies. I'd bring them here. A town can go a hundred years without silk. Try a fortnight without bread."), "Settlements.Settlement.text.village_V3_3") },
            ["castle_village_V3_1"] = new[] { new Tale(Trade.Scout, new CampExchange("{=BC_Fire_Road_castle_village_V3_1_Scout_0}The boats from Drapand go far beyond Cape Fal for cod. When the catch comes in, watch for the boy they send running inland. Whoever hears first can have salt and carts waiting."), "Settlements.Settlement.text.castle_village_V3_1", "K1XMpxea") },
            ["castle_village_V1_1"] = new[] { new Tale(Trade.Trader, new CampExchange("{=BC_Fire_Road_castle_village_V1_1_Trader_0}Olives do well by the little bay at Usanc. If you're buying oil, bring your own jar. A thick bottom has made many a seller a tidy profit."), "Settlements.Settlement.text.castle_village_V1_1") },
            ["castle_village_A1_1"] = new[] { new Tale(Trade.Scout, new CampExchange("{=BC_Fire_Road_castle_village_A1_1_Scout_0}Shariz, they call this bay at Tubilis. Out among those islands the boats go after everything from sardines to sharks. I'd ask which before I offered a hand hauling in a line."), "Settlements.Settlement.text.castle_village_A1_1") },
            ["castle_village_A2_1"] = new[] { new Tale(Trade.Builder, new CampExchange("{=BC_Fire_Road_castle_village_A2_1_Builder_0}Up by Sahel the clouds break on the ridge. A hairline crack in the lining of a cistern here can cost a family a whole year's harvest."), "Settlements.Settlement.text.castle_village_A2_1") },
            ["castle_village_K1_1"] = new[] { new Tale(Trade.Trader, new CampExchange("{=BC_Fire_Road_castle_village_K1_1_Trader_0}Feel the wool if we stop at Usek. Long and fine. The folk who bred those sheep were still moving camp when their neighbours were laying foundations for houses."), "Settlements.Settlement.text.castle_village_K1_1") },
            ["castle_village_B1_1"] = new[] { new Tale(Trade.Trader, new CampExchange("{=BC_Fire_Road_castle_village_B1_1_Trader_0}They make a white wine above the pass at Ab Comer that Vlandian and imperial lords both swear by. A good year for those vines and half the west drinks to Battanian health."), "Settlements.Settlement.text.castle_village_B1_1") },
            ["castle_village_B2_1"] = new[] { new Tale(Trade.Scout, new CampExchange("{=BC_Fire_Road_castle_village_B2_1_Scout_0}The swineherds of Llanoc Hen know every path up these slopes. If we ever mean to come this way unseen, we'll have to reckon with a good many little lads with sticks."), "Settlements.Settlement.text.castle_village_B2_1") },
            ["castle_village_EN2_1"] = new[] { new Tale(Trade.Scholar, new CampExchange("{=BC_Fire_Road_castle_village_EN2_1_Scholar_0}The water takes the edge off winter at Lochana. Enough for mulberry trees, and where you can grow those, you can raise silkworms. Strange to owe a fine silk gown to a stretch of cold water."), "Settlements.Settlement.text.castle_village_EN2_1") },
            ["castle_village_S1_1"] = new[] { new Tale(Trade.Healer, new CampExchange("{=BC_Fire_Road_castle_village_S1_1_Healer_0}When the grass gives out at Ustokol they feed the cattle kelp. First time I heard that I thought someone was trying to sell me a tale about salty milk."), "Settlements.Settlement.text.castle_village_S1_1") },
            ["castle_village_N1_1"] = new[] { new Tale(Trade.Trader, new CampExchange("{=BC_Fire_Road_castle_village_N1_1_Trader_0}The folk of Laxahof used to risk their necks whaling for other men's purses. Now they fit out their own boats. I'd sooner buy a share in one of those than take a berth on a rich man's ship."), "yOezgAaK") },
            ["castle_village_N1_2"] = new[] { new Tale(Trade.Scholar, new CampExchange("{=BC_Fire_Road_castle_village_N1_2_Scholar_0}Agilting began as a place to meet and settle quarrels. There must have been a fair few. In the end the folk who came to argue built houses and stayed."), "j84R3OFX") },
        };

        private static int Interest(Hero hero, Trade trade, Settlement place)
        {
            var traits = PoliticalContextBehavior.For(hero);
            int rank = hero.Culture == place.Culture ? 2 : 0;
            if (traits.Scholar) rank += 2;
            int skill;
            switch (trade)
            {
                case Trade.Trader:
                    skill = hero.GetSkillValue(DefaultSkills.Trade);
                    if (traits.Enterprise > 0) rank += 2;
                    break;
                case Trade.Scout: skill = hero.GetSkillValue(DefaultSkills.Scouting); break;
                case Trade.Soldier:
                    skill = hero.GetSkillValue(DefaultSkills.Tactics);
                    if (traits.Commander || Trait(hero, DefaultTraits.Valor) > 0) rank += 2;
                    break;
                case Trade.Healer:
                    skill = hero.GetSkillValue(DefaultSkills.Medicine);
                    if (Trait(hero, DefaultTraits.Mercy) > 0) rank += 2;
                    break;
                case Trade.Builder: skill = hero.GetSkillValue(DefaultSkills.Engineering); break;
                default:
                    skill = hero.GetSkillValue(DefaultSkills.Steward);
                    if (Trait(hero, DefaultTraits.Calculating) > 0) rank++;
                    break;
            }
            return rank + (skill >= 100 ? 4 : skill >= 60 ? 2 : 0);
        }

        private CampTalk PassingTale(MobileParty party)
        {
            if (BellumWorldProfile.Current.IsActive || _tales.Count >= Landmarks.Count) return null;
            var here = party.Position.ToVec2();
            var last = _lastRoad;
            _lastRoad = here;
            if (!last.HasValue || last.Value.DistanceSquared(here) < .01f) return null;
            var nearby = Settlement.StartFindingLocatablesAroundPosition(here, 5f);
            Settlement place;
            CampTalk best = null;
            int top = 0;
            while ((place = Settlement.FindNextLocatable(ref nearby)) != null)
            {
                if (!Landmarks.TryGetValue(place.StringId, out var stories) || place.IsUnderSiege ||
                    place.IsUnderRaid || _tales.Contains(place.StringId)) continue;
                foreach (var tale in stories)
                {
                    if (!tale.Entries.Contains((place.IsCastle ? place.Name : place.EncyclopediaText)?.GetID())) continue;
                    foreach (var s in _company)
                    {
                        if (!FreeToTalk(s) || Opinion(s.Member) < 0) continue;
                        int weight = Interest(s.Member, tale.Voice, place);
                        if (weight == 0) continue;
                        int score = weight * 10 + MBRandom.RandomInt(10);
                        if (score <= top) continue;
                        top = score;
                        best = new CampTalk { Member = s.Member, Tale = place.StringId, Text = tale.Lines };
                    }
                }
            }
            return best;
        }

        private static CampTalk SampleTale(Hero hero) =>
            new CampTalk { Member = hero, Tale = "town_V3", Text = Landmarks["town_V3"][0].Lines };
    }
}
