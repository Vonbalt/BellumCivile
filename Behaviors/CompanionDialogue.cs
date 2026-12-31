using System;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Conversation;
using TaleWorlds.CampaignSystem.Conversation.Persuasion;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    public sealed partial class CompanionLoyaltyBehavior
    {
        private CompanionService _speaker;
        private PersuasionOptionArgs[] _arguments;
        private const string Reply = "{=!}{BC_CL_REPLY}";
        private static Hero Partner => Hero.OneToOneConversationHero;
        private bool Talking => Enabled && _speaker != null && _speaker.Member == Partner && Retainer(Partner);
        private bool Quarrel => Talking && _speaker.Subject == CampIssue.Quarrel && Retainer(_speaker.Rival)
            && _speaker.Notice == ServiceNotice.Objection;
        private bool Resigning => Talking && (_speaker.Notice == ServiceNotice.Resignation || _speaker.Notice == ServiceNotice.Audience);
        private bool Arguing() => Talking && _arguments != null && ConversationManager.GetPersuasionIsActive();

        private static bool Say(TextObject text, string key = "BC_CL_REPLY")
        {
            MBTextManager.SetTextVariable(key, text);
            return true;
        }

        private void EndArguments()
        {
            if (_arguments == null) return;
            _arguments = null;
            if (ConversationManager.GetPersuasionIsActive()) ConversationManager.EndPersuasion();
        }

        private void CloseTalk()
        {
            _campTalk = null;
            EndArguments();
            ClearOffer();
            _silverOffer = 0;
            _speaker = null;
        }

        private bool Start(ServiceNotice notice)
        {
            if (!Enabled || Partner == null) return false;
            var s = _speaker;
            if (notice == ServiceNotice.Resignation && s == null && Find(Partner)?.Notice == ServiceNotice.Audience)
                s = _speaker = Find(Partner);
            if (!Talking || !(s.Notice == notice || notice == ServiceNotice.Resignation && s.Notice == ServiceNotice.Audience)) return false;
            if (notice == ServiceNotice.Objection) return Say(Line(s, Objection(s)));
            if (notice == ServiceNotice.Praise) return Say(Line(s, Praise(s)));
            return Say(Petition(s));
        }

        private TextObject Petition(CompanionService s)
        {
            bool warning = s.Notice == ServiceNotice.Warning;
            var traits = PoliticalContextBehavior.For(s.Member);
            string text = warning
                ? traits.Fidelity > 0 ? "{=BC_CL_WarnLoyal}{CAUSE} I owe you much, Captain. I had best tell you now, while I still think that debt worth paying."
                : "{=BC_CL_Warn}{CAUSE} I haven't packed my things yet, Captain. But I've begun to think about what I'd take."
                : s.Notice == ServiceNotice.Audience ? "{=BC_CL_Audience}You asked to hear it from my own lips. Very well. {CAUSE} I want my release.\n{TERMS}"
                : Contract(s.Member) != null ? "{=BC_CL_Bound}{CAUSE} I know how long my bond has yet to run. I ask you to release me from it, Captain.\n{TERMS}"
                : traits.Resolve > 0 ? "{=BC_CL_QuitBold}{CAUSE} I came to tell you myself. Find someone else to take my place.\n{TERMS}"
                : "{=BC_CL_Quit}{CAUSE} I think we'd both sleep easier if we parted ways. Will you give me leave to go?\n{TERMS}";
            return Line(s, text).SetTextVariable("CAUSE", Line(s, Cause(s)))
                .SetTextVariable("TERMS", warning ? string.Empty : PartingTerms(s));
        }

        private int _silverOffer;
        internal static int RetentionPrice(int currentHire, int opinion) =>
            (int)Math.Min(int.MaxValue, Math.Max(500L, currentHire) * Math.Max(100L, 60L - opinion) / 100);

        private static int Price(CompanionService s) => RetentionPrice(HiringPrice(s.Member), Opinion(s.Member));

        private static bool WillTakeSilver(CompanionService s) =>
            !(Trait(s.Member, DefaultTraits.Honor) > 0 && (s.Subject == CampIssue.Devastation || s.Subject == CampIssue.Execution));

        private static void Pay(CompanionService s, int offered)
        {
            if (PaymentObstacle(s, offered) != null) return;
            GiveGoldAction.ApplyBetweenCharacters(Hero.MainHero, s.Member, offered);
            Stay(s);
        }

        private static void Enforce(CompanionService s)
        {
            if (Contract(s.Member) == null) return;
            Remember(s.Member, -10, "contract", 2);
            s.Notice = ServiceNotice.Bound;
        }

        private static void DriveOut(CompanionService s)
        {
            Remember(s.Member, -10, "insult", 3);
            Leave(s, Parting.Hostile);
        }

        private static TextObject PaymentObstacle(CompanionService s, int offered) =>
            !WillTakeSilver(s) ? new TextObject("{=BC_CL_Refuses}No purse could make amends for that bloodshed.")
            : offered <= 0 || Hero.MainHero.Gold < offered ? new TextObject("{=BC_CL_Poor}You lack the silver.") : null;

        private bool OfferSilver()
        {
            if (!Resigning) return false;
            _silverOffer = Price(_speaker);
            return Say(Line(_speaker, "{=BC_CL_Offer}Stay, and take these {GOLD} denars in earnest of better days.")
                .SetTextVariable("GOLD", _silverOffer), "BC_CL_OFFER");
        }

        private bool PaymentHint(out TextObject hint)
        {
            hint = PaymentObstacle(_speaker, _silverOffer);
            return hint == null;
        }

        private void Dialogues(CampaignGameStarter c)
        {
            HiringDialogues(c);
            const string complain = "bc_cl_complain", resign = "bc_cl_resign", done = "close_window",
                intro = "bc_cl_intro", argue = "bc_cl_argue", answer = "bc_cl_answer", farewell = "bc_cl_farewell";
            c.AddDialogLine("bc_cl_complaint", "start", complain, Reply, () => Start(ServiceNotice.Objection), null, 400);
            c.AddDialogLine("bc_cl_praise", "start", done, Reply, () => Start(ServiceNotice.Praise), () => Clear(_speaker), 400);
            c.AddDialogLine("bc_cl_warning", "start", complain, Reply, () => Start(ServiceNotice.Warning), null, 400);
            c.AddDialogLine("bc_cl_leave", "start", resign, Reply, () => Start(ServiceNotice.Resignation), null, 400);
            c.AddDialogLine("bc_cl_stayed", "start", "hero_main_options", Reply, StayedGreeting, () => Find(Partner).Stayed = Parting.None, 125);
            c.AddDialogLine("bc_cl_follow", "start", "hero_main_options", Reply, PromiseGreeting, () => Find(Partner).FollowUp = 0, 124);
            c.AddDialogLine("bc_cl_return", "start", "hero_main_options", Reply, OldCaptain, null, 125);

            c.AddPlayerLine("bc_cl_side", complain, "bc_cl_sided", "{=!}{BC_CL_SIDE}",
                () => Quarrel && Say(Line(_speaker, "{=BC_CL_Side}You have my ear. I'll have a word with {RIVAL}."), "BC_CL_SIDE"),
                () => Mediate(_speaker, 1));
            c.AddDialogLine("bc_cl_sided", "bc_cl_sided", done, "{=BC_CL_Sided}Thank you, Captain. I'd rather have it settled by you than by a pair of drawn blades.", null, null);
            c.AddPlayerLine("bc_cl_against", complain, "bc_cl_opposed", "{=!}{BC_CL_AGAINST}",
                () => Quarrel && Say(Line(_speaker, "{=BC_CL_Against}I trust {RIVAL}. You'll have to make your peace with that."), "BC_CL_AGAINST"),
                () => Mediate(_speaker, -1));
            c.AddDialogLine("bc_cl_opposed", "bc_cl_opposed", done, "{=BC_CL_Opposed}Well, now I know where I stand.", null, null);
            c.AddPlayerLine("bc_cl_mediate", complain, intro, "{=BC_CL_Mediate}There is good in you both. Hear me out before you make an enemy.", () => Quarrel, BeginArguments, 120);
            foreach (string token in new[] { complain, resign })
                c.AddPlayerLine(token + "_word", token, "bc_cl_pledge", "{=!}{BC_CL_PLEDGE}",
                    () => Talking && MayPromise(_speaker) && Say(Promise(_speaker, _speaker.Subject), "BC_CL_PLEDGE"),
                    () => Pledge(_speaker), 115,
                    (out TextObject hint) => { hint = PromiseHint(_speaker); return true; }, null);
            c.AddDialogLine("bc_cl_final", "bc_cl_pledge", done,
                "{=BC_CL_Final}I'll stay for that. But if you break this promise, Captain, don't expect me to ask your leave again.",
                () => _speaker.Final, null, 130);
            c.AddDialogLine("bc_cl_pledge", "bc_cl_pledge", done,
                "{=BC_CL_Pledged}Very well. I'll hold you to it.", null, null);
            c.AddPlayerLine("bc_cl_warning_heard", complain, "bc_cl_heard",
                "{=BC_CL_Heed}I'm glad you spoke plainly. Give me a little time to set things right.",
                () => _speaker.Notice == ServiceNotice.Warning, () => Warn(_speaker), 110);
            c.AddDialogLine("bc_cl_heard", "bc_cl_heard", done, "{=BC_CL_Heard}I hope you will. It took some doing to come and tell you.", null, null);
            bool Complaint(CampIssue issue) => Talking && _speaker.Notice == ServiceNotice.Objection && _speaker.Subject == issue;
            c.AddPlayerLine("bc_cl_battle", complain, "bc_cl_battle_reply",
                "{=BC_CL_BattleAnswer}I thought it the lesser evil. I'm glad you saw to the wounded, theirs as well as ours.",
                () => Complaint(CampIssue.FieldAttack), () => Clear(_speaker), 105);
            c.AddDialogLine("bc_cl_battle_reply", "bc_cl_battle_reply", done,
                "{=BC_CL_BattleReply}A thirsty man calls out for water much the same whichever colors he wears.", null, null);
            c.AddPlayerLine("bc_cl_works", complain, "bc_cl_works_reply",
                "{=BC_CL_WorksAnswer}Better to carry timber up to the walls than carry our friends back from them.",
                () => Complaint(CampIssue.SiegeWorks), () => Clear(_speaker), 105);
            c.AddDialogLine("bc_cl_works_reply", "bc_cl_works_reply", done,
                "{=BC_CL_WorksReply}Well, when you put it like that... I suppose a few blisters will mend.", null, null);
            c.AddPlayerLine("bc_cl_road", complain, "bc_cl_road_reply",
                "{=BC_CL_RoadAnswer}I can't say when we'll turn back. Come sit by my fire tonight and tell me about home.",
                () => Complaint(CampIssue.ForeignTown), () => Clear(_speaker), 105);
            c.AddDialogLine("bc_cl_road_reply", "bc_cl_road_reply", done,
                "{=BC_CL_RoadReply}I'd like that, Captain. Mind you, once I get started we may be there till dawn.", null, null);
            c.AddPlayerLine("bc_cl_order", complain, "bc_cl_orders",
                "{=BC_CL_Orders}I've heard you. The command is mine, and I expect you to do your duty.", null, () => AnswerComplaint(false), 75);
            c.AddDialogLine("bc_cl_orders", "bc_cl_orders", done, "{=BC_CL_Obey}Aye, Captain. You have my service.", null, null);
            c.AddPlayerLine("bc_cl_threat", complain, "bc_cl_quiet",
                "{=BC_CL_Threat}Speak out of turn again and you'll answer for it.", null, () => AnswerComplaint(true), 70);
            c.AddDialogLine("bc_cl_quiet", "bc_cl_quiet", done, "{=BC_CL_Quiet}I see. I'll keep my counsel, then.", null, null);

            c.AddPlayerLine("bc_cl_talk", resign, intro, "{=BC_CL_Reconcile}Before you go, let me tell you why I'd have you stay.", () => Resigning, BeginArguments, 125,
                (out TextObject hint) => { hint = new TextObject("{=BC_CL_LastChance}If you cannot persuade them, the household will leave."); return true; }, null);
            c.AddPlayerLine("bc_cl_pay", resign, "bc_cl_paid", "{=!}{BC_CL_OFFER}",
                OfferSilver, () => Pay(_speaker, _silverOffer), 100, PaymentHint, null);
            c.AddDialogLine("bc_cl_paid", "bc_cl_paid", done, "{=BC_CL_Paid}I'll take the silver. As for the better days, I'll give you a chance to show me.", null, null);
            c.AddPlayerLine("bc_cl_enforce", resign, "bc_cl_bound", "{=BC_CL_Demand}Your household gave its bond. I expect it to be honored.",
                () => Resigning && Contract(Partner) != null, () => Enforce(_speaker));
            c.AddDialogLine("bc_cl_bound", "bc_cl_bound", done, "{=BC_CL_Enforced}You'll have every day you're owed. Ask me again when the bond runs out.", null, null);
            c.AddPlayerLine("bc_cl_release", resign, farewell, "{=BC_CL_Free}Go with my blessing. I release you from my service.", null, () => Leave(_speaker, Parting.Peaceful));
            c.AddPlayerLine("bc_cl_banish", resign, "bc_cl_banished", "{=BC_CL_Banish}Then get out of my sight, and never darken my door again.", null, () => DriveOut(_speaker), 70);
            c.AddDialogLine("bc_cl_banished", "bc_cl_banished", done, "{=BC_CL_Banished}Gladly. May your next recruit have better luck.", null, null);
            c.AddDialogLine(farewell, farewell, done, "{=BC_CL_Farewell}Then we part in peace. Fare you well, Captain.", null, null);

            c.AddDialogLine(intro, intro, argue, "{=BC_CL_Listen}I'm listening.", Arguing, null);
            FactionAppeals.AddArguments(c, "bc_cl_case_", "BC_CL_ARG_", argue, answer, Arguing, i => _arguments[i]);
            c.AddPlayerLine("bc_cl_end", argue, "bc_cl_stop", "{=BC_CL_Stop}No. I've said enough.", null, () => Finish(false), 50);
            c.AddDialogLine("bc_cl_stop", "bc_cl_stop", done, Reply, () => Say(Result(_speaker)), null);
            bool Exhausted() => Arguing() && (ConversationManager.GetPersuasionIsFailure() || _arguments.All(a => a.IsBlocked)
                || ConversationManager.GetPersuasionChosenOptions().LastOrDefault()?.Item2 == PersuasionOptionResult.CriticalFailure);
            string verdict = DeliberationDialogueHelper.AddFinalReaction(c, answer, Exhausted, personal: true);
            c.AddDialogLine("bc_cl_won", verdict, done, Reply, () => Arguing() && ConversationManager.GetPersuasionProgressSatisfied()
                && Say(Line(_speaker, Quarrel ? "{=BC_CL_MadePeace}Very well. I'll take a cup over to {RIVAL} tonight. If I can keep my temper, perhaps we can settle this."
                    : "{=BC_CL_Stay}I hadn't thought of it that way. Give me my watch as usual tonight, Captain.")), () => Finish(true), 150);
            c.AddDialogLine("bc_cl_lost", verdict, done, Reply, () => Exhausted()
                && Say(Result(_speaker)), () => Finish(false), 140);
            c.AddDialogLine("bc_cl_more", answer, argue, Reply, () => Arguing() && Say(Line(_speaker,
                ConversationManager.GetPersuasionChosenOptions().LastOrDefault()?.Item2 == PersuasionOptionResult.Failure
                    ? "{=BC_CL_Doubt}That may be how it looks to you. What else have you to say?"
                    : "{=BC_CL_Continue}There's something in that. Go on.")), null);
            foreach (string token in new[] { intro, answer, verdict })
                c.AddDialogLine(token + "_later", token, done, "{=BC_CL_Later}We'll speak another time.", null, EndArguments, 40);

            foreach (string token in new[] { "companion_role", "hero_main_options" })
                c.AddPlayerLine("bc_cl_fire_" + token, token, "bc_cl_confirm", "{=BC_CL_Dismiss}I think it may be time we parted ways.",
                    () => Enabled && Retainer(Partner) && !Partner.IsChild && !Pending(Partner) && !ProtectedEstate(Partner)
                        && (token == "companion_role") == Partner.IsPlayerCompanion && Partner.PartyBelongedTo?.IsInNavalAutoTravel != true,
                    () => _speaker = Entry(Partner));
            c.AddDialogLine("bc_cl_confirm", "bc_cl_confirm", "bc_cl_decide", Reply, () => Talking &&
                Say(Line(_speaker, "{=BC_CL_Confirm}Have you made up your mind, Captain? There's more to it than handing back a sword.\n{TERMS}")
                    .SetTextVariable("TERMS", PartingTerms(_speaker))), null);
            c.AddPlayerLine("bc_cl_dismiss", "bc_cl_decide", "bc_cl_dismissed", "{=BC_CL_ConfirmYes}Yes. Your service here is at an end.", null,
                () => Leave(_speaker, Parting.Dismissed));
            c.AddDialogLine("bc_cl_dismissed", "bc_cl_dismissed", done, "{=BC_CL_Dismissed}So be it. I'll see to my things.", null, null);
            c.AddPlayerLine("bc_cl_cancel", "bc_cl_decide", "bc_cl_cancelled", "{=BC_CL_ConfirmNo}No. Keep your place. I spoke too soon.", null, CloseTalk);
            c.AddDialogLine("bc_cl_cancelled", "bc_cl_cancelled", "hero_main_options", "{=BC_CL_Cancelled}Very well. Is there anything else?", null, null);
        }

        private void AnswerComplaint(bool threat)
        {
            if (threat) Remember(Partner, -5, "dismissed");
            if (_speaker.Notice == ServiceNotice.Warning) Warn(_speaker);
            else Clear(_speaker);
        }

        private bool StayedGreeting()
        {
            if (!Enabled || _speaker != null || !Retainer(Partner)) return false;
            var s = Find(Partner);
            return s != null && s.Stayed != Parting.None && Say(Line(s, s.Stayed == Parting.Peaceful
                ? "{=BC_CL_Stayed}I saw {PARENT} off. I gave my own word to serve you, and I'll keep it. I hope you'll understand if I'm poor company tonight."
                : s.Stayed == Parting.BrokenWord ? "{=BC_CL_StayedWord}{PARENT} told me what you promised. I'll keep my own word, Captain. I wish I could say as much for you."
                : "{=BC_CL_StayedAngry}I know what passed between you and {PARENT}. I have duties here still, but don't ask me to be glad of it.")
                .SetTextVariable("PARENT", s.Parent?.Name ?? TextObject.GetEmpty()));
        }

        private bool PromiseGreeting()
        {
            if (!Enabled || _speaker != null || !Retainer(Partner)) return false;
            var s = Find(Partner);
            return s != null && s.FollowUp != 0 && !s.Negotiating && Say(Line(s, s.FollowUp > 0
                ? "{=BC_CL_Thanks}I owe you a word of thanks. When you made that promise I had my doubts. I'm glad to have been wrong."
                : s.FollowUp < -1 ? "{=BC_CL_Twice}The first time you broke your word, I blamed you. This time I blame myself for believing you."
                : "{=BC_CL_Lied}I told the others you'd given me your word. You made a fool of me, Captain."));
        }

        private bool OldCaptain()
        {
            if (Partner == null || Partner.Clan != null || !Partner.IsWanderer) return false;
            if (_released.ContainsKey(Partner))
                return Say(new TextObject(RefusesPlayerOffer(Partner) ? "{=BC_CL_NoReturn}I remember the last time I called you Captain. I've no wish to do so again just yet."
                    : "{=BC_CL_Return}Well met, Captain. It's been a while. Perhaps we'd do better by one another this time."));
            // A child born on campaign has no tavern template story of their own.
            return Wandering(Partner) != null && Say(new TextObject(
                "{=BC_CL_Grown}My name is {NAME}. I grew up among folk who earned their bread by the sword. Now it's my turn.")
                .SetTextVariable("NAME", Partner.Name));
        }

        private static TextObject Result(CompanionService s) => Line(s, s.Negotiating
            ? "{=BC_CL_NotStaying}We've said our piece. I'll gather my things and be on my way."
            : "{=BC_CL_NotFriends}I'll keep the peace in camp, Captain. You can't ask me to like {RIVAL}.");

        private void Finish(bool won)
        {
            EndArguments();
            if (Resigning)
            {
                if (won) Stay(_speaker);
                else Leave(_speaker, Parting.Peaceful);
            }
            else if (won) Mediate(_speaker, 0);
            else Clear(_speaker);
        }

        private void BeginArguments()
        {
            if (!Talking || ConversationManager.GetPersuasionIsActive()) return;
            PoliticalContextBehavior.Parley();
            var h = _speaker.Member;
            var t = PoliticalContextBehavior.For(h);
            int history = _speaker.DishonoredUntil > Now ? -1 : Retainer(_speaker.Friend) ? 1 : 0;
            PersuasionOptionArgs Appeal(string text, TraitObject trait, int fit, int circumstance = 0) =>
                new PersuasionOptionArgs(DefaultSkills.Charm, trait, TraitEffect.Positive,
                    FactionAppeals.Strength(2, true, Trait(h, trait) + fit, circumstance), false, Line(_speaker, text),
                    new[] { Tuple.Create(trait, 1) }, false, false, false);
            _arguments = Quarrel ? new[]
            {
                Appeal("{=BC_CL_M1}Would you let a quarrel at the fire decide who stands beside you in the shield wall?", DefaultTraits.Valor, t.Fidelity),
                Appeal("{=BC_CL_M2}Tell {RIVAL} in private what you've told me. Give a comrade the chance to put it right.", DefaultTraits.Honor, -t.Suspicion + (t.Sociable ? 1 : 0)),
                Appeal("{=BC_CL_M3}Think of the recruits watching you. If you can forgive an insult, perhaps they'll learn to do the same.", DefaultTraits.Mercy, -t.Retribution - t.Severity),
                Appeal("{=BC_CL_M4}If you two come to blows, who profits? Save your strength for the folk who want us dead.", DefaultTraits.Calculating, -t.Resolve)
            } : new[]
            {
                Appeal("{=BC_CL_S1}You gave the others your word as well as me. Some of them still count on it.", DefaultTraits.Honor, t.Fidelity, history),
                Appeal("{=BC_CL_S2}You came to me while there was still a chance to mend things. Give me that chance.", DefaultTraits.Mercy, -t.Retribution, history),
                Appeal("{=BC_CL_S3}Go now and you'll have to earn another captain's trust all over again. Here you have mine.", DefaultTraits.Calculating, t.Restless ? -1 : 0),
                Appeal("{=BC_CL_S4}I need someone at my side with the courage to tell me when I'm wrong. Who else will do it?", DefaultTraits.Valor, t.Ambition)
            };
            ConversationManager.StartPersuasion(2, 1, 0, 2, 1, 0, PersuasionDifficulty.Medium);
        }
    }
}
