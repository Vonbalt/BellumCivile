using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BellumCivile;
using BellumCivile.Behaviors;
using BellumCivile.WarPeace;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;

internal static partial class WarReconciliationTests
{
    private static bool MilitaryStrength(Kingdom __instance, ref float __result)
    {
        __result = __instance.StringId == "liege" ? 5000 : __instance.StringId == "invader" ? 8000 : 2000;
        return false;
    }
    // Keep the real action prefixes; replace only the game-side effects that
    // require a world map and dispatch the corresponding campaign callback.
    private static bool StartStance(IFaction __0, IFaction __1, DeclareWarAction.DeclareWarDetail __2)
    {
        FactionManager.DeclareWar(__0, __1);
        AccessTools.Method(typeof(ClaimFeudWarBehavior), "ForeignWar").Invoke(
            Campaign.Current.GetCampaignBehavior<ClaimFeudWarBehavior>(), new object[] { __0, __1, __2 });
        return false;
    }
    private static bool EndStance(IFaction __0, IFaction __1)
    {
        FactionManager.SetNeutral(__0, __1);
        AccessTools.Method(typeof(ClaimFeudWarBehavior), "ForeignPeace").Invoke(
            Campaign.Current.GetCampaignBehavior<ClaimFeudWarBehavior>(),
            new object[] { __0, __1, MakePeaceAction.MakePeaceDetail.Default });
        return false;
    }

    private static void FeudingVassalCases(Action<bool, string> check, Manager manager,
        Func<string, Kingdom> realm, Action<MethodBase, string> patch, Harmony harmony)
    {
        var parent = realm("liege");
        var enemy = realm("invader");
        var a = realm("bc_feud_a");
        var b = realm("bc_feud_b");
        var feuds = new ClaimFeudWarBehavior();
        manager.AddBehavior(feuds);
        var wars = (List<ClaimFeudWarRecord>)AccessTools.Field(typeof(ClaimFeudWarBehavior), "_wars").GetValue(feuds);
        var feud = new ClaimFeudWarRecord("private", "petition", parent.StringId, a.StringId, b.StringId,
            "title", "a", "b", "a", "b", "", "", 0);
        wars.Add(feud);
        patch(AccessTools.PropertyGetter(typeof(Kingdom), "CurrentTotalStrength"), nameof(MilitaryStrength));
        foreach (var type in new[] { typeof(BellumCivile.Patches.ClientKingdomDeclareWarPatch),
            typeof(BellumCivile.Patches.ClientKingdomMakePeacePatch),
            typeof(BellumCivile.Patches.FeudingVassalDiplomacyPatch),
            typeof(BellumCivile.Patches.FeudingVassalPeacePatch) })
            check(harmony.CreateClassProcessor(type).Patch().Count > 0, type.Name + " binds to the installed game");
        harmony.Patch(AccessTools.Method(typeof(DeclareWarAction), "ApplyInternal"),
            prefix: new HarmonyMethod(typeof(WarReconciliationTests), nameof(StartStance)) { priority = Priority.Last });
        harmony.Patch(AccessTools.Method(typeof(MakePeaceAction), "ApplyInternal"),
            prefix: new HarmonyMethod(typeof(WarReconciliationTests), nameof(EndStance)) { priority = Priority.Last });
        FactionManager.DeclareWar(a, b);
        var bloc = FeudingVassals.Current;
        check(bloc.Parent(a) == parent && bloc.Parent(b) == parent && bloc.War(a) == feud,
            "Both claimants belong to their liege without real clientage");
        check(FeudingVassals.DefensiveStrength(parent) == 7000 && FeudingVassals.DefensiveStrength(a) == 7000,
            "The target includes half the strength of both houses exactly once");
        var prefix = AccessTools.Method(typeof(BellumCivile.Patches.ClientKingdomDeclareWarPatch), "Prefix");
        bool Declare(Kingdom from, Kingdom to, Kingdom expected)
        {
            var args = new object[] { from, to, DeclareWarAction.DeclareWarDetail.Default };
            return (bool)prefix.Invoke(null, args) && args[1] == expected;
        }
        check(Declare(enemy, a, parent) && Declare(enemy, b, parent), "A direct attack targets the liege");
        check(!Declare(parent, a, a) && !Declare(a, enemy, enemy) && Declare(a, b, b),
            "Neither a self-war nor independent foreign diplomacy is possible");
        DeclareWarAction.ApplyByDefault(enemy, a);
        check(enemy.IsAtWarWith(parent) && enemy.IsAtWarWith(a) && enemy.IsAtWarWith(b) && a.IsAtWarWith(b)
            && !parent.IsAtWarWith(a) && !parent.IsAtWarWith(b), "Both houses defend while the feud continues");
        check(!Declare(enemy, a, parent), "Attacking the second house does not declare the same war twice");
        var front = WarFrontReadinessService.Assess(enemy, realm("second_front"));
        check(front.ExistingForeignWarCount == 1 && front.ExistingEnemyStrength == 7000,
            "The whole invasion counts as one front");
        var peace = AccessTools.Method(typeof(BellumCivile.Patches.ClientKingdomMakePeacePatch), "Prefix");
        MakePeaceAction.Apply(a, enemy);
        check(a.IsAtWarWith(enemy), "No separate peace with a feuding house");
        check(FeudingVassals.ScorePair(a, b) == (a, b) && FeudingVassals.ScorePair(b, a) == (b, a),
            "A private engagement never credits the foreign ledger");
        check(FeudingVassals.ScorePair(a, enemy) == (parent, enemy)
            && FeudingVassals.ScorePair(enemy, b) == (enemy, parent),
            "Both directions of a foreign engagement use the Crown's war");
        check(!WarScoreBehavior.IsForeignWarPair(a, enemy) && WarScoreBehavior.IsForeignWarPair(parent, enemy),
            "Reconciliation cannot create a foreign tracker for either vassal");
        var invasion = new WarScoreRecord("invasion", enemy.StringId, parent.StringId, 0,
            new[] { new WarScoreFiefSnapshotRecord("castle", parent.StringId, "a", false, true),
                new WarScoreFiefSnapshotRecord("border", enemy.StringId, "foreign", false, true) });
        float Score(Kingdom castle, Kingdom border) => WarScoreBehavior.CalculateOccupationScoreFromOwners(
            invasion, id => (id == "castle" ? castle : border).StringId);
        check(Score(a, enemy) == 0 && Score(b, enemy) == 0, "Internal occupations earn no foreign war score");
        check(Score(enemy, enemy) == 10 && Score(a, b) == -10 && Score(enemy, a) == 0,
            "Invader and vassal conquests count once and cancel each other out");
        check(!ClaimFeudWarBehavior.IsPrivateEstate(feud, enemy) && ClaimFeudWarBehavior.IsPrivateEstate(feud, a)
            && ClaimFeudWarBehavior.IsPrivateEstate(feud, b), "Feud restoration cannot evict a foreign occupier");
        var saved = new WarScoreRecord(WarScoreRecord.PairKey(enemy.StringId, parent.StringId), enemy.StringId,
            parent.StringId, 0, new[] { new WarScoreFiefSnapshotRecord("castle", enemy.StringId, "invader", false, true) });
        var estate = new WarScoreFiefSnapshotRecord("castle", a.StringId, "owner", false, true);
        FeudingVassals.RecoverEstate(saved, estate, parent, enemy, false);
        check(saved.GetSnapshot("castle").OwnerKingdomId == enemy.StringId,
            "Reloading an existing war never rewrites its known opening ownership");
        FeudingVassals.RecoverEstate(saved, estate, parent, enemy, true);
        FeudingVassals.RecoverEstate(saved, estate, parent, enemy, false);
        check(saved.FiefSnapshots.Count == 1 && saved.GetSnapshot("castle").OwnerClanId == "owner"
            && WarScoreBehavior.CalculateOccupationScoreFromOwners(saved, _ => enemy.StringId) == 10,
            "An old invasion against a house keeps its occupation when the Crown intervenes");
        FactionManager.SetNeutral(enemy, a);
        bloc.Reconcile(false);
        check(enemy.IsAtWarWith(a), "A missing auxiliary stance is repaired");
        MakePeaceAction.Apply(parent, enemy);
        check(!enemy.IsAtWarWith(a) && !enemy.IsAtWarWith(b) && a.IsAtWarWith(b),
            "Foreign peace leaves the private war alone");
        var store = new Store();
        feuds.SyncData(store);
        store.IsLoading = true;
        feuds.SyncData(store);
        check(FeudingVassals.Current != bloc && FeudingVassals.Realm(b) == parent, "Reload rebuilds vassal membership");
        FactionManager.DeclareWar(enemy, b);
        FeudingVassals.Current.Reconcile(true);
        check(parent.IsAtWarWith(enemy) && a.IsAtWarWith(enemy) && b.IsAtWarWith(enemy),
            "A saved war against one house brings in the Crown and the other vassals");
        MakePeaceAction.Apply(enemy, parent);
        FactionManager.DeclareWar(enemy, b);
        FeudingVassals.Current.Reconcile(false);
        check(!parent.IsAtWarWith(enemy) && !b.IsAtWarWith(enemy),
            "Daily reconciliation cannot restart a settled war from a stray stance");

        var c = realm("bc_feud_c");
        var d = realm("bc_feud_d");
        var other = new ClaimFeudWarRecord("other", "second", enemy.StringId, c.StringId, d.StringId,
            "another", "c", "d", "c", "d", "", "", 0);
        wars.Add(other);
        feuds.SyncData(new Store());
        bloc = FeudingVassals.Current;
        FactionManager.DeclareWar(c, d);
        FactionManager.DeclareWar(parent, enemy);
        bloc.Mirror(parent, enemy, true);
        check(a.IsAtWarWith(c) && b.IsAtWarWith(d) && d.IsAtWarWith(a) && c.IsAtWarWith(b)
            && FeudingVassals.ScorePair(a, c) == (parent, enemy) && FeudingVassals.ScorePair(c, d) == (c, d),
            "Two warring lieges with simultaneous feuds share only the foreign front");
        var rebel = realm("enemy_rebels_civil");
        FactionManager.DeclareWar(parent, rebel);
        bloc.Mirror(parent, rebel, true);
        check(!a.IsAtWarWith(rebel) && !b.IsAtWarWith(rebel) && FeudingVassals.Realm(rebel) == rebel,
            "A civil war cannot automatically enlist feuding houses");
        var previous = ClientKingdomBehavior.Instance;
        try
        {
            var clients = new ClientKingdomBehavior();
            clients.SyncData(new Store());
            var overlord = realm("overlord");
            var records = (List<ClientKingdomRecord>)AccessTools.Field(typeof(ClientKingdomBehavior), "_clients").GetValue(clients);
            records.Add(new ClientKingdomRecord(parent.StringId, overlord.StringId, 0, false, 0));
            FactionManager.DeclareWar(enemy, overlord);
            check(FeudingVassals.ScorePair(enemy, b) == (enemy, overlord)
                && FeudingVassals.ScorePair(a, b) == (a, b), "Clientage above a liege preserves the principal war and private ledger");
            check(!clients.IsClientKingdom(a) && !clients.IsClientKingdom(b) && clients.GetClientRecords().Count == 1,
                "No tribute, integration or liberation relationship is created for a vassal");
        }
        finally
        {
            AccessTools.PropertySetter(typeof(ClientKingdomBehavior), "Instance").Invoke(null, new object[] { previous });
        }
        feud.SetActive(false);
        feuds.SyncData(new Store());
        check(FeudingVassals.Current.Parent(a) == null && FeudingVassals.Current.Parent(b) == null
            && FeudingVassals.Current.Parent(c) == enemy && FeudingVassals.DefensiveStrength(parent) == 5000,
            "Reintegration removes only the settled feud and its defensive weight");
        check(parent.IsAtWarWith(enemy) && Score(enemy, enemy) == 10 && Score(parent, enemy) == 0,
            "The invasion and its occupation survive private peace until restitution");
        check((bool)peace.Invoke(null, new object[] { a, enemy }), "A retired house can close its leftover stance");
        FeudingVassals.Retire(a);
        FeudingVassals.Retire(b);
        check(!a.IsAtWarWith(c) && !b.IsAtWarWith(enemy) && enemy.IsAtWarWith(parent) && c.IsAtWarWith(d),
            "Retiring empty banners clears only their stances");
        FactionManager.SetNeutral(parent, enemy);
        FeudingVassals.Current.Mirror(parent, enemy, false);
        check(!c.IsAtWarWith(parent) && !d.IsAtWarWith(parent) && c.IsAtWarWith(d),
            "Ending the invasion cannot end a remaining private war");
    }
}
