using System;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Conversation;
using TaleWorlds.CampaignSystem.Conversation.Persuasion;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    public partial class SpecificMarriageProposalBehavior
    {
        private Hero _beloved;
        private PersuasionOptionArgs[] _appeals;
        private bool _consented;
        private float _quotedLoss;
        private const string PersonalReply = "{=!}{BC_HOUSEHOLD_REPLY}";

        private void RegisterHouseholdCourtship(CampaignGameStarter starter)
        {
            const string start = "bc_home_woo", offer = start + "_offer", ask = start + "_ask",
                consider = start + "_consider", begin = start + "_begin", argue = start + "_argue",
                answer = start + "_answer", vow = start + "_vow", main = "hero_main_options", stop = start + "_stop";
            const string changed = "{=BC_Home_Changed}Something has come up. We had best speak another time.";
            const string back = "{=BC_Home_Back}Forgive me. Let us speak of something else.";
            starter.AddPlayerLine(start, main, start,
                "{=BC_Home_Private}May we speak in private? There is something I have long wished to ask you.",
                () => !ConversationManager.GetPersuasionIsActive() && IsHouseholdMatch(Hero.OneToOneConversationHero),
                OpenHouseholdTalk, 105, HouseholdTalkHint, null);
            starter.AddDialogLine(start + "_later", start, main,
                "{=BC_Home_Later}If this is about our last conversation, my answer is still the same. Let the matter rest a while.",
                () => LiveTalk() && _declined.TryGetValue(_beloved.StringId, out double until) && until > CampaignTime.Now.ToDays,
                EndHouseholdTalk, 150);
            starter.AddDialogLine(start + "_hear", start, offer,
                "{=BC_Home_Hear}Of course. What is on your mind?", LiveTalk, null);
            starter.AddPlayerLine(offer, offer, ask,
                "{=BC_Home_Ask}I have come to care for you a great deal. Would you consider taking my hand in marriage?", null, null);
            starter.AddPlayerLine(offer + "_back", offer, stop, back, null, EndHouseholdTalk, 80);
            starter.AddDialogLine(ask + "_early", ask, main, PersonalReply, EarlyReply, EndHouseholdTalk, 150);
            starter.AddDialogLine(ask, ask, consider, PersonalReply,
                () => LiveTalk() && Say(CompanionStories.Opening(_beloved)), null);
            starter.AddPlayerLine(consider, consider, begin,
                "{=BC_Home_Free}You owe me no answer on account of your service. Only hear me out.", null, BeginHouseholdAppeal);
            starter.AddPlayerLine(consider + "_back", consider, stop, back, null, EndHouseholdTalk, 80);
            starter.AddDialogLine(begin, begin, argue,
                "{=BC_Home_Listen}Very well. Tell me what sort of life you see for us.", ActiveAppeal, null);
            FactionAppeals.AddArguments(starter, argue + "_", "BC_WOO_ARGUMENT_", argue, answer,
                ActiveAppeal, index => _appeals[index]);
            starter.AddPlayerLine(argue + "_back", argue, stop,
                "{=BC_Home_Stop}I would not have you decide in haste. Let us leave it there.", null, EndHouseholdTalk, 50);
            bool Exhausted() => ActiveAppeal() && (CriticalFailure() || ConversationManager.GetPersuasionIsFailure()
                || _appeals.All(a => a.IsBlocked));
            string verdict = DeliberationDialogueHelper.AddFinalReaction(starter, answer, Exhausted, personal: true);
            starter.AddDialogLine(answer + "_consent", verdict, vow, PersonalReply,
                () => HasConsent() && Say(CompanionStories.Acceptance(_beloved)), AcceptHouseholdSuit, 160);
            starter.AddDialogLine(answer + "_wait", verdict, main,
                "{=BC_Home_Unsure}I believe you mean every word. But I am not yet certain of my own heart, and you deserve better than a doubtful answer.",
                () => ActiveAppeal() && ConversationManager.GetPersuasionProgressSatisfied(), DeclineHouseholdSuit, 150);
            starter.AddDialogLine(answer + "_offended", verdict, main,
                "{=BC_Home_Offended}Is that truly what you think of me? I had thought you knew me better. We are done here.",
                () => ActiveAppeal() && CriticalFailure(), DeclineHouseholdSuit, 140);
            starter.AddDialogLine(answer + "_refuse", verdict, main,
                "{=BC_Home_Refuse}I am glad to serve at your side, but I cannot give you what you ask of me.",
                Exhausted, DeclineHouseholdSuit, 130);
            starter.AddDialogLine(answer + "_more", answer, argue, PersonalReply, MoreToSay, null);
            starter.AddPlayerLine(vow, vow, "close_window", "{=!}{BC_WOO_VOW}", ShowVow, ExchangeVows, 120, VowHint, null);
            starter.AddPlayerLine(vow + "_back", vow, stop,
                "{=BC_Home_NotNow}There is much to consider. Give me a little time before we take our vows.", null, EndHouseholdTalk, 80);
            starter.AddDialogLine(stop, stop, main, "{=BC_Home_Pause}Of course. We can speak of it another time.", null, null);
            foreach (string token in new[] { start, ask, begin, answer, verdict })
                starter.AddDialogLine(token + "_changed", token, main, changed, null, EndHouseholdTalk, 40);
        }

        private static bool HouseholdTalkHint(out TextObject hint)
        {
            hint = null;
            Hero partner = Hero.OneToOneConversationHero;
            if (partner == null) return false;
            if (PersonalRelation(partner) >= MinimumCourtshipRelation) return true;
            hint = new TextObject("{=BC_Home_RelationHint}Your relation with {HERO} must be at least {MIN} before you can propose marriage.")
                .SetTextVariable("HERO", partner.Name).SetTextVariable("MIN", MinimumCourtshipRelation);
            return false;
        }

        private void OpenHouseholdTalk()
        {
            EndHouseholdTalk();
            Hero partner = Hero.OneToOneConversationHero;
            if (!CanWooAtHome(partner)) return;
            _beloved = partner;
            ServiceDays(_beloved);
        }

        private bool LiveTalk() => _beloved != null && _beloved == Hero.OneToOneConversationHero && _suitor == Hero.MainHero
            && _serviceHouse == Clan.PlayerClan && _beloved.Clan == _serviceHouse && BellumCivileOptions.EnableBellumStrategicMarriageLogic;

        private static bool Say(string text)
        {
            MBTextManager.SetTextVariable("BC_HOUSEHOLD_REPLY", new TextObject(text));
            return true;
        }

        private bool EarlyReply()
        {
            if (!LiveTalk()) return false;
            double days = ServiceDays(_beloved);
            if (days >= FirstProposalDay) return false;
            var traits = PoliticalContextBehavior.For(_beloved);
            if (days >= 40) return Say("{=BC_Home_Soon}I confess I have given it some thought myself. Ask me again in a little while. Perhaps then I shall have an answer for you.");
            if (traits.Suspicion > 0) return Say("{=BC_Home_Wary}A few kind words and a full purse tell me little about the person I should be marrying. Give me time to know you better.");
            if (_beloved.GetTraitLevel(DefaultTraits.Valor) > 0) return Say("{=BC_Home_Bold}Marriage? Why, I have scarcely grown used to calling you my captain! Give me a little longer before asking me to call you anything else.");
            if (_beloved.GetTraitLevel(DefaultTraits.Calculating) > 0) return Say("{=BC_Home_Careful}I have yet to see how you bear a turn of bad fortune. I would know that much before binding my life to yours.");
            return Say("{=BC_Home_Early}I should be lying if I said the thought had never crossed my mind. But we have known one another so short a time. Let us not be hasty.");
        }

        private void BeginHouseholdAppeal()
        {
            if (!LiveTalk() || !CanWooAtHome(_beloved) || ServiceDays(_beloved) < FirstProposalDay
                || ConversationManager.GetPersuasionIsActive()) return;
            PoliticalContextBehavior.Parley();
            var traits = PoliticalContextBehavior.For(_beloved);
            var faith = PoliticalContextBehavior.Relationship(_suitor, _beloved);
            int Trait(TraitObject trait) => _beloved.GetTraitLevel(trait);
            PersuasionOptionArgs Appeal(string text, TraitObject trait, int fit, int circumstances = 0) =>
                new PersuasionOptionArgs(DefaultSkills.Charm, trait, TraitEffect.Positive,
                    FactionAppeals.Strength(2, true, fit, circumstances), false, new TextObject(text),
                    new[] { Tuple.Create(trait, 1) }, false, false, false);
            var personal = CompanionStories.Appeal(_beloved);
            _appeals = new[]
            {
                Appeal("{=BC_Home_Affection}When the day's work is done, it is your company I seek. I would have it so for the rest of my days.",
                    DefaultTraits.Mercy, Trait(DefaultTraits.Mercy) + (traits.Sociable ? 1 : 0) - traits.Suspicion),
                Appeal(personal ?? "{=BC_Home_Freedom}I would have an equal at my side. You need surrender neither your sword nor your freedom to take my hand.",
                    DefaultTraits.Honor, Trait(DefaultTraits.Honor) + Trait(DefaultTraits.Valor) + traits.Resolve, personal == null ? 0 : 1),
                Appeal("{=BC_Home_Security}Whatever the next campaign may bring, you would have a home of your own and a voice in all the affairs of my house.",
                    DefaultTraits.Calculating, Trait(DefaultTraits.Calculating) + traits.Ambition - Trait(DefaultTraits.Generosity)),
                Appeal("{=BC_Home_Family}Let us build something that outlasts our days on the road. A home, a family, and a name our children may bear with pride.",
                    DefaultTraits.Generosity, traits.Fidelity + Trait(DefaultTraits.Generosity), traits.MarriageFaith(faith))
            };
            ConversationManager.StartPersuasion(2, 1, 0, 2, 1, 0, PersuasionDifficulty.Medium);
        }

        private bool ActiveAppeal() => _appeals != null && LiveTalk() && ConversationManager.GetPersuasionIsActive();
        private static bool CriticalFailure() => ConversationManager.GetPersuasionChosenOptions()?.LastOrDefault()?.Item2 == PersuasionOptionResult.CriticalFailure;
        private bool HasConsent() => ActiveAppeal() && ConversationManager.GetPersuasionProgressSatisfied()
            && HouseholdInterest(PersonalRelation(_beloved), ServiceDays(_beloved),
                ConversationManager.GetPersuasionChosenOptions().Any(o => o.Item2 == PersuasionOptionResult.CriticalSuccess)) >= HouseholdConsent;

        private bool MoreToSay()
        {
            if (!ActiveAppeal()) return false;
            var choices = ConversationManager.GetPersuasionChosenOptions();
            if (choices.LastOrDefault()?.Item2 == PersuasionOptionResult.Failure)
                return Say("{=BC_Home_Doubt}That is not quite the life I had in mind. Is there aught else you wish to say?");
            return Say(choices.Count() == 1 ? "{=BC_Home_More}I have sometimes imagined it myself. Go on."
                : "{=BC_Home_MoreAgain}And what of the years to come?");
        }

        private void AcceptHouseholdSuit()
        {
            _consented = HasConsent();
            EndAppeal();
            _quotedLoss = ActualCost();
        }

        private static float ActualCost() => Math.Min(Clan.PlayerClan.Renown, DynamicRenownBehavior.Scaled(HouseholdWedding.Cost(Clan.PlayerClan.Tier)));

        private bool ShowVow()
        {
            if (!_consented || !LiveTalk()) return false;
            MBTextManager.SetTextVariable("BC_WOO_VOW", new TextObject(_quotedLoss > 0
                ? "{=BC_Home_VowCost}Then let us be wed. (Lose {COST} renown)"
                : "{=BC_Home_Vow}Then let us be wed.").SetTextVariable("COST", _quotedLoss.ToString("0.##")));
            return true;
        }

        private bool VowHint(out TextObject hint)
        {
            if (!_consented || !LiveTalk() || !CanWooAtHome(_beloved) || ActualCost() != _quotedLoss)
            {
                hint = new TextObject("{=BC_Marriage_AgreementChanged}This marriage can no longer proceed on the agreed terms.");
                return false;
            }
            hint = new TextObject("{=BC_Home_VowHint}{HERO} will join your family. No dowry or alliance is involved.").SetTextVariable("HERO", _beloved.Name);
            return true;
        }

        private void ExchangeVows()
        {
            if (!VowHint(out _) || ServiceDays(_beloved) < FirstProposalDay || !HouseholdWedding.Celebrate(_suitor, _beloved))
                PlayerMarriageAgreementBehavior.Notify(new TextObject("{=BC_Marriage_AgreementChanged}This marriage can no longer proceed on the agreed terms."));
            EndHouseholdTalk();
        }

        private void DeclineHouseholdSuit()
        {
            if (ActiveAppeal())
            {
                _declined[_beloved.StringId] = CampaignTime.Now.ToDays + 21;
                if (CriticalFailure())
                    RelationMemoryService.ApplyChange(_suitor, _beloved, -5, true, RelationMemorySources.OffendedInCourtship, 1f);
            }
            EndHouseholdTalk();
        }

        private void EndAppeal()
        {
            if (_appeals == null) return;
            _appeals = null;
            if (ConversationManager.GetPersuasionIsActive()) ConversationManager.EndPersuasion();
        }

        private void EndHouseholdTalk()
        {
            EndAppeal();
            _beloved = null;
            _consented = false;
        }
    }
}
