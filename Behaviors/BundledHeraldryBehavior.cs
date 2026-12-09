using System;
using System.Collections.Generic;
using BellumCivile.Patches;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;

namespace BellumCivile.Behaviors
{
    internal sealed class BundledHeraldryBehavior : CampaignBehaviorBase
    {
        private Dictionary<string, string> _houseArtwork = new Dictionary<string, string>();
        private Dictionary<string, string> _realmArtwork = new Dictionary<string, string>();

        internal static BundledHeraldryBehavior Current => BundledPocBannerCompatibility.IsActive
            ? Campaign.Current?.CampaignBehaviorManager?.GetBehavior<BundledHeraldryBehavior>() : null;

        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, _ => RepairLegacyRealmBanners());
            CampaignEvents.KingdomDestroyedEvent.AddNonSerializedListener(this, realm => _realmArtwork.Remove(realm.StringId));
            CampaignEvents.OnClanDestroyedEvent.AddNonSerializedListener(this, clan => _houseArtwork.Remove(clan.StringId));
        }

        public override void SyncData(IDataStore store)
        {
            store.SyncData("BC_BundledHeraldryHouses", ref _houseArtwork);
            store.SyncData("BC_BundledHeraldryRealms", ref _realmArtwork);
            _houseArtwork = _houseArtwork ?? new Dictionary<string, string>();
            _realmArtwork = _realmArtwork ?? new Dictionary<string, string>();
        }

        internal void RememberHouse(Clan clan, Banner banner) => Remember(_houseArtwork, clan?.StringId, banner);
        internal void RememberRealm(Kingdom realm, Banner banner) => Remember(_realmArtwork, realm?.StringId, banner);
        internal bool TracksHouse(Clan clan) => TryGetHouseReceipt(clan, out _);

        private static void Remember(Dictionary<string, string> receipts, string id, Banner banner)
        {
            if (!string.IsNullOrEmpty(id) && banner?.BannerDataList.Count > 0)
                receipts[id] = banner.Serialize();
        }

        internal bool ProtectsRealm(Kingdom realm) => realm?.Banner != null && !string.IsNullOrEmpty(realm.StringId)
            && _realmArtwork.TryGetValue(realm.StringId, out string code) && Matches(realm.Banner, code);

        private static bool Matches(Banner banner, string code) => banner?.Serialize() == code;

        internal Banner GetHouseArtwork(Clan clan)
        {
            if (!TryGetHouseReceipt(clan, out string code) || !Matches(clan.ClanOriginalBanner, code))
                return null;
            if (BundledPocBannerCompatibility.TryReadClanPolicy(clan, clan.Kingdom, out _, out bool recolor) && recolor)
                return null;
            return clan.ClanOriginalBanner;
        }

        internal Banner CaptureHouseArtworkForFounding(Clan clan)
        {
            Banner authored = GetHouseArtwork(clan);
            if (authored != null || clan == null || clan != Clan.PlayerClan) return authored;

            // The player's edited arms can be protected by policy without a POC-configured banner code.
            Banner personal = clan.ClanOriginalBanner;
            if (personal?.BannerDataList.Count > 0
                && BundledPocBannerCompatibility.TryReadClanPolicy(clan, clan.Kingdom, out string configured, out bool recolor)
                && !recolor && string.IsNullOrWhiteSpace(configured))
            {
                RememberHouse(clan, personal);
                return personal;
            }
            return null;
        }

        internal bool TryGetHouseRefresh(Clan clan, out Banner artwork)
        {
            artwork = null;
            if (!TryGetHouseReceipt(clan, out string code)) return false;
            BundledPocBannerCompatibility.RefreshClanPolicyScope(clan);
            if (BundledPocBannerCompatibility.TryReadClanPolicy(clan, clan.Kingdom, out string configured, out bool recolor))
            {
                if (recolor) return true;
                if (!string.IsNullOrWhiteSpace(configured))
                {
                    artwork = Matches(clan.ClanOriginalBanner, configured)
                        ? new Banner(clan.ClanOriginalBanner) : new Banner(configured);
                    if (artwork.BannerDataList.Count == 0) artwork = null;
                    return true;
                }
            }
            if (Matches(clan.ClanOriginalBanner, code))
                artwork = new Banner(clan.ClanOriginalBanner);
            return true;
        }

        private bool TryGetHouseReceipt(Clan clan, out string code)
        {
            code = null;
            return !string.IsNullOrEmpty(clan?.StringId) && _houseArtwork.TryGetValue(clan.StringId, out code);
        }

        private void RepairLegacyRealmBanners()
        {
            if (!BundledPocBannerCompatibility.IsActive) return;
            foreach (Kingdom realm in Kingdom.All)
            {
                if (realm?.IsEliminated != false || realm.RulingClan == null || _realmArtwork.ContainsKey(realm.StringId)
                    || !BellumKingdomVisibilityHelper.IsBellumGeneratedKingdom(realm)
                    || realm.StringId.Contains("_restored") || BundledPocBannerCompatibility.HasConfiguredRealmAppearance(realm)
                    || !HasUniformIcons(realm.Banner)) continue;

                Clan founder = realm.RulingClan;
                if (!BundledPocBannerCompatibility.TryReadClanPolicy(founder, realm, out string local, out bool recolor)
                    || recolor || !string.IsNullOrWhiteSpace(local)) continue;

                // The old save did not record a source. Accept only one configured design with matching geometry.
                Banner original = FindUniqueLegacyArtwork(realm, founder);
                if (original == null) continue;

                realm.Banner = original;
                RememberRealm(realm, original);
                if (IsFlattenedCopy(founder.ClanOriginalBanner, original))
                    founder.Banner = new Banner(original);
                if (founder.ClanOriginalBanner?.BannerCode == original.BannerCode)
                    RememberHouse(founder, founder.ClanOriginalBanner);
                KingdomVisualHelper.MarkKingdomVisualsDirty(realm);
                BellumCivileLogger.Log($"Restored configured banner to Bellum realm {realm.StringId} from the artwork of {founder.StringId}.");
            }
        }

        private Banner FindUniqueLegacyArtwork(Kingdom realm, Clan founder)
        {
            Banner match = null;
            var examined = new HashSet<string>(StringComparer.Ordinal);
            foreach (Kingdom source in Kingdom.All)
            {
                if (source == null || source == realm || BellumKingdomVisibilityHelper.IsBellumGeneratedKingdom(source)
                    || !BundledPocBannerCompatibility.TryReadClanPolicy(founder, source, out string code, out bool recolor)
                    || recolor || string.IsNullOrWhiteSpace(code) || !examined.Add(code)) continue;

                var candidate = new Banner(code);
                if (!IsFlattenedCopy(realm.Banner, candidate)) continue;
                if (match != null) return null;
                match = candidate;
            }
            return match;
        }

        private static bool HasUniformIcons(Banner banner)
        {
            var layers = banner?.BannerDataList;
            if (layers == null || layers.Count < 3) return false;
            for (int i = 2; i < layers.Count; i++)
                if (layers[i].ColorId != layers[1].ColorId || layers[i].ColorId2 != layers[1].ColorId2)
                    return false;
            return true;
        }

        internal static bool IsFlattenedCopy(Banner live, Banner configured)
        {
            if (!HasUniformIcons(live) || configured?.BannerDataList.Count != live.BannerDataList.Count
                || HasUniformIcons(configured)) return false;

            for (int i = 0; i < live.BannerDataList.Count; i++)
            {
                BannerData actual = live.BannerDataList[i], expected = configured.BannerDataList[i];
                if ((i != 0 && actual.MeshId != expected.MeshId) || actual.Size != expected.Size
                    || actual.Position != expected.Position || actual.Mirror != expected.Mirror
                    || Math.Abs(actual.RotationValue - expected.RotationValue) > 0.0001f)
                    return false;
            }
            return true;
        }
    }
}
