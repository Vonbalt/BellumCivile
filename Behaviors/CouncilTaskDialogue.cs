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
            && task.Site == Settlement.CurrentSettlement && task.Due > CampaignTime.Now.ToDays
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
                            args.Tooltip = task.Instructions();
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
                "{=BC_TaskCourtGreeting}I come in the Crown's name. Will you hear me out?",
                "{=BC_TaskCourtReply}I have sent petition after petition to court. What good is another fine speech to me?");
            Audience("foreign", "chancellor_improve_foreign_relations",
                "{=BC_TaskForeignGreeting}I bear greetings from my sovereign. There is much our two realms might gain by friendship.",
                "{=BC_TaskForeignReply}So your sovereign says. Yet my merchants complain that your men trouble them at every crossing.");
            Audience("truce", DefensivePactThreatRules.ChancellorAssignmentId,
                "{=BC_TaskTruceGreeting}I have come to put your mind at ease about our intentions on the frontier.",
                "{=BC_TaskTruceReply}I have heard words of peace before, Chancellor. What assurance do I have that your lords will heed them?");
            starter.AddPlayerLine("bc_council_pledge", "bc_council_terms", "bc_council_trust",
                "{=BC_TaskPledge}You have my word. I shall bring the matter before the council myself. [10 influence]",
                null, null, 110, CanPledge, null);
            starter.AddPlayerLine("bc_council_appeal", "bc_council_terms", "bc_council_judgement",
                "{=BC_TaskAppealTerms}Let us hear both sides before we judge. Surely neither of us wishes to make enemies over this.",
                null, null);
            starter.AddPlayerLine("bc_council_back", "bc_council_terms", "lord_pretalk",
                "{=BC_TaskWait}Let me give the matter some thought.", null, null);
            starter.AddDialogLine("bc_council_trust", "bc_council_trust", "lord_pretalk",
                "{=BC_TaskTrust}Very well. I shall hold you to that promise.", null, () => Negotiate(true));
            starter.AddDialogLine("bc_council_won", "bc_council_judgement", "lord_pretalk",
                "{=BC_TaskWon}There is sense in what you say. Tell your sovereign that I will put this matter aside.",
                () => CanNegotiate(TaskInHand) && WillListen(TaskInHand), () => Negotiate(false), 120);
            starter.AddDialogLine("bc_council_lost", "bc_council_judgement", "lord_pretalk",
                "{=BC_TaskLost}And while we talk, the wrong goes unanswered. I have heard enough.", null, () => Negotiate(false), 90);
        }

        private bool CanNegotiate(CouncilBrief task) => task?.Contact != null && task.Contact == Hero.OneToOneConversationHero
            && task.Due > CampaignTime.Now.ToDays && ValidTask(task);

        private bool CanPledge(out TextObject reason)
        {
            reason = new TextObject("{=BC_TaskPledgeCost}Pledging your standing at court costs 10 influence.");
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

        private void Attend(CouncilBrief task)
        {
            if (!AtTaskSite(task)) return;
            if (task.Investigation) { QuestionTravellers(task); return; }
            if (task.Delivery)
            {
                if (!HasGoods(task)) return;
                InformationManager.ShowInquiry(new InquiryData(task.Title.ToString(), task.Instructions().ToString(), true, true,
                    new TextObject("{=BC_TaskHandOver}Unload the goods").ToString(),
                    new TextObject("{=BC_TaskNotYet}Not yet").ToString(), () =>
                    {
                        if (!AtTaskSite(task) || !HasGoods(task)) return;
                        FinishTask(task, true, () =>
                        {
                            MobileParty.MainParty.ItemRoster.AddToCounts(Cargo(task), -task.Quantity);
                            if (task.Grain) task.Site.Town.FoodStocks += task.Quantity;
                            else task.Site.Town.BoostBuildingProcess += task.Quantity * 20;
                        });
                    }, null), true);
                return;
            }
            switch (task.Duty)
            {
                case "seneschal_restore_order":
                    Hearing(task, "{=BC_TaskCourtCase}The watch has taken a second toll from every cart this week. The captain says the walls need repairs. The townsfolk demand their money back.",
                        "{=BC_TaskRefund}Make the captain account for every coin.", "{=BC_TaskSeize}Let the captain take what he needs.");
                    break;
                case "seneschal_audit_vassals":
                    Hearing(task, "{=BC_TaskAuditCase}The clerk lays out two receipts bearing the same seal. One says the missing tribute went to the garrison. The other makes no mention of it.",
                        "{=BC_TaskRolls}Fetch the garrison's pay rolls.", "{=BC_TaskBook}Accept the clerk's account without question.");
                    break;
                case "chancellor_fabricate_grievances":
                    Hearing(task, "{=BC_TaskCharterCase}The archivist unrolls two copies of the charter. The more generous grant bears a seal struck years after the grantor died.",
                        "{=BC_TaskSeal}Take the older, lesser grant.", "{=BC_TaskGrant}Send the larger grant to court.");
                    break;
                case "spymaster_uncover_dissent":
                    Hearing(task, "{=BC_TaskDissentCase}Your informant knows the stable where the couriers change horses. Not one of them knows the name of the lord who pays them.",
                        "{=BC_TaskTrail}Follow the next rider to his master.", "{=BC_TaskArrest}Arrest the couriers in the square.");
                    break;
                default:
                    Hearing(task, "{=BC_TaskRumorCase}The merchant asks how he is to explain his sudden knowledge of another ruler's affairs.",
                        "{=BC_TaskWhisper}Let it slip over a cup of wine.", "{=BC_TaskHerald}Proclaim it in the name of the Crown.");
                    break;
            }
        }

        private void Hearing(CouncilBrief task, string question, string prudent, string rash)
        {
            var answers = new List<InquiryElement>
            {
                new InquiryElement(true, new TextObject(prudent).ToString(), null),
                new InquiryElement(false, new TextObject(rash).ToString(), null)
            };
            if (MBRandom.RandomFloat < .5f) answers.Reverse();
            Choose(task, new TextObject(question), answers, answer =>
            {
                bool success = (bool)answer;
                FinishTask(task, success, () =>
                {
                    if (success && task.Duty == "seneschal_restore_order") task.Site.Town.Loyalty += 3f;
                });
            });
        }

        private void Choose(CouncilBrief task, TextObject body, List<InquiryElement> answers, Action<object> apply)
        {
            MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(task.Title.ToString(), body.ToString(),
                answers, true, 1, 1, new TextObject("{=BC_TaskAnswer}Proceed").ToString(),
                new TextObject("{=BC_TaskNotYet}Not yet").ToString(), choice =>
                {
                    if (AtTaskSite(task) && choice?.Count == 1 && answers.Contains(choice[0])) apply(choice[0].Identifier);
                }, null), true);
        }
    }
}
