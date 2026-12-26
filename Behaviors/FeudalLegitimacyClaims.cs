using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;

namespace BellumCivile.Behaviors
{
    public partial class FeudalTitleBehavior
    {
        internal void RefreshLegitimacyClaims() => RequestClaimIndexRebuild();

        private static bool IsBloodright(string source) => source == "partition_bloodright"
            || source == "partition_inherited_claim" || source == "inherited_blood_claim"
            || source == "marriage_birthright" || source == "royal_heiress_player_marriage";

        internal static bool IsHereditaryClaim(FeudalClaimRecord claim) => claim != null
            && (claim.GenerationDepth > 0 || IsBloodright(claim.Source));

        // A lost holding or a fabricated claim belongs to the house. A bloodright
        // travels with its carrier, but service alone never entitles the employer.
        // Save loading may restore the claim before the carrier. Don't let duplicate
        // repair merge it into a house claim while the hero is unresolved.
        private static bool OutsideFamily(Hero carrier, string clanId) =>
            carrier?.Clan?.StringId != clanId || HouseholdMembership.IsRetainer(carrier);

        internal static bool IsPersonalOnly(FeudalClaimRecord claim) =>
            IsBloodright(claim.Source) && !string.IsNullOrEmpty(claim.CarrierHeroId)
            && OutsideFamily(claim.Carrier, claim.ClaimantClanId);

        internal IReadOnlyCollection<FeudalClaimRecord> GetPersonalClaims(Hero hero)
        {
            if (string.IsNullOrEmpty(hero?.Clan?.StringId) || !_claimsByClan.TryGetValue(hero.Clan.StringId, out var ids))
                return System.Array.Empty<FeudalClaimRecord>();
            return ids.Select(id => _claimsById.TryGetValue(id, out var claim) ? claim : null)
                .Where(c => c != null && c.CarrierHeroId == hero.StringId && IsLiveClaim(c) && IsPersonalOnly(c)).ToList();
        }

        internal IEnumerable<FeudalClaimRecord> GetMarriageClaimProspects()
        {
            EnsureCollectionsInitialized();
            return _claims.Where(IsLiveClaim);
        }

        private void OnBloodrightCarrierMoved(Hero hero, Clan previous)
        {
            Clan current = hero?.Clan;
            if (current == null || string.IsNullOrEmpty(previous?.StringId) || current == previous
                || !_claimsByClan.TryGetValue(previous.StringId, out var ids)) return;
            bool changed = false;
            foreach (string id in ids)
                if (_claimsById.TryGetValue(id, out var claim) && IsBloodright(claim.Source)
                    && claim.MoveWithCarrier(hero.StringId, previous.StringId, current.StringId))
                    changed = true;
            if (changed) RequestClaimIndexRebuild();
        }
    }
}
