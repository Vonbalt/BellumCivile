using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BellumCivile;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.Core;
using TaleWorlds.Library;

internal static partial class ClanSwitchTests
{
    private static bool BindWard(Hero __0)
    {
        Game.Current.PlayerTroop = __0.CharacterObject;
        return false;
    }

    private static void RunIncomingRegency(Action<bool, string> check, Action<MethodInfo, string> replace,
        Clan house, Hero parent, Hero successor, Hero localChild, Hero caretaker,
        Action start, Action tick, Action reload, Func<bool> pending)
    {
        var type = typeof(RegencyBehavior);
        var regencies = new RegencyBehavior();
        AccessTools.Property(type, "Instance").SetValue(null, regencies);
        object Invoke(string method, params object[] args) => AccessTools.Method(type, method).Invoke(regencies, args);
        var branch = caretaker.Clan;
        branch.IsNoble = house.IsNoble = true;
        house.SetLeader(successor);
        void PlayLocalSuccessor()
        {
            Game.Current.PlayerTroop = successor.CharacterObject;
            Set(Campaign.Current, "PlayerDefaultFaction", house);
            Set(Campaign.Current, "MainParty", successor.PartyBelongedTo);
        }
        PlayLocalSuccessor();
        Field(successor, "_father", parent);
        Hero MakeWard(string id)
        {
            var child = Blank<Hero>();
            child.StringId = id;
            Field(child, "_clan", branch);
            Field(child, "_originClan", branch);
            Field(child, "_father", parent);
            Field(child, "_heroState", Hero.CharacterStates.NotSpawned);
            Field(child, "_children", new MBList<Hero>());
            var troop = Blank<CharacterObject>();
            Field(troop, "_heroObject", child);
            Field(child, "_characterObject", troop);
            return child;
        }
        var ward = _minor = MakeWard("cadet_child");
        var sibling = _secondMinor = MakeWard("other_child");
        _family = _family.Concat(new[] { ward, sibling }).ToArray();
        Field(parent, "_children", new MBList<Hero> { successor, ward, sibling });
        Field(branch, "_heroesCache", new MBList<Hero> { caretaker, ward, sibling });
        Field(branch, "_companionsCache", new MBList<Hero>());
        var appointment = new RegencyRecord(branch.StringId, ward.StringId, caretaker.StringId, "former", CampaignTime.Now, false);
        var records = new List<RegencyRecord> { appointment };
        Field(regencies, "_regencies", records);
        _law = false;
        Field(ward, "_originClan", Houses.Single(c => c.StringId == "foreign"));
        start();
        check(!pending(), "A related caretaker cannot grant access to a child born outside the dynasty");
        Field(ward, "_originClan", branch);
        Field(ward, "_father", null);
        start();
        check(!pending(), "The child must be a blood relative in their own right");
        Field(ward, "_father", parent);
        Field(caretaker, "_father", null);
        Field(caretaker, "_originClan", null);
        appointment.ReplaceRegent(caretaker, true);
        _cheat = true;
        check(CheatCommands.TestClanSwitch(new List<string> { branch.StringId }).Contains("regency"),
            "An ordinary test switch cannot enter a regency");
        _cheat = false;
        _law = true;
        _rule = HouseSuccessionLaw.Primogeniture;
        start();
        check(!pending(), "Primogeniture favors the older local heir over a younger ward");
        _rule = HouseSuccessionLaw.Ultimogeniture;
        start(); reload(); tick();
        check(pending() && _confirmation != null && _confirmation.Text.Contains(ward.StringId)
            && _confirmation.Text.Contains(caretaker.StringId) && _confirmation.Text.Contains("comes of age"),
            "Ultimogeniture offers the younger ward and names the unrelated generated regent after reload");
        tick();
        check(!pending() && Hero.MainHero == successor && regencies.GetWard(branch) == ward,
            "Declining leaves the cadet appointment intact");

        _law = false;
        caretaker.PartyBelongedTo.IsDisbanding = true;
        start(); tick();
        var preview = CheatCommands.DynasticSuccession(new List<string>());
        check(pending() && _confirmation.Text.Contains("Will you wait") && preview.Contains(ward.StringId)
            && preview.Contains(caretaker.StringId) && preview.Contains("active party"),
            "Readiness checks the caretaker's party and names both people: " + preview);
        _confirmation.AffirmativeAction();
        tick();
        caretaker.PartyBelongedTo.IsDisbanding = false;
        reload(); tick();
        _confirmation.AffirmativeAction();
        appointment.ReplaceWard(sibling);
        tick();
        check(!pending() && Hero.MainHero == successor, "A different eligible child cannot inherit a saved offer");
        appointment.ReplaceWard(ward);
        start(); tick();
        _confirmation.AffirmativeAction();
        appointment.ReplaceRegent(successor, false);
        tick();
        check(!pending() && Hero.MainHero == successor, "A changed incoming appointment cancels confirmation");
        appointment.ReplaceRegent(caretaker, true);
        start(); tick();
        _confirmation.AffirmativeAction();
        _minor = null;
        tick();
        check(!pending() && Hero.MainHero == successor, "The incoming child's birthday invalidates the offer");

        _minor = ward;
        var peer = House("adult_branch", 1400);
        Field(peer.Leader, "_originClan", house);
        Field(peer.Leader, "_father", parent);
        AccessTools.Method(typeof(PartitionSuccessionBehavior), "RecordCadetDescent").Invoke(
            Campaign.Current.GetCampaignBehavior<PartitionSuccessionBehavior>(), new object[] { house, peer, peer.Leader });
        start(); tick();
        var selection = _branches?.InquiryElements.Single(e => e.Identifier == branch);
        check(selection != null && _branches.InquiryElements.Count == 2 && selection.Title.Contains(ward.StringId)
            && selection.Title.Contains(caretaker.StringId), "A mixed branch list identifies both ward and caretaker");
        _branches.AffirmativeAction(new List<InquiryElement> { selection });
        tick();
        check(Hero.MainHero == successor && _confirmation.Text.Contains(ward.StringId),
            "Selecting a child still requires explicit confirmation");
        _confirmation.AffirmativeAction();
        tick();
        check(!pending() && Hero.MainHero == caretaker && Clan.PlayerClan == branch
            && regencies.GetLegalClanHead(branch) == ward && house.Leader == successor,
            "An adult local successor can enter a minor's branch without displacing either rightful head");
        Houses.Remove(peer);

        // Repeat with a local regency. Both appointments must remain independent across the birthdays.
        PlayLocalSuccessor();
        _secondMinor = localChild;
        Field(localChild, "_heroState", Hero.CharacterStates.NotSpawned);
        Field(parent, "_children", new MBList<Hero> { localChild, ward });
        Field(successor, "_father", null);
        records.Add(new RegencyRecord(house.StringId, localChild.StringId, successor.StringId, parent.StringId, CampaignTime.Now, false));
        start(); reload(); tick();
        check(_confirmation != null && _confirmation.Text.Contains(localChild.StringId)
            && _confirmation.Text.Contains(successor.StringId) && _confirmation.Text.Contains(ward.StringId)
            && _confirmation.Text.Contains(caretaker.StringId), "The choice distinguishes both children and regents");
        int before = _after;
        _confirmation.AffirmativeAction();
        tick(); tick();
        check(!pending() && Hero.MainHero == caretaker && Clan.PlayerClan == branch && _after == before + 1
            && house.Leader == successor && branch.Leader == caretaker && successor.Gold == 300 && caretaker.Gold == 900,
            "Entering a cadet regency changes player control exactly once without transferring either estate");
        var stored = new CrownPlayerDepartureTests.Store();
        regencies.SyncData(stored);
        regencies = new RegencyBehavior();
        stored.IsLoading = true;
        regencies.SyncData(stored);
        reload();
        Invoke("ValidateRegencies", false);
        check(regencies.GetLegalClanHead(house) == localChild && regencies.GetLegalClanHead(branch) == ward
            && regencies.GetRegent(branch) == caretaker && regencies.IsGeneratedRegent(caretaker),
            "Both wards and the generated caretaker survive save/load and maintenance");
        _secondMinor = null;
        Invoke("OnHeroComesOfAge", localChild);
        Field(localChild, "_heroState", Hero.CharacterStates.Active);
        Invoke("ProcessAdultWardHandovers");
        check(house.Leader == localChild && Hero.MainHero == caretaker && !regencies.TryGetRegency(house, out _),
            "The original child's birthday changes NPC leadership only");
        _minor = null;
        Invoke("OnHeroComesOfAge", ward);
        var handover = AccessTools.Field(type, "_playerRegencyHandoverPending");
        check((bool)handover.GetValue(regencies) && Hero.MainHero == caretaker,
            "The cadet child's birthday queues a playable handover");
        // Simulate the safe map state and native player binding, not Bellum's handover logic.
        replace(AccessTools.Method(type, "CanCompletePlayerRegencyHandover"), nameof(Yes));
        replace(AccessTools.Method(typeof(ChangePlayerCharacterAction), "Apply"), nameof(BindWard));
        Field(ward, "_heroState", Hero.CharacterStates.Active);
        Field(ward, "_partyBelongedTo", caretaker.PartyBelongedTo);
        regencies.TryGetRegency(branch, out var current);
        Invoke("CompletePlayerRegencyHandover", current, ward, caretaker);
        check(Hero.MainHero == ward && Clan.PlayerClan == branch && branch.Leader == ward
            && !regencies.TryGetRegency(branch, out _) && !(bool)handover.GetValue(regencies),
            "The player continues as the adult cadet heir and the regency ends");
    }
}
