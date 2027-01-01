using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    public partial class MarriageAllianceBehavior
    {
        // Vanilla owns the journey. This is only an arrival guard, never a standing order.
        private Dictionary<string, string> _residenceTrips = new Dictionary<string, string>();
        private Hero _departingRelative;
        private Settlement _agreedSeat;

        private void SyncResidence(IDataStore store)
        {
            store.SyncData("BC_ResidenceTrips", ref _residenceTrips);
            store.SyncData("BC_DepartingRelative", ref _departingRelative);
            store.SyncData("BC_AgreedSeat", ref _agreedSeat);
            if (_residenceTrips == null) _residenceTrips = new Dictionary<string, string>();
        }

        internal static bool CanLiveApartFromHouse(Hero member) =>
            member?.Spouse?.IsAlive == true && member.IsAlive && !member.IsChild
            && member.Clan != null && member.Spouse.Clan != null && member.Spouse.Clan != member.Clan
            && member != member.Clan.Leader && member.CompanionOf == null && !member.IsWanderer
            && RegencyBehavior.Instance?.GetLegalClanHead(member.Clan) != member
            && RegencyBehavior.Instance?.IsActingRegent(member) != true;

        internal static bool SharesPeacefulRealm(Clan family, Clan host)
        {
            var realm = family?.Kingdom;
            return realm != null && !realm.IsEliminated && host?.Kingdom == realm && family != host
                && !family.IsEliminated && !host.IsEliminated && !host.IsUnderMercenaryService
                && !family.IsUnderMercenaryService && !BellumKingdomVisibilityHelper.IsTemporaryBellumKingdom(realm);
        }

        internal static Settlement MaritalSeat(Clan host)
        {
            if (host == null || host.IsEliminated || host.Fiefs.Count == 0) return null;
            if (host.Fiefs.Count == 1)
            {
                var only = host.Fiefs[0].Settlement;
                return only?.IsFortification == true && only.OwnerClan == host ? only : null;
            }
            var title = Campaign.Current.GetCampaignBehavior<FeudalTitleBehavior>()?.GetHighestDeFactoTitleHeldByClan(host);
            string capital = title?.CapitalSettlementId;
            // Clan.HomeSettlement can be a village or a former holding.
            return host.Fiefs.Where(t => t.Settlement?.IsFortification == true && t.Settlement.OwnerClan == host)
                .OrderByDescending(t => t.Settlement.StringId == capital)
                .ThenByDescending(t => t.Settlement == host.HomeSettlement)
                .ThenByDescending(t => t.IsTown)
                .ThenBy(t => t.Settlement.StringId, System.StringComparer.Ordinal)
                .FirstOrDefault()?.Settlement;
        }

        internal static bool HasResidenceOption(Hero member) => CanLiveApartFromHouse(member)
            && BellumCivileOptions.EnableBellumStrategicMarriageLogic && member != Hero.MainHero && member.Clan == Clan.PlayerClan
            && member.Clan.Leader == Hero.MainHero && HouseholdMembership.IsFamily(member);

        internal static TextObject ResidenceBlock(Hero hero, Settlement seat)
        {
            if (!HasResidenceOption(hero) || !SharesPeacefulRealm(hero.Clan, hero.Spouse.Clan))
                return new TextObject("{=BC_Residence_Realm}The two houses must be at peace and serving the same realm.");
            if (seat == null || seat.OwnerClan != hero.Spouse.Clan || seat != MaritalSeat(hero.Spouse.Clan))
                return new TextObject("{=BC_Residence_NoSeat}The other house has no seat to receive a guest.");
            if (hero.CurrentSettlement == seat && hero.PartyBelongedTo == null)
                return new TextObject("{=BC_Residence_Already}Already staying at this court.");
            if (!FactionHelper.IsMainClanMemberAvailableForSendingSettlement(hero, seat, out var reason)) return reason;
            if (!hero.IsActive || !hero.CanMoveToSettlement() || hero.PartyBelongedTo != null && hero.PartyBelongedTo != MobileParty.MainParty
                || hero.PartyBelongedTo?.SiegeEvent != null || hero.PartyBelongedTo?.IsActive == false
                || hero.PartyBelongedTo == null && hero.CurrentSettlement == null
                || HostagePactText.Find(hero) != null || CrownAccessionBehavior.Instance?.IsPendingCrownHeir(hero) == true)
                return new TextObject("{=BC_Residence_Busy}Other obligations prevent this journey.");
            return null;
        }

        internal void SendToCourt(Hero hero, Settlement seat)
        {
            var reason = ResidenceBlock(hero, seat);
            if (reason != null)
            {
                InformationManager.DisplayMessage(new InformationMessage(reason.ToString()));
                return;
            }
            TeleportHeroAction.ApplyDelayedTeleportToSettlement(hero, seat);
            if (hero.IsTraveling) _residenceTrips[hero.StringId] = seat.StringId;
        }

        private void ForgetResidenceTrip(Hero hero)
        {
            if (_residenceTrips.Count > 0 && hero?.StringId != null) _residenceTrips.Remove(hero.StringId);
        }

        internal bool AllowResidenceArrival(Hero hero, Settlement destination)
        {
            if (_residenceTrips.Count == 0 || hero?.IsTraveling != true || destination == null
                || !_residenceTrips.TryGetValue(hero.StringId, out var seat) || seat != destination.StringId)
                return true;
            // Only intercept completion, after native travel has removed its own pending entry.
            var travel = Campaign.Current.GetCampaignBehavior<ITeleportationCampaignBehavior>();
            if (travel == null || travel.GetTargetOfTeleportingHero(hero, out _, out _, out _)) return true;
            ForgetResidenceTrip(hero);
            if (hero.Spouse?.IsAlive == true && hero.Spouse.Clan == destination.OwnerClan
                && SharesPeacefulRealm(hero.Clan, destination.OwnerClan)) return true;
            MakeHeroFugitiveAction.Apply(hero);
            if (hero.Clan == Clan.PlayerClan)
                InformationManager.DisplayMessage(new InformationMessage(new TextObject(
                    "{=BC_Residence_Interrupted}{MEMBER} has turned back from {SEAT} and will seek shelter elsewhere.")
                    .SetTextVariable("MEMBER", hero.Name).SetTextVariable("SEAT", destination.Name).ToString()));
            return false;
        }

        private void RegisterResidenceDialogue(CampaignGameStarter starter)
        {
            starter.AddPlayerLine("bc_spouse_stay", "hero_main_options", "bc_spouse_stay_reply",
                "{=BC_Residence_Leave}Go to {BC_COURT_SEAT} and stay with {BC_COURT_SPOUSE} until I send for you.",
                () =>
                {
                    Hero relative = Hero.OneToOneConversationHero;
                    if (!HasResidenceOption(relative) || relative.PartyBelongedTo != MobileParty.MainParty) return false;
                    var seat = MaritalSeat(relative.Spouse.Clan);
                    if (seat == null) return false;
                    MBTextManager.SetTextVariable("BC_COURT_SEAT", seat.Name);
                    MBTextManager.SetTextVariable("BC_COURT_SPOUSE", relative.Spouse.FirstName);
                    return true;
                }, null, 121, (out TextObject reason) =>
                {
                    Hero relative = Hero.OneToOneConversationHero;
                    reason = ResidenceBlock(relative, MaritalSeat(relative?.Spouse?.Clan));
                    return reason == null;
                }, null);
            starter.AddDialogLine("bc_spouse_stay_reply", "bc_spouse_stay_reply", "close_window",
                "{=BC_Residence_Reply}Gladly. We have had little time to ourselves. Send word when you need me and I shall come.",
                null, () =>
                {
                    _departingRelative = Hero.OneToOneConversationHero;
                    _agreedSeat = MaritalSeat(_departingRelative?.Spouse?.Clan);
                });
        }

        // Never remove a speaking character from the party inside a conversation mission.
        private void DispatchResidenceOrder(float dt)
        {
            if (_departingRelative == null || Hero.OneToOneConversationHero != null
                || !(Game.Current?.GameStateManager?.ActiveState is MapState)) return;
            var member = _departingRelative;
            var seat = _agreedSeat;
            _departingRelative = null;
            _agreedSeat = null;
            if (member.PartyBelongedTo == MobileParty.MainParty && member.Clan == Clan.PlayerClan)
                SendToCourt(member, seat);
        }
    }

    [HarmonyPatch(typeof(TeleportHeroAction), nameof(TeleportHeroAction.ApplyImmediateTeleportToSettlement))]
    internal static class ResidenceArrivalPatch
    {
        private static bool Prefix(Hero __0, Settlement __1) =>
            MarriageAllianceBehavior.Instance?.AllowResidenceArrival(__0, __1) != false;
    }

    [HarmonyPatch(typeof(HeroSpawnCampaignBehavior), "GetMoveScoreForHero")]
    internal static class SpouseCourtPreferencePatch
    {
        private static void Postfix(Hero __0, Town __1, ref float __result)
        {
            // Only weight a destination already considered by vanilla's idle noble routine.
            if (__result < 10f || __0?.Spouse?.Clan == null || __0.Spouse.Clan == __0.Clan
                || __0.Clan == Clan.PlayerClan || !__0.IsActive || __1?.Settlement?.OwnerClan != __0.Spouse.Clan
                || !BellumCivileOptions.EnableBellumStrategicMarriageLogic
                || !MarriageAllianceBehavior.CanLiveApartFromHouse(__0)
                || !MarriageAllianceBehavior.SharesPeacefulRealm(__0.Clan, __0.Spouse.Clan)
                || __1.Settlement.IsStarving || __1.IsUnderSiege) return;
            if (__1.Settlement == MarriageAllianceBehavior.MaritalSeat(__0.Spouse.Clan))
                __result += __0.CurrentSettlement == __1.Settlement ? 1800f : 600f;
        }
    }
}
