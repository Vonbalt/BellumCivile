using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Conversation;
using TaleWorlds.CampaignSystem.Conversation.Persuasion;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    public sealed partial class PrivyCouncilBehavior
    {
        private CouncilBrief _audience;
        private readonly PersuasionOptionArgs[] _appeals = new PersuasionOptionArgs[3];

        private void RegisterCouncilAudiences(CampaignGameStarter starter)
        {
            void Hearing(string duty, string opening, string question, string proof, string plea, string objection,
                string honor, string mercy, string prudence, string doubt, string agree, string refuse)
            {
                string id = "bc_hearing_" + duty;
                bool Available() => TaskInHand?.Duty == duty && CanNegotiate(TaskInHand);
                starter.AddPlayerLine(id, "lord_talk_speak_diplomacy_2", id + "_reply", opening, Available, null, 126);
                starter.AddDialogLine(id + "_reply", id + "_reply", id + "_case", question, null, null);
                starter.AddPlayerLine(id + "_proof", id + "_case", id + "_begin", proof,
                    () => Available() && TaskInHand.HasProof, () => BeginCouncilAppeal(honor, mercy, prudence), 120);
                starter.AddPlayerLine(id + "_plea", id + "_case", id + "_begin", plea,
                    () => Available() && !TaskInHand.HasProof, () => BeginCouncilAppeal(honor, mercy, prudence), 120);
                starter.AddPlayerLine(id + "_back", id + "_case", "lord_pretalk",
                    "{=BC_TaskWait}Let me give the matter some thought.", null, null);
                starter.AddDialogLine(id + "_begin", id + "_begin", id + "_argue", objection, null, null);
                for (int i = 0; i < _appeals.Length; i++)
                {
                    int slot = i;
                    starter.AddPlayerLine(id + "_arg" + i, id + "_argue", id + "_answer",
                        slot == 0 ? honor : slot == 1 ? mercy : prudence, AudienceLive,
                        () => _appeals[slot].BlockTheOption(true), 120 - i,
                        (out TextObject hint) => DeliberationDialogueHelper.Clickable(AudienceLive() && !_appeals[slot].IsBlocked, out hint),
                        () => _appeals[slot]);
                }
                string verdict = DeliberationDialogueHelper.AddFinalReaction(starter, id + "_answer", AppealExhausted);
                starter.AddPlayerLine(id + "_concede", id + "_argue", verdict,
                    "{=BC_TaskConcede}I have nothing more to say on the matter.", AudienceLive,
                    () => { foreach (var appeal in _appeals) appeal.BlockTheOption(true); }, 50);
                starter.AddPlayerLine(id + "_withdraw", id + "_argue", "lord_pretalk",
                    "{=BC_TaskAudienceStale}Forgive me. I no longer speak for the Crown in this matter.",
                    () => !AudienceLive(), EndCouncilAppeal, 50);
                starter.AddDialogLine(id + "_closed", id + "_answer", "lord_pretalk",
                    "{=BC_TaskAudienceClosed}There is nothing more to settle.", () => !AudienceLive(), EndCouncilAppeal, 200);
                starter.AddDialogLine(id + "_won", verdict, "lord_pretalk", agree,
                    () => AudienceLive() && ConversationManager.GetPersuasionProgressSatisfied(), () => ResolveAppeal(true), 150);
                starter.AddDialogLine(id + "_lost", verdict, "lord_pretalk", refuse,
                    () => AudienceLive() && AppealExhausted(), () => ResolveAppeal(false), 140);
                starter.AddDialogLine(id + "_more", id + "_answer", id + "_argue", doubt, null, null);
            }

            Hearing("chancellor_appease_nobles",
                "{=BC_TaskCourtGreeting}I have come on the Crown's behalf, about your petitions.",
                "{=BC_TaskCourtReply}Three times I wrote, and three times I was answered with silence. What am I to make of such an insult?",
                "{=BC_TaskCourtProof}Your letters never reached the Crown. I found all three among the steward's papers, the seals unbroken.",
                "{=BC_TaskCourtPlea}My sovereign heard nothing of your petitions. I cannot tell you whose fault that was.",
                "{=BC_TaskCourtObject}How convenient. Am I to believe a servant would dare disregard the seal of my house?",
                "{=BC_TaskCourtHonor}I give you my word. I would not stake my honour on a lie, even at my sovereign's bidding.",
                "{=BC_TaskCourtMercy}Must one servant's neglect breed lasting enmity between two houses?",
                "{=BC_TaskCourtPrudence}What would the Crown gain by giving offence to a house whose support it may soon need?",
                "{=BC_TaskCourtDoubt}Perhaps. But when I next send a petition, who is to say it will fare any better?",
                "{=BC_TaskCourtAgree}Very well. I shall give your sovereign the benefit of the doubt. See that my petitions get a proper hearing this time.",
                "{=BC_TaskCourtRefuse}Fine words will not restore the respect owed to my house. I shall judge the Crown by its deeds.");

            Hearing("chancellor_improve_foreign_relations",
                "{=BC_TaskForeignGreeting}I would speak of the quarrel between your merchants and our toll keeper.",
                "{=BC_TaskForeignReply}My merchants pay at the bridge. On the far bank your guards put out their hands again. Is this how you welcome friends?",
                "{=BC_TaskForeignProof}Your merchants were telling the truth. One of the guards has confessed and given me the names of the others.",
                "{=BC_TaskForeignPlea}I cannot prove who took the second toll. But I can see to it that no traveller has to pay twice again.",
                "{=BC_TaskForeignObject}And what am I to tell the traders who have sworn never to take that road again?",
                "{=BC_TaskForeignHonor}Give them a tally bearing your mark. Our keeper shall add his own when they pay. I will answer for him.",
                "{=BC_TaskForeignMercy}The small traders cannot afford the mountain road. Let them have their crossing back.",
                "{=BC_TaskForeignPrudence}Send one caravan under both our seals. A single fair crossing will bring the others back.",
                "{=BC_TaskForeignDoubt}You ask me to trust the very men who took their silver. What else can you offer?",
                "{=BC_TaskForeignAgree}Then we shall try it. Tell your keeper to expect my wool merchants before the week is out.",
                "{=BC_TaskForeignRefuse}My merchants will take the long road. At least they know what it costs.");

            Hearing(DefensivePactThreatRules.ChancellorAssignmentId,
                "{=BC_TaskTruceGreeting}I understand there has been some alarm over our banners at the ford.",
                "{=BC_TaskTruceReply}My shepherds saw them three mornings running. How many men have you brought to my border?",
                "{=BC_TaskTruceProof}One patrol, seen three times. Here is the watch roll. You will find the same names on each page.",
                "{=BC_TaskTrucePlea}I have no count of the men. But I bring my sovereign's word that none has orders to cross.",
                "{=BC_TaskTruceObject}And if I send my levies home tonight, what keeps your men on their bank tomorrow?",
                "{=BC_TaskTruceHonor}Let our captains meet at the ford and swear before witnesses to keep to their own banks.",
                "{=BC_TaskTruceMercy}One startled shepherd could set the country ablaze. Let the flocks return before fear gets the better of us.",
                "{=BC_TaskTrucePrudence}Post a lookout on the ridge. You can see every road to the ford from there, without feeding an army.",
                "{=BC_TaskTruceDoubt}That might quiet the shepherds. My captains will want better assurances.",
                "{=BC_TaskTruceAgree}Very well. I shall call off the muster. May it be a long time before we speak of that ford again.",
                "{=BC_TaskTruceRefuse}My levies will stay where they are. Your sovereign may make of that what you will.");

            Hearing(Chaplaincy.Devotion,
                "{=BC_TaskVowGreeting}I have come to speak of a promise you made on the eve of battle.",
                "{=BC_TaskVowReply}I remember. My steward has ordered a feast for the survivors. Surely that will satisfy the Crown?",
                "{=BC_TaskVowProof}I have the names of the households you promised to feed. There is no place for them at your feast.",
                "{=BC_TaskVowPlea}I cannot name every family, but the bread was promised to those who lost someone in the fighting.",
                "{=BC_TaskVowObject}And would you have me turn away the men who fought beside me?",
                "{=BC_TaskVowHonor}You gave your word before those men. Let them see you keep it.",
                "{=BC_TaskVowMercy}A child who has lost a father should not go hungry while the neighbours feast.",
                "{=BC_TaskVowPrudence}Let each veteran carry a loaf to a fallen comrade's door. He will know his own family would be cared for.",
                "{=BC_TaskVowDoubt}There is truth in that. Still, my steward has already laid the tables.",
                "{=BC_TaskVowAgree}Then we shall break the bread together. Send for the families. None shall leave empty-handed.",
                "{=BC_TaskVowRefuse}I shall answer for my vow in my own time. The feast will go ahead as planned.");
        }

        private bool CanNegotiate(CouncilBrief task) => task?.Contact != null && task.Contact == Hero.OneToOneConversationHero
            && task.Pending == 0 && InService(task);

        private bool AudienceLive() => _audience != null && ConversationManager.GetPersuasionIsActive() && CanNegotiate(_audience);

        internal static PersuasionArgumentStrength AppealStrength(bool proof, int fit, int relation)
        {
            int resistance = (proof ? -1 : 1) - Math.Sign(fit) + (relation < -20 ? 1 : relation >= 40 ? -1 : 0);
            if (resistance <= -2) return PersuasionArgumentStrength.VeryEasy;
            if (resistance == -1) return PersuasionArgumentStrength.Easy;
            if (resistance == 0) return PersuasionArgumentStrength.Normal;
            return resistance == 1 ? PersuasionArgumentStrength.Hard : PersuasionArgumentStrength.VeryHard;
        }

        private void BeginCouncilAppeal(string honor, string mercy, string prudence)
        {
            var task = TaskInHand;
            if (!CanNegotiate(task)) return;
            PoliticalContextBehavior.Parley();
            var lines = new[] { honor, mercy, prudence };
            int relation = task.Contact.GetRelation(task.Officer);
            for (int i = 0; i < _appeals.Length; i++)
            {
                var trait = i == 0 ? DefaultTraits.Honor : i == 1 ? DefaultTraits.Mercy : DefaultTraits.Calculating;
                var strength = AppealStrength(task.HasProof, task.Contact.GetTraitLevel(trait), relation);
                _appeals[i] = new PersuasionOptionArgs(DefaultSkills.Charm, trait, TraitEffect.Positive, strength,
                    false, new TextObject(lines[i]), new[] { Tuple.Create(trait, 1) }, false, false, false);
            }
            _audience = task;
            ConversationManager.StartPersuasion(2, 1, 0, 2, 1, 0, PersuasionDifficulty.Medium);
        }

        private bool AppealExhausted() => ConversationManager.GetPersuasionIsFailure()
            || ConversationManager.GetPersuasionChosenOptions()?.LastOrDefault()?.Item2 == PersuasionOptionResult.CriticalFailure
            || _appeals.All(a => a.IsBlocked);

        private void EndCouncilAppeal()
        {
            if (_audience == null) return;
            _audience = null;
            ConversationManager.EndPersuasion();
            Array.Clear(_appeals, 0, _appeals.Length);
        }

        private void CloseCouncilAudience(IEnumerable<CharacterObject> speakers)
        {
            if (_audience == null) return;
            if (_appeals.Any(a => a.IsBlocked))
                ResolveAppeal(ConversationManager.GetPersuasionIsActive() && ConversationManager.GetPersuasionProgressSatisfied());
            else EndCouncilAppeal();
        }

        private void ResolveAppeal(bool agreed)
        {
            var task = _audience;
            EndCouncilAppeal();
            if (task == null || !InService(task)) return;
            if (agreed) RelationMemoryService.ApplyChangeWithDefaultDuration(task.Ruler, task.Contact, 2, false,
                RelationMemorySources.CouncilWork, RelationMemoryScope.Personal);
            FinishTask(task, agreed);
        }
    }
}
