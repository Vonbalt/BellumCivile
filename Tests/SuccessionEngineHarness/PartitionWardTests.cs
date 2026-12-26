using System;
using System.Collections.Generic;
using System.Linq;
using BellumCivile;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

internal static partial class ClanSwitchTests
{
    private static Hero _availableRegent;
    private static bool ChoosePartitionRegent(ref Hero __result)
    {
        __result = _availableRegent;
        return false;
    }

    private static void RunWardPartition(Action<bool, string> check, Clan source, Hero deceased, Hero regent, Hero ward)
    {
        var hooks = new Harmony("bellum.test.ordinary_partition");
        var family = _family;
        var branch = House("minor_cadet", 0);
        var caretaker = branch.Leader;
        var child = _secondMinor = Blank<Hero>();
        child.StringId = "younger_child";
        Field(child, "_clan", source);
        Field(child, "_originClan", source);
        Field(child, "_heroState", Hero.CharacterStates.NotSpawned);
        Field(child, "_father", deceased);
        Field(child, "_children", new MBList<Hero>());
        _family = family.Concat(new[] { child, caretaker }).ToArray();
        var partition = new PartitionSuccessionBehavior();
        bool Eligible(Hero h, Hero primary) =>
            PartitionSuccessionBehavior.IsOrdinaryPartitionHeir(h, source, deceased, primary);
        try
        {
            check(PartitionSuccessionBehavior.ResolvePartitionHead(source, deceased) == ward
                && !Eligible(ward, ward) && !Eligible(regent, ward),
                "The main ward keeps the head share and neither ward nor acting regent can found a secondary house");
            check(Eligible(child, ward), "An unspawned younger sibling can inherit alongside a minor primary");
            Town Holding(string id)
            {
                var settlement = Blank<Settlement>();
                settlement.StringId = id;
                var holding = Blank<Town>();
                var owner = Blank<PartyBase>();
                Set(owner, "Settlement", settlement);
                Field(holding, "_owner", owner);
                Field(holding, "_ownerClan", source);
                return holding;
            }

            // Compare the same children with an adult head and no existing appointment.
            var appointments = (List<RegencyRecord>)AccessTools.Field(typeof(RegencyBehavior), "_regencies")
                .GetValue(RegencyBehavior.Instance);
            var appointment = appointments.Single(r => r.ClanId == source.StringId);
            appointments.Remove(appointment);
            try
            {
                var adult = PartitionSuccessionBehavior.ResolvePartitionHead(source, deceased);
                var younger = new[] { ward, child }.Where(h => Eligible(h, adult)).ToList();
                check(adult == regent && younger.Count == 2, "An adult head does not exclude either younger child");
                foreach (int reserve in new[] { 1, 2 })
                {
                    var division = new FeudalInheritancePlan { ParentClan = source, DeadLeader = deceased };
                    division.EstateFiefs.AddRange(new[] { Holding("seat"), Holding("second"), Holding("third") });
                    FeudalInheritancePlanner.BuildTitlePackages(division, null, reserve, "");
                    check(PartitionEstateManifest.TryCapture(division, adult, younger, out var parts, out _)
                        && parts[0].Fiefs.Count == reserve && parts.Count == 4 - reserve
                        && parts.Skip(1).Select(s => s.Heir).SequenceEqual(younger.Take(3 - reserve))
                        && parts.SelectMany(s => s.Fiefs).Distinct().Count() == 3,
                        $"Three holdings give the children distinct shares after reserving {reserve} for the main house");
                }
            }
            finally { appointments.Add(appointment); }

            var town = Holding("ward_castle");
            var home = town.Settlement;
            var estate = new FeudalInheritancePlan { ParentClan = source, DeadLeader = deceased };
            estate.EstateFiefs.AddRange(new[] { Holding("main_seat"), town });
            FeudalInheritancePlanner.BuildTitlePackages(estate, null, 1, "");
            var package = estate.SecondaryPackages.Single();
            check(PartitionEstateManifest.TryCapture(estate, ward, new[] { child }, out var shares, out _)
                && shares[0].Heir == ward && shares[0].Fiefs.Single() == "main_seat"
                && shares[1].Heir == child && shares[1].PrimaryFiefId == home.StringId,
                "The saved division names the children, not their caretakers");
            var share = shares[1];
            check(PartitionSuccessionBehavior.RestorePartitionPackage(share, estate.EstateFiefs, estate.EstateTitles).PrimaryFief == town
                && PartitionSuccessionBehavior.RestorePartitionPackage(share,
                    new List<Town> { Holding("main_seat"), Holding("later_conquest") }, estate.EstateTitles).PrimaryFief == null,
                "A resumed share can deliver its own castle but never a replacement or a lost holding");

            // Resume at the point the child has moved, before a regent could be installed.
            var realm = Blank<Kingdom>();
            Field(branch, "_kingdom", realm);
            branch.IsNoble = true;
            Field(branch, "_heroesCache", new MBList<Hero> { child });
            Field(branch, "_companionsCache", new MBList<Hero>());
            Field(child, "_clan", branch);
            Field(caretaker, "_children", new MBList<Hero>());
            branch.SetLeader(child);
            share.CadetPlan = new CrownAccessionRecord
            {
                PreviousHouse = source, Heir = child, Predecessor = deceased, Realm = realm,
                Cadet = branch, CadetInitialized = true, CadetAnnounced = true, CadetId = branch.StringId,
                Household = new List<string> { child.StringId }, EndowmentFiefs = new List<string> { home.StringId }
            };
            var pending = new PendingPartitionSuccessionRecord(deceased.StringId, source.StringId, "realm",
                "main_seat|" + home.StringId, child.StringId, CampaignTime.Now) { EstateShares = shares };
            var list = (List<PendingPartitionSuccessionRecord>)AccessTools.Field(typeof(PartitionSuccessionBehavior),
                "_pendingPartitions").GetValue(partition);
            list.Add(pending);
            check(partition.HasActivePartition(branch) && partition.IsDividingDynasticEstate(source, deceased),
                "Both houses wait for the ward's appointment before allowing a change of perspective");
            var store = new CrownPlayerDepartureTests.Store();
            partition.SyncData(store);
            partition = new PartitionSuccessionBehavior();
            store.IsLoading = true;
            partition.SyncData(store);
            pending = ((List<PendingPartitionSuccessionRecord>)AccessTools.Field(typeof(PartitionSuccessionBehavior),
                "_pendingPartitions").GetValue(partition)).Single();
            share = pending.EstateShares.Single(s => !s.Primary);
            var originalRealm = source.Kingdom;
            try
            {
                Field(source, "_kingdom", realm);
                hooks.Patch(AccessTools.Method(typeof(Settlement), "Find", new[] { typeof(string) }),
                    prefix: new HarmonyMethod(typeof(ClanSwitchTests), nameof(PartitionHome)));
                hooks.Patch(AccessTools.Method(typeof(Clan), "ConsiderAndUpdateHomeSettlement"),
                    prefix: new HarmonyMethod(typeof(ClanSwitchTests), nameof(Skip)));
                hooks.Patch(AccessTools.Method(typeof(RegencyBehavior), "CreateGeneratedRegent"),
                    prefix: new HarmonyMethod(typeof(ClanSwitchTests), nameof(ChoosePartitionRegent)));
                bool Prepare() => (bool)AccessTools.Method(typeof(PartitionSuccessionBehavior), "PreparePartitionWards")
                    .Invoke(partition, new object[] { pending, source, deceased, ward, new List<FeudalInheritancePackage> { package } });
                check(!Prepare() && share.Recipient == null && branch.Leader == child,
                    "An unavailable regent leaves the inheritance pending after a save, not in an unmanaged child house");
                _availableRegent = caretaker;
                check(Prepare() && share.Recipient == branch && branch.Leader == caretaker
                    && PartitionSuccessionBehavior.ResolvePartitionHead(branch, deceased) == child
                    && RegencyBehavior.Instance.IsGeneratedRegent(caretaker)
                    && partition.SharesDynasty(source, branch),
                    "A retry appoints a new regent in the original cadet while the child remains the legal head");
                hooks.Patch(AccessTools.PropertyGetter(typeof(BellumCivileOptions), "AllowNewRegencies"),
                    prefix: new HarmonyMethod(typeof(ClanSwitchTests), nameof(Skip)));
                check(Prepare() && RegencyBehavior.Instance.GetWard(branch) == child && !Eligible(ward, regent),
                    "Disabling new regencies excludes new minor founders without dismantling existing appointments");
                appointments.RemoveAll(r => r.ClanId == branch.StringId);
            }
            finally { Field(source, "_kingdom", originalRealm); }
        }
        finally
        {
            hooks.UnpatchAll(hooks.Id);
            _availableRegent = _secondMinor = null;
            _family = family;
            Houses.Remove(branch);
        }
    }

    private static bool PartitionHome(ref Settlement __result) { __result = Blank<Settlement>(); return false; }
}
