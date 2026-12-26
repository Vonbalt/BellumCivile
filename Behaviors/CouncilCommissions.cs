using System;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    public sealed partial class PrivyCouncilBehavior
    {
        internal float Setback(Kingdom kingdom, PrivyCouncilOffice office, string id)
        {
            var state = kingdom == null ? null : GetRuntimeState(kingdom, office);
            return state?.AssignmentId == id && CanPerformCouncilDuties(state.Holder)
                ? state.Record.Setback : 0f;
        }

        internal double Reassurance(Kingdom realm)
        {
            var state = GetRuntimeState(realm, PrivyCouncilOffice.Chancellor);
            if (!IsRuntimeStateActive(state, DefensivePactThreatRules.ChancellorAssignmentId)) return 0d;
            return Math.Min(1d, DefensivePactThreatRules.ChancellorEffect(true, state.EffectiveCompetence) * state.Record.Benefit);
        }

        private void ReviewWork(Kingdom realm, PrivyCouncilOfficeRecord seat, Hero officer, float day)
        {
            if (realm.RulingClan?.Leader == Hero.MainHero)
                GetIncidentBehavior()?.ReviewPetition(realm, this, seat, day);
            // Older saves may be in preparation without having had the first daily review.
            else if (officer == Hero.MainHero && !seat.TaskChecked)
                CheckPersonalTask(realm, seat, day);
        }

        internal static float CommissionControversy(PrivyCouncilOfficeRecord seat)
        {
            // Use competence at the start, just like the saved outcome roll.
            if (seat.Stage == CommissionStage.Setback)
                return 12f * GetShockMultiplier(seat.Skill) * seat.Scope;
            return seat.Stage == CommissionStage.Success ? -8f * seat.Scope : 0f;
        }

        private void AdvanceCommission(Kingdom realm, PrivyCouncilOfficeRecord seat, Hero officer, float day)
        {
            if (seat.Stage == CommissionStage.Standing)
                seat.BeginWork(officer.StringId, day, 0, 0, legacy: true);
            if ((seat.Preparing && seat.Officer != officer.StringId)
                || (seat.AssignmentId == DefensivePactThreatRules.ChancellorAssignmentId && !BellumCivileOptions.DefensivePactsActive)
                || (seat.AssignmentId == Chaplaincy.Concord && !BellumCivileOptions.EnableDynamicRelationDrift))
            {
                ReleaseCommission(realm, seat, day);
                return;
            }
            bool suspended = officer.IsPrisoner || IsOfficeHolderFeuding(realm, seat.Office);
            seat.PauseWork(day, suspended);
            if (suspended) return;
            if (seat.DueDay > day)
            {
                if (seat.Preparing) ReviewWork(realm, seat, officer, day);
                return;
            }
            if (!seat.Preparing)
            {
                ReleaseCommission(realm, seat, day);
                return;
            }

            // Resolve before notifying listeners. A callback must never pay the same commission twice.
            seat.ResolveWork(day);
            if (Chaplaincy.IsChaplain(seat.Office)) Chaplaincy.MarkDirty();
            InvalidateRuntimeCache();
            var ruler = realm.RulingClan?.Leader;
            bool good = seat.Stage == CommissionStage.Success;
            if (seat.Stage != CommissionStage.Limited)
            {
                seat.ChangeControversy(CommissionControversy(seat),
                    good ? "commission successful" : "commission failed", day);
                if (ruler != null && officer != ruler)
                    RelationMemoryService.ApplyChangeWithDefaultDuration(ruler, officer,
                        good ? 2 : -2, false, RelationMemorySources.CouncilWork, RelationMemoryScope.Personal);
                if (!good && ruler != null) ApplyCommissionLoss(realm, ruler, seat);
            }
            if (realm.RulingClan == Clan.PlayerClan || officer == Hero.MainHero)
            {
                var message = new TextObject(good
                    ? "{=BC_CommissionSuccess}The Crown commends {NAME} for a duty well done. {DUTY}: {RESULT}"
                    : seat.Stage == CommissionStage.Limited
                        ? "{=BC_CommissionMixed}{NAME} reports some progress, though less than the Crown had hoped. {DUTY}: {RESULT}"
                        : "{=BC_CommissionFailure}{NAME} sends unwelcome news to court. {DUTY}: {RESULT}");
                message.SetTextVariable("NAME", officer.Name);
                message.SetTextVariable("DUTY", GetOfficeAssignment(realm, seat.Office).Name);
                message.SetTextVariable("RESULT", CommissionResult(realm, seat));
                BellumCivileNotifications.Show(message, seat.Setback > 0 ? BellumNotificationColors.Warning :
                    good ? BellumNotificationColors.Success : BellumNotificationColors.Neutral, primaryKingdom: realm, isPersonal: true);
            }
        }

        private void ReleaseCommission(Kingdom realm, PrivyCouncilOfficeRecord seat, float day)
        {
            GetIncidentBehavior()?.ClearAssignmentAspectModifiers(realm, seat.Office);
            _fundedAssignmentUntilDayByKingdom.Remove(BuildAssignmentFundingKey(realm, seat.AssignmentId));
            seat.RepairAssignment(PrivyCouncilAssignmentRegistry.GetDefaultAssignment(seat.Office).Id, day, day);
            if (Chaplaincy.IsChaplain(seat.Office)) Chaplaincy.MarkDirty();
            seat.ScheduleAssignmentReview(day);
            InvalidateRuntimeCache();
            if (realm.RulingClan == Clan.PlayerClan)
            {
                var notice = new TextObject("{=BC_CouncilReady}Your {OFFICE} awaits new orders.")
                    .SetTextVariable("OFFICE", GetLocalizedOfficeName(seat.Office, realm));
                BellumCivileNotifications.Show(notice, BellumNotificationColors.Neutral, primaryKingdom: realm, isPersonal: true);
            }
        }

        private void ApplyCommissionLoss(Kingdom realm, Hero ruler, PrivyCouncilOfficeRecord seat)
        {
            Hero offended;
            switch (seat.AssignmentId)
            {
                case "seneschal_subsidize_infrastructure":
                case "seneschal_stockpile_provisions":
                    int cost = seat.AssignmentId == "seneschal_stockpile_provisions"
                        ? ProvisionsCostPerStronghold : InfrastructureCostPerStronghold;
                    int loss = Math.Min(ruler.Gold, (int)(cost * realm.Fiefs.Count * 3 * seat.Scope));
                    if (loss > 0) GiveGoldAction.ApplyBetweenCharacters(ruler, null, loss, true);
                    return;
                case "chancellor_improve_foreign_relations":
                    offended = new ForeignPolicyEvaluationService().EvaluateWarTargets(realm)
                        .Where(t => t?.TargetKingdom?.RulingClan?.Leader != null && t.IsNeighboringRealm && !realm.IsAtWarWith(t.TargetKingdom))
                        .Select(t => t.TargetKingdom.RulingClan.Leader).OrderBy(ruler.GetRelation).FirstOrDefault();
                    break;
                case "chancellor_appease_nobles":
                case "seneschal_audit_vassals":
                    offended = GetEligibleCouncilClans(realm, includePrisoners: false)
                        .Where(c => c.Leader != ruler && c.StringId != seat.HolderClanId)
                        .Select(c => c.Leader).OrderBy(ruler.GetRelation).FirstOrDefault();
                    break;
                default: return;
            }
            if (offended != null)
                RelationMemoryService.ApplyChangeWithDefaultDuration(ruler, offended, -(int)Math.Round(4 * seat.Scope),
                    false, RelationMemorySources.CouncilWork, RelationMemoryScope.Personal);
        }

        private TextObject CommissionResult(Kingdom kingdom, PrivyCouncilOfficeRecord record)
        {
            if (record.Stage != CommissionStage.Setback)
                return CourtInstitutionDisplayHelper.ApplyOfficeName(
                    BuildAssignmentEffectSummary(kingdom, record.Office, record.AssignmentId), record.Office, kingdom);
            switch (record.AssignmentId)
            {
                case Chaplaincy.Spread: return new TextObject("{=BC_WorkPreachers}The preachers found their hosts unwilling to hear them and have returned to court.");
                case Chaplaincy.Devotion: return new TextObject("{=BC_WorkDevotion}The nobles took offence at being lectured on their duties to the faith.");
                case Chaplaincy.Concord: return new TextObject("{=BC_WorkConcord}The gathering broke up in bitter argument. The old grievances remain.");
                case "marshal_organize_patrols": return new TextObject("{=BC_WorkRoads}Conflicting orders delay the mustering of patrols.");
                case "marshal_train_militia": return new TextObject("{=BC_WorkMuster}The levies have left the fields untended, yet few recruits are fit to serve.");
                case "marshal_oversee_logistics": return new TextObject("{=BC_WorkSupply}Delays in the baggage train have left our armies struggling to hold together.");
                case "chancellor_appease_nobles": return new TextObject("{=BC_WorkVassals}An appeal for peace has given offence at court.");
                case "chancellor_improve_foreign_relations": return new TextObject("{=BC_WorkForeign}Our embassy has been poorly received abroad.");
                case "chancellor_fabricate_grievances": return new TextObject("{=BC_WorkDeeds}The Crown's scribes are under suspicion. Their forgeries are easier to uncover.");
                case DefensivePactThreatRules.ChancellorAssignmentId: return new TextObject("{=BC_WorkThreat}Our neighbours doubt our intentions. Their fears will be slower to subside.");
                case "seneschal_audit_vassals": return new TextObject("{=BC_WorkAudit}The collectors have offended the nobility without securing more revenue.");
                case "seneschal_subsidize_infrastructure": return new TextObject("{=BC_WorkWorks}The builders have squandered the Crown's advance.");
                case "seneschal_stockpile_provisions": return new TextObject("{=BC_WorkStores}The grain bought for the granaries has spoiled on the road.");
                case "seneschal_restore_order": return new TextObject("{=BC_WorkUnrest}The bailiffs' heavy hand has stirred fresh unrest.");
                case "spymaster_uncover_dissent": return new TextObject("{=BC_WorkPlots}Our inquiries have driven more nobles into the arms of the conspirators.");
                default: return new TextObject("{=BC_WorkSpies}Our informants have been exposed. Foreign agents now find it easier to escape our notice.");
            }
        }

        private TextObject CommissionStatus(Kingdom kingdom, PrivyCouncilOfficeRecord seat)
        {
            int days = Math.Max(1, (int)Math.Ceiling(seat.Remaining((float)CampaignTime.Now.ToDays)));
            var assignment = GetOfficeAssignment(kingdom, seat.Office);
            if (seat.Preparing)
                return new TextObject("{=BC_CommissionPreparing}{NAME}\nThe council expects a report in {DAYS} days.\nFull success: {FULL}% | Setback: {RISK}%\n{EFFECT}")
                    .SetTextVariable("NAME", assignment.Name).SetTextVariable("DAYS", days)
                    .SetTextVariable("FULL", (int)Math.Round(seat.FullChance * 100))
                    .SetTextVariable("RISK", (int)Math.Round(seat.FailureChance * 100))
                    .SetTextVariable("EFFECT", AssignmentDescription(assignment, kingdom));
            return new TextObject("{=BC_CommissionResult}{NAME}: {OUTCOME}\n{EFFECT}\n{DAYS} days of service remain.")
                .SetTextVariable("NAME", assignment.Name).SetTextVariable("DAYS", days)
                .SetTextVariable("OUTCOME", new TextObject(seat.Stage == CommissionStage.Limited ? "{=BC_WorkPartial}Limited success"
                    : seat.Stage == CommissionStage.Setback ? "{=BC_WorkSetback}Setback" : "{=BC_WorkCompleted}Completed"))
                .SetTextVariable("EFFECT", CommissionResult(kingdom, seat));
        }
    }
}
