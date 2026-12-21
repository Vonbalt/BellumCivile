using System;
using System.Collections.Generic;
using System.Linq;
using BellumCivile.Behaviors;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Localization;

namespace BellumCivile
{
    public sealed class PrivyCouncilAssignmentContext
    {
        public PrivyCouncilAssignmentContext(
            PrivyCouncilBehavior behavior,
            Kingdom kingdom,
            PrivyCouncilOffice office,
            Clan holder,
            float competence)
        {
            Behavior = behavior;
            Kingdom = kingdom;
            Office = office;
            Holder = holder;
            Competence = competence;
        }

        public PrivyCouncilBehavior Behavior { get; }
        public Kingdom Kingdom { get; }
        public PrivyCouncilOffice Office { get; }
        public Clan Holder { get; }
        public float Competence { get; }
    }

    public sealed class PrivyCouncilAssignmentDefinition
    {
        private readonly Func<PrivyCouncilAssignmentContext, float> _aiSuitability;
        private readonly Action<PrivyCouncilAssignmentContext> _dailyEffect;

        public PrivyCouncilAssignmentDefinition(
            string id,
            PrivyCouncilOffice office,
            TextObject name,
            TextObject description,
            Func<PrivyCouncilAssignmentContext, float> aiSuitability = null,
            Action<PrivyCouncilAssignmentContext> dailyEffect = null)
        {
            Id = id ?? string.Empty;
            Office = office;
            Name = name ?? TextObject.GetEmpty();
            Description = description ?? TextObject.GetEmpty();
            _aiSuitability = aiSuitability;
            _dailyEffect = dailyEffect;
        }

        public string Id { get; }
        public PrivyCouncilOffice Office { get; }
        public TextObject Name { get; }
        public TextObject Description { get; }

        public float EvaluateAiSuitability(PrivyCouncilAssignmentContext context)
        {
            return _aiSuitability?.Invoke(context) ?? 0f;
        }

        public void ApplyDailyEffect(PrivyCouncilAssignmentContext context)
        {
            _dailyEffect?.Invoke(context);
        }
    }

    public static class PrivyCouncilAssignmentRegistry
    {
        private static readonly List<PrivyCouncilAssignmentDefinition> Definitions =
            new List<PrivyCouncilAssignmentDefinition>();
        private static readonly Dictionary<string, PrivyCouncilAssignmentDefinition> DefinitionsById =
            new Dictionary<string, PrivyCouncilAssignmentDefinition>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<PrivyCouncilOffice, List<PrivyCouncilAssignmentDefinition>> DefinitionsByOffice =
            new Dictionary<PrivyCouncilOffice, List<PrivyCouncilAssignmentDefinition>>();
        private static readonly Dictionary<PrivyCouncilOffice, PrivyCouncilAssignmentDefinition> DefaultByOffice =
            new Dictionary<PrivyCouncilOffice, PrivyCouncilAssignmentDefinition>();
        private static IReadOnlyList<PrivyCouncilAssignmentDefinition> _chancellorWithoutThreat;
        private static IReadOnlyList<PrivyCouncilAssignmentDefinition> _chaplain, _secondAdvisor;

        static PrivyCouncilAssignmentRegistry()
        {
            RegisterBuiltInAssignments();
        }

        public static void Register(PrivyCouncilAssignmentDefinition definition)
        {
            if (definition == null || string.IsNullOrWhiteSpace(definition.Id))
                throw new ArgumentException("A council assignment requires a stable id.", nameof(definition));

            if (DefinitionsById.ContainsKey(definition.Id))
                throw new InvalidOperationException("A council assignment with id '" + definition.Id + "' is already registered.");

            Definitions.Add(definition);
            _chancellorWithoutThreat = null;
            _chaplain = _secondAdvisor = null;
            DefinitionsById.Add(definition.Id, definition);
            if (!DefinitionsByOffice.TryGetValue(definition.Office, out List<PrivyCouncilAssignmentDefinition> officeDefinitions))
            {
                officeDefinitions = new List<PrivyCouncilAssignmentDefinition>();
                DefinitionsByOffice.Add(definition.Office, officeDefinitions);
            }

            officeDefinitions.Add(definition);
            if (!DefaultByOffice.ContainsKey(definition.Office))
                DefaultByOffice.Add(definition.Office, definition);
        }

        public static IReadOnlyList<PrivyCouncilAssignmentDefinition> GetAssignments(PrivyCouncilOffice office)
        {
            if (DefinitionsByOffice.TryGetValue(office, out List<PrivyCouncilAssignmentDefinition> definitions))
            {
                if (office == Chaplaincy.Seat)
                    return Chaplaincy.Enabled
                        ? _chaplain ?? (_chaplain = definitions.Where(d => Chaplaincy.IsDuty(d.Id)).ToArray())
                        : _secondAdvisor ?? (_secondAdvisor = definitions.Where(d => !Chaplaincy.IsDuty(d.Id)).ToArray());
                if (office == PrivyCouncilOffice.Chancellor
                    && (!BellumCivileOptions.DefensivePactsActive
                        || Campaign.Current?.GetCampaignBehavior<DefensivePactThreatBehavior>()?.IsReady != true))
                    return _chancellorWithoutThreat ?? (_chancellorWithoutThreat = definitions
                        .Where(item => item.Id != DefensivePactThreatRules.ChancellorAssignmentId).ToArray());
                return definitions;
            }
            return Array.Empty<PrivyCouncilAssignmentDefinition>();
        }

        public static PrivyCouncilAssignmentDefinition GetAssignment(string id)
        {
            if (string.IsNullOrEmpty(id))
                return null;

            DefinitionsById.TryGetValue(id, out PrivyCouncilAssignmentDefinition definition);
            if (definition?.Office == Chaplaincy.Seat && Chaplaincy.IsDuty(id) != Chaplaincy.Enabled)
                return null;
            return definition;
        }

        public static PrivyCouncilAssignmentDefinition GetDefaultAssignment(PrivyCouncilOffice office)
        {
            if (Chaplaincy.IsChaplain(office)) return GetAssignment("chaplain_none");
            DefaultByOffice.TryGetValue(office, out PrivyCouncilAssignmentDefinition definition);
            return definition;
        }

        private static void RegisterBuiltInAssignments()
        {
            RegisterNoneAssignment(PrivyCouncilOffice.Marshal, "marshal");
            RegisterAssignment("marshal_organize_patrols", PrivyCouncilOffice.Marshal,
                "{=BC_Council_AssignmentOrganizePatrols}Organize Patrols",
                "{=BC_Council_AssignmentOrganizePatrolsHint}Keep the roads safe. Patrols are usually 10% larger and form 15% faster, but losses among caravans and villages bring the {OFFICE} about 25% more controversy.");
            RegisterAssignment("marshal_train_militia", PrivyCouncilOffice.Marshal,
                "{=BC_Council_AssignmentTrainMilitia}Train the Militia",
                "{=BC_Council_AssignmentTrainMilitiaHint}Call villagers away from the fields to drill. Militia growth and the chance of training veterans usually rise by 10%, while villages produce 10% less.");
            RegisterAssignment("marshal_oversee_logistics", PrivyCouncilOffice.Marshal,
                "{=BC_Council_AssignmentOverseeLogistics}Oversee Logistics",
                "{=BC_Council_AssignmentOverseeLogisticsHint}Keep the armies supplied on the march. They usually consume 15% less food and lose cohesion 15% more slowly.");

            RegisterNoneAssignment(PrivyCouncilOffice.Chancellor, "chancellor");
            RegisterAssignment("chancellor_appease_nobles", PrivyCouncilOffice.Chancellor,
                "{=BC_Council_AssignmentAppeaseNobles}Appease the Nobility",
                "{=BC_Council_AssignmentAppeaseNoblesHint}Mend the Crown's ties with the most disaffected loyal vassal. Relations usually improve by 1 a week, up to +25.");
            RegisterAssignment("chancellor_improve_foreign_relations", PrivyCouncilOffice.Chancellor,
                "{=BC_Council_AssignmentImproveForeignRelations}Improve Foreign Relations",
                "{=BC_Council_AssignmentImproveForeignRelationsHint}Seek the friendship of the least friendly neighbouring ruler at peace with us. Relations usually improve by 1 a week, up to +25.");
            RegisterAssignment("chancellor_fabricate_grievances", PrivyCouncilOffice.Chancellor,
                "{=BC_Council_AssignmentFabricateGrievances}Fabricate Grievances",
                "{=BC_Council_AssignmentFabricateGrievancesHint}Gather evidence for the Crown's claims. The work is usually 25% faster, but the chance of discovery rises by 5 percentage points.");
            RegisterAssignment(DefensivePactThreatRules.ChancellorAssignmentId, PrivyCouncilOffice.Chancellor,
                "{=BC_Council_AssignmentReassureRealms}Reassure Other Realms",
                "{=BC_Council_AssignmentReassureRealmsHint}Convince neighbouring rulers that our armies pose no danger to them. A skilled envoy can make our threat fall twice as fast.");

            RegisterNoneAssignment(PrivyCouncilOffice.Seneschal, "seneschal");
            RegisterAssignment("seneschal_audit_vassals", PrivyCouncilOffice.Seneschal,
                "{=BC_Council_AssignmentAuditVassals}Audit Vassals",
                "{=BC_Council_AssignmentAuditVassalsHint}Examine the accounts of the Crown's vassals. The treasury usually collects 10% more in feudal dues.");
            RegisterAssignment("seneschal_subsidize_infrastructure", PrivyCouncilOffice.Seneschal,
                "{=BC_Council_AssignmentSubsidizeInfrastructure}Subsidize Infrastructure",
                "{=BC_Council_AssignmentSubsidizeInfrastructureHint}Hire builders throughout the realm. Work usually proceeds 10% faster while the Crown can pay 50 denars a day for every town and castle.");
            RegisterAssignment("seneschal_stockpile_provisions", PrivyCouncilOffice.Seneschal,
                "{=BC_Council_AssignmentStockpileProvisions}Stockpile Provisions",
                "{=BC_Council_AssignmentStockpileProvisionsHint}Lay in supplies for the garrisons. Each stronghold normally gains up to 2 food a day while the Crown can pay 30 denars per stronghold.");

            RegisterAssignment("seneschal_restore_order", PrivyCouncilOffice.Seneschal,
                "{=BC_CouncilRestoreOrder}Restore Order",
                "{=BC_CouncilRestoreOrderHint}Hear grievances where unrest is greatest. Towns and castles below 40 loyalty usually regain 0.5 loyalty a day.");

            RegisterNoneAssignment(PrivyCouncilOffice.Spymaster, "spymaster");
            RegisterAssignment("spymaster_counter_espionage", PrivyCouncilOffice.Spymaster,
                "{=BC_Council_AssignmentCounterEspionage}Counter-Espionage",
                "{=BC_Council_AssignmentCounterEspionageHint}Watch for foreign agents. Typically grants 15 defensive intrigue and raises the chance of exposing false claims by 5 percentage points, at a cost of 5 offensive intrigue.");
            RegisterAssignment("spymaster_uncover_dissent", PrivyCouncilOffice.Spymaster,
                "{=BC_Council_AssignmentUncoverDissent}Uncover Dissent",
                "{=BC_Council_AssignmentUncoverDissentHint}Seek out conspirators. Rebel plots usually grow 15% more slowly, and the chance of exposing false claims rises by 10 percentage points.");
            RegisterAssignment("spymaster_sow_rumors", PrivyCouncilOffice.Spymaster,
                "{=BC_Council_AssignmentSowRumors}Sow Rumors",
                "{=BC_Council_AssignmentSowRumorsHint}Send agents to rival courts. This usually gains 15 offensive intrigue at the cost of 5 defensive intrigue.");

            RegisterAdvisorAssignments(PrivyCouncilOffice.FirstAdvisor, "first_advisor");
            RegisterAdvisorAssignments(PrivyCouncilOffice.SecondAdvisor, "second_advisor");

            RegisterNoneAssignment(Chaplaincy.Seat, "chaplain");
            RegisterAssignment(Chaplaincy.Spread, Chaplaincy.Seat,
                "{=BC_ChaplainSpread}Spread the Faith",
                "{=BC_ChaplainSpreadHint}Send preachers to the towns, castles and villages of the realm. Their influence ranges from 1 to 10, depending on the Chaplain's skill.");
            RegisterAssignment(Chaplaincy.Devotion, Chaplaincy.Seat,
                "{=BC_ChaplainDevotion}Strengthen Devotion",
                "{=BC_ChaplainDevotionHint}Remind the nobility of their vows. Nobles who share their ruler's faith normally gain 1 devotion every 14 days.");
            RegisterAssignment(Chaplaincy.Concord, Chaplaincy.Seat,
                "{=BC_ChaplainConcord}Promote Religious Concord",
                "{=BC_ChaplainConcordHint}Make peace between houses of different faiths. A Chaplain of ordinary skill can halve the resentment between them.");
        }

        private static void RegisterAdvisorAssignments(PrivyCouncilOffice office, string idPrefix)
        {
            RegisterNoneAssignment(office, idPrefix);
            RegisterAssignment(idPrefix + "_counsel_crown", office,
                "{=BC_Council_AssignmentCounselCrown}Counsel the Crown",
                "{=BC_Council_AssignmentCounselCrownHint}Advise the four chief officers. Each usually gains 5 competence, up to 8 with two advisors.");
            RegisterAssignment(idPrefix + "_mediate_council", office,
                "{=BC_Council_AssignmentMediateCouncil}Mediate the Council",
                "{=BC_Council_AssignmentMediateCouncilHint}Settle quarrels in the council. The four chief officers usually gain 5 support, and the most controversial loses 1 controversy every 7 days.");
            RegisterAssignment(idPrefix + "_represent_court", office,
                "{=BC_Council_AssignmentRepresentCourt}Represent Court Interests",
                "{=BC_Council_AssignmentRepresentCourtHint}Give the advisor's faction a voice at court. Its mood usually rises by 5 and rebellious intent falls by 5. A second voice adds no further benefit.");
        }

        private static void RegisterNoneAssignment(PrivyCouncilOffice office, string idPrefix)
        {
            RegisterAssignment(idPrefix + "_none", office,
                "{=BC_Council_AssignmentNone}None",
                "{=BC_Council_AssignmentNoneHint}Leave this councillor without orders. Neglected councillors may resent being left idle.");
        }

        private static void RegisterAssignment(
            string id,
            PrivyCouncilOffice office,
            string name,
            string description)
        {
            Register(new PrivyCouncilAssignmentDefinition(
                id,
                office,
                new TextObject(name),
                new TextObject(description),
                context => context?.Behavior?.EvaluateBuiltInAssignment(id, context) ?? 0f,
                context => context?.Behavior?.ApplyBuiltInAssignmentDailyEffect(id, context)));
        }
    }
}
