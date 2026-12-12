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
        private const string Relationships = "{=BC_MCM_Group_Relationships}Relationships";
        private const string Economy = "{=BC_MCM_Group_Economy}Political Economy";
        private const string Notifications = "{=BC_MCM_Group_Notifications}Notifications";
        private const string Debugging = "{=BC_MCM_Group_Debugging}Debugging";

        private const int InternalInstabilityGroupOrder = 150;
        private const int CourtPoliticsGroupOrder = 200;
        private const int WarGroupOrder = 300;
        private const int EconomyGroupOrder = 400;
        private const int WarAftermathGroupOrder = 500;
        private const int FeudalTitlesGroupOrder = 50;
        private const int SuccessionGroupOrder = 600;
        private const int ArmyLoyaltyGroupOrder = 700;
        private const int MarriageGroupOrder = 650;
        private const int MercenariesGroupOrder = 850;
        private const int RelationshipsGroupOrder = 900;
        private const int NotificationsGroupOrder = 1000;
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
            }
            catch (System.Exception ex) { BellumCivileLogger.Log("Defensive pact settings update failed: " + ex); }
        }

        [SettingPropertyDropdown("{=BC_MCM_TitleStylePreset}Title Terminology Preset", Order = 0, RequireRestart = true, HintText = "{=BC_MCM_TitleStylePreset_Hint}Selects the cultural rank and landed-title terminology loaded from bellum_title_styles_*.xml. The selected preset is applied after the main hierarchy file, while compatibility patches still apply last. Additional preset files are discovered when the game starts. Default: Anglicized.")]
        [SettingPropertyGroup(FeudalTitles, GroupOrder = FeudalTitlesGroupOrder)]
        public Dropdown<string> TitleStylePreset { get; set; } = FeudalTitleStylePresetCatalog.CreateDropdown();

        [SettingPropertyDropdown("{=BC_MCM_RealmNameDisplay}Realm Name Display", Order = 10, RequireRestart = false, HintText = "{=BC_MCM_RealmNameDisplay_Hint}Native keeps the original realm names. Realm Identity combines the current sovereign rank with the realm's established name, using bellum_realm_names.xml for configured realms. Sovereign Title uses the current sovereign title's territorial name and rank. Cultural terminology applies to both Bellum modes. Temporary rebellion and feud names remain unchanged. Default values: Bellum: Sovereign Title; Vanilla: Native.")]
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

        [SettingPropertyBool("{=BC_MCM_EnableWarPeaceLogicRevamp}Enable War & Peace Logic Revamp", Order = 0, RequireRestart = false, HintText = "{=BC_MCM_EnableWarPeaceLogicRevamp_Hint}When enabled, Bellum uses its War Will, target-ranking, War Score, and peace-parley systems to control war and peace politics. Disable this to return war and peace proposals and vote support to vanilla Bannerlord. Default: On.")]
        [SettingPropertyGroup(War, GroupOrder = WarGroupOrder)]
        public bool EnableWarPeaceLogicRevamp { get; set; } = true;

        [SettingPropertyBool("{=BC_MCM_EnableWarScoreMapWidget}Enable Campaign Map War Score Widget", Order = 2, RequireRestart = false, HintText = "{=BC_MCM_EnableWarScoreMapWidget_Hint}Shows every active conflict involving the player's current realm at the top-right of the campaign map, using the opposing realm's banner and Bellum War Score. This includes foreign wars, civil wars, and claim feuds in which the player is a participant. Requires the War & Peace Logic Revamp. Default: On.")]
        [SettingPropertyGroup(War, GroupOrder = WarGroupOrder)]
        public bool EnableWarScoreMapWidget { get; set; } = true;

        [SettingPropertyBool("{=BC_MCM_EnableClientStateMapWidget}Enable Campaign Map Client State Widget", Order = 3, RequireRestart = false, HintText = "{=BC_MCM_EnableClientStateMapWidget_Hint}When the player rules a suzerain realm, shows its client kingdoms at the top-left of the campaign map with their current Liberty Desire. Requires the War & Peace Logic Revamp. Default: On.")]
        [SettingPropertyGroup(War, GroupOrder = WarGroupOrder)]
        public bool EnableClientStateMapWidget { get; set; } = true;

        [SettingPropertyInteger("{=BC_MCM_WarDurationReluctance}Early-War Reluctance (Strength and Days)", 1, 500, Order = 5, RequireRestart = false, HintText = "{=BC_MCM_WarDurationReluctance_Hint}Sets both the initial peace-utility penalty and its duration: 50 starts at -50 and decays by one point daily to zero on day 50. Increasing makes resistance stronger and longer; decreasing makes it weaker and shorter. Enthusiasm below 10 proportionally softens the penalty. After this period, enthusiasm below 10 grants +30 peace support. In civil wars and private feuds, a side at zero enthusiasm can then concede to an opponent with at least 40 War Score. This never blocks peace proposals. Bellum default: 50 strength/days.")]
        [SettingPropertyGroup(War, GroupOrder = WarGroupOrder)]
        public int WarDurationReluctanceDays { get; set; } = C.WarPeaceDurationReluctanceDays;

        [SettingPropertyInteger("{=BC_MCM_MinimumPeaceBeforeRenewedWar}Minimum Peace Before Renewed War", 0, 500, Order = 6, RequireRestart = false, HintText = "{=BC_MCM_MinimumPeaceBeforeRenewedWar_Hint}Minimum number of days two realms must remain at peace before Bellum's AI will consider another offensive against the same realm. A value of 0 disables this waiting period. Client liberation wars remain exempt. Default: 20.")]
        [SettingPropertyGroup(War, GroupOrder = WarGroupOrder)]
        public int MinimumPeaceBeforeRenewedWarDays { get; set; } = C.WarPeaceRevampRecentPeaceBlockDays;

        [SettingPropertyInteger("{=BC_MCM_HostageMinimumDuration}Minimum Hostage Pact Duration (Days)", 10, 1000, Order = 7, RequireRestart = false, HintText = "{=BC_MCM_HostageMinimumDuration_Hint}Minimum and starting duration for new hostage pacts, rounded up to the next ten days. Increasing makes new pacts start longer; decreasing makes them start shorter. NPC rulers negotiate from this baseline. Each extra ten days costs 1 War Score; council duration penalties and recovery benefits count only time beyond the saved baseline. Existing pacts and pending negotiations retain their recorded rules, prices and durations. Bellum default: 50 days.")]
        [SettingPropertyGroup(War, GroupOrder = WarGroupOrder)]
        public int HostagePactMinimumDurationDays { get; set; } = HostagePactRules.DefaultDurationDays;

        [SettingPropertyBool("{=BC_MCM_EnableDefensivePacts}Enable Defensive Pacts", Order = 8, RequireRestart = false, HintText = "{=BC_MCM_EnableDefensivePacts_Hint}Enables threat accumulation and defensive pacts against threatening realms. When disabled, no new threat is gained and pacts do not form or answer new attacks. Existing threat and pacts are preserved; threat continues to decay and pacts are checked when re-enabled. Pending votes may be cancelled. Requires the War & Peace Logic Revamp. Bellum default: On.")]
        [SettingPropertyGroup(War, GroupOrder = WarGroupOrder)]
        public bool EnableDefensivePacts { get; set; } = true;

        [SettingPropertyInteger("{=BC_MCM_TreatyThreatGain}Treaty Threat Gain Multiplier (%)", 0, 200, Order = 9, RequireRestart = false, HintText = "{=BC_MCM_TreatyThreatGain_Hint}Scales threat gained from peace treaty terms. Increasing makes defensive pacts against expanding realms more likely; decreasing makes them less likely. At 0%, treaties generate no new threat. Threat lost by conceding territory and threat from other actions are unchanged. The existing maximum gain of 50 threat per treaty still applies. Changes affect new treaty settlements, not already committed settlements. Bellum default: 100%.")]
        [SettingPropertyGroup(War, GroupOrder = WarGroupOrder)]
        public int TreatyThreatGainPercent { get; set; } = 100;

        [SettingPropertyFloatingInteger("{=BC_MCM_DefensivePactThreatDecay}Weekly Threat Decay", 0f, 10f, "0.00", Order = 10, RequireRestart = false, HintText = "{=BC_MCM_DefensivePactThreatDecay_Hint}Base threat lost every seven campaign days before realm size and council effects. Increasing makes threat fall faster and defensive pacts less likely; decreasing makes threat last longer. Zero disables base decay. Bellum default: 1 threat per seven days.")]
        [SettingPropertyGroup(War, GroupOrder = WarGroupOrder)]
        public float DefensivePactWeeklyThreatDecay { get; set; } = 1f;

        [SettingPropertyInteger("{=BC_MCM_TreatyReparationsPerWarScore}Reparations per War Score", 0, 100000, Order = 11, RequireRestart = false, HintText = "{=BC_MCM_TreatyReparationsPerWarScore_Hint}Denars paid as immediate reparations for each War Score spent on the treaty term. A value of 0 disables reparations. Default: 5,000 denars per War Score.")]
        [SettingPropertyGroup(War, GroupOrder = WarGroupOrder)]
        public int TreatyReparationsGoldPerWarScore { get; set; } = C.TreatyReparationsGoldPerWarScore;

        [SettingPropertyInteger("{=BC_MCM_TreatyTributePerWarScore}Daily Tribute per War Score", 0, 100000, Order = 20, RequireRestart = false, HintText = "{=BC_MCM_TreatyTributePerWarScore_Hint}Denars paid each day for 100 days for every War Score spent on the treaty term. A value of 0 disables tribute. Default: 250 denars per day per War Score.")]
        [SettingPropertyGroup(War, GroupOrder = WarGroupOrder)]
        public int TreatyDailyTributePerWarScore { get; set; } = C.TreatyDailyTributePerWarScore;

        [SettingPropertyFloatingInteger("{=BC_MCM_RetainedPrisonerDungeonEscape}Retained Prisoner Dungeon Escape Chance", 0f, 25f, "0.00", Order = 30, RequireRestart = false, HintText = "{=BC_MCM_RetainedPrisonerDungeonEscape_Hint}Base daily escape chance for nobles retained after a Bellum peace treaty, in a settlement dungeon or a party staying in a settlement. The vanilla 50% player-captor reduction and relevant perks still apply. Vanilla normally releases nobles at peace. Default values: Bellum: 1%; Vanilla: 4% before modifiers.")]
        [SettingPropertyGroup(War, GroupOrder = WarGroupOrder)]
        public float RetainedPrisonerDungeonEscapeChancePercent { get; set; } = C.RetainedPrisonerDungeonEscapeChancePercent;

        [SettingPropertyFloatingInteger("{=BC_MCM_RetainedPrisonerMobileEscape}Retained Prisoner Mobile Escape Chance", 0f, 25f, "0.00", Order = 40, RequireRestart = false, HintText = "{=BC_MCM_RetainedPrisonerMobileEscape_Hint}Base daily escape chance for nobles retained after a Bellum peace treaty, in a travelling party. The vanilla 50% player-captor reduction and relevant perks still apply. Vanilla normally releases nobles at peace. Default values: Bellum: 3%; Vanilla: 8-20% depending on healthy party members, before modifiers.")]
        [SettingPropertyGroup(War, GroupOrder = WarGroupOrder)]
        public float RetainedPrisonerMobileEscapeChancePercent { get; set; } = C.RetainedPrisonerMobileEscapeChancePercent;

        [SettingPropertyBool("{=BC_MCM_EnableNpcSubterfuge}Enable NPC Subterfuge Missions", Order = 10, RequireRestart = false, HintText = "{=BC_MCM_EnableNpcSubterfuge_Hint}When enabled, AI rulers can spend gold on covert subterfuge against neighboring realms and active rebellions. Player subterfuge missions remain available either way. Default: On.")]
        [SettingPropertyGroup(CourtPolitics, GroupOrder = CourtPoliticsGroupOrder)]
        public bool EnableNpcSubterfugeMissions { get; set; } = true;

        [SettingPropertyDropdown("{=BC_MCM_InstabilityPreset}Instability Preset to Apply", Order = -20, RequireRestart = false, HintText = "{=BC_MCM_InstabilityPreset_Hint}Standard uses Bellum's normal instability values. Reduced makes new internal conflicts less likely; Increased makes them more likely. Selection alone changes nothing: use Apply Instability Preset. This is a template, not an active difficulty mode; sliders remain individually editable. Bellum default: Standard.")]
        [SettingPropertyGroup(InternalInstability, GroupOrder = InternalInstabilityGroupOrder)]
        public Dropdown<string> InstabilityPreset { get; set; } = new Dropdown<string>(new[]
        {
            "{=BC_MCM_InstabilityStandard}Standard",
            "{=BC_MCM_InstabilityReduced}Reduced Instability",
            "{=BC_MCM_InstabilityIncreased}Increased Instability"
        }, 0);

        [SettingPropertyButton("{=BC_MCM_ApplyInstabilityPreset}Apply Instability Preset", Content = "{=BC_MCM_Apply}Apply", Order = -10, RequireRestart = false, HintText = "{=BC_MCM_ApplyInstabilityPreset_Hint}Updates only the ten Internal Instability sliders to the selected preset. Other settings and saved conflict assessments are unchanged. Sliders remain editable afterward; Done saves and Cancel discards the changes. Standard restores Bellum defaults for these ten sliders only. Bellum default: Standard.")]
        [SettingPropertyGroup(InternalInstability, GroupOrder = InternalInstabilityGroupOrder)]
        public System.Action ApplyInstabilityPreset
        {
            // MCM requires a setter. The UI patch applies through slider VMs so Save/Cancel track every edit.
            get => InternalInstabilityPresets.ShowUnavailable;
            set { }
        }

        [SettingPropertyInteger("{=BC_MCM_RebellionThreshold}Rebellious Intent Threshold", 50, 1000, Order = 0, RequireRestart = false, HintText = "{=BC_MCM_RebellionThreshold_Hint}Intent needed to form or join a rebel conspiracy. Increasing this value reduces conspiracy instability; decreasing it increases instability. Existing leaders disband and members reconsider below half this threshold. Does not control court coalitions, heir challenges, election disputes or private feuds. Bellum default: 100.")]
        [SettingPropertyGroup(InternalInstability, GroupOrder = InternalInstabilityGroupOrder)]
        public int RebellionThreshold { get; set; } = (int)C.RebelliousIntentThreshold;

        [SettingPropertyInteger("{=BC_MCM_CourtCrisisMood}AI Court Crisis Mood Threshold", -100, -25, Order = 10, RequireRestart = false, HintText = "{=BC_MCM_CourtCrisisMood_Hint}Court faction mood at or below which an AI faction may replace its ordinary agenda with a coalition challenge. Increasing the number toward zero increases instability; decreasing it toward -100 reduces instability. Emergency challenges at -100 use the separate per-term chance. Player choices and existing crises are unchanged. Bellum default: -60.")]
        [SettingPropertyGroup(InternalInstability, GroupOrder = InternalInstabilityGroupOrder)]
        public int CourtCrisisMoodThreshold { get; set; } = -60;

        [SettingPropertyInteger("{=BC_MCM_CourtChallengeChance}AI Court Challenge Chance per Term (%)", 0, 100, Order = 20, RequireRestart = false, HintText = "{=BC_MCM_CourtChallengeChance_Hint}Chance for an AI court faction to begin a new coalition challenge during a court term, shared by ordinary and -100 emergency routes. Increasing increases coalition instability; decreasing reduces it. Zero prevents new automatic challenges. The result is saved until the realm's scheduled next term, even after a settings change or reload. Term length therefore affects retry frequency. Player choices, announced crises and military requirements are unchanged. Bellum default: 100%.")]
        [SettingPropertyGroup(InternalInstability, GroupOrder = InternalInstabilityGroupOrder)]
        public int CourtChallengeChancePercent { get; set; } = 100;

        [SettingPropertyInteger("{=BC_MCM_HeirChallengeLoyalty}AI Heir Challenge Loyalty Threshold", 0, 50, Order = 30, RequireRestart = false, HintText = "{=BC_MCM_HeirChallengeLoyalty_Hint}Lawful heirs with loyalty below this value may initiate a hereditary succession challenge. Increasing increases heir instability; decreasing reduces it. Zero prevents new automatic heir challenges. Player challenges, existing appeals, military requirements and cooldowns are unchanged. Bellum default: 25.")]
        [SettingPropertyGroup(InternalInstability, GroupOrder = InternalInstabilityGroupOrder)]
        public int HeirChallengeLoyaltyThreshold { get; set; } = 25;

        [SettingPropertyInteger("{=BC_MCM_ElectionChallengeChance}AI Election Challenge Chance Multiplier (%)", 0, 200, Order = 40, RequireRestart = false, HintText = "{=BC_MCM_ElectionChallengeChance_Hint}Scales each losing AI candidate's existing chance to contest an election, capped at 100% probability. Increasing increases election instability; decreasing reduces it. Zero prevents automatic challenges for new election snapshots. Player choices, saved election assessments and decisions, and military requirements are unchanged. Bellum default: 100% (original chance).")]
        [SettingPropertyGroup(InternalInstability, GroupOrder = InternalInstabilityGroupOrder)]
        public int ElectionChallengeChancePercent { get; set; } = 100;

        [SettingPropertyInteger("{=BC_MCM_ClaimFeudThreshold}AI Private Feud Initiation Threshold", 25, 150, Order = 50, RequireRestart = false, HintText = "{=BC_MCM_ClaimFeudThreshold_Hint}Minimum claim and motivation score for an AI clan to begin or reactivate private feud agitation. Increasing reduces private feud instability; decreasing increases it. This is a threshold, not a percentage. Player claims, existing feuds, pressure growth and the political review schedule are unchanged. Bellum default: 65.")]
        [SettingPropertyGroup(InternalInstability, GroupOrder = InternalInstabilityGroupOrder)]
        public int ClaimFeudStartThreshold { get; set; } = (int)C.ClaimFeudStartThreshold;

        [SettingPropertyInteger("{=BC_MCM_ClaimedRevocationChance}AI Claimed-Title Revocation Chance Multiplier (%)", 0, 200, Order = 60, RequireRestart = false, HintText = "{=BC_MCM_ClaimedRevocationChance_Hint}Scales the chance that an eligible AI lord demands a claimed title back from its holder. Increasing increases opportunities for revocation conflicts; decreasing reduces them. Zero prevents new automatic claimed-title demands. Acceptance can still avoid war. Player demands, existing cases and other revocation systems are unchanged. Bellum default: 100% (original chance).")]
        [SettingPropertyGroup(InternalInstability, GroupOrder = InternalInstabilityGroupOrder)]
        public int ClaimedRevocationChancePercent { get; set; } = 100;

        [SettingPropertyInteger("{=BC_MCM_TreasonResistanceChance}AI Spontaneous Expulsion Resistance Multiplier (%)", 0, 200, Order = 70, RequireRestart = false, HintText = "{=BC_MCM_TreasonResistanceChance_Hint}Scales an expelled AI lord's chance to start a new rebellion against the judgment, after personality and backing checks. Increasing increases expulsion-related instability; decreasing reduces it. Zero prevents spontaneous resistance, but existing conspiracy leaders can still defy expulsion. Does not change indictment frequency, ongoing rebellions or player choices. Bellum default: 100% (original chance).")]
        [SettingPropertyGroup(InternalInstability, GroupOrder = InternalInstabilityGroupOrder)]
        public int TreasonResistanceChancePercent { get; set; } = 100;

        [SettingPropertyInteger("{=BC_MCM_ClientLiberationWillingness}AI Client Liberation Willingness Threshold", 0, 100, Order = 80, RequireRestart = false, HintText = "{=BC_MCM_ClientLiberationWillingness_Hint}War Will plus liberation resolve required for AI liberation proposals and Crown preparations. Increasing reduces client liberation instability; decreasing increases it. Zero removes only this willingness check, not liberty desire, power, influence, cooldown or voting requirements. Player actions, existing proposals and foreign-war thresholds are unchanged. Bellum default: 75.")]
        [SettingPropertyGroup(InternalInstability, GroupOrder = InternalInstabilityGroupOrder)]
        public int ClientLiberationWillingnessThreshold { get; set; } = (int)C.WarPeaceRevampWarProposalThreshold;

        [SettingPropertyInteger("{=BC_MCM_CivilWarGrace}Post-Civil-War Grace Period (Years)", 0, 5, Order = 90, RequireRestart = false, HintText = "{=BC_MCM_CivilWarGrace_Hint}Realm-wide recovery after a civil war against the crown ends. Increasing reduces instability by delaying new rebellions; decreasing increases instability by shortening the delay. Zero disables new postwar grace periods. The duration is recorded when settlement begins; existing periods are unchanged. Applies to player and AI rebellions, including court coalitions and succession disputes. Private feuds, Enforce Peace, committed armed challenges and resistance to treason judgments are unaffected. Personal challenge cooldowns remain separate. New campaigns also receive one initial year of pacification, independently of this setting. Bellum default: 2 years.")]
        [SettingPropertyGroup(InternalInstability, GroupOrder = InternalInstabilityGroupOrder)]
        public int CivilWarGraceYears { get; set; } = 2;

        [SettingPropertyFloatingInteger("{=BC_MCM_CourtTerm}Court Term Length (Years)", 0.25f, 4f, "0.00", Order = 20, RequireRestart = false, HintText = "{=BC_MCM_CourtTerm_Hint}Time between public court agendas. Changes apply to the next term, not announced sessions or existing policy reconsideration dates. Default: 1 year.")]
        [SettingPropertyGroup(CourtPolitics, GroupOrder = CourtPoliticsGroupOrder)]
        public float CourtTermYears { get; set; } = 1f;



        [SettingPropertyInteger("{=BC_MCM_DeliberationDays}Political Deliberation Days", 0, 30, Order = 40, RequireRestart = false, HintText = "{=BC_MCM_DeliberationDays_Hint}Days of deliberation before Bellum submits policy, fief, and expulsion votes. The separate vanilla decision response window is 48 hours. Default values: Bellum: 5 days; Vanilla: no added deliberation period.")]
        [SettingPropertyGroup(CourtPolitics, GroupOrder = CourtPoliticsGroupOrder)]
        public int PoliticalDeliberationDays { get; set; } = C.PolicyDeliberationDays;

        [SettingPropertyFloatingInteger("{=BC_MCM_BribeMultiplier}Political Bribe Cost Multiplier", 0f, 5f, "0.00", Order = 0, RequireRestart = false, HintText = "{=BC_MCM_BribeMultiplier_Hint}Multiplier applied to Bellum Civile policy, fief, and expulsion vote bribe costs. Default: 1.")]
        [SettingPropertyGroup(Economy, GroupOrder = EconomyGroupOrder)]
        public float PoliticalBribeCostMultiplier { get; set; } = 1f;

        [SettingPropertyFloatingInteger("{=BC_MCM_PostWarExecution}Post-War Execution Chance", 0f, 1f, "#0%", Order = 0, RequireRestart = false, HintText = "{=BC_MCM_PostWarExecution_Hint}Base chance that a defeated clan leader is executed during post-war tribunal logic. Default: 10%. If execution fails, confiscation is checked next; if both fail, the clan is pardoned.")]
        [SettingPropertyGroup(WarAftermath, GroupOrder = WarAftermathGroupOrder)]
        public float PostWarExecutionBase { get; set; } = C.PostWarExecutionBase;

        [SettingPropertyFloatingInteger("{=BC_MCM_PostWarConfiscation}Post-War Confiscation Chance", 0f, 1f, "#0%", Order = 10, RequireRestart = false, HintText = "{=BC_MCM_PostWarConfiscation_Hint}Base chance of confiscating one title from a defeated landed clan spared execution. The highest eligible title is taken first. Sovereign titles are exempt. Default: 20%.")]
        [SettingPropertyGroup(WarAftermath, GroupOrder = WarAftermathGroupOrder)]
        public float PostWarConfiscationBase { get; set; } = C.PostWarConfiscationBase;

        [SettingPropertyBool("{=BC_MCM_EnableAutomaticTreasonIndictments}Enable Indictments of Treason", Order = 20, RequireRestart = false, HintText = "{=BC_MCM_TermTreason_Hint}Enables new automatic Crown treason agendas from -60 relations and scheduled royal decree cases at -100. Turning this off does not cancel existing agendas or deferred decree cases, or change their saved dates. Existing proceedings remain subject to normal validity checks. Manual player nominations remain available. Default: On.")]
        [SettingPropertyGroup(WarAftermath, GroupOrder = WarAftermathGroupOrder)]
        public bool EnableAutomaticTreasonIndictments { get; set; } = true;

        [SettingPropertyBool("{=BC_MCM_EnablePartitionSuccession}Enable Partition Succession", Order = 0, RequireRestart = false, HintText = "{=BC_MCM_EnablePartitionSuccession_Hint}When enabled, large noble clans, including the player clan, can split spare inherited fiefs into cadet branches after clan succession. Default: On.")]
        [SettingPropertyGroup(Succession, GroupOrder = SuccessionGroupOrder)]
        public bool EnablePartitionSuccession { get; set; } = true;

        [SettingPropertyBool("{=BC_MCM_AllowNewRegencies}Allow New Regencies", Order = 3, RequireRestart = false, HintText = "{=BC_MCM_AllowNewRegencies_Hint}Allows new regencies and replacement regents for underage heirs, including the player clan. When disabled, existing regencies continue until adulthood or the regent's death or departure, but no new regent is appointed. Without an eligible adult successor, clans may become extinct and the player's campaign may end. Crown succession falls back to an eligible successor or an emergency election. Other succession laws and adulthood settings remain unchanged. Default values: Bellum: On; Vanilla: no minor-heir regency protection.")]
        [SettingPropertyGroup(Succession, GroupOrder = SuccessionGroupOrder)]
        public bool AllowNewRegencies { get; set; } = true;

        [SettingPropertyBool("{=BC_MCM_EnforcePlayerSuccessionLaw}Respect Succession Law When Choosing Heir", Order = 5, RequireRestart = false, HintText = "{=BC_MCM_EnforcePlayerSuccessionLaw_Hint}When enabled, the playable heir selected after your character's death must follow your house's current gender and succession laws. Disable this to retain vanilla free heir selection without changing succession elsewhere. Default: On.")]
        [SettingPropertyGroup(Succession, GroupOrder = SuccessionGroupOrder)]
        public bool EnforcePlayerSuccessionLaw { get; set; } = true;

        [SettingPropertyBool("{=BC_MCM_EnableCustomAdulthoodAge}Use Custom Adulthood Age", IsToggle = true, Order = 0, RequireRestart = true, HintText = "{=BC_MCM_CustomEducationToggle_Hint}Customize adulthood and the six childhood education ages. When disabled, vanilla adulthood and education ages are restored. Requires a restart. Default: On.")]
        [SettingPropertyGroup(Childhood, GroupOrder = 7)]
        public bool EnableCustomAdulthoodAge { get; set; } = true;

        [SettingPropertyInteger("{=BC_MCM_AdulthoodAge}Adulthood Age", 16, C.CustomAdulthoodAgeMax, Order = 8, RequireRestart = true, HintText = "{=BC_MCM_AdulthoodAge_Hint}Global age at which heroes become adults, can leave regency, lead clans and parties, and become eligible for marriage. Used only when custom adulthood is enabled. Bellum's strategic matchmaking also applies its separate marriage age settings. Default values: Bellum: 16 years; Vanilla: 18 years.")]
        [SettingPropertyGroup(Childhood, GroupOrder = 7)]
        public int AdulthoodAge { get; set; } = 16;

        [SettingPropertyInteger("{=BC_MCM_EducationAge1}Education Milestone 1 Age", 1, 15, Order = 10, RequireRestart = true, HintText = "{=BC_MCM_EducationAge1_Hint}Age for childhood education stage 1. Ages are kept in increasing order and below adulthood; conflicting values are adjusted automatically. Choices and rewards remain unchanged. Requires a restart. Default values: Bellum: 2 years; Vanilla: 2 years.")]
        [SettingPropertyGroup(Childhood, GroupOrder = 7)]
        public int EducationAge1 { get => GetEducationAge(0); set => _educationAge1 = value; }
        private int _educationAge1 = 2;

        [SettingPropertyInteger("{=BC_MCM_EducationAge2}Education Milestone 2 Age", 2, 16, Order = 11, RequireRestart = true, HintText = "{=BC_MCM_EducationAge2_Hint}Age for childhood education stage 2. Ages are kept in increasing order and below adulthood; conflicting values are adjusted automatically. Choices and rewards remain unchanged. Requires a restart. Default values: Bellum: 5 years; Vanilla: 5 years.")]
        [SettingPropertyGroup(Childhood, GroupOrder = 7)]
        public int EducationAge2 { get => GetEducationAge(1); set => _educationAge2 = value; }
        private int _educationAge2 = 5;

        [SettingPropertyInteger("{=BC_MCM_EducationAge3}Education Milestone 3 Age", 3, 17, Order = 12, RequireRestart = true, HintText = "{=BC_MCM_EducationAge3_Hint}Age for childhood education stage 3. Ages are kept in increasing order and below adulthood; conflicting values are adjusted automatically. Choices and rewards remain unchanged. Requires a restart. Default values: Bellum: 8 years; Vanilla: 8 years.")]
        [SettingPropertyGroup(Childhood, GroupOrder = 7)]
        public int EducationAge3 { get => GetEducationAge(2); set => _educationAge3 = value; }
        private int _educationAge3 = 8;

        [SettingPropertyInteger("{=BC_MCM_EducationAge4}Education Milestone 4 Age", 4, 18, Order = 13, RequireRestart = true, HintText = "{=BC_MCM_EducationAge4_Hint}Age for childhood education stage 4. Ages are kept in increasing order and below adulthood; conflicting values are adjusted automatically. Choices and rewards remain unchanged. Requires a restart. Default values: Bellum: 10 years; Vanilla: 11 years.")]
        [SettingPropertyGroup(Childhood, GroupOrder = 7)]
        public int EducationAge4 { get => GetEducationAge(3); set => _educationAge4 = value; }
        private int _educationAge4 = 10;

        [SettingPropertyInteger("{=BC_MCM_EducationAge5}Education Milestone 5 Age", 5, 19, Order = 14, RequireRestart = true, HintText = "{=BC_MCM_EducationAge5_Hint}Age for childhood education stage 5. Ages are kept in increasing order and below adulthood; conflicting values are adjusted automatically. Choices and rewards remain unchanged. Requires a restart. Default values: Bellum: 13 years; Vanilla: 14 years.")]
        [SettingPropertyGroup(Childhood, GroupOrder = 7)]
        public int EducationAge5 { get => GetEducationAge(4); set => _educationAge5 = value; }
        private int _educationAge5 = 13;

        [SettingPropertyInteger("{=BC_MCM_EducationAge6}Education Milestone 6 Age", 6, 20, Order = 15, RequireRestart = true, HintText = "{=BC_MCM_EducationAge6_Hint}Age for childhood education stage 6. Ages are kept in increasing order and below adulthood; conflicting values are adjusted automatically. Choices and rewards remain unchanged. Requires a restart. Default values: Bellum: 15 years; Vanilla: 16 years.")]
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

        [SettingPropertyInteger("{=BC_MCM_PartitionMainHeirFiefs}Main Heir Reserved Personal Holdings", 1, 10, Order = 10, RequireRestart = false, HintText = "{=BC_MCM_PartitionMainHeirFiefs_Hint}Number of personal barony-level holdings the main heir keeps after the primary title chain is preserved. Spare title packages and fiefs can split into cadet branches. Default: 1.")]
        [SettingPropertyGroup(Succession, GroupOrder = SuccessionGroupOrder)]
        public int PartitionSuccessionMainHeirReservedFiefs { get; set; } = C.PartitionSuccessionMainHeirReservedFiefs;

        [SettingPropertyInteger("{=BC_MCM_FeudalTitleMinimumChildren}Minimum Titles to Form Higher Title", 2, 5, Order = 20, RequireRestart = false, HintText = "{=BC_MCM_FeudalTitleMinimumChildren_Hint}Minimum number of contiguous same-rank titles needed to form a higher title. Lower values create denser title hierarchies that better fit Calradia's map density. Default: 2.")]
        [SettingPropertyGroup(Succession, GroupOrder = SuccessionGroupOrder)]
        public int FeudalTitleMinimumChildren { get; set; } = C.FeudalTitleMinimumChildren;

        [SettingPropertyInteger("{=BC_MCM_FeudalClaimFabricationYears}Claim Fabrication Baseline Years", 1, 10, Order = 30, RequireRestart = false, HintText = "{=BC_MCM_FeudalClaimFabricationYears_Hint}Baseline number of in-game years required to fabricate a claim before the fabricator's Stewardship, Roguery, and personality traits modify progress. Default: 3 years.")]
        [SettingPropertyGroup(Succession, GroupOrder = SuccessionGroupOrder)]
        public int FeudalClaimFabricationBaseYears { get; set; } = (int)C.FeudalClaimFabricationBaseYears;

        [SettingPropertyFloatingInteger("{=BC_MCM_FeudalClaimFabricationDiscovery}Fabricated Claim Discovery Chance", 0f, 1f, "#0%", Order = 40, RequireRestart = false, HintText = "{=BC_MCM_FeudalClaimFabricationDiscovery_Hint}Base risk at each milestone before skills and council modifiers. Early failures cause recoverable setbacks; only the final failure exposes the forgery. Default: 10%.")]
        [SettingPropertyGroup(Succession, GroupOrder = SuccessionGroupOrder)]
        public float FeudalClaimFabricationBaseDiscoveryChance { get; set; } = C.FeudalClaimFabricationBaseDiscoveryChance;

        [SettingPropertyBool("{=BC_MCM_EnableArmyRefusal}Enable Rebellious Army Refusal", Order = 0, RequireRestart = false, HintText = "{=BC_MCM_EnableArmyRefusal_Hint}When enabled, openly rebellious court factions and vassals with very poor relations refuse calls to arms. Default: On.")]
        [SettingPropertyGroup(ArmyLoyalty, GroupOrder = ArmyLoyaltyGroupOrder)]
        public bool EnableRebelliousArmyRefusal { get; set; } = true;

        [SettingPropertyFloatingInteger("{=BC_MCM_ArmyRefusalMood}Army Refusal Threshold", -100f, 0f, "0", Order = 10, RequireRestart = false, HintText = "{=BC_MCM_ArmyRefusalMood_Hint}Court faction mood or vassal relation at or below this value refuses calls to arms. Default: -60.")]
        [SettingPropertyGroup(ArmyLoyalty, GroupOrder = ArmyLoyaltyGroupOrder)]
        public float ArmyRefusalMoodThreshold { get; set; } = C.ArmyMoodFurious;

        [SettingPropertyBool("{=BC_MCM_EnableFeudalArmySummons}Restrict Army Calls to Vassals", Order = 20, RequireRestart = false, HintText = "{=BC_MCM_EnableFeudalArmySummons_Hint}When enabled, non-ruler nobles can only summon clans within their de facto title authority. Rulers and temporary Bellum war leaders can still summon their full side. Disable this to keep vanilla-style army pooling. Default: On.")]
        [SettingPropertyGroup(ArmyLoyalty, GroupOrder = ArmyLoyaltyGroupOrder)]
        public bool EnableFeudalArmySummons { get; set; } = true;

        [SettingPropertyInteger("{=BC_MCM_ArmyPersonalFriendRelation}Personal Army Favor Relation", 0, 100, Order = 30, RequireRestart = false, HintText = "{=BC_MCM_ArmyPersonalFriendRelation_Hint}Minimum relation at which a lord outside your de facto authority may answer your call for friendship's sake, either through the army menu or in person. Default: 60.")]
        [SettingPropertyGroup(ArmyLoyalty, GroupOrder = ArmyLoyaltyGroupOrder)]
        public int ArmyPersonalFriendRelationThreshold { get; set; } = C.ArmyPersonalFriendRelationThreshold;

        [SettingPropertyBool("{=BC_Orders_Setting}Army Commands", Order = 40, RequireRestart = false, HintText = "{=BC_Orders_SettingHint}As ruler or Marshal, spend your clan's influence to direct the armies of your realm. Disabling this releases standing orders without refunding influence.")]
        [SettingPropertyGroup(ArmyLoyalty, GroupOrder = ArmyLoyaltyGroupOrder)]
        public bool EnableRoyalArmyCommands { get; set; } = true;

        [SettingPropertyInteger("{=BC_Rider_Cap}Maximum Messenger Travel (Days)", 0, 10, Order = 41, RequireRestart = false, HintText = "{=BC_Rider_Hint}Army orders and Marshal campaign letters travel 120 map units per day. Set to 0 for instant delivery. Busy commanders may still need up to three days to respond. Default: 3 days.")]
        [SettingPropertyGroup(ArmyLoyalty, GroupOrder = ArmyLoyaltyGroupOrder)]
        public int MessengerTravelDays { get; set; } = 3;

        [SettingPropertyBool("{=BC_MCM_EnableBellumMarriage}Enable Strategic Marriage Logic", Order = 0, RequireRestart = false, HintText = "{=BC_MCM_EnableBellumMarriage_Hint}Enables Bellum's matchmaking, marriage negotiations, dowries and betrothals. Turn it off to use vanilla matchmaking, offers and barter for new marriages, subject to other mods. Existing agreements keep their terms. Bellum default: On.")]
        [SettingPropertyGroup(Marriage, GroupOrder = MarriageGroupOrder)]
        public bool EnableBellumStrategicMarriageLogic { get; set; } = true;

        [SettingPropertyInteger("{=BC_MCM_MarriageAcceptance}Strategic Marriage Acceptance Threshold", C.MarriageAcceptanceSliderMin, C.MarriageAcceptanceSliderMax, Order = 10, RequireRestart = false, HintText = "{=BC_MCM_MarriageAcceptance_Hint}Higher values make houses pickier about automatic and court-backed matches. In direct negotiations, scores below this threshold worsen the dowry terms, and scores below half of it are refused. Does not change basic eligibility or existing agreements. Bellum default: 95.")]
        [SettingPropertyGroup(Marriage, GroupOrder = MarriageGroupOrder)]
        public int MarriageAcceptanceThreshold { get; set; } = (int)C.MarriageStrategyMinimumScore;

        [SettingPropertyInteger("{=BC_MCM_MarriageCost}Marriage Cost Multiplier (%)", C.MarriageCostPercentMin, C.MarriageCostPercentMax, Order = 15, RequireRestart = false, HintText = "{=BC_MCM_MarriageCost_Hint}Lower values make new dowries and betrothal deposits cheaper; higher values make them more expensive. Applies to player and NPC marriages using Bellum's strategic marriage rules. Does not change existing offers or betrothals. Bellum default: 100%.")]
        [SettingPropertyGroup(Marriage, GroupOrder = MarriageGroupOrder)]
        public int MarriageCostPercent { get; set; } = C.MarriageCostPercentDefault;

        [SettingPropertyInteger("{=BC_MCM_MarriageTruceYears}Marriage Truce Duration (Years)", 0, C.MarriageTruceLifetimeSetting, Order = 16, RequireRestart = false, HintText = "{=BC_MCM_MarriageTruceYears_Hint}Blocks new private feuds between houses joined by a family marriage. Higher values extend the truce from the wedding date. 0 disables it; 100 lasts as long as the marriage alliance. Older marriages without a recorded date only count at 100. Existing feuds and claims are unchanged. Bellum default: 5 years.")]
        [SettingPropertyGroup(Marriage, GroupOrder = MarriageGroupOrder)]
        public int MarriageTruceYears { get; set; } = C.MarriageTruceYearsDefault;

        private int _npcBetrothalMinimumAge = C.NpcBetrothalMinimumAgeDefault;

        [SettingPropertyInteger("{=BC_MCM_NpcBetrothalMinAge}Minimum NPC Betrothal Age", 0, C.CustomAdulthoodAgeMax - 1, Order = 18, RequireRestart = false, HintText = "{=BC_MCM_NpcBetrothalMinAge_Hint}Sets the youngest age at which either person can be considered for a new betrothal between NPC houses. 0 removes this restriction. The effective maximum is one year below adulthood. Player betrothals and existing agreements are unchanged. Bellum default: 12 years.")]
        [SettingPropertyGroup(Marriage, GroupOrder = MarriageGroupOrder)]
        public int NpcBetrothalMinimumAge
        {
            get => BellumCivileOptions.ClampNpcBetrothalAge(_npcBetrothalMinimumAge,
                BellumCivileOptions.ResolveAdulthoodAge(EnableCustomAdulthoodAge, AdulthoodAge));
            set => _npcBetrothalMinimumAge = value;
        }

        [SettingPropertyInteger("{=BC_MCM_MarriageMaleMinAge}Male Minimum Marriage Age", 16, 80, Order = 20, RequireRestart = false, HintText = "{=BC_MCM_MarriageMaleMinAge_Hint}Minimum age for male nobles to be considered by Bellum's strategic matchmaking. This cannot fall below the active adulthood age and does not change eligibility for player-arranged marriages. Default values: Bellum: 25 years; Vanilla: 18 years.")]
        [SettingPropertyGroup(Marriage, GroupOrder = MarriageGroupOrder)]
        public int MarriageMaleMinimumAge { get; set; } = C.MarriageMaleMinimumAge;

        [SettingPropertyInteger("{=BC_MCM_MarriageFemaleMinAge}Female Minimum Marriage Age", 16, 80, Order = 30, RequireRestart = false, HintText = "{=BC_MCM_MarriageFemaleMinAge_Hint}Minimum age for female nobles to be considered by Bellum's strategic matchmaking. This cannot fall below the active adulthood age and does not change eligibility for player-arranged marriages. Default values: Bellum: 25 years; Vanilla: 18 years.")]
        [SettingPropertyGroup(Marriage, GroupOrder = MarriageGroupOrder)]
        public int MarriageFemaleMinimumAge { get; set; } = C.MarriageFemaleMinimumAge;

        [SettingPropertyInteger("{=BC_MCM_MarriageFemaleMaxAge}Female Maximum Marriage Age", 16, 80, Order = 40, RequireRestart = false, HintText = "{=BC_MCM_MarriageFemaleMaxAge_Hint}Maximum age for female nobles to be considered by Bellum's strategic matchmaking. This does not change fertility or eligibility for player-arranged marriages. Default values: Bellum: 41 years; Vanilla: no fixed maximum marriage age.")]
        [SettingPropertyGroup(Marriage, GroupOrder = MarriageGroupOrder)]
        public int MarriageFemaleMaximumAge { get; set; } = C.MarriageFemaleMaximumAge;

        [SettingPropertyInteger("{=BC_MCM_DynamicMercenaryCompanyLimit}Maximum Dynamic Mercenary Companies", 0, 100, Order = 0, RequireRestart = false, HintText = "{=BC_MCM_DynamicMercenaryCompanyLimit_Hint}Maximum number of Bellum-created mercenary companies that may be active at once. A value of 0 disables new mercenary departures and formations. Existing companies are not destroyed if the limit is reduced. Default: 10.")]
        [SettingPropertyGroup(Mercenaries, GroupOrder = MercenariesGroupOrder)]
        public int DynamicMercenaryCompanyLimit { get; set; } = C.DynamicMercenaryCompanyLimit;

        [SettingPropertyInteger("{=BC_MCM_DynamicMercenaryEvaluationYears}Noble Evaluation Interval", 1, 20, Order = 10, RequireRestart = false, HintText = "{=BC_MCM_DynamicMercenaryEvaluationYears_Hint}Years between evaluations of each noble house for potential mercenary departures. Evaluations are distributed across the interval to avoid a single large campaign pulse. Default: 5 years.")]
        [SettingPropertyGroup(Mercenaries, GroupOrder = MercenariesGroupOrder)]
        public int DynamicMercenaryEvaluationIntervalYears { get; set; } = C.DynamicMercenaryEvaluationIntervalYears;

        [SettingPropertyInteger("{=BC_MCM_DynamicMercenaryMaximumOfficers}Maximum Company Nobles", 1, 5, Order = 20, RequireRestart = false, HintText = "{=BC_MCM_DynamicMercenaryMaximumOfficers_Hint}Maximum number of adult runaway nobles accepted by each dynamic company. Dependants are not counted. Default: 3.")]
        [SettingPropertyGroup(Mercenaries, GroupOrder = MercenariesGroupOrder)]
        public int DynamicMercenaryMaximumOfficers { get; set; } = C.DynamicMercenaryMaximumOfficers;

        [SettingPropertyInteger("{=BC_MCM_DynamicMercenaryStartingTier}Starting Company Tier", 1, 4, Order = 30, RequireRestart = false, HintText = "{=BC_MCM_DynamicMercenaryStartingTier_Hint}Clan tier assigned to a newly founded dynamic mercenary company. Lower tiers limit its initial number of parties and campaign cost. Default: 2.")]
        [SettingPropertyGroup(Mercenaries, GroupOrder = MercenariesGroupOrder)]
        public int DynamicMercenaryStartingTier { get; set; } = C.DynamicMercenaryStartingTier;

        [SettingPropertyBool("{=BC_MCM_EnableDynamicRelationDrift}Enable Relationship Memory", Order = 0, RequireRestart = false, HintText = "{=BC_MCM_EnableDynamicRelationDrift_Hint}When enabled, noble relations combine a natural political baseline with lasting, timed memories of favors and grievances. Hero encyclopedia pages show the full breakdown. Default: On.")]
        [SettingPropertyGroup(Relationships, GroupOrder = RelationshipsGroupOrder)]
        public bool EnableDynamicRelationDrift { get; set; } = true;

        [SettingPropertyFloatingInteger("{=BC_MCM_MemoryDuration}Memory Duration Multiplier", 0.25f, 5f, "0.00'x'", Order = 10, RequireRestart = false, HintText = "{=BC_MCM_MemoryDuration_Hint}Scales the duration of positive and negative timed memories. Changes proportionally adjust the remaining time of active memories. Permanent memories and ongoing political conditions are unaffected. Default: 1x.")]
        [SettingPropertyGroup(Relationships, GroupOrder = RelationshipsGroupOrder)]
        public float RelationMemoryDurationMultiplier { get; set; } = 1f;

        // Retained without an MCM attribute so old campaigns can migrate their configured drift speed exactly.
        public float DynamicRelationWeeklyDrift { get; set; } = C.DynamicRelationWeeklyDrift;

        [SettingPropertyDropdown("{=BC_MCM_Notifications}Bellum Civile Notifications", Order = 0, RequireRestart = false, HintText = "{=BC_MCM_Notifications_Hint}Disabled: hides optional Bellum Civile chat messages. Local & Major Events: shows events involving your kingdom, rebel side, or clan, plus major events worldwide. Global: shows political events from all kingdoms. Personal messages remain visible. Default: Local & Major Events.")]
        [SettingPropertyGroup(Notifications, GroupOrder = NotificationsGroupOrder)]
        public Dropdown<string> BellumCivileNotifications { get; set; } = new Dropdown<string>(new string[]
        {
            "{=BC_MCM_NotifDisabled}Disabled",
            "{=BC_MCM_NotifKingdomOnly}Local & Major Events",
            "{=BC_MCM_NotifGlobal}Global"
        }, selectedIndex: 1);

        [SettingPropertyBool("{=BC_MCM_ShowDebug}Show Debug Messages In Game", Order = 0, RequireRestart = false, HintText = "{=BC_MCM_ShowDebug_Hint}Shows Bellum Civile debug traces in the in-game message feed when those traces request visible output. Default: Off.")]
        [SettingPropertyGroup(Debugging, GroupOrder = DebuggingGroupOrder)]
        public bool ShowDebugMessagesInGame { get; set; } = false;
    }
}
