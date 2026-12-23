using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;
using BellumCivile;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Conversation.Persuasion;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;

internal static partial class CouncilCaptivityTests
{
    private static readonly Dictionary<CharacterObject, int> Levels = new Dictionary<CharacterObject, int>();
    private static bool TrainingTier(CharacterObject __instance, ref int __result)
    {
        if (!Levels.TryGetValue(__instance, out var tier)) return true;
        __result = tier;
        return false;
    }

    private static PartyBase _mainBase;
    private static bool MainBase(ref PartyBase __result) { __result = _mainBase; return false; }

    private static void CheckPersonalQuests(Action<bool, string> check, PrivyCouncilBehavior council, Settlement first,
        Settlement next, Func<PrivyCouncilOffice, float, PrivyCouncilOfficeRecord> appoint, Action invalidate,
        Action<MethodBase, string> patch)
    {
        T Blank<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));
        var type = council.GetType();
        var offer = AccessTools.Field(type, "_councilOffer");
        var current = AccessTools.Field(type, "_councilQuest");
        object Call(string name, params object[] args) => AccessTools.Method(type, name).Invoke(council, args);
        var wars = new MBList<IFaction>();
        AccessTools.Field(typeof(Kingdom), "_factionsAtWarWith").SetValue(_realm, wars);
        var marshal = appoint(PrivyCouncilOffice.Marshal, 20);
        marshal.SetAssignment(CouncilBrief.Muster, _day);
        marshal.BeginWork(Heads[_holder].StringId, _day, 50, .5f);
        invalidate();
        wars.Add(_enemy);
        check(council.DebugTask(true).Contains("await peace") && offer.GetValue(council) == null,
            "The debug offer cannot bypass a foreign war");
        wars.Clear();
        var house = Blank<Kingdom>();
        house.StringId = "bc_feud_test";
        wars.Add(house);
        check(!PrivyCouncilBehavior.CampaignDuties(_realm, marshal.Office), "A private feud does not suspend errands");
        wars.Clear();
        Call("CheckPersonalTask", _realm, marshal, _day);
        var muster = (CouncilBrief)offer.GetValue(council);
        check(marshal.TaskChecked && muster?.Duty == CouncilBrief.Muster && muster.Pending == 3,
            "An ordinary Marshal assignment can offer a two-stop muster");
        wars.Add(_enemy);
        check(!(bool)Call("CanInvite", muster), "An unsigned letter is withdrawn at the outbreak of war");
        Call("ReviewCouncilTask", _day);
        check(offer.GetValue(council) == null, "The withdrawn letter cannot block an investigation");
        var quest = Blank<CouncilErrandQuest>();
        quest.Brief = muster;
        current.SetValue(council, quest);
        Call("ReviewCouncilTask", _day);
        check(current.GetValue(council) == quest && marshal.Effort == 0, "An accepted muster continues during war");
        wars.Clear();

        foreach (var duty in new[] { "chancellor_appease_nobles", "chancellor_improve_foreign_relations",
            DefensivePactThreatRules.ChancellorAssignmentId, Chaplaincy.Devotion })
        {
            var brief = new CouncilBrief { Duty = duty, Site = first, Contact = Heads[_challenger] };
            check(!brief.Instructions().ToString().Contains("{") && brief.Objective().ToString().Contains("Then speak"),
                "A local inquiry precedes the audience: " + duty);
            brief.Completed = 1;
            check(brief.HasProof && !brief.Finished && brief.Objective().ToString().Contains("audience"),
                "Evidence alone cannot complete an audience: " + duty);
            brief.Missteps = 1;
            check(!brief.HasProof && brief.Finding(false).ToString().Contains("hearsay"), "No invented proof: " + duty);
            brief.Completed = brief.Missteps = 0;
            brief.Excused = 1;
            check(!brief.HasProof && brief.Pending == 0 && !brief.Finished, "An excused inquiry cannot grant proof: " + duty);
        }
        check(PrivyCouncilBehavior.AppealStrength(true, 0, 0) == PersuasionArgumentStrength.Easy
            && PrivyCouncilBehavior.AppealStrength(false, 0, 0) == PersuasionArgumentStrength.Hard
            && PrivyCouncilBehavior.AppealStrength(false, 1, 40) == PersuasionArgumentStrength.Easy,
            "Proof, the listener's traits and personal trust all count in persuasion");

        var hearing = new CouncilBrief { Duty = "seneschal_audit_vassals", Site = first, Second = next };
        hearing.Defer(next, _day);
        CouncilBrief Reload(CouncilBrief source)
        {
            var copy = Blank<CouncilBrief>();
            foreach (var field in typeof(CouncilBrief).GetFields(BindingFlags.NonPublic | BindingFlags.Instance))
                if (field.IsDefined(typeof(TaleWorlds.SaveSystem.SaveableFieldAttribute), false))
                    field.SetValue(copy, field.GetValue(source));
            return copy;
        }
        hearing = Reload(hearing);
        check(hearing.ReviewDay(next) == _day + 1 && hearing.ReviewDay(first) == 0 && hearing.Pending == 3,
            "A second-site setback leaves the first open and both hearings outstanding");
        patch(AccessTools.PropertyGetter(typeof(CharacterObject), "Tier"), nameof(TrainingTier));
        var recruits = Blank<CharacterObject>();
        var soldiers = Blank<CharacterObject>();
        var veterans = Blank<CharacterObject>();
        Levels[recruits] = 1;
        Levels[soldiers] = 2;
        Levels[veterans] = 3;
        Call("OnMusterTraining", veterans, soldiers, 8);
        Call("OnMusterTraining", recruits, soldiers, 3);
        muster = quest.Brief = Reload(muster);
        check(muster.Progress == 3 && !muster.Finished, "Only real promotions of low-tier troops count");
        _current = muster.Second;
        Call("CompleteStop", muster, _current, null);
        _current = muster.Site;
        Call("CompleteStop", muster, _current, null);
        check(muster.Pending == 0 && !muster.Finished && marshal.Effort == 0 && muster.Objective().ToString().Contains("3/8"),
            "Even the final inspection still requires the missing promotions");
        Call("OnMusterTraining", soldiers, veterans, 12);
        Call("OnMusterTraining", soldiers, veterans, 12);
        check(muster.Finished && muster.Progress == 8 && marshal.Effort == 1 && TaskRelations.Count == 1,
            "Surplus upgrades complete a muster once");
        marshal.SetAssignment(CouncilBrief.Highway, _day);
        marshal.BeginWork(Heads[_holder].StringId, _day, 50, .5f);
        var patrol = quest.Brief = new CouncilBrief { Duty = marshal.AssignmentId, Office = marshal.Office,
            Officer = Heads[_holder], Ruler = Heads[_crown], Site = first, Serial = marshal.Serial, Realm = _realm, Due = marshal.DueDay };
        current.SetValue(council, quest);
        var battle = Blank<MapEvent>();
        void Set(object instance, string field, object value) => AccessTools.Field(instance.GetType(), field).SetValue(instance, value);
        MapEventSide Side(PartyBase party)
        {
            var side = Blank<MapEventSide>();
            var participant = Blank<MapEventParty>();
            AccessTools.PropertySetter(typeof(MapEventParty), "Party").Invoke(participant, new object[] { party });
            Set(side, "_battleParties", new MBList<MapEventParty> { participant });
            return side;
        }
        _mainBase = Blank<PartyBase>();
        patch(AccessTools.PropertyGetter(typeof(PartyBase), "MainParty"), nameof(MainBase));
        var bandits = Blank<PartyBase>();
        var band = Blank<MobileParty>();
        Set(band, "<IsBandit>k__BackingField", true);
        Set(bandits, "<MobileParty>k__BackingField", band);
        Set(battle, "<Component>k__BackingField", Blank<FieldBattleEventComponent>());
        Set(battle, "_sides", new[] { Side(bandits), Side(_mainBase) });
        Set(battle, "_battleState", BattleState.AttackerVictory);
        Set(battle, "<Position>k__BackingField", first.GatePosition);
        Call("OnHighwayBattle", battle);
        check(patrol.Progress == 0, "Meet the watch before earning bandit credit");
        _current = first;
        Call("CompleteStop", patrol, first, null);
        Set(battle, "<Position>k__BackingField", new CampaignVec2(new Vec2(100, 100), true));
        Call("OnHighwayBattle", battle);
        check(!patrol.Finished && patrol.Progress == 0, "A distant victory cannot complete the patrol");
        Set(battle, "<Position>k__BackingField", first.GatePosition);
        Call("OnHighwayBattle", battle);
        patrol = quest.Brief = Reload(patrol);
        check(patrol.Progress == 1 && !patrol.Finished, "One local party counts once");
        var den = Blank<HideoutEventComponent>();
        Set(den, "<MapEvent>k__BackingField", battle);
        Set(den, "<MapEventSettlement>k__BackingField", first);
        Set(_mainBase, "_mapEventSide", battle.AttackerSide);
        Set(battle.AttackerSide, "<MissionSide>k__BackingField", BattleSideEnum.Attacker);
        Call("OnHighwayHideout", BattleSideEnum.Attacker, den, HideoutEventComponent.HideoutBattleEndState.Retreated);
        check(!patrol.Finished, "Retreating from a hideout is not a victory");
        Call("OnHighwayHideout", BattleSideEnum.Attacker, den, HideoutEventComponent.HideoutBattleEndState.Victory);
        check(patrol.Finished && marshal.Effort == 1 && TaskRelations.Count == 2, "A local hideout victory completes the patrol");

        var inventory = new ItemRoster();
        ItemObject Mount(int value, bool pack, int count)
        {
            var animal = Blank<ItemObject>();
            var component = Blank<HorseComponent>();
            AccessTools.Property(typeof(HorseComponent), "IsPackAnimal").SetValue(component, pack);
            AccessTools.Property(typeof(ItemObject), "ItemComponent").SetValue(animal, component);
            AccessTools.Property(typeof(ItemObject), "Value").SetValue(animal, value);
            inventory.AddToCounts(new EquipmentElement(animal), count);
            return animal;
        }
        Mount(10, false, 4);
        var mule = Mount(30, true, 2);
        check(PrivyCouncilBehavior.PackTrain(inventory) == null, "Riding horses cannot make up a shortage of pack animals");
        Mount(90, true, 1);
        var sumpter = Mount(50, true, 2);
        var train = PrivyCouncilBehavior.PackTrain(inventory);
        check(train.Count == 2 && train[0].EquipmentElement.Item == mule && train[0].Amount == 2
            && train[1].EquipmentElement.Item == sumpter && train[1].Amount == 1
            && PrivyCouncilBehavior.StillInTrain(inventory, train), "Three least expensive eligible beasts, split across stacks");
        inventory.AddToCounts(new EquipmentElement(mule), -1);
        check(!PrivyCouncilBehavior.StillInTrain(inventory, train) && inventory.GetItemNumber(sumpter) == 2,
            "A changed manifest blocks the whole handover without taking another stack");
    }
}
