using System;
using System.Collections.Generic;
using System.Globalization;
using BellumCivile.Behaviors;
using TaleWorlds.CampaignSystem;

namespace BellumCivile
{
    // Reuse the sixth saved seat. The assignment prefix identifies its role in an existing save.
    internal static class Chaplaincy
    {
        internal const PrivyCouncilOffice Seat = PrivyCouncilOffice.SecondAdvisor;
        internal const string Spread = "chaplain_spread";
        internal const string Devotion = "chaplain_devotion";
        internal const string Concord = "chaplain_concord";
        private static CalradiaPolitics _api;
        private static bool _dirty;
        private static readonly Dictionary<string, string[]> Pulls = new Dictionary<string, string[]>(StringComparer.Ordinal);
        private static readonly HashSet<string> CachedOfficers = new HashSet<string>(StringComparer.Ordinal);
        private static Dictionary<Kingdom, float> _concord = new Dictionary<Kingdom, float>();

        internal static bool Enabled { get; private set; }
        internal static bool IsChaplain(PrivyCouncilOffice office) => office == Seat && Enabled;
        internal static bool IsDuty(string id) => id?.StartsWith("chaplain_", StringComparison.OrdinalIgnoreCase) == true;

        internal static void Sync(CalradiaPolitics api)
        {
            _api = api;
            // A brief interruption suspends effects, not the office or an incumbent's tenure.
            bool enabled = api?.HasFaith == true ? api.EnableChaplain(PullFor)
                : Enabled && api != null && !api.FaithInactive;
            if (enabled == Enabled) return;
            Enabled = enabled;
            _dirty = true;
            var campaign = Campaign.Current;
            campaign?.GetCampaignBehavior<PrivyCouncilBehavior>()?.InvalidateRuntimeCache();
            if (!enabled)
            {
                CachedOfficers.Clear();
                Pulls.Clear();
                _concord.Clear();
                campaign?.GetCampaignBehavior<DynamicRelationBehavior>()?.InvalidateBaselineCache();
            }
        }

        internal static void Clear()
        {
            _api = null;
            Enabled = _dirty = false;
            CachedOfficers.Clear();
            Pulls.Clear();
            _concord.Clear();
        }

        internal static bool? Qualified(string crown, string candidate, string devotion, bool excommunicated)
        {
            if (excommunicated) return false;
            if (string.IsNullOrEmpty(crown) || string.IsNullOrEmpty(candidate)) return null;
            if (candidate != crown) return false;
            if (string.IsNullOrEmpty(devotion)) return null;
            return devotion == "practising" || devotion == "devout";
        }

        internal static bool? Qualified(Kingdom realm, Clan house) =>
            Qualified(PoliticalContextBehavior.Faith(realm?.RulingClan?.Leader), PoliticalContextBehavior.Faith(house?.Leader),
                PoliticalContextBehavior.Devotion(house?.Leader), PoliticalContextBehavior.For(house?.Leader).Excommunicated);

        internal static bool CanStand(PrivyCouncilOffice office, Kingdom realm, Clan house) =>
            !IsChaplain(office) || Qualified(realm, house) == true;

        internal static float PullWeight(float skill, float multiplier = 1f) =>
            Math.Min(10f, Math.Max(1f, skill * .1f)) * multiplier;
        internal static float ConcordRate(float skill, float multiplier = 1f) =>
            Math.Min(1f, Math.Min(.75f, .25f + .005f * skill) * multiplier);
        internal static int Relief(int opinion, float rate) =>
            opinion < 0 ? (int)Math.Round(-opinion * rate, MidpointRounding.AwayFromZero) : 0;

        internal static int ReliefFor(Kingdom realm, Hero first, Hero second)
        {
            if (!Enabled || _api?.HasFaith != true || !_concord.TryGetValue(realm, out float rate)) return 0;
            return Relief(DynamicRelationBaselineHelper.FaithOpinion(
                PoliticalContextBehavior.Relationship(first, second), null), rate);
        }

        internal static void MarkDirty() => _dirty = true;

        internal static void QualificationChanged(string heroId)
        {
            if (Enabled && CachedOfficers.Contains(heroId)) MarkDirty();
        }

        // Faiths queries every settlement. No council or world lookups during those callbacks.
        private static string[] PullFor(string id) =>
            Enabled && _api?.HasFaith == true && id != null && Pulls.TryGetValue(id, out var pull) ? pull : null;

        internal static void Refresh(PrivyCouncilBehavior council)
        {
            if (!Enabled || _api?.HasFaith != true || council == null || !council.IsCampaignThread) return;
            // Expiry can invalidate this snapshot even if nobody has opened the council screen.
            var incidents = Campaign.Current?.GetCampaignBehavior<CouncilIncidentBehavior>();
            incidents?.EnsureAspectIndex((float)CampaignTime.Now.ToDays);
            if (!_dirty) return;
            _dirty = false;
            CachedOfficers.Clear();
            Pulls.Clear();
            var concord = new Dictionary<Kingdom, float>();
            foreach (Kingdom realm in Kingdom.All)
            {
                var record = council.ExistingSixthSeat(realm);
                if (record?.AssignmentId != Spread && record?.AssignmentId != Concord) continue;
                if (realm.RulingClan?.Leader == null || !council.IsOfficeUnlocked(realm, Seat)) continue;
                Clan holder = council.GetOfficeHolder(realm, Seat);
                if (holder?.Kingdom != realm || holder == realm.RulingClan || holder.Leader == null) continue;
                // Watch both loss and recovery of eligibility until the council actually vacates the seat.
                CachedOfficers.Add(holder.Leader.StringId);
                if (Qualified(realm, holder) != true || !council.IsAssignmentActive(realm, Seat, record.AssignmentId)) continue;
                float skill = council.GetOfficeCompetence(realm, Seat);
                if (record.AssignmentId == Concord)
                {
                    float multiplier = incidents?.GetAssignmentAspectMultiplier(realm, Seat, Concord,
                        CouncilIncidentAspects.ChaplainConcord) ?? 1f;
                    concord[realm] = ConcordRate(skill, multiplier * record.Benefit);
                    continue;
                }
                float spread = incidents?.GetAssignmentAspectMultiplier(realm, Seat, Spread,
                    CouncilIncidentAspects.ChaplainSpread) ?? 1f;
                string[] pull = { PoliticalContextBehavior.Faith(realm.RulingClan.Leader),
                    PullWeight(skill, spread * record.Benefit).ToString("0.##", CultureInfo.InvariantCulture) };
                foreach (var town in realm.Fiefs)
                {
                    if (town?.Settlement == null) continue;
                    Pulls[town.Settlement.StringId] = pull;
                    foreach (var village in town.Settlement.BoundVillages)
                        if (village?.Settlement != null) Pulls[village.Settlement.StringId] = pull;
                }
            }
            bool changed = concord.Count != _concord.Count;
            foreach (var entry in concord)
                if (!_concord.TryGetValue(entry.Key, out float old) || old != entry.Value) changed = true;
            _concord = concord;
            if (changed) Campaign.Current?.GetCampaignBehavior<DynamicRelationBehavior>()?.InvalidateBaselineCache();
        }

        // Faiths accepts whole points. Divide the promised total between days 14 and 28.
        internal static int DevotionAward(float benefit, int days)
        {
            int total = (int)Math.Round(2 * benefit, MidpointRounding.AwayFromZero);
            return days == 14 ? total / 2 : days == 28 ? total - total / 2 : 0;
        }

        internal static void Strengthen(Kingdom realm, PrivyCouncilBehavior council)
        {
            if (!Enabled || _api?.HasFaith != true) return;
            var record = council.ExistingSixthSeat(realm);
            if (record?.AssignmentId != Devotion) return;
            float day = (float)CampaignTime.Now.ToDays;
            bool legacy = record.Stage == CommissionStage.Legacy || record.Stage == CommissionStage.Standing;
            int elapsed = 30 - (int)Math.Round(record.Remaining(day));
            if (legacy ? (int)day % 14 != 0 : elapsed != 14 && elapsed != 28) return;
            if (!council.IsAssignmentActive(realm, Seat, Devotion)
                || council.GetOfficeHolder(realm, Seat)?.Kingdom != realm
                || Qualified(realm, council.GetOfficeHolder(realm, Seat)) != true) return;
            float gain = Campaign.Current?.GetCampaignBehavior<CouncilIncidentBehavior>()
                ?.GetAssignmentAspectMultiplier(realm, Seat, Devotion, CouncilIncidentAspects.ChaplainDevotion) ?? 1f;
            int points = legacy ? record.AccrueDevotion(gain) : DevotionAward(record.Benefit, elapsed);
            if (points == 0) return;
            string faith = PoliticalContextBehavior.Faith(realm.RulingClan?.Leader);
            foreach (Clan clan in realm.Clans)
            {
                if (!NobleClanEligibilityHelper.IsLiveNobleClan(clan)) continue;
                foreach (Hero hero in clan.Heroes)
                    if (hero.IsAlive && !hero.IsChild && hero.IsLord && PoliticalContextBehavior.Faith(hero) == faith)
                        _api.StrengthenDevotion(hero.StringId, points);
            }
        }
    }
}
