using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using BellumCivile;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.BarterSystem;
using TaleWorlds.CampaignSystem.BarterSystem.Barterables;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Conversation;
using TaleWorlds.CampaignSystem.Conversation.Persuasion;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Localization;

internal static class FactionNegotiationTests
{
    private static readonly Dictionary<string, object[]> Lines = new Dictionary<string, object[]>();
    private static readonly Dictionary<Clan, Hero> Heads = new Dictionary<Clan, Hero>();
    private static Campaign _campaign;
    private static Kingdom _realm;
    private static Clan _player, _ruler, _relativeHouse;
    private static Hero _speaker, _relative;
    private static int _day, _cancelled, _notices;
    private static bool _inArmy, _grace, _mercenary;
    private static PersuasionOptionResult _roll;
    private static PoliticalTraits _traits;
    private static Barterable _gift;
    private static float _gap;
    private static int _honor;
    private static bool Yes(ref bool __result) { __result = true; return false; }
    private static bool Honor(ref int __result) { __result = _honor; return false; }
    private static bool Barter(ref BarterManager __result) { __result = Blank<BarterManager>(); return false; }
    private static bool Offer(object[] __args) { _gift = __args.OfType<Barterable[]>().Single().Single(); return false; }
    private static bool CourtName(ref TextObject __result) { __result = new TextObject("Commons League"); return false; }
    private static bool Scores(ref Dictionary<FactionType, float> __result)
    {
        __result = new Dictionary<FactionType, float> { [FactionType.Liberty] = 10, [FactionType.Glory] = 10 + _gap };
        return false;
    }
    private static bool NoCandidates(ref TaleWorlds.Library.MBReadOnlyList<Clan> __result)
    { __result = new TaleWorlds.Library.MBReadOnlyList<Clan>(new List<Clan>()); return false; }

    private static T Blank<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));
    private static bool Capture(object[] __args) { Lines.Add((string)__args[0], __args); return false; }
    private static bool Campaign(ref Campaign __result) { __result = _campaign; return false; }
    private static bool Player(ref Clan __result) { __result = _player; return false; }
    private static bool Ruler(ref Clan __result) { __result = _ruler; return false; }
    private static bool Main(ref Hero __result) { __result = Heads[_player]; return false; }
    private static bool Speaker(ref Hero __result) { __result = _speaker; return false; }
    private static bool Leader(Clan __instance, ref Hero __result) { __result = Heads[__instance]; return false; }
    private static bool House(Hero __instance, ref Clan __result)
    { __result = __instance == _relative ? _relativeHouse : Heads.FirstOrDefault(kv => kv.Value == __instance).Key; return false; }
    private static bool Name(ref TextObject __result) { __result = new TextObject("Test lord"); return false; }
    private static bool Realm(ref Kingdom __result) { __result = _realm; return false; }
    private static bool Army(ref bool __result) { __result = _inArmy; return false; }
    private static bool Grace(ref bool __result) { __result = _grace; return false; }
    private static bool Mercenary(ref bool __result) { __result = _mercenary; return false; }
    private static bool Minor(Clan __instance, ref bool __result) { __result = __instance == _player; return false; }
    private static bool Now(ref CampaignTime __result) { __result = CampaignTime.Days(_day); return false; }
    private static bool Future(CampaignTime __instance, ref bool __result) { __result = __instance.ToDays > _day; return false; }
    private static bool Date(ref string __result) { __result = "Winter 3"; return false; }
    private static bool Dispatcher(ref CampaignEventDispatcher __result) { __result = Blank<CampaignEventDispatcher>(); return false; }
    private static bool Roll(ref PersuasionOptionResult __result) { __result = _roll; return false; }
    private static bool Intent(ref RebellionIntentAssessment __result)
    { __result = new RebellionIntentAssessment(true, null, 50); return false; }
    private static bool Traits(ref PoliticalTraits __result) { __result = _traits; return false; }
    private static bool Power(ref RebellionPowerProjection __result)
    { __result = new RebellionPowerProjection(_realm, null, null, null, 100f); return false; }
    private static bool Cancel() { _cancelled++; return false; }
    private static bool Notice() { _notices++; return false; }
    private static bool Skip() => false;

    internal static void Run(Action<bool, string> check)
    {
        var harmony = new Harmony("bellum.test.faction_negotiation");
        var ticks = AccessTools.Field(typeof(CampaignTime), "TimeTicksPerDay");
        object previous = ticks.GetValue(null);
        void Patch(MethodBase method, string prefix = nameof(Skip)) =>
            harmony.Patch(method, prefix: new HarmonyMethod(typeof(FactionNegotiationTests), prefix));
        void Get(Type type, string name, string prefix = nameof(Skip)) => Patch(AccessTools.PropertyGetter(type, name), prefix);
        void Set(object obj, string name, object value) => AccessTools.Field(obj.GetType(), name).SetValue(obj, value);
        Clan New(string id) { var clan = Blank<Clan>(); clan.StringId = id; Heads[clan] = Blank<Hero>(); return clan; }
        void Register(AppeasementBehavior behavior)
        {
            Lines.Clear();
            AccessTools.Method(typeof(AppeasementBehavior), "OnSessionLaunched").Invoke(behavior, new object[] { Blank<CampaignGameStarter>() });
        }
        string prefix = "bc_plot_";
        Delegate Callback(string id, int index) => Lines[prefix + id][index] as Delegate;
        bool Available(string id) => (bool)(Callback(id, 4)?.DynamicInvoke() ?? true);
        void Say(string id) => Callback(id, 5)?.DynamicInvoke();
        bool CanTry(string id)
        {
            var args = new object[] { null };
            bool enabled = (bool)Callback(id, 7).DynamicInvoke(args);
            var hint = (TextObject)args[0];
            check(enabled ? hint == null : hint != null, prefix + id + " explains only disabled choices");
            if (!enabled && id.StartsWith("arg_"))
                check(hint.GetID() == "9ACJsI6S", "Spent arguments retain the native Blocked hint");
            return enabled;
        }
        PersuasionOptionArgs Argument(int slot) => (PersuasionOptionArgs)Callback("arg_" + slot, 8).DynamicInvoke();
        void Argue(int slot, PersuasionOptionResult outcome)
        {
            _roll = outcome;
            string id = "arg_" + slot;
            check(Available(id) && CanTry(id), "Unused argument available");
            ConversationManager.PersuasionCommitProgress(Argument(slot));
            Say(id);
            check(!CanTry(id), "Argument can be used only once");
        }
        void Begin(string id)
        {
            check(Available("start") && Available("reply") && Available(id) && CanTry(id), "Can make the case: " + id);
            Say(id);
            check(ConversationManager.GetPersuasionIsActive(), "Native persuasion started");
        }
        try
        {
            ticks.SetValue(null, 1000L);
            _day = 10; _cancelled = _notices = 0; _inArmy = _mercenary = _grace = false; _traits = default;
            _campaign = Blank<Campaign>();
            var behaviors = new CrownPlayerDepartureTests.Manager();
            _campaign.AddCampaignBehaviorManager(behaviors);
            var manager = new FactionManagerBehavior();
            var ideology = new IdeologyBehavior();
            behaviors.Items.Add(manager); behaviors.Items.Add(ideology);
            var active = (List<FactionObject>)AccessTools.Field(manager.GetType(), "_activeFactions").GetValue(manager);
            var models = Blank<GameModels>(); Set(_campaign, "_gameModels", models);
            AccessTools.PropertySetter(typeof(GameModels), "PersuasionModel").Invoke(models, new object[] { new DefaultPersuasionModel() });
            _realm = Blank<Kingdom>(); _realm.StringId = "realm";
            _ruler = New("crown"); _player = New("rebel"); var supporter = New("house");
            _speaker = Heads[supporter];
            Get(typeof(Campaign), "Current", nameof(Campaign)); Get(typeof(Clan), "PlayerClan", nameof(Player));
            Get(typeof(Clan), "Leader", nameof(Leader)); Get(typeof(Clan), "Kingdom", nameof(Realm));
            Get(typeof(Clan), "IsUnderMercenaryService", nameof(Mercenary)); Get(typeof(Clan), "IsMinorFaction", nameof(Minor));
            Get(typeof(Kingdom), "RulingClan", nameof(Ruler)); Get(typeof(Kingdom), "IsEliminated");
            Get(typeof(Hero), "Clan", nameof(House)); Get(typeof(Hero), "Name", nameof(Name));
            Get(typeof(Hero), "MainHero", nameof(Main)); Get(typeof(Hero), "OneToOneConversationHero", nameof(Speaker));
            Get(typeof(Hero), "PartyBelongedTo"); Get(typeof(CharacterObject), "OneToOneConversationCharacter");
            Get(typeof(CampaignTime), "Now", nameof(Now)); Get(typeof(CampaignTime), "IsFuture", nameof(Future));
            Patch(AccessTools.Method(typeof(CampaignTime), "ToString", Type.EmptyTypes), nameof(Date));
            Patch(AccessTools.Method(typeof(DeliberationDialogueHelper), "IsConversationInArmy"), nameof(Army));
            Patch(AccessTools.Method(typeof(FactionManagerBehavior), "HasCivilWarGrace"), nameof(Grace));
            Patch(AccessTools.Method(typeof(FactionObject), "CalculatePowerProjection"), nameof(Power));
            Patch(AccessTools.Method(typeof(RebellionIntentCalculator), "Assess"), nameof(Intent));
            Patch(AccessTools.Method(typeof(PoliticalContextBehavior), "For"), nameof(Traits));
            Patch(AccessTools.Method(typeof(Hero), "GetRelation", new[] { typeof(Hero) }));
            Patch(AccessTools.Method(typeof(Hero), "GetTraitLevel"), nameof(Honor));
            Patch(AccessTools.Method(typeof(CivilWarSolidarityHelper), "AreCloseDynasticKin"));
            Patch(AccessTools.Method(typeof(MarriageAllianceHelper), "HasMarriageAlliance"));
            foreach (string trait in new[] { "Honor", "Mercy", "Calculating", "Valor", "Generosity" }) Get(typeof(DefaultTraits), trait);
            Get(typeof(DefaultSkills), "Charm");
            Get(typeof(CampaignEventDispatcher), "Instance", nameof(Dispatcher));
            Patch(AccessTools.Method(typeof(CampaignEventDispatcher), "OnPersuasionProgressCommitted"));
            foreach (string method in new[] { "GetResult", "CheckPerkEffectOnResult" })
                Patch(AccessTools.Method(typeof(Persuasion), method), nameof(Roll));
            foreach (var method in typeof(CampaignGameStarter).GetMethods().Where(m => m.Name == "AddDialogLine" || m.Name == "AddPlayerLine"))
                Patch(method, nameof(Capture));
            foreach (string method in new[] { "ShowClanJoinedFaction", "ShowClanLeftFaction", "ShowFactionDisbanded" })
                Patch(AccessTools.Method(typeof(NotificationHelper), method), nameof(Notice));
            Patch(AccessTools.Method(typeof(BarterManager), "CancelAndFinalizePlayerBarter"), nameof(Cancel));
            var plot = new FactionObject("Cause", _realm, _player, FactionType.Independence);
            Set(plot, "_type", FactionType.Abdication);
            active.Add(plot);
            var behavior = new AppeasementBehavior();
            Register(behavior);
            for (int band = 0; band <= 4; band++)
            {
                check(FactionAppeals.Interest(40 * band, 160) == band
                    && FactionAppeals.Strength(4 - band, false, 0, 0) == FactionAppeals.Strength(band, true, 0, 0),
                    "Threshold scaling and opposing difficulty for band " + band);
            }
            _mercenary = true; check(!Available("start"), "Mercenaries excluded"); _mercenary = false;
            _grace = true; check(!Available("start"), "Pacification applies to player deals"); _grace = false;
            _inArmy = true; check(Available("start") && Available("army") && !Available("reply"), "No private deals in camp"); _inArmy = false;
            _relative = Blank<Hero>(); _relativeHouse = supporter; _speaker = _relative;
            check(Available("start") && Available("relative") && !Available("reply"), "Only the head may pledge the house");
            Say("relative"); _speaker = Heads[supporter];
            var other = new FactionObject("Other", _realm, supporter, FactionType.Independence);
            active.Add(other); check(!Available("start"), "No conflicting pledge"); active.Remove(other);
            AccessTools.Method(typeof(IdeologyBehavior), "ApplyRebelFactionRejoinCooldown").Invoke(ideology, new object[] { supporter, plot });
            check(!Available("start"), "AI rejoin cooldown respected"); _day += 30;
            Begin("recruit");
            check(ConversationManager.GetPersuasionGoalValue() == 2 && Argument(1).ArgumentStrength == PersuasionArgumentStrength.Normal,
                "Recruitment uses two points and neutral personality without provider");
            Say("stop");
            _traits = PoliticalTraits.Read(new[] { "ambitious", "stubborn" });
            Begin("recruit");
            check(Argument(1).ArgumentStrength == PersuasionArgumentStrength.Easy
                && Argument(3).ArgumentStrength == PersuasionArgumentStrength.Hard, "Ambition and stubbornness affect different arguments");
            Argue(1, PersuasionOptionResult.CriticalFailure);
            check(Available("lost") && !Available("agreed"), "Critical failure ends appeal");
            Say("lost");
            check(!CanTry("recruit") && Available("offer") && !plot.Members.Contains(supporter), "Failed persuasion leaves barter open");
            var store = new CrownPlayerDepartureTests.Store();
            behavior.SyncData(store); store.IsLoading = true;
            behavior = new AppeasementBehavior(); behavior.SyncData(store); Register(behavior);
            _day += 29;
            check(Available("start") && Available("reply") && !CanTry("recruit"), "Retry date survives reload");
            _day++;
            Begin("recruit");
            for (int i = 0; i < 4; i++)
            {
                Argue(i, PersuasionOptionResult.Failure);
                check(Available("lost") == (i == 3), "Only the last ordinary failure exhausts the appeal");
            }
            Say("lost");
            check(!ConversationManager.GetPersuasionIsActive() && Available("offer") && !CanTry("recruit"),
                "An exhausted appeal releases native persuasion and still allows payment");
            _day += 30;
            Begin("recruit"); Argue(0, PersuasionOptionResult.Success);
            check(!Available("agreed") && !Available("lost"), "One success needs another argument");
            Say("stop"); check(Available("start") && !CanTry("recruit"), "Walking away after rolling consumes the attempt");
            _day += 30;
            Begin("recruit"); Argue(2, PersuasionOptionResult.CriticalSuccess);
            check(Available("agreed"), "Critical success earns two points"); Say("agreed");
            check(plot.Members.Contains(supporter) && manager.IsClanPacified(supporter) && _notices == 1 && !Available("start"),
                "Successful recruitment records one pledge and notification");
            _day += 30; check(!manager.IsClanPacified(supporter), "Persuaded recruits resume evaluation after 30 days");
            _player = _ruler;
            _traits = PoliticalTraits.Read(new[] { "peaceable", "forgiving" });
            Begin("appease");
            check(Argument(1).ArgumentStrength == PersuasionArgumentStrength.Easy
                && Argument(3).ArgumentStrength == PersuasionArgumentStrength.Easy, "Peaceable and forgiving lords respond to reconciliation");
            Argue(0, PersuasionOptionResult.CriticalSuccess); Say("agreed");
            check(!plot.Members.Contains(supporter) && active.Contains(plot) && _notices == 2, "Only the negotiated member leaves");
            _player = plot.Leader;
            check(!Available("start"), "Cannot immediately buy back a pacified house");
            _day += 30;
            var paid = new JoinFactionBarterable(plot, _speaker, Heads[_player]);
            paid.Apply(); paid.Apply(); _day += 99;
            check(_notices == 3 && manager.IsClanPacified(supporter), "Paid pledge applies once and holds for 100 days");
            _day++; check(!manager.IsClanPacified(supporter), "Paid pledge expires on time");
            _player = _ruler;
            var withdrawal = new LeaveFactionBarterable(plot, _speaker, Heads[_player]);
            withdrawal.Apply(); _day += 59;
            check(manager.IsClanPacified(supporter) && !plot.Members.Contains(supporter), "Paid withdrawal lasts 60 days");
            _day++; check(!manager.IsClanPacified(supporter), "Paid withdrawal expires on time");
            plot.AddMember(supporter);
            _speaker = Heads[plot.Leader];
            Begin("appease");
            check(ConversationManager.GetPersuasionGoalValue() == 3, "Disbanding requires three points");
            Argue(0, PersuasionOptionResult.CriticalSuccess); check(!Available("agreed"), "Two points cannot disband");
            Argue(1, PersuasionOptionResult.Success); check(Available("agreed"), "Leader agrees to disband"); Say("agreed");
            check(!active.Contains(plot) && manager.IsClanPacified(plot.Leader) && !manager.IsClanPacified(supporter),
                "Leader dissolves the plot, without pacifying every former member");
            active.Add(plot);
            var item = new LeaveFactionBarterable(plot, _speaker, Heads[_player]);
            item.SetIsOffered(true);
            var data = Blank<BarterData>(); Set(data, "_barterables", new List<Barterable> { item });
            var guard = AccessTools.Method(typeof(BellumCivile.Patches.InternalWarRecruitmentBarterPatch), "Prefix");
            bool CheckOffer() => (bool)guard.Invoke(null, new object[] { Blank<BarterManager>(), Heads[_player], _speaker, data });
            check(CheckOffer(), "Live barter passes preflight");
            Heads[plot.Leader] = Blank<Hero>();
            check(!CheckOffer() && _cancelled == 1, "The next head cannot inherit an unconfirmed deal");
            Heads[plot.Leader] = _speaker;
            Set(plot, "_ultimatumPending", true);
            check(!Available("start") && !CheckOffer() && _cancelled == 2, "Ultimatum cancels a stale barter before payment");
            item.Apply(); check(active.Contains(plot), "A stale token cannot dissolve a committed movement");
            Set(plot, "_ultimatumPending", false);
            foreach (string flag in new[] { "_judgmentResistance", "_committedCourtChallenge", "_isGrandCoalition", "_rebellionCreationStarted" })
            {
                Set(plot, flag, true); check(!Available("start"), "Protected movement: " + flag); Set(plot, flag, false);
            }

            prefix = "bc_court_appeal_";
            void RegisterCourt()
            {
                Lines.Clear();
                AccessTools.Method(typeof(IdeologyBehavior), "RegisterCourtAppeals").Invoke(ideology, new object[] { Blank<CampaignGameStarter>() });
            }
            void Approach(Clan house)
            {
                _speaker = Heads[house];
                check(Available("start"), "A court member can approach another house");
                Say("start");
                check(Available("reply"), "The house will hear the proposal");
                Say("name");
                check(Available("consider"), "The lord considers the proposal");
            }
            void Charm()
            {
                check(CanTry("charm"), "Fresh hearing");
                Say("charm");
                check(ConversationManager.GetPersuasionIsActive(), "Court hearing uses native persuasion");
            }
            Get(typeof(Hero), "IsAlive", nameof(Yes));
            Get(typeof(Hero), "IsDisabled");
            Get(typeof(Kingdom), "Clans", nameof(NoCandidates));
            Get(typeof(PartyBase), "MainParty");
            Get(typeof(BarterManager), "Instance", nameof(Barter));
            Patch(AccessTools.Method(typeof(BarterManager), "StartBarterOffer"), nameof(Offer));
            Patch(AccessTools.Method(typeof(BarterManager), "IsOfferAcceptable"), nameof(Yes));
            Patch(AccessTools.Method(typeof(FactionObject), "GetIdeologyDisplayName"), nameof(CourtName));
            Patch(AccessTools.Method(typeof(IdeologyBehavior), "CalculateRawIdeologyScores"), nameof(Scores));
            active.Clear();
            _player = plot.Leader;
            _traits = default;
            var ourSide = new FactionObject("Liberty", _realm, New("chief"), FactionType.Liberty);
            ourSide.AddMember(_player);
            var theirSide = new FactionObject("Glory", _realm, New("foe"), FactionType.Glory);
            var third = New("third");
            var fourth = New("fourth");
            theirSide.AddMember(supporter);
            theirSide.AddMember(third);
            theirSide.AddMember(fourth);
            active.Add(ourSide); active.Add(theirSide); manager.InvalidateFactionLookupCache(false);
            RegisterCourt();
            foreach (var person in new[] { Heads[_ruler], Heads[ourSide.Leader], _relative })
            {
                _speaker = person; check(!Available("start"), "No Crown, fellow members or relatives");
            }
            _speaker = Heads[supporter];
            _mercenary = true; check(!Available("start"), "A mercenary cannot lobby at court"); _mercenary = false;
            _player = _ruler; check(!Available("start"), "The Crown cannot lobby for a court faction"); _player = plot.Leader;
            _gap = 6;
            Approach(supporter); Charm(); Say("stop");
            Approach(supporter); Charm();
            check(Argument(0).Line.ToString().Contains("humblest lord"), "Liberty has its own argument");
            Argue(0, PersuasionOptionResult.Success); Say("stop");
            Approach(supporter);
            check(!CanTry("charm"), "Walking away consumes a hearing only after an argument");
            _honor = 2;
            Say("gift"); check(Available("honour") && !Available("gift") && _gift == null, "Principled refusal before opening barter");
            _honor = 0;
            Say("back"); Approach(supporter);
            Say("gift");
            check(_gift.Name.ToString().Contains("Commons League") && _gift.GetUnitValueForFaction(supporter) == -13000
                && _gift.GetUnitValueForFaction(_player) == 13000, "Custom court name and scaled price");
            var guardGift = AccessTools.Method(typeof(BellumCivile.Patches.InfluenceVotePledgeBarterPatch), "Prefix");
            bool Submit(Barterable token)
            {
                token.SetIsOffered(true);
                Set(data, "_barterables", new List<Barterable> { token });
                return (bool)guardGift.Invoke(null, new object[] { Blank<BarterManager>(), Heads[_player], _speaker, data });
            }
            var cancelledGift = _gift;
            check(!Available("paid"), "Cancelling barter grants no appeal");
            Heads[supporter] = Blank<Hero>();
            check(!Submit(cancelledGift), "A replacement leader cannot collect a gift intended for a predecessor");
            Heads[supporter] = _speaker;
            Say("gift");
            check(!Submit(cancelledGift) && Submit(_gift) && !Submit(_gift) && Available("paid"),
                "Only the live gift commits once, including after a failed hearing");
            Say("paid");
            Say("start");
            check(Available("already") && !Available("reply"), "A second payment cannot buy a stronger pull");
            Say("already");
            _gap = 13;
            Approach(theirSide.Leader); Say("gift");
            check(Available("distance"), "Huge differences bar gifts but not persuasion");
            Charm();
            check(ConversationManager.GetPersuasionGoalValue() == 3, "A rival leader requires three points");
            Argue(0, PersuasionOptionResult.CriticalSuccess);
            check(!Available("agreed"), "Two points do not sway a leader");
            Argue(1, PersuasionOptionResult.Success); Say("agreed");
            _gap = 6;
            Approach(fourth); Charm(); Argue(1, PersuasionOptionResult.CriticalFailure);
            check(Available("lost"), "Critical failure ends a court hearing");
            Say("lost"); Say("back");
            _traits = PoliticalTraits.Read(new[] { "ambitious", "stubborn" });
            Approach(third); Charm();
            check(ConversationManager.GetPersuasionGoalValue() == 2 && Argument(1).ArgumentStrength == PersuasionArgumentStrength.Easy
                && Argument(3).ArgumentStrength == PersuasionArgumentStrength.Hard, "Personality alters the arguments for an ordinary member");
            Argue(2, PersuasionOptionResult.CriticalSuccess); Say("agreed");
            check(theirSide.Members.Count == 4 && ourSide.Members.Count == 2, "No instant switch on commitment");
            var saved = new CrownPlayerDepartureTests.Store();
            ideology.SyncData(saved); saved.IsLoading = true;
            behaviors.Items.Remove(ideology);
            ideology = new IdeologyBehavior(); ideology.SyncData(saved); behaviors.Items.Add(ideology); RegisterCourt();
            _speaker = Heads[fourth];
            check(Available("start"), "The dialogue remains visible after three successes and a reload");
            Say("start");
            check(Available("limit") && !Available("reply") && !CanTry("charm"), "Fourth house refuses before payment or persuasion");
            Say("limit");
            _speaker = Heads[supporter]; Say("start");
            check(Available("already"), "Successful appeal survives a reload");
            Say("already");
            active.Clear(); manager.InvalidateFactionLookupCache(false);
            ideology.BeginCourtTerm(_realm);
            active.Add(ourSide); active.Add(theirSide); manager.InvalidateFactionLookupCache(false);
            Approach(supporter); check(CanTry("charm"), "An empty membership review also expires the term's promises");
            Say("back");
        }
        finally
        {
            ConversationManager.EndPersuasion();
            _gift = null; _honor = 0;
            harmony.UnpatchAll(harmony.Id); ticks.SetValue(null, previous);
            Heads.Clear(); Lines.Clear(); _campaign = null; _realm = null; _speaker = _relative = null; _ruler = _player = _relativeHouse = null;
        }
    }
}
