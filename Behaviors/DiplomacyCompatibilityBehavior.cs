using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    /// <summary>
    /// Audits optional Diplomacy settings without taking a compile-time dependency or changing
    /// another mod's configuration. Unsafe settings are reported once on every campaign load until
    /// the player corrects them in Diplomacy's MCM.
    /// </summary>
    public sealed class DiplomacyCompatibilityBehavior : CampaignBehaviorBase
    {
        private bool _auditedThisSession;
        private bool _auditPending;
        private int _postLoadTicksRemaining;

        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
            CampaignEvents.TickEvent.AddNonSerializedListener(this, OnTick);
        }

        public override void SyncData(IDataStore dataStore)
        {
        }

        private void OnSessionLaunched(CampaignGameStarter starter)
        {
            if (_auditedThisSession || _auditPending || !ModIntegrationHelper.IsDiplomacyLoaded)
                return;

            // OnSessionLaunched still runs while Bannerlord is assembling the campaign state.
            // Opening an inquiry synchronously here can prevent both new games and loaded saves
            // from ever leaving the loading screen. Queue it for the first safe campaign UI ticks.
            _auditPending = true;
            _postLoadTicksRemaining = 2;
        }

        private void OnTick(float dt)
        {
            if (!_auditPending)
                return;

            if (_postLoadTicksRemaining > 0)
            {
                _postLoadTicksRemaining--;
                return;
            }

            // Do not replace a native startup/tutorial inquiry. The warning remains queued and is
            // shown on a later tick after the existing popup closes.
            if (InformationManager.IsAnyInquiryActive())
                return;

            // Diplomacy's first-run inquiry can disable Secret Plots. Read the settings
            // after it closes so we don't ask the player to turn it off twice.
            _auditPending = false;
            _auditedThisSession = true;
            List<TextObject> issues = CollectUnsafeSettings();
            if (issues.Count == 0)
            {
                BellumCivileLogger.Log("Diplomacy compatibility audit passed; no conflicting MCM settings detected.");
                return;
            }

            string issueList = string.Join(Environment.NewLine, issues.Select(issue => "- " + issue));
            TextObject body = new TextObject(
                "{=BC_DiplomacyCompat_Body}To avoid conflicts with Bellum Civile, change these settings in Diplomacy's MCM:{NEW_LINE}{NEW_LINE}{SETTINGS}{NEW_LINE}{NEW_LINE}Bellum checks again when you load a campaign. It won't change these settings for you.");
            body.SetTextVariable("NEW_LINE", Environment.NewLine);
            body.SetTextVariable("SETTINGS", issueList);

            TextObject title = new TextObject("{=BC_DiplomacyCompat_Title}Diplomacy Compatibility Warning");
            TextObject understood = new TextObject("{=BC_DiplomacyCompat_Understood}Understood");
            InformationManager.ShowInquiry(new InquiryData(
                title.ToString(),
                body.ToString(),
                true,
                false,
                understood.ToString(),
                null,
                null,
                null), true, false);

            BellumCivileLogger.Log(
                $"Diplomacy compatibility audit found {issues.Count} unsafe setting(s): {string.Join(", ", issues.Select(issue => issue.ToString()))}.");
        }

        private static List<TextObject> CollectUnsafeSettings()
        {
            List<TextObject> issues = new List<TextObject>();

            // Bellum's faction, rebellion, and temporary-kingdom framework is always active.
            AddEnabledBoolIssue(issues, "EnableSecretPlots",
                "{=BC_DiplomacyCompat_Setting_SecretPlots}Civil Wars: Enable Secret Plots: Off");
            AddPositiveFloatIssue(issues, "DailyChanceToStartRebelFaction",
                "{=BC_DiplomacyCompat_Setting_StartFaction}Civil Wars: Daily Chance To Start Rebel Faction: 0%");
            AddPositiveFloatIssue(issues, "DailyChanceToJoinRebelFaction",
                "{=BC_DiplomacyCompat_Setting_JoinFaction}Civil Wars: Daily Chance To Join Rebel Faction: 0%");
            AddPositiveFloatIssue(issues, "DailyChanceToStartCivilWar",
                "{=BC_DiplomacyCompat_Setting_StartCivilWar}Civil Wars: Daily Chance To Start Civil War: 0%");

            if (!WarPeaceRevampBehavior.IsRevampEnabled())
                return issues;

            AddEnabledBoolIssue(issues, "EnableWarExhaustion",
                "{=BC_DiplomacyCompat_Setting_WarExhaustion}Enable War Exhaustion: Off (restart the game)");
            AddHostagePactGuidance(issues);
            AddEnabledBoolIssue(issues, "EnableFiefRepatriation",
                "{=BC_DiplomacyCompat_Setting_FiefRepatriation}Enable Fief Repatriation: Off");
            AddEnabledBoolIssue(issues, "PlayerDiplomacyControl",
                "{=BC_DiplomacyCompat_Setting_PlayerControl}Enable Player Kingdom Diplomacy Control: Off");
            AddEnabledBoolIssue(issues, "EnableKingdomElimination",
                "{=BC_DiplomacyCompat_Setting_KingdomElimination}Delay Fiefless Kingdom Elimination: Off");
            AddPositiveIntIssue(issues, "MinimumWarDurationInDays",
                "{=BC_DiplomacyCompat_Setting_MinimumWarDuration}Minimum War Duration in Days: 0");
            AddPositiveIntIssue(issues, "DeclareWarCooldownInDays",
                "{=BC_DiplomacyCompat_Setting_WarCooldown}Declare War Cooldown in Days: 0");

            return issues;
        }

        private static void AddHostagePactGuidance(List<TextObject> issues)
        {
            if (ModIntegrationHelper.TryGetDiplomacySetting("NonAggressionPactDuration", out int duration) && duration != 0)
                issues.Add(new TextObject("{=BC_DiplomacyCompat_PactDuration}Non-Aggression Pact Duration in Days: set to 0."));
            if (ModIntegrationHelper.TryGetDiplomacySetting("NonAggressionPactTendency", out int tendency) && tendency != -100)
                issues.Add(new TextObject("{=BC_DiplomacyCompat_PactTendency}Non-Aggression Pact Tendency: set to -100."));
        }

        private static void AddEnabledBoolIssue(List<TextObject> issues, string propertyName, string text)
        {
            if (ModIntegrationHelper.TryGetDiplomacySetting(propertyName, out bool value) && value)
                issues.Add(new TextObject(text));
        }

        private static void AddPositiveIntIssue(List<TextObject> issues, string propertyName, string text)
        {
            if (ModIntegrationHelper.TryGetDiplomacySetting(propertyName, out int value) && value > 0)
                issues.Add(new TextObject(text));
        }

        private static void AddPositiveFloatIssue(List<TextObject> issues, string propertyName, string text)
        {
            if (ModIntegrationHelper.TryGetDiplomacySetting(propertyName, out float value) && value > 0.0001f)
                issues.Add(new TextObject(text));
        }
    }
}
