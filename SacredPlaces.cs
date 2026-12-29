using System;
using System.Collections.Generic;
using System.Linq;
using BellumCivile.Behaviors;
using BellumCivile.WarPeace;
using TaleWorlds.Localization;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Settlements;

namespace BellumCivile
{
    internal sealed partial class CalradiaPolitics
    {
        private readonly Func<string, string[]> _holySites;
        private readonly Func<string, string[]> _siteInfo, _heresyOf;
        internal bool HasTaking { get; }
        private readonly Dictionary<string, string[]> _sites = new Dictionary<string, string[]>();
        internal bool HasSites => HasFaith && _holySites != null;

        internal string[] SiteInfo(string id)
        {
            if (!HasSites || string.IsNullOrEmpty(id)) return null;
            try { return _siteInfo?.Invoke(id); }
            catch (Exception ex) { Warn("Sanctuary", ex); return null; }
        }

        internal WarTargetMotiveType? ReligiousDispute(string sponsor, string opponent)
        {
            // HeresyOf records ancestry even after recognition. Only live hostility is a cause for war.
            if (Compare(sponsor, opponent) != FaithAffinity.Hostile) return null;
            try
            {
                var descent = _heresyOf?.Invoke(opponent);
                if (descent?.Length > 0 && descent[0] == sponsor) return WarTargetMotiveType.WarAgainstHeresy;
            }
            catch (Exception ex) { Warn("Religious dispute", ex); }
            return WarTargetMotiveType.ReligiousEnmity;
        }

        internal string[] Worshippers(string id)
        {
            if (!HasSites || string.IsNullOrEmpty(id)) return Array.Empty<string>();
            if (_sites.TryGetValue(id, out var found)) return found;
            try { found = _holySites(id); }
            catch (Exception ex) { Warn("Holy sites", ex); }
            return _sites[id] = found ?? Array.Empty<string>();
        }

        private void SiteChanged(string id, string site, string faith, string change, string reason)
        {
            if (OnThread && id != null) _sites.Remove(id);
        }

        private void Taken(string id, string by, string choice)
        {
            if (!HasSites || string.IsNullOrEmpty(id) || string.IsNullOrEmpty(by)) return;
            var realm = Settlement.Find(id)?.OwnerClan?.Kingdom;
            if (realm != null)
                Campaign.Current?.GetCampaignBehavior<MarshalCampaignBehavior>()?.SanctuaryTaken(realm, id, by, choice);
            if (realm?.Leader?.StringId == by)
                PoliticalContextBehavior.SacredResponse(realm, Worshippers(id), choice);
        }
    }

    // One per ranking, not one per enemy. A shared sanctuary kept by any of its faiths is safe.
    internal sealed class SacredInterest
    {
        private readonly CalradiaPolitics _api;
        private readonly Hero _lord;
        private readonly string _faith, _tradition;
        private bool? _devout;
        private bool _zealous;

        internal SacredInterest(CalradiaPolitics api, Hero lord, string tradition)
        {
            _api = api;
            _lord = lord;
            _faith = api.Faith(lord.StringId);
            _tradition = tradition;
        }

        internal static int Weight(bool personal, bool devout, bool zealous, bool tradition) =>
            Math.Min(15, (personal ? 5 + (devout ? 3 : 0) + (zealous ? 5 : 0) : 0) + (tradition ? 5 : 0));

        internal static int DisputeWeight(WarTargetMotiveType? dispute, bool devout, bool zealous, bool tradition)
        {
            int zeal = zealous ? 5 : 0;
            if (dispute == WarTargetMotiveType.WarAgainstHeresy)
                return 5 + (devout ? 5 : 0) + zeal + (tradition ? 5 : 0);
            if (dispute == WarTargetMotiveType.ReligiousEnmity)
                return 3 + (devout ? 3 : 0) + zeal + (tradition ? 4 : 0);
            return 0;
        }

        private void ReadTraits()
        {
            if (_devout.HasValue) return;
            _devout = _api.Devotion(_lord.StringId) == "devout";
            _zealous = PoliticalContextBehavior.For(_lord).Observance == 3;
        }

        internal int Score(Kingdom target, List<Settlement> fiefs, WarTargetScore result = null)
        {
            if (BellumKingdomVisibilityHelper.IsTemporaryBellumKingdom(target)) return 0;
            string opponent = _api.Faith(target.Leader?.StringId);
            var dispute = _api.ReligiousDispute(_faith, opponent);
            if (dispute.HasValue) ReadTraits();
            int hostility = DisputeWeight(dispute, _devout == true, _zealous, _faith == _tradition);
            Settlement recovery = null, rival = null;
            string restoredFaith = null;
            int best = 0;
            foreach (var fief in fiefs)
            {
                var ids = _api.Worshippers(fief.StringId);
                if (ids.Length == 0) continue;
                bool personal = !string.IsNullOrEmpty(_faith) && Array.IndexOf(ids, _faith) >= 0;
                bool tradition = !string.IsNullOrEmpty(_tradition) && Array.IndexOf(ids, _tradition) >= 0;
                if (!personal && !tradition)
                {
                    if (hostility > 0 && Array.IndexOf(ids, opponent) >= 0 &&
                        (rival == null || string.CompareOrdinal(fief.StringId, rival.StringId) < 0))
                        rival = fief;
                    continue;
                }
                string holder = _api.Faith(fief.OwnerClan?.Leader?.StringId);
                if (holder.Length == 0 || Array.IndexOf(ids, holder) >= 0) continue;
                if (personal) ReadTraits();
                int weight = Weight(personal, _devout == true, _zealous, tradition);
                if (weight < best || (weight == best && string.CompareOrdinal(fief.StringId, recovery.StringId) >= 0)) continue;
                best = weight;
                recovery = fief;
                restoredFaith = personal ? _faith : _tradition;
            }
            // Cap the combined attraction, not the relative weights used to choose the public reason.
            int total = Math.Min(25, best + hostility);
            if (total == 0 || result == null) return total;
            if (recovery != null)
                result.Motives.Add(new WarTargetMotive { Type = WarTargetMotiveType.HolySiteRecovery,
                    Score = best, Subject = recovery.Name, SubjectId = recovery.StringId, SiteFaithId = restoredFaith });
            if (dispute.HasValue)
            {
                string name = _api.FaithName(opponent);
                result.Motives.Add(new WarTargetMotive { Type = dispute.Value, Score = hostility,
                    Subject = string.IsNullOrEmpty(name) ? new TextObject("{=BC_RivalFaith}the rival faith") : new TextObject("{=!}" + name),
                    SubjectId = rival?.StringId, SiteFaithId = opponent });
            }
            result.Score += total;
            result.Reasons.Add($"religious interests +{total}");
            return total;
        }
    }
}

namespace BellumCivile.Behaviors
{
    internal sealed partial class PoliticalContextBehavior
    {
        internal static bool HasSites => _api?.HasSites == true;

        internal static SacredInterest SacredInterest(Clan clan)
        {
            if (_api?.HasSites != true || clan?.Leader == null || !WarPeaceRevampBehavior.IsRevampEnabled()
                || BellumKingdomVisibilityHelper.IsTemporaryBellumKingdom(clan.Kingdom)) return null;
            var faction = FactionManagerBehavior.Instance?.GetIdeologicalFaction(clan);
            return new SacredInterest(_api, clan.Leader, faction?.Type == FactionType.Tradition ? faction.TraditionFaith : null);
        }

        private static void OnSacredConquest(Settlement site, bool open, Hero owner, Hero former, Hero captor,
            ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail detail)
        {
            if (_api?.HasSites != true || site == null || detail != ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.BySiege) return;
            var conqueror = captor ?? owner;
            var realm = owner?.Clan?.Kingdom;
            if (realm == null || former == null || conqueror?.Clan?.Kingdom != realm || former.Clan?.Kingdom == realm ||
                BellumKingdomVisibilityHelper.IsTemporaryBellumKingdom(former.Clan?.Kingdom)) return;
            var faiths = _api.Worshippers(site.StringId);
            // Faiths only fires Taken for outsiders. A fellow believer has no decision to make.
            if (faiths.Length == 0) return;
            string previous = Faith(former);
            if (previous.Length != 0 && !faiths.Contains(previous)
                && faiths.Contains(Faith(conqueror)) && faiths.Contains(Faith(owner)))
                SacredResponse(realm, faiths, "restored");
        }

        internal static void SacredResponse(Kingdom realm, string[] faiths, string deed)
        {
            if (BellumKingdomVisibilityHelper.IsTemporaryBellumKingdom(realm)) return;
            var faction = FactionManagerBehavior.Instance?.GetFactionsInKingdom(realm).FirstOrDefault(f => f.Type == FactionType.Tradition);
            if (faction != null && faiths.Contains(faction.TraditionFaith))
                faction.SacredDeed(deed, (float)CampaignTime.Now.ToDays);
        }
    }
}
