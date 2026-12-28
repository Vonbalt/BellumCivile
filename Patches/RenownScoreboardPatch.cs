using System;
using System.Linq;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.MountAndBlade.ViewModelCollection.Scoreboard;

namespace BellumCivile.Patches
{
    internal static class RenownScoreboardPatch
    {
        private static bool _finished;
        private static float _retry;

        internal static void Initialize(Harmony harmony, float dt)
        {
            if (_finished || harmony == null || (_retry -= dt) > 0f) return;
            _retry = 1f;
            // Let Sandbox load its own VM assembly. Do not initialize campaign UI at module startup.
            var assembly = AppDomain.CurrentDomain.GetAssemblies()
                .FirstOrDefault(a => a.GetName().Name == "SandBox.ViewModelCollection");
            if (assembly == null) return;
            _finished = true;
            try
            {
                var vm = assembly.GetType("SandBox.ViewModelCollection.SPScoreboardVM", true);
                var target = AccessTools.DeclaredMethod(vm, "GetBattleRewards", new[] { typeof(bool) });
                harmony.Patch(target, postfix: new HarmonyMethod(typeof(RenownScoreboardPatch), nameof(AfterRewards)));
            }
            catch (Exception ex)
            {
                BellumCivileLogger.Log("Renown scoreboard unavailable; using campaign notices. " + ex);
            }
        }

        // Vanilla clears and rebuilds BattleResults on each call, including simulated battles.
        private static void AfterRewards(ScoreboardBaseVM __instance, bool __0)
        {
            if (__0 || PlayerEncounter.Current == null || PlayerEncounter.CampaignBattleResult?.EnemyPulledBack == true) return;
            try
            {
                DynamicRenownBehavior.Current?.AddDefeatReport(PlayerEncounter.Battle, __instance.BattleResults);
            }
            catch (Exception ex)
            {
                BellumCivileLogger.Log("Renown result omitted; using campaign notice. " + ex);
            }
        }
    }
}
