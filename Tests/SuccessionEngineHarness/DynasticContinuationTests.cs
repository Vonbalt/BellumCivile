using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BellumCivile;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Library;

internal static partial class ClanSwitchTests
{
    private static InquiryData _confirmation;
    private static MultiSelectionInquiryData _branches;
    private static float _day;
    private static bool _law;
    private static Hero _younger;
    private static HouseSuccessionLaw _rule;
    private static bool Now(ref CampaignTime __result) { __result = CampaignTime.Days(_day); return false; }
    private static bool Enforced(ref bool __result) { __result = _law; return false; }
    private static bool Law(ref SuccessionLawSet __result)
    {
        __result = new SuccessionLawSet(GenderSuccessionLaw.Equal, _rule);
        return false;
    }
    private static bool ConfirmBranch(InquiryData __0) { _confirmation = __0; return false; }
    private static bool SelectBranch(MultiSelectionInquiryData __0) { _branches = __0; return false; }

    private static void RunDynasticContinuation(Action<bool, string> check, CrownPlayerDepartureTests.Manager behaviors,
        Clan source, Clan branch, Action<MethodInfo, string> replace)
    {
        var ticks = AccessTools.Field(typeof(CampaignTime), "TimeTicksPerDay");
        object oldTicks = ticks.GetValue(null);
        try
        {
            ticks.SetValue(null, 1000000L);
            _day = 12;
            _cheat = false;
            _law = false;
            replace(AccessTools.PropertyGetter(typeof(CampaignTime), "Now"), nameof(Now));
            replace(AccessTools.Method(typeof(InformationManager), "ShowInquiry"), nameof(ConfirmBranch));
            replace(AccessTools.Method(typeof(MBInformationManager), "ShowMultiSelectionInquiry"), nameof(SelectBranch));
            replace(AccessTools.PropertyGetter(Guard.Assembly.GetType("BellumCivile.BellumCivileOptions"),
                "EnforcePlayerSuccessionLaw"), nameof(Enforced));
            replace(AccessTools.Method(Guard.Assembly.GetType("BellumCivile.SuccessionLawHelper"),
                "GetLawsForClan", new[] { typeof(Clan) }), nameof(Law));

            var partition = behaviors.GetBehavior<PartitionSuccessionBehavior>();
            var deceased = Blank<Hero>();
            deceased.StringId = "predecessor";
            Field(deceased, "_heroState", Hero.CharacterStates.Dead);
            Field(deceased, "_clan", source);
            Field(deceased, "_originClan", source);
            var troop = Blank<CharacterObject>();
            Field(troop, "_heroObject", deceased);
            Field(deceased, "_characterObject", troop);
            var successor = source.Leader;
            var heir = branch.Leader;
            var foreign = House("foreign", 1200);
            Field(source, "_heroesCache", new MBList<Hero> { deceased, successor });
            Field(source, "_companionsCache", new MBList<Hero>());
            Field(deceased, "_children", new MBList<Hero> { successor, heir, foreign.Leader });
            foreach (Hero child in deceased.Children)
            {
                Field(child, "_father", deceased);
                Field(child, "_originClan", child.Clan);
                Field(child, "_children", new MBList<Hero>());
            }
            void Record(Clan parent, Clan child) => AccessTools.Method(typeof(PartitionSuccessionBehavior),
                "RecordCadetDescent").Invoke(partition, new object[] { parent, child, child.Leader });
            object Call(string method, params object[] args) =>
                AccessTools.Method(typeof(CrownAccessionBehavior), method).Invoke(CrownAccessionBehavior.Instance, args);
            bool Pending() => (bool)AccessTools.Property(typeof(CrownAccessionBehavior), "HasDynasticChoice")
                .GetValue(CrownAccessionBehavior.Instance);
            void Start()
            {
                _confirmation = null;
                _branches = null;
                Call("OnPlayerChanged", deceased, successor, successor.PartyBelongedTo, true);
            }
            void Tick() => Call("ProcessDynasticChoice", 0f);
            void Reload()
            {
                var store = new CrownPlayerDepartureTests.Store();
                CrownAccessionBehavior.Instance.SyncData(store);
                behaviors.RemoveBehavior<CrownAccessionBehavior>();
                behaviors.AddBehavior(new CrownAccessionBehavior());
                store.IsLoading = true;
                CrownAccessionBehavior.Instance.SyncData(store);
            }

            Start();
            check(!Pending(), "A child born to another house is not playable solely because of blood");
            Field(heir, "_originClan", source);
            Start();
            check(!Pending(), "An unrecorded house cannot be selected even with a shared birth clan");
            var pending = (List<PendingPartitionSuccessionRecord>)AccessTools.Field(typeof(PartitionSuccessionBehavior),
                "_pendingPartitions").GetValue(partition);
            var estate = new PendingPartitionSuccessionRecord(deceased.StringId, source.StringId, "realm",
                "land", heir.StringId, CampaignTime.Now);
            pending.Add(estate);
            check(partition.HasActivePartition(source)
                && partition.IsDividingDynasticEstate(source, deceased)
                && !partition.IsDividingDynasticEstate(source, heir),
                "An ordinary division delays the branch list only for the matching death, even under regency");
            estate.CrownRoutingRequested = true;
            check(partition.HasActivePartition(source), "A Crown batch remains protected under a regency");
            estate.CrownRoutingRequested = false;
            Start(); Tick();
            check(Pending() && _confirmation == null && _branches == null,
                "Even a house with no existing cadets waits for the deceased's estate");
            Reload(); Tick();
            check(Pending() && _confirmation == null && CheatCommands.DynasticSuccession(new List<string>()).Contains("estate"),
                "The initial empty branch list survives a save during partition");
            Record(source, branch);
            pending.Clear();
            Tick();
            check(_confirmation == null, "A pending division is not polled every frame");
            Call("ResumePending"); Tick();
            check(_confirmation?.Text.Contains(heir.StringId) == true,
                "The first-ever branch founded in this partition is offered after delivery");
            Call("ClearDynasticChoice");
            pending.Add(estate);
            Start(); Tick();
            check(_confirmation == null, "A pre-existing branch does not trigger an early partial offer");
            pending.Clear();
            _law = true; _rule = HouseSuccessionLaw.Primogeniture; _younger = heir;
            Call("ResumePending"); Tick();
            check(!Pending() && _confirmation == null, "Post-partition ranking still respects the local heir's priority");
            _law = false; _younger = null;
            var estates = (List<CrossClanEstateRecord>)AccessTools.Field(typeof(PartitionSuccessionBehavior),
                "_crossClanEstates").GetValue(partition);
            var shared = new CrossClanEstateRecord { Source = source, Deceased = deceased };
            estates.Add(shared);
            Start(); Tick();
            check(Pending() && _confirmation == null, "An unfinished cross-house division also delays the first offer");
            shared.Completed = true;
            Call("ResumePending"); Tick();
            check(_confirmation?.Text.Contains(heir.StringId) == true, "Completed cross-house receipts do not hold up a choice");
            Call("ClearDynasticChoice");
            estates.Remove(shared);
            Field(heir, "_originClan", foreign);
            Start();
            check(!Pending(), "An outsider leading a cadet branch cannot cross the birth dynasty boundary");
            Field(heir, "_originClan", source);
            Field(heir, "_father", null);
            Start();
            check(!Pending(), "A branch affiliation does not replace personal kinship");
            Field(heir, "_father", deceased);
            Set(branch, "IsUnderMercenaryService", true);
            Start();
            check(!Pending(), "A mercenary contract blocks continuation in that branch");
            Set(branch, "IsUnderMercenaryService", false);
            var regencies = new RegencyBehavior();
            var instance = AccessTools.Property(typeof(RegencyBehavior), "Instance");
            var previous = instance.GetValue(null);
            try
            {
                instance.SetValue(null, regencies);
                var records = new List<RegencyRecord>();
                Field(regencies, "_regencies", records);
                records.Add(new RegencyRecord(source.StringId, "minor", successor.StringId, deceased.StringId, CampaignTime.Now, false));
                Start();
                check(!Pending(), "An unresolved ward cannot authorize a dynastic switch");
                records[0] = new RegencyRecord(branch.StringId, "minor", heir.StringId, "other", CampaignTime.Now, false);
                Start();
                check(!Pending(), "A caretaker cannot stand in for an unresolved branch heir");
            }
            finally { instance.SetValue(null, previous); }
            _ironman = true;
            Start();
            check(!Pending(), "No cross-house succession in Ironman");
            _ironman = false;
            Field(deceased, "_heroState", Hero.CharacterStates.Active);
            Start();
            check(!Pending(), "Living handovers and non-death switches never offer another branch");
            Field(deceased, "_heroState", Hero.CharacterStates.Dead);
            _law = true;
            _rule = HouseSuccessionLaw.Primogeniture;
            _younger = heir;
            Start();
            check(!Pending(), "Primogeniture does not offer a younger cadet ahead of an older local heir");
            _rule = HouseSuccessionLaw.Ultimogeniture;
            Start();
            check(Pending(), "Ultimogeniture gives the younger branch head priority");
            Call("ClearDynasticChoice");
            _rule = HouseSuccessionLaw.Primogeniture;
            _younger = successor;
            Field(deceased, "_heroState", Hero.CharacterStates.Active);
            Game.Current.PlayerTroop = troop;
            source.SetLeader(deceased);
            string preview = CheatCommands.DynasticSuccession(new List<string>());
            check(preview.Contains(successor.StringId) && preview.Contains(heir.StringId)
                && !preview.Contains(foreign.Leader.StringId) && !Pending() && Hero.MainHero == deceased,
                "Before death the read-only forecast identifies the local heir and the other branch: " + preview);
            Game.Current.PlayerTroop = successor.CharacterObject;
            source.SetLeader(successor);
            Field(deceased, "_heroState", Hero.CharacterStates.Dead);
            Start();
            check(Pending(), "The first lawful dynastic head is offered ahead of the household successor");
            RunInheritingClaimant(check, behaviors, source, branch, foreign, deceased);
            _cheat = true;
            check(CheatCommands.TestClanSwitch(new List<string>()).Contains("pending dynastic"),
                "A console switch cannot bypass the pending choice");
            _cheat = false;
            Reload();
            Tick();
            check(_confirmation != null && _confirmation.Text.Contains(heir.StringId)
                && _confirmation.Text.Contains(successor.StringId) && _branches == null,
                "A saved choice returns with the correct two leaders");
            Tick();
            check(!Pending() && Clan.PlayerClan == source, "Closing the letter stays with the local successor");
            _law = false;
            heir.PartyBelongedTo.IsDisbanding = true;
            Start(); Tick();
            check(Pending() && _confirmation.Text.Contains("Will you wait") && Hero.MainHero == successor,
                "A busy branch can be chosen without an unsafe handover");
            check(CheatCommands.DynasticSuccession(new List<string>()).Contains("active party"),
                "A pending preview explains why a head cannot take command");
            _confirmation.AffirmativeAction();
            _confirmation = null;
            Tick();
            _day += 30;
            Reload();
            Tick();
            check(Pending() && _confirmation == null && CheatCommands.DynasticSuccession(new List<string>()).Contains("Waiting for"),
                "An explicit wait survives save/load and a full month without repeated prompts");
            heir.PartyBelongedTo.IsDisbanding = false;
            Tick();
            check(_confirmation == null, "A blocked offer is not recomputed every frame");
            Call("ResumePending");
            Tick();
            check(_confirmation != null && !_confirmation.Text.Contains("Will you wait") && Pending() && Hero.MainHero == successor,
                "A newly available head requires fresh confirmation on the next hourly retry");
            Tick();
            check(!Pending() && Hero.MainHero == successor, "Declining the delayed transfer closes the opportunity");
            Field(heir.PartyBelongedTo, "_isCurrentlyAtSea", true);
            Start(); Tick();
            check(_confirmation.Text.Contains("shore"), "Sea travel explains the delay");
            _confirmation.AffirmativeAction();
            Tick();
            Call("ReviewDynasticChoice");
            _confirmation = null;
            Tick();
            check(_confirmation != null && Pending(), "The clan menu can reopen the choice during a wait");
            Tick();
            check(!Pending() && Hero.MainHero == successor, "The player can abandon an indefinite wait");
            Field(heir.PartyBelongedTo, "_isCurrentlyAtSea", false);
            Start(); Tick();
            _confirmation.AffirmativeAction();
            heir.PartyBelongedTo.IsDisbanding = true;
            Tick();
            check(Pending() && Hero.MainHero == successor, "A new blocker after confirmation defers the switch");
            heir.PartyBelongedTo.IsDisbanding = false;
            Call("ResumePending");
            Tick(); Tick();
            Start(); Tick();
            _confirmation.AffirmativeAction();
            Reload();
            _confirmation = null;
            Tick();
            check(Pending() && _confirmation != null && Clan.PlayerClan == source,
                "An answer is never replayed across save/load");
            _confirmation.AffirmativeAction();
            var replacement = Blank<Hero>();
            replacement.StringId = "replacement";
            Field(replacement, "_clan", branch);
            branch.SetLeader(replacement);
            Tick();
            check(!Pending() && Clan.PlayerClan == source, "Replacing a head cancels a confirmed but stale offer");
            branch.SetLeader(heir);

            var nested = House("nested", 1500);
            Field(nested.Leader, "_originClan", branch);
            Field(nested.Leader, "_father", heir);
            Record(branch, nested);
            heir.PartyBelongedTo.IsDisbanding = true;
            Start(); Tick();
            var busy = _branches.InquiryElements.Single(e => e.Identifier == branch);
            check(busy.Title.Contains("(Wait)") && _branches.InquiryElements.Count == 2,
                "A ready relative cannot crowd a temporarily unavailable head out of the choice");
            _branches.AffirmativeAction(new List<InquiryElement> { busy });
            Tick();
            _confirmation.AffirmativeAction();
            Tick();
            _confirmation = null;
            Reload();
            Tick();
            check(Pending() && _confirmation == null && Hero.MainHero == successor,
                "Only the selected head is retried, not the ready alternative");
            branch.SetLeader(replacement);
            Call("ResumePending");
            Tick(); Tick();
            check(Pending() && _confirmation.Text.Contains(nested.Leader.StringId),
                "If the selected leader is replaced, the other originally eligible branch remains available");
            Tick();
            branch.SetLeader(heir);
            heir.PartyBelongedTo.IsDisbanding = false;
            Start(); Tick();
            check(_branches?.InquiryElements.Count == 2 && _branches.InquiryElements.All(e => e.Identifier != foreign),
                "Free choice includes nested cadets but not a married-out child's house");
            _branches.AffirmativeAction(new List<InquiryElement> { _branches.InquiryElements.Single(e => e.Identifier == branch) });
            Tick();
            check(_confirmation != null && Clan.PlayerClan == source, "Picking a branch still requires confirmation");
            int events = _after;
            _confirmation.AffirmativeAction();
            Tick(); Tick();
            check(Hero.MainHero == heir && Clan.PlayerClan == branch && _after == events + 1 && !Pending(),
                "Death continuation works without cheats and commits just once");
            check(source.Leader == successor && successor.Gold == 300 && branch.Leader == heir && heir.Gold == 900
                && successor.PartyBelongedTo.Owner == successor && heir.PartyBelongedTo.Owner == heir,
                "Continuing in the cadet house cannot take the local heir's estate or party");
            RunLastHouse(check, replace, successor, heir, nested, Tick, Reload, Pending);
            RunDynasticRegency(check, replace, source, deceased, successor, heir, Start, Tick, Reload, Pending);
        }
        finally { _younger = null; ticks.SetValue(null, oldTicks); }
    }
}
