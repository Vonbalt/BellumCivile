using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    public sealed class PlayerMarriageAgreementBehavior : CampaignBehaviorBase
    {
        private List<PlayerMarriageAgreement> _agreements = new List<PlayerMarriageAgreement>();
        internal static PlayerMarriageAgreementBehavior Instance => Campaign.Current?.CampaignBehaviorManager?.GetBehavior<PlayerMarriageAgreementBehavior>();
        internal static MarriageOfferCampaignBehavior Native => Campaign.Current?.CampaignBehaviorManager?.GetBehavior<MarriageOfferCampaignBehavior>();
        private static readonly FieldInfo PlayerField = AccessTools.Field(typeof(MarriageOfferCampaignBehavior), "_currentOfferedPlayerClanHero");
        private static readonly FieldInfo OtherField = AccessTools.Field(typeof(MarriageOfferCampaignBehavior), "_currentOfferedOtherClanHero");
        private static readonly FieldInfo WaitingField = AccessTools.Field(typeof(MarriageOfferCampaignBehavior), "_acceptedMarriageOffersThatWaitingForAvailability");
        internal static Hero ActivePlayer => Native == null ? null : (Hero)PlayerField.GetValue(Native);
        internal static Hero ActiveOther => Native == null ? null : (Hero)OtherField.GetValue(Native);
        internal static Dictionary<Hero, Hero> Waiting => Native == null ? null : (Dictionary<Hero, Hero>)WaitingField.GetValue(Native);
        internal PlayerMarriageAgreement Find(Hero a, Hero b) => _agreements.FirstOrDefault(r => r != null && r.Matches(a, b));
        internal PlayerMarriageAgreement Active => Find(ActivePlayer, ActiveOther);
        internal PlayerMarriageAgreement PromiseFor(TaleWorlds.CampaignSystem.Settlements.Settlement village)
        {
            foreach (var record in _agreements)
                if (record?.Estate != null && record.Estate == village && record.Destination == village.Village?.Bound?.OwnerClan) return record;
            return null;
        }
        internal void Remove(PlayerMarriageAgreement record) => _agreements.Remove(record);
        public override void RegisterEvents() { }
        public override void SyncData(IDataStore dataStore)
        {
            dataStore.SyncData("bc_playerMarriageAgreements", ref _agreements);
            if (_agreements == null) _agreements = new List<PlayerMarriageAgreement>();
        }

        internal bool Capture(Hero player, Hero other)
        {
            if (BetrothalBehavior.BlocksWedding(player, other)) return false;
            if (!BellumCivileOptions.EnableBellumStrategicMarriageLogic) return true;
            BeforeHourlyTick();
            if (player?.Clan != Clan.PlayerClan || other?.Clan == null || Native == null) return false;
            if (ActivePlayer != null || Native.IsHeroEngaged(player) || Native.IsHeroEngaged(other)) return false;
            var policy = new MarriageHouseholdPolicy();
            Clan destination;
            if (NpcMarriageClanContext.TryResolve(player, other, out destination))
            {
                if (!policy.CanOfferToPlayer(player, other, destination, out _)) return false;
            }
            else
            {
                Clan ordinary = Campaign.Current.Models.MarriageModel.GetClanAfterMarriage(player, other);
                if (!policy.TryChoosePlayerOffer(player, other, ordinary, out destination)) return false;
            }
            var record = PlayerMarriageAgreement.Create(player, other, destination, false);
            record.Dowry = MarriagePayments.Quote(record.Departing, destination == record.PlayerHouse ? player : other, policy);
            if (!CanFund(record)) return false;
            _agreements.Add(record);
            return true;
        }

        internal static bool TryCreateOffer(BellumMarriageMatch match)
        {
            var behavior = Instance;
            var native = Native;
            if (!BellumCivileOptions.EnableBellumStrategicMarriageLogic
                || behavior == null || native == null || match?.Outcome?.StillMatches() != true || match.FundingBlocked
                || ActivePlayer != null || ActiveOther != null) return false;
            Hero player = match.Suitor.Clan == Clan.PlayerClan ? match.Suitor : match.Candidate;
            Hero other = player == match.Suitor ? match.Candidate : match.Suitor;
            if (player.Clan != Clan.PlayerClan || other.Clan == Clan.PlayerClan
                || native.IsHeroEngaged(player) || native.IsHeroEngaged(other)) return false;
            using (new NpcMarriageClanContext(player, other, match.Outcome.Destination, match.Outcome.Separate))
                native.CreateMarriageOffer(player, other);
            var record = behavior.Find(player, other);
            if (ActivePlayer == player && ActiveOther == other && record?.Destination == match.Outcome.Destination)
            {
                record.Estate = match.Estate;
                MarriagePayments.TraceQuote("marriage offer quoted", player, other, record.Destination,
                    record.SendingHouse, record.Dowry, record.Dowry);
                return true;
            }
            // A compatibility patch may suppress publication after our capture prefix ran.
            if (record != null && !record.Matches(ActivePlayer, ActiveOther)
                && !(Waiting?.TryGetValue(player, out Hero partner) == true && partner == other))
                behavior.Remove(record);
            return false;
        }

        internal static bool IsOwnReservation(Hero hero)
        {
            var record = PlayerMarriageValidationScope.Current;
            var waiting = Waiting;
            return record != null && (hero == record.Player || hero == record.Other)
                && waiting != null && waiting.TryGetValue(record.Player, out Hero partner) && partner == record.Other
                && !waiting.Any(p => p.Key != record.Player && (p.Key == hero || p.Value == hero));
        }

        internal static bool Ready(PlayerMarriageAgreement record, out TextObject reason)
        {
            if (!record.Validate(out reason)) return false;
            if (BetrothalBehavior.BlocksWedding(record.Player, record.Other))
            { reason = new TextObject("{=BC_Betrothal_CompetingAgreement}One of the pair is already promised in a betrothal."); return false; }
            if (record.Negotiated && (StrategicMarriageBehavior.HasMarriageOfferFor(record.Player)
                || StrategicMarriageBehavior.HasMarriageOfferFor(record.Other)))
            { reason = new TextObject("{=BC_Marriage_AlreadyPromised}One of the betrothed is already promised in another marriage offer."); return false; }
            using (new PlayerMarriageValidationScope(record))
            using (new NpcMarriageClanContext(record.Player, record.Other, record.Destination, record.Separate))
            {
                var model = Campaign.Current.Models.MarriageModel;
                if (model.GetClanAfterMarriage(record.Player, record.Other) == record.Destination
                    && model.IsCoupleSuitableForMarriage(record.Player, record.Other)) return true;
            }
            reason = new TextObject("{=BC_Marriage_NotReady}The betrothed cannot marry at present. The marriage terms must be discussed again when both are available.");
            return false;
        }

        internal static bool CanFund(PlayerMarriageAgreement record) => record.DowrySettled
            || MarriagePayments.CanTransfer(record.Destination, record.SendingHouse, record.Dowry);

        internal static bool StillLegal(PlayerMarriageAgreement record, out TextObject reason)
        {
            if (!record.Validate(out reason)) return false;
            using (new PlayerMarriageValidationScope(record))
            using (new MarriageProspectEvaluation())
            {
                var model = Campaign.Current.Models.MarriageModel;
                if (model.IsCoupleSuitableForMarriage(record.Player, record.Other)
                    && (record.Negotiated || model.ShouldNpcMarriageBetweenClansBeAllowed(record.PlayerHouse, record.OtherHouse)))
                    return true;
            }
            reason = new TextObject("{=BC_Marriage_AgreementChanged}This marriage can no longer proceed on the agreed terms.");
            return false;
        }

        internal void BeforeHourlyTick()
        {
            // Only our new agreements are inspected; native pre-update reservations stay untouched.
            foreach (var record in _agreements.ToArray())
            {
                if (record?.Player == null || record.Other == null) { Remove(record); continue; }
                bool queued = Waiting?.TryGetValue(record.Player, out Hero partner) == true && partner == record.Other;
                bool active = record.Matches(ActivePlayer, ActiveOther);
                if (!queued && !active) { Remove(record); continue; }
                if (StillLegal(record, out TextObject reason))
                {
                    if (queued && !record.CompanionWaitReported && record.WaitingForCompanionSlot)
                    {
                        record.CompanionWaitReported = true;
                        Notify(new TextObject("{=BC_Marriage_WaitingForCompanionSlot}The wedding of {FIRST} and {SECOND} must wait until you have room for another companion.")
                            .SetTextVariable("FIRST", record.Player.Name).SetTextVariable("SECOND", record.Other.Name));
                    }
                    continue;
                }
                if (queued) Waiting.Remove(record.Player);
                if (active) Native.OnMarriageOfferDeclinedOnPopUp();
                Remove(record);
                Notify(reason);
            }
        }

        internal static void Notify(TextObject reason)
        { if (reason != null) InformationManager.DisplayMessage(new InformationMessage(reason.ToString())); }

        internal static void ConfirmDeparture(PlayerMarriageAgreement record, System.Action accept, System.Action cancel)
        {
            var policy = new MarriageHouseholdPolicy();
            if (record.Separate || record.Departing != record.Player || !policy.MustRemain(record.Player)) { accept(); return; }
            TextObject warning = new TextObject("{=BC_Marriage_ConfirmHeirDeparture}{TERMS} This is an heir of your house. Do you agree to this departure?")
                .SetTextVariable("TERMS", record.HouseholdText());
            if (policy.CrownHeirs.Contains(record.Player)) warning = new TextObject("{=BC_Marriage_HeirDepartureWithCrown}{WARNING}\n\n{CROWN}")
                .SetTextVariable("WARNING", warning).SetTextVariable("CROWN", record.CrownWarning());
            InformationManager.ShowInquiry(new InquiryData(record.FormText().ToString(), warning.ToString(), true, true,
                GameTexts.FindText("str_accept").ToString(), GameTexts.FindText("str_cancel").ToString(), accept, cancel));
        }
    }
}
