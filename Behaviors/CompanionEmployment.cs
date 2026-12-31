using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;

namespace BellumCivile.Behaviors
{
    public sealed partial class CompanionLoyaltyBehavior
    {
        private WandererEmployment _employment;
        internal bool EmploymentActive => _employment != null;

        internal void ConnectWanderers(Type api)
        {
            _employment = WandererEmployment.Connect(api, OnWanderer);
        }

        internal void DisconnectWanderers()
        {
            _employment?.Disconnect();
            _employment = null;
        }

        private bool ProviderOwnsRelease(Hero hero)
        {
            if (_employment == null) return false;
            // A failed query is not permission to start a second departure. A joint
            // request may also be recorded against just the named partner.
            if (_employment.IsLeaving(hero) != false) return true;
            Hero spouse = hero.Spouse;
            return _employment.SupportsHouseholds && spouse?.IsAlive == true && spouse.IsWanderer
                && spouse.CompanionOf == hero.Clan && _employment.IsLeaving(spouse) != false;
        }

        // Only called after Bellum's own release safeguards. Never run both departures.
        internal bool RequestWandererRelease(CompanionService s, int moving, int staying)
        {
            if (s.ReleaseEmployer != null) return true;
            Hero hero = s.Member;
            if (_employment == null || !hero.IsWanderer || hero.CompanionOf == null || hero.CompanionOf != hero.Clan)
                return false;
            Clan employer = hero.Clan;
            Hero spouse = hero.Spouse?.IsAlive == true ? hero.Spouse : null;
            if (!_employment.SupportsHouseholds && (moving != 1 || staying != 0 || spouse != null)) return false;
            if (spouse != null && (moving < 2 || spouse == hero || spouse.Spouse != hero || !spouse.IsWanderer
                || spouse.CompanionOf != employer || !SameService(hero, spouse))) return false;
            if (spouse != null && Find(spouse)?.ReleaseEmployer == employer) return true;
            bool angry = s.Exit == Parting.Hostile || s.Exit == Parting.BrokenWord;
            string result = _employment.Release(hero, angry);
            if (result != "Released" && result != "Pending" && hero.Clan == employer && !ProviderOwnsRelease(hero))
                return false;
            s.ReleaseEmployer = employer;
            // Only the named companion parted in anger. Suspend the partner's own
            // loyalty decisions until the pair leaves or the provider ends the request.
            CompanionService partner = spouse == null ? null : Entry(spouse);
            if (partner != null)
            {
                partner.ReleaseEmployer = employer;
                partner.Notice = ServiceNotice.Leaving;
                partner.Exit = Parting.None;
            }
            // Notifications are delivered later. A completed release must also survive a save now.
            if (hero.Clan == null) FinishRelease(s);
            if (partner != null && spouse.Clan == null) FinishRelease(partner);
            return true;
        }

        private void FinishRelease(CompanionService s)
        {
            Hero hero = s.Member;
            _company.Remove(s);
            HouseholdMembership.Invalidate(s.ReleaseEmployer);
            if (!hero.IsAlive || !hero.IsWanderer || hero.IsDisabled) return;
            // Left may arrive after a new hire. Do not touch the new employer's grants.
            if (s.Exit != Parting.None && s.ReleaseEmployer == Clan.PlayerClan)
                _released[hero] = Now + RehireDelay(s.Exit, CampaignTime.DaysInYear);
            if (hero.Clan != null) return;
            LordshipBehavior.Instance?.EndService(hero);
            if (hero.Spouse == null && hero.Children?.Any() != true && Wandering(hero) == null) return;
            if (s.Exit != Parting.None && s.ReleaseEmployer == Clan.PlayerClan)
            {
                var children = hero.Children ?? Enumerable.Empty<Hero>();
                if (ReleasedAdult(hero.Spouse))
                    children = children.Concat(hero.Spouse.Children ?? Enumerable.Empty<Hero>());
                RememberDepartingParent(s, children.Distinct().Where(h => h?.Clan == s.ReleaseEmployer && !h.IsChild && ServiceMember(h)));
            }
            ReceiveHousehold(hero, s.ReleaseEmployer);
        }

        // Reconcile a saved handoff even if the other mod was removed or a notice was missed.
        internal void ReviewReleases()
        {
            for (int i = _company.Count - 1; i >= 0; --i)
            {
                var s = _company[i];
                if (s?.ReleaseEmployer == null) continue;
                var h = s.Member;
                if (h == null || !h.IsAlive || !h.IsWanderer || h.IsDisabled
                    || h.Clan != null && h.Clan != s.ReleaseEmployer)
                    _company.RemoveAt(i);
                else if (h.Clan == null) FinishRelease(s);
                else if (!ProviderOwnsRelease(h))
                {
                    s.ReleaseEmployer = null;
                    if (s.Exit == Parting.None) s.Notice = ServiceNotice.None;
                    else s.NextCheck = Now;
                }
            }
        }

        private static bool ReleasedAdult(Hero h) => h != null && h.Clan == null && h.IsAlive && h.IsWanderer
            && !h.IsDisabled && !h.IsChild && h != Hero.MainHero;

        private static bool FollowsParent(Hero child, Clan former)
        {
            bool Remains(Hero parent) => parent?.Clan == former && parent.IsAlive;
            return child?.Clan == former && child.IsAlive && child.IsChild && !child.IsDisabled
                && child.CompanionOf == null && !Remains(child.Father) && !Remains(child.Mother)
                && HouseholdMembership.IsRetainer(child);
        }

        private void JoinReleasedSpouse(WanderingHousehold home, Hero joining)
        {
            // Both partners can already have individual records, e.g. after coming of age.
            var previous = Wandering(joining);
            if (previous != null)
            {
                StopTracking(previous);
                home.CleanupAfter = Math.Max(home.CleanupAfter, previous.CleanupAfter);
                home.NextReview = Math.Max(home.NextReview, previous.NextReview);
                foreach (Hero h in previous.Dependents)
                {
                    home.Dependents.Add(h);
                    _byWanderer.Add(h, home);
                }
            }
            home.Adults.Add(joining);
            _byWanderer.Add(joining, home);
        }

        // Left is per adult. Re-read live family ties on either notice and after a delayed arrival.
        private void ReceiveHousehold(Hero hero, Clan former)
        {
            if (former == null || !ReleasedAdult(hero)) return;
            var spouse = hero.Spouse;
            bool freeSpouse = ReleasedAdult(spouse) && spouse != hero;
            var home = Wandering(hero);
            if (home == null && !freeSpouse && hero.Children?.Any() != true) return;
            var town = hero.CurrentSettlement;
            bool arrived = town?.IsTown == true && WanderingHousehold.Free(hero);
            bool pair = freeSpouse && arrived && spouse.CurrentSettlement == town && WanderingHousehold.Free(spouse);
            var other = pair ? Wandering(spouse) : null;
            if (home != null && !home.Adults.Contains(hero) || other != null && !other.Adults.Contains(spouse)) return;
            if (pair && home != other && (home?.Adults.Count > 1 || other?.Adults.Count > 1)) return;

            var children = hero.Children ?? Enumerable.Empty<Hero>();
            if (pair) children = children.Concat(spouse.Children ?? Enumerable.Empty<Hero>());
            var dependents = children.Distinct().Where(h => Wandering(h) == null && FollowsParent(h, former)).ToList();
            bool waiting = freeSpouse && !pair && (!arrived || spouse.CurrentSettlement == null || spouse.CurrentSettlement == town);
            if (!pair && !waiting && dependents.Count == 0)
            {
                if (home?.Head != hero) return;
                home.AwaitingFamilyFrom = null;
                if (arrived) Follow(hero, town);
                return;
            }

            home = home ?? other ?? Track(new List<Hero> { hero }, new List<Hero>(), arrived ? town : null, 0);
            if (pair && home.Adults.Count == 1) JoinReleasedSpouse(home, home.Head == hero ? spouse : hero);
            foreach (var child in dependents)
            {
                if (!arrived || town.IsUnderSiege || child.PartyBelongedTo != null || !Safe(child))
                {
                    waiting = true;
                    continue;
                }
                home.Dependents.Add(child);
                _byWanderer.Add(child, home);
                ShelterChild(child, town);
            }
            home.AwaitingFamilyFrom = waiting ? former : null;
            if (arrived && (pair || home.Head == hero)) Follow(home.Head, town);
        }

        private void OnWanderer(string kind, Hero hero, Clan employer, string reason)
        {
            // The provider disables a throwing listener. An invalid notice must not silence later ones.
            if (hero == null || _employment == null) return;
            try
            {
                var s = Find(hero);
                switch (kind)
                {
                    case "Leaving":
                        if (s != null && employer != null && hero.Clan == employer && employer == Clan.PlayerClan
                            && hero.IsWanderer && hero.IsAlive)
                        {
                            s.ReleaseEmployer = employer;
                            s.Notice = ServiceNotice.Leaving;
                        }
                        break;
                    case "Left":
                        if (employer == null || hero.Clan == employer) return;
                        HouseholdMembership.Invalidate(employer);
                        if (s?.ReleaseEmployer == employer && reason != "BecameLord")
                        {
                            FinishRelease(s);
                            break;
                        }
                        if (employer == Clan.PlayerClan && s != null) _company.Remove(s);
                        if (reason != "BecameLord") ReceiveHousehold(hero, employer);
                        break;
                    case "ReleaseEnded":
                        if (s?.ReleaseEmployer != null && (employer == null || s.ReleaseEmployer == employer))
                            _company.Remove(s);
                        break;
                    case "Promoted":
                        if (s != null && !Retainer(hero)) _company.Remove(s);
                        if (hero.Clan != null && !hero.IsWanderer) ForgetWanderer(hero);
                        break;
                    case "Hired":
                        if (employer == null || hero.Clan != employer) return;
                        HouseholdMembership.Invalidate(employer);
                        RejoinEmployer(hero);
                        if (employer == Clan.PlayerClan)
                        {
                            _released.Remove(hero);
                            if (Enabled && Retainer(hero)) Entry(hero);
                        }
                        break;
                }
            }
            catch (Exception ex) { BellumCivileLogger.Log($"Wanderer notice {kind}/{reason}: {ex.Message}"); }
        }
    }
}
