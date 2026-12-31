using TaleWorlds.CampaignSystem;

namespace BellumCivile.Behaviors
{
    internal enum MarriageStanding
    {
        Sworn, Landed, Unknown, Experienced, Hired, Renowned, Local, Former, Established
    }

    internal static class MarriageStandingRules
    {
        internal static bool Unsworn(Clan clan, Kingdom realm) => realm == null || clan.IsUnderMercenaryService;

        internal static MarriageStanding Assess(Clan clan, Kingdom realm, Kingdom observer)
        {
            if (!Unsworn(clan, realm)) return MarriageStanding.Sworn;
            var record = MercenaryRelationMemoryBehavior.Instance;
            var service = record == null ? default : record.Reputation(clan, observer, CampaignTime.Now.ToDays);
            return Classify(realm != null, realm != null && realm == observer, clan.Fiefs?.Count > 0,
                service.Experienced, service.Renowned, service.Established);
        }

        // Only the most favorable standing applies. Changing employers does not erase past service.
        internal static MarriageStanding Classify(bool hired, bool local, bool landed, bool experienced,
            bool renowned, bool established)
        {
            if (local) return established ? MarriageStanding.Established : MarriageStanding.Local;
            if (established) return MarriageStanding.Former;
            if (landed) return MarriageStanding.Landed;
            if (renowned) return MarriageStanding.Renowned;
            if (hired) return MarriageStanding.Hired;
            return experienced ? MarriageStanding.Experienced : MarriageStanding.Unknown;
        }

        internal static int Reluctance(this MarriageStanding standing)
        {
            switch (standing)
            {
                case MarriageStanding.Unknown: return 35;
                case MarriageStanding.Experienced: return 25;
                case MarriageStanding.Hired: return 20;
                case MarriageStanding.Renowned: return 15;
                case MarriageStanding.Landed:
                case MarriageStanding.Former:
                case MarriageStanding.Local: return 10;
                case MarriageStanding.Established: return 5;
                default: return 0;
            }
        }

        // For a household match, judge the security of the receiving home, not its employer's alliances.
        internal static int Provision(this MarriageStanding standing, bool domestic)
        {
            switch (standing)
            {
                case MarriageStanding.Unknown: return 0;
                case MarriageStanding.Experienced:
                case MarriageStanding.Hired: return 5;
                case MarriageStanding.Renowned:
                case MarriageStanding.Landed: return 10;
                case MarriageStanding.Sworn: return domestic ? 15 : 5;
                default: return 15;
            }
        }
    }
}
