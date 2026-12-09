using System;
using System.Reflection;
using System.Runtime.Serialization;
using BellumCivile;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;

internal static class LandlessCivilWarTests
{
    private static float _day;
    private static int _rebelStrongholds;

    private static bool ReadDay(ref float __result) { __result = _day; return false; }
    private static bool CountStrongholds(Kingdom kingdom, ref int __result)
    { __result = kingdom.StringId == "rebels" ? _rebelStrongholds : 1; return false; }

    internal static void Run(Action<bool, string> check)
    {
        var behavior = new WarScoreBehavior();
        var type = typeof(WarScoreBehavior);
        var harmony = new Harmony("bellum.test.landless_civil_war");
        void Patch(MethodBase method, string prefix) => harmony.Patch(method, prefix: new HarmonyMethod(typeof(LandlessCivilWarTests), prefix));
        var rebels = (Kingdom)FormatterServices.GetUninitializedObject(typeof(Kingdom)); rebels.StringId = "rebels";
        var crown = (Kingdom)FormatterServices.GetUninitializedObject(typeof(Kingdom)); crown.StringId = "crown";
        var crownFief = new WarScoreFiefSnapshotRecord("crown_castle", "crown", "royal_house", false, true);
        var rebelFief = new WarScoreFiefSnapshotRecord("rebel_castle", "rebels", "rebel_house", false, true);
        WarScoreRecord New(string context, WarScoreFiefSnapshotRecord[] fiefs, WarScoreConflictType kind = WarScoreConflictType.CivilWar)
            => new WarScoreRecord("crown|rebels", "rebels", "crown", 100, fiefs, kind, context);
        var landlessAtStart = AccessTools.Method(type, "IsLandlessAtCivilWarStart");
        bool UsesPressure(WarScoreRecord war) => (bool)landlessAtStart.Invoke(null, new object[] { war });
        var apply = AccessTools.Method(type, "ApplyLandlessRealmPressure");
        var applyTick = AccessTools.Method(type, "ApplyTickingLeverage");
        bool Tick(WarScoreRecord war)
        {
            object[] args = { war, rebels, crown };
            if ((bool)apply.Invoke(behavior, args)) return true;
            applyTick.Invoke(behavior, args);
            return false;
        }

        try
        {
            Patch(AccessTools.PropertyGetter(type, "CurrentDay"), nameof(ReadDay));
            Patch(AccessTools.Method(type, "CountStrongholds"), nameof(CountStrongholds));
            var civil = New("rebels", new[] { crownFief });
            var lostFief = New("rebels", new[] { crownFief, rebelFief });
            var rivalry = New("rivalry", new[] { crownFief });
            var feud = New("rebels", new[] { crownFief }, WarScoreConflictType.ClaimFeud);
            var foreign = New("", new[] { crownFief }, WarScoreConflictType.ForeignWar);
            check(UsesPressure(civil) && !UsesPressure(lostFief) && !UsesPressure(rivalry) && !UsesPressure(feud),
                "Only a crown-versus-rebel civil war with no opening rebel stronghold bypasses landless cleanup");
            _rebelStrongholds = 0; _day = 101;
            check(!Tick(civil) && civil.IsActive && civil.Score == -1 && !civil.TerminalResolutionQueued,
                "A landless revolt survives its first daily tick with one point of pressure against it");
            check(!Tick(civil) && civil.Score == -1, "Repeated processing on the same day does not double charge pressure");
            check(!Tick(lostFief) && !Tick(rivalry) && !Tick(feud) && !Tick(foreign)
                && lostFief.LandlessPressureScore == 0 && rivalry.LandlessPressureScore == 0
                && feud.LandlessPressureScore == 0 && foreign.LandlessPressureScore == -1,
                "The new pressure does not change landed civil wars, rivalries, private feuds or existing foreign-war pressure");

            _day = 104;
            check(!Tick(civil) && civil.Score == -4 && civil.TickingScore == 0,
                "Landless pressure accrues by elapsed days without duplicating ordinary ticking leverage");
            _rebelStrongholds = 1; _day = 105;
            check(!Tick(civil) && civil.Score == 0, "Capturing a stronghold clears all landless pressure");
            _rebelStrongholds = 0; _day = 106;
            check(!Tick(civil) && civil.Score == -1, "Losing that stronghold restarts pressure instead of restoring the old penalty");
            _day = 205;
            check(Tick(civil) && civil.Score == -100 && civil.TerminalResolutionQueued,
                "Sustained landlessness queues the ordinary civil-war terminal resolution");
        }
        finally { harmony.UnpatchAll(harmony.Id); }
    }
}
