using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.Localization;

namespace BellumCivile
{
    // Keep perks, permissions, influence and limits on the preceding model. Only
    // replace the renown scale, and only when the campaign uses tiers 0 through 6.
    internal sealed class BellumClanTierModel : ClanTierModel
    {
        public override int MinClanTier => BaseModel.MinClanTier;
        public override int MaxClanTier => BaseModel.MaxClanTier;
        public override int MercenaryEligibleTier => BaseModel.MercenaryEligibleTier;
        public override int VassalEligibleTier => BaseModel.VassalEligibleTier;
        public override int BannerEligibleTier => BaseModel.BannerEligibleTier;
        public override int RebelClanStartingTier => BaseModel.RebelClanStartingTier;
        public override int CompanionToLordClanStartingTier => BaseModel.CompanionToLordClanStartingTier;
        public override int CalculateInitialInfluence(Clan clan) => BaseModel.CalculateInitialInfluence(clan);
        public override (ExplainedNumber, bool) HasUpcomingTier(Clan clan, out TextObject extraExplanation, bool includeDescriptions = false)
            => BaseModel.HasUpcomingTier(clan, out extraExplanation, includeDescriptions);
        public override int GetPartyLimitForTier(Clan clan, int clanTierToCheck) => BaseModel.GetPartyLimitForTier(clan, clanTierToCheck);
        public override int GetCompanionLimit(Clan clan) => BaseModel.GetCompanionLimit(clan);

        internal static bool Valid(BellumCivileSettings s) => s != null && s.RenownTier1 > 0
            && s.RenownTier1 < s.RenownTier2 && s.RenownTier2 < s.RenownTier3
            && s.RenownTier3 < s.RenownTier4 && s.RenownTier4 < s.RenownTier5
            && s.RenownTier5 < s.RenownTier6 && s.RenownTier6 <= 50000;

        private BellumCivileSettings Requirements
        {
            get
            {
                var s = BellumCivileOptions.TierSettings;
                return Valid(s) && MinClanTier == 0 && MaxClanTier == 6 ? s : null;
            }
        }

        internal bool Custom => Requirements != null;

        private static int Minimum(BellumCivileSettings s, int tier)
        {
            switch (tier)
            {
                case 1: return s.RenownTier1;
                case 2: return s.RenownTier2;
                case 3: return s.RenownTier3;
                case 4: return s.RenownTier4;
                case 5: return s.RenownTier5;
                case 6: return s.RenownTier6;
                default: return 0;
            }
        }

        public override int GetRequiredRenownForTier(int tier)
        {
            var s = Requirements;
            return s != null && tier >= 0 && tier <= 6 ? Minimum(s, tier) : BaseModel.GetRequiredRenownForTier(tier);
        }

        public override int CalculateTier(Clan clan)
        {
            var s = Requirements;
            if (s == null) return BaseModel.CalculateTier(clan);
            for (int tier = 6; tier > 0; tier--)
                if (clan.Renown >= Minimum(s, tier)) return tier;
            return 0;
        }

        public override int CalculateInitialRenown(Clan clan)
        {
            int original = BaseModel.CalculateInitialRenown(clan);
            var s = Requirements;
            if (s == null) return original;
            // Preserve the starting roll's position within its tier, not its raw
            // value. At the highest tier keep the original surplus.
            int tier = clan.Tier;
            int floor = Minimum(s, tier);
            int oldFloor = BaseModel.GetRequiredRenownForTier(tier);
            int surplus = Math.Max(0, original - oldFloor);
            if (tier == 6) return floor + surplus;
            int span = Minimum(s, tier + 1) - floor;
            int oldSpan = Math.Max(1, BaseModel.GetRequiredRenownForTier(tier + 1) - oldFloor);
            return floor + (int)Math.Min(span - 1, (long)surplus * span / oldSpan);
        }
    }
}
