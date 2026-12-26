using System;
using System.Collections.Generic;
using System.Linq;
using BellumCivile;
using BellumCivile.Behaviors;
using BellumCivile.Patches;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection.ClanManagement;
using TaleWorlds.CampaignSystem.ViewModelCollection.ClanManagement.Categories;
using TaleWorlds.Library;

internal static partial class RetainerMarriageTests
{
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
        check(vm.CurrentSelectedMember == selected && vm.CompanionsText.Contains("Companions (2/5)")
            && vm.CompanionsText.Contains("Retainers (3)") && vm.FamilyText.Contains("(3)")
            && _player.Companions.Count == slots && wife.IsLord && child.IsLord && hired.IsWanderer,
            "Selection, occupations and the native recruitment count survive the roster correction");
        vm.SelectMember(child);
        check(vm.CurrentSelectedMember.GetHero() == child, "Native selection can still find a retainer's child");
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
