using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BellumCivile;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;

internal static partial class DomesticEstateTests
{
    private static bool ChangeGrantClan(Hero __instance, Clan __0)
    {
        Set(__instance, "_clan", __0);
        return false;
    }

    private static void RunGrantHouseholdCases(Action<string, Action<Action<bool, string>>> test,
        Action<MethodBase, string> patch)
    {
        _fixtureCadetsEnabled = false;
        patch(AccessTools.PropertySetter(typeof(Hero), "Clan"), nameof(ChangeGrantClan));
        patch(AccessTools.Method(typeof(Hero), "UpdateHomeSettlement"), nameof(Skip));
        patch(AccessTools.Method(typeof(Clan), "ConsiderAndUpdateHomeSettlement"), nameof(Skip));
        patch(AccessTools.Method(typeof(CrownAccessionBehavior), "ResolveAbdicationHero"), nameof(FindHero));
        void Wed(Hero a, Hero b) { Set(a, "_spouse", b); Set(b, "_spouse", a); }

        test("land a brother with two married children", c =>
        {
            var w = _world; w.Player = w.Source; w.Main = w.Donor;
            var father = w.Person("father", w.Source, 95);
            w.Donor.Father = father;
            var brother = w.Person("brother", w.Source, 58, father);
            Set(father, "_heroState", Hero.CharacterStates.Dead);
            w.Person("main_heir", w.Source, 31, w.Donor);
            var wife = w.Person("brothers_wife", w.Source, 52, female: true);
            var son = w.Person("nephew", w.Source, 30, brother);
            var daughter = w.Person("niece", w.Source, 28, brother, true);
            var first = w.Person("nephews_wife", w.Source, 27, female: true);
            var second = w.Person("nieces_husband", w.Source, 29);
            var young = w.Person("grandchild", w.Source, 4, son); young.Mother = first;
            Wed(brother, wife); Wed(son, first); Wed(daughter, second);
            w.Land("home", 900); w.Land("spare", 200);
            var home = w.Title("home_county", FeudalTitleType.County, land: "home");
            w.Title("home_barony", FeudalTitleType.Barony, home.TitleId, "home");
            var spare = w.Title("spare_barony", FeudalTitleType.Barony, home.TitleId, "spare");
            FeudalGrantPlan Preview() => new FeudalGrantPlan(spare, brother, GrantAudience.Family, false, false);
            var expected = new[] { brother, wife, son, first, daughter, second, young };
            Set(second, "_heroState", Hero.CharacterStates.Prisoner);
            c(Preview().Block != null && expected.All(h => h.Clan == w.Source), "captive son-in-law blocks the whole grant");
            Set(second, "_heroState", Hero.CharacterStates.Active);
            var plan = Preview();
            c(plan.Block == null && plan.Household.Count == expected.Length && expected.All(plan.Household.Contains),
                "both married branches and their child are included exactly once");
            c(plan.Household.SequenceEqual(Preview().Household), "confirming the grant reproduces the same ordered household");
            var record = new CrownAccessionRecord
            {
                PreviousHouse = w.Source, Heir = brother, Realm = w.Realm, Cadet = w.Domestic, CadetId = w.Domestic.StringId,
                CadetInitialized = true, CadetAnnounced = true, EndowmentFiefs = new List<string> { "spare" },
                Household = plan.Household.Select(h => h.StringId).ToList()
            };
            w.Heads[w.Domestic] = brother;
            c(w.Partition.PrepareAbdicationCadet(record), "the campaign household transfer completes");
            c(expected.All(h => h.Clan == w.Domestic && HouseholdMembership.IsFamily(h) && !HouseholdMembership.IsRetainer(h)),
                "all seven are nobles in the new family, not dismissible retainers");
        });

        test("protected lines and separate marriages", c =>
        {
            var w = _world; w.Player = w.Source; w.Main = w.Donor;
            var founder = w.Person("founder", w.Source, 56, w.Donor);
            var heir = w.Person("other_heir", w.Source, 32, founder);
            Wed(heir, w.Person("other_spouse", w.Source, 32, female: true));
            w.Person("other_heir_child", w.Source, 6, heir);
            var local = w.Person("local", w.Source, 27, founder);
            Wed(local, w.Person("foreign_spouse", w.Abroad, 25, female: true));
            var foreign = w.Person("outside", w.Abroad, 28, founder);
            Wed(foreign, w.Person("outside_spouse", w.Source, 23, female: true));
            var reverse = w.Person("one_sided", w.Source, 48, female: true);
            Set(reverse, "_spouse", founder);
            w.Person("stepchild", w.Source, 20, reverse);
            var crown = w.Person("crown", w.Source, 25, founder);
            Wed(crown, w.Person("crown_spouse", w.Source, 23, female: true));
            w.Advance(crown).Completed = false;
            List<Hero> Movers() => PartitionSuccessionBehavior.CadetHousehold(w.Source, founder, new[] { heir });
            c(Movers().Count == 3 && Movers().Contains(local) && Movers().Contains(reverse),
                "reserved heirs, pending Crown, other houses and a spouse's unrelated children stay put");
            w.Advance(founder).Completed = false;
            c(Movers().SequenceEqual(new[] { founder, reverse }), "pending Crown founder takes a spouse but not existing children");
        });

        test("mixed estate waits for a descendant's spouse", c =>
        {
            var estate = MixedFixture(); var pending = CaptureMixed(estate); var w = _world;
            var son = w.Person("son", w.Source, 21, estate.Shares[1].Heir);
            var wife = w.Person("daughter_in_law", w.Source, 22, female: true); Wed(son, wife);
            var args = new object[] { pending, null };
            Set(wife, "_heroState", Hero.CharacterStates.Prisoner);
            c(!(bool)Call(typeof(PartitionSuccessionBehavior), "MixedHouseholdsReady", null, args),
                "no Crown transfer while the daughter-in-law is captive");
            Set(wife, "_heroState", Hero.CharacterStates.Active);
            c((bool)Call(typeof(PartitionSuccessionBehavior), "MixedHouseholdsReady", null, args), "release permits retry");
        });

        test("estate household changes while waiting", c =>
        {
            var w = _world;
            var founder = w.Person("founder", w.Source, 48, w.Donor);
            var child = w.Person("child", w.Source, 26, founder);
            var wife = w.Person("wife", w.Source, 25, female: true);
            var plan = new CrownAccessionRecord
            {
                PreviousHouse = w.Source, Heir = founder, Household = { founder.StringId, child.StringId }
            };
            var shares = new List<CrossClanEstateShare> { new CrossClanEstateShare { Heir = founder } };
            bool Refresh() => (bool)Call(typeof(PartitionSuccessionBehavior), "RefreshEstateHousehold", null, plan, shares);
            Set(child, "_heroState", Hero.CharacterStates.Prisoner);
            c(!Refresh(), "the household cannot be moved in part");
            Wed(child, wife);
            Set(child, "_heroState", Hero.CharacterStates.Active);
            var baby = w.Person("baby", w.Source, 1, child); baby.Mother = wife;
            c(Refresh() && plan.Household.SequenceEqual(new[] { "founder", "child", "wife", "baby" }),
                "an unstarted inheritance includes a new spouse and grandchild");
            shares.Add(new CrossClanEstateShare { Heir = child });
            c(Refresh() && plan.Household.SequenceEqual(new[] { "founder" }), "a newly reserved heir keeps the whole subfamily");
            shares.RemoveAt(1);
            Set(child, "_clan", w.Abroad);
            c(Refresh() && plan.Household.SequenceEqual(new[] { "founder" }), "a child who moved away is not reclaimed");
            Set(child, "_clan", w.Source);
            plan.Cadet = w.Domestic;
            c(Refresh() && plan.Household.SequenceEqual(new[] { "founder" }), "an interrupted transfer keeps its original roster");
        });

        var originalMarriages = MarriageAllianceBehavior.Instance;
        try
        {
            test("old grant repair", c =>
            {
                var w = _world; w.Player = w.Source; w.Main = w.Donor; w.PartitionEnabled = false;
                w.Person("primary", w.Source, 50, w.Donor);
                var founder = w.Person("founder", w.Domestic, 48, w.Donor);
                var receipt = new CrownAccessionRecord
                {
                    PreviousHouse = w.Source, Predecessor = w.Donor, Heir = founder, Cadet = w.Domestic,
                    CadetId = w.Domestic.StringId, CreatesCadet = true, CadetAnnounced = true, HasLivingEndowment = true,
                    EndowmentSettled = true, GrantAudienceId = (int)GrantAudience.Family, GrantedRank = 1,
                    Household = new List<string> { founder.StringId }, DeliveredFiefs = new List<string> { "old_fief" }
                };
                var marriages = new MarriageAllianceBehavior();
                var history = new List<string>();
                Set(marriages, "_marriageAlliancePairs", history);
                var terms = new Dictionary<string, string>();
                Set(marriages, "_lineageParents", terms);
                Hero Pair(string id, Clan original, bool moved = true)
                {
                    var child = w.Person(id, w.Domestic, 26, founder);
                    var wife = w.Person(id + "_wife", w.Source, 24, female: true); Wed(child, wife);
                    if (moved) receipt.Household.Add(id);
                    if (original != null) history.Add((string)Call(typeof(MarriageAllianceBehavior), "GetRecordKey",
                        null, original, w.Abroad, child, wife));
                    return wife;
                }
                var stranded = Pair("moved", w.Source);
                var grandchild = w.Person("grandchild", w.Source, 4, stranded.Spouse); grandchild.Mother = stranded;
                var later = Pair("later", w.Domestic);
                var separate = Pair("separate", w.Source); terms.Add("separate|separate_wife", "separate");
                var unknown = Pair("unrecorded", null);
                var absent = Pair("absent", w.Source, false);
                var elsewhere = Pair("elsewhere", w.Source); Set(elsewhere, "_clan", w.Abroad);
                var dismissed = Pair("dismissed", w.Source); Set(dismissed, "_clan", null);
                c(HouseholdMembership.IsRetainer(stranded), "original bug leaves a married noble classified as a retainer");
                var oldSave = new EstateStore { IsLoading = true };
                oldSave.Values["BC_FamilyGrants"] = new List<CrownAccessionRecord> { receipt };
                w.Partition.SyncData(oldSave);
                void Tick() => Call(typeof(PartitionSuccessionBehavior), "OnDailyTick", w.Partition);
                Set(stranded, "_heroState", Hero.CharacterStates.Prisoner);
                Tick();
                c(stranded.Clan == w.Source && grandchild.Clan == w.Source, "waits for freedom without splitting dependants");
                Set(stranded, "_heroState", Hero.CharacterStates.Active);
                Tick();
                c(stranded.Clan == w.Domestic && grandchild.Clan == w.Domestic && HouseholdMembership.IsFamily(stranded)
                    && !HouseholdMembership.IsRetainer(stranded), "restores the documented household even with partition off");
                c(new[] { later, separate, unknown, absent }.All(h => h.Clan == w.Source)
                    && elsewhere.Clan == w.Abroad && dismissed.Clan == null,
                    "skips later and separate marriages, incomplete evidence and spouses no longer in service");
                var saved = new EstateStore(); w.Partition.SyncData(saved);
                c((bool)saved.Values["BC_GrantHouseholdsReviewed"] && receipt.DeliveredFiefs.SequenceEqual(new[] { "old_fief" }),
                    "repair is recorded once without reissuing the grant");
                Set(stranded, "_clan", w.Source);
                saved.IsLoading = true; w.Partition.SyncData(saved); Tick();
                c(stranded.Clan == w.Source, "loading again never overrides a later independent move");
            });
        }
        finally
        {
            AccessTools.PropertySetter(typeof(MarriageAllianceBehavior), "Instance").Invoke(null, new object[] { originalMarriages });
            HouseholdMembership.Invalidate();
        }
    }
}
