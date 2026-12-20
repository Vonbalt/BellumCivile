using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using Proxy = BellumCivile.Behaviors.ProxyWarBehavior;

internal static class SubterfugeTests
{
    private sealed class Store : IDataStore
    {
        internal readonly Dictionary<string, object> Data = new Dictionary<string, object>();
        public bool IsSaving { get; set; } = true;
        public bool IsLoading => !IsSaving;
        public bool SyncData<T>(string key, ref T data)
        {
            if (IsSaving) Data[key] = data;
            else if (Data.TryGetValue(key, out object value)) data = (T)value;
            else return false;
            return true;
        }
    }

    internal static void Run(Action<bool, string> check)
    {
        check(!Proxy.ForeignParties("England", "York", "England", true), "Henry cannot finance York against England");
        check(Proxy.InvestigationChance(.2f, 1) == 1f && Proxy.InvestigationChance(.2f, 0) == .2f
            && Proxy.InvestigationChance(.2f, -1) == .1f && Proxy.InvestigationChance(.08f, -1) == .05f,
            "Only an arrest changes the plot roll; a mistake respects the discovery floor");
        check(!Proxy.ForeignParties("York", "York", "England", true), "Rebels cannot sponsor themselves");
        check(Proxy.ForeignParties("Scotland", "York", "England", true), "Third-party intervention");
        check(Proxy.ForeignParties("Scotland", "England", "England", false), "Ordinary foreign sabotage");
        check(!Proxy.ForeignParties("England", "England", "England", false), "No domestic sabotage");
        check(Proxy.SameMandate("James", "James", "England", "England", 6, true), "Active intervention");
        check(!Proxy.SameMandate("James", "James", "England", "York", 6, false), "Independence cancels aid");
        check(!Proxy.SameMandate("James", "James", "England", "England", 6, false), "Peace cancels aid");
        check(!Proxy.SameMandate("James", "James", "England", "France", 6, true), "Different victim invalidates intervention");
        check(!Proxy.SameMandate("James", "Robert", "England", "England", 3, false), "New sponsor cannot inherit a plot");
        check(!Proxy.SameMandate(null, "James", null, "England", 3, false), "Unknown legacy sponsor is recalled");
        check(!Proxy.WouldDefect(-1, 5, 100) && !Proxy.WouldDefect(0, 100, 100), "Dislike or intent alone is insufficient");
        check(Proxy.WouldDefect(-20, 75, 100) && !Proxy.WouldDefect(-20, 75, 120), "Defection follows configured intent threshold");
        check(Enumerable.Range(0, 24).Where(Proxy.EvaluationHour).SequenceEqual(new[] { 0, 8, 16 }), "One evaluation slot per eight hours");
        var days = Enumerable.Range(0, 500).Select(i => Proxy.InitialDelay("realm_" + i)).ToList();
        check(days.Min() == 5 && days.Max() == 20, "Staggered starting dates");
        check(Math.Abs(Proxy.Willingness(0, 0, 0, false, 0) - 0.35f) < 0.001f, "Neutral ruler willingness");
        check(Proxy.Willingness(1, -1, -1, true, -80) == 0.9f && Proxy.Willingness(-1, 1, 1, false, 0) == 0.05f,
            "Willingness caps");
        check(Proxy.TargetWeight(0, true, true, true, true, false, false) == 140, "Rival, claims, threat and civil war");
        check(Proxy.TargetWeight(60, false, false, false, false, false, false) == 0, "No unprovoked plot against close friend");
        check(Proxy.TargetWeight(0, false, false, false, false, true, false) == 0, "Hostage pact deters interference");
        var behavior = new Proxy();
        var cooldown = AccessTools.Method(typeof(Proxy), "GetCooldownForAction");
        check(Enumerable.Range(0, 10).Select(i => (int)cooldown.Invoke(null, new object[] { i }))
            .SequenceEqual(new[] {14,21,30,30,45,14,21,28,28,60}), "All action cooldowns preserved");
        var store = new Store();
        behavior.SyncData(store);
        ((Dictionary<string, string>)store.Data["BC_ProxyNpcTargets"])["Scotland"] = "York";
        ((Dictionary<string, string>)store.Data["BC_ProxyNpcVictims"])["Scotland"] = "England";
        ((Dictionary<string, string>)store.Data["BC_ProxyNpcPayers"])["Scotland"] = "James";
        ((Dictionary<string, int>)store.Data["BC_ProxyNpcActions"])["Scotland"] = 6;
        ((Dictionary<string, CampaignTime>)store.Data["BC_ProxyNpcReturns"])["Scotland"] = CampaignTime.Days(10);
        store.IsSaving = false;
        var loaded = new Proxy();
        loaded.SyncData(store);
        var saved = new Store();
        loaded.SyncData(saved);
        check(store.Data.Where(p => p.Key.StartsWith("BC_Proxy")).All(p => saved.Data[p.Key] == p.Value),
            "Pending mission data survives behavior save/load");
    }
}
