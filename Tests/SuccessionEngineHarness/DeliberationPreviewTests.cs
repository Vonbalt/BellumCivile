using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Xml;
using BellumCivile;
using BellumCivile.Behaviors;
using BellumCivile.ViewModelMixin;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement.Decisions;
using TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement.Decisions.ItemTypes;
using TaleWorlds.Library;
using TaleWorlds.Localization;

internal static class DeliberationPreviewTests
{
    private static T Blank<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));
    private static readonly Kingdom Realm = Blank<Kingdom>();
    private static readonly Clan Crown = Blank<Clan>(), A = Blank<Clan>(), B = Blank<Clan>(), C = Blank<Clan>();
    private static readonly Hero King = Blank<Hero>(), Lord = Blank<Hero>();
    private static readonly PerkObject Flexible = Blank<PerkObject>();
    private static readonly MBList<KingdomDecision> Open = new MBList<KingdomDecision>();
    private static readonly List<string> Memories = new List<string>();
    private static bool _discount, _temporary, _playerChooses = true;
    private static float _balance, _votersPaid;
    private static readonly Dictionary<Clan, float> Balances = new Dictionary<Clan, float>();
    private static DecisionOutcome _award;
    private static bool GetKing(ref Hero __result) { __result = King; return false; }
    private static bool GetCrown(ref Clan __result) { __result = Crown; return false; }
    private static bool Head(Clan __instance, ref Hero __result) { __result = __instance == Crown ? King : Lord; return false; }
    private static bool GetRealm(ref Kingdom __result) { __result = Realm; return false; }
    private static bool MapFaction(ref IFaction __result) { __result = Realm; return false; }
    private static bool Name(Clan __instance, ref TextObject __result)
    { __result = new TextObject(__instance == A ? "Aldric" : __instance == B ? "Beric" : "Cedric"); return false; }
    private static bool Label(ref TextObject __result) { __result = new TextObject("Jaculan"); return false; }
    private static bool Temporary(ref bool __result) { __result = _temporary; return false; }
    private static bool Chooser(ref bool __result) { __result = _playerChooses; return false; }
    private static bool Balance(Clan __instance, ref float __result)
    { if (!Balances.TryGetValue(__instance, out __result)) __result = _balance; return false; }
    private static bool Pay(float __1) { _balance += __1; return false; }
    private static bool Expense(float __1) { _votersPaid += __1; return false; }
    private static bool Memory(int __2, string __4) { Memories.Add(__4 + ":" + __2); return false; }
    private static bool Perk(ref PerkObject __result) { __result = Flexible; return false; }
    private static bool OtherPerk(ref PerkObject __result) { __result = null; return false; }
    private static bool HasPerk(PerkObject __0, ref bool __result)
    { __result = __0 == Flexible && _discount; return false; }
    private static bool Discount(ref float __result) { __result = -.2f; return false; }
    private static bool Yes(ref bool __result) { __result = true; return false; }
    private static bool No(ref bool __result) { __result = false; return false; }
    private static bool Skip() => false;

    // Replace only the world transition. Keep the game's actual selection and the patched payment path.
    private static bool Resolve(KingdomElection __instance, KingdomDecision ____decision, DecisionOutcome ____chosenOutcome)
    {
        _award = ____chosenOutcome;
        CrownFiefDecree.For(____decision, _award).RecordOpposition(King);
        AccessTools.Method(typeof(KingdomElection), "HandleInfluenceCosts").Invoke(__instance, null);
        return false;
    }

    internal static void Run(Action<bool, string> check, string game)
    {
        var xml = new XmlDocument();
        xml.Load(Path.Combine(game, "Modules", "Native", "GUI", "Prefabs", "Information", "HintTooltip.xml"));
        check(xml.SelectSingleNode("//RichTextWidget[@Brush='Tooltip.Description.Text']") != null, "Native dialogue hints use the styled rich-text brush");
        var brush = new TaleWorlds.GauntletUI.Brush();
        var original = brush.DefaultStyle.FontColor;
        DeliberationHintStyles.Register(brush);
        DeliberationHintStyles.Register(brush);
        check(brush.Styles.Count == 4 && brush.DefaultStyle.FontColor == original
            && brush.GetStyleOrDefault(DeliberationHintStyles.Pledged).FontColor == Color.ConvertStringToColor("#82E06AFF")
            && brush.GetStyleOrDefault(DeliberationHintStyles.Inclined).FontColor == Color.ConvertStringToColor("#FF8C00FF")
            && brush.GetStyleOrDefault(DeliberationHintStyles.Short).FontColor == Colors.Red,
            "Vote colours register once and leave the native hint style alone");
        xml.Load(Path.Combine(game, "Modules", "SandBox", "GUI", "Prefabs", "KingdomManagement", "Decision", "KingdomDecision.xml"));
        var attr = typeof(CrownFiefDecreeExtension).GetCustomAttributesData().Single(a => a.AttributeType.Name == "PrefabExtensionAttribute");
        check(xml.SelectNodes((string)attr.ConstructorArguments[1].Value).Count == 1, "One native ballot insertion point");
        check(new CrownFiefDecreeExtension().GetPrefabExtension().SelectSingleNode("//*[@Command.Click='ExecuteCrownDecree']") != null,
            "Decree binds to the confirmation command");

        var harmony = new Harmony("bellum.tests.deliberation_preview");
        void Patch(MethodBase target, string method) =>
            harmony.Patch(target, prefix: new HarmonyMethod(typeof(DeliberationPreviewTests), method));
        void Getter<T>(string property, string method) => Patch(AccessTools.PropertyGetter(typeof(T), property), method);
        void Set(object obj, string field, object value) => AccessTools.Field(obj.GetType(), field).SetValue(obj, value);
        try
        {
            Getter<Clan>("PlayerClan", nameof(GetCrown));
            Getter<Clan>("Kingdom", nameof(GetRealm));
            Getter<Clan>("Leader", nameof(Head));
            Getter<Clan>("Name", nameof(Name));
            Getter<Clan>("Influence", nameof(Balance));
            Getter<Kingdom>("RulingClan", nameof(GetCrown));
            Set(Realm, "_clans", new MBList<Clan> { Crown, A, B, C });
            Set(Realm, "_unresolvedDecisions", Open);
            Getter<Kingdom>("IsEliminated", nameof(No));
            Getter<Hero>("MainHero", nameof(GetKing));
            Getter<Hero>("Clan", nameof(GetCrown));
            Getter<Hero>("Name", nameof(Label));
            Getter<Hero>("IsAlive", nameof(Yes));
            Getter<Hero>("IsDead", nameof(No));
            Getter<Settlement>("Name", nameof(Label));
            Getter<Settlement>("OwnerClan", nameof(GetCrown));
            Getter<Settlement>("MapFaction", nameof(MapFaction));
            Getter<KingdomElection>("IsPlayerChooser", nameof(Chooser));
            Getter<PerkObject>("PrimaryBonus", nameof(Discount));
            Patch(AccessTools.PropertyGetter(typeof(DefaultPerks.Charm), "FlexibleEthics"), nameof(Perk));
            Patch(AccessTools.PropertyGetter(typeof(DefaultPerks.Charm), "GoodNatured"), nameof(OtherPerk));
            Patch(AccessTools.Method(typeof(Hero), "GetPerkValue", new[] { typeof(PerkObject) }), nameof(HasPerk));
            Patch(AccessTools.Method(typeof(BellumKingdomVisibilityHelper), "IsTemporaryBellumKingdom"), nameof(Temporary));
            Patch(AccessTools.Method(typeof(NpcInfluenceBudgetService), "IsAtForeignWar"), nameof(No));
            Patch(AccessTools.Method(typeof(NpcInfluenceBudgetService), "IsLeadingArmy"), nameof(No));
            Patch(AccessTools.Method(typeof(DecisionItemBaseVM), "RefreshCanEndDecision"), nameof(Skip));
            Patch(AccessTools.Method(typeof(KingdomElection), "ApplyChosenOutcome"), nameof(Resolve));
            Patch(AccessTools.Method(typeof(ChangeClanInfluenceAction), "Apply"), nameof(Pay));
            Patch(AccessTools.Method(typeof(NpcInfluenceBudgetService), "SpendUpToReserve"), nameof(Expense));
            Patch(AccessTools.Method(typeof(RelationMemoryService), "ApplyChange"), nameof(Memory));
            harmony.CreateClassProcessor(typeof(BellumCivile.Patches.NpcKingdomDecisionPaymentBudgetPatch)).Patch();

            Balances[A] = 120; Balances[B] = 20; Balances[C] = 120;
            var survey = new NominationSurvey(new[] { A, B, C }, A, new[] { A, B, C },
                h => h == A ? C : B, h => h == B ? "pledge" : null);
            check(survey.Count(A) == 0 && survey.Count(B) == 2 && survey.Count(C) == 1, "Nomination counts");
            check(survey.Hint(A, out var filed) && filed.ToString().Contains("assured"), "Reserved candidate kept without votes");
            check(survey.Hint(B, out var names) && names.ToString().Contains("BellumVotePledged\">Pledged</span> (1): Beric")
                && names.ToString().Contains("BellumVoteInclined\">Inclined</span> (1): Cedric")
                && !names.ToString().Contains("Lacking influence"), "Pledges separate from leanings");
            var tie = new NominationSurvey(new[] { A, B, C }, null, Realm.Clans, h => h, _ => null);
            check(tie.Hint(Crown, out var tied) && tied.ToString().Contains("Tied"), "Cutoff tie shown outside the ballot");
            check(MotionSurvey.Stance(10) == 0 && MotionSurvey.Stance(-10) == 0 && MotionSurvey.Stance(11) == 1
                && MotionSurvey.Stance(-11) == -1, "Marginal opinions remain undecided");
            MotionSurvey Motion(Func<Clan, int> natural, Func<Clan, int> promised) =>
                new MotionSurvey(Realm, "For", "Against", natural, promised, _ => "pledge", "Yes", "No", "Weak yes", "Weak no");
            string Hint(MotionSurvey m) => AccessTools.Field(typeof(MotionSurvey), "_hint").GetValue(m).ToString();
            string Reply(MotionSurvey m) => AccessTools.Field(typeof(MotionSurvey), "_reply").GetValue(m).ToString();
            var sides = Motion(h => h == C ? 0 : -1, h => h == B ? 1 : 0);
            var hint = Hint(sides);
            check(hint.Contains("Pledged</span> (1): Beric") && hint.Contains("Inclined</span> (1): Aldric")
                && hint.Contains("Undecided (1): Cedric") && !hint.Contains("Your house"), "Promises take priority, player not presumed");
            Balances[B] = 19; Balances[C] = -5;
            var weak = new NominationSurvey(new[] { A }, null, new[] { A, B, C }, _ => A, h => h == B ? "pledge" : null);
            check(weak.Count(A) == 3 && weak.Hint(A, out var support)
                && support.ToString().Contains("BellumVoteShort\">Lacking influence</span> (2): Beric (pledged), Cedric")
                && !support.ToString().Contains("BellumVotePledged") && support.ToString().Contains("put a name forward"),
                "Negative influence and an insolvent pledge still count toward the shortlist, without double counting");
            check(weak.Reply(A, B, C, false).GetID() == "BC_Preview_ThinLand"
                && weak.Reply(A, B, C, true).GetID() == "BC_Preview_ThinOffice",
                "Fragile backing uses the right land and appointment dialogue");
            var few = Motion(h => h == A ? -1 : 1, _ => 0);
            check(Hint(few).Contains("For: 0 of 2 could vote today") && Reply(few) == "Weak yes"
                && Reply(Motion(h => h == A ? 1 : -1, _ => 0)) == "Weak no",
                "On either side an unfunded majority does not elicit a confident forecast");
            Balances[B] = 116;
            check(Hint(Motion(_ => 1, _ => 0)).Contains("For: 1 of 3"), "Ordinary votes protect the NPC reserve");
            _discount = true;
            check(Hint(Motion(_ => 1, _ => 0)).Contains("For: 2 of 3"), "Perk discount counts at the exact reserve boundary");
            _discount = false;
            Balances.Clear();

            var decision = Blank<SettlementClaimantDecision>();
            Set(decision, "_kingdom", Realm);
            Set(decision, "Settlement", Blank<Settlement>());
            var first = new SettlementClaimantDecision.ClanAsDecisionOutcome(A);
            var second = new SettlementClaimantDecision.ClanAsDecisionOutcome(B);
            var ordinary = new SettlementClaimantDecision.ClanAsDecisionOutcome(Crown);
            var outcomes = new MBList<DecisionOutcome> { first, second };
            var election = Blank<KingdomElection>();
            Set(election, "_chooser", Crown);
            Set(election, "_decision", decision);
            Set(election, "_possibleOutcomes", outcomes);
            var option = Blank<DecisionOptionVM>();
            Set(option, "<Decision>k__BackingField", decision);
            var vm = Blank<DecisionItemBaseVM>();
            Set(vm, "_isActive", true);
            Set(vm, "_canEndDecision", true);
            Set(vm, "<KingdomDecisionMaker>k__BackingField", election);
            Set(vm, "_decisionOptionsList", new MBBindingList<DecisionOptionVM> { option });
            CrownFiefDecree Review() => CrownFiefDecree.Review(vm);
            check(Review() == null, "No closed elections");
            Open.Add(decision);
            _temporary = true;
            check(Review() == null, "No temporary realm");
            _temporary = false;
            _playerChooses = false;
            check(Review() == null, "No non-chooser");
            _playerChooses = true;
            Set(decision, "ClanToExclude", Crown);
            check(Review() == null, "Cannot reverse the Crown's own surrender");
            Set(decision, "ClanToExclude", A);
            Set(decision, "<ProposerClan>k__BackingField", A);
            check(Review() == null, "No special decree in a voluntary redistribution");
            Set(decision, "ClanToExclude", null);
            outcomes.Add(ordinary);
            check(Review() == null && CrownFiefDecree.For(decision, ordinary) == null, "No decree when shortlisted");
            outcomes.Remove(ordinary);
            var floor = Review();
            check(floor.Cost == 100 && floor.LeadingHouse == null, "Minimum cost without a clear leader");
            var one = new Supporter(A) { SupportWeight = Supporter.SupportWeights.StronglyFavor };
            var two = new Supporter(B) { SupportWeight = Supporter.SupportWeights.StronglyFavor };
            first.SupporterList.Add(one);
            second.SupporterList.Add(two);
            Set(election, "_supporters", new List<Supporter> { one, two });
            election.DetermineOfficialSupport();
            check(Review().Cost == 121 && Review().LeadingHouse == null, "Tied houses do not receive an arbitrary extra grievance");
            one.SupportWeight = Supporter.SupportWeights.FullyPush;
            election.DetermineOfficialSupport();
            var offer = Review();
            check(offer.Cost == 161 && offer.LeadingHouse == A, "Price beats all opposing influence combined");
            _discount = true;
            check(Review().Cost == 129, "Price uses actual perk-adjusted votes");
            _discount = false;
            _balance = 160;
            floor.Confirm(vm);
            offer.Confirm(vm);
            check(_award == null && _balance == 160, "No stale or unaffordable confirmation");
            _balance = 161;
            offer.Confirm(vm);
            check((_award as SettlementClaimantDecision.ClanAsDecisionOutcome)?.Clan == Crown
                && !outcomes.Contains(_award), "Off-ballot result leaves original ballot untouched");
            check(_balance == 0 && _votersPaid == 80, "One exact charge and normal losing refunds");
            _balance = 500;
            offer.Confirm(vm);
            check(_balance == 500 && _votersPaid == 80, "Repeated confirmation cannot charge either side twice");
            check(Memories.Count == 3 && Memories.Count(m => m == RelationMemorySources.FiefVoteOverruled + ":-5") == 2
                && Memories.Contains(RelationMemorySources.FiefWithheldByCrown + ":-5"), "Opposition and leading house grievances");
            check(CrownFiefDecree.For(decision, _award) == null, "No decree leaks into other resolutions");
        }
        finally { harmony.UnpatchAll(harmony.Id); }
    }
}
