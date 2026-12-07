using HarmonyLib;
using BellumCivile.Behaviors;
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
            public Banner OriginalHouse;
            public Banner OriginalRealm;
            public bool BundledHouse;
        }

        // Capture before native synchronization and other mods' recoloring prefixes.
        [HarmonyPrefix, HarmonyPriority(Priority.First)]
        private static void Prefix(Clan __instance, out Snapshot __state)
        {
            __state = null;
            Kingdom realm = __instance.Kingdom;
            bool rulingHouse = realm?.RulingClan == __instance;
            Banner configured = rulingHouse ? BundledPocBannerCompatibility.GetConfiguredBanner(realm) : null;
            var heraldry = BundledHeraldryBehavior.Current;
            Banner houseArtwork = null;
            bool bundledHouse = heraldry?.TryGetHouseRefresh(__instance, out houseArtwork) == true;
            Banner protectedRealm = rulingHouse && heraldry?.ProtectsRealm(realm) == true ? realm.Banner : configured;
            if (protectedRealm != null || bundledHouse)
            {
                Banner originalHouse = __instance.ClanOriginalBanner;
                if (!bundledHouse && originalHouse != null && (configured != null || ShouldUseLegacyPolicy(__instance)))
                    houseArtwork = new Banner(originalHouse);
                __state = new Snapshot
                {
                    House = houseArtwork,
                    Realm = protectedRealm == null ? null : realm,
                    RealmBanner = protectedRealm == null ? null : new Banner(protectedRealm),
                    BundledPocBanner = configured,
                    OriginalHouse = originalHouse,
                    OriginalRealm = protectedRealm,
                    BundledHouse = bundledHouse
                };
                return;
            }
            if (!ShouldUseLegacyPolicy(__instance)) return;
            __state = new Snapshot
            {
                House = new Banner(__instance.ClanOriginalBanner ?? __instance.Banner),
                Realm = rulingHouse ? realm : null,
                RealmBanner = rulingHouse && realm.Banner != null ? new Banner(realm.Banner) : null
            };
        }

        private static bool ShouldUseLegacyPolicy(Clan clan)
            => KingdomVisualHelper.ShouldPreserveClanBanner(clan)
                && !(PocBannerCompatibility.TryGetPolicy(clan, out _, out bool controlsColors) && controlsColors);

        [HarmonyPostfix, HarmonyPriority(Priority.Last)]
        private static void Postfix(Clan __instance, Snapshot __state)
        {
            if (__state == null) return;
            if (__state.House != null)
            {
                if (!__state.BundledHouse || ReferenceEquals(__instance.ClanOriginalBanner, __state.OriginalHouse))
                    __instance.Banner = __state.House;
                if (__state.BundledHouse && __instance.ClanOriginalBanner?.BannerCode == __state.House.BannerCode)
                    BundledHeraldryBehavior.Current?.RememberHouse(__instance, __instance.ClanOriginalBanner);
            }
            // A ruling clan's Banner getter proxies the kingdom banner; these are separate artworks.
            if (__state.RealmBanner != null && __instance.Kingdom == __state.Realm && __state.Realm.RulingClan == __instance)
            {
                if (__state.BundledPocBanner != null)
                    BundledPocBannerCompatibility.RestoreConfiguredBanner(__state.Realm, __state.BundledPocBanner, __state.RealmBanner);
                else if (__state.OriginalRealm == null || ReferenceEquals(__state.Realm.Banner, __state.OriginalRealm))
                    __state.Realm.Banner = __state.RealmBanner;
            }
        }
    }
}
