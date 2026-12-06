using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;

namespace BellumCivile.Patches
{
    [HarmonyPatch(typeof(Clan), "UpdateBannerColorsAccordingToKingdom")]
    internal static class CustomClanBannerSyncPatch
    {
        internal sealed class Snapshot
        {
            public Banner House;
            public Kingdom Realm;
            public Banner RealmBanner;
            public Banner BundledPocBanner;
        }

        // Capture before native synchronization and other mods' recoloring prefixes.
        [HarmonyPrefix, HarmonyPriority(Priority.First)]
        private static void Prefix(Clan __instance, out Snapshot __state)
        {
            __state = null;
            Kingdom realm = __instance.Kingdom;
            bool rulingHouse = realm?.RulingClan == __instance;
            Banner configured = rulingHouse ? BundledPocBannerCompatibility.GetConfiguredBanner(realm) : null;
            if (configured != null)
            {
                // Bundled POC restores ordinary clans itself but skips the ruling clan's native refresh.
                Banner house = __instance.ClanOriginalBanner;
                __state = new Snapshot
                {
                    House = house == null ? null : new Banner(house),
                    Realm = realm,
                    RealmBanner = new Banner(configured),
                    BundledPocBanner = configured
                };
                return;
            }
            if (!KingdomVisualHelper.ShouldPreserveClanBanner(__instance)
                || (PocBannerCompatibility.TryGetPolicy(__instance, out _, out bool controlsColors) && controlsColors))
                return;
            __state = new Snapshot
            {
                House = new Banner(__instance.ClanOriginalBanner ?? __instance.Banner),
                Realm = rulingHouse ? realm : null,
                RealmBanner = rulingHouse && realm.Banner != null ? new Banner(realm.Banner) : null
            };
        }

        [HarmonyPostfix, HarmonyPriority(Priority.Last)]
        private static void Postfix(Clan __instance, Snapshot __state)
        {
            if (__state == null) return;
            if (__state.House != null) __instance.Banner = __state.House;
            // A ruling clan's Banner getter proxies the kingdom banner; these are separate artworks.
            if (__state.RealmBanner != null && __instance.Kingdom == __state.Realm && __state.Realm.RulingClan == __instance)
            {
                if (__state.BundledPocBanner != null)
                    BundledPocBannerCompatibility.RestoreConfiguredBanner(__state.Realm, __state.BundledPocBanner, __state.RealmBanner);
                else
                    __state.Realm.Banner = __state.RealmBanner;
            }
        }
    }
}
