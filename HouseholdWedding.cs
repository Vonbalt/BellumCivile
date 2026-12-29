using System;
using BellumCivile.Behaviors;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;

namespace BellumCivile
{
    // Only the exact pair may bypass the family/retainer distinction. Native suitability,
    // kinship, quest vetoes and the actual wedding still run through the campaign model.
    internal sealed class HouseholdWedding : IDisposable
    {
        [ThreadStatic] private static HouseholdWedding _current;
        private readonly HouseholdWedding _previous;
        private readonly Hero _player, _partner;

        internal HouseholdWedding(Hero player, Hero partner)
        {
            _player = player;
            _partner = partner;
            _previous = _current;
            _current = this;
        }

        public void Dispose() => _current = _previous;

        internal static bool Allows(Hero a, Hero b) => _current != null && a != null && b != null
            && (a == _current._player && b == _current._partner || b == _current._player && a == _current._partner)
            && _current._player == Hero.MainHero && a.Clan == Clan.PlayerClan && b.Clan == a.Clan
            && BellumCivileOptions.EnableBellumStrategicMarriageLogic;

        internal static int Cost(int tier) => tier <= 0 ? 0 : tier == 1 ? 2 : Math.Min(tier, 6) * 5 - 5;

        internal static bool Celebrate(Hero player, Hero partner)
        {
            var house = Clan.PlayerClan;
            if (player != Hero.MainHero || house == null || player?.Clan != house || partner?.Clan != house
                || player.Spouse != null || partner.Spouse != null || !HouseholdMembership.IsRetainer(partner)
                || !BellumCivileOptions.EnableBellumStrategicMarriageLogic) return false;
            var model = Campaign.Current.Models.MarriageModel;
            int cost = Cost(house.Tier);
            using (new HouseholdWedding(player, partner))
            {
                if (model.GetClanAfterMarriage(player, partner) != house || !model.IsCoupleSuitableForMarriage(player, partner)) return false;
                MarriageAction.Apply(player, partner);
            }
            if (player.Spouse != partner || partner.Spouse != player) return false;
            if (partner.CompanionOf == house)
            {
                // Same-clan weddings skip native transfers. Move the roster entry in place:
                // even RemoveCompanionAction.ByTurningToLord would strip a governorship.
                if (!partner.IsLord) partner.SetNewOccupation(Occupation.Lord);
                partner.CompanionOf = null;
                partner.Clan = house;
                CampaignEventDispatcher.Instance.OnCompanionRemoved(partner, RemoveCompanionAction.RemoveCompanionDetail.ByTurningToLord);
            }
            HouseholdMembership.Invalidate(house);
            DynamicRenownBehavior.Lose(house, cost, RenownLoss.Marriage);
            return true;
        }

    }
}
