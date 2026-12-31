using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BellumCivile;
using HarmonyLib;
using TaleWorlds.SaveSystem;
using TaleWorlds.SaveSystem.Definition;

internal static class IntegrationSaveDefinitionTests
{
    private static readonly Type[] Records = { typeof(BellumIntegration).Assembly.GetType("BellumCivile.PartitionCompletionRecord"),
        typeof(BellumIntegration).Assembly.GetType("BellumCivile.PartitionRecipientRecord"),
        typeof(BellumIntegration).Assembly.GetType("BellumCivile.IntegrationVoteRecord"),
        typeof(BellumIntegration).Assembly.GetType("BellumCivile.DefensivePactThreatLedger"),
        typeof(BellumIntegration).Assembly.GetType("BellumCivile.DefensivePactMemberRecord"),
        typeof(BellumIntegration).Assembly.GetType("BellumCivile.DefensivePactCallRecord"),
        typeof(BellumIntegration).Assembly.GetType("BellumCivile.DefensivePactRecord"),
        typeof(BellumIntegration).Assembly.GetType("BellumCivile.DefensivePactTreatyTermFact"),
        typeof(BellumIntegration).Assembly.GetType("BellumCivile.DefensivePactTreatyJournal"),
        typeof(BellumIntegration).Assembly.GetType("BellumCivile.DefensivePactJoinDecision"),
        typeof(BellumIntegration).Assembly.GetType("BellumCivile.DefensivePactJoinDecision+JoinOutcome"),
        typeof(BellumIntegration).Assembly.GetType("BellumCivile.CouncilAppointmentResultRecord"), typeof(CivilWarGraceRecord),
        typeof(TreatyTermRecord), typeof(TreatyHostageRecord), typeof(RestoredRealmCreationRecord), typeof(CivilWarCollapseRecord), typeof(RegencyRecord), typeof(CourtTitleGrantRecord),
        typeof(TitleAcquiredMapNotification), typeof(CourtTermPreparationRecord), typeof(InternalPeaceCourierNotice), typeof(CivilWarRestitutionDemand),
        typeof(CourtClientMotionRecord), typeof(CourtClientMotionDecision), typeof(CourtClientMotionDecision.MotionOutcome), typeof(ClientKingdomRecord),
        typeof(ClaimFeudRecord), typeof(SuccessionDispatch), typeof(BellumCivile.Behaviors.CompanionService),
        typeof(BellumCivile.Behaviors.WanderingHousehold), typeof(BellumCivile.Behaviors.CompanyServiceRecord) };
    private static Type ContainerOf(Type record) => record == typeof(CourtTermPreparationRecord) || record == typeof(InternalPeaceCourierNotice)
        ? typeof(Dictionary<,>).MakeGenericType(typeof(string), record) : typeof(List<>).MakeGenericType(record);
    private static bool OnlyLists(Type type) => type == typeof(Dictionary<string, int>) || Records.Any(record => type == ContainerOf(record));
    internal static void Run(Action<bool, string> check)
    {
        var context = new DefinitionContext();
        var initialize = AccessTools.Method(typeof(SaveableTypeDefiner), "Initialize");
        var basic = new SaveableBasicTypeDefiner(); initialize.Invoke(basic, new object[] { context });
        AccessTools.Method(typeof(SaveableBasicTypeDefiner), "DefineBasicTypes").Invoke(basic, null);
        var definer = new BellumCivileSaveDefiner(); initialize.Invoke(definer, new object[] { context });
        var harmony = new Harmony("bellum.tests.integration.save_definitions");
        try
        {
            harmony.Patch(AccessTools.Method(typeof(SaveableTypeDefiner), "ConstructContainerDefinition"),
                prefix: new HarmonyMethod(typeof(IntegrationSaveDefinitionTests), nameof(OnlyLists)));
            // Startup registers every class and enum in the same context before resolving containers.
            AccessTools.Method(typeof(BellumCivileSaveDefiner), "DefineClassTypes").Invoke(definer, null);
            AccessTools.Method(typeof(BellumCivileSaveDefiner), "DefineEnumTypes").Invoke(definer, null);
            check(context.TryGetTypeDefinition(new TypeSaveId(BellumCivileSaveDefiner.SaveBaseId + 178))?.Type == typeof(CrownChange)
                && context.TryGetTypeDefinition(new TypeSaveId(BellumCivileSaveDefiner.SaveBaseId + 182))?.Type == typeof(BellumCivile.Behaviors.CompanionService)
                && context.TryGetTypeDefinition(new TypeSaveId(BellumCivileSaveDefiner.SaveBaseId + 183))?.Type == typeof(BellumCivile.Behaviors.WanderingHousehold),
                "Retainer service record preserves the existing CrownChange save ID");
            check(context.TryGetTypeDefinition(new TypeSaveId(BellumCivileSaveDefiner.SaveBaseId + 184))?.Type ==
                typeof(BellumCivile.Behaviors.CompanionRequestQuest), "Companion request journal has its own native save ID");
            check(context.TryGetTypeDefinition(new TypeSaveId(BellumCivileSaveDefiner.SaveBaseId + 185))?.Type ==
                typeof(BellumCivile.Behaviors.CompanyServiceRecord), "Mercenary service history has a separate save ID");
            check(context.TryGetTypeDefinition(new TypeSaveId(BellumCivileSaveDefiner.SaveBaseId + 171))?.Type == typeof(CouncilBrief)
                && context.TryGetTypeDefinition(new TypeSaveId(BellumCivileSaveDefiner.SaveBaseId + 172))?.Type == typeof(CouncilErrandQuest),
                "Council offer and journal quest have separate, registered save IDs");
            check(context.TryGetTypeDefinition(new TypeSaveId(BellumCivileSaveDefiner.SaveBaseId + 163))?.Type
                    == typeof(BellumCivileSaveDefiner).Assembly.GetType("BellumCivile.RebelFiefDisposition", true)
                && context.TryGetTypeDefinition(new TypeSaveId(BellumCivileSaveDefiner.SaveBaseId + 166))?.Type == typeof(CourtClientMotionRecord),
                "The Crown motion registers without replacing the existing rebel-fief enum's save ID");
            AccessTools.Method(typeof(BellumCivileSaveDefiner), "DefineContainerDefinitions").Invoke(definer, null);
            foreach (var type in Records)
            {
                check(AccessTools.Method(typeof(DefinitionContext), "GetClassDefinition", new[] { typeof(Type) })
                    .Invoke(context, new object[] { type }) != null
                    && (type == typeof(TreatyHostageRecord) || type == typeof(DefensivePactJoinDecision.JoinOutcome)
                        || type == typeof(CourtClientMotionRecord) || type == typeof(CourtClientMotionDecision)
                        || type == typeof(CourtClientMotionDecision.MotionOutcome)
                        || AccessTools.Method(typeof(DefinitionContext), "GetContainerDefinition")
                    .Invoke(context, new object[] { ContainerOf(type) }) != null),
                    "Native save registry resolves persisted record and any required list: " + type.Name);
                var fields = type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                check(fields.All(f => f.GetCustomAttributesData().Count(a => a.AttributeType == typeof(SaveableFieldAttribute)) == 1),
                    "Every persisted record field has a save ID: " + type.Name);
            }
            check(AccessTools.Method(typeof(DefinitionContext), "GetContainerDefinition")
                .Invoke(context, new object[] { typeof(Dictionary<string, int>) }) != null,
                "Client Crown motion pledges use a registered save container");
            check(!context.GotError, "Integration save definitions introduce no registry errors");
        }
        finally { harmony.UnpatchAll(harmony.Id); }
    }
}
