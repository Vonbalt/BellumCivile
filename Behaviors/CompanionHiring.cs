using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    public sealed partial class CompanionLoyaltyBehavior
    {
        private WanderingHousehold _offer;
        private Hero[] _offeredAdults;
        private int[] _prices;

        private void HiringDialogues(CampaignGameStarter c)
        {
            c.AddPlayerLine("bc_cl_offer_work", "hero_main_options", "bc_cl_wages",
                "{=BC_CL_Hire}I have work for you, if you're willing.", CanOfferWork, Quote, 110);
            c.AddDialogLine("bc_cl_wages", "bc_cl_wages", "bc_cl_hire_choice", Reply, NamePrice, null);
            c.AddPlayerLine("bc_cl_agree", "bc_cl_hire_choice", "close_window",
                "{=BC_CL_Agree}Agreed. Here's the silver. Welcome to the company.", null, Hire, 110, CanHire);
            c.AddPlayerLine("bc_cl_decline", "bc_cl_hire_choice", "hero_main_options",
                "{=BC_CL_Decline}Not just now, then. Another time, perhaps.", null, ClearOffer);
        }

        // Keep the public IsPlayerRehireBlocked query local; the provider may call it in turn.
        internal bool RefusesPlayerOffer(Hero h) => Refuses(h) || _employment?.SupportsHouseholds == true
            && h?.IsWanderer == true && _employment.RefusesToServe(h, Hero.MainHero);

        private bool CanOfferWork()
        {
            var home = Wandering(Partner);
            return home != null && home.Adults.Contains(Partner) && home.Together && !home.Adults.Any(RefusesPlayerOffer);
        }

        private static int HiringPrice(Hero h) => Campaign.Current.Models.CompanionHiringPriceCalculationModel.GetCompanionHiringPrice(h);
        private void Quote()
        {
            _offer = Wandering(Partner);
            _offeredAdults = _offer.Adults.ToArray();
            _prices = _offeredAdults.Select(HiringPrice).ToArray();
        }

        private void ClearOffer()
        {
            _offer = null;
            _offeredAdults = null;
            _prices = null;
        }

        private bool NamePrice()
        {
            Hero other = _offeredAdults.FirstOrDefault(h => h != Partner);
            var terms = new TextObject(other == null
                ? "{=BC_CL_OnePrice}I'll ride with you. I'll need {PRICE} denars to settle my debts before we leave."
                : "{=BC_CL_TwoPrices}{SPOUSE} and I made a vow not to part. Take us both and we'll ride with you for {PRICE} denars between us.")
                .SetTextVariable("PRICE", _prices.Sum(n => (long)n).ToString("N0"))
                .SetTextVariable("SPOUSE", other?.Name ?? TextObject.GetEmpty());
            if (_offer.Dependents.Count == 0) return Say(terms);
            return Say(new TextObject(_offer.Dependents.Count == 1
                ? "{=BC_CL_BringChild}{TERMS} There's a child to provide for, too. {KIN} comes with us."
                : "{=BC_CL_BringChildren}{TERMS} The children come too. I won't leave them behind.")
                .SetTextVariable("TERMS", terms).SetTextVariable("KIN", _offer.Dependents[0].Name));
        }

        internal static TextObject HiringObstacle(int adults, int slots, int room, long price, int gold)
        {
            if (slots < adults) return new TextObject(adults == 1
                ? "{=BC_CL_Slot}You need room for one more companion."
                : "{=BC_CL_Slots}You need room for two companions. They will not serve apart.");
            if (room < adults) return new TextObject("{=BC_CL_PartyFull}There is too little room in your party.");
            if (gold < price) return new TextObject("{=BC_CL_Wages}You cannot afford their hire.");
            return null;
        }

        private bool CanHire(out TextObject hint)
        {
            var clan = Clan.PlayerClan;
            var party = MobileParty.MainParty;
            if (_offer == null || Wandering(Partner) != _offer || !_offer.Adults.Contains(Partner)
                || !_offer.Adults.SequenceEqual(_offeredAdults) || !_offer.Together || _offer.Adults.Any(RefusesPlayerOffer)
                || party == null || party.CurrentSettlement != _offer.Town || party.MapEvent != null
                || !_offer.Adults.Select(HiringPrice).SequenceEqual(_prices))
            {
                hint = new TextObject("{=BC_CL_Unavailable}The household cannot leave together just now.");
                return false;
            }
            hint = HiringObstacle(_offeredAdults.Length, clan.CompanionLimit - clan.Companions.Count,
                party.Party.PartySizeLimit - party.MemberRoster.TotalManCount, _prices.Sum(n => (long)n), Hero.MainHero.Gold);
            return hint == null;
        }

        private void Hire()
        {
            if (!CanHire(out _)) { ClearOffer(); return; }
            var adults = _offeredAdults;
            var prices = _prices;
            ClearOffer();
            for (int i = 0; i < adults.Length; i++)
            {
                Hero h = adults[i];
                GiveGoldAction.ApplyBetweenCharacters(Hero.MainHero, h, prices[i]);
                AddCompanionAction.Apply(Clan.PlayerClan, h);
                AddHeroToPartyAction.Apply(h, MobileParty.MainParty);
                _released.Remove(h);
            }
            RejoinEmployer(adults[0]);
        }
    }
}
