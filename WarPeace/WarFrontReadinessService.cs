using System;
using System.Collections.Generic;
using BellumCivile.Behaviors;
using TaleWorlds.CampaignSystem;
using C = BellumCivile.BellumCivileConstants;

namespace BellumCivile.WarPeace
{
    internal sealed class WarFrontReadinessAssessment
    {
        public int ExistingForeignWarCount { get; set; }
        public float RealmStrength { get; set; }
        public float ExistingEnemyStrength { get; set; }
        public float ProposedTargetStrength { get; set; }
        public float ClientReinforcements { get; set; }
        public float PactReinforcements { get; set; }
        public float ReinforcementPenalty { get; set; }
        public float CombinedOppositionStrength { get; set; }
        public float PowerRatio { get; set; }
        public float CouncilSupportPenalty { get; set; }
        public float TargetScorePenalty { get; set; }

        public bool IsAdditionalFront => ExistingForeignWarCount > 0;
        public bool IsThirdOrLaterFront => ExistingForeignWarCount >= 2;
        public bool MeetsMinimumPowerRatio => !IsAdditionalFront
            || PowerRatio >= C.WarPeaceRevampSecondFrontMinimumPowerRatio;
        public bool CanDeclare => !IsThirdOrLaterFront && MeetsMinimumPowerRatio;

        public bool CanPropose(Clan proposer) => CanDeclare
            || (!IsThirdOrLaterFront && proposer != null && proposer == Clan.PlayerClan);
    }

    internal static class WarFrontReadinessService
    {
        public static WarFrontReadinessAssessment Assess(Kingdom source, Kingdom proposedTarget)
        {
            proposedTarget = FeudingVassals.Realm(proposedTarget);
            var blocs = ClientWarBlocs.Current;
            float direct = FeudingVassals.DefensiveStrength(proposedTarget);
            WarFrontReadinessAssessment result = new WarFrontReadinessAssessment
            {
                RealmStrength = Math.Max(1f, source?.CurrentTotalStrength ?? 1f),
                ClientReinforcements = blocs.Reinforcements(source, proposedTarget)
            };
            bool prospective = source != null && proposedTarget != null && source != proposedTarget
                && !source.IsAtWarWith(proposedTarget);
            Kingdom proposedPrincipal = blocs.Principal(proposedTarget);
            if (prospective && blocs.Principal(source) != proposedPrincipal)
                result.PactReinforcements = Campaign.Current?.CampaignBehaviorManager?.GetBehavior<DefensivePactBehavior>()
                    ?.AdditionalDefensiveStrength(source, proposedTarget) ?? 0f;
            float additional = result.ClientReinforcements + result.PactReinforcements;
            result.ProposedTargetStrength = Math.Max(1f, direct + additional);
            result.ReinforcementPenalty = DefensivePactWarRisk.AdditionalTargetPenalty(
                result.RealmStrength, Math.Max(1f, direct), additional);
            if (!prospective)
            {
                result.CombinedOppositionStrength = result.ProposedTargetStrength;
                result.PowerRatio = result.RealmStrength / result.CombinedOppositionStrength;
                return result;
            }

            // Client stances are part of their overlord's front, not additional wars.
            HashSet<Kingdom> fronts = null;
            foreach (var faction in source.FactionsAtWarWith)
            {
                if (!(faction is Kingdom enemy) || !IsForeignEnemy(source, enemy)) continue;
                var principal = blocs.Principal(enemy);
                if (principal == proposedPrincipal || principal == source) continue;
                if (fronts == null) fronts = new HashSet<Kingdom>();
                if (!fronts.Add(principal)) continue;
                result.ExistingForeignWarCount++;
                result.ExistingEnemyStrength += Math.Max(1f, FeudingVassals.DefensiveStrength(principal)
                    + blocs.Reinforcements(source, principal));
            }
            result.CombinedOppositionStrength = Math.Max(
                1f,
                result.ExistingEnemyStrength + result.ProposedTargetStrength);
            result.PowerRatio = result.RealmStrength / result.CombinedOppositionStrength;

            if (result.ExistingForeignWarCount == 1)
            {
                float risk = 1f - Clamp01(
                    (result.PowerRatio - C.WarPeaceRevampSecondFrontMinimumPowerRatio)
                    / (C.WarPeaceRevampSecondFrontSafePowerRatio - C.WarPeaceRevampSecondFrontMinimumPowerRatio));
                result.CouncilSupportPenalty = risk * C.WarPeaceRevampSecondFrontMaximumCouncilPenalty;
                result.TargetScorePenalty = risk * C.WarPeaceRevampSecondFrontMaximumTargetPenalty;
            }

            return result;
        }

        private static bool IsForeignEnemy(Kingdom source, Kingdom enemy)
        {
            if (enemy == null || enemy.IsEliminated || enemy == source
                || BellumKingdomVisibilityHelper.IsTemporaryBellumKingdom(enemy))
            {
                return false;
            }

            WarScoreBehavior warScore = Campaign.Current?.GetCampaignBehavior<WarScoreBehavior>();
            WarScoreRecord record = warScore?.GetActiveWar(source, enemy);
            return record == null || record.ConflictType == WarScoreConflictType.ForeignWar;
        }

        private static float Clamp01(float value)
        {
            return Math.Max(0f, Math.Min(1f, value));
        }
    }
}
