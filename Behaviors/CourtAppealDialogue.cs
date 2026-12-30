using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.BarterSystem;
using TaleWorlds.CampaignSystem.BarterSystem.Barterables;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Conversation;
using TaleWorlds.CampaignSystem.Conversation.Persuasion;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Core.ImageIdentifiers;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    public partial class IdeologyBehavior
    {
        private PersuasionOptionArgs[] _courtArguments;
        private CourtGift _gift;

        private void RegisterCourtAppeals(CampaignGameStarter starter)
        {
            const string reply = "bc_court_appeal_reply", name = "bc_court_appeal_name",
                consider = "bc_court_appeal_consider", options = "bc_court_appeal_options",
                begin = "bc_court_appeal_begin", argue = "bc_court_appeal_argue",
                answer = "bc_court_appeal_answer", gift = "bc_court_appeal_gift_result";
            const string closed = "{=BC_CourtAppeal_Closed}I fear matters at court have changed since we last spoke.";
            const string back = "{=BC_Plot_Back}Let us speak of something else.";
            starter.AddPlayerLine("bc_court_appeal_start", "lord_talk_speak_diplomacy_2", reply,
                "{=BC_CourtAppeal_Opening}I would speak with you about your allegiances at court.",
                () => CanApproach(Hero.OneToOneConversationHero, out _, out _), OpenCourtHearing);
            starter.AddDialogLine("bc_court_appeal_already", reply, "lord_pretalk",
                "{=BC_CourtAppeal_Already}I have not forgotten our talk. Give me until the court next convenes to weigh your words.",
                () => HearingValid(_hearing) && PreviousHearing(_hearing)?.Favoured != null, CloseCourtHearing, 150);
            starter.AddDialogLine("bc_court_appeal_limit", reply, "lord_pretalk",
                "{=BC_CourtAppeal_Limit}Word travels quickly at court. You have made quite enough promises this term. Let us see how many you keep before you make another.",
                () => HearingValid(_hearing) && AtCourtLimit(_hearing.Realm), CloseCourtHearing, 140);
            starter.AddDialogLine("bc_court_appeal_reply", reply, name, "{=!}{BC_COURT_HEARING}",
                CourtHearingReply, null, 120);
            starter.AddDialogLine("bc_court_appeal_closed", reply, "lord_pretalk", closed, null, CloseCourtHearing, 50);
            starter.AddPlayerLine("bc_court_appeal_name", name, consider,
                "{=BC_CourtAppeal_Propose}I believe the interests of your house would be better served among the {BC_COURT_PROPOSED}.",
                null, AssessCourtHearing, 120);
            starter.AddPlayerLine("bc_court_appeal_leave", name, "lord_pretalk", back, null, CloseCourtHearing, 90);
            starter.AddDialogLine("bc_court_appeal_consider", consider, options, "{=!}{BC_COURT_RECEPTION}",
                () => CanNegotiate(_hearing), null, 120);
            starter.AddDialogLine("bc_court_appeal_changed", consider, "lord_pretalk", closed, null, CloseCourtHearing, 50);

            starter.AddPlayerLine("bc_court_appeal_charm", options, begin,
                "{=BC_CourtAppeal_Charm}I believe we have more in common than you might think.",
                null, BeginCourtArgument, 120, CanMakeCourtArgument, null);
            starter.AddPlayerLine("bc_court_appeal_gift", options, gift,
                "{=BC_CourtAppeal_Offer}Perhaps a gift might persuade you to give the matter some thought.",
                () => _hearing?.RefusedGift == false, OfferCourtGift, 110);
            starter.AddPlayerLine("bc_court_appeal_back", options, "lord_pretalk", back, null, CloseCourtHearing, 90);
            starter.AddDialogLine("bc_court_appeal_begin_closed", begin, "lord_pretalk", closed,
                () => !CourtArgumentActive(), CloseCourtHearing, 150);
            starter.AddDialogLine("bc_court_appeal_begin", begin, argue,
                "{=BC_CourtAppeal_Hear}Go on, then. Where do you think we see eye to eye?", null, null);
            FactionAppeals.AddArguments(starter, "bc_court_appeal_arg_", "BC_COURT_ARGUMENT_", argue, answer,
                CourtArgumentActive, slot => _courtArguments[slot], UseCourtHearing);
            starter.AddPlayerLine("bc_court_appeal_stop", argue, "lord_pretalk",
                "{=BC_Plot_Stop}Let us leave the matter there for now.", null, CloseCourtHearing, 50);
            starter.AddDialogLine("bc_court_appeal_answer_closed", answer, "lord_pretalk", closed,
                () => !CourtArgumentActive() || !CanNegotiate(_hearing), CloseCourtHearing, 200);
            string verdict = DeliberationDialogueHelper.AddFinalReaction(starter, answer, CourtArgumentsExhausted);
            starter.AddDialogLine("bc_court_appeal_agreed", verdict, "lord_pretalk",
                "{=BC_CourtAppeal_Agreed}You have given me much to consider. When next the court convenes, I shall give your friends a fair hearing.",
                () => CourtArgumentActive() && ConversationManager.GetPersuasionProgressSatisfied(), AcceptCourtAppeal, 150);
            starter.AddDialogLine("bc_court_appeal_lost", verdict, options,
                "{=BC_CourtAppeal_Refusal}I see your point, but I am not persuaded that our houses should stand together.",
                CourtArgumentsExhausted, EndCourtArgument, 140);
            starter.AddDialogLine("bc_court_appeal_more", answer, argue,
                "{=BC_CourtAppeal_Doubt}And what else do you suppose binds our interests together?", null, null);

            starter.AddDialogLine("bc_court_appeal_paid", gift, "lord_pretalk",
                "{=BC_CourtAppeal_Generosity}Your generosity does you credit. I shall bear your words in mind when next the court convenes.",
                () => _gift?.Secured == true, CloseCourtHearing, 150);
            starter.AddDialogLine("bc_court_appeal_gift_closed", gift, "lord_pretalk", closed,
                () => !CanNegotiate(_hearing), CloseCourtHearing, 140);
            starter.AddDialogLine("bc_court_appeal_honour", gift, options,
                "{=BC_CourtAppeal_Honour}My convictions are not for sale. I would have thought you knew me better than that.",
                () => _hearing?.Speaker.GetTraitLevel(DefaultTraits.Honor) >= 2, null, 130);
            starter.AddDialogLine("bc_court_appeal_distance", gift, options,
                "{=BC_CourtAppeal_Distance}Keep your silver. No gift could reconcile my views with those of your friends.",
                () => _hearing?.AcceptsGifts == false, null, 120);
            starter.AddDialogLine("bc_court_appeal_cancel", gift, options,
                "{=BC_CourtAppeal_Cancel}Then let us put the matter of gifts aside.", null, null, 50);
        }

        private void OpenCourtHearing()
        {
            CloseCourtHearing();
            var speaker = Hero.OneToOneConversationHero;
            if (!CanApproach(speaker, out var proposed, out var current)) return;
            _hearing = new CourtHearing { Player = Hero.MainHero, Speaker = speaker, House = speaker.Clan,
                Realm = speaker.Clan.Kingdom, Proposed = proposed, Current = current };
        }

        private bool CourtHearingReply()
        {
            if (!CanNegotiate(_hearing)) return false;
            var current = _hearing.Current;
            var line = current == null
                ? new TextObject("{=BC_CourtAppeal_Independent}I have yet to throw my lot in with anyone. What do you propose?")
                : new TextObject(_hearing.RivalLeader
                    ? "{=BC_CourtAppeal_Leader}I speak for the {FACTION}. What would you have me do?"
                    : "{=BC_CourtAppeal_Member}As you know, my house stands with the {FACTION}. What have you in mind?")
                    .SetTextVariable("FACTION", current.GetProseName());
            MBTextManager.SetTextVariable("BC_COURT_HEARING", line);
            MBTextManager.SetTextVariable("BC_COURT_PROPOSED", _hearing.Proposed.GetProseName());
            return true;
        }

        private void AssessCourtHearing()
        {
            if (!CanNegotiate(_hearing)) return;
            var factions = Campaign.Current.GetCampaignBehavior<FactionManagerBehavior>().GetFactionsInKingdom(_hearing.Realm);
            using (var context = new CourtPoliticalPositionContext(_hearing.Realm, affiliationOnly: true, preview: true))
            {
                var scores = CalculateRawIdeologyScores(_hearing.House, factions, context);
                if (!scores.TryGetValue(_hearing.Proposed.Type, out float proposed)) { CloseCourtHearing(); return; }
                _hearing.Gap = scores.Where(p => p.Key != _hearing.Proposed.Type).Max(p => p.Value) - proposed;
            }
            MBTextManager.SetTextVariable("BC_COURT_RECEPTION", new TextObject(_hearing.Interest >= 3
                ? "{=BC_CourtAppeal_Warm}I confess I have found myself in agreement with your friends on more than one occasion."
                : _hearing.Interest == 2
                    ? "{=BC_CourtAppeal_Wary}There is merit in some of their views. But what would my house gain by joining them?"
                    : "{=BC_CourtAppeal_Cold}We differ greatly on how this realm ought to be governed. Still, I shall hear you out."));
        }

        private bool CanMakeCourtArgument(out TextObject hint)
        {
            if (!CanNegotiate(_hearing) || ConversationManager.GetPersuasionIsActive())
                return DeliberationDialogueHelper.Clickable(false, out hint);
            return DeliberationDialogueHelper.Clickable(PreviousHearing(_hearing) == null, out hint,
                "{=BC_CourtAppeal_Retry}This house has heard your case. You may try again next court term.");
        }

        private void BeginCourtArgument()
        {
            if (!CanMakeCourtArgument(out _)) return;
            PoliticalContextBehavior.Parley();
            _courtArguments = CourtArguments(_hearing);
            ConversationManager.StartPersuasion(_hearing.RivalLeader ? 3 : 2, 1, 0, 2, 1, 0, PersuasionDifficulty.Medium);
        }

        private static PersuasionOptionArgs[] CourtArguments(CourtHearing talk)
        {
            Hero lord = talk.Speaker;
            var traits = PoliticalContextBehavior.For(lord);
            int relation = lord.GetRelation(talk.Player);
            bool allied = MarriageAllianceHelper.HasMarriageAlliance(talk.House, talk.Player.Clan);
            PersuasionOptionArgs Appeal(string text, TraitObject trait, int fit, int circumstance = 0, string divinity = null)
            {
                var strength = FactionAppeals.Strength(talk.Interest, true, fit, circumstance);
                var argument = new TextObject(text);
                if (divinity != null) argument.SetTextVariable("DIVINITY", divinity);
                return new PersuasionOptionArgs(DefaultSkills.Charm, trait, TraitEffect.Positive, strength, false,
                    argument, new[] { Tuple.Create(trait, 1) }, false, false, false);
            }

            PersuasionOptionArgs principle;
            switch (talk.Proposed.Type)
            {
                case FactionType.Glory:
                    principle = Appeal("{=BC_CourtAppeal_Glory}Those who ride to war for the realm ought to have a say in where its banners are carried.",
                        DefaultTraits.Valor, lord.GetTraitLevel(DefaultTraits.Valor) + traits.Enterprise);
                    break;
                case FactionType.Liberty:
                    principle = Appeal("{=BC_CourtAppeal_Liberty}Even the humblest lord owes service to the Crown. Should we not see that every house has a voice at court?",
                        DefaultTraits.Mercy, lord.GetTraitLevel(DefaultTraits.Mercy) + traits.Governance);
                    break;
                case FactionType.Tradition:
                    string faith = talk.Proposed.TraditionFaith;
                    var divinity = string.IsNullOrEmpty(faith) ? null : PoliticalContextBehavior.Divinity(talk.Player, faith);
                    principle = Appeal(divinity == null
                        ? "{=BC_CourtAppeal_Tradition}Our forebears held fast to their faith and customs. Surely we owe our children no less."
                        : "{=BC_CourtAppeal_TraditionFaith}I swore before {DIVINITY} to keep the customs of our forebears. Will you stand with me when they are challenged at court?",
                        DefaultTraits.Honor, lord.GetTraitLevel(DefaultTraits.Honor) + traits.Observance, divinity: divinity);
                    break;
                default:
                    principle = Appeal("{=BC_CourtAppeal_Nobility}Our houses have enjoyed their rights for generations. Who will uphold them if we do not stand together?",
                        DefaultTraits.Honor, lord.GetTraitLevel(DefaultTraits.Honor) + traits.Fidelity);
                    break;
            }
            return new[]
            {
                principle,
                Appeal("{=BC_CourtAppeal_Interest}When next you seek an office or a fief, would you not welcome friends to speak on your behalf?",
                    DefaultTraits.Calculating, traits.Ambition - lord.GetTraitLevel(DefaultTraits.Generosity)),
                Appeal(allied
                    ? "{=BC_CourtAppeal_Kin}Our houses are already bound by marriage. Why should we speak with two voices at court?"
                    : "{=BC_CourtAppeal_Trust}Let us stand by one another at court, as we would on the field of battle.",
                    DefaultTraits.Generosity, (traits.Sociable ? 1 : 0) - traits.Suspicion,
                    allied || relation >= BellumCivileConstants.TreasonSolidarityFriendRelationThreshold ? 1 : relation < 0 ? -1 : 0),
                Appeal("{=BC_CourtAppeal_Counsel}I ask for no oath. Hear what we have to say, and judge where the interests of your house lie.",
                    DefaultTraits.Calculating, lord.GetTraitLevel(DefaultTraits.Calculating) - traits.Resolve)
            };
        }

        private void UseCourtHearing()
        {
            if (_hearing != null && PreviousHearing(_hearing) == null)
                RecordHearing(_hearing, agreed: false, paid: false);
        }

        private bool CourtArgumentActive() => _courtArguments != null && _hearing?.Speaker == Hero.OneToOneConversationHero
            && ConversationManager.GetPersuasionIsActive();

        private bool CourtArgumentsExhausted() => CourtArgumentActive() && (ConversationManager.GetPersuasionIsFailure()
            || ConversationManager.GetPersuasionChosenOptions()?.LastOrDefault()?.Item2 == PersuasionOptionResult.CriticalFailure
            || _courtArguments.All(a => a.IsBlocked));

        private void AcceptCourtAppeal()
        {
            if (CourtArgumentActive() && ConversationManager.GetPersuasionProgressSatisfied())
                RecordHearing(_hearing, agreed: true, paid: false);
            CloseCourtHearing();
        }

        private void EndCourtArgument()
        {
            if (_courtArguments == null) return;
            _courtArguments = null;
            ConversationManager.EndPersuasion();
        }

        private void CloseCourtHearing()
        {
            EndCourtArgument();
            _gift = null;
            _hearing = null;
        }

        private void OnCourtConversationEnded(IEnumerable<CharacterObject> speakers) => CloseCourtHearing();

        private void OfferCourtGift()
        {
            _gift = null;
            if (!CanNegotiate(_hearing) || _hearing.RefusedGift) return;
            PoliticalContextBehavior.Parley();
            if (!_hearing.AcceptsGifts)
            {
                _hearing.RefusedGift = true;
                return;
            }
            var speaker = _hearing.Speaker;
            _gift = new CourtGift(this, _hearing);
            BarterManager.Instance.StartBarterOffer(Hero.MainHero, speaker, PartyBase.MainParty, speaker.PartyBelongedTo?.Party,
                null, (item, data, context) => true, 0, false, new Barterable[] { _gift });
        }

        // Use the same pre-payment guard as a vote pledge, but reserve no influence or vote.
        private sealed class CourtGift : Barterable, IInfluenceVotePledgeBarterable
        {
            private readonly IdeologyBehavior _owner;
            private readonly CourtHearing _talk;
            private readonly int _price;
            internal bool Secured { get; private set; }

            internal CourtGift(IdeologyBehavior owner, CourtHearing talk)
                : base(talk.Player, talk.Player.PartyBelongedTo?.Party)
            {
                _owner = owner;
                _talk = talk;
                _price = talk.Price();
            }

            public override string StringID => "bc_court_appeal_gift";
            public override TextObject Name => new TextObject("{=BC_CourtAppeal_Barter}Hear the case for the {FACTION}")
                .SetTextVariable("FACTION", _talk.Proposed.GetProseName());
            public override ImageIdentifier GetVisualIdentifier() => null;
            public override void CheckBarterLink(Barterable other) { }
            public override int GetUnitValueForFaction(IFaction faction) =>
                faction == _talk.House ? -_price : faction == Clan.PlayerClan ? _price : 0;

            bool IInfluenceVotePledgeBarterable.TrySecure(Hero offerer, Hero other)
            {
                if (Secured || _owner._gift != this || offerer != _talk.Player || other != _talk.Speaker) return false;
                return Secured = _owner.RecordHearing(_talk, agreed: true, paid: true);
            }

            public override void Apply() { }
        }
    }
}
