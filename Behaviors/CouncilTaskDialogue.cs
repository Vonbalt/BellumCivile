using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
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
                    "{=BC_TaskVisit}Attend to the Crown's business", args =>
                    {
                        var task = TaskInHand;
                        if (!AtTaskSite(task)) return false;
                        if (task.Delivery && !HasGoods(task))
                        {
                            args.IsEnabled = false;
                            args.Tooltip = DeliveryOrder(task, Settlement.CurrentSettlement);
                        }
                        return true;
                    }, args => Attend(TaskInHand), index: 3);
            }

            void Audience(string id, string duty, string opening, string reply)
            {
                starter.AddPlayerLine("bc_audience_" + id, "lord_talk_speak_diplomacy_2", "bc_audience_reply_" + id,
                    opening, () => CanNegotiate(TaskInHand) && TaskInHand.Duty == duty, null, 126);
                starter.AddDialogLine("bc_audience_answer_" + id, "bc_audience_reply_" + id, "bc_council_terms",
                    reply, null, null);
            }
            Audience("court", "chancellor_appease_nobles",
                "{=BC_TaskCourtGreeting}I come on the Crown's behalf. I understand your petitions have gone unanswered.",
                "{=BC_TaskCourtReply}Three petitions, each bearing my seal. If the Crown has an answer for me at last, I would hear it.");
            Audience("foreign", "chancellor_improve_foreign_relations",
                "{=BC_TaskForeignGreeting}I come with an offer of friendship. Our merchants could do good business together if we settled this quarrel over tolls.",
                "{=BC_TaskForeignReply}Friendship, you say? My merchants pay at the bridge, then your guards put out their hands again on the far bank.");
            Audience("truce", DefensivePactThreatRules.ChancellorAssignmentId,
                "{=BC_TaskTruceGreeting}I bring my sovereign's word that the men at the ford have no orders to cross it.",
                "{=BC_TaskTruceReply}My shepherds tell me they have seen your banners three mornings running. What is to keep your lords on their own bank come the fourth?");
            starter.AddPlayerLine("bc_council_pledge", "bc_council_terms", "bc_council_trust",
                "{=BC_TaskPledge}I give you my word. I shall answer for this before the council myself. [10 influence]",
                null, null, 110, CanPledge, null);
            starter.AddPlayerLine("bc_council_appeal", "bc_council_terms", "bc_council_judgement",
                "{=BC_TaskAppealTerms}Let us bring the witnesses together. Better an hour spent hearing them than a season nursing a grievance.",
                null, null);
            starter.AddPlayerLine("bc_council_back", "bc_council_terms", "lord_pretalk",
                "{=BC_TaskWait}Let me give the matter some thought.", null, null);
            starter.AddDialogLine("bc_council_trust", "bc_council_trust", "lord_pretalk",
                "{=BC_TaskTrust}Very well. I shall remember who gave me that assurance.", null, () => Negotiate(true));
            starter.AddDialogLine("bc_council_won", "bc_council_judgement", "lord_pretalk",
                "{=BC_TaskWon}A fair offer. Tell your sovereign I am willing to put this quarrel behind us.",
                () => CanNegotiate(TaskInHand) && WillListen(TaskInHand), () => Negotiate(false), 120);
            starter.AddDialogLine("bc_council_lost", "bc_council_judgement", "lord_pretalk",
                "{=BC_TaskLost}Another hearing, another delay. I have heard promises enough.", null, () => Negotiate(false), 90);
        }

        private bool CanNegotiate(CouncilBrief task) => task?.Contact != null && task.Contact == Hero.OneToOneConversationHero
            && task.Pending == 0 && task.Due > CampaignTime.Now.ToDays && ValidTask(task);

        private bool CanPledge(out TextObject reason)
        {
            reason = new TextObject("{=BC_TaskPledgeCost}You need 10 influence to pledge your word before the council.");
            return Clan.PlayerClan.Influence >= 10f;
        }

        private static bool WillListen(CouncilBrief task) =>
            Hero.MainHero.GetSkillValue(DefaultSkills.Charm) + task.Contact.GetRelation(Hero.MainHero)
                + task.Contact.GetRelation(task.Ruler) / 2 >= 80;

        private void Negotiate(bool pledge)
        {
            var task = TaskInHand;
            if (!CanNegotiate(task) || (pledge && !CanPledge(out _))) return;
            if (pledge) ChangeClanInfluenceAction.Apply(Clan.PlayerClan, -10f);
            bool agreed = pledge || WillListen(task);
            if (agreed) RelationMemoryService.ApplyChangeWithDefaultDuration(task.Ruler, task.Contact, 2, false,
                RelationMemorySources.CouncilWork, RelationMemoryScope.Personal);
            FinishTask(task, agreed);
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
            if (!AtTaskSite(task)) return;
            if (task.Investigation) { QuestionTravellers(task); return; }
            var place = Settlement.CurrentSettlement;
            if (task.Delivery)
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
                            if (task.Grain) place.Town.FoodStocks += task.Quantity;
                            else place.Town.BoostBuildingProcess += task.Quantity * 20;
                        });
                    }, null), true);
                return;
            }
            if (place == task.Second) { SecondHearing(task); return; }
            switch (task.Duty)
            {
                case "chancellor_appease_nobles":
                    Hearing(task, "{=BC_TaskPetitionCase}The steward claims no petition ever reached court. A page recalls carrying three to the steward's own chambers.",
                        "{=BC_TaskPetitionPage}Have the page show you where he left them.", "{=BC_TaskPetitionAccuse}Send word that the steward has betrayed his oath.");
                    break;
                case "chancellor_improve_foreign_relations":
                    Hearing(task, "{=BC_TaskBridgeCase}A merchant says he paid twice at the bridge. The toll keeper produces a single entry. The merchant still has his tally sticks.",
                        "{=BC_TaskBridgeTally}Match the notches against the keeper's tallies.", "{=BC_TaskBridgeLedger}Take the entry in the ledger as proof.");
                    break;
                case DefensivePactThreatRules.ChancellorAssignmentId:
                    Hearing(task, "{=BC_TaskBorderCase}Shepherds saw the same banner pass the ford on three successive mornings. Already people speak of three armies.",
                        "{=BC_TaskBorderPatrol}Ask the watch when each patrol returned.", "{=BC_TaskBorderWarning}Send a warning that three armies are abroad.");
                    break;
                case Chaplaincy.Spread:
                    Hearing(task, "{=BC_TaskPreachCase}The elders offer the market square to your preachers, provided the grain stalls can stay open. It is the last market before the harvest.",
                        "{=BC_TaskPreachMarket}Have them speak when the stalls close.", "{=BC_TaskPreachStalls}Clear the square for the day under royal warrant.");
                    break;
                case Chaplaincy.Devotion:
                    Hearing(task, "{=BC_TaskVowCase}A lord promised bread for the families of the fallen. His steward offers a feast for the veterans instead. The widows wait outside.",
                        "{=BC_TaskVowBread}Have the steward weigh out the promised bread.", "{=BC_TaskVowFeast}Let the feast stand in place of the vow.");
                    break;
                case Chaplaincy.Concord:
                    Hearing(task, "{=BC_TaskConcordCase}Two congregations claim the same spring. The old keeper recalls that each drew water there at a different hour.",
                        "{=BC_TaskConcordHours}Restore the hours witnessed by the keeper.", "{=BC_TaskConcordVote}Give the spring to the more numerous congregation.");
                    break;
                case "spymaster_counter_espionage":
                    Hearing(task, "{=BC_TaskSealCase}A courier presents a sound seal, yet the hand on the letter is not that of the royal clerk. He asks to see the muster rolls.",
                        "{=BC_TaskSealWait}Keep him waiting while a rider checks his warrant.", "{=BC_TaskSealAllow}Honour the seal and let him read the rolls.");
                    break;
                case "seneschal_restore_order":
                    Hearing(task, "{=BC_TaskCourtCase}The watch has taken a second toll from every cart this week. The captain swears it paid for repairs to the walls. The masons say they have yet to see a coin.",
                        "{=BC_TaskRefund}Summon the captain with his accounts.", "{=BC_TaskSeize}Let the captain settle the matter with the masons.");
                    break;
                case "seneschal_audit_vassals":
                    Hearing(task, "{=BC_TaskAuditCase}The clerk lays out two receipts bearing the same seal. One says the missing tribute went to the garrison. The other makes no mention of it.",
                        "{=BC_TaskRolls}Fetch the garrison's pay rolls.", "{=BC_TaskBook}Accept the receipt bearing the garrison's mark.");
                    break;
                case "chancellor_fabricate_grievances":
                    Hearing(task, "{=BC_TaskCharterCase}The archivist unrolls two charters. The more generous grant bears the seal of a man who died a year before the ink was laid.",
                        "{=BC_TaskSeal}Take the older, lesser grant.", "{=BC_TaskGrant}Send the larger grant to court.");
                    break;
                case "spymaster_uncover_dissent":
                    Hearing(task, "{=BC_TaskDissentCase}Your informant knows the stable where the couriers change horses. Not one of them knows the name of the lord who pays them.",
                        "{=BC_TaskTrail}Follow the next rider to his master.", "{=BC_TaskArrest}Arrest the couriers in the square.");
                    break;
                case "spymaster_sow_rumors":
                    Hearing(task, "{=BC_TaskRumorCase}A merchant in your pay wonders why anyone would believe he knows what passes behind the doors of a rival court.",
                        "{=BC_TaskWhisper}Have him credit a talkative servant over a cup of wine.", "{=BC_TaskHerald}Let him say he heard it from a royal envoy.");
                    break;
            }
        }

        private void SecondHearing(CouncilBrief task)
        {
            switch (task.Duty)
            {
                case "seneschal_audit_vassals":
                    Hearing(task, "{=BC_TaskAuditChest}The reeve shows you a chest of clipped silver. He insists the weight was true when it left the mint.",
                        "{=BC_TaskWeigh}Weigh the coins against the royal standard.", "{=BC_TaskCount}Count the coins and seal the chest.");
                    break;
                case "seneschal_restore_order":
                    Hearing(task, "{=BC_TaskPasture}A bailiff has fenced off the common pasture. The villagers bring an old grant allowing their flocks to graze there until winter.",
                        "{=BC_TaskPastureGrant}Uphold the grant until winter.", "{=BC_TaskPastureRent}Lease the land back to the villagers.");
                    break;
                case "chancellor_fabricate_grievances":
                    Hearing(task, "{=BC_TaskBoundary}An old grant marks the river as the boundary. The miller says the flood moved its course within his father's lifetime.",
                        "{=BC_TaskOldRiver}Trace the old riverbed with the miller.", "{=BC_TaskNewRiver}Use the present bank as proof of the old boundary.");
                    break;
                case "spymaster_uncover_dissent":
                    Hearing(task, "{=BC_TaskPaymaster}Your men found a purse beneath a loose stone. Someone collects it each week, but nobody knows who leaves it there.",
                        "{=BC_TaskWatchStone}Leave it and set a watch on the lane.", "{=BC_TaskTakePurse}Confiscate the purse and seal the hiding place.");
                    break;
                case "spymaster_sow_rumors":
                    Hearing(task, "{=BC_TaskTwoLetters}Two traders offer to carry your story. Both have been given letters in the same hand and will lodge at the same inn.",
                        "{=BC_TaskSeparate}Send one by a different road, with no letter.", "{=BC_TaskTogether}Have them swear to the same account together.");
                    break;
                case "spymaster_counter_espionage":
                    Hearing(task, "{=BC_TaskPassword}The guards have changed the watchword as ordered. A kitchen boy recites it to you before the new watch has even arrived.",
                        "{=BC_TaskGuardWord}Give the new word to the watch in person.", "{=BC_TaskGuardPunish}Dismiss the boy and leave the orders unchanged.");
                    break;
                case Chaplaincy.Spread:
                    Hearing(task, "{=BC_TaskLanguage}The crowd has fallen silent. An elder confides that few understand the tongue of the visiting preacher.",
                        "{=BC_TaskInterpret}Ask the elder to interpret for his neighbours.", "{=BC_TaskRepeat}Have the preacher repeat the sermon more slowly.");
                    break;
                case Chaplaincy.Devotion:
                    Hearing(task, "{=BC_TaskBridgeVow}A noble pledged to rebuild the pilgrims' bridge. His heir offers a fine stone bearing the family arms, but the crossing is still unsafe.",
                        "{=BC_TaskBridgePlanks}Have the crossing made safe before it is adorned.", "{=BC_TaskBridgeStone}Accept the stone in fulfilment of the vow.");
                    break;
                case Chaplaincy.Concord:
                    Hearing(task, "{=BC_TaskProcession}A procession will pass a house of mourning. The family asks for silence at the door, and the worshippers insist on their customary route.",
                        "{=BC_TaskSilence}Keep the route, but have the singers fall silent there.", "{=BC_TaskTurnBack}Forbid the procession to enter the street.");
                    break;
            }
        }

        private void Hearing(CouncilBrief task, string question, string prudent, string rash)
        {
            var place = Settlement.CurrentSettlement;
            var answers = new List<InquiryElement>
            {
                new InquiryElement(true, new TextObject(prudent).ToString(), null),
                new InquiryElement(false, new TextObject(rash).ToString(), null)
            };
            if (MBRandom.RandomFloat < .5f) answers.Reverse();
            Choose(task, new TextObject(question), answers, answer =>
            {
                if (place != Settlement.CurrentSettlement) return;
                if (!(bool)answer) { FinishTask(task, false); return; }
                CompleteStop(task, place, () =>
                {
                    if (task.Duty == "seneschal_restore_order") place.Town.Loyalty += 3f;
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
