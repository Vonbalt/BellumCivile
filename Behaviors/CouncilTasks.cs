using System;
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

        private bool MayOffer(Kingdom realm, float day) =>
            _councilOffer == null && TaskInHand == null && !_offeringTask
            && (_lastTaskDay <= 0 || day >= _lastTaskDay + 14)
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
            if (seat == null || seat.Office == PrivyCouncilOffice.Marshal || seat.Office > PrivyCouncilOffice.Spymaster)
                return "Serve as Chancellor, Seneschal or Spymaster first.";
            float day = (float)CampaignTime.Now.ToDays;
            string status = $"{seat.Office}: {seat.AssignmentId}, {seat.Stage}, {seat.Remaining(day):0.0} days left.";
            if ((_councilOffer ?? TaskInHand) is CouncilBrief task)
                return status + $" {task.Title}: {task.Instructions()}";
            if (!offer) return status;
            if (!seat.Preparing || seat.Effort != 0 || seat.Remaining(day) < 1f)
                return status + " A fresh undertaking in preparation is required.";
            if (seat.AssignmentId == "spymaster_counter_espionage")
                return status + " An actual hostile mission is required.";
            if (!MayOffer(realm, day)) return status + " No opportunity available yet (14-day interval or unable to serve).";
            seat.MarkTaskChecked();
            ConsiderTask(realm, seat, day, true);
            return status + (_councilOffer == null ? " No valid target." : " Request queued for the map.");
        }

        private void ConsiderTask(Kingdom realm, PrivyCouncilOfficeRecord seat, float day, bool force = false)
        {
            if (!MayOffer(realm, day) || (!force && MBRandom.RandomFloat >= PrivyCouncilOfficeRecord.TaskChance(seat.Skill))) return;
            var task = NewBrief(realm, seat, seat.DueDay);
            switch (seat.AssignmentId)
            {
                case "chancellor_appease_nobles":
                    task.Contact = GetEligibleCouncilClans(realm, false)
                        .Where(c => c != Clan.PlayerClan && c != realm.RulingClan && c.Leader.GetRelation(task.Ruler) < 25)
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
                case "spymaster_uncover_dissent":
                case "spymaster_sow_rumors":
                    var sites = realm.Fiefs.Where(t => t?.Settlement != null && !t.Settlement.IsUnderSiege);
                    if (task.Grain) sites = sites.Where(t => t.FoodStocks < 50f && t.FoodStocksUpperLimit() - t.FoodStocks >= task.Quantity);
                    if (task.Duty == "seneschal_restore_order") sites = sites.Where(t => t.Loyalty < 40);
                    if (task.Duty == "spymaster_uncover_dissent" && !HasPlotters(realm)) return;
                    task.Site = sites.Select(t => t.Settlement)
                        .OrderBy(s => s.GatePosition.DistanceSquared(MobileParty.MainParty.Position)).FirstOrDefault();
                    break;
                default:
                    return;
            }
            if (ValidTask(task)) _councilOffer = task;
        }

        private static bool HasPlotters(Kingdom realm) =>
            Campaign.Current.GetCampaignBehavior<FactionManagerBehavior>()?.GetFactionsInKingdom(realm)
                .Any(f => f != null && !f.IsIdeology && !f.IsCivilWarActive()) == true;

        internal void OfferInvestigation(Kingdom victim, string mission, int action, float due)
        {
            float day = (float)CampaignTime.Now.ToDays;
            if (!MayOffer(victim, day) || !HoldsExistingOffice(Clan.PlayerClan, PrivyCouncilOffice.Spymaster)) return;
            var seat = GetOfficeRecord(victim, PrivyCouncilOffice.Spymaster);
            if (seat == null) return;
            float skill = GetEffectiveCoreOfficeCompetence(victim, seat.Office);
            float chance = PrivyCouncilOfficeRecord.TaskChance(skill);
            if (seat.AssignmentId == "spymaster_counter_espionage" && seat.Setback == 0) chance += .2f;
            if (MBRandom.RandomFloat >= chance) return;
            var site = victim.Fiefs.Where(t => t.IsTown && !t.Settlement.IsUnderSiege)
                .Select(t => t.Settlement).OrderBy(s => s.GatePosition.DistanceSquared(MobileParty.MainParty.Position)).FirstOrDefault();
            if (site == null || site.GatePosition.Distance(MobileParty.MainParty.Position) > (due - day) * 24 * 2) return;
            var task = NewBrief(victim, seat, due);
            task.Site = site;
            task.PlotId = mission;
            task.PlotType = action;
            task.Clue = MBRandom.RandomInt(3);
            task.Suspect = MBRandom.RandomInt(3);
            _councilOffer = task;
        }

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
                || task.Duty == DefensivePactThreatRules.ChancellorAssignmentId && !BellumCivileOptions.DefensivePactsActive) return false;
            if (task.Contact != null)
                return task.Contact.IsAlive && !task.Contact.IsPrisoner && task.Contact.Clan?.Leader == task.Contact
                    && (task.Foreign == null ? task.Contact.Clan.Kingdom == task.Realm :
                        task.Foreign.Leader == task.Contact && !task.Foreign.IsEliminated && !task.Realm.IsAtWarWith(task.Foreign));
            if (task.Site?.Town == null || task.Site.OwnerClan?.Kingdom != task.Realm || task.Site.IsUnderSiege) return false;
            if (task.Grain && (task.Site.Town.FoodStocks >= 50f ||
                task.Site.Town.FoodStocks > task.Site.Town.FoodStocksUpperLimit() - task.Quantity)) return false;
            if (task.Duty == "seneschal_restore_order" && task.Site.Town.Loyalty >= 40) return false;
            return task.Duty != "spymaster_uncover_dissent" || HasPlotters(task.Realm);
        }

        private void ShowCouncilTask()
        {
            if (InformationManager.IsAnyInquiryActive() || !(Game.Current?.GameStateManager?.ActiveState is MapState map)
                || map.AtMenu || map.MapConversationActive || map.NextIncident != null || PlayerEncounter.Current != null
                || Campaign.Current.CurrentMenuContext != null || Campaign.Current.ConversationManager?.IsConversationFlowActive == true) return;
            var task = _councilOffer;
            if (!ValidTask(task) || task.Due <= CampaignTime.Now.ToDays) { _councilOffer = null; return; }
            _offeringTask = true;
            void Answer(bool accept)
            {
                _offeringTask = false;
                if (_councilOffer != task) return;
                _councilOffer = null;
                _lastTaskDay = (float)CampaignTime.Now.ToDays;
                if (!accept || !ValidTask(task) || task.Due <= CampaignTime.Now.ToDays) return;
                _councilQuest = new CouncilErrandQuest(task);
                _councilQuest.StartQuest();
            }
            InformationManager.ShowInquiry(new InquiryData(task.Title.ToString(), task.Letter().ToString(), true, true,
                new TextObject("{=BC_TaskAccept}I shall see to it.").ToString(),
                new TextObject("{=BC_TaskRefuse}Leave it to others.").ToString(), () => Answer(true), () => Answer(false)), true, false);
        }

        private void ReviewCouncilTask(float day)
        {
            if (_councilOffer != null && (_councilOffer.Due <= day || !ValidTask(_councilOffer))) _councilOffer = null;
            var task = TaskInHand;
            if (task == null) return;
            if (!ValidTask(task) || (task.Investigation && day > task.Due + 1))
                CancelTask();
            else if (!task.Investigation && day >= task.Due)
                FinishTask(task, false);
        }

        private void CancelTask()
        {
            var q = _councilQuest;
            _councilQuest = null;
            if (q?.IsOngoing == true)
                q.CompleteQuestWithCancel(new TextObject("{=BC_TaskReleased}Circumstances have changed. The Crown has released you from this duty."));
        }

        private void FinishTask(CouncilBrief task, bool success, Action apply = null)
        {
            if (task == null || task != TaskInHand) return;
            if (!ValidTask(task)) { CancelTask(); return; }
            // Delivering relief can itself remove the need that made this task valid.
            apply?.Invoke();
            var q = _councilQuest;
            _councilQuest = null;
            var seat = GetOfficeRecord(task.Realm, task.Office);
            if (!task.Investigation || (task.Duty == "spymaster_counter_espionage" && seat.Preparing && seat.Serial == task.Serial))
                seat.ReportTask(success);
            seat.ChangeControversy(success ? -3f : 2f, success ? "commission successful" : "commission failed",
                (float)CampaignTime.Now.ToDays);
            q.Report(success);
        }

        // Called by the real mission resolver only, after checking the sponsor and victim.
        internal int ResolveInvestigation(string mission, bool valid)
        {
            if (_councilOffer?.PlotId == mission) _councilOffer = null;
            var task = TaskInHand;
            if (task == null || !task.Investigation || task.PlotId != mission) return 0;
            int verdict = 0;
            try
            {
                if (!valid || !ValidTask(task)) { CancelTask(); return 0; }
                verdict = task.Verdict;
                FinishTask(task, verdict == 1);
            }
            catch (Exception ex)
            {
                // The paid mission must still resolve or refund if the journal fails.
                BellumCivileLogger.Log($"Council investigation failed for {mission}: {ex}");
            }
            return verdict;
        }
    }
}
