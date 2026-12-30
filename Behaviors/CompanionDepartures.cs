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
        private static bool SameService(Hero h, Hero other) => other?.Clan == h.Clan && ServiceMember(other);

        // Both parents' children, including stepchildren, but never another house's retainers.
        private static IEnumerable<Hero> Children(Hero h) => h.Children
            .Concat(SameService(h, h.Spouse) ? h.Spouse.Children : Enumerable.Empty<Hero>())
            .Distinct().Where(child => SameService(h, child));

        internal static IEnumerable<Hero> Household(Hero h, bool includeChildren = true)
        {
            if (!ServiceMember(h) || h.IsChild) yield break;
            yield return h;
            if (SameService(h, h.Spouse)) yield return h.Spouse;
            if (!includeChildren) yield break;
            foreach (var child in Children(h))
                if (child.IsChild) yield return child;
        }

        private static RetainerIndentureRecord Contract(Hero h) => LordshipBehavior.Instance?.GetIndenture(h)
            ?? (SameService(h, h.Spouse) ? LordshipBehavior.Instance?.GetIndenture(h.Spouse) : null);

        private static bool ProtectedEstate(Hero h) => LordshipBehavior.Instance?.GetGrant(h)?.IsMarriageSettlement == true
            || SameService(h, h.Spouse) && LordshipBehavior.Instance?.GetGrant(h.Spouse)?.IsMarriageSettlement == true;

        internal bool Pending(Hero h) => h != null && h.Clan == Clan.PlayerClan
            && _company.Any(s => (s.Negotiating || s.Final) && Household(s.Member, h.IsChild).Contains(h));

        internal static int RehireDelay(Parting reason, int daysInYear) =>
            reason == Parting.Hostile || reason == Parting.BrokenWord ? Math.Max(1, daysInYear) : 30;

        internal bool Refuses(Hero h) => h != null && _released.TryGetValue(h, out double until) && Now < until;

        private static bool Safe(Hero h)
        {
            if (!ServiceMember(h) || !h.IsActive && !h.IsChild || h.IsPrisoner || h.IsTraveling || h.IsPregnant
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
                && !p.IsTransitionInProgress && !p.IsInNavalAutoTravel && p.ActualClan == h.Clan && (p.LeaderHero != h ||
                    !p.IsMainParty && p.Army == null && (p.IsLordParty || p.IsCaravan)));
        }

        // RemovePartyLeader clears Leader, but a lord party retains Owner until disband or replacement.
        private static bool OwnsDepartingParty(Hero h) => h.Clan.WarPartyComponents.Any(c =>
            c?.MobileParty?.IsActive == true && c.MobileParty.Owner == h && c.MobileParty.LeaderHero != h);

        internal static bool HasHouseholdIndenture(Hero h) => LordshipBehavior.Instance?.Ready == true
            && ServiceMember(h) && !h.IsChild && Contract(h) != null;

        internal static bool CanLeave(Hero h) => Campaign.Current != null && LordshipBehavior.Instance?.Ready == true
            && ServiceMember(h) && !h.IsChild && Contract(h) == null && Household(h).All(Safe);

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

        // The fallback can place one adult in town, never split a couple or strand a minor.
        internal bool CanSeekWork(Hero h) => _recruitment && h.IsWanderer && !h.IsChild && h.Spouse?.IsAlive != true
            && !h.Children.Any(c => c.IsAlive && c.IsChild);

        private void Depart(CompanionService s)
        {
            Hero head = s.Member;
            if (!Retainer(head) || !_company.Contains(s)) return;
            var movers = Household(head).ToList();
            var stays = Children(head).Where(child => !child.IsChild).ToList();
            // Do not leave a half-retired household if any one of its members is temporarily unavailable.
            if (!movers.All(Safe))
            {
                s.NextCheck = Now + 1;
                if (!s.Deferred) News(head, "{=BC_CL_Wait}{NAME} must wait until the household can travel together.");
                s.Deferred = true;
                return;
            }
            bool seekWork = movers.Count == 1 && CanSeekWork(head);
            Settlement town = seekWork ? SeekWork(head) : null;
            if (seekWork && town == null) { s.NextCheck = Now + 1; return; }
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
                    _released[h] = Now + RehireDelay(s.Exit, CampaignTime.DaysInYear);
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
        // Queries take an employed adult. They never move anyone or initiate a loyalty review.
        public static Hero[] GetRetainerHousehold(Hero hero) => CompanionLoyaltyBehavior.Household(hero).ToArray();
        public static Hero[] GetRetainerHouseholdAdults(Hero hero) => CompanionLoyaltyBehavior.Household(hero, includeChildren: false).ToArray();
        public static Hero[] GetRetainerDependents(Hero hero) => CompanionLoyaltyBehavior.Household(hero).Where(h => h.IsChild).ToArray();
        public static bool HasHouseholdIndenture(Hero hero) => CompanionLoyaltyBehavior.HasHouseholdIndenture(hero);
        public static bool CanLeaveService(Hero hero) => CompanionLoyaltyBehavior.CanLeave(hero);
        public static bool IsPendingHouseholdDeparture(Hero hero) => CompanionLoyaltyBehavior.Enabled && CompanionLoyaltyBehavior.Current.Pending(hero);
    }
}
