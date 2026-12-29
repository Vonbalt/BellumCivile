using System;
using System.Collections.Generic;
using System.Linq;
using BellumCivile;
using BellumCivile.Behaviors;
using BellumCivile.Patches;
using BellumCivile.ViewModelMixin;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.ViewModelCollection.ClanManagement;
using TaleWorlds.CampaignSystem.ViewModelCollection.ClanManagement.Categories;
using TaleWorlds.Library;
using TaleWorlds.Localization;

internal static partial class RetainerMarriageTests
{
    private static int _limit, _companionEvents, _notices;
    private static bool Limit(ref int __result) { __result = _limit; return false; }
    private static bool Joined() { _companionEvents++; return false; }
    private static bool CanOffer(ref bool __result) { __result = true; return false; }
    private static bool Notice(TextObject reason)
    {
        if (reason?.GetID() == "BC_Marriage_WaitingForCompanionSlot") _notices++;
        return false;
    }

    private static void CheckMarriageCapacity(Action<bool, string> check, Harmony harmony,
        Hero local, Hero foreign, Hero speaker)
    {
        var other = foreign.Clan;
        int used = _player.Companions.Count;
        _limit = used;
        var policy = new MarriageHouseholdPolicy();
        policy.UseCrownHeirs(new HashSet<Hero>());
        // No heirs in these two service households.
        harmony.Patch(AccessTools.Method(typeof(MarriageHouseholdPolicy), "MustRemain"),
            prefix: new HarmonyMethod(typeof(RetainerMarriageTests), nameof(No)));
        var direct = PlayerMarriageAgreement.Create(local, foreign, _player, true);
        check(!policy.CanOfferToPlayer(foreign, local, _player, out var reason)
            && reason.GetID() == "BC_Marriage_CompanionLimit"
            && !policy.CanOfferToPlayer(local, foreign, _player, out _)
            && policy.CanOfferToPlayer(local, foreign, other, out _),
            "Only proposals bringing a new retainer home require a free slot, in either pairing order");
        check(!PlayerMarriageAgreementBehavior.Ready(direct, out reason)
            && reason.GetID() == "BC_Marriage_CompanionLimit",
            "A full roster blocks a stale barter before settlement");
        var dialogue = new SpecificMarriageProposalBehavior();
        var type = dialogue.GetType();
        _conversationHero = speaker;
        AccessTools.Field(type, "_selectedPlayerHero").SetValue(dialogue, local);
        AccessTools.Field(type, "_selectedOtherHero").SetValue(dialogue, foreign);
        bool Available(bool maternal) => (bool)AccessTools.Method(type, "CanChooseHousehold")
            .Invoke(dialogue, new object[] { maternal, null });
        check(Available(false) && Available(true), "Both household choices remain selectable at the limit");
        AccessTools.Method(type, "SelectHousehold").Invoke(dialogue, new object[] { false });
        check((bool)AccessTools.Field(type, "_householdFull").GetValue(dialogue)
            && AccessTools.Field(type, "_agreement").GetValue(dialogue) == null && Available(true),
            "The spoken refusal leaves the opposite household available without opening barter");

        var behavior = new PlayerMarriageAgreementBehavior();
        Campaign.Current.CampaignBehaviorManager.AddBehavior(behavior);
        var accepted = PlayerMarriageAgreement.Create(local, foreign, _player, false);
        accepted.Accepted = accepted.DowrySettled = true;
        ((List<PlayerMarriageAgreement>)AccessTools.Field(typeof(PlayerMarriageAgreementBehavior), "_agreements")
            .GetValue(behavior)).Add(accepted);
        AccessTools.Field(typeof(MarriageOfferCampaignBehavior), "_acceptedMarriageOffersThatWaitingForAvailability")
            .SetValue(PlayerMarriageAgreementBehavior.Native, new Dictionary<Hero, Hero> { [local] = foreign });
        harmony.Patch(AccessTools.Method(typeof(DefaultMarriageModel), "ShouldNpcMarriageBetweenClansBeAllowed"),
            prefix: new HarmonyMethod(typeof(RetainerMarriageTests), nameof(CanOffer)));
        harmony.Patch(AccessTools.Method(typeof(PlayerMarriageAgreementBehavior), "Notify"),
            prefix: new HarmonyMethod(typeof(RetainerMarriageTests), nameof(Notice)));
        _notices = 0;
        behavior.BeforeHourlyTick();
        behavior.BeforeHourlyTick();
        check(behavior.Find(local, foreign) == accepted && PlayerMarriageAgreementBehavior.Waiting[local] == foreign
            && _notices == 1, "Queued marriages stay on the native waiting list with just one capacity notice");
        var model = Campaign.Current.Models.MarriageModel;
        check(accepted.Validate(out _) && !model.IsCoupleSuitableForMarriage(local, foreign),
            "A queued wedding stays valid but waits if the last slot was filled");
        _limit = used + 1;
        check(model.IsCoupleSuitableForMarriage(local, foreign) && direct.Validate(out _),
            "Capacity is checked again when the companion limit increases");
        _clanEvents = _companionEvents = 0;
        using (new NpcMarriageClanContext(local, foreign, _player))
            MarriageAction.Apply(foreign, local, false);
        check(local.Spouse == foreign && foreign.Clan == _player && foreign.IsLord && foreign.IsPlayerCompanion
            && _player.Companions.Count == used + 1 && _player.Heroes.Count(h => h == foreign) == 1
            && !_player.AliveLords.Contains(foreign) && !other.Heroes.Contains(foreign) && !other.AliveLords.Contains(foreign)
            && _changedFrom == other && _clanEvents == 1 && _companionEvents == 1,
            "An incoming lord retainer fills exactly one native slot and leaves the old household once");
    }

    private static void CheckRetainerRoster(Action<bool, string> check, Harmony harmony, Hero son,
        Hero elevated, Hero hired, Hero wife, Hero child)
    {
        check(harmony.CreateClassProcessor(typeof(ClanMemberHouseholdPatch)).Patch().Count == 1,
            "The household patch binds to the installed Clan members refresh");
        ClanLordItemVM Row(Hero hero)
        {
            var row = Blank<ClanLordItemVM>();
            AccessTools.Field(typeof(ClanLordItemVM), "_hero").SetValue(row, hero);
            return row;
        }
        var vm = Blank<ClanMembersVM>();
        var selected = Row(wife);
        var family = vm.Family = new MBBindingList<ClanLordItemVM> { Row(_main), Row(son), selected, Row(child) };
        var staff = vm.Companions = new MBBindingList<ClanLordItemVM> { Row(hired), Row(elevated) };
        vm.CompanionsText = "Companions (2/5)";
        vm.CurrentSelectedMember = selected;
        int slots = _player.Companions.Count;
        ClanMemberHouseholdPatch.Refresh(vm);
        check(vm.Family == family && vm.Companions == staff
            && family.Select(r => r.GetHero()).SequenceEqual(new[] { _main, son, elevated })
            && staff.Select(r => r.GetHero()).SequenceEqual(new[] { hired, wife, child }),
            "The Clan menu groups the hired retainer, lord spouse and child together and elevates the son's spouse");
        check(vm.CurrentSelectedMember == selected && vm.CompanionsText == $"Retainers ({slots}/{_limit}) +2" && vm.FamilyText.Contains("(3)")
            && _player.Companions.Count == slots && wife.IsLord && child.IsLord && hired.IsWanderer,
            "Selection, occupations and the native recruitment count survive the roster correction");
        var hint = ClanRetainerLimitMixin.LimitText(_player, vm).ToString();
        check(hint.StartsWith($"Companion slots used: {slots}/{_limit}\nOutside the companion limit: 2\n") && hint.Contains("Children born to your retainers"),
            "The retainer tooltip separates native companion slots from the two household members outside the limit");
        vm.SelectMember(child);
        check(vm.CurrentSelectedMember.GetHero() == child, "Native selection can still find a retainer's child");
        staff.RemoveAt(2);
        staff.RemoveAt(1);
        ClanMemberHouseholdPatch.Refresh(vm);
        check(vm.CompanionsText == $"Retainers ({slots}/{_limit})"
            && ClanRetainerLimitMixin.LimitText(_player, vm).ToString().Contains("Outside the companion limit: 0"),
            "The retainer heading omits +0 when all visible retainers occupy companion slots");
    }

    private static bool NoOrigin(ref Clan __result) { __result = null; return false; }

    private static bool SavedCarrier(string __0, ref Hero __result)
    {
        __result = Ages.Keys.FirstOrDefault(h => h.StringId == __0);
        return false;
    }

    private static void CheckRetainerClaims(Action<bool, string> check, Harmony harmony, FeudalTitleBehavior titles,
        Clan other, Hero previous, Hero wife, Hero child, FeudalTitleRecord title)
    {
        var type = typeof(FeudalTitleBehavior);
        harmony.Patch(AccessTools.Method(type, "ResolveClan"), prefix: new HarmonyMethod(typeof(RetainerMarriageTests), nameof(NoOrigin)));
        ((Dictionary<string, FeudalTitleRecord>)AccessTools.Field(type, "_titlesById").GetValue(titles))[title.TitleId] = title;
        var original = titles.RegisterClaim(other, title, FeudalClaimStrength.Strong, "dispossessed", previous, other,
            carrierHero: previous);
        var expire = AccessTools.Method(type, "ExpireClaimsCarriedBy");
        var heirs = AccessTools.Method(type, "GetEligibleClaimHeirs");
        int PassOn(Hero hero) => (int)expire.Invoke(titles,
            new object[] { hero, heirs.Invoke(null, new object[] { hero }), 0 });
        check(PassOn(previous) == 1 && !original.IsActive,
            "An executed parent's strong claim still descends to a retainer");
        var inherited = titles.GetPersonalClaims(wife).Single();
        check(inherited.Strength == FeudalClaimStrength.Weak && inherited.CarrierHeroId == wife.StringId
            && !titles.HasActiveClaim(_player, title) && !titles.GetActiveClaimsByClan(_player).Contains(inherited)
            && !titles.GetActiveClaimsByTitle(title).Contains(inherited) && !titles.GetActiveClaims().Contains(inherited)
            && titles.GetStrongestActiveClaim(_player, title) == null,
            "An employer cannot use a personal right in feuds, title actions or diplomacy");
        var own = titles.RegisterClaim(_player, title, FeudalClaimStrength.Weak, "fabricated_claim", _main);
        // Simulate the saved record before the game's hero lookup is available.
        AccessTools.Field(typeof(FeudalClaimRecord), "_carrier").SetValue(inherited, null);
        check((int)AccessTools.Method(type, "NormalizeActiveClaimDuplicates").Invoke(titles, null) == 0
            && inherited.IsActive && titles.GetActiveClaims(_player, title).Single() == own,
            "Load repair keeps an unresolved personal claim separate from a house claim");
        harmony.Patch(AccessTools.Method(typeof(Hero), "Find", new[] { typeof(string) }),
            prefix: new HarmonyMethod(typeof(RetainerMarriageTests), nameof(SavedCarrier)));
        AccessTools.Field(typeof(Campaign), "<CampaignObjectManager>k__BackingField")
            .SetValue(Campaign.Current, Blank<CampaignObjectManager>());
        check(titles.GetPersonalClaims(wife).Single() == inherited && inherited.Carrier == wife,
            "A saved personal right resolves from its carrier ID without a new save field");
        check(own != null && titles.GetActiveClaims(_player, title).Single() == own && inherited.IsActive
            && titles.TryRenounceExplicitClaim(_player, title, out _, out _) && inherited.IsActive
            && !titles.TryRenounceExplicitClaim(_player, title, out _, out _),
            "A house can obtain and renounce its own claim without consuming a retainer's right");
        check(PassOn(wife) == 0 && !inherited.IsActive && !titles.GetPersonalClaims(child).Any(),
            "A personal weak claim ends with its carrier, just like a family claim");
        var strong = titles.RegisterClaim(_player, title, FeudalClaimStrength.Strong, "inherited_blood_claim",
            previous, other, carrierHero: wife);
        check(PassOn(wife) == 1 && !strong.IsActive && titles.GetPersonalClaims(child).Single().Strength == FeudalClaimStrength.Weak
            && !titles.HasActiveClaim(_player, title), "A retainer's child keeps the inherited right without empowering the employer");
        child.Clan = other;
        AccessTools.Method(type, "OnBloodrightCarrierMoved").Invoke(titles, new object[] { child, _player });
        HouseholdMembership.Invalidate();
        check(!titles.HasActiveClaim(_player, title) && !titles.HasActiveClaim(other, title)
            && titles.GetPersonalClaims(child).Single().ClaimantClanId == other.StringId,
            "Changing employers preserves the right without granting it to either one");
        AccessTools.Field(typeof(Clan), "_leader").SetValue(other, child);
        check(titles.HasActiveClaim(other, title) && !titles.GetPersonalClaims(child).Any(),
            "The carrier's own house can press the claim once the carrier leads it");
    }
}
