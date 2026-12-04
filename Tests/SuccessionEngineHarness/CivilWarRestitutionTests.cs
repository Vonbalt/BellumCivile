using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using BellumCivile;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;

internal static class CivilWarRestitutionTests
{
    private static T Empty<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));

    private sealed class SaveStore : IDataStore
    {
        private readonly Dictionary<string, object> _saved = new Dictionary<string, object>();
        public bool IsLoading { get; set; }
        public bool IsSaving => !IsLoading;
        public bool SyncData<T>(string key, ref T value)
        {
            if (IsSaving) _saved[key] = value;
            else if (_saved.TryGetValue(key, out object saved)) value = (T)saved;
            return _saved.ContainsKey(key);
        }
    }

    internal static void Run(Action<bool, string> check)
    {
        var demand = typeof(CivilWarRestitutionDemand);
        bool Keep(bool pact, float strength, float enthusiasm, float wars, int valor = 2, int honor = -1)
            => (bool)AccessTools.Method(demand, "ShouldKeep").Invoke(null, new object[] { pact, strength, enthusiasm, wars, valor, 0, honor, 25 });
        check(!Keep(true, 2, 100, 0), "Even a fearless, much stronger occupier returns the holdings while pledged to peace");
        check(!Keep(false, 0.7f, 100, 0) && !Keep(false, 2, 35, 0), "Lack of strength or enthusiasm means unconditional return");
        check(!Keep(false, 1, 55, 0, 0, 1), "An evenly matched cautious ruler returns the holdings");
        check(Keep(false, 1.35f, 65, 0) && !Keep(false, 1.35f, 65, 2), "A bold stronger ruler can keep holdings, unless overextended");

        var crown = Empty<Kingdom>(); var occupier = Empty<Kingdom>(); var other = Empty<Kingdom>();
        crown.StringId = "crown"; occupier.StringId = "occupier"; other.StringId = "rebel";
        var pact = new HostagePactRecord { FirstRealm = crown, SecondRealm = occupier };
        var unconfirmed = new HostagePactRecord { FirstRealm = crown, SecondRealm = occupier };
        var context = demand.Assembly.GetType("BellumCivile.RestitutionWarContext", true);
        var opening = new WarScoreFiefSnapshotRecord("castle", "crown", "old_house", false, true);
        var scope = Activator.CreateInstance(context, BindingFlags.NonPublic | BindingFlags.Instance, null,
            new object[] { crown, occupier, new[] { opening }, pact }, null);
        object For(Kingdom first, Kingdom second) => AccessTools.Method(context, "For").Invoke(null, new object[] { first, second });
        object Breaker(HostagePactRecord value) => AccessTools.Method(context, "PactBreaker").Invoke(scope, new object[] { value });
        void RunWithScope(Action action) => AccessTools.Method(context, "Run").Invoke(scope, new object[] { action });
        check(For(crown, occupier) == null, "No restitution context exists before the native declaration");
        try
        {
            RunWithScope(() =>
            {
                check(For(crown, occupier) == scope && For(occupier, crown) == null && For(crown, other) == null,
                    "Only the exact Crown-to-occupier declaration carries restitution, not a simultaneous call to war");
                check(Breaker(pact) == occupier && Breaker(unconfirmed) == null,
                    "Only the confirmed hostage pact attributes the breach to the withholding realm");
                throw new InvalidOperationException("interrupted declaration");
            });
        }
        catch (TargetInvocationException ex) when (ex.InnerException is InvalidOperationException) { }
        check(For(crown, occupier) == null && pact.Phase == HostagePactPhase.Preparing,
            "An interrupted declaration leaves no leaked scope and does not alter the pact on its own");

        WarScoreFiefSnapshotRecord Held(string id, string realm) => new WarScoreFiefSnapshotRecord(id, realm, realm + "_house", false, true);
        var carry = AccessTools.Method(typeof(WarScoreRecord), "CarryRestitutionBaseline");
        void Carry(WarScoreRecord war, string fief, float? siege, bool newWar = false)
            => carry.Invoke(war, new object[] { Held(fief, "crown"), "occupier", siege, newWar });
        var existing = new WarScoreRecord("crown|occupier", "occupier", "crown", 20,
            new[] { Held("prior-occupation", "occupier"), Held("later-occupation", "occupier"), Held("third-party-title", "stranger"), Held("existing", "crown") });
        existing.AddBattleScore(12, 40);
        Carry(existing, "prior-occupation", 15);
        Carry(existing, "later-occupation", 21);
        Carry(existing, "third-party-title", 15);
        Carry(existing, "existing", 15);
        Carry(existing, "new", null);
        Carry(existing, "new", null);
        check(existing.FiefSnapshots.Count == 5 && existing.GetSnapshot("new").OwnerKingdomId == "crown"
            && existing.GetSnapshot("prior-occupation").OwnerKingdomId == "crown"
            && existing.GetSnapshot("later-occupation").OwnerKingdomId == "occupier"
            && existing.GetSnapshot("third-party-title").OwnerKingdomId == "stranger"
            && existing.GetSnapshot("existing").OwnerKingdomId == "crown" && existing.BattleScore == 12 && existing.AttackerKingdomId == "occupier",
            "Existing war absorbs only the disputed baseline, retaining its orientation, history and other ownership facts");
        var fresh = new WarScoreRecord("crown|occupier", "crown", "occupier", 20,
            new[] { Held("old-occupation", "occupier"), Held("undisputed", "occupier") });
        Carry(fresh, "old-occupation", null, newWar: true);
        check(fresh.GetSnapshot("old-occupation").OwnerKingdomId == "crown" && fresh.GetSnapshot("undisputed").OwnerKingdomId == "occupier"
            && fresh.BattleScore == 0 && fresh.Events.Count == 0, "The opening tracker can correct an already existing occupation without importing any old war events");

        var town = new WarScoreFiefSnapshotRecord("old-town", "crown", "old_house", true, false);
        carry.Invoke(fresh, new object[] { town, "occupier", null, true });
        var owners = new Dictionary<string, string> { ["old-occupation"] = "occupier", ["old-town"] = "occupier", ["undisputed"] = "occupier" };
        Func<string, string> currentOwner = id => owners[id];
        float Score() => (float)AccessTools.Method(typeof(WarScoreBehavior), "CalculateOccupationScoreFromOwners")
            .Invoke(null, new object[] { fresh, currentOwner });
        check(Score() == -25f, "The defender occupier opens with +25 from the inherited town and castle, without moving either owner");
        owners["old-town"] = "crown";
        check(Score() == -10f, "Taking back the town removes its +15");
        owners["old-occupation"] = "third-party";
        check(Score() == 0f, "An unrelated third-party takeover removes the rest of the occupier's territorial leverage");

        var behavior = new CivilWarResolutionBehavior();
        var behaviorType = typeof(CivilWarResolutionBehavior);
        var pending = AccessTools.Field(behaviorType, "_pendingReunifications");
        var savedDemands = AccessTools.Field(behaviorType, "_restitutionDemands");
        var queued = new CivilWarRestitutionDemand { Rebel = other, Crown = crown, Occupier = occupier, ReturnAgreed = true };
        queued.Holdings.Add(town);
        var store = new SaveStore();
        AccessTools.Method(behaviorType, "QueuePendingRebelCleanup").Invoke(behavior, new object[] { other, crown, true });
        ((List<CivilWarRestitutionDemand>)savedDemands.GetValue(behavior)).Add(queued);
        behavior.SyncData(store);
        store.IsLoading = true;
        var loaded = new CivilWarResolutionBehavior(); loaded.SyncData(store);
        check(((List<string>)pending.GetValue(loaded)).SequenceEqual(new[] { "rebel" })
            && ((List<CivilWarRestitutionDemand>)savedDemands.GetValue(loaded)).Single().ReturnAgreed,
            "Deferred reunification and an agreed but not yet completed return survive SyncData");
        var recognize = AccessTools.Method(behaviorType, "RecognizeRatifiedRestitutionHoldings");
        var unrelated = new TreatyTermRecord(TreatyTermType.TransferFief, 1, "old-town", fromKingdomId: "third-party", toKingdomId: "occupier");
        recognize.Invoke(loaded, new object[] { new[] { unrelated } });
        check(queued.Holdings.Count == 1, "An unrelated realm cannot ratify away the Crown's restitution demand");
        var accepted = new TreatyTermRecord(TreatyTermType.TransferFief, 1, "old-town", fromKingdomId: "crown", toKingdomId: "occupier");
        recognize.Invoke(loaded, new object[] { new[] { accepted } });
        check(queued.Holdings.Count == 0, "A ratified concession of the disputed fief cancels that holding in the demand");
    }
}
