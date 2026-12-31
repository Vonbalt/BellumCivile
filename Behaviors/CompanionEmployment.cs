using System;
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

        // Only called after Bellum's own release safeguards. Never run both departures.
        internal bool RequestWandererRelease(CompanionService s, int moving, int staying)
        {
            if (s.ReleaseEmployer != null) return true;
            Hero hero = s.Member;
            if (_employment == null || moving != 1 || staying != 0 || hero.Spouse?.IsAlive == true
                || !hero.IsWanderer || hero.CompanionOf == null || hero.CompanionOf != hero.Clan) return false;
            Clan employer = hero.Clan;
            bool angry = s.Exit == Parting.Hostile || s.Exit == Parting.BrokenWord;
            string result = _employment.Release(hero, angry);
            if (result != "Released" && result != "Pending" && hero.Clan == employer
                && _employment.IsLeaving(hero) == false)
                return false;
            s.ReleaseEmployer = employer;
            // Notifications are delivered later. A completed release must also survive a save now.
            if (hero.Clan == null) FinishRelease(s);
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
            if (hero.Clan == null) LordshipBehavior.Instance?.EndService(hero);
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
                else if (_employment == null || _employment.IsLeaving(h) == false)
                {
                    s.ReleaseEmployer = null;
                    if (s.Exit == Parting.None) s.Notice = ServiceNotice.None;
                    else s.NextCheck = Now;
                }
            }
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
                        if (s?.ReleaseEmployer == employer) FinishRelease(s);
                        else if (employer == Clan.PlayerClan && s != null) _company.Remove(s);
                        // A clan-destruction notice can precede arrival in the new town.
                        if (hero.Clan == null && Wandering(hero)?.Head == hero && WanderingHousehold.Free(hero)
                            && hero.CurrentSettlement?.IsTown == true) Follow(hero, hero.CurrentSettlement);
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
