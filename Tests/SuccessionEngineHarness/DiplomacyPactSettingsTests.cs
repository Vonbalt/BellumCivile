using System;
using System.Collections.Generic;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.Library;
using TaleWorlds.Localization;

internal static class DiplomacyPactSettingsTests
{
    private static readonly Dictionary<string, int> Settings = new Dictionary<string, int>();
    public class LegacySettings
    {
        public int? NonAggressionPactDuration => Settings.TryGetValue(nameof(NonAggressionPactDuration), out int value) ? value : (int?)null;
        public int? NonAggressionPactTendency => Settings.TryGetValue(nameof(NonAggressionPactTendency), out int value) ? value : (int?)null;
        public float DailyChanceToStartRebelFaction { get; set; }
        public float DailyChanceToJoinRebelFaction { get; set; }
        public float DailyChanceToStartCivilWar { get; set; }
        public bool EnableWarExhaustion { get; set; }
        public bool EnableFiefRepatriation { get; set; }
        public bool PlayerDiplomacyControl { get; set; }
        public bool EnableKingdomElimination { get; set; }
        public int MinimumWarDurationInDays { get; set; }
        public int DeclareWarCooldownInDays { get; set; }
    }
    public sealed class FakeSettings : LegacySettings
    {
        public bool EnableSecretPlots { get; set; }
        public bool ShowSecretPlotsAnnouncement { get; set; }
    }
    private static LegacySettings _instance;
    private static bool _revamp, _busy;
    private static readonly List<InquiryData> Popups = new List<InquiryData>();
    private static bool Read(ref object __result) { __result = _instance; return false; }
    private static bool Revamp(ref bool __result) { __result = _revamp; return false; }
    private static bool Busy(ref bool __result) { __result = _busy; return false; }
    private static bool Capture(InquiryData __0) { Popups.Add(__0); return false; }
    private static bool Skip() => false;

    internal static void Run(Action<bool, string> check)
    {
        var helper = typeof(DiplomacyCompatibilityBehavior).Assembly.GetType("BellumCivile.ModIntegrationHelper");
        var reader = AccessTools.Method(helper, "TryGetMcmSettingsInstance");
        var scanned = AccessTools.Field(helper, "_diplomacyScanComplete");
        var loaded = AccessTools.Field(helper, "_isDiplomacyLoaded");
        var settingsType = AccessTools.Field(helper, "_diplomacySettingsType");
        object oldScanned = scanned.GetValue(null), oldLoaded = loaded.GetValue(null), oldType = settingsType.GetValue(null);
        var collect = AccessTools.Method(typeof(DiplomacyCompatibilityBehavior), "AddHostagePactGuidance");
        var harmony = new Harmony("bellum.tests.diplomacy.pactsettings");
        try
        {
            _instance = new FakeSettings();
            scanned.SetValue(null, true); loaded.SetValue(null, true); settingsType.SetValue(null, typeof(FakeSettings));
            harmony.Patch(reader, prefix: new HarmonyMethod(typeof(DiplomacyPactSettingsTests), nameof(Read)));
            List<TextObject> Warnings(int? duration, int? tendency)
            {
                Settings.Clear();
                if (duration.HasValue) Settings["NonAggressionPactDuration"] = duration.Value;
                if (tendency.HasValue) Settings["NonAggressionPactTendency"] = tendency.Value;
                var issues = new List<TextObject>();
                collect.Invoke(null, new object[] { issues });
                return issues;
            }
            check(Warnings(84, 0).Count == 2, "Default Diplomacy pact settings produce two actionable warnings");
            check(Warnings(0, -100).Count == 0, "Corrected pact sliders silence pact compatibility warnings");
            var durationOnly = Warnings(84, -100);
            check(durationOnly.Count == 1 && durationOnly[0].ToString() == "Non-Aggression Pact Duration in Days: set to 0.",
                "Only incorrect pact duration is reported");
            var tendencyOnly = Warnings(0, 0);
            check(tendencyOnly.Count == 1 && tendencyOnly[0].ToString() == "Non-Aggression Pact Tendency: set to -100.",
                "Only incorrect pact tendency is reported");
            check(Warnings(null, null).Count == 0, "Unavailable optional settings do not cause an unconditional warning");
            check(Warnings(null, 50).Count == 1, "Available incorrect slider is checked independently");
            Warnings(20, -10);
            check(Settings["NonAggressionPactDuration"] == 20 && Settings["NonAggressionPactTendency"] == -10,
                "Compatibility warning never rewrites Diplomacy sliders");

            var behavior = typeof(DiplomacyCompatibilityBehavior);
            void Patch(Type type, string method, string prefix) =>
                harmony.Patch(AccessTools.Method(type, method), prefix: new HarmonyMethod(typeof(DiplomacyPactSettingsTests), prefix));
            Patch(typeof(WarPeaceRevampBehavior), "IsRevampEnabled", nameof(Revamp));
            Patch(typeof(InformationManager), "IsAnyInquiryActive", nameof(Busy));
            Patch(typeof(InformationManager), "ShowInquiry", nameof(Capture));
            Patch(behavior.Assembly.GetType("BellumCivile.BellumCivileLogger"), "Log", nameof(Skip));
            List<TextObject> Audit() => (List<TextObject>)AccessTools.Method(behavior, "CollectUnsafeSettings").Invoke(null, null);
            Settings.Clear();
            foreach (bool enabled in new[] { false, true })
            {
                _revamp = enabled;
                _instance = new LegacySettings();
                settingsType.SetValue(null, _instance.GetType());
                check(Audit().Count == 0, $"Missing Secret Plots on older versions is ignored; revamp={enabled}");
                var current = new FakeSettings { EnableSecretPlots = true, ShowSecretPlotsAnnouncement = false };
                _instance = current;
                settingsType.SetValue(null, _instance.GetType());
                var issues = Audit();
                check(issues.Count == 1 && issues[0].ToString().Contains("Enable Secret Plots: Off") && current.EnableSecretPlots,
                    $"Secret Plots is checked independently of its announcement, without writing to MCM; revamp={enabled}");
                current.EnableSecretPlots = false;
                current.ShowSecretPlotsAnnouncement = true;
                check(Audit().Count == 0, $"Announcement alone does not trigger a warning; revamp={enabled}");
                current.DailyChanceToStartRebelFaction = .05f;
                current.DailyChanceToJoinRebelFaction = current.DailyChanceToStartCivilWar = .1f;
                check(Audit().Count == 3, $"Disabling Secret Plots does not replace the three chance checks; revamp={enabled}");
                current.EnableSecretPlots = true;
                current.EnableWarExhaustion = current.EnableFiefRepatriation = current.PlayerDiplomacyControl = current.EnableKingdomElimination = true;
                current.MinimumWarDurationInDays = current.DeclareWarCooldownInDays = 21;
                Settings["NonAggressionPactDuration"] = 84;
                Settings["NonAggressionPactTendency"] = 0;
                check(Audit().Count == (enabled ? 12 : 4), $"Only foreign-war settings depend on the revamp; revamp={enabled}");
                Settings.Clear();
            }

            var settings = new FakeSettings { EnableSecretPlots = true };
            _instance = settings;
            void Launch(DiplomacyCompatibilityBehavior b) => AccessTools.Method(behavior, "OnSessionLaunched").Invoke(b, new object[] { null });
            void Tick(DiplomacyCompatibilityBehavior b) => AccessTools.Method(behavior, "OnTick").Invoke(b, new object[] { 1f });
            var session = new DiplomacyCompatibilityBehavior();
            _busy = true;
            Launch(session); Tick(session); Tick(session); Tick(session);
            check(Popups.Count == 0, "Bellum waits for Diplomacy's introduction to close");
            settings.EnableSecretPlots = false;
            _busy = false;
            Tick(session);
            check(Popups.Count == 0, "Turn It Off during startup prevents a stale warning");
            settings.EnableSecretPlots = true;
            session = new DiplomacyCompatibilityBehavior();
            Launch(session); Tick(session); Tick(session); Tick(session); Tick(session);
            Launch(session); Tick(session); Tick(session); Tick(session);
            check(Popups.Count == 1 && Popups[0].Text.Contains("Enable Secret Plots: Off"),
                "An unresolved conflict is shown once on a fresh campaign load");
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id); Settings.Clear(); Popups.Clear(); _instance = null; _busy = _revamp = false;
            scanned.SetValue(null, oldScanned); loaded.SetValue(null, oldLoaded); settingsType.SetValue(null, oldType);
        }
    }
}
