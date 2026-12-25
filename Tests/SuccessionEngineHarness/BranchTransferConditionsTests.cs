using System;
using System.Collections.Generic;
using System.Reflection;
using BellumCivile;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;
using TaleWorlds.Core;
using TaleWorlds.Library;

internal static partial class ClanSwitchTests
{
    private static Hero _wounded;
    private static bool Wounded(Hero __instance, ref bool __result) { __result = __instance == _wounded; return false; }

    // The native captivity hook opens a game menu. Simulate its player binding
    // without calling the renderer or touching the prisoner's roster.
    private static bool BindCaptivity()
    {
        Field(Campaign.Current.PlayerCaptivity, "_captorParty", Hero.MainHero.PartyBelongedToAsPrisoner);
        return false;
    }

    private static void RunTransferConditions(Action<bool, string> check, Action<MethodInfo, string> replace, Clan source)
    {
        var branch = House("tested", 700);
        var leader = branch.Leader;
        var party = leader.PartyBelongedTo;
        var former = source.Leader;
        string Confirm() => CheatCommands.TestClanSwitch(new List<string> { "confirm", branch.StringId, leader.StringId });
        void Reset()
        {
            Game.Current.PlayerTroop = former.CharacterObject;
            Set(Campaign.Current, "PlayerDefaultFaction", source);
            Set(Campaign.Current, "MainParty", former.PartyBelongedTo);
        }
        replace(AccessTools.Method(typeof(CampaignEventDispatcher), "OnGovernorChanged"), nameof(Skip));
        replace(AccessTools.Method(typeof(CampaignEventDispatcher), "OnPartyRemovedFromArmy"), nameof(Skip));
        replace(AccessTools.Method(typeof(CampaignEventDispatcher), "OnPartyLeftArmy"), nameof(Skip));
        replace(AccessTools.Method(typeof(MobilePartyAi), "SetInitiative"), nameof(Skip));
        replace(AccessTools.Method(typeof(PlayerCaptivity), "OnPlayerCharacterChanged"), nameof(BindCaptivity));
        replace(AccessTools.PropertySetter(typeof(MobileParty), "Position"), nameof(Skip));
        var town = Blank<Town>();
        var settlement = Blank<Settlement>();
        var dungeon = Blank<PartyBase>();
        Set(dungeon, "Settlement", settlement);
        Set(settlement, "Party", dungeon);
        settlement.IsActive = true;
        Field(town, "_owner", dungeon);
        Field(party, "_currentSettlement", settlement);
        settlement.SiegeEvent = Blank<SiegeEvent>();
        check(Confirm().Contains("siege") && Hero.MainHero == former, "A besieged settlement cannot be evacuated by switching");
        settlement.SiegeEvent = null;
        _wounded = leader;
        string result = Confirm();
        check(result.Contains("Now playing") && MobileParty.MainParty == party && leader.IsWounded
            && leader.CurrentSettlement == null, "A wounded commander departs a peaceful settlement with the same party: " + result);
        _wounded = null;
        Reset();

        var ally = House("commander", 1100);
        var other = ally.Leader.PartyBelongedTo;
        var army = Blank<Army>();
        Field(army, "_parties", new MBList<MobileParty> { party, other });
        Field(party, "_army", army);
        Field(other, "_army", army);
        Set(army, "LeaderParty", party);
        result = Confirm();
        check(result.Contains("Now playing") && party.Army == army && army.LeaderParty == MobileParty.MainParty
            && army.Parties.Count == 2, "Taking command preserves the existing army: " + result);
        Reset();
        Set(army, "LeaderParty", other);
        Field(other, "_attachedParties", new MBList<MobileParty> { party });
        Field(party, "_attachedTo", other);
        var side = Blank<MapEventSide>();
        Field(side, "_mapEvent", Blank<MapEvent>());
        Field(other.Party, "_mapEventSide", side);
        check(Confirm().Contains("army") && party.AttachedTo == other && party.Army == army,
            "A fighting army cannot be detached by taking over a subordinate");
        Field(other.Party, "_mapEventSide", null);
        result = Confirm();
        check(result.Contains("Now playing") && party.AttachedTo == null && party.Army == null
            && other.Army == army && army.Parties.Count == 1 && other.AttachedParties.Count == 0,
            "Native army removal detaches only the incoming member: " + result);
        Reset();
        var outgoing = former.PartyBelongedTo;
        Field(army, "_parties", new MBList<MobileParty> { outgoing, other });
        Field(outgoing, "_army", army);
        Field(outgoing, "_attachedTo", other);
        Field(other, "_attachedParties", new MBList<MobileParty> { outgoing });
        result = Confirm();
        check(result.Contains("Now playing") && outgoing.Army == army && outgoing.AttachedTo == other
            && outgoing.Ai.RethinkAtNextHourlyTick, "The outgoing party keeps serving its army under AI control");
        Reset();
        Field(outgoing, "_attachedTo", null);
        Field(outgoing, "_army", null);
        Field(other, "_army", null);

        Field(leader, "_partyBelongedTo", null);
        Field(leader, "_heroState", Hero.CharacterStates.Fugitive);
        result = Confirm();
        check(result.Contains("Now playing") && leader.IsActive && MobileParty.MainParty != party
            && MobileParty.MainParty.Owner == leader && former.Gold == 300 && leader.Gold == 700,
            "A fugitive uses the new native main party rather than the outgoing estate: " + result);
        Reset();
        Field(leader, "_partyBelongedTo", null);
        Field(leader, "_stayingInSettlement", settlement);
        town.Governor = leader;
        result = Confirm();
        check(result.Contains("Now playing") && town.Governor == null && leader.GovernorOf == null
            && MobileParty.MainParty == leader.PartyBelongedTo, "Taking the field vacates the governorship: " + result);
        Reset();

        Field(leader, "_partyBelongedTo", null);
        Field(leader, "_heroState", Hero.CharacterStates.Prisoner);
        var captivity = Blank<PlayerCaptivity>();
        Set(Campaign.Current, "PlayerCaptivity", captivity);
        check(Confirm().Contains("prisoner transfer") && Hero.MainHero == former, "Do not invent a captor during a transfer");
        Set(dungeon, "PrisonRoster", TaleWorlds.CampaignSystem.Roster.TroopRoster.CreateDummyTroopRoster());
        Set(other.Party, "MobileParty", other);
        foreach (var captor in new[] { dungeon, other.Party })
        {
            Set(leader, "PartyBelongedToAsPrisoner", captor);
            captor.PrisonRoster.AddToCounts(leader.CharacterObject, 1);
            int count = captor.PrisonRoster.TotalManCount;
            check(CheatCommands.TestClanSwitch(new List<string> { branch.StringId }).Contains("begin in captivity")
                && !PlayerCaptivity.IsCaptive && Hero.MainHero == former, "The preview warns of captivity without starting it");
            if (captor.IsMobile)
            {
                Field(other, "_isCurrentlyAtSea", true);
                check(Confirm().Contains("land") && Hero.MainHero == former, "A captive at sea waits for land");
                Field(other, "_isCurrentlyAtSea", false);
            }
            result = Confirm();
            check(result.Contains("Now playing") && Hero.MainHero == leader && leader.IsPrisoner
                && PlayerCaptivity.CaptorParty == captor && !MobileParty.MainParty.IsActive
                && captor.PrisonRoster.TotalManCount == count && leader.PartyBelongedTo == null,
                "The captive keeps the same " + (captor.IsMobile ? "mobile captor" : "dungeon") + ": " + result);
            Reset();
            Field(captivity, "_captorParty", null);
        }
        Houses.Remove(ally);
        Houses.Remove(branch);
    }
}
