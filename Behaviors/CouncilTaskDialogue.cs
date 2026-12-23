using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    public sealed partial class PrivyCouncilBehavior
    {
        private bool AtTaskSite(CouncilBrief task) => task?.Site != null && task == TaskInHand
            && task.StopAt(Settlement.CurrentSettlement) != 0 && task.Due > CampaignTime.Now.ToDays
            && (task.Investigation || NeedsVisit(task, Settlement.CurrentSettlement))
            && task.Verdict == 0 && ValidTask(task);

        private void RegisterCouncilTasks(CampaignGameStarter starter)
        {
            RegisterTravellerDialogue(starter);
            foreach (var menu in new[] { "town", "castle" })
            {
                starter.AddGameMenuOption(menu, "bc_council_errand_" + menu,
                    "{=BC_TaskMenuAction}{BC_COUNCIL_ACTION}", args =>
                    {
                        var task = TaskInHand;
                        if (!AtTaskSite(task) || task.Investigation) return false;
                        var place = Settlement.CurrentSettlement;
                        MBTextManager.SetTextVariable("BC_COUNCIL_ACTION", task.VisitAction());
                        if (task.ReviewDay(place) > CampaignTime.Now.ToDays)
                        {
                            args.IsEnabled = false;
                            args.Tooltip = task.ReviewNotice(place);
                        }
                        else if (task.Duty == CouncilBrief.Logistics && PackTrain(MobileParty.MainParty.ItemRoster) == null)
                        {
                            args.IsEnabled = false;
                            args.Tooltip = new TextObject("{=BC_DutyNoBeasts}Bring three pack animals to replace those missing from the baggage train.");
                        }
                        else if (task.Delivery && !HasGoods(task))
                        {
                            args.IsEnabled = false;
                            args.Tooltip = DeliveryOrder(task, Settlement.CurrentSettlement);
                        }
                        return true;
                    }, args => Attend(TaskInHand), index: 3);
            }

            RegisterCouncilAudiences(starter);
        }

        private static ItemObject Cargo(CouncilBrief task) => task.Grain ? DefaultItems.Grain : DefaultItems.HardWood;
        private static bool HasGoods(CouncilBrief task) => Cargo(task) != null
            && MobileParty.MainParty.ItemRoster.GetItemNumber(Cargo(task)) >= task.Quantity;

        private static TextObject DeliveryOrder(CouncilBrief task, Settlement place) =>
            new TextObject(task.Grain
                ? "{=BC_DeliverGrain}The keeper of the granary at {PLACE} awaits {COUNT} sacks of grain for the garrison."
                : "{=BC_DeliverTimber}The master builder at {PLACE} needs {COUNT} loads of hardwood before work can resume.")
                .SetTextVariable("PLACE", place.Name).SetTextVariable("COUNT", task.Quantity);

        private void Attend(CouncilBrief task)
        {
            if (!AtTaskSite(task) || task.Investigation) return;
            var place = Settlement.CurrentSettlement;
            if (task.ReviewDay(place) > CampaignTime.Now.ToDays) return;
            if (task.Duty == CouncilBrief.Logistics)
            {
                SupplyTrain(task, place);
                return;
            }
            if (task.Duty == CouncilBrief.Highway)
            {
                InformationManager.ShowInquiry(new InquiryData(task.Title.ToString(),
                    new TextObject("{=BC_TaskWardens}The warden traces a finger along the road. \"Here, where the carts slow for the bend. We found the carter's boots in the ditch. If you can break two bands or drive them from their den, the rest will scatter.\"").ToString(),
                    true, true, new TextObject("{=BC_TaskRide}I shall ride out myself.").ToString(),
                    new TextObject("{=BC_TaskNotYet}Not yet").ToString(), () => CompleteStop(task, place), null), true);
                return;
            }
            if (task.Delivery && !task.Grain)
            {
                if (!HasGoods(task)) return;
                if (place == task.Second)
                    Hearing(task, "{=BC_TaskBeams}The roof still lies open. The master builder wants your {COUNT} loads of hardwood sawn into rafters. The sawyer says he can cut twice as many if you will take them half as thick.",
                        "{=BC_TaskBeamsSound}Unload the timber. Cut the beams to the builder's measure.",
                        "{=BC_TaskBeamsThin}Unload it for the sawyer. We can finish two roofs this way.",
                        "{=BC_TaskBeamsDelay}The builder will not risk a roof that may fall in at the first snow. He has sent for a carpenter to judge the span.");
                else
                    Hearing(task, "{=BC_TaskScaffold}The scaffold is leaning. The masons blame rotten poles, but a boy shows you the fresh trench dug beneath one of the feet. Both guilds lay claim to your {COUNT} loads of hardwood.",
                        "{=BC_TaskBrace}Shore up the trench, then unload the timber for the scaffold.",
                        "{=BC_TaskPoles}Give the carpenters the timber to replace the poles at once.",
                        "{=BC_TaskPolesDelay}The scaffold sinks another inch. The masons refuse to climb it until the trench is filled.");
                return;
            }
            if (task.Grain)
            {
                if (!HasGoods(task)) return;
                InformationManager.ShowInquiry(new InquiryData(task.Title.ToString(), DeliveryOrder(task, place).ToString(), true, true,
                    new TextObject("{=BC_TaskHandOver}Unload the goods").ToString(),
                    new TextObject("{=BC_TaskNotYet}Not yet").ToString(), () =>
                    {
                        if (!AtTaskSite(task) || !HasGoods(task)) return;
                        CompleteStop(task, place, () =>
                        {
                            MobileParty.MainParty.ItemRoster.AddToCounts(Cargo(task), -task.Quantity);
                            place.Town.FoodStocks += task.Quantity;
                        });
                    }, null), true);
                return;
            }
            if (place == task.Second) { SecondHearing(task); return; }
            switch (task.Duty)
            {
                case CouncilBrief.Muster:
                    Hearing(task, "{=BC_TaskMusterYard}At the first call half the line breaks ranks to man the gate. The captain asks you to excuse his best archers from the drill. They are the only men who know the signals.",
                        "{=BC_TaskMusterPairs}Pair each archer with a recruit and sound the call again.",
                        "{=BC_TaskMusterBack}Keep the archers on the wall. Let the recruits practise alone.",
                        "{=BC_TaskMusterLate}Without the archers, not a man can tell the call to arms from the changing of the watch. The captain must summon them back.");
                    break;
                case "chancellor_appease_nobles":
                    Hearing(task, "{=BC_TaskPetitionCase}The steward claims no petition ever reached court. A page recalls carrying three to the steward's own chambers.",
                        "{=BC_TaskPetitionPage}Have the page show you where he left them.", "{=BC_TaskPetitionAccuse}Take the steward's sworn denial to court.");
                    break;
                case "chancellor_improve_foreign_relations":
                    Hearing(task, "{=BC_TaskBridgeCase}A merchant says he paid twice at the bridge. The toll keeper produces a single entry. The merchant still has his tally sticks.",
                        "{=BC_TaskBridgeTally}Match the notches against the keeper's tallies.", "{=BC_TaskBridgeLedger}Take the entry in the ledger as proof.");
                    break;
                case DefensivePactThreatRules.ChancellorAssignmentId:
                    Hearing(task, "{=BC_TaskBorderCase}Shepherds saw the same banner pass the ford on three successive mornings. Already people speak of three armies.",
                        "{=BC_TaskBorderPatrol}Ask the watch when each patrol returned.", "{=BC_TaskBorderWarning}Rely on the shepherds. They know the ford well.");
                    break;
                case Chaplaincy.Spread:
                    Hearing(task, "{=BC_TaskPreachCase}The elders offer the market square to your preachers, provided the grain stalls can stay open. It is the last market before the harvest.",
                        "{=BC_TaskPreachMarket}Have them speak when the stalls close.", "{=BC_TaskPreachStalls}Clear the square for the day under royal warrant.",
                        "{=BC_TaskMarketDelay}The traders pack up and take the crowd with them. The elders will try to bring them back after the next market.");
                    break;
                case Chaplaincy.Devotion:
                    if (task.Contact != null)
                    {
                        Hearing(task, "{=BC_TaskVowWitness}\"The bread was for us,\" a widow tells you. The steward says the promise was made to the men who came home. Two soldiers wait outside with a list of names.",
                            "{=BC_TaskCallWitnesses}Hear the soldiers and copy their roll of the fallen.",
                            "{=BC_TaskStewardVow}Take the steward's account and seek an audience.");
                        break;
                    }
                    Hearing(task, "{=BC_TaskVowCase}A lord promised bread for the families of the fallen. His steward offers a feast for the veterans instead. The widows wait outside.",
                        "{=BC_TaskVowBread}Have the steward weigh out the promised bread.", "{=BC_TaskVowFeast}Let the feast stand in place of the vow.",
                        "{=BC_TaskFeastDelay}There is no bread left for the widows. The steward must send for another baking.");
                    break;
                case Chaplaincy.Concord:
                    Hearing(task, "{=BC_TaskConcordCase}Two congregations claim the same spring. The old keeper recalls that each drew water there at a different hour.",
                        "{=BC_TaskConcordHours}Restore the hours witnessed by the keeper.", "{=BC_TaskConcordVote}Give the spring to the more numerous congregation.",
                        "{=BC_TaskSpringDelay}The smaller congregation bars the path. The old keeper will bring the elders back to hear the customary hours.");
                    break;
                case "spymaster_counter_espionage":
                    Hearing(task, "{=BC_TaskSealCase}A courier presents a sound seal, yet the hand on the letter is not that of the royal clerk. He asks to see the muster rolls.",
                        "{=BC_TaskSealWait}Keep him waiting while a rider checks his warrant.", "{=BC_TaskSealAllow}Send him to the captain under escort.",
                        "{=BC_TaskCourierDelay}The captain knows the seal but not the bearer. A rider must fetch the clerk who issued the warrant.");
                    break;
                case "seneschal_restore_order":
                    Hearing(task, "{=BC_TaskCourtCase}The watch has taken a second toll from every cart this week. The captain swears it paid for repairs to the walls. The masons say they have yet to see a coin.",
                        "{=BC_TaskRefund}Have the captain repay the carters. [3 loyalty]", "{=BC_TaskSeize}Put the captain under guard and seize the tolls. [1 loyalty, 2 security]");
                    break;
                case "seneschal_audit_vassals":
                    Hearing(task, "{=BC_TaskAuditCase}The clerk lays out two receipts bearing the same seal. One says the missing tribute went to the garrison. The other makes no mention of it.",
                        "{=BC_TaskRolls}Fetch the garrison's pay rolls.", "{=BC_TaskBook}Accept the receipt bearing the garrison's mark.",
                        "{=BC_TaskRollDelay}The captain has already drawn his pay. He demands a hearing and will bring his own rolls.");
                    break;
                case "chancellor_fabricate_grievances":
                    Hearing(task, "{=BC_TaskCharterCase}The archivist unrolls two charters. The more generous grant bears the seal of a man who died a year before the ink was laid.",
                        "{=BC_TaskSeal}Take the older, lesser grant.", "{=BC_TaskGrant}Send the larger grant to court.",
                        "{=BC_TaskGrantDelay}The clerk spots the false seal and refuses to make a copy. The archivist must bring the older grant back from the vault.");
                    break;
                case "spymaster_uncover_dissent":
                    Hearing(task, "{=BC_TaskDissentCase}Your informant knows the stable where the couriers change horses. Not one of them knows the name of the lord who pays them.",
                        "{=BC_TaskTrail}Follow the next rider to his master.", "{=BC_TaskArrest}Arrest the couriers in the square.",
                        "{=BC_TaskTrailDelay}The riders have no names to give you. Your informant needs another night to find out where the next courier will change horses.");
                    break;
                case "spymaster_sow_rumors":
                    Hearing(task, "{=BC_TaskRumorCase}A merchant in your pay wonders why anyone would believe he knows what passes behind the doors of a rival court.",
                        "{=BC_TaskWhisper}Have him credit a talkative servant over a cup of wine.", "{=BC_TaskHerald}Let him say he heard it from a royal envoy.",
                        "{=BC_TaskRumourDelay}His listeners want to know which envoy. Your merchant slips away and sends for a servant from the paymaster's household.");
                    break;
            }
        }

        private void SecondHearing(CouncilBrief task)
        {
            switch (task.Duty)
            {
                case CouncilBrief.Muster:
                    Hearing(task, "{=BC_TaskMusterHarvest}The village headmen have sent the same men twice, once with spears and once with bows. If all the hands on the rolls come to drill together, no one will be left to bring in the harvest.",
                        "{=BC_TaskMusterRelief}Drill half the households at dawn and the rest at dusk.",
                        "{=BC_TaskMusterFull}Call the whole levy at noon. I want a true count.",
                        "{=BC_TaskHarvestDelay}Only the oldest men turn out at noon. The headmen ask for time to muster the rest in shifts.");
                    break;
                case "seneschal_audit_vassals":
                    Hearing(task, "{=BC_TaskAuditChest}The reeve shows you a chest of clipped silver. He insists the weight was true when it left the mint.",
                        "{=BC_TaskWeigh}Weigh the coins against the royal standard.", "{=BC_TaskCount}Count the coins and seal the chest.",
                        "{=BC_TaskWeighDelay}Every coin is present, yet a porter lifts the chest with one hand. The mint must send its weights.");
                    break;
                case "seneschal_restore_order":
                    Hearing(task, "{=BC_TaskPasture}A bailiff has fenced off the common pasture. The villagers bring an old grant allowing their flocks to graze there until winter.",
                        "{=BC_TaskPastureGrant}Uphold the grant until winter. [3 loyalty]", "{=BC_TaskPastureRent}Open the gate and post a guard. [1 loyalty, 2 security]");
                    break;
                case "chancellor_fabricate_grievances":
                    Hearing(task, "{=BC_TaskBoundary}An old grant marks the river as the boundary. The miller says the flood moved its course within his father's lifetime.",
                        "{=BC_TaskOldRiver}Trace the old riverbed with the miller.", "{=BC_TaskNewRiver}Use the present bank as proof of the old boundary.",
                        "{=BC_TaskFloodDelay}Your line runs through the middle of an old granary. The miller offers to walk the former bank at first light.");
                    break;
                case "spymaster_uncover_dissent":
                    Hearing(task, "{=BC_TaskPaymaster}Your men found a purse beneath a loose stone. Someone collects it each week, but nobody knows who leaves it there.",
                        "{=BC_TaskWatchStone}Leave it and set a watch on the lane.", "{=BC_TaskTakePurse}Confiscate the purse and seal the hiding place.",
                        "{=BC_TaskSilverDelay}The hiding place is abandoned. Your men ask for another night to follow the collector.");
                    break;
                case "spymaster_sow_rumors":
                    Hearing(task, "{=BC_TaskTwoLetters}Two traders offer to carry your story. Both have been given letters in the same hand and will lodge at the same inn.",
                        "{=BC_TaskSeparate}Send one by a different road, with no letter.", "{=BC_TaskTogether}Have them swear to the same account together.",
                        "{=BC_TaskLettersDelay}The two accounts sound rehearsed even to you. Give the traders time to find separate caravans.");
                    break;
                case "spymaster_counter_espionage":
                    Hearing(task, "{=BC_TaskPassword}The guards have changed the watchword as ordered. A kitchen boy recites it to you before the new watch has even arrived.",
                        "{=BC_TaskGuardWord}Give the new word to the watch in person.", "{=BC_TaskGuardPunish}Question the boy before changing the word.",
                        "{=BC_TaskGuardDelay}Half the kitchens know the word by now. The captain must recall every sentry before the next watch.");
                    break;
                case Chaplaincy.Spread:
                    Hearing(task, "{=BC_TaskLanguage}The crowd has fallen silent. An elder confides that few understand the tongue of the visiting preacher.",
                        "{=BC_TaskInterpret}Ask the elder to interpret for his neighbours.", "{=BC_TaskRepeat}Ask the preacher to teach a familiar hymn.",
                        "{=BC_TaskSermonDelay}The crowd knows the tune but not the words. The elder offers to prepare a translation.");
                    break;
                case Chaplaincy.Devotion:
                    Hearing(task, "{=BC_TaskBridgeVow}A noble pledged to rebuild the pilgrims' bridge. His heir offers a fine stone bearing the family arms, but the crossing is still unsafe.",
                        "{=BC_TaskBridgePlanks}Have the crossing made safe before it is adorned.", "{=BC_TaskBridgeStone}Accept the stone in fulfilment of the vow.",
                        "{=BC_TaskPilgrimDelay}No pilgrim dares cross the bridge. The heir sends for the carpenters at last.");
                    break;
                case Chaplaincy.Concord:
                    Hearing(task, "{=BC_TaskProcession}A procession will pass a house of mourning. The family asks for silence at the door, and the worshippers insist on their customary route.",
                        "{=BC_TaskSilence}Keep the route, but have the singers fall silent there.", "{=BC_TaskTurnBack}Forbid the procession to enter the street.",
                        "{=BC_TaskMournerDelay}The procession stops at the corner. The mourners offer to meet the singers before they pass again.");
                    break;
            }
        }

        private void Hearing(CouncilBrief task, string question, string prudent, string rash, string setback = null)
        {
            var place = Settlement.CurrentSettlement;
            bool returning = task.ReviewDay(place) > 0;
            var answers = new List<InquiryElement>
            {
                new InquiryElement(true, new TextObject(prudent).ToString(), null)
            };
            if (!returning) answers.Add(new InquiryElement(false, new TextObject(rash).ToString(), null));
            if (MBRandom.RandomFloat < .5f) answers.Reverse();
            var body = new TextObject(question).SetTextVariable("COUNT", task.Quantity);
            if (returning)
                body = new TextObject("{=BC_TaskRecalled}The hearing at {PLACE} resumes. All present are ready to carry out your decision.")
                    .SetTextVariable("PLACE", place.Name);
            else if (setback != null && task.Due <= CampaignTime.Now.ToDays + 1)
                body = new TextObject("{=BC_TaskLastChance}{CASE}\nThere is no time for a second hearing before your report is due.")
                    .SetTextVariable("CASE", body);
            Choose(task, body, answers, answer =>
            {
                if (place != Settlement.CurrentSettlement || task.ReviewDay(place) > CampaignTime.Now.ToDays
                    || task.Delivery && !HasGoods(task)) return;
                bool firstChoice = (bool)answer;
                if (!firstChoice && setback != null)
                {
                    if (task.Due <= CampaignTime.Now.ToDays + 1)
                    {
                        _councilQuest.Record(new TextObject(setback));
                        FinishTask(task, false);
                        return;
                    }
                    task.Defer(place, (float)CampaignTime.Now.ToDays);
                    var notice = new TextObject("{=BC_TaskSetback}{WHY}\n{RETURN}")
                        .SetTextVariable("WHY", new TextObject(setback)).SetTextVariable("RETURN", task.ReviewNotice(place));
                    _councilQuest.Record(notice);
                    InformationManager.DisplayMessage(new InformationMessage(notice.ToString()));
                    return;
                }
                CompleteStop(task, place, () =>
                {
                    if (task.Contact != null && !firstChoice) task.Missteps |= task.StopAt(place);
                    if (task.Duty == "seneschal_restore_order")
                    {
                        place.Town.Loyalty += firstChoice ? 3f : 1f;
                        if (!firstChoice) place.Town.Security += 2f;
                    }
                    if (task.Duty == CouncilBrief.Muster) place.Militia += 3f;
                    if (task.Delivery)
                    {
                        MobileParty.MainParty.ItemRoster.AddToCounts(Cargo(task), -task.Quantity);
                        place.Town.BoostBuildingProcess += task.Quantity * 20;
                    }
                });
            });
        }

        private void Choose(CouncilBrief task, TextObject body, List<InquiryElement> answers, Action<object> apply)
        {
            MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(task.Title.ToString(), body.ToString(),
                answers, true, 1, 1, new TextObject("{=BC_TaskAnswer}Give your answer").ToString(),
                new TextObject("{=BC_TaskNotYet}Not yet").ToString(), choice =>
                {
                    if (AtTaskSite(task) && choice?.Count == 1 && answers.Contains(choice[0])) apply(choice[0].Identifier);
                }, null), true);
        }
    }
}
