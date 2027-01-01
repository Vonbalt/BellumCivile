using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BellumCivile;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Settlements;

internal static partial class DomesticEstateTests
{
    private static Hero MaritalFixture(bool maternalEstate = false, int age = 21)
    {
        var w = _world;
        var head = w.Person("family_head", w.Domestic, 70);
        var parent = w.Person("parent", w.Domestic, 43, head, female: !maternalEstate);
        AccessTools.Property(typeof(Hero), "IsFemale").SetValue(w.Donor, maternalEstate);
        Set(w.Donor, "_spouse", parent);
        Set(parent, "_spouse", w.Donor);
        var heir = w.Person("heir", w.Domestic, age, w.Donor);
        if (maternalEstate) heir.Father = parent; else heir.Mother = parent;
        Set(heir, "_originClan", w.Domestic);
        w.Land("outlying");
        w.Land("argoron");
        w.Title("duchy", FeudalTitleType.Duchy, land: "argoron");
        w.Title("barony", FeudalTitleType.Barony, "duchy", "argoron");
        w.Title("other", FeudalTitleType.Barony, "duchy", "outlying");
        return heir;
    }

    private static bool BranchPossession(Clan __0, Clan __1, Settlement __2, ref bool __result)
    {
        if (__0 != _world.Source || __1 == _world.Domestic) throw new InvalidOperationException("Wrong grant route");
        Set(_world.Towns[__2.StringId], "_ownerClan", __1);
        __result = true;
        return false;
    }

    private static void RunMaritalBranchCases(Action<string, Action<Action<bool, string>>> test,
        Action<MethodBase, string> patch, Action<Type, string, string> getter, Harmony harmony)
    {
        test("spouse court", c =>
        {
            foreach (string name in new[] { "ResidenceArrivalPatch", "SpouseCourtPreferencePatch" })
                c(harmony.CreateClassProcessor(Mod.GetType("BellumCivile.Behaviors." + name, true)).Patch().Count == 1,
                    name + " binds the installed game");
            var w = _world;
            MaritalFixture();
            var wife = w.Donor.Spouse;
            c(MarriageAllianceBehavior.CanLiveApartFromHouse(wife), "married junior member can travel");
            c(!MarriageAllianceBehavior.CanLiveApartFromHouse(w.Donor), "head cannot be dispatched");
            c(MarriageAllianceBehavior.SharesPeacefulRealm(w.Domestic, w.Source), "shared permanent realm");
            w.Allegiance[w.Domestic] = w.Foreign;
            c(!MarriageAllianceBehavior.SharesPeacefulRealm(w.Domestic, w.Source), "foreign seat excluded");
            w.Allegiance[w.Domestic] = w.Realm;
            w.Mercenaries.Add(w.Domestic);
            c(!MarriageAllianceBehavior.SharesPeacefulRealm(w.Domestic, w.Source), "contract is not vassalage");
            w.Mercenaries.Clear();
            getter(typeof(Settlement), "IsFortification", nameof(Lord));
            c(MarriageAllianceBehavior.MaritalSeat(w.Source) == w.Towns["argoron"].Settlement, "prefers the title seat");
            Set(w.Towns["argoron"], "_ownerClan", w.Abroad);
            c(MarriageAllianceBehavior.MaritalSeat(w.Source) == w.Towns["outlying"].Settlement, "does not send to a lost capital");
            Set(w.Towns["outlying"], "_ownerClan", w.Abroad);
            c(MarriageAllianceBehavior.MaritalSeat(w.Source) == null, "landless spouse has no seat");
        });

        test("residence journey", c =>
        {
            var w = _world;
            MaritalFixture();
            var member = w.Donor.Spouse;
            var seat = w.Towns["argoron"].Settlement;
            var other = w.Towns["outlying"].Settlement;
            Campaign.Current.CampaignBehaviorManager.AddBehavior(new TeleportationCampaignBehavior());
            patch(AccessTools.Method(typeof(MakeHeroFugitiveAction), "Apply"), nameof(Skip));
            var service = new MarriageAllianceBehavior();
            var trips = new Dictionary<string, string> { [member.StringId] = seat.StringId };
            Set(service, "_residenceTrips", trips);
            Set(member, "_heroState", Hero.CharacterStates.Traveling);
            var store = new EstateStore();
            service.SyncData(store);
            store.IsLoading = true;
            var loaded = new MarriageAllianceBehavior();
            loaded.SyncData(store);
            c(loaded.AllowResidenceArrival(member, other) && trips.Count == 1, "unrelated destination left to vanilla");
            c(loaded.AllowResidenceArrival(member, seat) && trips.Count == 0, "safe arrival consumes only this journey after load");
            trips.Add(member.StringId, seat.StringId);
            w.Allegiance[w.Source] = w.Foreign;
            c(!loaded.AllowResidenceArrival(member, seat) && trips.Count == 0, "a break between realms cancels the pending visit");
            c(loaded.AllowResidenceArrival(member, seat), "no standing restriction on subsequent vanilla travel");
            w.Allegiance[w.Source] = w.Realm;
            trips.Add(member.StringId, seat.StringId);
            Set(w.Donor, "_heroState", Hero.CharacterStates.Dead);
            c(!loaded.AllowResidenceArrival(member, seat) && trips.Count == 0, "widowhood while travelling ends the visit");
            c(member.Clan == w.Domestic && member.Spouse.Clan == w.Source, "residence never changes the household");
        });

        foreach (bool maternalEstate in new[] { false, true })
        foreach (int age in new[] { 9, 21 })
            test("marital heir " + age + (maternalEstate ? " paternal line" : " maternal line"), c =>
            {
                var w = _world;
                var heir = MaritalFixture(maternalEstate, age);
                var estate = w.Project();
                var share = estate.Shares.Single();
                c(share.Heir == heir && share.Primary && share.BranchFamily == w.Domestic, "direct heir founds birth-house branch");
                c(share.BranchSeatId == "argoron" && share.CadetPlan == null && share.Recipient == null, "preview uses principal seat without funding a house");
                c(w.Houses.Count == 4 && heir.Clan == w.Domestic, "projection is read only");
                w.PartitionEnabled = false;
                c(w.Project().Shares.All(s => s.BranchFamily == null), "partition disabled preserves existing delivery");
                w.PartitionEnabled = true;
                w.Rulers[w.Realm] = w.Source;
                c(w.Project().Shares.All(s => s.BranchFamily == null), "Crown estate excluded");
                w.Rulers[w.Realm] = w.Crown;
                Set(heir, "_originClan", w.Abroad);
                c(w.Project().Shares.All(s => s.BranchFamily == null), "marrying into another house never changes descent");
                Set(heir, "_originClan", w.Domestic);
                w.Heads[w.Domestic] = w.Donor.Spouse;
                c(w.Project().Shares.All(s => s.BranchFamily == null), "primary heir of own house protected");
                PartitionSuccessionBehavior.ReviewMaritalBranch(estate, share, w.Titles);
                c(share.BranchFamily == null, "newly protected heir keeps inherited share without founding");
                w.Heads[w.Domestic] = heir;
                c(w.Project().Shares.All(s => s.BranchFamily == null), "current head never splits");
            });

        test("other beneficiaries", c =>
        {
            var w = _world;
            var heir = MaritalFixture();
            var child = w.Person("grandchild", w.Domestic, 1, heir);
            var estate = w.Project();
            c(estate.Shares.Any(s => s.Heir == child && !s.Primary && s.BranchFamily == null),
                "a secondary share cannot found an external branch");
            c(!PartitionSuccessionBehavior.CadetHousehold(w.Domestic, heir, estate.Shares.Select(s => s.Heir)).Contains(child),
                "another beneficiary is not taken into the founder's household");
        });

        test("marital branch loses seat", c =>
        {
            var w = _world;
            MaritalFixture();
            var estate = w.Project();
            var share = estate.Shares.Single();
            Set(w.Towns["argoron"], "_ownerClan", w.Abroad);
            PartitionSuccessionBehavior.ReviewMaritalBranch(estate, share, w.Titles);
            c(share.BranchSeatId == "outlying", "uses only a surviving holding of the actual estate");
            Set(w.Towns["outlying"], "_ownerClan", w.Abroad);
            PartitionSuccessionBehavior.ReviewMaritalBranch(estate, share, w.Titles);
            c(share.BranchFamily == null && share.BranchSeatId == null && share.Titles.Count == 3,
                "no empty branch or erased legal rights after all land is lost");
        });

        test("marital branch recovery", c =>
        {
            var w = _world;
            var heir = MaritalFixture();
            var spouse = w.Person("heir_spouse", w.Domestic, 22, female: true);
            Set(heir, "_spouse", spouse); Set(spouse, "_spouse", heir);
            var estate = w.Project();
            var share = estate.Shares.Single();
            w.Captured.Add(estate);
            Set(w.Donor, "_heroState", Hero.CharacterStates.Dead);
            _fixtureCadetsEnabled = true; _fixtureCadetsCreated = 0;
            patch(AccessTools.Method(typeof(FeudalTitleBehavior), "TransferInheritedPossession"), nameof(BranchPossession));
            patch(AccessTools.Method(typeof(PartitionSuccessionBehavior), "ApplyCadetParentRelationBonus"), nameof(Skip));
            void Settle() => Call(typeof(PartitionSuccessionBehavior), "SettleCrossClanShare", w.Partition, estate, share, w.Titles, null);
            try
            {
                Set(heir, "_heroState", Hero.CharacterStates.Prisoner);
                Settle();
                var draft = share.CadetPlan;
                c(draft != null && draft.Cadet == null && share.Recipient == null, "awaits release without prematurely granting land");
                c(draft.EndowmentHouse == w.Domestic && draft.EndowmentFiefs.First() == "argoron", "family and territory come from different houses");
                var child = w.Person("grandchild", w.Domestic, 1, heir);
                Set(heir, "_heroState", Hero.CharacterStates.Active);
                Settle();
                c(draft.Household.Contains(spouse.StringId) && draft.Household.Contains(child.StringId)
                    && !draft.Household.Contains(w.Donor.Spouse.StringId), "only founder's family accompanies founder");
                c(share.Completed && share.Recipient == draft.Cadet && _fixtureCadetsCreated == 1,
                    "resumes original plan into exactly one branch");
                c(w.Towns.Values.All(t => t.OwnerClan == draft.Cadet)
                    && w.Records.All(t => t.DeJureHolderClanId == draft.Cadet.StringId), "land and titles reach the branch");
                Settle();
                c(_fixtureCadetsCreated == 1 && share.DeliveredFiefs.Count == 2 && share.DeliveredTitles.Count == 3,
                    "repeat settlement does not duplicate the grant");
            }
            finally { _fixtureCadetsEnabled = false; }
        });
    }
}
