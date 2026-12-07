using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Collections;
using BellumCivile.Behaviors;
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
        private static readonly ConditionalWeakTable<Kingdom, object> ConfiguredRealmPalettes =
            new ConditionalWeakTable<Kingdom, object>();
        private static bool _attempted;
        private static MethodInfo _readPolicy;
        private static FieldInfo _clanPlans;
        private static PropertyInfo _policyCode, _followColors, _followBackground, _primary, _secondary;
        private static object _synchronizer;
        private static ConditionalWeakTable<Clan, PolicyRealm> _lastPolicyRealm = new ConditionalWeakTable<Clan, PolicyRealm>();

        private sealed class PolicyRealm { internal Kingdom Kingdom; }

        internal static bool IsActive => _readPolicy != null;

        internal static void BeginCampaign()
        {
            _synchronizer = null;
            _lastPolicyRealm = new ConditionalWeakTable<Clan, PolicyRealm>();
        }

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
            MethodInfo rememberPalette = AccessTools.Method(typeof(BundledPocBannerCompatibility), nameof(RememberConfiguredRealmPalette));
            MethodInfo afterClan = AccessTools.Method(typeof(BundledPocBannerCompatibility), nameof(AfterApplyClan));
            var patched = new List<MethodInfo>();
            var paletteWriters = new List<MethodInfo>();
            MethodInfo writer = null;
            MethodInfo applyClan = null;
            try
            {
                Type synchronizer = module.GetType(BannerlordNamespace + "CampaignAppearanceSynchronizer", true);
                Type stateWriter = module.GetType(BannerlordNamespace + "ReflectionCampaignStateWriter", true);
                writer = AccessTools.DeclaredMethod(stateWriter, "SetKingdomBanner", new[] { typeof(Kingdom), typeof(string) });
                var palettes = new[] { "SetKingdomPrimaryColor", "SetKingdomSecondaryColor" }
                    .Select(name => AccessTools.DeclaredMethod(stateWriter, name, new[] { typeof(Kingdom), typeof(uint) })).ToArray();
                var targets = new[]
                {
                    AccessTools.DeclaredMethod(synchronizer, "ApplyKingdom", new[] { typeof(Kingdom) }),
                    AccessTools.DeclaredMethod(synchronizer, "ApplyClan", new[] { typeof(Kingdom), typeof(Clan) }),
                    AccessTools.DeclaredMethod(synchronizer, "GetClanBannerPolicy", new[] { typeof(Kingdom), typeof(Clan), typeof(string) })
                };
                if (writer?.ReturnType != typeof(void) || palettes.Any(method => method?.ReturnType != typeof(void))
                    || targets.Any(method => method == null
                    || !PatchProcessor.GetOriginalInstructions(method).Any(instruction => instruction.Calls(NameGetter))))
                    throw new InvalidOperationException("Unsupported bundled POC campaign appearance API.");

                applyClan = targets[1];
                var plans = AccessTools.DeclaredField(synchronizer, "_clanChanges");
                var applyColors = AccessTools.DeclaredMethod(synchronizer, "ApplyClanColors");
                Type policy = targets[2].ReturnType;
                _policyCode = AccessTools.Property(policy, "ConfiguredBannerCode");
                _followColors = AccessTools.Property(policy, "FollowKingdomColors");
                _followBackground = AccessTools.Property(policy, "FollowKingdomBackgroundOnly");
                _primary = AccessTools.Property(policy, "ConfiguredPrimaryColor");
                _secondary = AccessTools.Property(policy, "ConfiguredSecondaryColor");
                if (plans == null || !typeof(IDictionary).IsAssignableFrom(plans.FieldType)
                    || _policyCode?.PropertyType != typeof(string) || _followColors?.PropertyType != typeof(bool)
                    || _followBackground?.PropertyType != typeof(bool) || _primary == null || _secondary == null
                    || FindClanPaletteBanner(PatchProcessor.GetOriginalInstructions(applyClan), applyColors) == null)
                    throw new InvalidOperationException("Unsupported bundled POC clan banner policy.");

                foreach (MethodInfo method in targets)
                {
                    patched.Add(method);
                    harmony.Patch(method, transpiler: new HarmonyMethod(transpiler));
                }
                harmony.Patch(writer, postfix: new HarmonyMethod(remember));
                foreach (MethodInfo method in palettes)
                {
                    paletteWriters.Add(method);
                    harmony.Patch(method, postfix: new HarmonyMethod(rememberPalette));
                }
                harmony.Patch(applyClan, postfix: new HarmonyMethod(afterClan));
                _clanPlans = plans;
                _readPolicy = targets[2];
                BellumCivileLogger.Log("Enabled bundled POC campaign banner compatibility.");
            }
            catch (Exception ex)
            {
                foreach (MethodInfo method in patched) harmony.Unpatch(method, transpiler);
                foreach (MethodInfo method in paletteWriters) harmony.Unpatch(method, rememberPalette);
                if (writer != null) harmony.Unpatch(writer, remember);
                if (applyClan != null)
                    harmony.Unpatch(applyClan, afterClan);
                _readPolicy = null;
                BellumCivileLogger.Log($"Bundled POC banner adapter unavailable: {ex.GetType().Name}: {ex.Message}");
            }
        }

        private static void RememberConfiguredRealmPalette(Kingdom __0) => ConfiguredRealmPalettes.GetValue(__0, _ => new object());

        internal static bool HasConfiguredRealmAppearance(Kingdom realm)
            => realm != null && (GetConfiguredBanner(realm) != null || ConfiguredRealmPalettes.TryGetValue(realm, out _));

        internal static bool TryReadClanPolicy(Clan clan, Kingdom kingdom, out string artwork, out bool recolor)
        {
            artwork = null;
            recolor = false;
            if (_synchronizer == null || _readPolicy == null || clan == null) return false;

            try
            {
                object policy = _readPolicy.Invoke(_synchronizer, new object[] { kingdom, clan, null });
                artwork = (string)_policyCode.GetValue(policy);
                recolor = (bool)_followColors.GetValue(policy) || (bool)_followBackground.GetValue(policy)
                    || _primary.GetValue(policy) != null || _secondary.GetValue(policy) != null;
                return true;
            }
            catch (TargetInvocationException)
            {
                // The compiled policy may not be ready during native initialization.
                return false;
            }
        }

        internal static void RefreshClanPolicyScope(Clan clan)
        {
            if (_synchronizer == null) return;
            if (_lastPolicyRealm.TryGetValue(clan, out PolicyRealm previous) && previous.Kingdom == clan.Kingdom) return;

            _lastPolicyRealm.GetValue(clan, _ => new PolicyRealm()).Kingdom = clan.Kingdom;
            // Bundled POC otherwise reuses the previous realm's cached policy on a clan transfer.
            (_clanPlans.GetValue(_synchronizer) as IDictionary)?.Remove(clan);
        }

        private static void AfterApplyClan(object __instance, Kingdom __0, Clan __1)
        {
            _synchronizer = __instance;
            Kingdom realm = __0 ?? __1.Kingdom;
            _lastPolicyRealm.GetValue(__1, _ => new PolicyRealm()).Kingdom = realm;
            var heraldry = BundledHeraldryBehavior.Current;
            if (heraldry != null && TryReadClanPolicy(__1, realm, out string code, out bool recolor)
                && !recolor && !string.IsNullOrWhiteSpace(code) && __1.ClanOriginalBanner?.BannerCode == code)
                heraldry.RememberHouse(__1, __1.ClanOriginalBanner);
        }

        private static CodeInstruction FindClanPaletteBanner(List<CodeInstruction> code, MethodInfo applyColors)
        {
            if (applyColors == null) return null;
            int call = code.FindIndex(i => i.Calls(applyColors));
            // The audited call pushes Clan.Banner, the change, this, the realm, and GetKingdomColors.
            MethodInfo banner = AccessTools.PropertyGetter(typeof(Clan), nameof(Clan.Banner));
            return call >= 5 && code[call - 5].Calls(banner) ? code[call - 5] : null;
        }

        private static Banner GetClanPaletteBanner(Clan clan)
        {
            Kingdom realm = clan.Kingdom;
            return realm?.RulingClan == clan && BundledHeraldryBehavior.Current?.ProtectsRealm(realm) == true
                ? clan.ClanOriginalBanner : clan.Banner;
        }

        private static IEnumerable<CodeInstruction> UseNativeRealmName(IEnumerable<CodeInstruction> instructions, MethodBase original)
        {
            var code = instructions.ToList();
            MethodInfo read = AccessTools.Method(typeof(DynamicKingdomTitleNameHelper), nameof(DynamicKingdomTitleNameHelper.GetNativeNameText));
            CodeInstruction paletteTarget = original.Name == "ApplyClan"
                ? FindClanPaletteBanner(code, AccessTools.DeclaredMethod(original.DeclaringType, "ApplyClanColors")) : null;
            foreach (CodeInstruction instruction in code)
            {
                if (instruction.Calls(NameGetter))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = read;
                }
                else if (ReferenceEquals(instruction, paletteTarget))
                {
                    // A clan palette must not change the separate arms of a Bellum-founded realm.
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = AccessTools.Method(typeof(BundledPocBannerCompatibility), nameof(GetClanPaletteBanner));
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
