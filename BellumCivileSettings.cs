using MCM.Abstractions.Attributes;
using MCM.Abstractions.Attributes.v2;
using MCM.Abstractions.Base.Global;
using MCM.Common;
using TaleWorlds.Localization;
using C = BellumCivile.BellumCivileConstants;

namespace BellumCivile
{
    internal sealed class BellumCivileSettings : AttributeGlobalSettings<BellumCivileSettings>
    {
        private const string CampaignPacing = "{=BC_MCM_Group_CampaignPacing}Campaign Pacing";
        private const string InternalInstability = "{=BC_MCM_Group_InternalInstability}Internal Instability";
        private const string CourtPolitics = "{=BC_MCM_Group_CourtPolitics}Court Politics";
        private const string War = "{=BC_MCM_Group_War}War and Peace";
        private const string WarAftermath = "{=BC_MCM_Group_WarAftermath}War Aftermath";
        private const string FeudalTitles = "{=BC_MCM_Group_FeudalTitles}Feudal Titles";
        private const string Succession = "{=BC_MCM_Group_Succession}Succession";
        private const string Childhood = Succession + "/{=BC_MCM_Group_Childhood}Custom Adulthood and Education";
        private const string ArmyLoyalty = "{=BC_MCM_Group_ArmyLoyalty}Army Loyalty";
        private const string Marriage = "{=BC_MCM_Group_Marriage}Marriage";
        private const string Mercenaries = "{=BC_MCM_Group_Mercenaries}Mercenary Companies";
        internal const string Compatibility = "{=BC_MCM_Group_Compatibility}Compatibility";
        private const string Relationships = "{=BC_MCM_Group_Relationships}Relationships";
        private const string Economy = "{=BC_MCM_Group_Economy}Political Economy";
        private const string Renown = "{=BC_MCM_Group_Renown}Renown and Clan Progression";
        private const string Notifications = "{=BC_MCM_Group_Notifications}Notifications";
        private const string Debugging = "{=BC_MCM_Group_Debugging}Debugging";

        private const int CampaignPacingGroupOrder = 100;
        private const int InternalInstabilityGroupOrder = 150;
        private const int CourtPoliticsGroupOrder = 200;
        private const int WarGroupOrder = 300;
        private const int EconomyGroupOrder = 400;
        private const int RenownGroupOrder = 450;
        private const int WarAftermathGroupOrder = 500;
        private const int FeudalTitlesGroupOrder = 50;
        private const int SuccessionGroupOrder = 600;
        private const int ArmyLoyaltyGroupOrder = 700;
        private const int MarriageGroupOrder = 650;
        private const int MercenariesGroupOrder = 850;
        private const int RelationshipsGroupOrder = 900;
        private const int NotificationsGroupOrder = 1000;
        private const int CompatibilityGroupOrder = 1050;
        private const int DebuggingGroupOrder = 1100;

        public override string Id => "BellumCivileSettings_v1";
        public override string DisplayName => new TextObject("{=BC_MCM_DisplayName}Bellum Civile").ToString();
        public override string FolderName => "BellumCivile";
        public override string FormatType => "json2";

        public override void OnPropertyChanged([System.Runtime.CompilerServices.CallerMemberName] string propertyName = null)
        {
            base.OnPropertyChanged(propertyName);
            if (propertyName != MCM.Abstractions.Base.BaseSettings.SaveTriggered || !object.ReferenceEquals(this, Instance)) return;
            try
            {
                TaleWorlds.CampaignSystem.Campaign.Current?.GetCampaignBehavior<Behaviors.DefensivePactThreatBehavior>()
                    ?.RefreshFeatureSettings();
                TaleWorlds.CampaignSystem.Campaign.Current?.GetCampaignBehavior<Behaviors.DynamicRenownBehavior>()
                    ?.RefreshSettings();
            }
            catch (System.Exception ex) { BellumCivileLogger.Log("Campaign settings update failed: " + ex); }
        }

        [SettingPropertyDropdown("{=BC_MCM_TitleStylePreset}Title Terminology Preset", Order = 0, RequireRestart = true, HintText = "{=BC_MCM_TitleStylePreset_Hint}Choose how noble ranks and landed titles are named across cultures. Restart to apply. Default: Anglicized.")]
        [SettingPropertyGroup(FeudalTitles, GroupOrder = FeudalTitlesGroupOrder)]
        public Dropdown<string> TitleStylePreset { get; set; } = FeudalTitleStylePresetCatalog.CreateDropdown();

        [SettingPropertyDropdown("{=BC_MCM_RealmNameDisplay}Realm Name Display", Order = 10, RequireRestart = false, HintText = "{=BC_MCM_RealmNameDisplay_Hint}Keep original names, add rank to each realm's name, or use the ruler's sovereign title. Default: Sovereign Title.")]
        [SettingPropertyGroup(FeudalTitles, GroupOrder = FeudalTitlesGroupOrder)]
        public Dropdown<string> RealmNameDisplay { get; set; } = new Dropdown<string>(new[]
        {
            "{=BC_MCM_RealmNameNative}Native",
            "{=BC_MCM_RealmNameIdentity}Realm Identity",
            "{=BC_MCM_RealmNameSovereign}Sovereign Title"
        }, (int)RealmNameDisplayMode.SovereignTitle);

        // Retain the old API for bridges; only the selector is shown and serialized by MCM.
        public bool UseSovereignTitlesAsRealmNames
        {
            get => RealmNameDisplay?.SelectedIndex == (int)RealmNameDisplayMode.SovereignTitle;
            set => RealmNameDisplay.SelectedIndex = (int)(value
                ? RealmNameDisplayMode.SovereignTitle : RealmNameDisplayMode.RealmIdentity);
        }

        [SettingPropertyBool("{=BC_MCM_EnableWarPeaceLogicRevamp}Enable War & Peace Logic Revamp", Order = 0, RequireRestart = false, HintText = "{=BC_MCM_EnableWarPeaceLogicRevamp_Hint}Use War Enthusiasm, War Score and peace parleys. Turn off for Bannerlord's usual war and peace votes. Default: On.")]
        [SettingPropertyGroup(War, GroupOrder = WarGroupOrder)]
        public bool EnableWarPeaceLogicRevamp { get; set; } = true;

        [SettingPropertyBool("{=BC_MCM_EnableWarScoreMapWidget}Enable Campaign Map War Score Widget", Order = 1, RequireRestart = false, HintText = "{=BC_MCM_EnableWarScoreMapWidget_Hint}Show War Score for your realm's conflicts on the map. Requires the War & Peace revamp. Default: On.")]
        [SettingPropertyGroup(War, GroupOrder = WarGroupOrder)]
        public bool EnableWarScoreMapWidget { get; set; } = true;

        [SettingPropertyBool("{=BC_MCM_EnableClientStateMapWidget}Enable Campaign Map Client State Widget", Order = 2, RequireRestart = false, HintText = "{=BC_MCM_EnableClientStateMapWidget_Hint}As ruler, see each client's Liberty Desire on the map. Requires the War & Peace revamp. Default: On.")]
        [SettingPropertyGroup(War, GroupOrder = WarGroupOrder)]
        public bool EnableClientStateMapWidget { get; set; } = true;

        [SettingPropertyInteger("{=BC_MCM_PeacetimeWarEnthusiasmRecovery}Peacetime War Enthusiasm Recovery (%)", 25, 200, Order = 3, RequireRestart = false, HintText = "{=BC_MCM_PeacetimeWarEnthusiasmRecovery_Hint}How quickly clans regain War Enthusiasm during peace. Lower values encourage longer periods of peace. Default: 100%.")]
        [SettingPropertyGroup(War, GroupOrder = WarGroupOrder)]
        public int PeacetimeWarEnthusiasmRecoveryPercent { get; set; } = C.PeacetimeWarEnthusiasmRecoveryPercent;

        [SettingPropertyInteger("{=BC_MCM_PostwarReluctance}Postwar Reluctance (Days)", 0, 100, Order = 4, RequireRestart = false, HintText = "{=BC_MCM_PostwarReluctance_Hint}After the last foreign war ends, lords are less willing to propose or support a new attack. 0 disables this. Default: 30.")]
        [SettingPropertyGroup(War, GroupOrder = WarGroupOrder)]
        public int PostwarReluctanceDays { get; set; } = C.PostwarReluctanceDays;

        [SettingPropertyInteger("{=BC_MCM_WarDurationReluctance}Early-War Reluctance (Strength and Days)", 1, 500, Order = 5, RequireRestart = false, HintText = "{=BC_MCM_WarDurationReluctance_Hint}At 50, support for peace starts 50 points lower and recovers by 1 each day. You can still propose peace. Default: 50.")]
        [SettingPropertyGroup(War, GroupOrder = WarGroupOrder)]
        public int WarDurationReluctanceDays { get; set; } = C.WarPeaceDurationReluctanceDays;

        [SettingPropertyInteger("{=BC_MCM_MinimumPeaceBeforeRenewedWar}Minimum Peace Before Renewed War", 0, 500, Order = 6, RequireRestart = false, HintText = "{=BC_MCM_MinimumPeaceBeforeRenewedWar_Hint}Days before rulers consider attacking the same realm again. Excludes wars of liberation. 0 removes the wait. Default: 20.")]
        [SettingPropertyGroup(War, GroupOrder = WarGroupOrder)]
        public int MinimumPeaceBeforeRenewedWarDays { get; set; } = C.WarPeaceRevampRecentPeaceBlockDays;

        [SettingPropertyInteger("{=BC_MCM_HostageMinimumDuration}Minimum Hostage Pact Duration (Days)", 10, 1000, Order = 7, RequireRestart = false, HintText = "{=BC_MCM_HostageMinimumDuration_Hint}Minimum length of new pacts, rounded up to 10-day steps. Each extra 10 days costs 1 War Score. Default: 50 days.")]
        [SettingPropertyGroup(War, GroupOrder = WarGroupOrder)]
        public int HostagePactMinimumDurationDays { get; set; } = HostagePactRules.DefaultDurationDays;

        [SettingPropertyBool("{=BC_MCM_EnableDefensivePacts}Enable Defensive Pacts", Order = 8, RequireRestart = false, HintText = "{=BC_MCM_EnableDefensivePacts_Hint}Let realms unite against threats. Turning this off stops threat gain and suspends pacts. Requires War & Peace. Default: On.")]
        [SettingPropertyGroup(War, GroupOrder = WarGroupOrder)]
        public bool EnableDefensivePacts { get; set; } = true;

        [SettingPropertyInteger("{=BC_MCM_TreatyThreatGain}Treaty Threat Gain Multiplier (%)", 0, 200, Order = 9, RequireRestart = false, HintText = "{=BC_MCM_TreatyThreatGain_Hint}Peace treaties can add up to 50 threat each. Set to 0% to stop threat gain from treaties alone. Default: 100%.")]
        [SettingPropertyGroup(War, GroupOrder = WarGroupOrder)]
        public int TreatyThreatGainPercent { get; set; } = 100;

        [SettingPropertyFloatingInteger("{=BC_MCM_DefensivePactThreatDecay}Threat Decay per 7 Days", 0f, 10f, "0.00", Order = 10, RequireRestart = false, HintText = "{=BC_MCM_DefensivePactThreatDecay_Hint}Base threat lost over 7 days, before adjustments for realm size and council duties. Set to 0 to disable decay. Default: 1.")]
        [SettingPropertyGroup(War, GroupOrder = WarGroupOrder)]
        public float DefensivePactWeeklyThreatDecay { get; set; } = 1f;

        [SettingPropertyInteger("{=BC_MCM_TreatyReparationsPerWarScore}Reparations per War Score", 0, 100000, Order = 11, RequireRestart = false, HintText = "{=BC_MCM_TreatyReparationsPerWarScore_Hint}Denars paid up front for each point of War Score spent. Set to 0 to disable reparations. Default: 5,000.")]
        [SettingPropertyGroup(War, GroupOrder = WarGroupOrder)]
        public int TreatyReparationsGoldPerWarScore { get; set; } = C.TreatyReparationsGoldPerWarScore;

        [SettingPropertyInteger("{=BC_MCM_TreatyTributePerWarScore}Daily Tribute per War Score", 0, 100000, Order = 20, RequireRestart = false, HintText = "{=BC_MCM_TreatyTributePerWarScore_Hint}Denars paid daily for 100 days per point of War Score spent. Set to 0 to disable tribute. Default: 250.")]
        [SettingPropertyGroup(War, GroupOrder = WarGroupOrder)]
        public int TreatyDailyTributePerWarScore { get; set; } = C.TreatyDailyTributePerWarScore;

        [SettingPropertyInteger("{=BC_MCM_NobleRansom}Noble Ransom Cost Multiplier (%)", 50, 1000, Order = 25, RequireRestart = false, HintText = "{=BC_MCM_NobleRansom_Hint}Adjusts noble ransoms in barter, offers and broker deals. Does not affect your own release or ordinary troop sales. Default: 500%.")]
        [SettingPropertyGroup(War, GroupOrder = WarGroupOrder)]
        public int NobleRansomPercent { get; set; } = 500;

        [SettingPropertyFloatingInteger("{=BC_MCM_RetainedPrisonerDungeonEscape}Retained Prisoner Dungeon Escape Chance", 0f, 25f, "0.00", Order = 30, RequireRestart = false, HintText = "{=BC_MCM_RetainedPrisonerDungeonEscape_Hint}Base daily escape chance for nobles kept after peace in dungeons or parties in settlements. Default: 1%.")]
        [SettingPropertyGroup(War, GroupOrder = WarGroupOrder)]
        public float RetainedPrisonerDungeonEscapeChancePercent { get; set; } = C.RetainedPrisonerDungeonEscapeChancePercent;

        [SettingPropertyFloatingInteger("{=BC_MCM_RetainedPrisonerMobileEscape}Retained Prisoner Mobile Escape Chance", 0f, 25f, "0.00", Order = 40, RequireRestart = false, HintText = "{=BC_MCM_RetainedPrisonerMobileEscape_Hint}Base daily escape chance for nobles kept after peace in travelling parties. Default: 3%.")]
        [SettingPropertyGroup(War, GroupOrder = WarGroupOrder)]
        public float RetainedPrisonerMobileEscapeChancePercent { get; set; } = C.RetainedPrisonerMobileEscapeChancePercent;

        [SettingPropertyBool("{=BC_MCM_EnableNpcSubterfuge}Enable NPC Subterfuge Missions", Order = 10, RequireRestart = false, HintText = "{=BC_MCM_EnableNpcSubterfuge_Hint}Let other rulers fund covert missions abroad. You can still send agents if this is off. Default: On.")]
        [SettingPropertyGroup(CourtPolitics, GroupOrder = CourtPoliticsGroupOrder)]
        public bool EnableNpcSubterfugeMissions { get; set; } = true;

        [SettingPropertyDropdown("{=BC_MCM_InstabilityPreset}Instability Preset to Apply", Order = -20, RequireRestart = false, HintText = "{=BC_MCM_InstabilityPreset_Hint}Choose how often internal conflicts arise, then press Apply to change the sliders. Default: Standard.")]
        [SettingPropertyGroup(InternalInstability, GroupOrder = InternalInstabilityGroupOrder)]
        public Dropdown<string> InstabilityPreset { get; set; } = new Dropdown<string>(new[]
        {
            "{=BC_MCM_InstabilityStandard}Standard",
            "{=BC_MCM_InstabilityReduced}Reduced Instability",
            "{=BC_MCM_InstabilityIncreased}Increased Instability"
        }, 0);

        [SettingPropertyButton("{=BC_MCM_ApplyInstabilityPreset}Apply Instability Preset", Content = "{=BC_MCM_Apply}Apply", Order = -10, RequireRestart = false, HintText = "{=BC_MCM_ApplyInstabilityPreset_Hint}Adjust only the sliders in this section. You can fine-tune them before pressing Done. Default: Standard.")]
        [SettingPropertyGroup(InternalInstability, GroupOrder = InternalInstabilityGroupOrder)]
        public System.Action ApplyInstabilityPreset
        {
            // MCM requires a setter. The UI patch applies through slider VMs so Save/Cancel track every edit.
            get => InternalInstabilityPresets.ShowUnavailable;
            set { }
        }

        [SettingPropertyInteger("{=BC_MCM_RebellionThreshold}Rebellious Intent Threshold", 50, 1000, Order = 0, RequireRestart = false, HintText = "{=BC_MCM_RebellionThreshold_Hint}Intent needed to form or join a rebel faction. Higher values make rebellions rarer. Default: 100.")]
        [SettingPropertyGroup(InternalInstability, GroupOrder = InternalInstabilityGroupOrder)]
        public int RebellionThreshold { get; set; } = (int)C.RebelliousIntentThreshold;

        [SettingPropertyInteger("{=BC_MCM_CourtCrisisMood}AI Court Crisis Mood Threshold", -100, -25, Order = 10, RequireRestart = false, HintText = "{=BC_MCM_CourtCrisisMood_Hint}At this mood or lower, a court faction may challenge the Crown. Closer to 0 means more challenges. Default: -60.")]
        [SettingPropertyGroup(InternalInstability, GroupOrder = InternalInstabilityGroupOrder)]
        public int CourtCrisisMoodThreshold { get; set; } = -60;

        [SettingPropertyInteger("{=BC_MCM_CourtChallengeChance}AI Court Challenge Chance per Term (%)", 0, 100, Order = 20, RequireRestart = false, HintText = "{=BC_MCM_CourtChallengeChance_Hint}Chance each term that an angry faction challenges the Crown. 0% stops automatic challenges. Default: 100%.")]
        [SettingPropertyGroup(InternalInstability, GroupOrder = InternalInstabilityGroupOrder)]
        public int CourtChallengeChancePercent { get; set; } = 100;

        [SettingPropertyInteger("{=BC_MCM_HeirChallengeLoyalty}AI Heir Challenge Loyalty Threshold", 0, 50, Order = 30, RequireRestart = false, HintText = "{=BC_MCM_HeirChallengeLoyalty_Hint}Heirs below this loyalty may challenge the succession. Set to 0 to stop automatic challenges. Default: 25.")]
        [SettingPropertyGroup(InternalInstability, GroupOrder = InternalInstabilityGroupOrder)]
        public int HeirChallengeLoyaltyThreshold { get; set; } = 25;

        [SettingPropertyInteger("{=BC_MCM_ElectionChallengeChance}AI Election Challenge Chance Multiplier (%)", 0, 200, Order = 40, RequireRestart = false, HintText = "{=BC_MCM_ElectionChallengeChance_Hint}At 50%, losing candidates are half as likely to contest elections. At 0%, they never do. Default: 100%.")]
        [SettingPropertyGroup(InternalInstability, GroupOrder = InternalInstabilityGroupOrder)]
        public int ElectionChallengeChancePercent { get; set; } = 100;

        [SettingPropertyInteger("{=BC_MCM_ClaimFeudThreshold}AI Private Feud Initiation Threshold", 25, 150, Order = 50, RequireRestart = false, HintText = "{=BC_MCM_ClaimFeudThreshold_Hint}Higher values mean houses need a stronger reason to start or renew a feud over a title. Default: 65.")]
        [SettingPropertyGroup(InternalInstability, GroupOrder = InternalInstabilityGroupOrder)]
        public int ClaimFeudStartThreshold { get; set; } = (int)C.ClaimFeudStartThreshold;

        [SettingPropertyInteger("{=BC_MCM_ClaimedRevocationChance}AI Claimed-Title Revocation Chance Multiplier (%)", 0, 200, Order = 60, RequireRestart = false, HintText = "{=BC_MCM_ClaimedRevocationChance_Hint}Higher values make lords more likely to demand titles they claim. 0% stops these demands. Default: 100%.")]
        [SettingPropertyGroup(InternalInstability, GroupOrder = InternalInstabilityGroupOrder)]
        public int ClaimedRevocationChancePercent { get; set; } = 100;

        [SettingPropertyInteger("{=BC_MCM_TreasonResistanceChance}AI Spontaneous Expulsion Resistance Multiplier (%)", 0, 200, Order = 70, RequireRestart = false, HintText = "{=BC_MCM_TreasonResistanceChance_Hint}Higher values mean more revolts over expulsion. At 0%, rebel leaders can still resist. Default: 100%.")]
        [SettingPropertyGroup(InternalInstability, GroupOrder = InternalInstabilityGroupOrder)]
        public int TreasonResistanceChancePercent { get; set; } = 100;

        [SettingPropertyInteger("{=BC_MCM_ClientLiberationWillingness}AI Client Liberation Willingness Threshold", 0, 100, Order = 80, RequireRestart = false, HintText = "{=BC_MCM_ClientLiberationWillingness_Hint}Higher values discourage wars of liberation. At 0, other requirements still apply. Default: 75.")]
        [SettingPropertyGroup(InternalInstability, GroupOrder = InternalInstabilityGroupOrder)]
        public int ClientLiberationWillingnessThreshold { get; set; } = (int)C.WarPeaceRevampWarProposalThreshold;

        [SettingPropertyInteger("{=BC_MCM_FeudalClaimFabricationBaseDays}Claim Fabrication (Days)", 24, 500, Order = 10, RequireRestart = false, HintText = "{=BC_MCM_FeudalClaimFabricationBaseDays_Hint}Base time to forge a claim. Skills, traits and council help can change how long it takes. Default: 168 days.")]
        [SettingPropertyGroup(CampaignPacing, GroupOrder = CampaignPacingGroupOrder)]
        public int FeudalClaimFabricationBaseDays { get; set; } = C.FeudalClaimFabricationBaseDays;

        [SettingPropertyInteger("{=BC_MCM_MarriageEvaluationIntervalDays}Marriage Reviews (Days)", 24, 365, Order = 20, RequireRestart = false, HintText = "{=BC_MCM_MarriageEvaluationIntervalDays_Hint}How often houses look for marriages and betrothals. Changes apply next round. Default: 84 days.")]
        [SettingPropertyGroup(CampaignPacing, GroupOrder = CampaignPacingGroupOrder)]
        public int MarriageEvaluationIntervalDays { get; set; } = C.MarriageEvaluationIntervalDays;

        [SettingPropertyInteger("{=BC_MCM_PoliticalEvaluationIntervalDays}Noble Political Reviews (Days)", 24, 365, Order = 30, RequireRestart = false, HintText = "{=BC_MCM_PoliticalEvaluationIntervalDays_Hint}How often houses consider claims, feuds and other ambitions. Urgent matters can arise sooner. Default: 84 days.")]
        [SettingPropertyGroup(CampaignPacing, GroupOrder = CampaignPacingGroupOrder)]
        public int PoliticalEvaluationIntervalDays { get; set; } = C.PoliticalEvaluationIntervalDays;

        [SettingPropertyInteger("{=BC_MCM_CourtTermDays}Court Term Length (Days)", 24, 365, Order = 40, RequireRestart = false, HintText = "{=BC_MCM_CourtTermDays_Hint}How often the court sets new agendas. The current term keeps its end date. Default: 84 days.")]
        [SettingPropertyGroup(CampaignPacing, GroupOrder = CampaignPacingGroupOrder)]
        public int CourtTermDays { get; set; } = C.CourtTermDays;

        [SettingPropertyInteger("{=BC_MCM_DynamicMercenaryEvaluationIntervalDays}Mercenary Company Reviews (Days)", 24, 1680, Order = 50, RequireRestart = false, HintText = "{=BC_MCM_DynamicMercenaryEvaluationIntervalDays_Hint}How often nobles consider leaving their house to form a mercenary company. Default: 420 days.")]
        [SettingPropertyGroup(CampaignPacing, GroupOrder = CampaignPacingGroupOrder)]
        public int DynamicMercenaryEvaluationIntervalDays { get; set; } = C.DynamicMercenaryEvaluationIntervalDays;

        [SettingPropertyInteger("{=BC_MCM_CivilWarGraceDays}Realm Pacification (Days)", 0, 500, Order = 60, RequireRestart = false, HintText = "{=BC_MCM_CivilWarGraceDays_Hint}Bars new rebellions at campaign start and after civil wars. Feuds are exempt. Set to 0 to disable. Default: 84 days.")]
        [SettingPropertyGroup(CampaignPacing, GroupOrder = CampaignPacingGroupOrder)]
        public int CivilWarGraceDays { get; set; } = C.CivilWarGraceDays;

        [SettingPropertyInteger("{=BC_MCM_DeliberationDays}Political Deliberation Days", 0, 30, Order = 40, RequireRestart = false, HintText = "{=BC_MCM_DeliberationDays_Hint}Days to sway votes on policies, fiefs, expulsions, prisoner exchanges and punitive expeditions. Default: 5.")]
        [SettingPropertyGroup(CourtPolitics, GroupOrder = CourtPoliticsGroupOrder)]
        public int PoliticalDeliberationDays { get; set; } = C.PolicyDeliberationDays;

        [SettingPropertyFloatingInteger("{=BC_MCM_BribeMultiplier}Political Bribe Cost Multiplier", 0f, 5f, "0.00", Order = 0, RequireRestart = false, HintText = "{=BC_MCM_BribeMultiplier_Hint}How much it costs to buy a lord's vote. At 2, bribes cost twice as much. Default: 1.")]
        [SettingPropertyGroup(Economy, GroupOrder = EconomyGroupOrder)]
        public float PoliticalBribeCostMultiplier { get; set; } = 1f;

        [SettingPropertyBool("{=BC_MCM_DynamicRenown}Enable Dynamic Renown", Order = 10, RequireRestart = false, HintText = "{=BC_MCM_DynamicRenown_Hint}Houses can lose standing through defeats and other setbacks. Turn off to cancel pending tier losses. Default: On.")]
        [SettingPropertyGroup(Renown, GroupOrder = RenownGroupOrder)]
        public bool DynamicRenown { get; set; } = true;

        [SettingPropertyBool("{=BC_MCM_NpcRenown}Enable Dynamic Renown for NPC Clans", Order = 11, RequireRestart = false, HintText = "{=BC_MCM_NpcRenown_Hint}Turn off to apply renown changes and tier losses only to your house. Peace terms still apply. Default: On.")]
        [SettingPropertyGroup(Renown, GroupOrder = RenownGroupOrder)]
        public bool DynamicRenownForNpcs { get; set; } = true;

        [SettingPropertyInteger("{=BC_MCM_RenownGain}Renown Gain Multiplier (%)", 0, 300, Order = 12, RequireRestart = false, HintText = "{=BC_MCM_RenownGain_Hint}Scales earned renown, not starting renown or peace terms. Requires Dynamic Renown. Default: 100%.")]
        [SettingPropertyGroup(Renown, GroupOrder = RenownGroupOrder)]
        public int RenownGainPercent { get; set; } = 100;

        [SettingPropertyInteger("{=BC_MCM_RenownLoss}Renown Loss Multiplier (%)", 0, 300, Order = 13, RequireRestart = false, HintText = "{=BC_MCM_RenownLoss_Hint}Scales losses, including the 10% loss when a clan head dies. Peace terms are unchanged. Default: 100%.")]
        [SettingPropertyGroup(Renown, GroupOrder = RenownGroupOrder)]
        public int RenownLossPercent { get; set; } = 100;

        [SettingPropertyInteger("{=BC_MCM_RenownGrace}Clan Tier Grace Period (Days)", 0, 84, Order = 14, RequireRestart = false, HintText = "{=BC_MCM_RenownGrace_Hint}Days to recover lost renown before dropping a tier. Zero makes the loss immediate. Applies to new warnings. Default: 14.")]
        [SettingPropertyGroup(Renown, GroupOrder = RenownGroupOrder)]
        public int RenownGraceDays { get; set; } = 14;

        [SettingPropertyBool("{=BC_MCM_CustomClanTiers}Use Custom Clan Tier Requirements", Order = 20, RequireRestart = false, HintText = "{=BC_MCM_CustomClanTiers_Hint}Use the six requirements below for all clans, even without Dynamic Renown. Each must exceed the last. Default: Off.")]
        [SettingPropertyGroup(Renown, GroupOrder = RenownGroupOrder)]
        public bool CustomClanTiers { get; set; }

        [SettingPropertyInteger("{=BC_MCM_RenownTier1}Tier 1 Renown Requirement", 1, 50000, Order = 21, RequireRestart = false, HintText = "{=BC_MCM_RenownTier1_Hint}Renown needed to reach and keep tier 1. Default: 50.")]
        [SettingPropertyGroup(Renown, GroupOrder = RenownGroupOrder)]
        public int RenownTier1 { get; set; } = 50;

        [SettingPropertyInteger("{=BC_MCM_RenownTier2}Tier 2 Renown Requirement", 1, 50000, Order = 22, RequireRestart = false, HintText = "{=BC_MCM_RenownTier2_Hint}Renown needed to reach and keep tier 2. Must exceed tier 1. Default: 150.")]
        [SettingPropertyGroup(Renown, GroupOrder = RenownGroupOrder)]
        public int RenownTier2 { get; set; } = 150;

        [SettingPropertyInteger("{=BC_MCM_RenownTier3}Tier 3 Renown Requirement", 1, 50000, Order = 23, RequireRestart = false, HintText = "{=BC_MCM_RenownTier3_Hint}Renown needed to reach and keep tier 3. Must exceed tier 2. Default: 350.")]
        [SettingPropertyGroup(Renown, GroupOrder = RenownGroupOrder)]
        public int RenownTier3 { get; set; } = 350;

        [SettingPropertyInteger("{=BC_MCM_RenownTier4}Tier 4 Renown Requirement", 1, 50000, Order = 24, RequireRestart = false, HintText = "{=BC_MCM_RenownTier4_Hint}Renown needed to reach and keep tier 4. Must exceed tier 3. Default: 900.")]
        [SettingPropertyGroup(Renown, GroupOrder = RenownGroupOrder)]
        public int RenownTier4 { get; set; } = 900;

        [SettingPropertyInteger("{=BC_MCM_RenownTier5}Tier 5 Renown Requirement", 1, 50000, Order = 25, RequireRestart = false, HintText = "{=BC_MCM_RenownTier5_Hint}Renown needed to reach and keep tier 5. Must exceed tier 4. Default: 2,350.")]
        [SettingPropertyGroup(Renown, GroupOrder = RenownGroupOrder)]
        public int RenownTier5 { get; set; } = 2350;

        [SettingPropertyInteger("{=BC_MCM_RenownTier6}Tier 6 Renown Requirement", 1, 50000, Order = 26, RequireRestart = false, HintText = "{=BC_MCM_RenownTier6_Hint}Renown needed to reach and keep tier 6. Must exceed tier 5. Default: 6,150.")]
        [SettingPropertyGroup(Renown, GroupOrder = RenownGroupOrder)]
        public int RenownTier6 { get; set; } = 6150;

        [SettingPropertyFloatingInteger("{=BC_MCM_PostWarExecution}Post-War Execution Chance", 0f, 1f, "#0%", Order = 0, RequireRestart = false, HintText = "{=BC_MCM_PostWarExecution_Hint}Chance a tribunal executes a defeated clan leader. Those spared may still lose a title. Default: 10%.")]
        [SettingPropertyGroup(WarAftermath, GroupOrder = WarAftermathGroupOrder)]
        public float PostWarExecutionBase { get; set; } = C.PostWarExecutionBase;

        [SettingPropertyFloatingInteger("{=BC_MCM_PostWarConfiscation}Post-War Confiscation Chance", 0f, 1f, "#0%", Order = 10, RequireRestart = false, HintText = "{=BC_MCM_PostWarConfiscation_Hint}Chance a spared house loses its highest eligible title at trial. Sovereign titles are safe. Default: 20%.")]
        [SettingPropertyGroup(WarAftermath, GroupOrder = WarAftermathGroupOrder)]
        public float PostWarConfiscationBase { get; set; } = C.PostWarConfiscationBase;

        [SettingPropertyBool("{=BC_MCM_EnableAutomaticTreasonIndictments}Enable Indictments of Treason", Order = 20, RequireRestart = false, HintText = "{=BC_MCM_TermTreason_Hint}Rulers may bring charges at -60 relations or rule by decree at -100. You can bring charges either way. Default: On.")]
        [SettingPropertyGroup(WarAftermath, GroupOrder = WarAftermathGroupOrder)]
        public bool EnableAutomaticTreasonIndictments { get; set; } = true;

        [SettingPropertyBool("{=BC_MCM_EnablePartitionSuccession}Enable Partition Succession", Order = 0, RequireRestart = false, HintText = "{=BC_MCM_EnablePartitionSuccession_Hint}Let younger heirs of large houses, including yours, form cadet branches with inherited fiefs. Default: On.")]
        [SettingPropertyGroup(Succession, GroupOrder = SuccessionGroupOrder)]
        public bool EnablePartitionSuccession { get; set; } = true;

        [SettingPropertyBool("{=BC_MCM_AllowNewRegencies}Allow New Regencies", Order = 3, RequireRestart = false, HintText = "{=BC_MCM_AllowNewRegencies_Hint}Allow regents for underage heirs. If off, your campaign may end without an adult heir. Existing regents stay. Default: On.")]
        [SettingPropertyGroup(Succession, GroupOrder = SuccessionGroupOrder)]
        public bool AllowNewRegencies { get; set; } = true;

        [SettingPropertyBool("{=BC_MCM_DynasticContinuation}Continue Through Cadet Branches", Order = 4, RequireRestart = false, HintText = "{=BC_MCM_DynasticContinuation_Hint}After death, play as a relative in a cadet branch. Inheritance is unchanged. Non-Ironman Sandbox only. Default: On.")]
        [SettingPropertyGroup(Succession, GroupOrder = SuccessionGroupOrder)]
        public bool DynasticContinuation { get; set; } = true;

        [SettingPropertyBool("{=BC_MCM_EnforcePlayerSuccessionLaw}Respect Succession Law When Choosing Heir", Order = 5, RequireRestart = false, HintText = "{=BC_MCM_EnforcePlayerSuccessionLaw_Hint}Follow your house's succession laws when choosing whom to play next. Turn off to choose freely. Default: On.")]
        [SettingPropertyGroup(Succession, GroupOrder = SuccessionGroupOrder)]
        public bool EnforcePlayerSuccessionLaw { get; set; } = true;

        [SettingPropertyBool("{=BC_MCM_EnableCustomAdulthoodAge}Use Custom Adulthood Age", IsToggle = true, Order = 0, RequireRestart = true, HintText = "{=BC_MCM_CustomEducationToggle_Hint}Set custom ages for adulthood and education. Turn off to restore Bannerlord's ages. Restart to apply. Default: On.")]
        [SettingPropertyGroup(Childhood, GroupOrder = 7)]
        public bool EnableCustomAdulthoodAge { get; set; } = true;

        [SettingPropertyInteger("{=BC_MCM_AdulthoodAge}Adulthood Age", 16, C.CustomAdulthoodAgeMax, Order = 8, RequireRestart = true, HintText = "{=BC_MCM_AdulthoodAge_Hint}Age when heroes can rule, lead parties and marry. Matchmaking may wait longer. Restart to apply. Default: 16 years.")]
        [SettingPropertyGroup(Childhood, GroupOrder = 7)]
        public int AdulthoodAge { get; set; } = 16;

        [SettingPropertyInteger("{=BC_MCM_EducationAge1}Education Milestone 1 Age", 1, 15, Order = 10, RequireRestart = true, HintText = "{=BC_MCM_EducationAge1_Hint}Education ages adjust automatically to stay in order and below adulthood. Restart to apply. Default: 2 years.")]
        [SettingPropertyGroup(Childhood, GroupOrder = 7)]
        public int EducationAge1 { get => GetEducationAge(0); set => _educationAge1 = value; }
        private int _educationAge1 = 2;

        [SettingPropertyInteger("{=BC_MCM_EducationAge2}Education Milestone 2 Age", 2, 16, Order = 11, RequireRestart = true, HintText = "{=BC_MCM_EducationAge2_Hint}Education ages adjust automatically to stay in order and below adulthood. Restart to apply. Default: 5 years.")]
        [SettingPropertyGroup(Childhood, GroupOrder = 7)]
        public int EducationAge2 { get => GetEducationAge(1); set => _educationAge2 = value; }
        private int _educationAge2 = 5;

        [SettingPropertyInteger("{=BC_MCM_EducationAge3}Education Milestone 3 Age", 3, 17, Order = 12, RequireRestart = true, HintText = "{=BC_MCM_EducationAge3_Hint}Education ages adjust automatically to stay in order and below adulthood. Restart to apply. Default: 8 years.")]
        [SettingPropertyGroup(Childhood, GroupOrder = 7)]
        public int EducationAge3 { get => GetEducationAge(2); set => _educationAge3 = value; }
        private int _educationAge3 = 8;

        [SettingPropertyInteger("{=BC_MCM_EducationAge4}Education Milestone 4 Age", 4, 18, Order = 13, RequireRestart = true, HintText = "{=BC_MCM_EducationAge4_Hint}Education ages adjust automatically to stay in order and below adulthood. Restart to apply. Default: 10 years.")]
        [SettingPropertyGroup(Childhood, GroupOrder = 7)]
        public int EducationAge4 { get => GetEducationAge(3); set => _educationAge4 = value; }
        private int _educationAge4 = 10;

        [SettingPropertyInteger("{=BC_MCM_EducationAge5}Education Milestone 5 Age", 5, 19, Order = 14, RequireRestart = true, HintText = "{=BC_MCM_EducationAge5_Hint}Education ages adjust automatically to stay in order and below adulthood. Restart to apply. Default: 13 years.")]
        [SettingPropertyGroup(Childhood, GroupOrder = 7)]
        public int EducationAge5 { get => GetEducationAge(4); set => _educationAge5 = value; }
        private int _educationAge5 = 13;

        [SettingPropertyInteger("{=BC_MCM_EducationAge6}Education Milestone 6 Age", 6, 20, Order = 15, RequireRestart = true, HintText = "{=BC_MCM_EducationAge6_Hint}Education ages adjust automatically to stay in order and below adulthood. Restart to apply. Default: 15 years.")]
        [SettingPropertyGroup(Childhood, GroupOrder = 7)]
        public int EducationAge6 { get => GetEducationAge(5); set => _educationAge6 = value; }
        private int _educationAge6 = 15;

        internal int GetEducationAge(int stage) => EducationAgeSchedule.Normalize(AdulthoodAge,
            _educationAge1, _educationAge2, _educationAge3, _educationAge4, _educationAge5, _educationAge6)[stage];

        public bool EnableNpcPartitionSuccession
        {
            get => EnablePartitionSuccession;
            set => EnablePartitionSuccession = value;
        }

        [SettingPropertyInteger("{=BC_MCM_PartitionMainHeirFiefs}Main Heir Reserved Personal Holdings", 1, 10, Order = 10, RequireRestart = false, HintText = "{=BC_MCM_PartitionMainHeirFiefs_Hint}Baronies reserved for the main heir before dividing spare lands among cadet branches. Default: 1.")]
        [SettingPropertyGroup(Succession, GroupOrder = SuccessionGroupOrder)]
        public int PartitionSuccessionMainHeirReservedFiefs { get; set; } = C.PartitionSuccessionMainHeirReservedFiefs;

        [SettingPropertyInteger("{=BC_MCM_FeudalTitleMinimumChildren}Minimum Titles to Form Higher Title", 2, 5, Order = 20, RequireRestart = false, HintText = "{=BC_MCM_FeudalTitleMinimumChildren_Hint}How many adjoining titles of the same rank you need to form a higher title. Default: 2.")]
        [SettingPropertyGroup(Succession, GroupOrder = SuccessionGroupOrder)]
        public int FeudalTitleMinimumChildren { get; set; } = C.FeudalTitleMinimumChildren;

        [SettingPropertyFloatingInteger("{=BC_MCM_FeudalClaimFabricationDiscovery}Fabricated Claim Discovery Chance", 0f, 1f, "#0%", Order = 40, RequireRestart = false, HintText = "{=BC_MCM_FeudalClaimFabricationDiscovery_Hint}Risk at each stage of a forgery. Early failures delay the claim. Only the last can expose it. Default: 10%.")]
        [SettingPropertyGroup(Succession, GroupOrder = SuccessionGroupOrder)]
        public float FeudalClaimFabricationBaseDiscoveryChance { get; set; } = C.FeudalClaimFabricationBaseDiscoveryChance;

        [SettingPropertyBool("{=BC_MCM_EnableArmyRefusal}Enable Rebellious Army Refusal", Order = 0, RequireRestart = false, HintText = "{=BC_MCM_EnableArmyRefusal_Hint}Let hostile vassals and rebellious court factions refuse calls to arms. Default: On.")]
        [SettingPropertyGroup(ArmyLoyalty, GroupOrder = ArmyLoyaltyGroupOrder)]
        public bool EnableRebelliousArmyRefusal { get; set; } = true;

        [SettingPropertyFloatingInteger("{=BC_MCM_ArmyRefusalMood}Army Refusal Threshold", -100f, 0f, "0", Order = 10, RequireRestart = false, HintText = "{=BC_MCM_ArmyRefusalMood_Hint}Vassals refuse calls to arms if their relations or faction mood fall to this value or lower. Default: -60.")]
        [SettingPropertyGroup(ArmyLoyalty, GroupOrder = ArmyLoyaltyGroupOrder)]
        public float ArmyRefusalMoodThreshold { get; set; } = C.ArmyMoodFurious;

        [SettingPropertyBool("{=BC_MCM_EnableFeudalArmySummons}Restrict Army Calls to Vassals", Order = 20, RequireRestart = false, HintText = "{=BC_MCM_EnableFeudalArmySummons_Hint}Most lords can only call vassals and friends. Rulers, Marshals and rebel leaders are exempt. Default: On.")]
        [SettingPropertyGroup(ArmyLoyalty, GroupOrder = ArmyLoyaltyGroupOrder)]
        public bool EnableFeudalArmySummons { get; set; } = true;

        [SettingPropertyInteger("{=BC_MCM_ArmyPersonalFriendRelation}Personal Army Favor Relation", 0, 100, Order = 30, RequireRestart = false, HintText = "{=BC_MCM_ArmyPersonalFriendRelation_Hint}Relations needed for a lord outside your authority to answer a call to arms as a favor. Default: 60.")]
        [SettingPropertyGroup(ArmyLoyalty, GroupOrder = ArmyLoyaltyGroupOrder)]
        public int ArmyPersonalFriendRelationThreshold { get; set; } = C.ArmyPersonalFriendRelationThreshold;

        [SettingPropertyBool("{=BC_Orders_Setting}Army Commands", Order = 40, RequireRestart = false, HintText = "{=BC_Orders_SettingHint}As ruler or Marshal, spend influence to direct armies. Turning this off cancels orders without a refund. Default: On.")]
        [SettingPropertyGroup(ArmyLoyalty, GroupOrder = ArmyLoyaltyGroupOrder)]
        public bool EnableRoyalArmyCommands { get; set; } = true;

        [SettingPropertyInteger("{=BC_Rider_Cap}Maximum Messenger Travel (Days)", 0, 10, Order = 41, RequireRestart = false, HintText = "{=BC_Rider_Hint}At 0, orders, Marshal letters and succession news travel instantly. Busy commanders may need 3 extra days. Default: 3 days.")]
        [SettingPropertyGroup(ArmyLoyalty, GroupOrder = ArmyLoyaltyGroupOrder)]
        public int MessengerTravelDays { get; set; } = 3;

        [SettingPropertyBool("{=BC_MCM_EnableBellumMarriage}Enable Strategic Marriage Logic", Order = 0, RequireRestart = false, HintText = "{=BC_MCM_EnableBellumMarriage_Hint}Enable Bellum's matchmaking, courtship, retainer proposals, dowries and betrothals. Existing agreements stand. Default: On.")]
        [SettingPropertyGroup(Marriage, GroupOrder = MarriageGroupOrder)]
        public bool EnableBellumStrategicMarriageLogic { get; set; } = true;

        [SettingPropertyInteger("{=BC_MCM_MarriageAcceptance}Strategic Marriage Acceptance Threshold", C.MarriageAcceptanceSliderMin, C.MarriageAcceptanceSliderMax, Order = 10, RequireRestart = false, HintText = "{=BC_MCM_MarriageAcceptance_Hint}In person, houses offer worse terms below this score and refuse matches below 75% of it. Default: 95.")]
        [SettingPropertyGroup(Marriage, GroupOrder = MarriageGroupOrder)]
        public int MarriageAcceptanceThreshold { get; set; } = (int)C.MarriageStrategyMinimumScore;

        [SettingPropertyInteger("{=BC_MCM_MarriageCost}Marriage Cost Multiplier (%)", C.MarriageCostPercentMin, C.MarriageCostPercentMax, Order = 15, RequireRestart = false, HintText = "{=BC_MCM_MarriageCost_Hint}Scales new dowries and betrothal deposits for all houses. At 50%, both cost half as much. Default: 100%.")]
        [SettingPropertyGroup(Marriage, GroupOrder = MarriageGroupOrder)]
        public int MarriageCostPercent { get; set; } = C.MarriageCostPercentDefault;

        [SettingPropertyInteger("{=BC_MCM_MarriageTruceYears}Marriage Truce Duration (Years)", 0, C.MarriageTruceLifetimeSetting, Order = 16, RequireRestart = false, HintText = "{=BC_MCM_MarriageTruceYears_Hint}Stops new feuds between houses after marriage. 0 disables it. 100 lasts the whole alliance. Default: 5 years.")]
        [SettingPropertyGroup(Marriage, GroupOrder = MarriageGroupOrder)]
        public int MarriageTruceYears { get; set; } = C.MarriageTruceYearsDefault;

        private int _npcBetrothalMinimumAge = C.NpcBetrothalMinimumAgeDefault;

        [SettingPropertyInteger("{=BC_MCM_NpcBetrothalMinAge}Minimum NPC Betrothal Age", 0, C.CustomAdulthoodAgeMax - 1, Order = 18, RequireRestart = false, HintText = "{=BC_MCM_NpcBetrothalMinAge_Hint}Minimum age for new betrothals between other houses. Always below adulthood. 0 removes the limit. Default: 12 years.")]
        [SettingPropertyGroup(Marriage, GroupOrder = MarriageGroupOrder)]
        public int NpcBetrothalMinimumAge
        {
            get => BellumCivileOptions.ClampNpcBetrothalAge(_npcBetrothalMinimumAge,
                BellumCivileOptions.ResolveAdulthoodAge(EnableCustomAdulthoodAge, AdulthoodAge));
            set => _npcBetrothalMinimumAge = value;
        }

        [SettingPropertyInteger("{=BC_MCM_MarriageMaleMinAge}Male Minimum Marriage Age", 16, 80, Order = 20, RequireRestart = false, HintText = "{=BC_MCM_MarriageMaleMinAge_Hint}Youngest age for men in arranged matches, never below adulthood. Does not limit your own negotiations. Default: 25 years.")]
        [SettingPropertyGroup(Marriage, GroupOrder = MarriageGroupOrder)]
        public int MarriageMaleMinimumAge { get; set; } = C.MarriageMaleMinimumAge;

        [SettingPropertyInteger("{=BC_MCM_MarriageFemaleMinAge}Female Minimum Marriage Age", 16, 80, Order = 30, RequireRestart = false, HintText = "{=BC_MCM_MarriageFemaleMinAge_Hint}Youngest age for women in arranged matches, never below adulthood. Does not limit your own negotiations. Default: 25 years.")]
        [SettingPropertyGroup(Marriage, GroupOrder = MarriageGroupOrder)]
        public int MarriageFemaleMinimumAge { get; set; } = C.MarriageFemaleMinimumAge;

        [SettingPropertyInteger("{=BC_MCM_MarriageFemaleMaxAge}Female Maximum Marriage Age", 16, 80, Order = 40, RequireRestart = false, HintText = "{=BC_MCM_MarriageFemaleMaxAge_Hint}Oldest age for women in arranged matches. Does not affect fertility or your own negotiations. Default: 41 years.")]
        [SettingPropertyGroup(Marriage, GroupOrder = MarriageGroupOrder)]
        public int MarriageFemaleMaximumAge { get; set; } = C.MarriageFemaleMaximumAge;

        [SettingPropertyInteger("{=BC_MCM_DynamicMercenaryCompanyLimit}Maximum Dynamic Mercenary Companies", 0, 100, Order = 0, RequireRestart = false, HintText = "{=BC_MCM_DynamicMercenaryCompanyLimit_Hint}Caps new mercenary companies. 0 stops new ones without disbanding existing companies. Default: 10.")]
        [SettingPropertyGroup(Mercenaries, GroupOrder = MercenariesGroupOrder)]
        public int DynamicMercenaryCompanyLimit { get; set; } = C.DynamicMercenaryCompanyLimit;

        [SettingPropertyInteger("{=BC_MCM_DynamicMercenaryMaximumOfficers}Maximum Company Nobles", 1, 5, Order = 20, RequireRestart = false, HintText = "{=BC_MCM_DynamicMercenaryMaximumOfficers_Hint}How many adult nobles can leave their houses to join each company. Dependants do not count. Default: 3.")]
        [SettingPropertyGroup(Mercenaries, GroupOrder = MercenariesGroupOrder)]
        public int DynamicMercenaryMaximumOfficers { get; set; } = C.DynamicMercenaryMaximumOfficers;

        [SettingPropertyInteger("{=BC_MCM_DynamicMercenaryStartingTier}Starting Company Tier", 1, 4, Order = 30, RequireRestart = false, HintText = "{=BC_MCM_DynamicMercenaryStartingTier_Hint}Clan tier of new mercenary companies. Lower tiers can field fewer parties. Default: 2.")]
        [SettingPropertyGroup(Mercenaries, GroupOrder = MercenariesGroupOrder)]
        public int DynamicMercenaryStartingTier { get; set; } = C.DynamicMercenaryStartingTier;

        [SettingPropertyBool("{=BC_MCM_EnableDynamicRelationDrift}Enable Relationship Memory", Order = 0, RequireRestart = false, HintText = "{=BC_MCM_EnableDynamicRelationDrift_Hint}Nobles remember favors and grudges. See what shapes their opinions on their encyclopedia pages. Default: On.")]
        [SettingPropertyGroup(Relationships, GroupOrder = RelationshipsGroupOrder)]
        public bool EnableDynamicRelationDrift { get; set; } = true;

        [SettingPropertyBool("{=BC_CL_Option}Companion Loyalty", Order = 5, RequireRestart = false, HintText = "{=BC_CL_Hint}Inspired by Warband's companion system. Retainers may complain or leave with their families. Requires Relationship Memory. Default: On.")]
        [SettingPropertyGroup(Relationships, GroupOrder = RelationshipsGroupOrder)]
        public bool EnableCompanionLoyalty { get; set; } = true;

        [SettingPropertyBool("{=BC_Fire_Option}Companion Conversations", Order = 6, RequireRestart = false, HintText = "{=BC_Fire_Hint}Your companions may share confidences, tell local tales or ask a favor. Requires Companion Loyalty. Default: On.")]
        [SettingPropertyGroup(Relationships, GroupOrder = RelationshipsGroupOrder)]
        public bool EnableCompanionConversations { get; set; } = true;

        [SettingPropertyInteger("{=BC_Fire_Frequency}Companion Dialogue Frequency (%)", 25, 300, Order = 7, RequireRestart = false, HintText = "{=BC_Fire_Frequency_Hint}Higher values bring more complaints, praise, stories and requests. Requires Companion Loyalty. Default: 100%.")]
        [SettingPropertyGroup(Relationships, GroupOrder = RelationshipsGroupOrder)]
        public int CompanionDialogueFrequency { get; set; } = 100;

        [SettingPropertyFloatingInteger("{=BC_MCM_MemoryDuration}Memory Duration Multiplier", 0.25f, 5f, "0.00'x'", Order = 10, RequireRestart = false, HintText = "{=BC_MCM_MemoryDuration_Hint}How long favors and grudges affect relations. Also changes the time left on existing memories. Default: 1x.")]
        [SettingPropertyGroup(Relationships, GroupOrder = RelationshipsGroupOrder)]
        public float RelationMemoryDurationMultiplier { get; set; } = 1f;


        // Retained without an MCM attribute so old campaigns can migrate their configured drift speed exactly.
        public float DynamicRelationWeeklyDrift { get; set; } = C.DynamicRelationWeeklyDrift;

        [SettingPropertyDropdown("{=BC_MCM_Notifications}Bellum Civile Notifications", Order = 0, RequireRestart = false, HintText = "{=BC_MCM_Notifications_Hint}Choose which political news appears in chat. Personal messages always appear. Default: Local & Major Events.")]
        [SettingPropertyGroup(Notifications, GroupOrder = NotificationsGroupOrder)]
        public Dropdown<string> BellumCivileNotifications { get; set; } = new Dropdown<string>(new string[]
        {
            "{=BC_MCM_NotifDisabled}Disabled",
            "{=BC_MCM_NotifKingdomOnly}Local & Major Events",
            "{=BC_MCM_NotifGlobal}Global"
        }, selectedIndex: 1);

        [SettingPropertyDropdown("{=BC_News_Setting}News from the Realms", Order = 1, RequireRestart = false, HintText = "{=BC_News_Hint}Choose which changes of ruler reach you by messenger. Default: Own and Neighboring Realms.")]
        [SettingPropertyGroup(Notifications, GroupOrder = NotificationsGroupOrder)]
        public Dropdown<string> SuccessionNews { get; set; } = new Dropdown<string>(new string[]
        {
            "{=BC_MCM_NotifDisabled}Disabled",
            "{=BC_News_Home}Own Realm",
            "{=BC_News_Near}Own and Neighboring Realms",
            "{=BC_News_All}All Realms"
        }, selectedIndex: 2);

        [SettingPropertyButton("{=BC_MCM_CompatTraits}Traits of Calradia", Content = "{=BC_MCM_CompatDetails}Details", Order = 0, RequireRestart = false, HintText = CompatibilityReport.TraitsHint)]
        [SettingPropertyGroup(Compatibility, GroupOrder = CompatibilityGroupOrder)]
        public System.Action BellumCompatTraits { get => () => CompatibilityReport.Show(nameof(BellumCompatTraits)); set { } }

        [SettingPropertyButton("{=BC_MCM_CompatReligion}Religion mod", Content = "{=BC_MCM_CompatDetails}Details", Order = 10, RequireRestart = false, HintText = CompatibilityReport.ReligionHint)]
        [SettingPropertyGroup(Compatibility, GroupOrder = CompatibilityGroupOrder)]
        public System.Action BellumCompatReligion { get => () => CompatibilityReport.Show(nameof(BellumCompatReligion)); set { } }

        [SettingPropertyButton("{=BC_MCM_CompatHap}Harvest and Production", Content = "{=BC_MCM_CompatDetails}Details", Order = 20, RequireRestart = false, HintText = CompatibilityReport.HapHint)]
        [SettingPropertyGroup(Compatibility, GroupOrder = CompatibilityGroupOrder)]
        public System.Action BellumCompatHap { get => () => CompatibilityReport.Show(nameof(BellumCompatHap)); set { } }

        [SettingPropertyButton("{=BC_MCM_CompatDiplomacy}Diplomacy", Content = "{=BC_MCM_CompatDetails}Details", Order = 30, RequireRestart = false, HintText = CompatibilityReport.DiplomacyHint)]
        [SettingPropertyGroup(Compatibility, GroupOrder = CompatibilityGroupOrder)]
        public System.Action BellumCompatDiplomacy { get => () => CompatibilityReport.Show(nameof(BellumCompatDiplomacy)); set { } }

        [SettingPropertyButton("{=BC_MCM_CompatWanderers}Nobles and Wanderers in AI Parties", Content = "{=BC_MCM_CompatDetails}Details", Order = 40, RequireRestart = false, HintText = CompatibilityReport.WanderersHint)]
        [SettingPropertyGroup(Compatibility, GroupOrder = CompatibilityGroupOrder)]
        public System.Action BellumCompatWanderers { get => () => CompatibilityReport.Show(nameof(BellumCompatWanderers)); set { } }

        [SettingPropertyButton("{=BC_MCM_CompatReport}Supported mods", Content = "{=BC_MCM_CompatDetails}Details", Order = 50, RequireRestart = false, HintText = CompatibilityReport.ReportHint)]
        [SettingPropertyGroup(Compatibility, GroupOrder = CompatibilityGroupOrder)]
        public System.Action BellumCompatReport { get => () => CompatibilityReport.Show(nameof(BellumCompatReport)); set { } }

        [SettingPropertyBool("{=BC_MCM_ShowDebug}Show Debug Messages In Game", Order = 0, RequireRestart = false, HintText = "{=BC_MCM_ShowDebug_Hint}Show extra messages in chat to help investigate problems with Bellum. Default: Off.")]
        [SettingPropertyGroup(Debugging, GroupOrder = DebuggingGroupOrder)]
        public bool ShowDebugMessagesInGame { get; set; } = false;
    }
}
