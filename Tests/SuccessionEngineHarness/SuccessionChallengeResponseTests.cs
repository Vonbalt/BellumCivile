using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using BellumCivile;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Library;

internal static class SuccessionChallengeResponseTests
{
    private static Clan _playerClan;
    private static Hero _mainHero;
    private static readonly List<MultiSelectionInquiryData> Ultimatums = new List<MultiSelectionInquiryData>();

    private static bool PlayerClan(ref Clan __result) { __result = _playerClan; return false; }
    private static bool MainHero(ref Hero __result) { __result = _mainHero; return false; }
    private static bool Yes(ref bool __result) { __result = true; return false; }
    private static bool Capture(MultiSelectionInquiryData __0) { Ultimatums.Add(__0); return false; }

    internal static void Run(Action<bool, string> check)
    {
        var harmony = new Harmony("bellum.tests.succession-challenge-response");
        void Patch(MethodBase target, string prefix) =>
            harmony.Patch(target, prefix: new HarmonyMethod(typeof(SuccessionChallengeResponseTests), prefix));
        try
        {
            Patch(AccessTools.PropertyGetter(typeof(Clan), nameof(Clan.PlayerClan)), nameof(PlayerClan));
            Patch(AccessTools.PropertyGetter(typeof(Hero), nameof(Hero.MainHero)), nameof(MainHero));
            Patch(AccessTools.Method(typeof(SuccessionChallengeBehavior), "ValidParticipants"), nameof(Yes));
            Patch(AccessTools.Method(typeof(SuccessionChallengeBehavior), "CanSettleChallengedCrown"), nameof(Yes));
            Patch(AccessTools.Method(typeof(MBInformationManager), nameof(MBInformationManager.ShowMultiSelectionInquiry)), nameof(Capture));

            TestPlayerRuler(check);
            TestNpcRuler(check);
        }
        finally { harmony.UnpatchAll(harmony.Id); }
    }

    private static void TestPlayerRuler(Action<bool, string> check)
    {
        foreach (var answer in new[] { SuccessionChallengePhase.CrownSettlement, SuccessionChallengePhase.WarRequired })
        {
            Ultimatums.Clear();
            var behavior = UltimatumAfterHouseDeparts(playerRules: true, out var record);

            Call(behavior, "ProcessChallengeInquiry");
            check(Ultimatums.Count == 1, $"A player ruler is shown the ultimatum before answering {answer}");

            var ultimatum = Ultimatums.Single();
            ultimatum.AffirmativeAction(ultimatum.InquiryElements.Where(e => answer.Equals(e.Identifier)).ToList());
            Call(behavior, "ProcessChallengeInquiry");
            check(Ultimatums.Count == 1 && !record.IsOpen, $"Answering {answer} after a house departs ends the ultimatum");
        }
    }

    private static void TestNpcRuler(Action<bool, string> check)
    {
        var behavior = UltimatumAfterHouseDeparts(playerRules: false, out var record);
        Call(behavior, "RecordNpcResponse", record, 0.5);
        check(!record.IsOpen, "An NPC ruler's ultimatum ends after a house departs");
    }

    private static SuccessionChallengeBehavior UltimatumAfterHouseDeparts(bool playerRules, out SuccessionChallengeRecord record)
    {
        var realm = Blank<Kingdom>();
        var rulingClan = Blank<Clan>();
        Set(realm, "_rulingClan", rulingClan);
        Set(realm, "_clans", new MBList<Clan>());
        Set(rulingClan, "_kingdom", realm);
        _playerClan = playerRules ? rulingClan : Blank<Clan>();
        _mainHero = Blank<Hero>();

        record = new SuccessionChallengeRecord
        {
            Realm = realm,
            Phase = SuccessionChallengePhase.AwaitingResponse,
            Demand = SuccessionChallengeDemand.Crown,
            Pledges = { new SuccessionPledgeRecord { Clan = Blank<Clan>() } }
        };
        var behavior = new SuccessionChallengeBehavior();
        Set(behavior, "_records", new List<SuccessionChallengeRecord> { record });
        return behavior;
    }

    private static T Blank<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));
    private static void Set(object owner, string field, object value) => AccessTools.Field(owner.GetType(), field).SetValue(owner, value);
    private static object Call(object owner, string method, params object[] args) => AccessTools.Method(owner.GetType(), method).Invoke(owner, args);
}
