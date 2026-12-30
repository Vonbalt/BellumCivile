using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    public sealed partial class LordshipBehavior
    {
        internal void EndService(Hero h)
        {
            _appointments.RemoveAll(a => a?.Hero == h);
            if (_indenturesByHero.TryGetValue(h, out var contract))
            {
                _indenturesByHero.Remove(h);
                _indentures.Remove(contract);
            }
            var grant = GetGrant(h);
            if (grant != null && !grant.IsMarriageSettlement) Remove(grant);
        }
    }

    public sealed partial class CompanionLoyaltyBehavior
    {
        private bool _recruitment;
        internal static bool Follows(bool child, bool married, bool landed, bool bound, bool independent) =>
            child || !(married || landed || bound || independent);

        private static bool Follows(Hero h) => Follows(h.IsChild, h.Spouse != null,
            LordshipBehavior.Instance?.GetGrant(h) != null, LordshipBehavior.Instance?.GetIndenture(h) != null,
            h.Children.Any(c => c.IsAlive) || BetrothalBehavior.IsReserved(h));

        // Only the two parents and their own dependants. Never recurse through siblings or in-laws.
        private static IEnumerable<Hero> Children(Hero h) => h.Children
            .Concat(Retainer(h.Spouse) ? h.Spouse.Children : Enumerable.Empty<Hero>()).Distinct().Where(Retainer);

        internal static IEnumerable<Hero> Household(Hero h)
        {
            if (!Retainer(h)) yield break;
            yield return h;
            if (Retainer(h.Spouse)) yield return h.Spouse;
            foreach (var child in Children(h).Where(Follows)) yield return child;
        }

        private static RetainerIndentureRecord Contract(Hero h) => LordshipBehavior.Instance?.GetIndenture(h)
            ?? (Retainer(h.Spouse) ? LordshipBehavior.Instance?.GetIndenture(h.Spouse) : null);

        private static bool ProtectedEstate(Hero h) => LordshipBehavior.Instance?.GetGrant(h)?.IsMarriageSettlement == true
            || Retainer(h.Spouse) && LordshipBehavior.Instance?.GetGrant(h.Spouse)?.IsMarriageSettlement == true;

        internal bool Pending(Hero h) => h != null && _company.Any(s => (s.Negotiating || s.Final)
            && (s.Member == h || s.Member?.Spouse == h || h.Father == s.Member || h.Mother == s.Member));

        internal bool Refuses(Hero h) => h != null && _released.TryGetValue(h, out double until)
            && (until > Now || h.GetRelationWithPlayer() < 0);

        private static bool Safe(Hero h)
        {
            if (!Retainer(h) || !h.IsActive && !h.IsChild || h.IsPrisoner || h.IsTraveling || h.IsPregnant
                || h.DeathMark != KillCharacterAction.KillCharacterActionDetail.None || h.PartyBelongedToAsPrisoner != null
                || h.CurrentSettlement?.IsUnderSiege == true || h.CurrentSettlement?.IsUnderRaid == true
                || h.GovernorOf?.Settlement?.IsUnderSiege == true || HostageCustodyGuard.IsProtected(h)
                || Campaign.Current.GetCampaignBehavior<HostagePactBehavior>()?.IsReserved(h) == true
                || h.Issue != null || Campaign.Current.QuestManager.IsQuestGiver(h)
                || Campaign.Current.IssueManager.Issues.Any(x => x.Value?.AlternativeSolutionHero == h)
                || BetrothalBehavior.IsReserved(h) || StrategicMarriageBehavior.HasMarriageOfferFor(h)
                || ProtectedEstate(h)) return false;
            var p = h.PartyBelongedTo;
            if (OwnsDepartingParty(h)) return false;
            return p == null || (p.IsActive && p.MapEvent == null && p.SiegeEvent == null && !p.IsCurrentlyAtSea
                && !p.IsTransitionInProgress && !p.IsInNavalAutoTravel && p.ActualClan == Clan.PlayerClan && (p.LeaderHero != h ||
                    !p.IsMainParty && p.Army == null && (p.IsLordParty || p.IsCaravan)));
        }

        // RemovePartyLeader clears Leader, but a lord party retains Owner until disband or replacement.
        private static bool OwnsDepartingParty(Hero h) => Clan.PlayerClan.WarPartyComponents.Any(c =>
            c?.MobileParty?.IsActive == true && c.MobileParty.Owner == h && c.MobileParty.LeaderHero != h);

        internal static bool CanLeave(Hero h) => Retainer(h) && !h.IsChild && Contract(h) == null && Household(h).All(Safe);

        private static void Leave(CompanionService s, Parting reason)
        {
            s.Notice = ServiceNotice.Leaving;
            s.Exit = reason;
            s.NextCheck = Now;
            s.Word = CampIssue.None;
            s.Final = false;
        }

        private static Settlement SeekWork(Hero h)
        {
            var position = h.GetCampaignPosition();
            return Town.AllTowns.Select(t => t.Settlement)
                .Where(t => !t.IsUnderSiege && !t.MapFaction.IsAtWarWith(Clan.PlayerClan.MapFaction))
                .OrderBy(t => t.GatePosition.DistanceSquared(position)).FirstOrDefault();
        }

        private bool CanSeekWork(Hero h) => _recruitment && h.IsWanderer && h.Spouse == null
            && !h.Children.Any(c => c.IsAlive) && !Retainer(h.Mother) && !Retainer(h.Father);

        private void Depart(CompanionService s)
        {
            Hero head = s.Member;
            if (!Retainer(head) || !_company.Contains(s)) return;
            var movers = Household(head).ToList();
            var stays = Children(head).Except(movers).ToList();
            // Do not leave a half-retired household if any one of its members is temporarily unavailable.
            if (!movers.All(Safe))
            {
                s.NextCheck = Now + 1;
                if (!s.Deferred) News(head, "{=BC_CL_Wait}{NAME} must wait until the household can travel together.");
                s.Deferred = true;
                return;
            }
            Settlement town = CanSeekWork(head) ? SeekWork(head) : null;
            if (CanSeekWork(head) && town == null) { s.NextCheck = Now + 1; return; }
            foreach (var h in movers)
            {
                var party = h.PartyBelongedTo;
                if (party?.LeaderHero == h)
                {
                    party.RemovePartyLeader();
                    if (h.PartyBelongedTo == party) MakeHeroFugitiveAction.Apply(h);
                    if (party.IsActive && !party.IsDisbanding) DisbandPartyAction.StartDisband(party);
                }
            }
            if (movers.Any(OwnsDepartingParty))
            {
                News(head, "{=BC_CL_HandOver}{NAME} will leave once the troops are safely relieved.");
                s.NextCheck = Now + 1;
                s.Deferred = true;
                return;
            }
            foreach (var h in movers)
                if (h.GovernorOf != null) ChangeGovernorAction.RemoveGovernorOf(h);
            foreach (var h in stays)
            {
                var child = Entry(h);
                child.Parent = head;
                child.Stayed = s.Exit;
                if (OnlyBound(h)) child.Notice = ServiceNotice.FamilyBond;
                Remember(h, s.Exit == Parting.BrokenWord ? -15 : s.Exit == Parting.Hostile ? -10 :
                    s.Exit == Parting.Dismissed ? -5 : -3, "family",
                    s.Exit == Parting.Peaceful ? 2 : s.Exit == Parting.Dismissed ? 3 : 5);
            }
            foreach (Hero h in movers)
            {
                LordshipBehavior.Instance?.EndService(h);
                if (h.CompanionOf == Clan.PlayerClan) RemoveCompanionAction.ApplyAfterQuest(Clan.PlayerClan, h);
                if (h.Clan == Clan.PlayerClan) h.Clan = null;
                if (town != null)
                {
                    if (h.CurrentSettlement != null) LeaveSettlementAction.ApplyForCharacterOnly(h);
                    if (!h.IsActive) h.ChangeState(Hero.CharacterStates.Active);
                    EnterSettlementAction.ApplyForCharacterOnly(h, town);
                    _released[h] = Now + 84;
                }
                else
                {
                    // Disabled wanderers still occupy a spawn slot on load and are later swept as dead.
                    // Change occupation so both the live pool and the next reload retire the template.
                    if (h.IsWanderer || h.IsLord) h.SetNewOccupation(Occupation.Special);
                    DisableHeroAction.Apply(h);
                    h.EncyclopediaText = new TextObject("{=BC_CL_Gone}In {YEAR}, {NAME} left the service of {CAPTAIN}. No further word has reached us.")
                        .SetTextVariable("YEAR", CampaignTime.Now.GetYear).SetTextVariable("NAME", h.Name)
                        .SetTextVariable("CAPTAIN", _captain.Name);
                }
            }
            HouseholdMembership.Invalidate(Clan.PlayerClan);
            _company.RemoveAll(x => movers.Contains(x.Member));
            News(head, town != null ? "{=BC_CL_Seek}{NAME} has left your service to seek another captain."
                : movers.Count > 1 ? "{=BC_CL_FamilyGone}{NAME} and family have left your service."
                : "{=BC_CL_Left}{NAME} has left your service.");
        }

        private static bool OnlyBound(Hero h) => LordshipBehavior.Instance?.GetIndenture(h) != null
            && h.Spouse == null && LordshipBehavior.Instance?.GetGrant(h) == null && !h.Children.Any(c => c.IsAlive)
            && !BetrothalBehavior.IsReserved(h);
    }
}

namespace BellumCivile
{
    using Behaviors;

    public static partial class BellumIntegration
    {
        public static bool IsRetainer(Hero hero) => HouseholdMembership.IsRetainer(hero);
        public static bool IsRulingFamilyMember(Hero hero) => hero?.Clan != null && HouseholdMembership.IsFamily(hero);
        public static bool HasActiveIndenture(Hero hero) => LordshipBehavior.Instance?.GetIndenture(hero) != null;
        public static bool HoldsLordship(Hero hero) => LordshipBehavior.Instance?.GetGrant(hero) != null;
        // Departure policy is only defined for the player household.
        public static Hero[] GetRetainerHousehold(Hero hero) => CompanionLoyaltyBehavior.Household(hero).ToArray();
        public static bool CanLeaveService(Hero hero) => CompanionLoyaltyBehavior.Enabled && CompanionLoyaltyBehavior.CanLeave(hero);
        public static bool IsPendingHouseholdDeparture(Hero hero) => CompanionLoyaltyBehavior.Enabled && CompanionLoyaltyBehavior.Current.Pending(hero);
    }
}
