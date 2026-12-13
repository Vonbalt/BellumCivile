using System;
using System.Collections.Generic;
using System.Linq;
using BellumCivile.Behaviors;

internal static class FuryTests
{
    internal static void Run(Action<bool, string> check)
    {
        foreach (int mood in new[] { -21, -20, 0, 20, 21 })
        {
            var record = new FuryService { ReviewDay = 15 };
            var changes = new List<int>();
            var warnings = new List<int>();
            for (int day = 1; day <= 90; day++)
            {
                int delta = record.Review(day, mood, 1, false, false, out bool warning);
                if (warning) warnings.Add(day);
                if (day % 15 == 0) changes.Add(delta);
                else if (delta != 0) throw new Exception("Early verdict");
            }
            check(warnings.SequenceEqual(new[] { mood < -20 ? 7 : 15 }), "One Fury warning " + mood);
            int[] expected = mood < -20 ? new[] { -2, -5, -5, -5, -5, -5 }
                : mood > 20 ? new[] { 0, -2, -2, -5, -5, -5 } : new[] { 0, -2, -5, -5, -5, -5 };
            check(changes.SequenceEqual(expected), "90 day Fury schedule " + mood);
        }

        check(FuryService.BattleCredit(true, false, 199) == 2 && FuryService.BattleCredit(true, false, 200) == 3
            && FuryService.BattleCredit(false, false, 300) == 2 && FuryService.BattleCredit(true, true, 30) == 3, "Battle credit");
        check(FuryService.Severity(2, 1, false) == .5f && FuryService.Severity(-1, -2, true) == 2.3f, "Personality");
        check(FuryService.Limit(3, 29) == 1 && FuryService.Limit(-8, -48) == -2
            && FuryService.Limit(-3, -60) == 0 && FuryService.Limit(3, 30) == 0, "Memory caps");
        var r = new FuryService { ReviewDay = 15, Warned = true, IdleDays = 40 };
        r.Credit(1, 9);
        r.Credit(3, 10);
        r.Credit(2, 14);
        check(!r.Warned && r.IdleDays == 0 && r.Review(15, -30, 2, false, false, out _) == 3
            && r.Review(15, -30, 2, false, false, out _) == 0 && r.ReviewDay == 30, "One verdict per house");
        r.Credit(1, 30);
        check(r.Review(30, 0, 1.5f, false, false, out _) == 0 && r.IdleDays == 0, "Paranoid army service");
        r.Credit(3, 43);
        check(r.Review(45, 0, 1, false, true, out _) == 0 && r.Best == 0, "Marshal assignment supersedes service");
        r.IdleDays = 60;
        r.Warned = true;
        r.RecoverUntil = 60;
        check(r.Review(60, 0, 1, false, false, out _) == 0 && r.Review(75, 0, 1, true, false, out _) == 0
            && r.Review(90, 0, 1, false, true, out _) == 0 && r.IdleDays == 60, "Exemptions pause negligence");
        r.ForeignBattle = true;
        check(r.Review(105, 0, 1, false, false, out _) == 0 && r.IdleDays == 60
            && r.Review(106, 0, 1, false, false, out _) == 0 && r.IdleDays == 61
            && r.Review(120, 0, 2, false, false, out _) == -10,
            "Foreign service pauses, then resumes");
        var manager = new FactionManagerBehavior();
        var service = typeof(FactionManagerBehavior).GetMethod("ServiceFor",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        var house = (TaleWorlds.CampaignSystem.Clan)System.Runtime.Serialization.FormatterServices
            .GetUninitializedObject(typeof(TaleWorlds.CampaignSystem.Clan));
        var realm = (TaleWorlds.CampaignSystem.Kingdom)System.Runtime.Serialization.FormatterServices
            .GetUninitializedObject(typeof(TaleWorlds.CampaignSystem.Kingdom));
        var first = (FuryService)service.Invoke(manager, new object[] { house, realm, 8 });
        first.Credit(3, 12);
        var second = (FuryService)service.Invoke(manager, new object[] { house, realm, 13 });
        check(first == second && second.ReviewDay == 23 && second.Best == 3, "New rebellion preserves existing review");
        var store = new MarshalCampaignTests.Store();
        manager.SyncData(store);
        store.IsLoading = true;
        var loaded = new FactionManagerBehavior();
        loaded.SyncData(store);
        var resumed = (FuryService)service.Invoke(loaded, new object[] { house, realm, 14 });
        check(resumed.ReviewDay == 23 && resumed.Best == 3, "Saved review preserves deadline and credit");
    }
}
