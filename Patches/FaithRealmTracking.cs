using System;
using System.Reflection;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;

namespace BellumCivile.Patches
{
    // Faiths 1.0.96 compares "clan|realm" once per day. No conversion veto: a real
    // change of clan or a transfer to a newly independent kingdom still counts.
    internal static class FaithRealmTracking
    {
        private static MethodInfo _installed;
        internal static void Install(Assembly provider)
        {
            try
            {
                var target = provider.GetType("Faiths.HeroFaiths")?.GetMethod("Where",
                    BindingFlags.NonPublic | BindingFlags.Static, null, new[] { typeof(Hero) }, null);
                if (target?.ReturnType != typeof(string))
                {
                    BellumCivileLogger.Log("Faiths allegiance tracking unavailable: unrecognized HeroFaiths.Where.");
                    return;
                }
                if (_installed == target) return;
                new Harmony("com.bellumcivile.faiths").Patch(target,
                    postfix: new HarmonyMethod(typeof(FaithRealmTracking), nameof(Normalize)));
                _installed = target;
            }
            catch (Exception ex) { BellumCivileLogger.Log("Faiths allegiance integration skipped: " + ex.Message); }
        }

        private static void Normalize(Hero __0, ref string __result)
        {
            if (!PoliticalContextBehavior.HasFaith) return;
            Clan clan = __0?.Clan;
            var realm = clan?.Kingdom;
            if (realm == null || clan.IsUnderMercenaryService || !BellumKingdomVisibilityHelper.IsTemporaryBellumKingdom(realm)
                || __result != clan.StringId + "|" + realm.StringId) return;
            var parent = CourtPoliticalPositionBehavior.ResolveRealm(realm);
            if (parent != null) __result = clan.StringId + "|" + parent.StringId;
        }
    }
}
