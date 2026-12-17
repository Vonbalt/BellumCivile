using System;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using MCM.Abstractions;

namespace BellumCivile.Patches
{
    // MCM has no visibility condition for attributes. Filter only Bellum's informational buttons
    // before it creates the UI controls, leaving MCM's settings definitions and presets untouched.
    [HarmonyPatch]
    internal static class CompatibilityGroupPatch
    {
        private static MethodInfo _target;
        private static PropertyInfo _definition;

        private static bool Prepare()
        {
            var vm = AccessTools.TypeByName("MCM.UI.GUI.ViewModels.SettingsPropertyGroupVM");
            if (vm == null) return false;
            _target = AccessTools.Method(vm, "AddRange", new[] { typeof(IEnumerable<ISettingsPropertyDefinition>) });
            _definition = AccessTools.Property(vm, "SettingPropertyGroupDefinition");
            return _target != null && _definition?.PropertyType == typeof(SettingsPropertyGroupDefinition);
        }

        private static MethodBase TargetMethod() => _target;

        private static void Prefix(object __instance, ref IEnumerable<ISettingsPropertyDefinition> __0)
        {
            try
            {
                if (!(_definition.GetValue(__instance) is SettingsPropertyGroupDefinition group)
                    || group.GroupNameRaw != BellumCivileSettings.Compatibility) return;

                var detected = CompatibilityReport.Detected();
                __0 = __0.Where(row => detected.ContainsKey(row.Id) ||
                    detected.Count == 0 && row.Id == nameof(BellumCivileSettings.BellumCompatReport)).ToList();
            }
            catch (Exception ex)
            {
                BellumCivileLogger.Log($"Could not filter Bellum's compatibility list: {ex.Message}");
            }
        }
    }
}
