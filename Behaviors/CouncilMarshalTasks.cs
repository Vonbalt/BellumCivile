using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    public sealed partial class PrivyCouncilBehavior
    {
        private static bool OnRoad(Settlement site, CampaignVec2 position) => position.IsOnLand
            && position.DistanceSquared(site.GatePosition) <= CouncilBrief.PatrolRange * CouncilBrief.PatrolRange;

        // Use the campaign's spatial index only at selection and when a watch is completed.
        private static bool ThreatenedRoad(Settlement site, int minimumBands)
        {
            int count = 0;
            var search = MobileParty.StartFindingLocatablesAroundPosition(site.GatePosition.ToVec2(), CouncilBrief.PatrolRange);
            for (var party = MobileParty.FindNextLocatable(ref search); party != null; party = MobileParty.FindNextLocatable(ref search))
                if (party.IsActive && party.IsBandit && party.CurrentSettlement == null && OnRoad(site, party.Position)
                    && ++count >= minimumBands) return true;
            return Hideout.All.Any(h => h.Settlement.IsVisible && OnRoad(site, h.Settlement.GatePosition) && h.IsInfested);
        }

        private void OnHighwayBattle(MapEvent battle)
        {
            var task = TaskInHand;
            if (task?.Duty != CouncilBrief.Highway || task.Completed == 0 || battle?.IsFieldBattle != true
                || battle.Winner == null || !OnRoad(task.Site, battle.Position)
                || !battle.Winner.Parties.Any(p => p.Party == PartyBase.MainParty)) return;
            var defeated = battle.Winner == battle.AttackerSide ? battle.DefenderSide : battle.AttackerSide;
            int bands = defeated.Parties.Count(p => p.Party?.MobileParty?.IsBandit == true);
            if (bands > 0) AdvanceMusterOrPatrol(task, bands);
        }

        private void OnHighwayHideout(BattleSideEnum winner, HideoutEventComponent hideout, HideoutEventComponent.HideoutBattleEndState result)
        {
            var task = TaskInHand;
            if (task?.Duty != CouncilBrief.Highway || task.Completed == 0 || winner != BattleSideEnum.Attacker
                || (result != HideoutEventComponent.HideoutBattleEndState.Victory && result != HideoutEventComponent.HideoutBattleEndState.SendTroops)
                || hideout?.MapEvent?.PlayerSide != winner || hideout.MapEventSettlement == null
                || !hideout.MapEvent.AttackerSide.Parties.Any(p => p.Party == PartyBase.MainParty)
                || !OnRoad(task.Site, hideout.MapEventSettlement.GatePosition)) return;
            AdvanceMusterOrPatrol(task, CouncilBrief.Bands);
        }

        private void CheckHighwayWatch()
        {
            var task = TaskInHand;
            if (task?.Duty != CouncilBrief.Highway || task.Completed == 0 || task.Due <= CampaignTime.Now.ToDays) return;
            var patrol = MobileParty.MainParty;
            if (patrol == null || patrol.CurrentSettlement != null || patrol.MapEvent != null || Hero.MainHero.IsPrisoner
                || !OnRoad(task.Site, patrol.Position)) return;
            if (++task.PatrolHours < CouncilBrief.WatchHours) return;
            // Never pay for an absent target alone. The Marshal must have kept watch in the district.
            task.PatrolHours = 0;
            if (ThreatenedRoad(task.Site, 1) || !InService(task)) return;
            _councilQuest.Record(new TextObject("{=BC_TaskQuietRoad}You have kept watch for a day. No robbers remain in the district and the carriers have taken to the road again."));
            AdvanceMusterOrPatrol(task, CouncilBrief.Bands);
        }

        private void OnMusterTraining(CharacterObject recruit, CharacterObject promoted, int count)
        {
            var task = TaskInHand;
            if (task?.Duty != CouncilBrief.Muster || task.Progress >= CouncilBrief.Trainees || count <= 0
                || recruit == null || promoted == null || recruit.IsHero || promoted.IsHero
                || recruit.Tier < 1 || recruit.Tier > 2 || promoted.Tier <= recruit.Tier) return;
            AdvanceMusterOrPatrol(task, count);
        }

        private void AdvanceMusterOrPatrol(CouncilBrief task, int count)
        {
            if (!InService(task)) return;
            task.Progress = Math.Min(task.Progress + count, task.Duty == CouncilBrief.Muster ? CouncilBrief.Trainees : CouncilBrief.Bands);
            if (task.Finished) FinishTask(task, true);
            else _councilQuest.Record(task.Objective());
        }

        internal static List<ItemRosterElement> PackTrain(ItemRoster roster)
        {
            var stacks = new List<ItemRosterElement>();
            for (int i = 0; i < roster.Count; i++)
            {
                var stack = roster.GetElementCopyAtIndex(i);
                if (stack.Amount > 0 && stack.EquipmentElement.Item?.HorseComponent?.IsPackAnimal == true)
                    stacks.Add(stack);
            }
            var train = new List<ItemRosterElement>();
            int needed = CouncilBrief.PackAnimals;
            foreach (var stack in stacks.OrderBy(s => s.EquipmentElement.GetBaseValue()))
            {
                int count = Math.Min(needed, stack.Amount);
                train.Add(new ItemRosterElement(stack.EquipmentElement, count));
                needed -= count;
                if (needed == 0) return train;
            }
            return null;
        }

        internal static bool StillInTrain(ItemRoster roster, List<ItemRosterElement> train)
        {
            foreach (var stack in train)
            {
                int index = roster.FindIndexOfElement(stack.EquipmentElement);
                if (index < 0 || roster.GetElementNumber(index) < stack.Amount) return false;
            }
            return true;
        }

        private void SupplyTrain(CouncilBrief task, Settlement place)
        {
            var train = PackTrain(MobileParty.MainParty.ItemRoster);
            if (train == null) return;
            var report = new TextObject(place == task.Second
                ? "{=BC_TaskBaggageReturn}The drovers have been lending the Crown's beasts to local merchants. The captain agrees to keep the keys himself. Hand over the following replacements?"
                : "{=BC_TaskBaggageCheck}The roll lists three beasts that died on the last march. The quartermaster has drawn fodder for them ever since. Have him repay it and hand over these replacements?");
            string manifest = string.Join("\n", train.Select(s => new TextObject("{=BC_TaskPackLine}{COUNT} x {BEAST}")
                .SetTextVariable("COUNT", s.Amount).SetTextVariable("BEAST", s.EquipmentElement.GetModifiedItemName()).ToString()));
            InformationManager.ShowInquiry(new InquiryData(task.Title.ToString(), report + "\n" + manifest, true, true,
                new TextObject("{=BC_TaskPackHand}Hand over the animals").ToString(),
                new TextObject("{=BC_TaskNotYet}Not yet").ToString(), () =>
                {
                    if (!AtTaskSite(task) || place != Settlement.CurrentSettlement) return;
                    var roster = MobileParty.MainParty.ItemRoster;
                    if (!StillInTrain(roster, train)) return;
                    CompleteStop(task, place, () =>
                    {
                        foreach (var stack in train) roster.AddToCounts(stack.EquipmentElement, -stack.Amount);
                    });
                }, null), true);
        }
    }
}
