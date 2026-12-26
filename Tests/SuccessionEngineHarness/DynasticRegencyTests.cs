using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BellumCivile;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Library;

internal static partial class ClanSwitchTests
{
    private static Hero _minor, _secondMinor;
    private static Hero[] _family;

    private static bool ResolveFamily(string __0, ref Hero __result)
    {
        __result = _family.FirstOrDefault(h => h.StringId == __0);
        return false;
    }

    private static bool InstallWard(Clan __0, Hero __1, ref bool __result)
    {
        __0.SetLeader(__1);
        __result = true;
        return false;
    }

    private static void RunDynasticRegency(Action<bool, string> check, Action<MethodInfo, string> replace,
        Clan house, Hero parent, Hero regent, Hero uncle, Action start, Action tick, Action reload, Func<bool> pending)
    {
        var type = typeof(RegencyBehavior);
        var instance = AccessTools.Property(type, "Instance");
        var original = instance.GetValue(null);
        var regencies = new RegencyBehavior();
        object Invoke(string method, params object[] args) => AccessTools.Method(type, method).Invoke(regencies, args);
        try
        {
            instance.SetValue(null, regencies);
            replace(AccessTools.Method(type, "ResolveHero"), nameof(ResolveFamily));
            replace(AccessTools.Method(type, "TryInstallClanLeader"), nameof(InstallWard));
            replace(AccessTools.Method(type, "EnsureWardAdulthood"), nameof(Yes));
            replace(AccessTools.Method(type, "ShowRegencyStarted"), nameof(Skip));
            replace(AccessTools.Method(type, "ShowRegencyEnded"), nameof(Skip));
            replace(AccessTools.Method(typeof(Hero), "GetSkillValue"), nameof(Skip));
            foreach (var skill in new[] { "Leadership", "Steward", "Charm" })
                replace(AccessTools.PropertyGetter(typeof(DefaultSkills), skill), nameof(Skip));

            var grandparent = Blank<Hero>();
            grandparent.StringId = "grandparent";
            var ward = _minor = Blank<Hero>();
            ward.StringId = "child";
            _family = new[] { ward, parent, regent, uncle, grandparent };
            Field(ward, "_clan", house);
            Field(ward, "_originClan", house);
            Field(ward, "_heroState", Hero.CharacterStates.NotSpawned);
            Field(ward, "_father", parent);
            Field(ward, "_mother", regent);
            Field(ward, "_children", new MBList<Hero>());
            Field(regent, "_father", null);
            Field(parent, "_children", new MBList<Hero> { ward });
            Field(parent, "_father", grandparent);
            Field(uncle, "_father", grandparent);
            Field(grandparent, "_children", new MBList<Hero> { parent, uncle });
            Field(house, "_heroesCache", new MBList<Hero> { parent, regent, ward });
            Field(parent, "_heroState", Hero.CharacterStates.Active);
            house.SetLeader(parent);
            Game.Current.PlayerTroop = parent.CharacterObject;
            Set(Campaign.Current, "PlayerDefaultFaction", house);
            Set(Campaign.Current, "MainParty", regent.PartyBelongedTo);
            Set(house, "IsMinorFaction", true);
            house.IsNoble = false; // Native starting house is a vassal despite its flags.
            _law = true;
            _rule = HouseSuccessionLaw.Primogeniture;
            var preview = CheatCommands.DynasticSuccession(new List<string>());
            check(preview.Contains("Minor heir") && !preview.Contains(uncle.StringId),
                "Primogeniture ranks the eight-year-old ahead of the uncle: " + preview);
            _law = false;
            preview = CheatCommands.DynasticSuccession(new List<string>());
            check(preview.Contains("Minor heir") && preview.Contains(uncle.StringId),
                "Free choice previews the regency and the eligible uncle");
            check((bool)Invoke("TryPreparePlayerSuccession", parent)
                && (Hero)Invoke("GetPendingPlayerSuccessionWard") == ward
                && (bool)Invoke("CanSelectPendingPlayerSuccessor", regent),
                "Free choice still offers the child's mother as caretaker before changing branches");
            check((bool)Invoke("TryCommitPreparedPlayerSuccession", regent) && regencies.GetLegalClanHead(house) == ward,
                "The legal heir is the child, not the appointed regent");
            house.SetLeader(regent);
            Game.Current.PlayerTroop = regent.CharacterObject;
            Field(parent, "_heroState", Hero.CharacterStates.Dead);
            RunWardPartition(check, house, parent, regent, ward);
            _law = true;
            start();
            check(!pending(), "An adult uncle cannot outrank a lawful child by outranking the regent");
            _law = false;
            start(); tick();
            check(pending() && _confirmation != null && _confirmation.Text.Contains(ward.StringId)
                && _confirmation.Text.Contains(regent.StringId) && _confirmation.Text.Contains(uncle.StringId),
                "The confirmation identifies the child, caretaker and cadet head");
            tick();
            check(!pending() && Hero.MainHero == regent && regencies.GetLegalClanHead(house) == ward,
                "Declining preserves the normal playable regency");
            _cheat = true;
            check(CheatCommands.TestClanSwitch(new List<string>()).Contains("regency"),
                "The console cannot bypass an ordinary regency");
            _cheat = false;
            start(); tick();
            _confirmation.AffirmativeAction();
            _minor = null;
            tick();
            check(!pending() && Hero.MainHero == regent, "A birthday cancels an outstanding branch choice");
            _minor = ward;
            start(); tick();
            _confirmation.AffirmativeAction();
            regencies.TryGetRegency(house, out var record);
            record.ReplaceRegent(parent, false);
            tick();
            check(!pending() && Hero.MainHero == regent, "A changed appointment cannot authorize transfer");
            record.ReplaceRegent(regent, true);
            start();
            reload();
            tick();
            check(_confirmation != null && _confirmation.Text.Contains(ward.StringId),
                "Saving retains the child's identity even for a generated caretaker");
            _confirmation.AffirmativeAction();
            tick();
            check(!pending() && Hero.MainHero == uncle && Clan.PlayerClan == uncle.Clan
                && !house.IsMinorFaction && house.Leader == regent && regencies.GetLegalClanHead(house) == ward,
                "Leaving the regency puts the same caretaker under NPC control");
            var stored = new CrownPlayerDepartureTests.Store();
            regencies.SyncData(stored);
            regencies = new RegencyBehavior();
            stored.IsLoading = true;
            regencies.SyncData(stored);
            reload();
            Invoke("ValidateRegencies", false);
            check(regencies.GetRegent(house) == regent && regencies.GetWard(house) == ward
                && regencies.IsGeneratedRegent(regent), "NPC maintenance retains the recorded regency after reload");
            _minor = null;
            Invoke("OnHeroComesOfAge", ward);
            check(house.Leader == regent, "The native birthday completes before leadership changes");
            Field(ward, "_heroState", Hero.CharacterStates.Active);
            Invoke("ProcessAdultWardHandovers");
            check(house.Leader == ward && !regencies.TryGetRegency(house, out _)
                && Hero.MainHero == uncle && Clan.PlayerClan == uncle.Clan
                && !(bool)AccessTools.Field(type, "_playerRegencyHandoverPending").GetValue(regencies),
                "The adult child takes over the original house without reclaiming the player");
            RunIncomingRegency(check, replace, house, parent, regent, ward, uncle, start, tick, reload, pending);
        }
        finally
        {
            _family = null;
            _minor = _secondMinor = null;
            instance.SetValue(null, original);
        }
    }
}
