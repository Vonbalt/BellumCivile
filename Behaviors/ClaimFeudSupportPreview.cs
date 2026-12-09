using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;

namespace BellumCivile.Behaviors
{
    public partial class ClaimFeudBehavior
    {
        internal static bool CanProjectFeudSupport(ClaimFeudRecord record) => record != null
            && record.EffectiveState == ClaimFeudState.Agitating && !record.HasPassed66 && record.Pressure < 66f;

        internal IEnumerable<(Clan Clan, bool SupportsClaimant, CivilWarSolidarityReason Reason, float Chance)> ProjectFeudSupport(
            FeudalTitleBehavior titles, ClaimFeudRecord record, Clan claimant, Clan holder)
        {
            Kingdom kingdom = claimant?.Kingdom;
            if (!CanProjectFeudSupport(record) || titles == null || kingdom == null || holder?.Kingdom != kingdom)
                yield break;

            foreach (Clan candidate in kingdom.Clans)
            {
                if (!CanAnswerNpcFeudCall(candidate, claimant, holder, kingdom, record)) continue;
                FeudCallAssessment claimantCall = AssessFeudCall(titles, candidate, claimant, holder);
                FeudCallAssessment holderCall = AssessFeudCall(titles, candidate, holder, claimant);
                if (claimantCall == null && holderCall == null) continue;

                bool choseClaimant = ChoosesClaimant(candidate, claimant, holder, claimantCall, holderCall);
                FeudCallAssessment chosen = choseClaimant ? claimantCall : holderCall;
                float chance = CivilWarSolidarityHelper.CalculateJoinChance(chosen.Score);
                if (chance > 0f) yield return (candidate, choseClaimant, chosen.Reason, chance);
            }
        }

        private bool CanAnswerNpcFeudCall(Clan candidate, Clan claimant, Clan holder, Kingdom kingdom, ClaimFeudRecord record)
            => candidate != null && candidate != claimant && candidate != holder
                && candidate != kingdom.RulingClan && candidate != Clan.PlayerClan
                && IsValidFeudClan(candidate, out _) && !IsClanCommittedToArmedClaimFeud(candidate, record.RecordId);

        private static bool ChoosesClaimant(Clan candidate, Clan claimant, Clan holder,
            FeudCallAssessment claimantCall, FeudCallAssessment holderCall)
            => holderCall == null || (claimantCall != null && (claimantCall.Score > holderCall.Score
                || (Math.Abs(claimantCall.Score - holderCall.Score) < 0.01f
                    && candidate.Leader.GetRelation(claimant.Leader) >= candidate.Leader.GetRelation(holder.Leader))));
    }
}
