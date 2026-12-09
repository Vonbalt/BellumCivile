using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.BarterSystem;
using TaleWorlds.CampaignSystem.BarterSystem.Barterables;
using TaleWorlds.CampaignSystem.Conversation;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Core.ImageIdentifiers;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    internal enum DirectBetrothalOutcome { None, Pending, Pledged, Stale, Cancelled }

    internal sealed partial class BetrothalBehavior
    {
        private BetrothalRecord _breakSelection;
        private bool _brokeSelectedPledge;

        private void RegisterDialogue(CampaignGameStarter starter)
        {
            starter.AddPlayerLine("bc_betrothal_break", "lord_talk_speak_diplomacy_2", "bc_betrothal_break_reply",
                "{=BC_Betrothal_DiscussBreaking}I would speak with you about ending a betrothal between our houses.",
                () => PledgesWith(OtherLeaderInConversation()).Any(), () => { _breakSelection = null; _brokeSelectedPledge = false; }, 122);
            starter.AddDialogLine("bc_betrothal_break_reply", "bc_betrothal_break_reply", "bc_betrothal_break_choose",
                "{=BC_Betrothal_BreakReply}We gave one another our word. Which pledge are you asking me to set aside?", null,
                () => ConversationSentence.SetObjectsToRepeatOver(PledgesWith(OtherLeaderInConversation()).ToList()));
            starter.AddRepeatablePlayerLine("bc_betrothal_break_choice", "bc_betrothal_break_choose", "bc_betrothal_break_question",
                "{=BC_Betrothal_BreakChoice}The pledge between {BC_PLEDGE_FIRST} and {BC_PLEDGE_SECOND}.",
                "{=BC_Betrothal_AnotherPledge}I meant another pledge.", "bc_betrothal_break_reply", ShowBreakChoice,
                () => _breakSelection = ConversationSentence.SelectedRepeatObject as BetrothalRecord, 120);
            starter.AddPlayerLine("bc_betrothal_break_choose_back", "bc_betrothal_break_choose", "lord_pretalk",
                "{=BC_Betrothal_LeaveIt}Let us leave it as it stands.", null, () => _breakSelection = null);
            starter.AddDialogLine("bc_betrothal_break_question", "bc_betrothal_break_question", "bc_betrothal_break_confirm",
                "{=BC_Betrothal_BreakQuestion}My house has made plans on the strength of your word. Are you truly withdrawing it?{BC_BETROTHAL_BREAK_COST}",
                ShowBreakConsequences, null);
            starter.AddPlayerLine("bc_betrothal_break_confirm", "bc_betrothal_break_confirm", "bc_betrothal_break_answer",
                "{=BC_Betrothal_WithdrawWord}I am. The betrothal is at an end.", null,
                () => { _brokeSelectedPledge = BreakWithPlayer(_breakSelection, OtherLeaderInConversation()); _breakSelection = null; },
                100, CanBreakSelectedPledge, null);
            starter.AddPlayerLine("bc_betrothal_break_cancel", "bc_betrothal_break_confirm", "lord_pretalk",
                "{=BC_Betrothal_LeaveIt}Let us leave it as it stands.", null, () => _breakSelection = null);
            starter.AddDialogLine("bc_betrothal_break_anger", "bc_betrothal_break_answer", "lord_pretalk",
                "{=BC_Betrothal_BreakAnger}So your promise was worth no more than that. I shall remember what your word is worth.",
                () => _brokeSelectedPledge, () => _brokeSelectedPledge = false, 110);
            starter.AddDialogLine("bc_betrothal_break_stale", "bc_betrothal_break_answer", "lord_pretalk",
                "{=BC_Betrothal_BreakStale}There is no such pledge between our houses now.", null, null, 100);
        }

        private static Clan OtherLeaderInConversation()
        {
            var leader = Hero.OneToOneConversationHero;
            return leader?.Clan != null && leader == leader.Clan.Leader && !leader.IsPrisoner
                && Clan.PlayerClan != null && leader.Clan != Clan.PlayerClan && Hero.MainHero == Clan.PlayerClan.Leader
                ? leader.Clan : null;
        }

        private IEnumerable<BetrothalRecord> PledgesWith(Clan other) => other == null ? Enumerable.Empty<BetrothalRecord>()
            : _pledges.Where(p => p.Accepted && p.IsPlayerPledge && p.OtherPlayerHouse == other && IdentityValid(p));

        private bool ShowBreakChoice()
        {
            var p = ConversationSentence.CurrentProcessedRepeatObject as BetrothalRecord;
            if (p == null || !PledgesWith(OtherLeaderInConversation()).Contains(p)) return false;
            MBTextManager.SetTextVariable("BC_PLEDGE_FIRST", p.First.Name);
            MBTextManager.SetTextVariable("BC_PLEDGE_SECOND", p.Second.Name);
            return true;
        }

        private bool BreakWithPlayer(BetrothalRecord p, Clan other) => p != null && other != null
            && p.Accepted && p.IsPlayerPledge && p.OtherPlayerHouse == other && IdentityValid(p)
            && End(p, "player_renounced", Clan.PlayerClan);

        private bool CanBreakSelectedPledge(out TextObject hint)
        {
            hint = null;
            if (_breakSelection == null || CanSettleEscrow(_breakSelection, Clan.PlayerClan)) return true;
            hint = MarriagePayments.Unaffordable(Clan.PlayerClan, MarriagePayments.RenunciationPremium(_breakSelection.HeldDeposit));
            return false;
        }

        private bool ShowBreakConsequences()
        {
            int held = _breakSelection?.HeldDeposit ?? 0;
            TextObject consequence = held <= 0 ? new TextObject(string.Empty)
                : (_breakSelection.Destination == Clan.PlayerClan
                    ? new TextObject("{=BC_Betrothal_BreakForfeits} Your deposit of {DEPOSIT} denars will pass to my house.")
                    : new TextObject("{=BC_Betrothal_BreakRepays} My house will have its {DEPOSIT}-denar deposit returned, and you will owe us {PREMIUM} more."))
                    .SetTextVariable("DEPOSIT", held).SetTextVariable("PREMIUM", MarriagePayments.RenunciationPremium(held));
            MBTextManager.SetTextVariable("BC_BETROTHAL_BREAK_COST", consequence);
            return true;
        }

        internal bool OpenDirectProposalBarter(BetrothalRecord terms, Hero speaker, Func<bool> isCurrent,
            Func<bool> stillEligible, Action<DirectBetrothalOutcome> finished)
        {
            var manager = BarterManager.Instance;
            bool Ready() => isCurrent() && stillEligible() && speaker == Hero.OneToOneConversationHero && IdentityValid(terms)
                && CanArrange && Potential(terms.First) && CanPledgeParticipant(terms.Second, terms.RetainerElevation)
                && (!terms.RetainerElevation || terms.Second.IsChild && RetainerBelongs(terms.Second, terms.SecondHouse))
                && CompatiblePair(terms.First, terms.Second) && CanFundDeposit(terms)
                && CanSetDestination(terms.First, terms.Second, terms.Destination, new MarriageHouseholdPolicy());
            if (manager == null || !Ready()) return false;
            var gold = new MarriageDowryBarterable(MarriagePayments.Wallet(terms.Destination),
                MarriagePayments.Wallet(terms.SendingHouse), terms.Destination, terms.SendingHouse, terms.Deposit, isDeposit: true);
            void Finish(DirectBetrothalOutcome outcome)
            {
                if (isCurrent()) finished(outcome);
            }
            var item = new PledgeBarterable(speaker, terms, gold, Ready,
                () => Finish(Ready() && CreateWithTerms(terms.First, terms.Second, terms.Destination,
                    false, terms.Dowry, terms.RetainerElevation) ? DirectBetrothalOutcome.Pledged : DirectBetrothalOutcome.Stale), Finish);
            // Native barter previews the deposit; only the pledge can move it into escrow.
            var barter = new BarterData(Hero.MainHero, speaker, PartyBase.MainParty, speaker.PartyBelongedTo?.Party,
                (candidate, _, __) => candidate == item || candidate == gold);
            barter.AddBarterable<OtherBarterGroup>(item, isContextDependent: true);
            barter.AddBarterable<GoldBarterGroup>(gold, isContextDependent: true);
            if (barter.GetBarterables().Count != 2) return false;
            item.SetIsOffered(true);
            gold.SetIsOffered(true);
            Campaign.Current.ConversationManager.CurrentConversationIsFirst = false;
            manager.BeginPlayerBarter(barter);
            return true;
        }

        private sealed class PledgeBarterable : Barterable
        {
            private readonly BetrothalRecord _terms;
            internal readonly MarriageDowryBarterable Gold;
            private readonly Func<bool> _ready;
            private readonly Action _commit;
            internal readonly Action<DirectBetrothalOutcome> Finish;

            internal PledgeBarterable(Hero speaker, BetrothalRecord terms, MarriageDowryBarterable gold,
                Func<bool> ready, Action commit, Action<DirectBetrothalOutcome> finish)
                : base(speaker, speaker.PartyBelongedTo?.Party) { _terms = terms; Gold = gold; _ready = ready; _commit = commit; Finish = finish; }

            public override string StringID => "bc_betrothal_pledge";
            public override TextObject Name => Terms(_terms, "{=BC_Betrothal_BarterDeposit}Betrothal of {FIRST} and {SECOND}: {BALANCE} denars due at the wedding")
                .SetTextVariable("BALANCE", _terms.Dowry - _terms.Deposit);
            public override ImageIdentifier GetVisualIdentifier() => null;
            public override int GetUnitValueForFaction(IFaction faction) => !Gold.IsOffered || Gold.CurrentAmount != _terms.Deposit
                ? -1000000000 : faction == _terms.Destination ? _terms.Deposit : -_terms.Deposit;
            internal bool CanCommit => IsOffered && CurrentAmount == 1 && Gold.IsOffered && Gold.CurrentAmount == _terms.Deposit && _ready();
            public override void Apply() { if (IsOffered && CurrentAmount == 1 && Gold.IsOffered && Gold.CurrentAmount == _terms.Deposit) _commit(); }
        }

        internal static void ReportDirectProposalBarterClosed(BarterData barter, bool cancelled)
        {
            var pledge = barter?.GetBarterables().OfType<PledgeBarterable>().FirstOrDefault();
            pledge?.Finish(cancelled ? DirectBetrothalOutcome.Cancelled : DirectBetrothalOutcome.Stale);
        }

        internal static bool ValidatePledgeBarter(IList<Barterable> items)
        {
            var pledge = items.OfType<PledgeBarterable>().FirstOrDefault();
            return pledge == null ? !items.OfType<MarriageDowryBarterable>().Any(gold => gold.IsDeposit)
                : items.Count == 2 && items.Contains(pledge.Gold) && pledge.CanCommit;
        }

        private static void Say(string text) => InformationManager.DisplayMessage(new InformationMessage(new TextObject(text).ToString()));
        private static TextObject Terms(BetrothalRecord p, string line) => new TextObject(line).SetTextVariable("FIRST", p.First.Name)
            .SetTextVariable("SECOND", p.Second.Name).SetTextVariable("HOUSE", p.Destination?.Name ?? new TextObject(string.Empty))
            .SetTextVariable("OTHER_HOUSE", p.OtherPlayerHouse.Name)
            .SetTextVariable("DATE", p.ExpectedDate(Adulthood).ToString());

        private void PresentPendingPlayerInquiry()
        {
            if (Clan.PlayerClan == null || _pledges.Count == 0) return;
            if (HasIncomingOffer && CanArrange && IdentityValid(_incomingOffer))
            {
                if (Patches.BetrothalOfferPopupPatch.IsAvailable)
                {
                    TryPublishIncomingOfferNotice();
                }
                else if (CanPresentInquiry()) { ShowTextOffer(_incomingOffer); return; }
            }
            if (!CanPresentInquiry()) return;
            foreach (var p in _pledges)
            {
                if (!p.Accepted || !p.IsPlayerPledge || !IdentityValid(p)) continue;
                if (p.PlayerConsentedToWedding || !BothOfAge(p) || TemporaryBlocker(p)
                    || !CanSetDestination(p.First, p.Second, p.Destination, new MarriageHouseholdPolicy())
                    || !CanFundWedding(p) || !CanExecuteWedding(p)) continue;
                InformationManager.ShowInquiry(new InquiryData(new TextObject("{=BC_Betrothal_WeddingTitle}A Promise Comes Due").ToString(),
                    AppendFinancialTerms(Terms(p, "{=BC_Betrothal_WeddingLetter}A messenger from {OTHER_HOUSE} brings word that {FIRST} and {SECOND} have both come of age. Their house asks you to honor the pledge made between your families. The couple would join {HOUSE}."), p, true), true, true,
                    new TextObject("{=BC_Betrothal_Honor}Honor the pledge").ToString(),
                    new TextObject("{=BC_Betrothal_Renounce}Break the betrothal").ToString(),
                    () => HonorPlayerPledge(p), () => BreakWithPlayer(p, p.OtherPlayerHouse)), true);
                return;
            }
        }

        internal bool TryPublishIncomingOfferNotice()
        {
            if (!Patches.BetrothalOfferPopupPatch.IsAvailable || !HasIncomingOffer) return false;
            if (!_incomingOffer.OfferNoticePublished) PublishOfferNotice(_incomingOffer);
            return _incomingOffer.OfferNoticePublished;
        }

        private static void PublishOfferNotice(BetrothalRecord pledge)
        {
            var manager = Campaign.Current?.CampaignInformationManager;
            if (manager == null) return;
            if (!manager.InformationDataExists<BetrothalOfferNotice>(notice => notice.Pledge == pledge))
                manager.NewMapNoticeAdded(new BetrothalOfferNotice(pledge));
            pledge.OfferNoticePublished = true;
        }

        internal void InspectIncomingOffer(BetrothalRecord pledge)
        {
            if (!IsIncomingOfferCurrent(pledge) || !CanPresentInquiry()) return;
            if (!CanArrange || !IdentityValid(pledge) || !CompatiblePair(pledge.First, pledge.Second)
                || !CanSetDestination(pledge.First, pledge.Second, pledge.Destination, new MarriageHouseholdPolicy()))
            {
                if (End(pledge, "offer_lapsed")) Say("{=BC_Betrothal_NoLongerPossible}The betrothal can no longer be agreed on those terms.");
                return;
            }

            Patches.BetrothalOfferPopupPatch.ShowResult result = Patches.BetrothalOfferPopupPatch.TryShow(pledge);
            if (result == Patches.BetrothalOfferPopupPatch.ShowResult.Unavailable) ShowTextOffer(pledge);
        }

        private void ShowTextOffer(BetrothalRecord p) => InformationManager.ShowInquiry(new InquiryData(
            BetrothalOfferNotice.OfferTitle(p).ToString(),
            AppendFinancialTerms(Terms(p, "{=BC_Betrothal_OfferLetter}A messenger from {OTHER_HOUSE} brings a letter proposing that {FIRST} and {SECOND} be betrothed. They would join {HOUSE} when they marry. The wedding is expected on {DATE}."), p), CanFundDeposit(p), true,
            new TextObject("{=BC_Betrothal_AcceptOffer}Give my word").ToString(),
            new TextObject("{=BC_Betrothal_DeclineOffer}Decline").ToString(),
            () => ResolveIncomingOffer(p, accept: true), () => ResolveIncomingOffer(p, accept: false)), true);

        internal void ResolveIncomingOffer(BetrothalRecord pledge, bool accept)
        {
            if (!IsIncomingOfferCurrent(pledge)) return;
            if (!accept) { End(pledge, "offer_declined"); return; }
            if (!CanFundDeposit(pledge))
            {
                PlayerMarriageAgreementBehavior.Notify(MarriagePayments.Unaffordable(pledge.Destination, pledge.Deposit));
                return;
            }
            if (!AcceptOffer(pledge) && End(pledge, "offer_lapsed"))
                Say("{=BC_Betrothal_NoLongerPossible}The betrothal can no longer be agreed on those terms.");
        }

        private void HonorPlayerPledge(BetrothalRecord p)
        {
            if (!_pledges.Contains(p) || !p.IsPlayerPledge || !p.Accepted || !IdentityValid(p) || !BothOfAge(p)) return;
            p.PlayerConsentedToWedding = true;
            p.NextReviewDay = Day;
            ReviewWedding(p);
        }

        private static bool CanPresentInquiry()
        {
            var map = Game.Current?.GameStateManager?.ActiveState as MapState;
            return map != null && !map.AtMenu && !map.MapConversationActive && map.NextIncident == null && !map.IsSimulationActive
                && !InformationManager.IsAnyInquiryActive() && Campaign.Current?.CurrentMenuContext == null
                && Campaign.Current?.ConversationManager?.IsConversationInProgress != true && Hero.MainHero?.IsPrisoner != true
                && MobileParty.MainParty != null && MobileParty.MainParty.MapEvent == null && MobileParty.MainParty.SiegeEvent == null;
        }

        private static void ShowPledgeLapsed(BetrothalRecord p)
        {
            ShowBetrothalOutcome(p, "lapsed", null);
        }

        internal static TextObject BetrothalDepositText(BetrothalRecord p) =>
            new TextObject("{=BC_Betrothal_DepositTerms}{PAYER} will put {DEPOSIT} denars in escrow now and pay the remaining {BALANCE} to {PAYEE} at the wedding.")
                .SetTextVariable("PAYER", p.Destination.Name).SetTextVariable("PAYEE", p.SendingHouse.Name)
                .SetTextVariable("DEPOSIT", p.Deposit).SetTextVariable("BALANCE", p.Dowry - p.Deposit);

        private static string AppendFinancialTerms(TextObject intro, BetrothalRecord p, bool wedding = false)
        {
            if (p.Dowry <= 0) return intro.ToString();
            TextObject terms = wedding ? MarriagePayments.DowryText(p.Destination, p.SendingHouse, p.Balance) : BetrothalDepositText(p);
            return intro + "\n\n" + terms + (!wedding && !CanFundDeposit(p) ? "\n\n" + MarriagePayments.Unaffordable(p.Destination, p.Deposit) : string.Empty);
        }

        private static void ShowBetrothalOutcome(BetrothalRecord p, string outcome, Clan breaker)
        {
            if (!BellumCivileNotifications.ShouldPrepare(primaryClan: p.FirstHouse, secondaryClan: p.SecondHouse, isPersonal: p.IsPlayerPledge)) return;
            string line = outcome == "pledged" ? "{=BC_Betrothal_ChatPledged}{FIRST} and {SECOND} have been betrothed."
                : outcome == "renounced" ? "{=BC_Betrothal_ChatBroken}House {HOUSE} has broken its word, casting aside the betrothal of {FIRST} and {SECOND}."
                : "{=BC_Betrothal_Lapsed}The betrothal of {FIRST} and {SECOND} has come to an end.";
            var text = new TextObject(line).SetTextVariable("FIRST", p.First?.Name ?? new TextObject(string.Empty))
                .SetTextVariable("SECOND", p.Second?.Name ?? new TextObject(string.Empty));
            if (breaker != null) text.SetTextVariable("HOUSE", breaker.Name);
            BellumCivileNotifications.Show(text, BellumNotificationColors.Warning,
                primaryClan: p.FirstHouse, secondaryClan: p.SecondHouse, isPersonal: p.IsPlayerPledge);
        }

        private static void ShowBetrothalSettlement(BetrothalRecord p, Clan breaker, int held)
        {
            if (!p.IsPlayerPledge) return;
            bool forfeited = breaker != null && breaker == p.Destination;
            string line = forfeited
                ? "{=BC_Betrothal_DepositForfeited}{PAYER} forfeited its {GOLD}-denar deposit to {PAYEE}."
                : breaker != null ? "{=BC_Betrothal_DepositCompensated}{PAYER} recovered {GOLD} denars, including compensation for the broken pledge."
                : "{=BC_Betrothal_DepositRefunded}{PAYER}'s deposit of {GOLD} denars was returned.";
            BellumCivileNotifications.ShowPersonal(new TextObject(line).SetTextVariable("PAYER", p.Destination?.Name ?? p.OriginalDepositor?.Name)
                .SetTextVariable("PAYEE", p.SendingHouse?.Name ?? new TextObject(string.Empty))
                .SetTextVariable("GOLD", held + (breaker != null && !forfeited ? MarriagePayments.RenunciationPremium(held) : 0)),
                BellumNotificationColors.Warning);
        }

        private static void ShowBetrothalWeddingPayment(BetrothalRecord p, int released)
        {
            if (!p.IsPlayerPledge || released <= 0) return;
            BellumCivileNotifications.ShowPersonal(new TextObject("{=BC_Betrothal_DepositReleased}{PAYEE} received {DOWRY} denars at the wedding, including the {DEPOSIT}-denar deposit.")
                .SetTextVariable("PAYEE", p.SendingHouse.Name).SetTextVariable("DOWRY", p.Dowry)
                .SetTextVariable("DEPOSIT", released), BellumNotificationColors.Warning);
        }
    }
}
