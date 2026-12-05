using System;
using System.Reflection;
using System.Runtime.Serialization;
using BellumCivile;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;
using TaleWorlds.Localization;

internal static class StartingIndependentRealmTests
{
    private static Kingdom _crown, _isles;
    private static Clan _loyalists, _islanders;
    private static Hero _leader;
    private static Settlement _island;

    private static T Blank<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));
    private static bool Realms(ref MBReadOnlyList<Kingdom> __result) { __result = new MBReadOnlyList<Kingdom>(new[] { _crown, _isles }); return false; }
    private static bool Clans(ref MBReadOnlyList<Clan> __result) { __result = new MBReadOnlyList<Clan>(new[] { _loyalists, _islanders }); return false; }
    private static bool Settlements(ref MBReadOnlyList<Settlement> __result) { __result = new MBReadOnlyList<Settlement>(new[] { _island }); return false; }
    private static bool Ruler(Kingdom __instance, ref Clan __result) { __result = __instance == _isles ? _islanders : _loyalists; return false; }
    private static bool Realm(Clan __instance, ref Kingdom __result) { __result = __instance == _islanders ? _isles : _crown; return false; }
    private static bool Leader(Clan __instance, ref Hero __result) { __result = __instance == _islanders ? _leader : null; return false; }
    private static bool Owner(ref Clan __result) { __result = _islanders; return false; }
    private static bool PlaceName(ref TextObject __result) { __result = new TextObject("\u00b7 Islet \u00b7"); return false; }
    private static bool Town(ref bool __result) { __result = true; return false; }
    private static bool Capital(ref Settlement __result) { __result = _island; return false; }
    private static bool Now(ref CampaignTime __result) { __result = CampaignTime.Zero; return false; }
    private static bool Skip() => false;

    internal static void Run(Action<bool, string> check)
    {
        var harmony = new Harmony("bellum.tests.starting_independence");
        void Patch(MethodBase method, string prefix) => harmony.Patch(method,
            prefix: new HarmonyMethod(typeof(StartingIndependentRealmTests), prefix));
        var behavior = new FeudalTitleBehavior();
        var type = typeof(FeudalTitleBehavior);
        var config = type.Assembly.GetType("BellumCivile.FeudalTitleConfig", true);
        var configInstance = AccessTools.Field(config, "_instance");
        object priorConfig = configInstance.GetValue(null);
        try
        {
            configInstance.SetValue(null, null);
            _crown = Blank<Kingdom>(); _crown.StringId = "test_crown";
            _isles = Blank<Kingdom>(); _isles.StringId = "test_isles";
            _loyalists = Blank<Clan>(); _loyalists.StringId = "test_loyal_house";
            _islanders = Blank<Clan>(); _islanders.StringId = "test_isles_house";
            _leader = Blank<Hero>();
            _island = Blank<Settlement>(); _island.StringId = "test_island";
            Patch(AccessTools.PropertyGetter(typeof(Kingdom), "All"), nameof(Realms));
            Patch(AccessTools.PropertyGetter(typeof(Clan), "All"), nameof(Clans));
            Patch(AccessTools.PropertyGetter(typeof(Settlement), "All"), nameof(Settlements));
            Patch(AccessTools.PropertyGetter(typeof(Kingdom), "RulingClan"), nameof(Ruler));
            Patch(AccessTools.PropertyGetter(typeof(Clan), "Kingdom"), nameof(Realm));
            Patch(AccessTools.PropertyGetter(typeof(Clan), "Leader"), nameof(Leader));
            Patch(AccessTools.PropertyGetter(typeof(Settlement), "OwnerClan"), nameof(Owner));
            Patch(AccessTools.PropertyGetter(typeof(Settlement), "Name"), nameof(PlaceName));
            Patch(AccessTools.PropertyGetter(typeof(Settlement), "IsTown"), nameof(Town));
            Patch(AccessTools.PropertyGetter(typeof(CampaignTime), "Now"), nameof(Now));
            Patch(AccessTools.Method(type, "SelectKingdomCapital"), nameof(Capital));
            Patch(AccessTools.Method(type, "RememberRealmIdentity"), nameof(Skip));
            Patch(AccessTools.Method(type, "QueueServiceReviewForTitleAndChildren"), nameof(Skip));
            AccessTools.Method(type, "SelectStartingHierarchy").Invoke(behavior, new object[] { null });
            var backfill = AccessTools.Method(type, "BackfillAndRepairTitles");
            void Backfill(bool initial) => backfill.Invoke(behavior, new object[] { "test", initial, false });
            Backfill(true);

            const string fakeCrown = "bc_title_kingdom_test_isles";
            var source = behavior.GetTitle("test_duchy");
            var county = behavior.GetTitle("test_county");
            var barony = behavior.GetTitle("bc_title_barony_test_island");
            check(behavior.GetTitle(fakeCrown) == null && behavior.GetKingdomPoliticalTitle(_isles) == source
                && source.AssociatedKingdomId == _isles.StringId && source.ParentTitleId == "bc_title_kingdom_test_crown",
                "Startup binds the Isles to their duchy without creating a phantom Crown or losing their Scottish legal liege");
            check(county.AssociatedKingdomId == _crown.StringId && county.ParentTitleId == source.TitleId
                && barony.AssociatedKingdomId == _crown.StringId && barony.ParentTitleId == county.TitleId
                && barony.DeJureHolderClanId == _islanders.StringId && barony.DeFactoHolderClanId == _islanders.StringId,
                "Descendants keep their configured Scottish origin and native holders when the duchy becomes sovereign");
            check(barony.Name == "Islet", "ID-based baronies use the settlement name without the profile's decorative map glyphs");
            var drift = new FeudalDeJureDriftBehavior();
            AccessTools.Method(typeof(FeudalDeJureDriftBehavior), "RefreshFactionIndexes").Invoke(drift, null);
            var evaluate = AccessTools.Method(typeof(FeudalDeJureDriftBehavior), "EvaluateAndMaintainRecord");
            evaluate.Invoke(drift, new object[] { behavior, county });
            evaluate.Invoke(drift, new object[] { behavior, barony });
            check(drift.GetDriftForTitle(county.TitleId)?.TargetKingdomId == _isles.StringId
                && drift.GetDriftForTitle(barony.TitleId)?.TargetKingdomId == _isles.StringId,
                "The actual drift evaluator recognizes both the unintegrated county and barony under the independent duchy");
            county.SetAssociatedKingdom(_isles.StringId);
            Backfill(false);
            check(county.AssociatedKingdomId == _isles.StringId && barony.AssociatedKingdomId == _crown.StringId
                && behavior.GetTitle(fakeCrown) == null, "Later repair preserves drift and does not regenerate the Isles Crown");
        }
        finally
        {
            configInstance.SetValue(null, priorConfig);
            harmony.UnpatchAll(harmony.Id);
        }
    }
}
