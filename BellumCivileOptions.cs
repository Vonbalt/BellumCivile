using System;
using C = BellumCivile.BellumCivileConstants;

namespace BellumCivile
{
    internal static class BellumCivileOptions
    {
        private static BellumCivileSettings _settings;
        private static BellumCivileSettings Settings => _settings ?? (_settings = BellumCivileSettings.Instance);

        public static bool ShowDebugMessagesInGame => Settings?.ShowDebugMessagesInGame ?? false;
        public static bool DynamicRenown => Settings?.DynamicRenown ?? true;
        public static bool DynamicRenownForNpcs => Settings?.DynamicRenownForNpcs ?? true;
        public static int RenownGainPercent => Math.Max(0, Math.Min(300, Settings?.RenownGainPercent ?? 100));
        internal static BellumCivileSettings TierSettings => Settings?.CustomClanTiers == true ? Settings : null;
        public static int RenownLossPercent => Math.Max(0, Math.Min(300, Settings?.RenownLossPercent ?? 100));
        public static int RenownGraceDays => Math.Max(0, Math.Min(84, Settings?.RenownGraceDays ?? 14));
        public static RealmNameDisplayMode RealmNameDisplay
        {
            get
            {
                int index = Settings?.RealmNameDisplay?.SelectedIndex ?? (int)RealmNameDisplayMode.SovereignTitle;
                return index >= 0 && index <= (int)RealmNameDisplayMode.SovereignTitle
                    ? (RealmNameDisplayMode)index : RealmNameDisplayMode.SovereignTitle;
            }
        }
        public static bool UseSovereignTitlesAsRealmNames => RealmNameDisplay == RealmNameDisplayMode.SovereignTitle;

        public static int FeudalClaimFabricationBaseDays =>
            Math.Max(24, Math.Min(500, Settings?.FeudalClaimFabricationBaseDays ?? C.FeudalClaimFabricationBaseDays));
        public static int MarriageEvaluationIntervalDays =>
            Math.Max(24, Math.Min(365, Settings?.MarriageEvaluationIntervalDays ?? C.MarriageEvaluationIntervalDays));
        public static int PoliticalEvaluationIntervalDays =>
            Math.Max(24, Math.Min(365, Settings?.PoliticalEvaluationIntervalDays ?? C.PoliticalEvaluationIntervalDays));
        public static float CourtTermDays =>
            Math.Max(24, Math.Min(365, Settings?.CourtTermDays ?? C.CourtTermDays));
        public static int DynamicMercenaryEvaluationIntervalDays =>
            Math.Max(24, Math.Min(1680, Settings?.DynamicMercenaryEvaluationIntervalDays ?? C.DynamicMercenaryEvaluationIntervalDays));
        public static int CivilWarGraceDays =>
            Math.Max(0, Math.Min(500, Settings?.CivilWarGraceDays ?? C.CivilWarGraceDays));

        public static float RebelliousIntentThreshold => Settings?.RebellionThreshold ?? C.RebelliousIntentThreshold;
        public static int CourtCrisisMoodThreshold => Math.Max(-100, Math.Min(-25, Settings?.CourtCrisisMoodThreshold ?? -60));
        public static int CourtChallengeChancePercent => Math.Max(0, Math.Min(100, Settings?.CourtChallengeChancePercent ?? 100));
        public static int HeirChallengeLoyaltyThreshold => Math.Max(0, Math.Min(50, Settings?.HeirChallengeLoyaltyThreshold ?? 25));
        public static int ElectionChallengeChancePercent => Math.Max(0, Math.Min(200, Settings?.ElectionChallengeChancePercent ?? 100));
        public static float ClaimFeudStartThreshold => Math.Max(25, Math.Min(150, Settings?.ClaimFeudStartThreshold ?? (int)C.ClaimFeudStartThreshold));
        public static int ClaimedRevocationChancePercent => Math.Max(0, Math.Min(200, Settings?.ClaimedRevocationChancePercent ?? 100));
        public static int TreasonResistanceChancePercent => Math.Max(0, Math.Min(200, Settings?.TreasonResistanceChancePercent ?? 100));
        public static float ClientLiberationWillingnessThreshold => Math.Max(0, Math.Min(100,
            Settings?.ClientLiberationWillingnessThreshold ?? (int)C.WarPeaceRevampWarProposalThreshold));
        public static float DiscontentTrigger => C.DiscontentTrigger;
        public static float DiscontentGainBase => C.DiscontentGainBase;
        public static float DiscontentDecayPerDay => C.DiscontentDecayPerDay;
        public static int RebelFactionLeaderRivalryThreshold => C.RebelFactionLeaderRivalryThreshold;

        public static int CourtAgendaInfluenceCost => C.CourtAgendaInfluenceCost;
        public static int PoliticalDeliberationDays => Settings?.PoliticalDeliberationDays ?? C.PolicyDeliberationDays;
        public static bool EnableNpcSubterfugeMissions =>
            Settings?.EnableNpcSubterfugeMissions ?? true;

        public static bool EnableWarPeaceLogicRevamp => Settings?.EnableWarPeaceLogicRevamp ?? true;
        public static bool EnableDefensivePacts => Settings?.EnableDefensivePacts ?? true;
        public static bool DefensivePactsActive => EnableWarPeaceLogicRevamp && EnableDefensivePacts;
        public static int TreatyThreatGainPercent => Math.Max(0, Math.Min(200, Settings?.TreatyThreatGainPercent ?? 100));
        public static bool EnableWarScoreMapWidget => Settings?.EnableWarScoreMapWidget ?? true;
        public static bool EnableClientStateMapWidget => Settings?.EnableClientStateMapWidget ?? true;
        public static int PeacetimeWarEnthusiasmRecoveryPercent => Math.Max(25, Math.Min(200,
            Settings?.PeacetimeWarEnthusiasmRecoveryPercent ?? C.PeacetimeWarEnthusiasmRecoveryPercent));
        public static int PostwarReluctanceDays => Math.Max(0, Math.Min(100,
            Settings?.PostwarReluctanceDays ?? C.PostwarReluctanceDays));
        public static int WarDurationReluctanceDays => Math.Max(1, Math.Min(500,
            Settings?.WarDurationReluctanceDays ?? C.WarPeaceDurationReluctanceDays));
        public static int HostagePactMinimumDurationDays =>
            ((Math.Max(10, Math.Min(HostagePactRules.MaximumDurationDays,
                Settings?.HostagePactMinimumDurationDays ?? HostagePactRules.DefaultDurationDays)) + 9) / 10) * 10;
        public static float DefensivePactWeeklyThreatDecay
        {
            get
            {
                float value = Settings?.DefensivePactWeeklyThreatDecay ?? 1f;
                return float.IsNaN(value) || float.IsInfinity(value) ? 1f : Clamp(value, 0f, 10f);
            }
        }
        public static int MinimumPeaceBeforeRenewedWarDays =>
            Math.Max(0, Math.Min(500, Settings?.MinimumPeaceBeforeRenewedWarDays ?? C.WarPeaceRevampRecentPeaceBlockDays));
        public static int TreatyReparationsGoldPerWarScore =>
            Math.Max(0, Math.Min(100000, Settings?.TreatyReparationsGoldPerWarScore ?? C.TreatyReparationsGoldPerWarScore));
        public static int TreatyDailyTributePerWarScore =>
            Math.Max(0, Math.Min(100000, Settings?.TreatyDailyTributePerWarScore ?? C.TreatyDailyTributePerWarScore));
        public static float WarWillInitial => C.WarPeaceRevampInitialWarWill;
        public static int WarWillClanEvaluationIntervalDays => C.WarPeaceRevampClanEvaluationIntervalDays;
        public static int WarWillPressureMemoryDays => C.WarPeaceRevampPressureMemoryDays;
        public static float WarWillDeclareThreshold => C.WarPeaceRevampWarProposalThreshold;
        public static float WarWillPeaceThreshold => C.WarPeaceRevampPeaceProposalThreshold;
        public static float WarWillMutualWhitePeaceThreshold => C.WarPeaceRevampMutualWhitePeaceThreshold;
        public static float WarWillAttackerWarDeclaredShock => C.WarPeaceRevampAttackerWarDeclaredShock;
        public static float WarWillDefenderWarDeclaredShock => C.WarPeaceRevampDefenderWarDeclaredShock;
        public static float WarWillExtraWarDailyDrain => C.WarPeaceRevampExtraWarDailyDrain;
        public static float WarWillMultipleFrontShockPerLoad => C.WarPeaceRevampMultipleFrontShockPerLoad;
        public static float WarTargetMinimumScore => C.WarPeaceRevampMinimumTargetScore;
        public static float WarTargetLocalLandBorderScore => C.WarPeaceRevampLocalLandBorderTargetScore;
        public static float WarTargetLocalMaritimeBorderScore => C.WarPeaceRevampLocalMaritimeBorderTargetScore;
        public static float WarTargetRealmLandFrontierScore => C.WarPeaceRevampRealmLandFrontierTargetScore;
        public static float WarTargetRealmMaritimeRouteScore => C.WarPeaceRevampRealmMaritimeRouteTargetScore;
        public static float WarTargetStrongClaimScore => C.WarPeaceRevampStrongClaimTargetScore;
        public static float WarTargetWeakClaimScore => C.WarPeaceRevampWeakClaimTargetScore;
        public static float WarTargetImpliedDeJureScore => C.WarPeaceRevampImpliedDeJureTargetScore;
        public static float WarTargetFormalAlliancePenalty => C.WarPeaceRevampFormalAllianceTargetPenalty;
        public static float WarTargetTradeAgreementPenalty => C.WarPeaceRevampTradeAgreementTargetPenalty;
        public static float WarTargetMarriageAlliancePenalty => C.WarPeaceRevampCrossRealmMarriageAlliancePenalty;
        public static float WarTargetRulingMarriageAlliancePenalty => C.WarPeaceRevampCrossRealmRulingMarriageAlliancePenalty;
        public static float WarWillBattleShockMultiplier => C.WarPeaceRevampBattleShockMultiplier;
        public static float WarWillRaidShockMultiplier => C.WarPeaceRevampRaidShockMultiplier;
        public static float WarWillSettlementShockMultiplier => C.WarPeaceRevampSettlementShockMultiplier;
        public static float WarWillCaptivityShockMultiplier => C.WarPeaceRevampCaptivityShockMultiplier;
        public static float WarWillCasualtyShockMultiplier => C.WarPeaceRevampCasualtyShockMultiplier;
        public static int NobleRansomPercent => Math.Max(50, Math.Min(1000, Settings?.NobleRansomPercent ?? 500));
        public static float RetainedPrisonerDungeonEscapeChance =>
            Clamp(Settings?.RetainedPrisonerDungeonEscapeChancePercent ?? C.RetainedPrisonerDungeonEscapeChancePercent, 0f, 100f) / 100f;
        public static float RetainedPrisonerMobileEscapeChance =>
            Clamp(Settings?.RetainedPrisonerMobileEscapeChancePercent ?? C.RetainedPrisonerMobileEscapeChancePercent, 0f, 100f) / 100f;

        public static int RebellionSuppressionMinimumCost => C.CourtRebellionSuppressInfluenceMin;
        public static int RebellionSuppressionMaximumCost => C.CourtRebellionSuppressInfluenceMax;
        public static float GrandCoalitionJoinMoodThreshold => C.GrandCoalitionJoinMoodThreshold;

        public static float PoliticalBribeCostMultiplier => Settings?.PoliticalBribeCostMultiplier ?? 1f;

        public static float PostWarExecutionBase => Settings?.PostWarExecutionBase ?? C.PostWarExecutionBase;
        public static float PostWarConfiscationBase => Settings?.PostWarConfiscationBase ?? C.PostWarConfiscationBase;
        public static bool EnableAutomaticTreasonIndictments => Settings?.EnableAutomaticTreasonIndictments ?? true;

        public static bool EnablePartitionSuccession => Settings?.EnablePartitionSuccession ?? true;
        public static bool AllowNewRegencies => Settings?.AllowNewRegencies ?? true;
        public static bool DynasticContinuation => Settings?.DynasticContinuation ?? true;
        public static bool EnforcePlayerSuccessionLaw => Settings?.EnforcePlayerSuccessionLaw ?? true;
        public static bool EnableCustomAdulthoodAge => Settings?.EnableCustomAdulthoodAge ?? true;
        public static int AdulthoodAge => ResolveAdulthoodAge(EnableCustomAdulthoodAge, Settings?.AdulthoodAge ?? 16);
        internal static int ResolveAdulthoodAge(bool custom, int configured) => custom
            ? Math.Max(16, Math.Min(C.CustomAdulthoodAgeMax, configured)) : 18;
        public static bool EnableNpcPartitionSuccession => EnablePartitionSuccession;
        public static int EducationMilestoneAge(int stage)
        {
            if (stage < 0 || stage >= 6) return -1;
            if (!EnableCustomAdulthoodAge) return new[] { 2, 5, 8, 11, 14, 16 }[stage];
            var settings = Settings;
            return settings != null ? settings.GetEducationAge(stage) : new[] { 2, 5, 8, 10, 13, 15 }[stage];
        }
        public static int PartitionSuccessionMainHeirReservedFiefs =>
            Math.Max(1, Settings?.PartitionSuccessionMainHeirReservedFiefs ?? C.PartitionSuccessionMainHeirReservedFiefs);
        public static int FeudalTitleMinimumChildren =>
            Math.Max(2, Settings?.FeudalTitleMinimumChildren ?? C.FeudalTitleMinimumChildren);
        public static float FeudalClaimFabricationBaseDiscoveryChance =>
            Math.Max(0f, Math.Min(1f, Settings?.FeudalClaimFabricationBaseDiscoveryChance ?? C.FeudalClaimFabricationBaseDiscoveryChance));

        public static bool EnableRebelliousArmyRefusal => Settings?.EnableRebelliousArmyRefusal ?? true;
        public static float ArmyRefusalMoodThreshold => Settings?.ArmyRefusalMoodThreshold ?? C.ArmyMoodFurious;
        public static bool EnableFeudalArmySummons => Settings?.EnableFeudalArmySummons ?? true;
        public static bool EnableRoyalArmyCommands => Settings?.EnableRoyalArmyCommands ?? true;
        public static int MessengerTravelDays => Settings?.MessengerTravelDays ?? 3;
        internal static SuccessionNewsScope SuccessionNews =>
            (SuccessionNewsScope)Math.Max(0, Math.Min(3, Settings?.SuccessionNews?.SelectedIndex ?? 2));
        public static int ArmyPersonalFriendRelationThreshold =>
            Settings?.ArmyPersonalFriendRelationThreshold ?? C.ArmyPersonalFriendRelationThreshold;

        public static bool EnableBellumStrategicMarriageLogic => Settings?.EnableBellumStrategicMarriageLogic ?? true;
        public static int MarriageAcceptanceThreshold => Math.Max(C.MarriageAcceptanceSliderMin,
            Math.Min(C.MarriageAcceptanceSliderMax, Settings?.MarriageAcceptanceThreshold ?? (int)C.MarriageStrategyMinimumScore));
        public static int MarriageCostPercent => Math.Max(C.MarriageCostPercentMin,
            Math.Min(C.MarriageCostPercentMax, Settings?.MarriageCostPercent ?? C.MarriageCostPercentDefault));
        public static int MarriageTruceYears => Math.Max(0, Math.Min(C.MarriageTruceLifetimeSetting,
            Settings?.MarriageTruceYears ?? C.MarriageTruceYearsDefault));
        public static int NpcBetrothalMinimumAge => Settings?.NpcBetrothalMinimumAge ?? C.NpcBetrothalMinimumAgeDefault;
        internal static int ClampNpcBetrothalAge(int age, int adulthood) => Math.Max(0, Math.Min(age, adulthood - 1));
        public static int MarriageMaleMinimumAge => Math.Max(AdulthoodAge, Settings?.MarriageMaleMinimumAge ?? C.MarriageMaleMinimumAge);
        public static int MarriageFemaleMinimumAge => Math.Max(AdulthoodAge, Settings?.MarriageFemaleMinimumAge ?? C.MarriageFemaleMinimumAge);
        public static int MarriageFemaleMaximumAge => Math.Max(MarriageFemaleMinimumAge, Settings?.MarriageFemaleMaximumAge ?? C.MarriageFemaleMaximumAge);
        public static int DynamicMercenaryCompanyLimit =>
            Math.Max(0, Math.Min(100, Settings?.DynamicMercenaryCompanyLimit ?? C.DynamicMercenaryCompanyLimit));
        public static bool EnableDynamicMercenaryBands => DynamicMercenaryCompanyLimit > 0;
        public static int DynamicMercenaryMaximumOfficers =>
            Math.Max(1, Settings?.DynamicMercenaryMaximumOfficers ?? C.DynamicMercenaryMaximumOfficers);
        public static int DynamicMercenaryStartingTier =>
            Math.Max(1, Math.Min(4, Settings?.DynamicMercenaryStartingTier ?? C.DynamicMercenaryStartingTier));
        public static bool EnableDynamicRelationDrift => Settings?.EnableDynamicRelationDrift ?? true;
        public static bool EnableCompanionLoyalty => EnableDynamicRelationDrift && (Settings?.EnableCompanionLoyalty ?? true);
        public static bool EnableCompanionConversations => EnableCompanionLoyalty && (Settings?.EnableCompanionConversations ?? true);
        public static int CompanionDialogueFrequency => Math.Max(25, Math.Min(300, Settings?.CompanionDialogueFrequency ?? 100));
        public static float RelationMemoryDurationMultiplier => RelationMemoryRecord.NormalizeDurationMultiplier(Settings?.RelationMemoryDurationMultiplier ?? 1f);
        public static float DynamicRelationWeeklyDrift => Math.Max(0f, Settings?.DynamicRelationWeeklyDrift ?? C.DynamicRelationWeeklyDrift);
        public static BellumNotificationScope BellumCivileNotifications
        {
            get
            {
                int selectedIndex = Settings?.BellumCivileNotifications?.SelectedIndex ?? (int)BellumNotificationScope.KingdomOnly;
                if (selectedIndex < (int)BellumNotificationScope.Disabled)
                    return BellumNotificationScope.Disabled;
                if (selectedIndex > (int)BellumNotificationScope.Global)
                    return BellumNotificationScope.Global;

                return (BellumNotificationScope)selectedIndex;
            }
        }

        public static int ApplyBribeCostMultiplier(int baseCost)
        {
            float multiplier = Math.Max(0f, PoliticalBribeCostMultiplier);
            return Math.Max(0, (int)Math.Round(baseCost * multiplier));
        }

        private static float Clamp(float value, float min, float max)
        {
            if (value < min)
                return min;
            if (value > max)
                return max;
            return value;
        }

        private static float NormalizeDailyDurationSetting(float value)
        {
            value = Math.Max(0f, value);
            return value > 10f ? value / 50f : value;
        }
    }
}
