using System;
using System.Collections.Generic;
using System.Linq;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.BarterSystem;
using TaleWorlds.CampaignSystem.BarterSystem.Barterables;
using TaleWorlds.CampaignSystem.Conversation;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    /// <summary>
    /// Adds a player-controlled marriage proposal branch that lets the player pick
    /// both their own clan member and the specific bride/groom from the other clan.
    /// </summary>
    public partial class SpecificMarriageProposalBehavior : CampaignBehaviorBase
    {
        private Hero _selectedPlayerHero;
        private Hero _selectedOtherHero;
        private bool _playerListFamily, _otherListFamily;
        private PlayerMarriageAgreement _agreement;
        private BetrothalRecord _betrothal;
        private TextObject _termsText, _termsFailure;
        private TextObject _termsRefused;
        private bool _householdFull;
        private DirectBetrothalOutcome _pledgeOutcome;
        private readonly List<(Settlement Village, int Income)> _estates = new List<(Settlement, int)>();
        private bool _maternal, _weEndow;
        private Settlement _selectedEstate;

        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
            CampaignEvents.BeforeHeroesMarried.AddNonSerializedListener(this, RewardCourtship);
            RegisterServiceEvents();
        }

        public override void SyncData(IDataStore dataStore)
        {
            SyncPersonalProposals(dataStore);
        }

        private void OnSessionLaunched(CampaignGameStarter starter)
        {
            const string choosePlayer = "bc_specific_marriage_choose_player", playerList = choosePlayer + "_list";
            const string chooseOther = "bc_specific_marriage_choose_other", otherList = chooseOther + "_list";
            const string household = "bc_specific_marriage_household", terms = "bc_specific_marriage_confirm";
            const string done = "bc_specific_marriage_barter_result";
            const string reply = "{=BC_Marriage_SpokenReply}{BC_MARRIAGE_REPLY}";
            RegisterCourtship(starter, household);
            RegisterHouseholdCourtship(starter);
            void Cancel(string token) => starter.AddPlayerLine(token + "_cancel", token, "lord_pretalk",
                "{=BC_Marriage_NeverMind}Actually, never mind.", null, ClearSelection, 90);

            starter.AddPlayerLine("bc_specific_marriage_start", "lord_talk_speak_diplomacy_2", choosePlayer + "_prompt",
                "{=BC_Marriage_SpecificProposal}I would like to discuss a marriage between our households.",
                CanOpenSpecificMarriageProposal, ClearSelection, 121);
            starter.AddDialogLine(choosePlayer + "_prompt", choosePlayer + "_prompt", choosePlayer,
                "{=BC_Marriage_ChoosePlayerPrompt}And whose hand are you offering?", null, null);
            starter.AddPlayerLine(choosePlayer + "_self", choosePlayer, chooseOther + "_prompt",
                "{=BC_Marriage_MyOwnHand}My own hand.", () => Hero.MainHero != null, () => SetPlayerCandidate(Hero.MainHero), 130,
                (out TextObject reason) => CanSelectPlayerCandidate(Hero.MainHero, Hero.OneToOneConversationHero?.Clan, out reason), null);
            starter.AddDialogLine(playerList + "_prompt", playerList + "_prompt", playerList,
                "{=BC_Marriage_ListPrompt}Whom did you have in mind?", null, SetupPlayerCandidateList);
            starter.AddRepeatablePlayerLine(choosePlayer + "_relative", playerList, chooseOther + "_prompt",
                "{=BC_Marriage_PlayerOfferLine}{BC_PLAYER_MARRIAGE_OFFER}",
                "{=BC_Marriage_NextCandidates}I was thinking of someone else.", playerList + "_next",
                PlayerCandidateRepeatCondition, SelectPlayerCandidate, 120, PlayerCandidateClickable);

            starter.AddDialogLine(chooseOther + "_prompt", chooseOther + "_prompt", chooseOther,
                "{=BC_Marriage_ChooseOtherPrompt}And whose hand from my household do you seek?", HasSelectedPlayerHero, null);
            starter.AddPlayerLine(chooseOther + "_self", chooseOther, household + "_prompt",
                "{=BC_Marriage_SeekSpeaker}Your own, {BC_MARRIAGE_SPEAKER}.",
                ShowSpeakerChoice, () => _selectedOtherHero = Hero.OneToOneConversationHero, 130,
                (out TextObject reason) => CanSelectPair(_selectedPlayerHero, Hero.OneToOneConversationHero, Hero.OneToOneConversationHero?.Clan, out reason), null);
            starter.AddDialogLine(otherList + "_prompt", otherList + "_prompt", otherList,
                "{=BC_Marriage_ListPrompt}Whom did you have in mind?", null, SetupOtherCandidateList);
            starter.AddRepeatablePlayerLine(chooseOther + "_relative", otherList, household + "_prompt",
                "{=BC_Marriage_OtherRelative}I seek the hand of {BC_OTHER_CANDIDATE.NAME}.",
                "{=BC_Marriage_NextCandidates}I was thinking of someone else.", otherList + "_next",
                OtherCandidateRepeatCondition, SelectOtherCandidate, 120, OtherCandidateClickable);
            foreach (bool family in new[] { true, false })
            {
                bool relatives = family;
                string group = relatives ? "_family" : "_retainers";
                starter.AddPlayerLine(choosePlayer + group, choosePlayer, playerList + "_prompt",
                    relatives ? "{=BC_Marriage_MyRelatives}One of my relatives." : "{=BC_Marriage_MyRetainers}One of my retainers.",
                    () => HasCandidateGroup(Clan.PlayerClan, Hero.MainHero, relatives),
                    () => _playerListFamily = relatives, 120);
                starter.AddPlayerLine(chooseOther + group, chooseOther, otherList + "_prompt",
                    relatives ? "{=BC_Marriage_SeekRelatives}I seek the hand of one of your relatives."
                        : "{=BC_Marriage_SeekRetainers}I seek the hand of one of your retainers.",
                    () => HasCandidateGroup(Hero.OneToOneConversationHero?.Clan, Hero.OneToOneConversationHero, relatives),
                    () => _otherListFamily = relatives, 120);
            }
            starter.AddPlayerLine(chooseOther + "_back", chooseOther, choosePlayer + "_prompt",
                "{=BC_Marriage_BackToPlayerChoice}I should offer a different member of my household.",
                null, ClearSelection, 110);
            starter.AddPlayerLine(playerList + "_back", playerList, choosePlayer + "_prompt",
                "{=BC_Marriage_BackToCandidateGroups}Let us go back.", null, null, 100);
            starter.AddPlayerLine(otherList + "_back", otherList, chooseOther + "_prompt",
                "{=BC_Marriage_BackToCandidateGroups}Let us go back.", null, null, 100);
            foreach (string list in new[] { playerList, otherList })
                starter.AddDialogLine(list + "_next", list + "_next", list,
                    "{=BC_Marriage_ListPrompt}Whom did you have in mind?", null, null);

            starter.AddDialogLine("bc_specific_marriage_rank_refusal", household + "_prompt", "lord_pretalk", reply,
                () => SelectedPairIsSelectable() && OfferingRetainerToNoble() && ShowReply(new TextObject(SpeakerIsSpouse
                    ? "{=BC_Marriage_RefuseRetainerSelf}You would have me wed one of your retainers? I will not marry beneath my station."
                    : "{=BC_Marriage_RefuseRetainer}One of my own kin, wed to a retainer? No. I will not hear of it.")), ClearSelection, 125);
            starter.AddDialogLine("bc_specific_marriage_retainers_wait", household + "_prompt", "lord_pretalk",
                "{=BC_Betrothal_RetainersWait}There is little in such a pledge for my house. Let us speak of it again when both are of age.",
                () => SelectedPairIsSelectable() && RetainersMustWait, ClearSelection, 125);
            starter.AddDialogLine("bc_specific_marriage_retainer_reply", household + "_prompt", household, reply,
                () => AskingForRetainer && HasSelectedMarriagePair() && ShowReply(new TextObject(PlayerIsSpouse
                    ? "{=BC_Marriage_RetainerSurpriseSelf}You would wed one of my retainers? An unusual choice, I must say. Still, I am listening."
                    : "{=BC_Marriage_RetainerSurprise}You would welcome one of my retainers into your family? An unusual proposition, but I will hear it.")),
                SetHouseholdChoices, 120);
            starter.AddDialogLine(household + "_prompt", household + "_prompt", household,
                "{=BC_Marriage_HouseholdQuestion}I'm listening. What do you propose?", HasSelectedMarriagePair, SetHouseholdChoices, 110);
            starter.AddDialogLine(household + "_stale", household + "_prompt", "lord_pretalk",
                "{=BC_Marriage_MatchUnavailable}I'm afraid this match is no longer possible.", null, ClearSelection, 90);
            foreach (bool matrilineal in new[] { false, true })
            {
                bool choice = matrilineal;
                starter.AddPlayerLine(household + "_" + choice, household, terms + "_prompt", choice
                    ? "{=BC_Marriage_ChooseMatrilinealTerms}A matrilineal marriage. {BC_BRIDE_LINEAGE}"
                    : "{=BC_Marriage_ChoosePatrilinealTerms}A patrilineal marriage. {BC_GROOM_LINEAGE}",
                    null, () => SelectHousehold(choice), 120,
                    (out TextObject reason) => CanChooseHousehold(choice, out reason), null);
            }

            starter.AddDialogLine("bc_specific_marriage_household_full", terms + "_prompt", household,
                "{=BC_Marriage_HouseholdFull}Your household is full enough as it is. If these two are to wed, let them make their home in my service.",
                () => _householdFull, SetHouseholdChoices, 125);
            starter.AddDialogLine("bc_specific_marriage_terms_refused", terms + "_prompt", "lord_pretalk", reply,
                () => ShowReply(_termsRefused), ClearSelection, 120);
            starter.AddDialogLine("bc_specific_marriage_terms_unavailable", terms + "_prompt", "lord_pretalk", reply,
                () => ShowReply(_termsFailure), ClearSelection, 110);
            starter.AddDialogLine(terms + "_prompt", terms + "_prompt", terms, reply,
                () => ShowReply(_termsText), null, 100);
            starter.AddDialogLine(terms + "_stale", terms + "_prompt", "lord_pretalk",
                "{=BC_Marriage_MatchUnavailable}I'm afraid this match is no longer possible.", null, ClearSelection, 90);
            starter.AddPlayerLine(terms + "_terms", terms, "lord_pretalk",
                "{=BC_Marriage_DiscussTerms}Let us settle the terms, then.",
                () => _agreement != null, StartSpecificMarriageBarter, 120);
            starter.AddPlayerLine(terms + "_pledge", terms, done,
                "{=BC_Marriage_DiscussTerms}Let us settle the terms, then.",
                () => _betrothal != null, StartBetrothalBarter, 120);
            const string estates = "bc_marriage_estates";
            starter.AddPlayerLine(estates + "_offer", terms, estates + "_prompt",
                "{=BC_Estate_Offer}I could also settle a village upon {BC_ESTATE_HOLDER} for life.",
                () => EstateLine(true), null, 115);
            starter.AddDialogLine(estates + "_prompt", estates + "_prompt", estates,
                "{=BC_Estate_Which}That would be a welcome provision. Which estate have you in mind?", null,
                () => ConversationSentence.SetObjectsToRepeatOver(_estates.Select(x => (object)x.Village).ToList()));
            starter.AddRepeatablePlayerLine(estates + "_village", estates, terms + "_prompt",
                "{=BC_Estate_Village}The revenues of {BC_ESTATE_NAME}, some {BC_ESTATE_RENT} denars a day.",
                "{=BC_Estate_More}Let me think of another estate.", estates + "_next",
                EstateRepeat, () => QuoteHousehold(_maternal, ConversationSentence.SelectedRepeatObject as Settlement), 120);
            starter.AddDialogLine(estates + "_next", estates + "_next", estates,
                "{=BC_Estate_WhichOther}What other lands would you offer?", null, null);
            starter.AddPlayerLine(estates + "_back", estates, terms + "_prompt",
                "{=BC_Estate_Back}Let us return to the terms we discussed.", null, null, 100);
            Cancel(estates);
            starter.AddPlayerLine(estates + "_request", terms, terms + "_prompt",
                "{=BC_Estate_Request}Would you settle a village upon {BC_ESTATE_HOLDER} for life?",
                () => EstateLine(false), () => QuoteHousehold(_maternal, _estates[0].Village), 115);
            starter.AddPlayerLine(estates + "_remove", terms, terms + "_prompt",
                "{=BC_Estate_Withdraw}Let us leave the estate out of the bargain.",
                () => _selectedEstate != null, () => SelectHousehold(_maternal), 110);
            starter.AddDialogLine(done + "_pledged", done, "lord_pretalk",
                "{=BC_Betrothal_Agreed}Then our houses have given their word. May this pledge bring us closer.",
                () => _pledgeOutcome == DirectBetrothalOutcome.Pledged, ClearSelection, 120);
            starter.AddDialogLine(done + "_stale", done, "lord_pretalk",
                "{=BC_Betrothal_PledgeUnavailable}I'm afraid I can no longer give you my word on those terms.",
                () => _pledgeOutcome == DirectBetrothalOutcome.Stale, ClearSelection, 110);
            starter.AddDialogLine(done + "_cancelled", done, "lord_pretalk",
                "{=BC_Betrothal_BarterCancelled}Then we shall leave the matter for another day.",
                () => _pledgeOutcome == DirectBetrothalOutcome.Cancelled, ClearSelection, 100);

            foreach (string token in new[] { choosePlayer, playerList, chooseOther, otherList, household, terms })
                Cancel(token);
        }

        private bool CanOpenSpecificMarriageProposal()
        {
            if (!BellumCivileOptions.EnableBellumStrategicMarriageLogic) return false;

            Hero npc = Hero.OneToOneConversationHero;
            if (npc?.Clan == null || npc.Clan == Clan.PlayerClan)
                return false;

            IFaction mapFaction = npc.MapFaction;
            if ((mapFaction != null && mapFaction.IsMinorFaction) || npc.IsPrisoner)
                return false;

            if (npc.Clan.Leader != npc)
                return false;

            if (Hero.MainHero?.Clan == null || FactionManager.IsAtWarAgainstFaction(Hero.MainHero.MapFaction, npc.MapFaction))
                return false;

            return ProposalMembers(Clan.PlayerClan).Any();
        }

        private bool HasSelectedPlayerHero()
        {
            return _selectedPlayerHero != null && Hero.OneToOneConversationHero?.Clan != null;
        }

        private bool HasSelectedMarriagePair()
        {
            return SelectedPairIsSelectable() && !OfferingRetainerToNoble() && !RetainersMustWait;
        }

        private bool SelectedPairIsSelectable() =>
            CanSelectPair(_selectedPlayerHero, _selectedOtherHero, Hero.OneToOneConversationHero?.Clan, out _);

        private static bool NeedsBetrothal(Hero player, Hero other) => player?.IsChild == true || other?.IsChild == true;
        private bool RetainersMustWait => NeedsBetrothal(_selectedPlayerHero, _selectedOtherHero)
            && HouseholdMembership.IsRetainer(_selectedPlayerHero) && HouseholdMembership.IsRetainer(_selectedOtherHero);
        private bool AskingForRetainer => PlayerMarriageAgreement.CanElevateRetainer(_selectedPlayerHero, _selectedOtherHero);
        private bool OfferingRetainerToNoble() => IsRetainerOfferedToNoble(_selectedPlayerHero, _selectedOtherHero);
        private static bool IsRetainerOfferedToNoble(Hero player, Hero other) =>
            !MarriageParticipantPolicy.SameMarriageStanding(player, other) && HouseholdMembership.IsRetainer(player)
            && HouseholdMembership.IsFamily(other);

        private void SetupPlayerCandidateList()
        {
            Clan otherClan = Hero.OneToOneConversationHero?.Clan;
            ConversationSentence.SetObjectsToRepeatOver(GetPlayerCandidates(otherClan)
                .Where(hero => InCandidateGroup(hero, Hero.MainHero, _playerListFamily)).Select(h => h.CharacterObject).ToList());
        }

        private bool PlayerCandidateRepeatCondition()
        {
            if (ConversationSentence.CurrentProcessedRepeatObject is CharacterObject character)
            {
                ConversationSentence.SelectedRepeatLine.SetTextVariable("BC_PLAYER_MARRIAGE_OFFER", MarriageHandText(character.HeroObject));
                return true;
            }

            return false;
        }

        internal static TextObject MarriageHandText(Hero hero) => hero == Hero.MainHero
            ? new TextObject("{=BC_Marriage_MyOwnHand}My own hand.")
            : new TextObject("{=BC_Marriage_RelativeHand}The hand of {HERO}.").SetTextVariable("HERO", hero.Name);

        private bool PlayerCandidateClickable(out TextObject reason) => CanSelectPlayerCandidate(
            (ConversationSentence.CurrentProcessedRepeatObject as CharacterObject)?.HeroObject,
            Hero.OneToOneConversationHero?.Clan, out reason);

        private bool OtherCandidateClickable(out TextObject reason) => CanSelectPair(_selectedPlayerHero,
            (ConversationSentence.CurrentProcessedRepeatObject as CharacterObject)?.HeroObject,
            Hero.OneToOneConversationHero?.Clan, out reason);

        private void SelectPlayerCandidate()
        {
            if (ConversationSentence.SelectedRepeatObject is CharacterObject character)
                SetPlayerCandidate(character.HeroObject);
        }

        private void SetPlayerCandidate(Hero hero)
        {
            _selectedPlayerHero = hero;
            _selectedOtherHero = null;
        }

        private static bool ShowSpeakerChoice()
        {
            Hero speaker = Hero.OneToOneConversationHero;
            if (speaker == null) return false;
            MBTextManager.SetTextVariable("BC_MARRIAGE_SPEAKER", speaker.Name);
            return true;
        }

        private void SetupOtherCandidateList()
        {
            Hero speaker = Hero.OneToOneConversationHero;
            ConversationSentence.SetObjectsToRepeatOver(GetOtherCandidates(_selectedPlayerHero, speaker?.Clan)
                .Where(hero => InCandidateGroup(hero, speaker, _otherListFamily)).Select(h => h.CharacterObject).ToList());
        }

        private static bool HasCandidateGroup(Clan clan, Hero direct, bool family) => clan != null
            && ProposalMembers(clan).Any(hero => InCandidateGroup(hero, direct, family));

        private static bool InCandidateGroup(Hero hero, Hero direct, bool family) => hero != direct
            && (family ? HouseholdMembership.IsFamily(hero) : HouseholdMembership.IsRetainer(hero));

        private bool OtherCandidateRepeatCondition()
        {
            if (ConversationSentence.CurrentProcessedRepeatObject is CharacterObject character)
            {
                StringHelpers.SetRepeatableCharacterProperties("BC_OTHER_CANDIDATE", character);
                return true;
            }

            return false;
        }

        private void SelectOtherCandidate()
        {
            if (ConversationSentence.SelectedRepeatObject is CharacterObject character)
                _selectedOtherHero = character.HeroObject;
        }

        private void StartSpecificMarriageBarter()
        {
            Hero target = Hero.OneToOneConversationHero;
            var agreement = _agreement;
            if (target == null || agreement == null || !HasSelectedMarriagePair() || NeedsBetrothal(agreement.Player, agreement.Other))
            {
                ClearSelection();
                return;
            }

            PlayerMarriageAgreementBehavior.ConfirmDeparture(agreement, () => OpenBarter(target, agreement), ClearSelection);
        }

        private void OpenBarter(Hero target, PlayerMarriageAgreement agreement)
        {
            if (!BellumCivileOptions.EnableBellumStrategicMarriageLogic)
            { ClearSelection(); return; }

            if (!PlayerMarriageAgreementBehavior.Ready(agreement, out TextObject reason))
            { PlayerMarriageAgreementBehavior.Notify(reason); ClearSelection(); return; }

            Hero playerHero = agreement.Player;
            Hero otherHero = agreement.Other;
            MarriageBarterable marriageBarterable = new MarriageBarterable(Hero.MainHero, PartyBase.MainParty, playerHero, otherHero);
            PlayerMarriagePricing.BindAgreement(marriageBarterable, agreement);

            using (new NpcMarriageClanContext(playerHero, otherHero, agreement.Destination, agreement.Separate))
            BarterManager.Instance.StartBarterOffer(
                Hero.MainHero,
                target,
                PartyBase.MainParty,
                target.PartyBelongedTo?.Party,
                null,
                (Barterable barterableObj, BarterData args, object obj) =>
                    BarterManager.Instance.InitializeMarriageBarterContext(barterableObj, args, new Tuple<Hero, Hero>(playerHero, otherHero)),
                0,
                isAIBarter: false,
                new Barterable[] { marriageBarterable });

            ClearSelection();
        }

        private Clan Household(bool matrilineal)
            => (_selectedPlayerHero.IsFemale == matrilineal ? _selectedPlayerHero : _selectedOtherHero).Clan;

        private bool CanChooseHousehold(bool matrilineal, out TextObject reason)
        {
            if (_selectedPlayerHero?.Clan == null || _selectedOtherHero?.Clan == null
                || OfferingRetainerToNoble() || RetainersMustWait)
            {
                reason = new TextObject("{=BC_Marriage_AgreementChanged}This marriage can no longer proceed on the agreed terms.");
                return false;
            }
            Clan destination = Household(matrilineal);
            if (AskingForRetainer && destination != Clan.PlayerClan)
            {
                reason = new TextObject("{=BC_Marriage_RetainerJoinsPlayer}For this match, their retainer must join your house.");
                return false;
            }
            if (NeedsBetrothal(_selectedPlayerHero, _selectedOtherHero))
            {
                bool ready = BetrothalBehavior.Instance != null
                    && BetrothalBehavior.CanSetDestination(_selectedPlayerHero, _selectedOtherHero, destination, new MarriageHouseholdPolicy());
                reason = ready ? null : new TextObject("{=BC_Betrothal_HouseholdBlocked}This betrothal would take a house's leader or heir away, or leave it without a successor.");
                return ready;
            }
            // Let the lord object in conversation and offer the other household.
            return PlayerMarriageAgreement.CanChoose(_selectedPlayerHero, _selectedOtherHero, destination,
                true, new MarriageHouseholdPolicy(), out reason, AskingForRetainer, checkCompanionLimit: false);
        }

        private bool PlayerIsSpouse => _selectedPlayerHero == Hero.MainHero;
        private bool SpeakerIsSpouse => _selectedOtherHero == Hero.OneToOneConversationHero;

        private void SetHouseholdChoices()
        {
            if (_selectedPlayerHero == null || _selectedOtherHero == null) return;
            string lineage = PlayerIsSpouse
                ? (SpeakerIsSpouse ? "{=BC_Marriage_OurChildren}Our children would belong to {HOUSE}."
                    : "{=BC_Marriage_MyChildren}My children would belong to {HOUSE}.")
                : (SpeakerIsSpouse ? "{=BC_Marriage_YourChildren}Your children would belong to {HOUSE}."
                    : "{=BC_Marriage_TheirChildren}Their children would belong to {HOUSE}.");
            MBTextManager.SetTextVariable("BC_BRIDE_LINEAGE", new TextObject(lineage).SetTextVariable("HOUSE", Household(true).Name));
            MBTextManager.SetTextVariable("BC_GROOM_LINEAGE", new TextObject(lineage).SetTextVariable("HOUSE", Household(false).Name));
        }

        // The speaker is the other house's leader, not necessarily the intended spouse.
        private TextObject SpokenHousehold(PlayerMarriageAgreement agreement)
        {
            if (!agreement.Separate)
                return new TextObject(agreement.Destination == agreement.PlayerHouse
                    ? "{=BC_Marriage_JoinYourHouse}{HERO} would join your house."
                    : "{=BC_Marriage_JoinMyHouse}{HERO} would join my house.")
                    .SetTextVariable("HERO", agreement.Departing.Name);

            TextObject terms;
            if (PlayerIsSpouse && SpeakerIsSpouse)
                terms = new TextObject(agreement.Player == agreement.PlayerHouse.Leader
                    ? "{=BC_Marriage_SeparateLeaders}We would each remain at the head of our own house. Our children would belong to {HOUSE}."
                    : "{=BC_Marriage_SeparateUs}We would each remain with our own house. Our children would belong to {HOUSE}.");
            else if (PlayerIsSpouse)
                terms = new TextObject("{=BC_Marriage_SeparatePlayer}You would remain with your house and {HERO} with mine. Your children would belong to {HOUSE}.")
                    .SetTextVariable("HERO", agreement.Other.Name);
            else if (SpeakerIsSpouse)
                terms = new TextObject("{=BC_Marriage_SeparateSpeaker}I would remain with my house and {HERO} with yours. My children would belong to {HOUSE}.")
                    .SetTextVariable("HERO", agreement.Player.Name);
            else
                terms = new TextObject("{=BC_Marriage_SeparateTerms}Each would remain with their own house. Their children would belong to {HOUSE}.");
            return terms.SetTextVariable("HOUSE", agreement.Destination.Name);
        }

        private TextObject SpokenInterest(MarriageInterest interest, bool dynastic, MarriageStanding standing)
        {
            if (!dynastic)
            {
                if (interest == MarriageInterest.Unacceptable)
                    return new TextObject("{=BC_Suit_RetainerNo}Those who serve me are under my protection. I am not persuaded this match would be for the best.");
                if (interest == MarriageInterest.Low)
                    return new TextObject("{=BC_Suit_RetainerLow}I would not stand in the way of a good marriage, but I must see that those who serve me are provided for.");
            }
            else if (interest == MarriageInterest.Unacceptable)
            {
                switch (standing)
                {
                    case MarriageStanding.Unknown:
                        return new TextObject(SpeakerIsSpouse
                            ? "{=BC_Suit_StrangerSelf}You may yet make a name for yourself. But I cannot stake the future of my house on what you might become."
                            : "{=BC_Suit_Stranger}You may yet make a name for yourself. For now, I would sooner see my kin wed into a house I know.");
                    case MarriageStanding.Hired:
                        return new TextObject("{=BC_Suit_Foreign}Today you draw another sovereign's pay, Captain. What assurance have I that tomorrow you will not be riding against us?");
                    case MarriageStanding.Local:
                        return new TextObject("{=BC_Suit_Local}I welcome your sword in our service, Captain. But a contract lasts only so long as the pay, and a marriage is for life.");
                    case MarriageStanding.Renowned:
                    case MarriageStanding.Experienced:
                        return new TextObject("{=BC_Suit_Road}It is not your courage I doubt, Captain. I have known too many good soldiers who prospered one summer and went hungry the next.");
                    case MarriageStanding.Established:
                    case MarriageStanding.Former:
                        return new TextObject("{=BC_Suit_Thanks}I have not forgotten what your company has done for this realm. Even so, I cannot give my consent.");
                }
                return new TextObject("{=BC_Marriage_DirectRefused}I fear there is little to be gained for my house in such a union.");
            }
            else if (standing == MarriageStanding.Established || standing == MarriageStanding.Former)
            {
                if (interest == MarriageInterest.Low)
                    return new TextObject("{=BC_Suit_Assurances}You have ridden beneath our banners often enough for me to know your worth. Give me some assurances, and we may yet agree.");
                return new TextObject(SpeakerIsSpouse
                    ? "{=BC_Suit_FaithSelf}Your company has stood by us through hard days. I would gladly be joined to your house in marriage."
                    : "{=BC_Suit_Faith}Your company has given this realm better service than some who hold their lands by birth. I would be proud to call you kin.");
            }
            else if (standing == MarriageStanding.Renowned)
            {
                if (interest == MarriageInterest.Low)
                    return new TextObject("{=BC_Suit_FameLow}I have heard your company praised at more than one court. Let us see whether your terms are as good as your name.");
                return new TextObject(SpeakerIsSpouse
                    ? "{=BC_Suit_FameSelf}I knew your banner long before we met. I would be glad to count myself among your kin."
                    : "{=BC_Suit_Fame}There are lords with ancient names who have done far less to earn them than you have done to earn yours. I welcome the match.");
            }
            else if (interest == MarriageInterest.Low && (standing == MarriageStanding.Hired || standing == MarriageStanding.Local))
                return new TextObject("{=BC_Suit_Terms}If you were sworn to our sovereign, I might agree more readily. As it is, Captain, I shall want some assurances.");
            if (interest == MarriageInterest.Low)
                return new TextObject("{=BC_Marriage_DirectLow}I have my reservations about this match, but we may yet come to an agreement.");
            if (interest == MarriageInterest.Medium)
                return new TextObject("{=BC_Marriage_DirectMedium}I see merit in such a union.");
            if (SpeakerIsSpouse)
                return PlayerIsSpouse
                    ? new TextObject("{=BC_Marriage_DirectHighTogether}I must confess, the prospect of marrying you is a welcome one.")
                    : new TextObject("{=BC_Marriage_DirectHighSpeaker}I would gladly wed {HERO}.").SetTextVariable("HERO", _selectedPlayerHero.Name);
            return new TextObject(dynastic
                ? "{=BC_Marriage_DirectHigh}I would gladly see our houses joined in marriage."
                : "{=BC_Marriage_DirectHighRetainer}I would gladly give this match my blessing.");
        }

        private bool EstateLine(bool offering)
        {
            if (_selectedEstate != null || offering != _weEndow || _estates.Count == 0) return false;
            var holder = offering ? _selectedOtherHero : _selectedPlayerHero;
            MBTextManager.SetTextVariable("BC_ESTATE_HOLDER", holder == Hero.MainHero
                ? new TextObject("{=BC_Estate_Me}me") : holder == Hero.OneToOneConversationHero
                    ? new TextObject("{=BC_Estate_You}you") : holder.Name);
            return true;
        }

        private bool EstateRepeat()
        {
            if (!(ConversationSentence.CurrentProcessedRepeatObject is Settlement village)) return false;
            var option = _estates.FirstOrDefault(x => x.Village == village);
            if (option.Village == null) return false;
            ConversationSentence.SelectedRepeatLine.SetTextVariable("BC_ESTATE_NAME", village.Name)
                .SetTextVariable("BC_ESTATE_RENT", option.Income);
            return true;
        }

        private void SelectHousehold(bool matrilineal) => QuoteHousehold(matrilineal, null);

        private void QuoteHousehold(bool matrilineal, Settlement estate)
        {
            _maternal = matrilineal;
            _selectedEstate = estate;
            _estates.Clear();
            _agreement = null; _betrothal = null; _termsText = _termsRefused = _termsFailure = null;
            _householdFull = false;
            _pledgeOutcome = DirectBetrothalOutcome.None;
            if (!HasSelectedMarriagePair()) return;
            if (!CanChooseHousehold(matrilineal, out TextObject reason))
            { _termsFailure = reason; return; }
            PoliticalContextBehavior.Parley();
            var destination = Household(matrilineal);
            bool pledge = NeedsBetrothal(_selectedPlayerHero, _selectedOtherHero);
            if (!pledge && MarriageParticipantPolicy.LacksCompanionSlot(_selectedPlayerHero, _selectedOtherHero, destination))
            { _householdFull = true; return; }
            int threshold = BellumCivileOptions.MarriageAcceptanceThreshold;
            float score = BellumMarriageStrategyHelper.DirectProposalScore(_selectedOtherHero, _selectedPlayerHero, destination, pledge);
            float courtship = PlayerIsSpouse && !pledge ? CourtshipInterest(_selectedOtherHero) : 0;
            score += courtship;
            bool dynastic = MarriageParticipantPolicy.IsDynasticPair(_selectedPlayerHero, _selectedOtherHero);
            var standing = MarriageStandingRules.Assess(_selectedPlayerHero.Clan,
                BellumMarriageStrategyHelper.MarriagePoliticalRealm(_selectedPlayerHero.Clan),
                BellumMarriageStrategyHelper.MarriagePoliticalRealm(_selectedOtherHero.Clan));
            MarriageInterest interest = DirectMarriageNegotiation.Interest(score, threshold);
            if (interest == MarriageInterest.Unacceptable)
            {
                _termsRefused = SpokenInterest(interest, dynastic, standing);
                if (BellumCivileDebug.ShowInGameMessages)
                    BellumCivileDebug.Trace("marriage", $"direct refusal; npc={_selectedOtherHero.Clan.StringId}; destination={destination.StringId}; "
                        + $"betrothal={pledge}; dynastic={dynastic}; standing={standing}; courtship={courtship}; score={score:0.##}/{threshold}; floor={threshold * .75:0.##}.", requestInGameDisplay: true);
                return;
            }

            var agreement = PlayerMarriageAgreement.Create(_selectedPlayerHero, _selectedOtherHero, destination, true);
            agreement.RetainerElevationNegotiated = AskingForRetainer;
            bool playerReceives = destination == agreement.PlayerHouse;
            _weEndow = playerReceives;
            int income = 0;
            if (estate != null)
            {
                if (!MarriageEstate.Valid(estate, destination, agreement.Departing,
                    playerReceives ? agreement.Player : agreement.Other, agreement.Separate)
                    || (income = MarriageEstate.Income(destination, estate)) <= 0)
                {
                    _termsFailure = new TextObject("{=BC_Estate_Unavailable}The promised estate is no longer available. We must agree on new terms.");
                    return;
                }
                agreement.Estate = estate;
                // When the other house endows our relative, their own interest does not rise.
                if (playerReceives) score += MarriageEstate.Bonus(income, threshold);
                interest = DirectMarriageNegotiation.Interest(score, threshold);
            }
            int quote = DirectMarriageNegotiation.AdjustDowry(PlayerMarriagePricing.NegotiatedQuote(agreement), score, threshold, playerReceives);
            TextObject terms = SpokenHousehold(agreement);
            TextObject payment;
            if (pledge)
            {
                var betrothal = new BetrothalRecord { First = agreement.Player, Second = agreement.Other,
                    FirstHouse = agreement.PlayerHouse, SecondHouse = agreement.OtherHouse, Destination = destination,
                    Dowry = quote, RetainerElevation = agreement.RetainerElevationNegotiated, Separate = agreement.Separate,
                    Estate = estate, EstateIncome = income };
                if (!playerReceives && !BetrothalBehavior.CanFundDeposit(betrothal))
                {
                    _termsFailure = new TextObject("{=BC_Betrothal_CannotPledge}I would consider the match, but I cannot spare the {DEPOSIT} denars needed to seal such a pledge.")
                        .SetTextVariable("DEPOSIT", betrothal.Deposit);
                    return;
                }
                _betrothal = betrothal;
                terms = new TextObject("{=BC_Marriage_ProposedBetrothal}We could agree to a betrothal now, with the wedding expected on {DATE}. {TERMS}")
                    .SetTextVariable("DATE", betrothal.ExpectedDate(BetrothalBehavior.Adulthood).ToString())
                    .SetTextVariable("TERMS", terms);
                payment = BetrothalBehavior.SpokenDepositTerms(betrothal, playerReceives);
            }
            else
            {
                if (!playerReceives) quote = Math.Min(quote, MarriagePayments.Wallet(destination)?.Gold ?? 0);
                if (quote <= 0)
                { _termsFailure = new TextObject("{=BC_Marriage_EmptyDowryCoffers}I would consider the match, but my coffers will not bear a dowry at present."); return; }
                agreement.NegotiatedDowryQuote = quote;
                _agreement = agreement;
                payment = new TextObject(playerReceives
                    ? "{=BC_Marriage_DowryRequest}I would ask for a dowry of {GOLD} denars, in gold or goods."
                    : "{=BC_Marriage_DowryOffer}I could offer a dowry of up to {GOLD} denars for such a match.")
                    .SetTextVariable("GOLD", quote);
            }
            if (!agreement.Separate && new MarriageHouseholdPolicy().CrownHeirs.Contains(agreement.Departing))
                terms = new TextObject("{=BC_Marriage_SpokenCrownRights}{TERMS} {HEIR} would still stand to inherit the throne and might then leave to found a new royal house.")
                    .SetTextVariable("TERMS", terms).SetTextVariable("HEIR", agreement.Departing.Name);
            if (dynastic && estate == null)
            {
                var choices = MarriageEstate.Options(destination, agreement.Departing,
                    playerReceives ? agreement.Player : agreement.Other, agreement.Separate).OrderBy(x => x.Income);
                if (playerReceives) _estates.AddRange(choices);
                else _estates.AddRange(choices.Where(x => MarriageEstate.Affordable(destination, agreement.Departing,
                    score, threshold, x.Income, quote)).Take(1));
            }
            if (estate != null)
            {
                var provision = new TextObject(playerReceives
                    ? SpeakerIsSpouse
                        ? "{=BC_Estate_Speaker}Then I shall have the revenues of {VILLAGE} for as long as I live."
                        : "{=BC_Estate_Accept}It eases my mind to know that {HERO} shall have the revenues of {VILLAGE} for life."
                    : PlayerIsSpouse
                        ? "{=BC_Estate_YourRent}I shall settle the revenues of {VILLAGE} upon you for life. They bring in some {RENT} denars a day."
                        : "{=BC_Estate_TheirRent}I shall settle the revenues of {VILLAGE} upon {HERO} for life. They bring in some {RENT} denars a day.")
                    .SetTextVariable("HERO", agreement.Departing.Name).SetTextVariable("VILLAGE", estate.Name)
                    .SetTextVariable("RENT", income);
                payment = new TextObject("{=BC_Estate_Quote}{PROVISION} {PAYMENT}").SetTextVariable("PROVISION", provision)
                    .SetTextVariable("PAYMENT", payment);
            }
            var alliance = new TextObject(dynastic
                ? (PlayerIsSpouse && SpeakerIsSpouse
                    ? "{=BC_Marriage_OurAlliance}Our marriage would bind our houses in alliance."
                    : "{=BC_Marriage_DirectAlliance}The wedding would make our houses allies.")
                : "{=BC_Marriage_DirectNoAlliance}This marriage would carry no pledge of alliance.");
            _termsText = new TextObject("{=BC_Marriage_SpokenTerms}{INTEREST} {TERMS} {ALLIANCE} {PAYMENT}")
                .SetTextVariable("INTEREST", SpokenInterest(interest, dynastic, standing)).SetTextVariable("TERMS", terms)
                .SetTextVariable("ALLIANCE", alliance).SetTextVariable("PAYMENT", payment);
            if (BellumCivileDebug.ShowInGameMessages)
                BellumCivileDebug.Trace("marriage", $"direct proposal; npc={agreement.OtherHouse.StringId}; destination={destination.StringId}; "
                    + $"betrothal={pledge}; standing={standing}; courtship={courtship}; interest={interest}; score={score:0.##}/{threshold}; dowry={quote}.", requestInGameDisplay: true);
        }

        private static bool ShowReply(TextObject reply)
        {
            if (reply == null) return false;
            MBTextManager.SetTextVariable("BC_MARRIAGE_REPLY", reply);
            return true;
        }

        private void StartBetrothalBarter()
        {
            var pledge = _betrothal;
            _pledgeOutcome = DirectBetrothalOutcome.Pending;
            bool Current() => _pledgeOutcome == DirectBetrothalOutcome.Pending && pledge != null && _betrothal == pledge;
            bool StillEligible() => HasSelectedMarriagePair()
                && NeedsBetrothal(pledge.First, pledge.Second) && pledge.RetainerElevation == AskingForRetainer;
            if (BetrothalBehavior.Instance?.OpenDirectProposalBarter(pledge, Hero.OneToOneConversationHero, Current,
                StillEligible, outcome => _pledgeOutcome = outcome) != true)
                _pledgeOutcome = DirectBetrothalOutcome.Stale;
        }

        private List<Hero> GetPlayerCandidates(Clan otherClan)
        {
            if (Clan.PlayerClan == null || otherClan == null)
                return new List<Hero>();

            return ProposalMembers(Clan.PlayerClan)
                .OrderByDescending(hero => CanSelectPlayerCandidate(hero, otherClan, out _))
                .ThenBy(hero => hero.IsChild)
                .ThenByDescending(hero => hero.Age)
                .ToList();
        }

        private List<Hero> GetOtherCandidates(Hero playerClanHero, Clan otherClan)
        {
            if (playerClanHero == null || otherClan == null)
                return new List<Hero>();

            return ProposalMembers(otherClan)
                .OrderByDescending(hero => CanSelectPair(playerClanHero, hero, otherClan, out _))
                .ThenBy(hero => hero.IsChild)
                .ThenByDescending(hero => hero.Age)
                .ToList();
        }

        private static IEnumerable<Hero> ProposalMembers(Clan clan) => HouseholdMembership.Members(clan)
            .Where(hero => hero.Clan == clan && hero.IsAlive && MarriageParticipantPolicy.IsParticipant(hero));

        private static TextObject CandidateReason(Hero hero)
        {
            var reason = CandidateCircumstances(hero);
            if (reason != null) return reason;
            bool eligible = hero.IsChild ? BetrothalBehavior.CanPledgeParticipant(hero, allowRetainer: true) : hero.CanMarry();
            return eligible ? null : new TextObject("{=BC_Marriage_CandidateUnavailable}{HERO} is unavailable for marriage at present.")
                .SetTextVariable("HERO", hero.Name);
        }

        // The native courtship conditions already call CanMarry, including quest and mod vetoes.
        private static TextObject CandidateCircumstances(Hero hero)
        {
            TextObject Reason(string key, string text) => new TextObject(key + text).SetTextVariable("HERO", hero.Name);
            if (hero?.Clan == null) return new TextObject("{=BC_Marriage_AgreementChanged}This marriage can no longer proceed on the agreed terms.");
            if (hero.Spouse != null) return Reason("{=BC_Marriage_CandidateMarried}", "{HERO} is already married.");
            var model = Campaign.Current.Models.MarriageModel;
            if (hero.IsChild ? BetrothalBehavior.Instance == null || !BetrothalBehavior.CanArrange
                : hero.Age < (hero.IsFemale ? model.MinimumMarriageAgeFemale : model.MinimumMarriageAgeMale))
                return Reason("{=BC_Marriage_CandidateMinor}", "{HERO} has not yet reached marriageable age.");
            if (hero.IsPrisoner) return Reason("{=BC_Marriage_CandidatePrisoner}", "{HERO} is being held prisoner.");
            if (hero.IsTraveling) return Reason("{=BC_Marriage_CandidateTraveling}", "{HERO} is currently traveling.");
            if (!hero.IsAlive || hero.IsDisabled || !hero.IsChild && !hero.IsActive)
                return Reason("{=BC_Marriage_CandidateUnavailable}", "{HERO} is unavailable for marriage at present.");
            var party = hero.PartyBelongedTo;
            if (party?.Army != null)
                return Reason("{=BC_Marriage_CandidateArmy}", "{HERO} is currently serving in an army.");
            if (party?.MapEvent != null || party?.SiegeEvent != null)
                return Reason("{=BC_Marriage_CandidateMilitary}", "{HERO} is currently occupied with military duties.");
            if (CrownAccessionBehavior.Instance?.IsHouseholdReservedForMarriage(hero) == true)
                return new TextObject("{=BC_Marriage_AccessionPending}A pending succession must be settled before this marriage can proceed.");
            if (BetrothalBehavior.IsReserved(hero))
                return new TextObject("{=BC_Betrothal_MarriageBlocked}{HERO} is already promised in a betrothal.").SetTextVariable("HERO", hero.Name);
            var offers = PlayerMarriageAgreementBehavior.Native;
            if (offers != null && (offers.IsHeroEngaged(hero)
                || PlayerMarriageAgreementBehavior.ActivePlayer == hero || PlayerMarriageAgreementBehavior.ActiveOther == hero))
                return Reason("{=BC_Marriage_CandidateEngaged}", "{HERO} is already promised in another marriage offer.");
            return null;
        }

        private static bool CanSelectPair(Hero player, Hero other, Clan otherClan, out TextObject reason)
        {
            reason = CandidateReason(player) ?? CandidateReason(other);
            if (reason != null) return false;
            if (player.Clan != Clan.PlayerClan || other.Clan != otherClan || player.Clan == other.Clan)
                reason = new TextObject("{=BC_Marriage_HouseChanged}One of the betrothed has changed houses. A new marriage agreement is required.");
            else if (player.IsFemale == other.IsFemale)
                reason = new TextObject("{=BC_Marriage_CandidateSameSex}This marriage requires a bride and a groom.");
            else if (NeedsBetrothal(player, other))
            {
                if (!BetrothalBehavior.CanPledgeParticipant(player, allowRetainer: true)
                    || !BetrothalBehavior.CanPledgeParticipant(other, allowRetainer: true) || !BetrothalBehavior.CompatiblePair(player, other))
                    reason = new TextObject("{=BC_Betrothal_PairRestricted}{HERO} and {OTHER} cannot be betrothed to one another.")
                        .SetTextVariable("HERO", player.Name).SetTextVariable("OTHER", other.Name);
                else if (PlayerMarriageAgreement.CanElevateRetainer(player, other) && !other.IsChild)
                    reason = new TextObject("{=BC_Betrothal_AdultRetainerWait}{OTHER} is already of age. You can discuss marriage once {HERO} comes of age.")
                        .SetTextVariable("OTHER", other.Name).SetTextVariable("HERO", player.Name);
            }
            else if (!IsRetainerOfferedToNoble(player, other))
            {
                var preview = PlayerMarriageAgreement.CanElevateRetainer(player, other)
                    ? PlayerMarriageAgreement.Create(player, other, player.Clan, true) : null;
                if (preview != null) preview.RetainerElevationNegotiated = true;
                using (preview == null ? null : new PlayerMarriageValidationScope(preview))
                    if (!BellumMarriageModel.CanPropose(player, other))
                        reason = new TextObject("{=BC_Marriage_CandidatePairRestricted}{HERO} and {OTHER} cannot wed one another.")
                            .SetTextVariable("HERO", player.Name).SetTextVariable("OTHER", other.Name);
            }
            return reason == null;
        }

        private static bool CanSelectPlayerCandidate(Hero hero, Clan otherClan, out TextObject reason)
        {
            reason = CandidateReason(hero);
            if (reason != null) return false;
            // Availability of the other house's members is explained on their own rows.
            if (hero.Clan == Clan.PlayerClan && otherClan != null && otherClan != hero.Clan) return true;
            reason = new TextObject("{=BC_Marriage_AgreementChanged}This marriage can no longer proceed on the agreed terms.");
            return false;
        }

        private void ClearSelection()
        {
            _selectedEstate = null;
            _estates.Clear();
            _agreement = null;
            _betrothal = null;
            _termsText = _termsFailure = null;
            _termsRefused = null;
            _householdFull = false;
            _pledgeOutcome = DirectBetrothalOutcome.None;
            _selectedPlayerHero = null;
            _selectedOtherHero = null;
        }
    }
}
