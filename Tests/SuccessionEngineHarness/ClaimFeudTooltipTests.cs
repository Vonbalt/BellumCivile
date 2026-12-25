using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using BellumCivile;
using BellumCivile.Behaviors;
using BellumCivile.UI;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;

internal static class ClaimFeudTooltipTests
{
    private sealed class Manager : ICampaignBehaviorManager
    {
        internal ClaimFeudBehavior Feuds = new ClaimFeudBehavior();
        public T GetBehavior<T>() => Feuds is T item ? item : default;
        public IEnumerable<T> GetBehaviors<T>() => Enumerable.Empty<T>();
        public void LoadBehaviorData() { }
        public void RegisterEvents() { }
        public void AddBehavior(CampaignBehaviorBase behavior) => throw new NotSupportedException();
        public void ClearBehaviors() => throw new NotSupportedException();
        public void InitializeCampaignBehaviors(IEnumerable<CampaignBehaviorBase> behaviors) => throw new NotSupportedException();
        public void RemoveBehavior<T>() where T : CampaignBehaviorBase => throw new NotSupportedException();
    }

    private static Clan _vassal, _liege, _married, _ally;
    private static Hero _rival, _favored, _other;
    private static int _rolls;

    private static bool NoPlayer(ref Clan __result) { __result = null; return false; }
    private static bool Skip() => false;
    private static bool No(ref bool __result) { __result = false; return false; }
    private static bool NoDesire(ref float __result) { __result = 0f; return false; }
    private static bool Vassal(Clan __1, Clan __2, ref bool __result) { __result = __1 == _vassal && __2 == _liege; return false; }
    private static bool Marriage(Clan __0, Clan __1, ref bool __result) { __result = __0 == _married && __1 == _ally; return false; }
    private static bool Relation(Hero __instance, Hero __0, ref int __result)
    {
        __result = __instance == _rival && __0 == _favored ? 85 : __instance == _rival && __0 == _other ? 60 : 0;
        return false;
    }
    private static bool Roll(float __0, ref bool __result) { _rolls++; __result = true; return false; }
    private static T Blank<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));
    private static void Set(object target, string name, object value) => AccessTools.Field(target.GetType(), name).SetValue(target, value);
    private static List<TooltipProperty> Rows(BasicTooltipViewModel vm) =>
        ((Func<List<TooltipProperty>>)AccessTools.Field(typeof(BasicTooltipViewModel), "_tooltipProperties").GetValue(vm))();
    private static bool Contains(List<TooltipProperty> rows, string text) => rows.Any(row =>
        (row.DefinitionLabel ?? "").IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0
        || (row.ValueLabel ?? "").IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0);

    internal static void Run(Action<bool, string> check)
    {
        var harmony = new Harmony("bellum.test.claim_feud_tooltips");
        void Patch(MethodBase method, string name) => harmony.Patch(method, prefix: new HarmonyMethod(typeof(ClaimFeudTooltipTests), name));
        var manager = new Manager();
        var campaign = Blank<Campaign>();
        campaign.AddCampaignBehaviorManager(manager);
        var setCurrent = AccessTools.PropertySetter(typeof(Campaign), "Current");
        var previous = Campaign.Current;
        var setTitles = AccessTools.PropertySetter(typeof(FeudalTitleBehavior), "Instance");
        var previousTitles = FeudalTitleBehavior.Instance;
        var titles = new FeudalTitleBehavior();
        var realm = Blank<Kingdom>();
        realm.StringId = "feud_realm";
        var houses = new MBList<Clan>();
        Set(realm, "_clans", houses);
        Clan House(string name, float power)
        {
            var clan = Blank<Clan>();
            clan.StringId = name;
            Set(clan, "<Name>k__BackingField", new TextObject(name));
            Set(clan, "<CurrentTotalStrength>k__BackingField", power);
            Set(clan, "_kingdom", realm);
            var hero = Blank<Hero>();
            Set(hero, "_name", new TextObject("Lord of " + name));
            Set(hero, "_heroState", Hero.CharacterStates.Active);
            Set(clan, "_leader", hero);
            houses.Add(clan);
            return clan;
        }

        var claimant = House("Claimant", 392);
        var holder = House("Holder", 1787);
        realm.RulingClan = House("Crown", 3000);
        _liege = claimant;
        _vassal = House("Vassal House", 105);
        _ally = holder;
        _married = House("Married House", 210);
        var divided = House("Divided House", 310);
        _rival = divided.Leader;
        _favored = holder.Leader;
        _other = claimant.Leader;
        House("Neutral House", 600);
        var record = new ClaimFeudRecord("feud", realm.StringId, claimant.StringId, holder.StringId, "title",
            FeudalClaimStrength.Weak, 10f, 0f, "claim", "");
        var view = Blank<ClaimFeudItemVM>();
        Set(view, "_record", record);
        var claimantSide = new List<Clan> { claimant };
        var holderSide = new List<Clan> { holder };
        var prepare = AccessTools.Method(typeof(ClaimFeudItemVM), "RefreshFeudTooltips");
        var portrait = AccessTools.Method(typeof(ClaimFeudItemVM), "BuildFeudPortraitTooltip");
        List<TooltipProperty> Portrait(Clan clan, Clan leader) =>
            (List<TooltipProperty>)portrait.Invoke(view, new object[] { clan, leader,
                leader == claimant ? holder : claimant, new TextObject("Barony of Charas") });
        var mod = typeof(ClaimFeudBehavior).Assembly;
        var power = AccessTools.Method(mod.GetType("BellumCivile.RebellionPowerHelper"), "CalculateFactionPower");
        void Refresh()
        {
            view.ClaimantStrength = (int)(float)power.Invoke(null, new object[] { claimantSide });
            view.HolderStrength = (int)(float)power.Invoke(null, new object[] { holderSide });
            prepare.Invoke(view, new object[] { claimant, holder, claimantSide, holderSide });
        }

        try
        {
            setCurrent.Invoke(null, new object[] { campaign });
            setTitles.Invoke(null, new object[] { titles });
            Patch(AccessTools.PropertyGetter(typeof(Clan), "PlayerClan"), nameof(NoPlayer));
            Patch(AccessTools.Method(typeof(Hero), "GetRelation", new[] { typeof(Hero) }), nameof(Relation));
            Patch(AccessTools.Method(typeof(ClaimFeudBehavior), "IsDirectTitleVassalOf"), nameof(Vassal));
            Patch(AccessTools.Method(typeof(ClaimFeudBehavior), "AreCloseDynasticKin"), nameof(No));
            Patch(AccessTools.Method(typeof(ClaimFeudBehavior), "ShowFeudCallOutcome"), nameof(Skip));
            Patch(AccessTools.Method(typeof(ClaimFeudBehavior), "RollFeudCall"), nameof(Roll));
            Patch(AccessTools.Method(mod.GetType("BellumCivile.MarriageAllianceHelper"), "HasMarriageAlliance"), nameof(Marriage));
            Patch(AccessTools.Method(mod.GetType("BellumCivile.ClanFiefDesireHelper"), "CalculateRebelliousFiefDesirePressure"), nameof(NoDesire));
            Patch(AccessTools.Method(mod.GetType("BellumCivile.RelationMemoryService"), "ApplyChange"), nameof(Skip));

            _rolls = 0;
            Refresh();
            var left = Rows(view.ClaimantPowerHint);
            var right = Rows(view.HolderPowerHint);
            check(Contains(left, "No houses have pledged support") && Contains(left, "Vassal House") && Contains(left, "vassal of Claimant"),
                "Before the call, the claimant sees a projected vassal separately from pledged power");
            check(Contains(right, "Married House") && Contains(right, "marriage alliance with Holder")
                && Contains(right, "Divided House") && !Contains(left, "Divided House"),
                "Expected support uses the same side choice and reasons as the actual call");
            check(!Contains(right, "Neutral House") && _rolls == 0 && record.ClaimantSupporterIds == ""
                && view.ClaimantStrength == 392 && view.HolderStrength == 1787,
                "Forecasting never rolls, records a pledge, or adds forecast power to the bar");
            check(Contains(Rows(view.BalanceOfPowerHint), "At 100%") && Contains(Rows(view.BalanceOfPowerHint), "Expected support is not counted"),
                "Balance tooltip explains parity and excludes expected support");
            var pressing = Portrait(claimant, claimant);
            var defending = Portrait(holder, holder);
            check(pressing[0].DefinitionLabel == "Lord of Claimant" && Contains(pressing, "weak claim to the Barony of Charas, held by Holder")
                && defending[0].DefinitionLabel == "Lord of Holder" && Contains(defending, "defends its hold on the Barony of Charas against Claimant"),
                "Leader portraits identify the opposing houses, disputed title and claim strength");
            check(_rolls == 0 && !Contains(pressing, "Vassal House") && !Contains(defending, "Married House"),
                "Portraits do not roll or include expected supporters");
            var intensity = Rows(view.FeudIntensityHint);
            check(Contains(intensity, "Rising by") && Contains(intensity, "33%") && Contains(intensity, "66%")
                && Contains(intensity, "80%") && Contains(intensity, "100%"), "Intensity shows the live rate and four milestones");
            record.Pause(ClaimFeudState.Agitating, "civil war has suspended private litigation", 10f);
            check(Contains(Rows(view.FeudIntensityHint), "civil war has suspended private litigation")
                && !Contains(Rows(view.FeudIntensityHint), "Rising by"), "A paused feud shows the reason instead of a growth rate");
            record.Resume(11f);

            record.SetPressure(66f);
            record.MarkMilestonePassed(66f);
            var call = AccessTools.Method(typeof(ClaimFeudBehavior), "ResolveFeudCallsToArms");
            var args = new object[] { titles, record, claimant, holder, null, realm, null, null };
            call.Invoke(manager.Feuds, args);
            claimantSide = (List<Clan>)args[6];
            holderSide = (List<Clan>)args[7];
            _rival = null;
            Refresh();
            check(_rolls == 3 && claimantSide.Contains(_vassal) && holderSide.Contains(_married), "Actual calls roll once per eligible house");
            check(Contains(Rows(view.HolderPowerHint), "friendship with Holder") && !Contains(Rows(view.HolderPowerHint), "Expected support"),
                "After 66% the tooltip uses the reason at the call, even after current ties change");
            var savedField = AccessTools.Field(typeof(ClaimFeudRecord), "_supportReasons");
            check(savedField.GetCustomAttributes(false).Any(attr => attr.GetType().Name == "SaveableFieldAttribute"),
                "Call reasons are stored on the saveable record");
            var save = (Dictionary<string, int>)savedField.GetValue(record);
            savedField.SetValue(record, new Dictionary<string, int>(save));
            check(Contains(Rows(view.ClaimantPowerHint), "vassal of Claimant"), "Saved reasons round-trip as IDs");
            Set(_vassal, "_influence", 40f);
            var vassal = Portrait(_vassal, claimant);
            check(vassal.Any(row => row.DefinitionLabel == "Supports" && row.ValueLabel == "Claimant") && Contains(vassal, "feudal duty")
                && Contains(Portrait(_married, holder), "marriage alliance") && Contains(Portrait(divided, holder), "close friend"),
                "Both sides use the saved reason for each pledge even after relations change");
            check(vassal.Any(row => row.DefinitionLabel == "Clan Strength" && row.ValueLabel == "105")
                && vassal.Any(row => row.DefinitionLabel == "Influence" && row.ValueLabel == "40")
                && vassal.Any(row => row.DefinitionLabel == "Total Power" && row.ValueLabel == "145")
                && Portrait(claimant, claimant).Any(row => row.DefinitionLabel == "Total Power" && row.ValueLabel == "392"),
                "Portrait power combines only that house's military strength and influence");
            var savedReasons = (Dictionary<string, int>)savedField.GetValue(record);
            savedReasons[_vassal.StringId] = (int)Enum.Parse(mod.GetType("BellumCivile.CivilWarSolidarityReason"), "DynasticKin");
            var beforeWar = record.State;
            record.SetState(ClaimFeudState.DefiedPendingWar);
            check(Contains(Portrait(_vassal, claimant), "pledged its support to its kin"), "Pending war still describes a pledge");
            record.SetState(ClaimFeudState.WarActive);
            check(Contains(Portrait(_vassal, claimant), "taken up arms alongside its kin")
                && Contains(Portrait(_married, holder), "taken up arms") && Contains(Portrait(divided, holder), "taken up arms"),
                "Private war changes the wording without losing the reason for support");
            savedField.SetValue(record, null);
            check(Contains(Portrait(_married, holder), "taken up arms in the dispute"), "War without a saved reason has neutral wording");
            record.SetState(beforeWar);
            check(Contains(Portrait(_vassal, claimant), "pledged its support in the dispute") && _rolls == 3,
                "Legacy portraits do not infer motives from present ties or reroll calls");
            check(Contains(Rows(view.ClaimantPowerHint), "Reason not recorded") && Contains(Rows(view.ClaimantPowerHint), "Vassal House"),
                "Legacy saves keep their pledge without inventing a reason");
            for (int i = 0; i < 6; i++) claimantSide.Add(House("Extra House " + i, 80f - i));
            Refresh();
            var overflow = Rows(view.ClaimantPowerHint);
            check(overflow.Any(row => row.OnlyShowWhenNotExtended && row.DefinitionLabel.Contains("Other houses (2)"))
                && overflow.Any(row => row.OnlyShowWhenExtended && row.DefinitionLabel == "Extra House 5"),
                "Large feuds group overflow by default but retain every house in the extended tooltip");
            savedField.SetValue(record, save);
            AccessTools.Method(typeof(ClaimFeudRecord), "RecordWithdrawal").Invoke(record, new object[] { _vassal.StringId });
            check(!save.ContainsKey(_vassal.StringId), "Removing a pledge drops its saved reason");
            record.Reactivate(realm.StringId, FeudalClaimStrength.Strong, 10f, 12f, "claim", "");
            check(save.Count == 0, "A renewed feud does not carry over old pledge reasons");
            check(Contains(Portrait(claimant, claimant), "strong claim"), "A renewed feud displays the new claim strength");
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
            setTitles.Invoke(null, new object[] { previousTitles });
            setCurrent.Invoke(null, new object[] { previous });
        }
    }
}
