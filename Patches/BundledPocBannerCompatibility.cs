using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;

namespace BellumCivile.Patches
{
    // DADG's bundled POC exposes campaign appearance through different types than standalone POC.
    internal static class BundledPocBannerCompatibility
    {
        private const string BannerlordNamespace = "PocColor.Integration.Bannerlord.";
        private static readonly MethodInfo NameGetter = AccessTools.PropertyGetter(typeof(Kingdom), nameof(Kingdom.Name));
        private static readonly ConditionalWeakTable<Kingdom, Banner> ConfiguredBanners =
            new ConditionalWeakTable<Kingdom, Banner>();
        private static bool _attempted;

        internal static void TryApply(Harmony harmony)
        {
            if (_attempted || harmony == null) return;
            Assembly module = AppDomain.CurrentDomain.GetAssemblies()
                .FirstOrDefault(assembly => assembly.GetName().Name == "PocColor.Integration"
                    && assembly.GetType("PocColor.PocColorSubModule") != null);
            if (module == null) return;
            _attempted = true;

            MethodInfo transpiler = AccessTools.Method(typeof(BundledPocBannerCompatibility), nameof(UseNativeRealmName));
            MethodInfo remember = AccessTools.Method(typeof(BundledPocBannerCompatibility), nameof(RememberConfiguredBanner));
            var patched = new List<MethodInfo>();
            MethodInfo writer = null;
            try
            {
                Type synchronizer = module.GetType(BannerlordNamespace + "CampaignAppearanceSynchronizer", true);
                writer = AccessTools.DeclaredMethod(module.GetType(BannerlordNamespace + "ReflectionCampaignStateWriter", true),
                    "SetKingdomBanner", new[] { typeof(Kingdom), typeof(string) });
                var targets = new[]
                {
                    AccessTools.DeclaredMethod(synchronizer, "ApplyKingdom", new[] { typeof(Kingdom) }),
                    AccessTools.DeclaredMethod(synchronizer, "ApplyClan", new[] { typeof(Kingdom), typeof(Clan) }),
                    AccessTools.DeclaredMethod(synchronizer, "GetClanBannerPolicy", new[] { typeof(Kingdom), typeof(Clan), typeof(string) })
                };
                if (writer?.ReturnType != typeof(void) || targets.Any(method => method == null
                    || !PatchProcessor.GetOriginalInstructions(method).Any(instruction => instruction.Calls(NameGetter))))
                    throw new InvalidOperationException("Unsupported bundled POC campaign appearance API.");

                foreach (MethodInfo method in targets)
                {
                    patched.Add(method);
                    harmony.Patch(method, transpiler: new HarmonyMethod(transpiler));
                }
                harmony.Patch(writer, postfix: new HarmonyMethod(remember));
                BellumCivileLogger.Log("Enabled bundled POC campaign banner compatibility.");
            }
            catch (Exception ex)
            {
                foreach (MethodInfo method in patched) harmony.Unpatch(method, transpiler);
                if (writer != null) harmony.Unpatch(writer, remember);
                BellumCivileLogger.Log($"Bundled POC banner adapter unavailable: {ex.GetType().Name}: {ex.Message}");
            }
        }

        private static IEnumerable<CodeInstruction> UseNativeRealmName(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo read = AccessTools.Method(typeof(DynamicKingdomTitleNameHelper), nameof(DynamicKingdomTitleNameHelper.GetNativeNameText));
            foreach (CodeInstruction instruction in instructions)
            {
                if (instruction.Calls(NameGetter))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = read;
                }
                yield return instruction;
            }
        }

        private static void RememberConfiguredBanner(Kingdom __0)
        {
            ConfiguredBanners.Remove(__0);
            if (__0.Banner != null) ConfiguredBanners.Add(__0, __0.Banner);
        }

        internal static Banner GetConfiguredBanner(Kingdom kingdom)
        {
            // Do not restore artwork if the realm has since received a different banner.
            return kingdom != null && ConfiguredBanners.TryGetValue(kingdom, out Banner banner)
                && ReferenceEquals(kingdom.Banner, banner) ? banner : null;
        }

        internal static void RestoreConfiguredBanner(Kingdom kingdom, Banner original, Banner copy)
        {
            if (!ReferenceEquals(GetConfiguredBanner(kingdom), original)) return;
            kingdom.Banner = copy;
            RememberConfiguredBanner(kingdom);
        }
    }
}
