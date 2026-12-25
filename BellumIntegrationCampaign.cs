using System;
using System.Collections.Generic;
using System.Linq;
using BellumCivile.Behaviors;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;

namespace BellumCivile
{
    public static partial class BellumIntegration
    {
        /// <summary>Effective faction mood, not personal loyalty. Null for an unaffiliated house.</summary>
        public static float? GetCourtMood(Clan clan)
        {
            BellumIntegrationBehavior.RequireCampaignThread();
            return IsArmyRealmClan(clan)
                ? Campaign.Current.GetCampaignBehavior<FactionManagerBehavior>()?.GetIdeologicalFaction(clan)?.Mood
                : null;
        }

        /// <summary>Raw war will. Reading a new house does not assign it a saved value.</summary>
        public static float GetWarWill(Clan clan)
        {
            BellumIntegrationBehavior.RequireCampaignThread();
            if (clan == null || clan.IsEliminated || string.IsNullOrEmpty(clan.StringId)) return 0f;
            return Campaign.Current.GetCampaignBehavior<WarPeaceRevampBehavior>()?.PeekWarWill(clan)
                ?? BellumCivileOptions.WarWillInitial;
        }

        public static Hero GetRealmHeir(Kingdom realm)
        {
            BellumIntegrationBehavior.RequireCampaignThread();
            return Campaign.Current.GetCampaignBehavior<DynasticHeirBehavior>()?.PeekReigningHeir(realm);
        }

        /// <summary>Current overlord of a client kingdom, or null. Does not resolve rebels or feuding vassals.</summary>
        public static Kingdom GetSuzerain(Kingdom client)
        {
            BellumIntegrationBehavior.RequireCampaignThread();
            if (client == null || client.IsEliminated || string.IsNullOrWhiteSpace(client.StringId)) return null;
            var suzerain = Campaign.Current.GetCampaignBehavior<ClientKingdomBehavior>()?.GetSuzerain(client);
            return suzerain?.IsEliminated == false && suzerain.StringId != client.StringId ? suzerain : null;
        }

        /// <summary>Liege of a private war side or the Crown opposed by a rebellion. Never a client overlord.</summary>
        public static Kingdom GetParentRealm(Kingdom side)
        {
            BellumIntegrationBehavior.RequireCampaignThread();
            if (side == null || side.IsEliminated) return null;
            var parent = FeudingVassals.Current.Parent(side)
                ?? Campaign.Current.GetCampaignBehavior<FactionManagerBehavior>()?.GetFactionByRebelKingdom(side)?.ParentKingdom;
            return parent != side && parent?.IsEliminated == false ? parent : null;
        }

        private static ClaimFeudWarRecord ActiveFeud(Kingdom side)
        {
            BellumIntegrationBehavior.RequireCampaignThread();
            if (side == null || side.IsEliminated) return null;
            var feud = FeudingVassals.Current.War(side);
            return feud?.IsActive == true && feud.PendingResolutionOutcome == ClaimFeudWarOutcome.None ? feud : null;
        }

        /// <summary>Null when neither side has verified control or this is not a private war.</summary>
        public static bool? ControlsFeudTargets(Kingdom side) =>
            ClaimFeudWarBehavior.ControlsObjective(ActiveFeud(side), side, Campaign.Current.GetCampaignBehavior<FeudalTitleBehavior>());

        public static IReadOnlyList<Settlement> GetFeudTargets(Kingdom side)
        {
            var feud = ActiveFeud(side);
            return feud == null ? Array.Empty<Settlement>()
                : TitleSettlements(new[] { feud.TargetTitleId }, FeudalHierarchyMode.DeFacto);
        }

        public static IReadOnlyList<Settlement> GetClaimedSettlements(Clan clan)
        {
            BellumIntegrationBehavior.RequireCampaignThread();
            if (clan == null || clan.IsEliminated) return Array.Empty<Settlement>();
            var claims = Campaign.Current.GetCampaignBehavior<FeudalTitleBehavior>()?.GetActiveClaimsByClan(clan);
            return claims == null || claims.Count == 0 ? Array.Empty<Settlement>()
                : TitleSettlements(claims.Select(c => c.TargetTitleId).Distinct(), FeudalHierarchyMode.DeJure);
        }

        internal static IReadOnlyList<Settlement> TitleSettlements(IEnumerable<string> ids, FeudalHierarchyMode mode)
        {
            var titles = Campaign.Current.GetCampaignBehavior<FeudalTitleBehavior>();
            if (titles == null) return Array.Empty<Settlement>();
            var baronies = new HashSet<string>(StringComparer.Ordinal);
            foreach (string id in ids)
            {
                var title = titles.GetTitle(id);
                if (title?.IsActive != true) continue;
                if (title.TitleType == FeudalTitleType.Barony) baronies.Add(title.CapitalSettlementId);
                else foreach (var barony in titles.GetDescendantBaronyTitles(title, mode))
                    baronies.Add(barony.CapitalSettlementId);
            }
            return baronies.Where(id => !string.IsNullOrEmpty(id)).OrderBy(id => id, StringComparer.Ordinal)
                .Select(Settlement.Find).Where(s => s?.IsFortification == true).ToList().AsReadOnly();
        }

        private static WarScoreRecord ActiveConflict(Kingdom realm, Kingdom enemy)
        {
            BellumIntegrationBehavior.RequireCampaignThread();
            if (realm == null || enemy == null || realm == enemy || realm.IsEliminated || enemy.IsEliminated
                || string.IsNullOrEmpty(realm.StringId) || string.IsNullOrEmpty(enemy.StringId)) return null;
            return BellumIntegrationBehavior.Current.PlannerWar(realm, enemy);
        }

        /// <summary>Positive when realm is winning. Null is distinct from a tied war.</summary>
        public static float? GetWarScore(Kingdom realm, Kingdom enemy) =>
            ActiveConflict(realm, enemy)?.GetSelfRelativeScore(realm.StringId);

        public static string GetWarAimType(Kingdom realm, Kingdom enemy)
        {
            var war = ActiveConflict(realm, enemy);
            return war == null ? null : BellumIntegrationBehavior.DescribeAim(realm, enemy, war, out _, out _, out _);
        }

        public static IReadOnlyList<Settlement> GetWarAimTargets(Kingdom realm, Kingdom enemy)
        {
            var war = ActiveConflict(realm, enemy);
            if (war == null) return Array.Empty<Settlement>();
            if (war.ConflictType == WarScoreConflictType.ClaimFeud) return GetFeudTargets(realm);
            return BellumIntegrationBehavior.Current.AimTargets(realm, enemy, war);
        }

        public static bool IsPeacePending(Kingdom realm, Kingdom enemy)
        {
            var war = ActiveConflict(realm, enemy);
            return war != null && (war.ParleyPending || war.WhitePeaceOfferPending
                || war.ResolutionPending || war.TerminalResolutionQueued);
        }

        /// <summary>Villages credited to realm during this war, regardless of current village state.</summary>
        public static IReadOnlyList<Settlement> GetRaidedVillages(Kingdom realm, Kingdom enemy)
        {
            var raids = ActiveConflict(realm, enemy)?.CreditedRaids(realm.StringId);
            if (raids == null || raids.Count == 0) return Array.Empty<Settlement>();
            return raids.Select(Settlement.Find).Where(s => s?.IsVillage == true).ToList().AsReadOnly();
        }
    }
}
