using System;
using System.Collections.Generic;
using System.Linq;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.BarterSystem;
using TaleWorlds.CampaignSystem.BarterSystem.Barterables;
using TaleWorlds.CampaignSystem.Conversation;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    /// <summary>
    /// Adds a player-controlled marriage proposal branch that lets the player pick
    /// both their own clan member and the specific bride/groom from the other clan.
    /// </summary>
    public class SpecificMarriageProposalBehavior : CampaignBehaviorBase
    {
        private Hero _selectedPlayerHero;
        private Hero _selectedOtherHero;
        private bool _playerListFamily, _otherListFamily;
        private PlayerMarriageAgreement _agreement;
        private BetrothalRecord _betrothal;
        private TextObject _termsText, _termsFailure;
        private bool _termsRefused;
        private bool _householdFull;
        private DirectBetrothalOutcome _pledgeOutcome;

        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
        }

        public override void SyncData(IDataStore dataStore)
        {
        }

        private void OnSessionLaunched(CampaignGameStarter starter)
        {
            const string choosePlayer = "bc_specific_marriage_choose_player", playerList = choosePlayer + "_list";
            const string chooseOther = "bc_specific_marriage_choose_other", otherList = chooseOther + "_list";
            const string household = "bc_specific_marriage_household", terms = "bc_specific_marriage_confirm";
            const string done = "bc_specific_marriage_barter_result";
            const string reply = "{=BC_Marriage_SpokenReply}{BC_MARRIAGE_REPLY}";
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
            starter.AddDialogLine("bc_specific_marriage_terms_refused", terms + "_prompt", "lord_pretalk",
                "{=BC_Marriage_DirectRefused}I fear there is little to be gained for my house in such a union.",
                () => _termsRefused, ClearSelection, 120);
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

        private TextObject SpokenInterest(MarriageInterest interest, bool dynastic)
        {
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

        private void SelectHousehold(bool matrilineal)
        {
            _agreement = null; _betrothal = null; _termsText = null; _termsRefused = false; _termsFailure = null;
            _householdFull = false;
            _pledgeOutcome = DirectBetrothalOutcome.None;
            if (!HasSelectedMarriagePair()) return;
            if (!CanChooseHousehold(matrilineal, out TextObject reason))
            { _termsFailure = reason; return; }
            var destination = Household(matrilineal);
            bool pledge = NeedsBetrothal(_selectedPlayerHero, _selectedOtherHero);
            if (!pledge && MarriageParticipantPolicy.LacksCompanionSlot(_selectedPlayerHero, _selectedOtherHero, destination))
            { _householdFull = true; return; }
            int threshold = BellumCivileOptions.MarriageAcceptanceThreshold;
            float score = BellumMarriageStrategyHelper.DirectProposalScore(_selectedOtherHero, _selectedPlayerHero, destination, pledge);
            MarriageInterest interest = DirectMarriageNegotiation.Interest(score, threshold);
            if (interest == MarriageInterest.Unacceptable) { _termsRefused = true; return; }

            var agreement = PlayerMarriageAgreement.Create(_selectedPlayerHero, _selectedOtherHero, destination, true);
            agreement.RetainerElevationNegotiated = AskingForRetainer;
            bool playerReceives = destination == agreement.PlayerHouse;
            int quote = DirectMarriageNegotiation.AdjustDowry(PlayerMarriagePricing.NegotiatedQuote(agreement), score, threshold, playerReceives);
            TextObject terms = SpokenHousehold(agreement);
            TextObject payment;
            if (pledge)
            {
                var betrothal = new BetrothalRecord { First = agreement.Player, Second = agreement.Other,
                    FirstHouse = agreement.PlayerHouse, SecondHouse = agreement.OtherHouse, Destination = destination,
                    Dowry = quote, RetainerElevation = agreement.RetainerElevationNegotiated, Separate = agreement.Separate };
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
            bool dynastic = MarriageParticipantPolicy.IsDynasticPair(agreement.Player, agreement.Other);
            var alliance = new TextObject(dynastic
                ? (PlayerIsSpouse && SpeakerIsSpouse
                    ? "{=BC_Marriage_OurAlliance}Our marriage would bind our houses in alliance."
                    : "{=BC_Marriage_DirectAlliance}The wedding would make our houses allies.")
                : "{=BC_Marriage_DirectNoAlliance}This marriage would carry no pledge of alliance.");
            _termsText = new TextObject("{=BC_Marriage_SpokenTerms}{INTEREST} {TERMS} {ALLIANCE} {PAYMENT}")
                .SetTextVariable("INTEREST", SpokenInterest(interest, dynastic)).SetTextVariable("TERMS", terms)
                .SetTextVariable("ALLIANCE", alliance).SetTextVariable("PAYMENT", payment);
            if (BellumCivileDebug.ShowInGameMessages)
                BellumCivileDebug.Trace("marriage", $"direct proposal; npc={agreement.OtherHouse.StringId}; destination={destination.StringId}; "
                    + $"betrothal={pledge}; interest={interest}; score={score:0.##}/{threshold}; dowry={quote}.", requestInGameDisplay: true);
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
            bool eligible = hero.IsChild ? BetrothalBehavior.CanPledgeParticipant(hero, allowRetainer: true) : hero.CanMarry();
            return eligible ? null : Reason("{=BC_Marriage_CandidateUnavailable}", "{HERO} is unavailable for marriage at present.");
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
            _agreement = null;
            _betrothal = null;
            _termsText = _termsFailure = null;
            _termsRefused = false;
            _householdFull = false;
            _pledgeOutcome = DirectBetrothalOutcome.None;
            _selectedPlayerHero = null;
            _selectedOtherHero = null;
        }
    }
}
