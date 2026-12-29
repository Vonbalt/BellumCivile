using System;
using System.Linq;
using BellumCivile.Behaviors;
using TaleWorlds.CampaignSystem;

namespace BellumCivile
{
    internal enum CrownReception { Uncertain, Welcomed, Cautious, Divided, Hostile, War }
    internal enum RoyalDissent { None, Wavering, Disloyal, Shock }

    internal struct SuccessionReception
    {
        internal CrownReception Reception;
        internal RoyalDissent Family;
        private float _weight, _uneasy, _hostile;

        internal void AddHouse(float weight, float intent, float threshold)
        {
            _weight += weight;
            if (intent >= threshold * 0.75f) _uneasy += weight;
            if (intent >= threshold) _hostile += weight;
        }

        internal CrownReception Classify(bool war, bool ultimatum, bool opposition, bool disgruntled)
        {
            if (war) return CrownReception.War;
            if (ultimatum || _weight > 0 && _hostile >= _weight * 0.5f) return CrownReception.Hostile;
            if (opposition || _weight > 0 && (_hostile >= _weight * 0.25f || _uneasy >= _weight * 0.5f))
                return CrownReception.Divided;
            if (disgruntled || _uneasy > 0) return CrownReception.Cautious;
            return _weight > 0 ? CrownReception.Welcomed : CrownReception.Uncertain;
        }

        internal void ConsiderHeir(HereditaryLoyaltyAssessment loyalty)
        {
            if (loyalty == null || Family == RoyalDissent.Shock) return;
            if (loyalty.IsDisloyal)
                Family = loyalty.Shock < 0 && loyalty.Raw - loyalty.Shock >= 25 ? RoyalDissent.Shock : RoyalDissent.Disloyal;
            else if (Family == RoyalDissent.None && loyalty.Total < 50) Family = RoyalDissent.Wavering;
        }

        internal static SuccessionReception Read(Kingdom realm)
        {
            var result = new SuccessionReception();
            bool war = false, ultimatum = false, opposition = false, disgruntled = false;
            var manager = Campaign.Current.GetCampaignBehavior<FactionManagerBehavior>();
            if (manager != null)
            {
                foreach (var faction in manager.GetFactionsInKingdom(realm))
                {
                    if (faction.IsIdeology)
                    {
                        // A new reign normally resets mood. Election reactions can already be present.
                        disgruntled |= faction.Mood <= -25;
                        continue;
                    }
                    if (faction.HasTrackedRebelKingdom)
                    {
                        var rebels = faction.GetTrackedRebelKingdomIncludingEliminated();
                        war |= rebels?.IsEliminated == false && rebels.IsAtWarWith(realm);
                        continue;
                    }
                    ultimatum |= faction.IsUltimatumPending;
                    opposition |= faction.Members.Count >= 2;
                }
            }

            // Sample leading houses once, after the accession. Never infer the player's intentions.
            if (!war && !ultimatum)
            {
                var houses = realm.Clans.Where(c => c != Clan.PlayerClan && CourtMembershipEligibility.CanBelong(c, realm)
                    && c.Leader?.IsAlive == true && !c.IsBanditFaction)
                    .Select(c => new { Clan = c, Weight = 1 + c.Tier + 2 * Math.Min(5, c.Fiefs.Count) })
                    .OrderByDescending(c => c.Weight).Take(12);
                float threshold = BellumCivileOptions.RebelliousIntentThreshold;
                foreach (var house in houses)
                {
                    var intent = RebellionIntentCalculator.Assess(house.Clan);
                    if (intent.IsValid) result.AddHouse(house.Weight, intent.Total, threshold);
                }
            }
            result.Reception = result.Classify(war, ultimatum, opposition, disgruntled);
            var loyalty = HereditaryLoyaltyBehavior.Instance;
            if (loyalty == null) return result;
            int majority = SuccessionLawHelper.GetAgeOfMajority();
            foreach (var heir in loyalty.GetLine(realm).Where(h => h != Hero.MainHero && h.IsAlive && h.Age >= majority).Take(5))
            {
                result.ConsiderHeir(loyalty.Get(realm, heir));
                if (result.Family == RoyalDissent.Shock) break;
            }
            return result;
        }
    }
}
