using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using BellumCivile;
using BellumCivile.Behaviors;
using BellumCivile.WarPeace;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;
using TaleWorlds.Library;
using TaleWorlds.Localization;

internal static class CampaignPlannerTests
{
    private static class Shrines
    {
        public static bool IsActive() => true;
        public static string HeroFaithId(string id) => "faith";
        public static string[] HolySiteFaiths(string id) => id == "fort" ? new[] { "faith" } : null;
    }

    private sealed class PriceOnly : DefaultArmyManagementCalculationModel
    {
        public override int CalculatePartyInfluenceCost(MobileParty leader, MobileParty party) => 35;
    }

    // Substitute only the body of the game's aggregator, which normally needs a live army roster.
    private static bool Aggregate(DefaultArmyManagementCalculationModel __instance, ref int __result)
    {
        __result = __instance is DynamicArmyManagementModel ? __instance.CalculatePartyInfluenceCost(null, null) : -1;
        return false;
    }

    // Same postfix signature as Traits of Calradia's army-will check.
    private static void ArmyCreationVeto(MobileParty __0, ref bool __result)
    {
        if (__0 != null) __result = false;
    }

    private sealed class CustomArmyModel : DefaultArmyManagementCalculationModel
    {
        internal MBList<MobileParty> Roster;
        internal bool Allow;
        internal int Calls;
        public override float MaximumDistanceToCallToArmy => 432f;
        public override int CalculatePartyInfluenceCost(MobileParty leader, MobileParty party) { Calls++; return 20; }
        public override int GetCohesionBoostInfluenceCost(Army army, int percentageToBoost = 100) => percentageToBoost + 1;
        public override int CalculateTotalInfluenceCost(Army army, float percentage) => 345;
        public override ExplainedNumber CalculateDailyCohesionChange(Army army, bool includeDescriptions = false)
            => new ExplainedNumber(4f);
        public override bool CanLordCreateArmy(MobileParty leader, out MBList<MobileParty> candidates)
        { candidates = Roster; return Allow; }
        public override bool CheckPartyEligibility(MobileParty party, out TextObject reason)
        { reason = new TextObject("Custom refusal"); return false; }
    }

    private static T Blank<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));
    private static T Field<T>(object obj, string name) => (T)AccessTools.Field(obj.GetType(), name).GetValue(obj);
    private static void Set(object obj, string name, object value) => AccessTools.Field(obj.GetType(), name).SetValue(obj, value);
    private static Kingdom Realm(string id) { var realm = Blank<Kingdom>(); realm.StringId = id; return realm; }
    private static Settlement _fort, _village;
    private static Kingdom _owner;
    private static Kingdom _besieger;
    private static readonly SiegeEvent Siege = Blank<SiegeEvent>();
    private static bool UnderSiege(ref SiegeEvent __result) { __result = Siege; return false; }
    private static bool BesiegingRealm(ref IFaction __result) { __result = _besieger; return false; }
    private static bool Find(string __0, ref Settlement __result)
    { __result = __0 == "fort" ? _fort : __0 == "village" ? _village : null; return false; }
    private static bool Faction(ref IFaction __result) { __result = _owner; return false; }
    private static bool Fort(Settlement __instance, ref bool __result) { __result = __instance == _fort; return false; }
    private static bool Village(Settlement __instance, ref bool __result) { __result = __instance == _village; return false; }

    internal static void Run(Action<bool, string> check, List<CampaignBehaviorBase> items, Kingdom realm,
        MobileParty ruler, MobileParty target, Clan claimant, Clan holder)
    {
        var starter = new CampaignGameStarter(null, null);
        // Native constructors read the full game's string catalog.
        var native = Blank<DefaultArmyManagementCalculationModel>();
        starter.AddModel(native);
        var vanilla = Blank<DynamicArmyManagementModel>();
        starter.AddModel(vanilla);
        check(vanilla.AverageCallToArmyCost == native.AverageCallToArmyCost
            && vanilla.PlayerMobilePartySizeRatioToCallToArmy == native.PlayerMobilePartySizeRatioToCallToArmy,
            "Native model retains its thresholds");
        var preceding = Blank<CustomArmyModel>();
        preceding.Roster = new MBList<MobileParty> { target };
        starter.AddModel(preceding);
        starter.AddModel(Blank<DynamicArmyManagementModel>());
        var model = starter.GetModel<ArmyManagementCalculationModel>();
        check(!model.CheckPartyEligibility(target, out var why) && why.ToString() == "Custom refusal"
            && !model.CanLordCreateArmy(ruler, out _), "Previous model retains its veto and explanation");
        preceding.Allow = true;
        var clan = target.LeaderHero.Clan;
        var factions = new FactionManagerBehavior();
        items.Add(factions);
        var bloc = Blank<FactionObject>();
        Set(bloc, "_parentKingdom", realm);
        Set(bloc, "_type", FactionType.Glory);
        Set(bloc, "_members", new List<Clan> { clan });
        Set(bloc, "_mood", -100f);
        Field<List<FactionObject>>(factions, "_activeFactions").Add(bloc);
        check(BellumIntegration.GetCourtMood(clan) == -100 && BellumIntegration.GetCourtMood(realm.RulingClan) == null
            && BellumIntegration.GetArmySummonsRefusalReason(ruler, target) == "RebelliousFaction"
            && !BellumIntegration.CanSummonArmyParty(ruler, target), "Faction refusal matches the actual summons rule");
        check(!model.CanLordCreateArmy(ruler, out var blocked) && blocked.Count == 0 && preceding.Roster.Count == 1,
            "Bellum filters the previous model's candidates without modifying its roster");
        check(model.CalculatePartyInfluenceCost(ruler, target) == 60 && preceding.Calls == 1,
            "Faction cost multiplier applied to custom cost exactly once");
        Set(bloc, "_mood", 70f);
        check(model.CanLordCreateArmy(ruler, out var ready) && ready.Single() == target,
            "Improved faction mood lets the approved party through");

        var peace = new WarPeaceRevampBehavior();
        items.Add(peace);
        var will = Field<Dictionary<string, float>>(peace, "_warWillByClanId");
        check(BellumIntegration.GetWarWill(clan) == BellumCivileOptions.WarWillInitial && will.Count == 0,
            "New house war will does not initialize a saved entry");
        will[clan.StringId] = 17f;
        check(BellumIntegration.GetWarWill(clan) == 17, "Planner sees raw war will");
        var heirs = new DynasticHeirBehavior();
        items.Add(heirs);
        var cache = Field<Dictionary<string, Hero>>(heirs, "_reigningDynasticHeirsByKingdom");
        check(BellumIntegration.GetRealmHeir(realm) == null && cache.Count == 0, "No succession calculation on a cache miss");
        cache[realm.StringId] = target.LeaderHero;
        check(BellumIntegration.GetRealmHeir(realm) == target.LeaderHero, "Recognized heir is read from the reigning dynasty");

        var patches = new Harmony("bellum.tests.campaign-planner");
        try
        {
            patches.Patch(AccessTools.DeclaredMethod(typeof(DynamicArmyManagementModel), "CanLordCreateArmy"),
                postfix: new HarmonyMethod(typeof(CampaignPlannerTests), nameof(ArmyCreationVeto)));
            check(!model.CanLordCreateArmy(ruler, out var vetoed) && vetoed.Single() == target,
                "A Traits-style postfix can veto army creation after Bellum filters the roster");

            void Patch(System.Reflection.MethodInfo method, string prefix) =>
                patches.Patch(method, prefix: new HarmonyMethod(typeof(CampaignPlannerTests), prefix));
            Patch(AccessTools.Method(typeof(DefaultArmyManagementCalculationModel), "CalculateTotalInfluenceCost"), nameof(Aggregate));
            Patch(AccessTools.Method(typeof(DefaultArmyManagementCalculationModel), "GetCohesionBoostInfluenceCost"), nameof(Aggregate));
            // Install both prefixes before Release can inline the native wrappers on first use.
            check(model.MaximumDistanceToCallToArmy == 432 && model.CalculateTotalInfluenceCost(null, 42) == 345
                && model.GetCohesionBoostInfluenceCost(null, 10) == 11 && model.CalculateDailyCohesionChange(null).ResultNumber == 4,
                "Registration preserves custom thresholds, totals, cohesion and boost cost");
            var prices = new CampaignGameStarter(null, null);
            prices.AddModel(Blank<PriceOnly>());
            prices.AddModel(Blank<DynamicArmyManagementModel>());
            var wrapped = prices.GetModel<ArmyManagementCalculationModel>();
            check(wrapped.CalculateTotalInfluenceCost(null, 10f) == 35 && wrapped.GetCohesionBoostInfluenceCost(null) == 35,
                "Inherited native totals dispatch through Bellum to custom party prices");
            Patch(AccessTools.Method(typeof(Settlement), "Find", new[] { typeof(string) }), nameof(Find));
            Patch(AccessTools.PropertyGetter(typeof(Settlement), "MapFaction"), nameof(Faction));
            Patch(AccessTools.PropertyGetter(typeof(Settlement), "IsFortification"), nameof(Fort));
            Patch(AccessTools.PropertyGetter(typeof(Settlement), "IsVillage"), nameof(Village));
            Patch(AccessTools.PropertyGetter(typeof(Settlement), "SiegeEvent"), nameof(UnderSiege));
            Set(Siege, "BesiegerCamp", Blank<BesiegerCamp>());
            Patch(AccessTools.PropertyGetter(typeof(BesiegerCamp), "MapFaction"), nameof(BesiegingRealm));
            _fort = Blank<Settlement>(); _fort.StringId = "fort";
            _village = Blank<Settlement>(); _village.StringId = "village";
            _owner = Realm("enemy");
            CheckWar(check, items, realm, _owner);
            CheckFeud(check, items, realm, claimant, holder);
        }
        finally
        {
            patches.UnpatchAll(patches.Id);
            _fort = _village = null;
            _owner = _besieger = null;
        }
    }

    private static void CheckWar(Action<bool, string> check, List<CampaignBehaviorBase> items, Kingdom realm, Kingdom enemy)
    {
        var scores = new WarScoreBehavior();
        var policy = new ForeignPolicyBehavior();
        items.Add(scores); items.Add(policy);
        string key = WarScoreRecord.PairKey(realm.StringId, enemy.StringId);
        var war = new WarScoreRecord(key, realm.StringId, enemy.StringId, 0,
            new[] { new WarScoreFiefSnapshotRecord("fort", enemy.StringId, "other", true, false) });
        Field<List<WarScoreRecord>>(scores, "_wars").Add(war);
        check(BellumIntegration.GetWarScore(realm, enemy) == 0 && BellumIntegration.GetWarScore(realm, realm) == null
            && BellumIntegration.GetWarAimType(realm, enemy) == "Battle" && !BellumIntegration.GetWarAimTargets(realm, enemy).Any(),
            "A war without a territorial aim has no arbitrary target");
        var declaration = new ActiveForeignWarRecord(key, realm.StringId, enemy.StringId, default, null, null, null, 0, 0, 0, 0);
        Field<List<ActiveForeignWarRecord>>(policy, "_activeWars").Add(declaration);
        var api = AccessTools.Field(typeof(PoliticalContextBehavior), "_api");
        var previous = api.GetValue(null);
        try
        {
            using (var faith = new CalradiaPolitics(null, typeof(Shrines), null))
            {
                api.SetValue(null, faith);
                declaration.SetPublicDeclarationMotive(new WarTargetMotive
                    { Type = WarTargetMotiveType.HolySiteRecovery, SubjectId = "fort", SiteFaithId = "faith" });
                MarshalCampaignPlan Plan() => MarshalCampaignPlan.Choose(realm, enemy, war,
                    declaration.PublicDeclarationMotiveType, declaration.PublicDeclarationSubjectId, declaration.SiteFaithId);
                var recovery = Plan();
                check(recovery.Goal == MarshalGoal.Sanctuary && recovery.Order == SanctuaryOrder.Recover &&
                    recovery.Targets.Single() == "fort" && recovery.Required == 1 &&
                    BellumIntegration.GetWarAimType(realm, enemy) == "HolySiteRecovery" &&
                    BellumIntegration.GetWarAimType(enemy, realm) == "Defend" &&
                    BellumIntegration.GetWarAimTargets(realm, enemy).Single() == _fort,
                    "A saved recovery names the same objective for the Marshal and campaign AI");
                _owner = realm;
                check(Plan().Order == SanctuaryOrder.Hold, "A new Marshal is not accountable for a previous capture");
                var quest = Blank<MarshalCampaignQuest>();
                quest.Realm = realm;
                quest.Enemy = enemy;
                Set(quest, "_targets", recovery.Targets);
                Set(quest, "_required", recovery.Required);
                Set(quest, "_goal", (int)recovery.Goal);
                Set(quest, "_siteFaithId", recovery.SiteFaithId);
                Set(quest, "_sanctuaryOrder", (int)recovery.Order);
                check(quest.Achieved && !quest.SanctuaryWithdrawn, "Any allied commander of our realm may recover the sanctuary");
                Set(quest, "_sanctuaryOrder", (int)SanctuaryOrder.Protect);
                check(!quest.Achieved && quest.SanctuaryWithdrawn, "Peace before the shrine choice cannot grant credit or blame");
                Set(quest, "_credit", (int)SanctuaryDeed.Overruled);
                check(!quest.Achieved && quest.SanctuaryWithdrawn && !quest.Disobeyed,
                    "Another lord acting against orders cannot cost the Marshal a campaign at peace");
                Set(quest, "_credit", (int)SanctuaryDeed.Disobeyed);
                check(!quest.Achieved && !quest.SanctuaryWithdrawn && quest.Disobeyed, "Personal defiance survives the treaty snapshot");
                Set(quest, "_credit", (int)SanctuaryDeed.Obeyed);
                check(quest.Achieved && !quest.SanctuaryWithdrawn, "The sanctuary was spared and the town is still held");
                _owner = enemy;
                check(!quest.Achieved && !quest.SanctuaryWithdrawn, "A respected shrine cannot substitute for holding the town");
                _owner = Realm("third");
                check(Plan().Goal == MarshalGoal.Battle && quest.SanctuaryWithdrawn && !BellumIntegration.GetWarAimTargets(realm, enemy).Any(),
                    "A third party taking the site invalidates even a cached aim");
                _owner = enemy;
                declaration.SetPublicDeclarationMotive(new WarTargetMotive
                    { Type = WarTargetMotiveType.WarAgainstHeresy, SubjectId = "fort", SiteFaithId = "changed" });
                check(Plan().Goal == MarshalGoal.Battle && BellumIntegration.GetWarAimType(realm, enemy) == "WarAgainstHeresy"
                    && !BellumIntegration.GetWarAimTargets(realm, enemy).Any(), "A changed site cannot redirect the saved faith");
                declaration.SetPublicDeclarationMotive(new WarTargetMotive { Type = WarTargetMotiveType.ReligiousEnmity });
                check(Plan().Required == 3 && BellumIntegration.GetWarAimType(realm, enemy) == "ReligiousEnmity"
                    && !BellumIntegration.GetWarAimTargets(realm, enemy).Any(), "No sanctuary means a field campaign");
                api.SetValue(null, null);
                check(MarshalCampaignPlan.Choose(realm, enemy, war, WarTargetMotiveType.HolySiteRecovery, "fort", "faith")
                    .Goal == MarshalGoal.Battle, "Removing Faiths leaves a playable wartime fallback");
            }
        }
        finally { api.SetValue(null, previous); _owner = enemy; }
        declaration.SetPublicDeclarationMotive(new WarTargetMotive { Type = WarTargetMotiveType.RichFrontierPrize, SubjectId = "fort" });
        var targets = BellumIntegration.GetWarAimTargets(realm, enemy);
        check(BellumIntegration.GetWarAimType(realm, enemy) == "Conquest" && BellumIntegration.GetWarAimType(enemy, realm) == "Defend"
            && targets.Single() == _fort && ReferenceEquals(targets, BellumIntegration.GetWarAimTargets(realm, enemy))
            && ((IList<Settlement>)targets).IsReadOnly, "Directional target snapshot is cached and read-only");
        _besieger = Realm("unrelated");
        check(!BellumIntegration.GetWarAimTargets(enemy, realm).Any(), "A different war's siege is not a defensive target");
        _besieger = realm;
        check(BellumIntegration.GetWarAimTargets(enemy, realm).Single() == _fort, "Live siege changes refresh the defensive list");
        declaration.SetPublicDeclarationMotive(new WarTargetMotive { Type = WarTargetMotiveType.RichFrontierPrize, SubjectId = "missing" });
        check(!BellumIntegration.GetWarAimTargets(realm, enemy).Any(), "Changed declaration cannot reuse a previous objective");
        war.AddBattleScore(10, 100);
        check(BellumIntegration.GetWarScore(realm, enemy) == 10 && BellumIntegration.GetWarScore(enemy, realm) == -10,
            "War score is relative to the caller");
        war.TryCreditVillageRaid("village", realm.StringId, 1, 10);
        check(BellumIntegration.GetRaidedVillages(realm, enemy).Single() == _village
            && !BellumIntegration.GetRaidedVillages(enemy, realm).Any(), "Only the credited side sees the raid");
        war.BeginParley(false, 3);
        check(BellumIntegration.IsPeacePending(realm, enemy), "Active parley is visible");
        declaration.SetPublicDeclarationMotive(new WarTargetMotive { Type = WarTargetMotiveType.RichFrontierPrize, SubjectId = "fort" });
        CheckClientWar(check, items, realm, enemy);
        war.MarkEnded(4);
        check(!BellumIntegration.IsPeacePending(realm, enemy) && BellumIntegration.GetWarScore(enemy, realm) == null
            && !BellumIntegration.GetWarAimTargets(realm, enemy).Any(), "Ended war cannot leak cached targets");
        var revolt = Blank<FactionObject>();
        Set(revolt, "_type", FactionType.Independence);
        Set(revolt, "_rebelKingdom", enemy);
        Set(revolt, "_parentKingdom", realm);
        Set(revolt, "_rebellionCreationCompleted", true);
        Field<List<FactionObject>>(items.OfType<FactionManagerBehavior>().Single(), "_activeFactions").Add(revolt);
        var civil = new WarScoreRecord(key, enemy.StringId, realm.StringId, 5, war.FiefSnapshots, WarScoreConflictType.CivilWar);
        Field<List<WarScoreRecord>>(scores, "_wars").Add(civil);
        check(BellumIntegration.GetParentRealm(enemy) == realm && BellumIntegration.GetSuzerain(enemy) == null
            && BellumIntegration.GetWarAimType(realm, enemy) == "Independence"
            && BellumIntegration.GetWarAimTargets(enemy, realm).Single() == _fort,
            "New civil war between the same realms uses the rebel's initial holdings without rolling a quest");
    }

    private static void CheckClientWar(Action<bool, string> check, List<CampaignBehaviorBase> items, Kingdom realm, Kingdom enemy)
    {
        var client = Realm("client");
        check(BellumIntegration.GetSuzerain(client) == null, "Missing client behavior has no overlord");
        var clients = new ClientKingdomBehavior();
        items.Add(clients);
        var records = Field<List<ClientKingdomRecord>>(clients, "_clients");
        records.Add(null);
        records.Add(new ClientKingdomRecord(client.StringId, realm.StringId, 0, true, 0));
        var principal = BellumIntegration.GetSuzerain(client);
        check(principal == realm && BellumIntegration.GetParentRealm(client) == null
            && BellumIntegration.GetSuzerain(realm) == null && BellumIntegration.GetSuzerain(null) == null,
            "Clientage is distinct from an internal war and has no reverse lookup");
        check(!BellumIntegration.IsPeacePending(client, enemy) && BellumIntegration.IsPeacePending(principal, enemy)
            && BellumIntegration.GetWarAimType(principal, enemy) == "Conquest"
            && BellumIntegration.GetWarAimTargets(principal, enemy).Single() == _fort,
            "The client's planner can see the principal war's peace talks and objective");
        check(records.Count == 2 && clients.RuntimeRevision == 0, "Planner lookups do not reconcile client records");
        Set(client, "_isEliminated", true);
        check(BellumIntegration.GetSuzerain(client) == null, "Eliminated client is ignored");
        Set(client, "_isEliminated", false);
        Set(realm, "_isEliminated", true);
        check(BellumIntegration.GetSuzerain(client) == null, "Eliminated overlord is ignored");
        Set(realm, "_isEliminated", false);
        records.Clear();
        check(BellumIntegration.GetSuzerain(client) == null, "Released client immediately loses its overlord");
    }

    private static void CheckFeud(Action<bool, string> check, List<CampaignBehaviorBase> items, Kingdom realm, Clan claimant, Clan holder)
    {
        var first = Realm("bc_feud_first"); var second = Realm("bc_feud_second");
        Set(claimant, "_kingdom", first); Set(holder, "_kingdom", second);
        var feuds = new ClaimFeudWarBehavior();
        items.Add(feuds);
        var feud = new ClaimFeudWarRecord("war", "feud", realm.StringId, first.StringId, second.StringId,
            "barony", claimant.StringId, holder.StringId, claimant.StringId, holder.StringId, "", "", 1);
        Field<List<ClaimFeudWarRecord>>(feuds, "_wars").Add(feud);
        var titles = items.OfType<FeudalTitleBehavior>().Single();
        var title = new FeudalTitleRecord("barony", "Seat", FeudalTitleType.Barony, holder.StringId, claimant.StringId,
            "", "fort", "", 0, 0);
        Field<Dictionary<string, FeudalTitleRecord>>(titles, "_titlesById").Add("barony", title);
        check(BellumIntegration.GetParentRealm(first) == realm && BellumIntegration.GetParentRealm(second) == realm
            && BellumIntegration.GetParentRealm(realm) == null && BellumIntegration.GetSuzerain(first) == null,
            "Both feud sides point to the liege without becoming clients");
        check(BellumIntegration.GetFeudTargets(first).Single() == _fort && BellumIntegration.ControlsFeudTargets(first) == true
            && BellumIntegration.ControlsFeudTargets(second) == false && BellumIntegration.ControlsFeudTargets(realm) == null,
            "Feud objectives use live de facto control and invert for the holder");
        var records = Field<Dictionary<string, FeudalTitleRecord>>(titles, "_titlesById");
        records["county"] = new FeudalTitleRecord("county", "County", FeudalTitleType.County,
            holder.StringId, holder.StringId, "", "fort", "", 0, 0);
        records["other"] = new FeudalTitleRecord("other", "Other", FeudalTitleType.Barony,
            holder.StringId, holder.StringId, "", "elsewhere", "", 0, 0);
        title.SetParentTitle("county");
        title.SetDeFactoParentTitle("county");
        records["other"].SetDeFactoParentTitle("county");
        Set(feud, "_targetTitleId", "county");
        var claims = Field<List<FeudalClaimRecord>>(titles, "_claims");
        foreach (string id in new[] { "county", "barony" })
            claims.Add(new FeudalClaimRecord("claim_" + id, claimant.StringId, id, FeudalClaimStrength.Strong,
                "test", "", "", 0, -1));
        AccessTools.Method(typeof(FeudalTitleBehavior), "RebuildRuntimeIndexes").Invoke(titles, new object[] { true, false });
        check(BellumIntegration.ControlsFeudTargets(first) == null && BellumIntegration.ControlsFeudTargets(second) == null,
            "A split county gives neither side control despite its nominal holder");
        records["other"].SetDeFactoHolder(claimant.StringId);
        check(BellumIntegration.ControlsFeudTargets(first) == true && BellumIntegration.ControlsFeudTargets(second) == false,
            "A change in the child majority immediately changes the controller");
        check(BellumIntegration.GetClaimedSettlements(claimant).Single() == _fort
            && !BellumIntegration.GetClaimedSettlements(holder).Any(), "Overlapping de jure claims resolve each holding once");
    }
}
