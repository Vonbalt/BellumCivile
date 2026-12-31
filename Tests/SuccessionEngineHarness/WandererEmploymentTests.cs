using System;
using System.Runtime.Serialization;
using BellumCivile;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using WanderersInParties.Core;

// The provider's 1.5.8.1 settings live in the same assembly as its public API.
namespace WanderersInParties.Core
{
    internal static class ModSettings
    {
        internal static bool WandererContinuity { get; set; }
        internal static bool TavernCultureMatch { get; set; }
    }
}

internal static partial class CompanionLoyaltyTests
{
    private static Clan _employer;
    private static bool PlayerHouse(ref Clan __result) { __result = _employer; return false; }
    private static bool YearLength(ref int __result) { __result = 84; return false; }

    private static void Employ(Hero hero, Clan clan)
    {
        AccessTools.Field(typeof(Hero), "_clan").SetValue(hero, clan);
        AccessTools.Field(typeof(Hero), "_companionOf").SetValue(hero, clan);
    }

    private static class Provider
    {
        public static readonly int ApiVersion = 1;
        internal static Action<string, Hero, Clan, string> Listener;
        internal static string Result;
        internal static bool Angry, Pending;
        internal static int Requests;

        public static bool RegisterListener(string id, Action<string, Hero, Clan, string> listener)
        {
            if (id != "BellumCivile") return false;
            Listener = listener;
            return true;
        }

        public static bool RemoveListener(string id) => RegisterListener(id, null);
        public static bool IsLeaving(Hero hero) => Pending;

        public static string RequestRelease(string id, Hero hero, bool inAnger)
        {
            if (id != "BellumCivile") return "Refused";
            Requests++;
            Angry = inAnger;
            Pending = Result == "Pending";
            if (Result == "Released") Employ(hero, null);
            return Result;
        }
    }

    private static void TestEmployment(Action<bool, string> check, Harmony harmony)
    {
        void Getter(Type type, string name, string prefix) => harmony.Patch(AccessTools.PropertyGetter(type, name),
            prefix: new HarmonyMethod(typeof(CompanionLoyaltyTests), prefix));
        Getter(typeof(Clan), "PlayerClan", nameof(PlayerHouse));
        Getter(typeof(CampaignTime), "DaysInYear", nameof(YearLength));
        _employer = (Clan)FormatterServices.GetUninitializedObject(typeof(Clan));
        var hero = (Hero)FormatterServices.GetUninitializedObject(typeof(Hero));
        AccessTools.Field(typeof(Hero), "_heroState").SetValue(hero, Hero.CharacterStates.Active);
        AccessTools.PropertySetter(typeof(Hero), "Occupation").Invoke(hero, new object[] { Occupation.Wanderer });
        Employ(hero, _employer);

        check(WandererEmployment.Connect(null, null) == null && WandererEmployment.Connect(typeof(Clan), null) == null,
            "An absent or unrelated API does not interfere with Bellum departures");
        var bridge = WandererEmployment.Connect(typeof(Provider), (_, __, ___, ____) => { });
        ModSettings.WandererContinuity = true;
        ModSettings.TavernCultureMatch = false;
        check(bridge.PreserveWanderers && !bridge.ReplacesTownSwaps, "Read the optional module's live continuity setting");
        ModSettings.WandererContinuity = false;
        ModSettings.TavernCultureMatch = true;
        check(!bridge.PreserveWanderers && bridge.ReplacesTownSwaps, "Culture swaps and continuity are independent");
        bridge.Disconnect();
        check(Provider.Listener == null, "End of campaign removes the listener");

        var s = new CompanionService { Member = hero, Notice = ServiceNotice.Leaving, Exit = Parting.BrokenWord };
        var b = new CompanionLoyaltyBehavior();
        b.SyncData(new SavedCompany { Members = { s } });
        check(!b.RequestWandererRelease(s, 1, 0), "Standalone Bellum retains its departure");
        b.ConnectWanderers(typeof(Provider));
        Provider.Requests = 0;
        check(!b.RequestWandererRelease(s, 2, 0) && !b.RequestWandererRelease(s, 1, 1) && Provider.Requests == 0,
            "No single-person release for families or when adult children stay");
        Provider.Result = "Refused";
        check(!b.RequestWandererRelease(s, 1, 0) && s.ReleaseEmployer == null && !b.Refuses(hero),
            "A refused release leaves the local path available");
        Provider.Result = "Pending";
        check(b.RequestWandererRelease(s, 1, 0) && s.ReleaseEmployer == _employer && Provider.Angry && !b.Refuses(hero),
            "Broken word requests an angry departure but no rehire delay yet");
        b.DisconnectWanderers();
        _day = 200;
        b = new CompanionLoyaltyBehavior();
        b.SyncData(new SavedCompany { Members = { s } });
        b.ConnectWanderers(typeof(Provider));
        b.ReviewReleases();
        check(b.RequestWandererRelease(s, 1, 0) && Provider.Requests == 2 && b.Find(hero) == s,
            "Reload does not issue a second request while the provider owns departure");
        Employ(hero, null);
        Provider.Pending = false;
        Provider.Listener("Left", hero, _employer, "Released");
        check(b.Find(hero) == null && b.Refuses(hero), "Left starts the former employer's cooldown");
        _day = 283;
        Provider.Listener("Left", hero, _employer, "Released");
        check(b.Refuses(hero), "An angry release bars rehiring for a campaign year");
        _day = 284;
        check(!b.Refuses(hero), "A duplicate Left does not reset the deadline");
        Employ(hero, _employer);
        Provider.Listener("Hired", hero, _employer, "Hired");
        s = new CompanionService { Member = hero, Exit = Parting.Peaceful, Notice = ServiceNotice.Leaving };
        b.SyncData(new SavedCompany { Members = { s } });
        Provider.Result = "Released";
        check(b.RequestWandererRelease(s, 1, 0) && !Provider.Angry && b.Refuses(hero) && b.Find(hero) == null,
            "An immediate peaceful release is complete before the queued notice");
        _day += 30;
        check(!b.Refuses(hero), "A peaceful exit keeps the shorter Bellum delay");

        Employ(hero, _employer);
        s = new CompanionService { Member = hero };
        b.SyncData(new SavedCompany { Members = { s } });
        Provider.Listener("Leaving", hero, _employer, "Dismissal");
        check(s.ReleaseEmployer == _employer && s.Notice == ServiceNotice.Leaving, "An outside departure suspends loyalty events");
        Provider.Listener("ReleaseEnded", hero, _employer, "BecameLord");
        check(b.Find(hero) == null && !b.Refuses(hero), "Cancellation by promotion does not create a departure penalty");
        s = new CompanionService { Member = hero, ReleaseEmployer = _employer, Exit = Parting.Hostile, Notice = ServiceNotice.Leaving };
        b.SyncData(new SavedCompany { Members = { s } });
        var other = (Clan)FormatterServices.GetUninitializedObject(typeof(Clan));
        Employ(hero, other);
        Provider.Listener("Left", hero, _employer, "Request");
        Provider.Listener("Hired", hero, other, "");
        check(hero.Clan == other && b.Find(hero) == null && b.Refuses(hero),
            "A new employer before delivery does not bypass the former captain's waiting period");
        Employ(hero, _employer);
        Provider.Listener("Hired", hero, _employer, "");
        check(!b.Refuses(hero), "A confirmed return to the player clears the old cooldown");
        Provider.Listener("Left", hero, _employer, "Request");
        check(!b.Refuses(hero), "Ignore an obsolete Left after the companion has returned");
        s = new CompanionService { Member = hero, ReleaseEmployer = _employer, Exit = Parting.Hostile, Notice = ServiceNotice.Leaving };
        b.SyncData(new SavedCompany { Members = { s } });
        Employ(hero, null);
        b.ReviewReleases();
        check(b.Find(hero) == null && b.Refuses(hero), "An actual departure missed during load is reconciled once");
        Employ(hero, _employer);
        s = new CompanionService { Member = hero, ReleaseEmployer = _employer, Exit = Parting.Hostile, Notice = ServiceNotice.Leaving };
        b.SyncData(new SavedCompany { Members = { s } });
        b.DisconnectWanderers();
        b.ReviewReleases();
        check(s.ReleaseEmployer == null && s.Notice == ServiceNotice.Leaving && s.NextCheck == _day,
            "Removing the optional module resumes Bellum's unfinished departure");
    }
}
