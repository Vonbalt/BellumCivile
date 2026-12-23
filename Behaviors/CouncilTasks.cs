using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    public sealed partial class PrivyCouncilBehavior
    {
        private CouncilBrief _councilOffer;
        private CouncilErrandQuest _councilQuest;
        private bool _offeringTask;
        private float _lastTaskDay;
        private CouncilBrief TaskInHand => _councilQuest?.IsOngoing == true ? _councilQuest.Brief : null;

        private bool MayOffer(Kingdom realm, float day, bool skipInterval = false) =>
            _councilOffer == null && TaskInHand == null && !_offeringTask
            && (skipInterval || _lastTaskDay <= 0 || day >= _lastTaskDay + 14)
            && Hero.MainHero?.Clan == Clan.PlayerClan && Clan.PlayerClan?.Kingdom == realm
            && realm?.RulingClan?.Leader != null && realm.RulingClan != Clan.PlayerClan
            && !Hero.MainHero.IsPrisoner && MobileParty.MainParty != null;

        private CouncilBrief NewBrief(Kingdom realm, PrivyCouncilOfficeRecord seat, float due) =>
            new CouncilBrief { Realm = realm, Officer = Hero.MainHero, Ruler = realm.RulingClan.Leader,
                Office = seat.Office, Serial = seat.Serial, Duty = seat.AssignmentId, Due = due };

        internal string DebugTask(bool offer)
        {
            var realm = Clan.PlayerClan?.Kingdom;
            var seat = realm == null ? null : GetOfficeRecords(realm).FirstOrDefault(r => r.HolderClanId == Clan.PlayerClan.StringId);
            if (seat == null || !PrivyCouncilOfficeRecord.UsesCommissions(seat.Office))
                return "Serve as Marshal, Chancellor, Seneschal, Spymaster or Chaplain first.";
            float day = (float)CampaignTime.Now.ToDays;
            string status = $"{seat.Office}: {seat.AssignmentId}, {seat.Stage}, {seat.Remaining(day):0.0} days left.";
            if ((_councilOffer ?? TaskInHand) is CouncilBrief task)
                return status + $" {task.Title}: {(task.Investigation ? task.Instructions() : task.Objective())}";
            if (!offer) return status;
            if (CampaignDuties(realm, seat.Office)) return status + " Personal commissions await peace.";
            if (!seat.Preparing || seat.Effort != 0 || seat.Remaining(day) < 1f)
                return status + " A fresh undertaking in preparation is required.";
            if (!MayOffer(realm, day)) return status + " No opportunity available yet (14-day interval or unable to serve).";
            seat.MarkTaskChecked();
            ConsiderTask(realm, seat, day, true);
            return status + (_councilOffer == null ? " No valid target." : " Request queued for the map.");
        }

        private void CheckPersonalTask(Kingdom realm, PrivyCouncilOfficeRecord seat, float day)
        {
            if (seat.TaskChecked || !seat.Preparing) return;
            seat.MarkTaskChecked();
            try { ConsiderTask(realm, seat, day); }
            catch (Exception ex) { BellumCivileLogger.Log($"Council invitation failed for {seat.AssignmentId}: {ex}"); }
        }

        // War suspends invitations, not the work of the council or a promise already made.
        internal static bool CampaignDuties(Kingdom realm, PrivyCouncilOffice office)
        {
            if (realm == null) return false;
            if (office == PrivyCouncilOffice.Marshal &&
                Campaign.Current?.GetCampaignBehavior<MarshalCampaignBehavior>()?.HasActiveOrders(realm) == true) return true;
            return realm.FactionsAtWarWith?.OfType<Kingdom>().Any(enemy => !enemy.IsEliminated
                && !BellumKingdomVisibilityHelper.IsTemporaryFeudKingdom(enemy)
                && (!BellumKingdomVisibilityHelper.IsCivilWarShell(enemy)
                    || Campaign.Current.GetCampaignBehavior<FactionManagerBehavior>()?.GetFactionByRebelKingdom(enemy)?.ParentKingdom == realm)) == true;
        }

        private bool CanInvite(CouncilBrief task) => ValidTask(task)
            && (task.Investigation || !CampaignDuties(task.Realm, task.Office));

        private void ConsiderTask(Kingdom realm, PrivyCouncilOfficeRecord seat, float day, bool force = false)
        {
            if (!MayOffer(realm, day) || CampaignDuties(realm, seat.Office)
                || (!force && MBRandom.RandomFloat >= PrivyCouncilOfficeRecord.TaskChance(seat.Skill))) return;
            var task = NewBrief(realm, seat, seat.DueDay);
            switch (seat.AssignmentId)
            {
                case Chaplaincy.Devotion:
                case "chancellor_appease_nobles":
                    bool vow = task.Duty == Chaplaincy.Devotion;
                    string faith = vow ? PoliticalContextBehavior.Faith(task.Ruler) : null;
                    task.Contact = GetEligibleCouncilClans(realm, false)
                        .Where(c => c != Clan.PlayerClan && c.Leader != null && !c.Leader.IsChild
                            && (vow ? !string.IsNullOrEmpty(faith) && PoliticalContextBehavior.Faith(c.Leader) == faith
                                : c.Leader.GetRelation(task.Ruler) < 25))
                        .Select(c => c.Leader).OrderBy(h => h.GetRelation(task.Ruler)).FirstOrDefault();
                    break;
                case "chancellor_improve_foreign_relations":
                case DefensivePactThreatRules.ChancellorAssignmentId:
                    task.Foreign = new ForeignPolicyEvaluationService().EvaluateWarTargets(realm)
                        .Where(t => t?.TargetKingdom?.RulingClan?.Leader != null && t.IsNeighboringRealm
                            && !realm.IsAtWarWith(t.TargetKingdom) && !t.TargetKingdom.Leader.IsPrisoner)
                        .OrderBy(t => t.TargetKingdom.Leader.GetRelation(task.Ruler))
                        .Select(t => t.TargetKingdom).FirstOrDefault();
                    task.Contact = task.Foreign?.Leader;
                    break;
                case "seneschal_stockpile_provisions":
                case "seneschal_subsidize_infrastructure":
                case "seneschal_audit_vassals":
                case "seneschal_restore_order":
                case "chancellor_fabricate_grievances":
                case Chaplaincy.Spread:
                case Chaplaincy.Concord:
                case CouncilBrief.Highway:
                case CouncilBrief.Muster:
                case CouncilBrief.Logistics:
                case "spymaster_counter_espionage":
                case "spymaster_sow_rumors":
                    if (task.Delivery) task.Load = task.Grain ? 30 : 20;
                    break;
                case "spymaster_uncover_dissent":
                    task.Conspiracy = Plotters(realm)?.OrderByDescending(f => f.Discontent).FirstOrDefault();
                    if (task.Conspiracy == null) return;
                    break;
                default:
                    return;
            }
            bool audience = task.Duty == Chaplaincy.Devotion
                || task.Office == PrivyCouncilOffice.Chancellor && task.Duty != "chancellor_fabricate_grievances";
            if (audience && task.Contact == null) return;
            PlanStops(task, day);
            if (task.Site != null && ValidTask(task)) _councilOffer = task;
        }

        private static bool NeedsVisit(CouncilBrief task, Settlement site)
        {
            if (site?.Town == null || site.OwnerClan?.Kingdom != task.Realm || site.IsUnderSiege) return false;
            if (task.Grain) return site.Town.FoodStocks < 50f
                && site.Town.FoodStocksUpperLimit() - site.Town.FoodStocks >= task.Quantity;
            return task.Duty != "seneschal_restore_order" || site.Town.Loyalty < 40;
        }

        private static void PlanStops(CouncilBrief task, float day)
        {
            // Budget travel only once, at selection. Reserve time for supplies or a final audience.
            var origin = MobileParty.MainParty.Position;
            float budget = Math.Max(0, task.Due - day - 1) * 24 * (task.Contact == null ? 2 : 1);
            var sites = task.Realm.Fiefs.Select(t => t?.Settlement).Where(s => NeedsVisit(task, s)).Distinct().ToList();
            int max = task.Contact != null || task.Duty == CouncilBrief.Highway ? 1 : task.Grain ? 3 : 2;
            if (task.Duty == CouncilBrief.Highway)
            {
                task.Site = sites.Where(s => s.GatePosition.DistanceSquared(origin) <= budget * budget)
                    .OrderBy(s => s.GatePosition.DistanceSquared(origin))
                    .FirstOrDefault(s => ThreatenedRoad(s, CouncilBrief.Bands));
                return;
            }
            for (int i = 0; i < max && sites.Count != 0; i++)
            {
                var next = sites.Where(s => s.GatePosition.DistanceSquared(origin) <= budget * budget)
                    .OrderBy(s => task.Grain ? s.Town.FoodStocks : task.Duty == "seneschal_restore_order" ? s.Town.Loyalty : 0)
                    .ThenBy(s => s.GatePosition.DistanceSquared(origin)).ThenBy(s => s.StringId, StringComparer.Ordinal)
                    .FirstOrDefault();
                if (next == null) break;
                if (i == 0) task.Site = next;
                else if (i == 1) task.Second = next;
                else task.Third = next;
                budget -= next.GatePosition.Distance(origin);
                origin = next.GatePosition;
                sites.Remove(next);
            }
        }

        private static IEnumerable<FactionObject> Plotters(Kingdom realm) =>
            Campaign.Current.GetCampaignBehavior<FactionManagerBehavior>()?.GetFactionsInKingdom(realm)
                .Where(f => f?.Leader != null && !f.IsIdeology && !f.IsCivilWarActive()
                    && f.Leader != Clan.PlayerClan && f.Members?.Contains(Clan.PlayerClan) != true);

        internal bool TryOfferInvestigation(Kingdom victim, string mission, int action, float due, bool force)
        {
            float day = (float)CampaignTime.Now.ToDays;
            if (!MayOffer(victim, day, force) || !HoldsExistingOffice(Clan.PlayerClan, PrivyCouncilOffice.Spymaster)) return false;
            var seat = GetOfficeRecord(victim, PrivyCouncilOffice.Spymaster);
            if (seat == null) return false;
            if (!force)
            {
                float skill = GetEffectiveCoreOfficeCompetence(victim, seat.Office);
                float chance = PrivyCouncilOfficeRecord.TaskChance(skill);
                if (seat.AssignmentId == "spymaster_counter_espionage" && seat.Setback == 0) chance += .2f;
                if (MBRandom.RandomFloat >= chance) return false;
            }
            var site = victim.Fiefs.Where(t => t.IsTown && !t.Settlement.IsUnderSiege)
                .Select(t => t.Settlement).OrderBy(s => s.GatePosition.DistanceSquared(MobileParty.MainParty.Position)).FirstOrDefault();
            if (site == null || site.GatePosition.Distance(MobileParty.MainParty.Position) > (due - day) * 24 * 2) return false;
            var task = NewBrief(victim, seat, due);
            task.Site = site;
            task.PlotId = mission;
            task.PlotType = action;
            if (force && !ValidTask(task)) return false;
            task.Clue = MBRandom.RandomInt(3);
            task.Suspect = MBRandom.RandomInt(3);
            _councilOffer = task;
            return true;
        }

        private bool InService(CouncilBrief task) => task != null && task == TaskInHand
            && task.Due > CampaignTime.Now.ToDays && ValidTask(task);

        private bool ValidTask(CouncilBrief task)
        {
            if (task == null || task.Realm == null || task.Realm.IsEliminated || task.Ruler == null || task.Officer == null
                || task.Officer != Hero.MainHero || Hero.MainHero.IsPrisoner || task.Ruler != task.Realm.RulingClan?.Leader
                || Clan.PlayerClan?.Kingdom != task.Realm || !HoldsExistingOffice(Clan.PlayerClan, task.Office)) return false;
            var seat = GetOfficeRecord(task.Realm, task.Office);
            if (seat == null || GetOfficeHolder(task.Realm, task.Office)?.Leader != task.Officer) return false;
            if (task.Investigation)
                return task.Site?.OwnerClan?.Kingdom == task.Realm && !task.Site.IsUnderSiege;
            if (!seat.Preparing || seat.Serial != task.Serial || seat.AssignmentId != task.Duty
                || (task.Office == Chaplaincy.Seat && (!Chaplaincy.Enabled || Chaplaincy.Qualified(task.Realm, Clan.PlayerClan) == false))
                || (task.Duty == Chaplaincy.Concord && !BellumCivileOptions.EnableDynamicRelationDrift)
                || task.Duty == DefensivePactThreatRules.ChancellorAssignmentId && !BellumCivileOptions.DefensivePactsActive) return false;
            if (task.Contact != null)
                return task.Contact.IsAlive && !task.Contact.IsPrisoner && task.Contact.Clan?.Leader == task.Contact
                    && (task.Foreign == null ? task.Contact.Clan.Kingdom == task.Realm :
                        task.Foreign.Leader == task.Contact && !task.Foreign.IsEliminated && !task.Realm.IsAtWarWith(task.Foreign));
            if (task.Pending == 0 && task.Completed == 0) return false;
            if (task.Duty == CouncilBrief.Highway && !NeedsVisit(task, task.Site)) return false;
            return task.Duty != "spymaster_uncover_dissent"
                || Plotters(task.Realm)?.Any(f => task.Conspiracy == null || f == task.Conspiracy) == true;
        }

        private static void ReviewStops(CouncilBrief task, CouncilErrandQuest quest)
        {
            if (task == null || task.Investigation) return;
            for (int bit = 1; bit <= 4; bit <<= 1)
            {
                if ((task.Pending & bit) == 0 || NeedsVisit(task, task.Stop(bit))) continue;
                task.Excused |= bit;
                quest?.ReportStop(task.Stop(bit), true);
            }
        }

        private void ShowCouncilTask()
        {
            if (InformationManager.IsAnyInquiryActive() || !(Game.Current?.GameStateManager?.ActiveState is MapState map)
                || map.AtMenu || map.MapConversationActive || map.NextIncident != null || PlayerEncounter.Current != null
                || Campaign.Current.CurrentMenuContext != null || Campaign.Current.ConversationManager?.IsConversationFlowActive == true) return;
            var task = _councilOffer;
            ReviewStops(task, null);
            if (!CanInvite(task) || task.Due <= CampaignTime.Now.ToDays || !task.Investigation && task.Pending == 0)
            { _councilOffer = null; return; }
            _offeringTask = true;
            void Answer(bool accept)
            {
                _offeringTask = false;
                if (_councilOffer != task) return;
                _councilOffer = null;
                _lastTaskDay = (float)CampaignTime.Now.ToDays;
                if (!accept || !CanInvite(task) || task.Due <= CampaignTime.Now.ToDays) return;
                _councilQuest = new CouncilErrandQuest(task);
                _councilQuest.StartQuest();
            }
            InformationManager.ShowInquiry(new InquiryData(task.Title.ToString(), task.Letter().ToString(), true, true,
                new TextObject("{=BC_TaskAccept}It shall be done.").ToString(),
                new TextObject("{=BC_TaskRefuse}You must send another.").ToString(), () => Answer(true), () => Answer(false)), true, false);
        }

        private void ReviewCouncilTask(float day)
        {
            if (_councilOffer != null && (_councilOffer.Due <= day || !CanInvite(_councilOffer))) _councilOffer = null;
            var task = TaskInHand;
            if (task == null) return;
            ReviewStops(task, _councilQuest);
            if (!ValidTask(task) || (task.Investigation && day > task.Due + 1))
                CancelTask();
            else if (!task.Investigation && task.Finished)
                FinishTask(task, true);
            else if (!task.Investigation && day >= task.Due)
                FinishTask(task, false);
        }

        private void CancelTask()
        {
            var q = _councilQuest;
            _councilQuest = null;
            if (q?.IsOngoing == true)
                q.CompleteQuestWithCancel(new TextObject("{=BC_TaskReleased}Word has come from court. The matter is no longer in your hands, and the Crown releases you from your charge."));
        }

        private void CompleteStop(CouncilBrief task, Settlement place, Action apply = null)
        {
            if (!AtTaskSite(task) || place != Settlement.CurrentSettlement || task.Investigation) return;
            int bit = task.StopAt(place);
            if (bit == 0) return;
            // A delivery can itself remove the need that made the stop valid.
            apply?.Invoke();
            task.Completed |= bit;
            ReviewStops(task, _councilQuest);
            _councilQuest.ReportStop(place, false);
            if (task.Finished) FinishTask(task, true);
        }

        private void FinishTask(CouncilBrief task, bool success)
        {
            if (task == null || task != TaskInHand) return;
            if (!ValidTask(task)) { CancelTask(); return; }
            if (success && !task.Investigation && (task.Pending != 0 || task.Contact == null && !task.Finished)) return;
            var q = _councilQuest;
            _councilQuest = null;
            var seat = GetOfficeRecord(task.Realm, task.Office);
            if (task.CreditsAssignment(seat))
                seat.ReportTask(success);
            seat.ChangeControversy(success ? -CouncilBrief.TaskControversy : CouncilBrief.TaskControversy, success ? "task successful" : "task failed",
                (float)CampaignTime.Now.ToDays);
            if (task.Ruler != task.Officer)
                RelationMemoryService.ApplyChangeWithDefaultDuration(task.Ruler, task.Officer, CouncilBrief.TaskRelation(success),
                    false, RelationMemorySources.CouncilWork, RelationMemoryScope.Personal, task.Title.ToString());
            q.Report(success);
        }

        internal int InvestigationVerdict(string mission)
        {
            try
            {
                var task = TaskInHand;
                return task?.Investigation == true && task.PlotId == mission && ValidTask(task) ? task.Verdict : 0;
            }
            catch (Exception ex)
            {
                // The paid mission still needs to resolve or refund if the journal is unavailable.
                BellumCivileLogger.Log($"Council investigation unavailable for {mission}: {ex}");
                return 0;
            }
        }

        internal void OnHostilePlotResolved(Kingdom victim, bool exposed, string mission = null)
        {
            // The personal investigation is this very plot, not a second success or failure.
            if (mission != null && ResolveInvestigation(mission, true)) return;
            if (victim != null && GetOfficeHolder(victim, PrivyCouncilOffice.Spymaster)?.Leader?.IsPrisoner == false)
                AddControversy(victim, PrivyCouncilOffice.Spymaster, exposed ? -5f : 5f,
                    exposed ? "foreign plot exposed" : "foreign plot succeeded");
        }

        internal bool ResolveInvestigation(string mission, bool valid)
        {
            if (_councilOffer?.PlotId == mission) _councilOffer = null;
            var task = TaskInHand;
            if (task == null || !task.Investigation || task.PlotId != mission) return false;
            try
            {
                if (!valid || !ValidTask(task)) { CancelTask(); return false; }
                // If the player waited in town until the plot came due, the watch still reports in the journal.
                if (task.GuardReport)
                {
                    task.GuardReport = false;
                    _councilQuest.Record(WatchReport(task.Verdict));
                }
                FinishTask(task, task.Verdict == 1);
            }
            catch (Exception ex)
            {
                // A failing journal notification must not trigger a second assessment.
                BellumCivileLogger.Log($"Council investigation failed for {mission}: {ex}");
            }
            return true;
        }
    }
}
