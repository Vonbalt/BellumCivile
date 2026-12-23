using TaleWorlds.Localization;

namespace BellumCivile
{
    public sealed partial class CouncilBrief
    {
        internal TextObject VisitAction()
        {
            switch (Duty)
            {
                case Highway: return new TextObject("{=BC_DutyRoadVisit}Hear the road wardens");
                case Muster: return new TextObject("{=BC_DutyMusterVisit}Inspect the militia");
                case Logistics: return new TextObject("{=BC_DutyBaggageVisit}Inspect the baggage train");
                case "seneschal_audit_vassals": return new TextObject("{=BC_DutyBooksVisit}Examine the accounts");
                case "seneschal_subsidize_infrastructure": return new TextObject("{=BC_DutyWorksVisit}Meet the master builder");
                case "seneschal_stockpile_provisions": return new TextObject("{=BC_DutyGrainVisit}Deliver grain to the garrison");
                case "seneschal_restore_order": return new TextObject("{=BC_DutyPeaceVisit}Hear the people's petitions");
                case "chancellor_appease_nobles": return new TextObject("{=BC_DutyAppealVisit}Question the steward's household");
                case "chancellor_improve_foreign_relations": return new TextObject("{=BC_DutyEmbassyVisit}Hear the merchants at the bridge");
                case "chancellor_fabricate_grievances": return new TextObject("{=BC_DutyCharterVisit}Examine the old grants");
                case DefensivePactThreatRules.ChancellorAssignmentId: return new TextObject("{=BC_DutyWordVisit}Question the watch about the ford");
                case "spymaster_uncover_dissent": return new TextObject("{=BC_DutyWhispersVisit}Meet your informant in secret");
                case "spymaster_sow_rumors": return new TextObject("{=BC_DutyRumoursVisit}Arrange a meeting with your agents");
                case "spymaster_counter_espionage": return new TextObject("{=BC_DutySealsVisit}Test the watch at the gates");
                case Chaplaincy.Spread: return new TextObject("{=BC_DutyPreachVisit}Seek a hearing for the preachers");
                case Chaplaincy.Devotion: return new TextObject("{=BC_DutyVowsVisit}Hear the families of the fallen");
                case Chaplaincy.Concord: return new TextObject("{=BC_DutyTruceVisit}Bring the elders together");
                default: return new TextObject("{=BC_TaskVisit}Attend to the Crown's business");
            }
        }

        internal TextObject Objective()
        {
            if (Contact != null && Pending == 0)
                return new TextObject("{=BC_DutyAudience}Seek an audience with {LORD} and plead your case.")
                    .SetTextVariable("LORD", Contact.Name);
            if (Duty == Highway && Pending == 0)
                return new TextObject("{=BC_DutyPatrol}Defeat bandit parties near {PLACE} ({DONE}/{GOAL}) or clear a nearby hideout. Stay within {RANGE} map units. If the roads are clear, keep watch outside for a day.")
                    .SetTextVariable("PLACE", Site.Name).SetTextVariable("DONE", Progress)
                    .SetTextVariable("GOAL", Bands).SetTextVariable("RANGE", PatrolRange);
            if (Delivery || Duty == Logistics)
                return new TextObject(Grain
                    ? "{=BC_DutyGrainCargo}Deliver {COUNT} sacks of grain to each remaining garrison: {PLACES}."
                    : Duty == Logistics
                        ? "{=BC_DutyPackCargo}Inspect the baggage train and bring {COUNT} pack animals to each depot: {PLACES}."
                        : "{=BC_DutyWorksCargo}Bring {COUNT} loads of hardwood to each building site and settle the builders' quarrels: {PLACES}.")
                    .SetTextVariable("COUNT", Duty == Logistics ? PackAnimals : Quantity).SetTextVariable("PLACES", Places());
            var visit = new TextObject("{=BC_DutyVisit}{ACTION} at {PLACES}.")
                .SetTextVariable("ACTION", VisitAction()).SetTextVariable("PLACES", Places());
            if (Duty == Muster)
            {
                var drill = new TextObject("{=BC_DutyTraining}Promote tier 1 or 2 troops in your party to a higher tier ({DONE}/{GOAL}).")
                    .SetTextVariable("DONE", Progress).SetTextVariable("GOAL", Trainees);
                if (Pending == 0) return drill;
                if (Progress < Trainees) return new TextObject("{=BC_DutyTrainAndVisit}{VISIT} {DRILL}")
                    .SetTextVariable("VISIT", visit).SetTextVariable("DRILL", drill);
            }
            return Contact == null ? visit : new TextObject("{=BC_DutyWitnesses}{VISIT} Then speak with {LORD}.")
                .SetTextVariable("VISIT", visit).SetTextVariable("LORD", Contact.Name);
        }

        internal TextObject Finding(bool second)
        {
            if (Contact != null && !HasProof)
                return new TextObject("{=BC_DutyHearsay}You leave {PLACE} with little more than hearsay. You must rely on your powers of persuasion.");
            if (Duty == Chaplaincy.Devotion && Contact == null && !second)
                return new TextObject("{=BC_DutyOldVow}The steward at {PLACE} has put aside bread for the families of the fallen.");
            switch (Duty)
            {
                case Highway: return new TextObject("{=BC_DutyRoadFinding}The wardens at {PLACE} point out the bends where the robbers wait for laden carts.");
                case Muster: return new TextObject("{=BC_DutyMusterFinding}At {PLACE} the levies take their places beside the regulars. For once the captain has counted men, not names.");
                case Logistics: return new TextObject("{=BC_DutyBaggageFinding}The quartermaster at {PLACE} strikes the missing beasts from the roll and loads your replacements in front of you.");
                case "seneschal_audit_vassals": return new TextObject(second
                    ? "{=BC_DutyBooksSecond}A handful of filings falls from the scales at {PLACE}. The reeve makes up the short weight from his own purse."
                    : "{=BC_DutyBooksFinding}The pay rolls at {PLACE} show the same wages charged twice. The clerk strikes out the second entry and returns the difference.");
                case "seneschal_subsidize_infrastructure": return new TextObject(second
                    ? "{=BC_DutyWorksSecond}The master builder at {PLACE} has set your timber aside for the roof. The sawyers have begun cutting the beams."
                    : "{=BC_DutyWorksFinding}The carpenters at {PLACE} have raised the first scaffold. The masons are back at work.");
                case "seneschal_stockpile_provisions": return new TextObject("{=BC_DutyGrainFinding}The keeper at {PLACE} counts the sacks and hands you a receipt. The bakers may cut full loaves again.");
                case "seneschal_restore_order": return new TextObject(second
                    ? "{=BC_DutyPeaceSecond}The villagers at {PLACE} lead their flocks back through the open gate."
                    : "{=BC_DutyPeaceFinding}The captain at {PLACE} produces the toll money. A line of carters forms outside the hall to claim what they paid.");
                case "chancellor_appease_nobles": return new TextObject("{=BC_DutyAppealFinding}The page leads you to a chest at {PLACE}. Beneath a bundle of old accounts lie all three petitions, their seals intact.");
                case "chancellor_improve_foreign_relations": return new TextObject("{=BC_DutyEmbassyFinding}The notches match. A guard at {PLACE} admits taking a second toll and names the others who shared it.");
                case "chancellor_fabricate_grievances": return new TextObject(second
                    ? "{=BC_DutyCharterSecond}The miller at {PLACE} shows you a line of old mooring posts in a meadow. The old bank lay well beyond the present channel."
                    : "{=BC_DutyCharterFinding}The archivist at {PLACE} attests to the older grant. Its claim is modest, but no witness disputes the seal.");
                case DefensivePactThreatRules.ChancellorAssignmentId: return new TextObject("{=BC_DutyWordFinding}At {PLACE} the watch roll names the same riders each morning. One patrol crossed the ridge three times.");
                case "spymaster_uncover_dissent": return new TextObject(second
                    ? "{=BC_DutyWhispersSecond}Your watchers at {PLACE} recognise the servant who replenishes the purse. He leads them to his employer."
                    : "{=BC_DutyWhispersFinding}A rider leaving {PLACE} takes your men to a counting house. Inside, a clerk is paying for fresh horses out of a private purse.");
                case "spymaster_sow_rumors": return new TextObject(second
                    ? "{=BC_DutyRumoursSecond}Two travellers leave {PLACE} by different roads. Each has a tale to tell and neither knows of the other."
                    : "{=BC_DutyRumoursFinding}By sundown half the inn at {PLACE} knows what the paymaster supposedly keeps in his second purse. Nobody mentions you.");
                case "spymaster_counter_espionage": return new TextObject(second
                    ? "{=BC_DutySealsSecond}At {PLACE} each watch now receives the word directly from its captain. The old password has already caught out a stranger."
                    : "{=BC_DutySealsFinding}The clerk at {PLACE} denies writing the warrant. The courier is taken before he can lay eyes on the rolls.");
                case Chaplaincy.Spread: return new TextObject(second
                    ? "{=BC_DutyPreachSecond}The elder at {PLACE} gives the sermon in the local tongue. For the first time the congregation stays to ask questions."
                    : "{=BC_DutyPreachFinding}The last stall closes at {PLACE}. Several traders stay behind to hear the preacher, and one even offers him a bed.");
                case Chaplaincy.Devotion: return new TextObject(second
                    ? "{=BC_DutyVowsSecond}The crossing at {PLACE} is safe for pilgrims once more."
                    : "{=BC_DutyVowsFinding}At {PLACE} you copy the names of the bereaved from the roll and hear the vow repeated by two witnesses.");
                case Chaplaincy.Concord: return new TextObject(second
                    ? "{=BC_DutyTruceSecond}The procession passes the mourners at {PLACE} in silence. Once the last singer has gone by, the family opens the shutters."
                    : "{=BC_DutyTruceFinding}At {PLACE} both congregations draw water in turn under the eye of the old keeper.");
                default: return new TextObject("{=BC_TaskVisited}Your business at {PLACE} is concluded.");
            }
        }

        private TextObject Ending(bool success)
        {
            if (success && Conspiracy != null)
                return new TextObject("{=BC_DutyConspiracy}The silver came from the coffers of {HOUSE}. The Crown now knows who pays the riders of the {FACTION}.")
                    .SetTextVariable("HOUSE", Conspiracy.Leader.Name).SetTextVariable("FACTION", Conspiracy.GetDisplayName());
            switch (Duty)
            {
                case Highway: return new TextObject(success
                    ? "{=BC_DutyRoadWon}The first laden wagons have come through under the eyes of your patrols."
                    : "{=BC_DutyRoadLost}The carriers will no longer risk the road without an escort.");
                case Muster: return new TextObject(success
                    ? "{=BC_DutyMusterWon}The levies have seen how a line is kept. Your newly trained soldiers can show the next watch in turn."
                    : "{=BC_DutyMusterLost}The captains have sent in their lists again. The Crown still has no proof that the men can stand together.");
                case Logistics: return new TextObject(success
                    ? "{=BC_DutyBaggageWon}The baggage train has made its first journey with flour to spare."
                    : "{=BC_DutyBaggageLost}The flour is still in the stores. The quartermasters could not muster enough beasts to carry it.");
                case "seneschal_audit_vassals": return new TextObject(success
                    ? "{=BC_DutyBooksWon}The treasurer has received the missing silver and a reckoning of every penny."
                    : "{=BC_DutyBooksLost}The treasurer has closed the books with part of the tribute still unaccounted for.");
                case "seneschal_subsidize_infrastructure": return new TextObject(success
                    ? "{=BC_DutyWorksWon}For the first time in weeks, the builders have sent the Crown a report of work done instead of another request for timber."
                    : "{=BC_DutyWorksLost}The unfinished works have cost the Crown another round of wages.");
                case "seneschal_stockpile_provisions": return new TextObject(success
                    ? "{=BC_DutyGrainWon}The garrisons have enough grain to keep the ovens lit."
                    : "{=BC_DutyGrainLost}Word of short rations reached court before the last delivery did.");
                case "seneschal_restore_order": return new TextObject(success
                    ? "{=BC_DutyPeaceWon}The petitioners have gone home and the watch has returned to its rounds."
                    : "{=BC_DutyPeaceLost}The petitioners have taken their grievances straight to the Crown.");
                case "chancellor_appease_nobles": return new TextObject(success
                    ? "{=BC_DutyAppealWon}The quarrel has cooled. The next petition will be heard in person."
                    : "{=BC_DutyAppealLost}The petitions remain unanswered, and the quarrel still divides the two houses.");
                case "chancellor_improve_foreign_relations": return new TextObject(success
                    ? "{=BC_DutyEmbassyWon}The wool merchants have agreed to try the crossing again."
                    : "{=BC_DutyEmbassyLost}The merchants have chosen the longer road. The two courts are no nearer a settlement.");
                case "chancellor_fabricate_grievances": return new TextObject(success
                    ? "{=BC_DutyCharterWon}The scribes have drawn up a petition the Crown can defend in open court."
                    : "{=BC_DutyCharterLost}Without evidence that will stand up in court, the scribes dare not press the claim.");
                case DefensivePactThreatRules.ChancellorAssignmentId: return new TextObject(success
                    ? "{=BC_DutyWordWon}The order to muster has been withdrawn. Only a few lookouts remain above the ford."
                    : "{=BC_DutyWordLost}Across the ford the levies are still gathering.");
                case "spymaster_uncover_dissent": return new TextObject(success
                    ? "{=BC_DutyWhispersWon}Your informants have traced the silver to the men behind the plot."
                    : "{=BC_DutyWhispersLost}The riders have changed their route. Your informants have lost the trail.");
                case "spymaster_sow_rumors": return new TextObject(success
                    ? "{=BC_DutyRumoursWon}A letter from abroad says the captains have demanded a reckoning from their paymaster."
                    : "{=BC_DutyRumoursLost}The tale died in the taverns before it reached the captains.");
                case "spymaster_counter_espionage": return new TextObject(success
                    ? "{=BC_DutySealsWon}The watch now checks the hand as closely as the seal. A second false warrant has been turned away."
                    : "{=BC_DutySealsLost}A stranger carrying a false seal has passed the gates again.");
                case Chaplaincy.Spread: return new TextObject(success
                    ? "{=BC_DutyPreachWon}The elders have invited the preachers to return without an escort."
                    : "{=BC_DutyPreachLost}The elders have refused to give the preachers another hearing.");
                case Chaplaincy.Devotion: return new TextObject(success
                    ? "{=BC_DutyVowsWon}The first loaves have reached the households of the fallen."
                    : "{=BC_DutyVowsLost}The vow is still unfulfilled. The families of the fallen must look elsewhere for bread.");
                case Chaplaincy.Concord: return new TextObject(success
                    ? "{=BC_DutyTruceWon}The elders have exchanged pledges to keep the peace."
                    : "{=BC_DutyTruceLost}Each congregation has sent a fresh complaint to the Crown.");
                default: return new TextObject("{=BC_TaskReleased}Word has come from court. The matter is no longer in your hands, and the Crown releases you from your charge.");
            }
        }
    }
}
