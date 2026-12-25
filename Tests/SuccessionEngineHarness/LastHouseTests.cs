using System;
using System.Collections.Generic;
using System.Reflection;
using BellumCivile.Behaviors;
using BellumCivile.Patches;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.Core;
using TaleWorlds.Library;

internal static partial class ClanSwitchTests
{
    private static int _markedDeaths;
    private static bool _dynastyEnabled = true;
    private static bool DynastySetting(ref bool __result) { __result = _dynastyEnabled; return false; }

    private static bool SettleMarkedDeath(Hero __0)
    {
        if (__0 == Hero.MainHero || __0.Clan == Clan.PlayerClan || __0.Clan.Leader != __0)
            throw new InvalidOperationException("The previous head must die as an NPC in the original house.");
        _markedDeaths++;
        Field(__0, "_heroState", Hero.CharacterStates.Dead);
        return false;
    }

    private static Hero _keeper;
    private static int _appointments, _retirements;
    private static bool AppointKeeper(ref Hero __result)
    {
        _appointments++;
        __result = _keeper = House("bc_dynasty_escort" + _appointments, 0).Leader;
        Field(_keeper.Clan, "_heroesCache", new MBList<Hero> { _keeper });
        return false;
    }
    private static bool RetireKeeper(Hero __0)
    {
        if (__0 != _keeper || __0 == Hero.MainHero) throw new InvalidOperationException("Premature retirement");
        Field(__0, "_heroState", Hero.CharacterStates.Disabled);
        return false;
    }
    private static bool RemoveEscort(Clan __0)
    {
        if (__0 != _keeper.Clan || __0 == Clan.PlayerClan || !_keeper.IsDisabled)
            throw new InvalidOperationException("Invalid caretaker cleanup");
        _retirements++;
        Houses.Remove(__0);
        return false;
    }

    private static void RunLastHouse(Action<bool, string> check, Action<MethodInfo, string> replace, Hero player,
        Hero cadet, Clan nested, Action tick, Action reload, Func<bool> pending)
    {
        replace(AccessTools.Method(typeof(KillCharacterAction), "ApplyByDeathMarkForced"), nameof(SettleMarkedDeath));
        replace(AccessTools.Method(typeof(CrownAccessionBehavior), "CreateDynastyCaretaker"), nameof(AppointKeeper));
        replace(AccessTools.Method(typeof(DisableHeroAction), "Apply"), nameof(RetireKeeper));
        replace(AccessTools.Method(typeof(DestroyClanAction), "ApplyByClanLeaderDeath"), nameof(RemoveEscort));
        replace(AccessTools.PropertyGetter(Guard.Assembly.GetType("BellumCivile.BellumCivileOptions"),
            "DynasticContinuation"), nameof(DynastySetting));
        object Call(string method, params object[] args) => AccessTools.Method(typeof(CrownAccessionBehavior), method)
            .Invoke(CrownAccessionBehavior.Instance, args);
        var house = player.Clan;
        Game.Current.PlayerTroop = player.CharacterObject;
        Set(Campaign.Current, "PlayerDefaultFaction", house);
        Set(Campaign.Current, "MainParty", player.PartyBelongedTo);
        Dictionary<Hero, int> Open(Hero local = null)
        {
            var result = new Dictionary<Hero, int>();
            if (local != null) result.Add(local, 10);
            PlayerRegencyDeathPreparationPatch.Prefix(Hero.MainHero, out bool state);
            try { PlayerRegencyCandidatePatch.Postfix(Clan.PlayerClan, ref result); }
            finally { PlayerRegencyDeathPreparationPatch.Finalizer(state); }
            return result;
        }
        var empty = new Dictionary<Hero, int>();
        PlayerRegencyCandidatePatch.Postfix(house, ref empty);
        check(empty.Count == 0, "Ordinary household queries never create a foreign inheritance");
        check(Open(player).ContainsKey(player) && !(bool)Call("CanContinueLastHouse", cadet),
            "Existing local candidates prevent emergency continuation");
        _dynastyEnabled = false;
        check(Open().Count == 0, "The opt-out leaves native game over intact");
        _dynastyEnabled = true;
        _ironman = true;
        check(Open().Count == 0, "Emergency continuation respects Ironman");
        _ironman = false;
        Houses.Remove(nested);
        var parent = cadet.Father;
        Field(cadet, "_father", null);
        check(Open().Count == 0, "Without a relative, a shared dynasty record cannot prevent game over");
        Field(cadet, "_father", parent);
        _law = true;
        var choices = Open();
        check(choices.Count == 1 && choices.ContainsKey(cadet) && (bool)Call("CanContinueLastHouse", cadet),
            "When the local line ends the eldest eligible branch enters the actual death picker");
        check(Open().ContainsKey(cadet) && _appointments == 0, "A repeated heir query retains the same branch without side effects");
        check(Call("LastHouseConfirmation", cadet).ToString().Contains(cadet.Clan.StringId)
            && Hero.MainHero == player, "The emergency confirmation identifies the other house before committing");
        Set(player, "DeathMark", KillCharacterAction.KillCharacterActionDetail.DiedOfOldAge);
        int count = _after;
        var selected = cadet;
        check(!PlayerHeirSelectionLawPatch.Prefix(ref selected) && Hero.MainHero == cadet
            && Clan.PlayerClan == cadet.Clan && _after == count + 1 && _markedDeaths == 1 && player.IsDead,
            "Change control once, then settle the death, skipping native same-house inheritance");
        check(_appointments == 0 && player.Gold == 300 && cadet.Gold == 900 && cadet.Clan.Leader == cadet
            && !(bool)Call("CanContinueLastHouse", cadet), "The emergency switch does not merge or duplicate the estates");
        _law = false;
        void RestorePlayer()
        {
            Set(player, "DeathMark", KillCharacterAction.KillCharacterActionDetail.None);
            Field(player, "_heroState", Hero.CharacterStates.Active);
            Game.Current.PlayerTroop = player.CharacterObject;
            Set(Campaign.Current, "PlayerDefaultFaction", house);
            Set(Campaign.Current, "MainParty", player.PartyBelongedTo);
        }
        RestorePlayer();
        Houses.Add(nested);
        cadet.PartyBelongedTo.IsDisbanding = true;
        choices = Open();
        check(choices.Count == 1 && choices.ContainsKey(nested.Leader)
            && !Call("LastHouseConfirmation", nested.Leader).ToString().Contains("caretaker"),
            "One ready nested branch removes the need for a caretaker even if the nearest branch is blocked");
        Set(player, "DeathMark", KillCharacterAction.KillCharacterActionDetail.DiedOfOldAge);
        var ready = nested.Leader;
        check(!PlayerHeirSelectionLawPatch.Prefix(ref ready) && Hero.MainHero == ready && _appointments == 0,
            "The last house can continue directly with a ready descendant");
        RestorePlayer();
        Houses.Remove(nested);
        check(Open().ContainsKey(cadet) && Call("LastHouseConfirmation", cadet).ToString().Contains("caretaker")
            && _appointments == 0, "An unsafe last branch is offered without creating a caretaker during preview");
        Set(player, "DeathMark", KillCharacterAction.KillCharacterActionDetail.DiedOfOldAge);
        check(!PlayerHeirSelectionLawPatch.Prefix(ref selected) && _appointments == 1 && _markedDeaths == 3
            && player.IsDead && Hero.MainHero == _keeper && _keeper.Clan != house && _keeper.Clan != cadet.Clan
            && _keeper.Gold == 0 && pending(), "Only an entirely blocked succession needs a separate temporary caretaker");
        _confirmation = null;
        _day += 30;
        reload(); tick();
        check(_confirmation == null && pending() && _retirements == 0 && _appointments == 1,
            "A reload retains the original appointment while the chosen branch is unsafe");
        var guards = Guard.Assembly.GetType("BellumCivile.Patches.DynastyCaretakerPatch", true);
        bool Allows(string method, params object[] args) => (bool)AccessTools.Method(guards, method).Invoke(null, args);
        var realm = Blank<Kingdom>();
        check(!Allows("Join", _keeper.Clan, realm) && !Allows("Found", _keeper.Clan) && !Allows("Grant", _keeper),
            "The escort cannot enter royal service, found a realm or receive land");
        check(Allows("Join", _keeper.Clan, null) && Allows("Join", house, realm)
            && Allows("Found", cadet.Clan) && Allows("Grant", cadet), "Real houses and departures are unaffected");
        var previousKeeper = _keeper;
        _dynastyEnabled = false;
        var replacements = Open(previousKeeper);
        check(replacements.Count == 1 && replacements.ContainsKey(cadet),
            "A dying caretaker uses the original bloodline, not the escort or a new MCM preference");
        Set(previousKeeper, "DeathMark", KillCharacterAction.KillCharacterActionDetail.DiedOfOldAge);
        check(!PlayerHeirSelectionLawPatch.Prefix(ref selected) && Hero.MainHero == _keeper && _keeper != previousKeeper
            && previousKeeper.IsDead && _appointments == 2 && _markedDeaths == 4 && pending(),
            "An unsafe branch can outlive a second death without replaying the original estate");
        _dynastyEnabled = true;
        Field(cadet.Clan, "_heroesCache", new MBList<Hero> { cadet });
        cadet.Clan.SetLeader(null);
        Call("ResumePending"); tick(); tick();
        reload(); tick();
        check(pending() && Hero.MainHero == _keeper && _confirmation == null,
            "An interregnum with living kin survives a reload without offering an unofficial head");
        cadet.Clan.SetLeader(cadet);
        Set(cadet.Clan, "IsUnderMercenaryService", true);
        Call("ResumePending"); tick(); tick();
        check(pending() && _confirmation == null, "A temporary contract is not the end of a dynasty");
        Set(cadet.Clan, "IsUnderMercenaryService", false);
        cadet.PartyBelongedTo.IsDisbanding = false;
        Call("ResumePending");
        tick(); tick();
        check(_confirmation.Text.Contains("retire") && _confirmation.Text.Contains(cadet.StringId) && Hero.MainHero == _keeper,
            "The caretaker must confirm before the final handover");
        _confirmation.AffirmativeAction();
        _confirmation = null;
        Field(ready, "_clan", cadet.Clan);
        Field(ready.PartyBelongedTo, "_actualClan", cadet.Clan);
        cadet.Clan.SetLeader(ready);
        tick();
        check(Hero.MainHero == _keeper && pending() && _retirements == 0,
            "A new head cannot inherit consent to a caretaker transfer");
        reload(); tick();
        check(_confirmation != null && _confirmation.Text.Contains(ready.StringId) && Hero.MainHero == _keeper,
            "Reloading between the last stale offer and the new one rechecks the dynasty");
        cadet.Clan.SetLeader(cadet);
        Field(ready, "_clan", nested);
        Field(ready.PartyBelongedTo, "_actualClan", nested);
        _confirmation.AffirmativeAction();
        _confirmation = null;
        tick(); tick();
        check(_confirmation != null && _confirmation.Text.Contains(cadet.StringId) && Hero.MainHero == _keeper,
            "A restored head needs a fresh confirmation too");
        _confirmation.AffirmativeAction();
        tick(); tick();
        check(!pending() && Hero.MainHero == cadet && Clan.PlayerClan == cadet.Clan && _keeper.IsDisabled
            && _retirements == 1 && _markedDeaths == 4 && cadet.Gold == 900,
            "The escort retires exactly once after control changes, without a second death or inheritance");
        RestorePlayer();
        Set(cadet.Clan, "IsUnderMercenaryService", true);
        check(Open().ContainsKey(cadet) && Call("LastHouseConfirmation", cadet).ToString().Contains("caretaker"),
            "A contract already in force at the original death allows waiting, not command");
        Set(player, "DeathMark", KillCharacterAction.KillCharacterActionDetail.DiedOfOldAge);
        check(!PlayerHeirSelectionLawPatch.Prefix(ref selected) && pending() && _appointments == 3,
            "The temporary household can wait for an initial contract to end");
        Set(cadet.Clan, "IsUnderMercenaryService", false);
        var lastKeeper = _keeper;
        check(Open(lastKeeper).ContainsKey(cadet) && (bool)Call("CanContinueLastHouse", cadet),
            "A second death now offers the available house, not a member of the retinue");
        Set(lastKeeper, "DeathMark", KillCharacterAction.KillCharacterActionDetail.DiedOfOldAge);
        check(!PlayerHeirSelectionLawPatch.Prefix(ref selected) && Hero.MainHero == cadet && !pending()
            && lastKeeper.IsDead && _appointments == 3 && _markedDeaths == 6 && _retirements == 1,
            "A ready branch takes over directly on the caretaker's death without another appointment");
        Set(player, "DeathMark", KillCharacterAction.KillCharacterActionDetail.None);
        Field(player, "_heroState", Hero.CharacterStates.Active);
    }
}
