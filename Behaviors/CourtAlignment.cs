using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;

namespace BellumCivile.Behaviors
{
    // A single portrait's present loyalties. Never stored on a house or a faction.
    internal sealed class CourtAlignment
    {
        internal readonly FactionType Allegiance;
        internal readonly CourtSocialTieDetails Ties = new CourtSocialTieDetails();
        internal CourtSocialTieScore Social;
        // Disposition names follow the leader's nature, not the sign of its effect.
        internal CourtDisposition Nature, Traits;
        internal PoliticalTraits Personality;
        internal FeudalTitleRecord Title;
        internal int Standing, Culture, Faith;
        internal float Training;
        internal Dictionary<FactionType, float> Scores;
        internal HashSet<FactionType> Established;
        internal FactionType? Preferred, Alternative;
        internal CourtAppealRecord Appeal;
        internal bool Isolated;

        internal CourtAlignment(FactionType allegiance) => Allegiance = allegiance;

        internal void RecordDisposition(FactionType type, CourtDisposition traits)
        {
            if (type == Allegiance) Traits = traits;
        }
    }

    public partial class IdeologyBehavior
    {
        private static bool HasUnfinishedBusiness(Kingdom realm, FactionObject faction)
        {
            var agenda = CourtAgendaBehavior.Current?.GetAgenda(realm, faction);
            return agenda != null && (agenda.IsUnopened || agenda.IsFiled || agenda.IsOngoingObjective);
        }

        internal CourtAlignment PreviewAlignment(Clan clan, FactionObject faction)
        {
            var realm = faction?.ParentKingdom;
            var manager = Campaign.Current?.GetCampaignBehavior<FactionManagerBehavior>();
            if (manager == null || faction?.IsIdeology != true || !CourtMembershipEligibility.CanBelong(clan, realm)
                || clan.Leader?.IsAlive != true || clan.Leader.IsDisabled || !faction.Members.Contains(clan)) return null;

            var factions = manager.GetFactionsInKingdom(realm);
            if (!factions.Contains(faction)) return null;
            var result = new CourtAlignment(faction.Type);
            using (var context = new CourtPoliticalPositionContext(realm, affiliationOnly: true, preview: true))
                result.Scores = CalculateRawIdeologyScores(clan, factions, context, result);
            result.Established = new HashSet<FactionType>(factions.Where(f => f.IsIdeology).Select(f => f.Type));
            if (clan == Clan.PlayerClan || !result.Scores.ContainsKey(faction.Type)) return result;

            // Only consider incumbents: the unaligned tie-breaker rolls campaign RNG.
            // No other house is evaluated, so a new faction is always conditional.
            result.Appeal = ApplyCourtAppeal(clan, faction, factions, result.Scores);
            var preference = new CourtPreference { House = clan, Current = faction, Scores = result.Scores };
            result.Preferred = preference.Choose();
            if (result.Preferred.HasValue && !result.Established.Contains(result.Preferred.Value))
                result.Alternative = preference.Choose(result.Established);
            result.Isolated = faction.Members.Count == 1 && faction.HasSpentThreeTermsAlone
                && !manager.AwaitingPlayerReturn(faction) && !HasUnfinishedBusiness(realm, faction)
                && factions.Any(f => f != faction && f.IsIdeology && result.Scores.ContainsKey(f.Type)
                    && CourtAgendaBehavior.MemberCount(f) > 0);
            return result;
        }
    }
}
