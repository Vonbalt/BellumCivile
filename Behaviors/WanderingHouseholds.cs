using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.SaveSystem;

namespace BellumCivile.Behaviors
{
    internal sealed class WanderingHousehold
    {
        // Keep the roles explicit. IsChild can already be false before the coming-of-age event fires.
        [SaveableField(1)] internal List<Hero> Adults = new List<Hero>();
        [SaveableField(2)] internal List<Hero> Dependents = new List<Hero>();
        [SaveableField(3)] internal Settlement Town;
        [SaveableField(4)] internal double CleanupAfter;
        [SaveableField(5)] internal double NextReview;
        [SaveableField(6)] internal double NextMove;
        [SaveableField(7)] internal Clan AwaitingFamilyFrom;

        internal Hero Head => Adults.FirstOrDefault();
        internal IEnumerable<Hero> Members => Adults.Concat(Dependents);

        internal bool Together => Head != null && AwaitingFamilyFrom == null && Town != null && !Town.IsUnderSiege
            && Adults.All(h => h.IsActive && h.IsWanderer && !h.IsChild)
            && Dependents.All(h => h.IsChild)
            && Members.All(h => h.CurrentSettlement == Town && Free(h));

        internal static bool Free(Hero h) => (h.IsActive || h.IsNotSpawned) && h.Clan == null
            && h.PartyBelongedTo == null && h.PartyBelongedToAsPrisoner == null
            && h.DeathMark == KillCharacterAction.KillCharacterActionDetail.None && h.GovernorOf == null && h.Issue == null;
    }

    public sealed partial class CompanionLoyaltyBehavior
    {
        private List<WanderingHousehold> _households = new List<WanderingHousehold>();
        private readonly Dictionary<Hero, WanderingHousehold> _byWanderer = new Dictionary<Hero, WanderingHousehold>();
        private Hero _releasing;
        internal bool Placing(Hero hero) => hero != null && hero == _releasing;
        internal WanderingHousehold Wandering(Hero hero) =>
            hero != null && _byWanderer.TryGetValue(hero, out var home) ? home : null;

        internal void RestoreHouseholds()
        {
            _byWanderer.Clear();
            if (_households == null) _households = new List<WanderingHousehold>();
            _households.RemoveAll(home =>
            {
                if (home == null) return true;
                bool Missing(Hero h)
                {
                    if (h == null || _byWanderer.ContainsKey(h)) return true;
                    _byWanderer.Add(h, home);
                    return false;
                }
                home.Adults.RemoveAll(Missing);
                home.Dependents.RemoveAll(Missing);
                return home.Adults.Count + home.Dependents.Count == 0;
            });
        }

        internal WanderingHousehold Track(List<Hero> adults, List<Hero> children, Settlement town, int delay)
        {
            double earliest = Now + Math.Max(84, delay + 30);
            var home = new WanderingHousehold { Adults = adults, Dependents = children,
                Town = town, CleanupAfter = earliest, NextReview = earliest + 168 };
            _households.Add(home);
            foreach (Hero h in home.Members) _byWanderer.Add(h, home);
            return home;
        }

        internal void ForgetWanderer(Hero h)
        {
            var home = Wandering(h);
            if (home == null) return;
            _byWanderer.Remove(h);
            home.Adults.Remove(h);
            home.Dependents.Remove(h);
            if (home.Adults.Count + home.Dependents.Count == 0) _households.Remove(home);
        }

        private void StopTracking(WanderingHousehold home)
        {
            foreach (Hero h in home.Members) _byWanderer.Remove(h);
            _households.Remove(home);
        }

        private static void Place(Hero h, Settlement town)
        {
            if (h.StayingInSettlement == town) return;
            if (h.StayingInSettlement != null) LeaveSettlementAction.ApplyForCharacterOnly(h);
            if (h.IsSpecial) h.StayingInSettlement = town;
            else EnterSettlementAction.ApplyForCharacterOnly(h, town);
        }

        private static void ShelterChild(Hero child, Settlement town)
        {
            child.Clan = null;
            child.SetNewOccupation(Occupation.Special);
            Place(child, town);
        }

        private void ReleaseHousehold(List<Hero> movers, Settlement town, Parting reason)
        {
            int delay = RehireDelay(reason, CampaignTime.DaysInYear);
            var home = Track(movers.Where(h => !h.IsChild).ToList(), movers.Where(h => h.IsChild).ToList(), town, delay);
            foreach (Hero h in movers)
            {
                LordshipBehavior.Instance?.EndService(h);
                if (h.CompanionOf != null)
                {
                    // Fire resets equipment. Also suppress the individual native relocation during this call only.
                    _releasing = h;
                    try { RemoveCompanionAction.ApplyAfterQuest(h.CompanionOf, h); }
                    finally { _releasing = null; }
                }
                if (h.PartyBelongedTo != null) h.PartyBelongedTo.MemberRoster.RemoveTroop(h.CharacterObject);
                if (h.Clan != null) h.Clan = null;
                if (home.Dependents.Contains(h)) h.SetNewOccupation(Occupation.Special);
                else
                {
                    if (!h.IsWanderer) h.SetNewOccupation(Occupation.Wanderer);
                    if (!h.IsActive) h.ChangeState(Hero.CharacterStates.Active);
                    _released[h] = Now + delay;
                }
                Place(h, town);
            }
        }

        internal bool IsFreeDependent(Hero h) => h?.Clan == null && Wandering(h)?.Dependents.Contains(h) == true;

        internal void ComeOfAge(Hero h)
        {
            if (!IsFreeDependent(h) || h.IsChild || !WanderingHousehold.Free(h)) return;
            Settlement town = Wandering(h).Town;
            if (town == null) return;
            ForgetWanderer(h);
            Track(new List<Hero> { h }, new List<Hero>(), town, 0);
            h.SetNewOccupation(Occupation.Wanderer);
            if (!h.IsActive) h.ChangeState(Hero.CharacterStates.Active);
            Place(h, town);
        }

        // Vanilla swaps one eligible traveller from each town. Never offer the same household twice.
        internal bool CanLead(Hero h)
        {
            var home = Wandering(h);
            return home == null || home.Head == h && home.Together;
        }

        internal void Follow(Hero h, Settlement town)
        {
            var home = Wandering(h);
            if (home == null || home.Head != h || town == null || h.Clan != null) return;
            home.Town = town;
            foreach (Hero member in home.Members.Skip(1))
                if (WanderingHousehold.Free(member)) Place(member, town);
        }

        internal bool TryCleanup(Hero selected)
        {
            var home = Wandering(selected);
            if (home == null) return false;
            if (_employment?.PreserveWanderers == true) return true;
            if (home.Head != selected || Now < home.CleanupAfter || !home.Together
                || home.Town == Hero.MainHero.CurrentSettlement || home.Members.Any(h => Refuses(h)
                    || h.IsPregnant || Campaign.Current.QuestManager.IsQuestGiver(h)
                    || h == Hero.OneToOneConversationHero)) return true;
            StopTracking(home);
            foreach (Hero h in home.Members.Reverse())
            {
                _released.Remove(h);
                KillCharacterAction.ApplyByRemove(h);
            }
            return true;
        }

        // Snapshot before other OnClanDestroyed listeners can detach the parents. Their employer
        // owns adult releases; children must be out of the clan before DestroyClanAction resumes.
        internal void ShelterDependents(Clan clan)
        {
            if (clan == null || clan.IsBanditFaction || clan.Companions.Count == 0) return;
            var seen = new HashSet<Hero>();
            foreach (var parent in clan.Companions.ToList())
            {
                if (!seen.Add(parent) || parent == Hero.MainHero || parent.IsChild || !parent.IsAlive
                    || HouseholdMembership.IsFamily(parent) || Wandering(parent) != null) continue;
                var adults = new List<Hero> { parent };
                var spouse = parent.Spouse;
                if (spouse?.Clan == clan && spouse.IsAlive && !spouse.IsChild && spouse != clan.Leader
                    && !HouseholdMembership.IsFamily(spouse) && seen.Add(spouse)) adults.Add(spouse);
                var children = adults.SelectMany(h => h.Children).Distinct().Where(h => h.Clan == clan
                    && h.IsAlive && h.IsChild && !h.IsDisabled && !h.IsPrisoner && !h.IsTraveling
                    && h.PartyBelongedTo == null && h.CompanionOf == null && !HouseholdMembership.IsFamily(h)
                    && Wandering(h) == null).ToList();
                if (children.Count == 0 && (adults.Count < 2 || _employment == null)) continue;
                var town = adults.Select(h => h.CurrentSettlement).FirstOrDefault(s => s?.IsTown == true && !s.IsUnderSiege)
                    ?? Town.AllTowns.FirstOrDefault(t => !t.Settlement.IsUnderSiege)?.Settlement
                    ?? Town.AllTowns.FirstOrDefault()?.Settlement;
                if (town == null) continue;
                Track(adults, children, town, 0);
                foreach (var h in children) ShelterChild(h, town);
            }
        }

        private void ReviewHouseholds()
        {
            if (_households.Count == 0) return;
            bool preserve = _employment?.PreserveWanderers == true;
            bool moveFamily = _employment?.ReplacesTownSwaps == true;
            foreach (var home in _households.ToArray())
            {
                foreach (Hero h in home.Members.Where(h => !h.IsAlive || h.IsDisabled).ToList()) ForgetWanderer(h);
                if (home.Head == null || Wandering(home.Head) != home) continue;
                Clan employer = home.Head.Clan;
                if (employer != null) { RejoinEmployer(home.Head); continue; }
                if (!WanderingHousehold.Free(home.Head)) continue;
                if (home.AwaitingFamilyFrom != null)
                {
                    ReceiveHousehold(home.Head, home.AwaitingFamilyFrom);
                    if (home.AwaitingFamilyFrom != null || Wandering(home.Head) != home) continue;
                }
                var town = home.Head.CurrentSettlement;
                if (town?.IsTown == true && (town != home.Town || home.Members.Any(h => h.CurrentSettlement != town)))
                    Follow(home.Head, town);
                if (moveFamily && home.Adults.Count + home.Dependents.Count > 1 && Now >= home.NextMove
                    && home.Together && home.Town != Hero.MainHero.CurrentSettlement)
                {
                    // Stagger existing households as well as newly released ones.
                    if (home.NextMove > 0)
                    {
                        MoveFamily(home);
                        moveFamily = false;
                    }
                    home.NextMove = Now + MBRandom.RandomInt(14, 31);
                }
                // Some clan-born adults have no unique tavern template and never get a native cleanup roll.
                if (!preserve && Now >= home.NextReview)
                {
                    home.NextReview = Now + 30;
                    if ((home.Head.Father != null || home.Head.Mother != null || home.Head.Template?.Occupation != Occupation.Wanderer)
                        && MBRandom.RandomInt(16) == 0) TryCleanup(home.Head);
                }
            }
        }

        // Culture matching replaces the vanilla swap entirely, but excludes Bellum families.
        // Sample a destination without constructing a list or scanning the world's heroes.
        private void MoveFamily(WanderingHousehold home)
        {
            Settlement destination = null;
            int candidates = 0;
            var culture = home.Head.Culture;
            var playerTown = Hero.MainHero.CurrentSettlement;
            foreach (var town in Town.AllTowns)
            {
                var next = town.Settlement;
                if (next == home.Town || next == playerTown || next.IsUnderSiege || next.Culture != culture) continue;
                if (MBRandom.RandomInt(++candidates) == 0) destination = next;
            }
            if (destination == null) return;
            Place(home.Head, destination);
            Follow(home.Head, destination);
        }

        // Native recruitment announces one adult at a time. Wait for the last one before
        // moving any minor, including when another mod handles the hiring.
        internal void RejoinEmployer(Hero adult)
        {
            var home = Wandering(adult);
            if (home == null || !home.Adults.Contains(adult)) return;
            var employer = adult.Clan;
            if (employer == null || employer.IsEliminated || home.Adults.Any(h => h.Clan != employer)
                || home.Dependents.Any(h => !h.IsChild)) return;
            foreach (var h in home.Dependents)
            {
                if (h.Clan != null) continue;
                h.SetNewOccupation(Occupation.Lord);
                h.Clan = employer;
            }
            HouseholdMembership.Invalidate(employer);
            StopTracking(home);
        }
    }
}
