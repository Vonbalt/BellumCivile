using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    // A settlement is a personal rent. The village is never given away as a fief.
    internal static class MarriageEstate
    {
        internal static int Bonus(int income, int threshold)
        {
            int points = income <= 0 ? 0 : income < 100 ? 3 : income < 200 ? 5 : income < 300 ? 8 : 10;
            return (int)Math.Round(points * Math.Min(95, Math.Max(0, threshold)) / 95d, MidpointRounding.AwayFromZero);
        }

        internal static Hero PromisedTo(Settlement village) =>
            BetrothalBehavior.Instance?.PromiseFor(village)?.Departing
            ?? PlayerMarriageAgreementBehavior.Instance?.PromiseFor(village)?.Departing;

        internal static bool Reserved(Settlement village) => PromisedTo(village) != null;

        internal static TextObject Promised(Settlement village) =>
            new TextObject("{=BC_Estate_Promised}The revenues of {VILLAGE} have been promised to {HERO} upon marriage.")
                .SetTextVariable("VILLAGE", village.Name).SetTextVariable("HERO", PromisedTo(village)?.Name ?? TextObject.GetEmpty());

        internal static TextObject Protected(PersonalLordshipRecord grant) =>
            new TextObject("{=BC_Estate_Protected}By marriage settlement, {HERO} holds the revenues of {VILLAGE} for life. You cannot revoke this grant.")
                .SetTextVariable("HERO", grant.Holder.Name).SetTextVariable("VILLAGE", grant.Village.Name);

        internal static TextObject Terms(Settlement village, Hero holder, int rent) =>
            new TextObject("{=BC_Estate_Terms}Upon marriage, {HERO} will hold the revenues of {VILLAGE} for life, estimated at {RENT} denars a day. This grant cannot be revoked or inherited.")
                .SetTextVariable("HERO", holder.Name).SetTextVariable("VILLAGE", village.Name).SetTextVariable("RENT", rent);

        internal static bool Pledged(Settlement fief) =>
            fief?.BoundVillages?.Any(v => Reserved(v.Settlement)) == true;

        internal static bool Burdened(Settlement fief) =>
            fief?.BoundVillages?.Any(v => Reserved(v.Settlement)
                || LordshipBehavior.Instance?.GetGrant(v.Settlement)?.IsMarriageSettlement == true) == true;

        internal static bool BlocksTrade(Settlement fief, Clan recipient)
        {
            if (fief?.OwnerClan == null || recipient == null || LordshipBehavior.Instance?.Ready != true) return false;
            return LordshipBehavior.ShareLordshipRealm(fief.OwnerClan, recipient) ? Pledged(fief) : Burdened(fief);
        }

        internal static bool CanEndow(Clan donor, Hero holder, Hero partner, bool separate)
        {
            var service = LordshipBehavior.Instance;
            if (service?.Ready != true || donor == null || donor.IsEliminated || donor != partner?.Clan
                || !MarriageParticipantPolicy.IsDynasticPair(holder, partner)
                || separate && !LordshipBehavior.ShareLordshipRealm(donor, holder.Clan)) return false;
            // An ordinary household grant expires as the departing spouse changes clan.
            var old = service.GetGrant(holder);
            return old == null || !old.IsMarriageSettlement && (!separate || old.GrantingClan == donor);
        }

        internal static bool Available(Settlement village, Clan donor, Hero holder)
        {
            if (village?.Village?.Bound?.OwnerClan != donor || village.Village.Bound.Town?.IsOwnerUnassigned == true
                || FeudalTitleBehavior.Instance?.IsHeldForAllocation(village.Village.Bound, donor) == true) return false;
            var grant = LordshipBehavior.Instance.GetGrant(village);
            var previous = LordshipBehavior.Instance.GetGrant(holder);
            if (previous?.GrantingClan == donor && previous != grant) return false;
            var promised = PromisedTo(village);
            return (grant == null || grant.Holder == holder && !grant.IsMarriageSettlement)
                && (promised == null || promised == holder);
        }

        internal static bool Valid(Settlement village, Clan donor, Hero holder, Hero partner, bool separate) =>
            village == null || CanEndow(donor, holder, partner, separate) && Available(village, donor, holder);

        internal static int Income(Clan donor, Settlement village) =>
            LordshipBehavior.EffectiveVillageIncome(donor, village, Campaign.Current.Models.ClanFinanceModel, LordshipHapIncome.Preview(donor));

        internal static IEnumerable<(Settlement Village, int Income)> Options(Clan donor, Hero holder, Hero partner, bool separate)
        {
            if (!CanEndow(donor, holder, partner, separate)) yield break;
            foreach (var item in Estates(donor))
                if (Available(item.Village, donor, holder)) yield return item;
        }

        internal static IEnumerable<(Settlement Village, int Income)> Estates(Clan donor)
        {
            var service = LordshipBehavior.Instance;
            LordshipHapIncome.Collection hap = null;
            bool priced = false;
            foreach (var village in service.Villages(donor))
            {
                // Only an outside vassal's own existing grant can be converted by marriage.
                var current = service.GetGrant(village);
                if (current != null && !current.IsVassalGrant || Reserved(village)) continue;
                if (!priced) { hap = LordshipHapIncome.Preview(donor); priced = true; }
                int income = LordshipBehavior.EffectiveVillageIncome(donor, village, Campaign.Current.Models.ClanFinanceModel, hap);
                if (income > 0) yield return (village, income);
            }
        }

        internal static bool Affordable(Clan donor, Hero holder, float interest, float threshold, int daily, int payment)
        {
            if (donor?.Leader == null || donor == Clan.PlayerClan || interest < threshold
                || (long)donor.Leader.Gold - payment < daily * 30L) return false;
            var head = donor.Leader;
            float willingness = interest - threshold + 4 * head.GetTraitLevel(DefaultTraits.Generosity)
                + 20 * PoliticalContextBehavior.For(head).MarriageClaimInterest;
            if (holder.Clan.Tier > donor.Tier) willingness += 3 * Math.Max(0, head.GetTraitLevel(DefaultTraits.Calculating));
            return willingness >= 3 + daily / 50f;
        }
    }

    internal static partial class BellumMarriageStrategyHelper
    {
        private sealed partial class EvaluationContext
        {
            private Dictionary<Clan, List<(Settlement Village, int Income)>> _estates;

            // Only inspect the donor's villages when a settlement could change the answer.
            internal Settlement Sweeten(Hero first, Hero second, Clan donor, bool separate,
                float donorScore, float familyScore, float threshold, int cost, out int bonus)
            {
                bonus = 0;
                if (donor == Clan.PlayerClan || donorScore < threshold || familyScore >= threshold
                    || familyScore < threshold - MarriageEstate.Bonus(300, (int)threshold) || donor?.Leader == null) return null;
                var holder = donor == first.Clan ? second : first;
                var partner = holder == first ? second : first;
                if (!MarriageEstate.CanEndow(donor, holder, partner, separate)) return null;
                if (_estates == null) _estates = new Dictionary<Clan, List<(Settlement, int)>>();
                if (!_estates.TryGetValue(donor, out var estates))
                    _estates[donor] = estates = MarriageEstate.Estates(donor).OrderBy(x => x.Income).ToList();
                foreach (var item in estates)
                {
                    int value = MarriageEstate.Bonus(item.Income, (int)threshold);
                    if (familyScore + value < threshold || !MarriageEstate.Available(item.Village, donor, holder)
                        || !MarriageEstate.Affordable(donor, holder, donorScore, threshold, item.Income, cost)) continue;
                    bonus = value;
                    return item.Village;
                }
                return null;
            }
        }
    }

    public sealed partial class LordshipBehavior
    {
        internal bool SettleMarriage(Clan donor, Settlement village, Hero holder)
        {
            if (!Ready || holder?.IsAlive != true || donor == null || village?.Village?.Bound?.OwnerClan != donor
                || holder.Clan != donor && !ShareLordshipRealm(donor, holder.Clan)) return false;
            var grant = GetGrant(village);
            if (grant != null && grant.Holder != holder || GetGrant(holder) != grant) return false;
            if (grant == null)
            {
                grant = new PersonalLordshipRecord { Village = village, Parent = village.Village.Bound,
                    GrantingClan = donor, Holder = holder, GrantedDay = Now, RewardApplied = true };
                _grants.Add(grant);
                _byHero[holder] = grant;
                _byVillage[village] = grant;
            }
            grant.IsVassalGrant = false;
            grant.BeneficiaryClan = null;
            grant.IsMarriageSettlement = true;
            grant.Grantor = donor.Leader;
            Changed();
            TitleAcquisitionBehavior.Granted(grant);
            return true;
        }
    }
}
