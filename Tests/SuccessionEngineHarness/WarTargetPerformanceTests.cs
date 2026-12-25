using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using BellumCivile;
using BellumCivile.Behaviors;
using BellumCivile.WarPeace;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement.Diplomacy;
using TaleWorlds.Library;
using TaleWorlds.Localization;

internal static class WarTargetPerformanceTests
{
    private sealed class EmptyCampaignBehaviors : ICampaignBehaviorManager
    {
        public T GetBehavior<T>() => default;
        public IEnumerable<T> GetBehaviors<T>() => Enumerable.Empty<T>();
        public void AddBehavior(CampaignBehaviorBase behavior) { }
        public void RemoveBehavior<T>() where T : CampaignBehaviorBase { }
        public void ClearBehaviors() { }
        public void InitializeCampaignBehaviors(IEnumerable<CampaignBehaviorBase> behaviors) { }
        public void LoadBehaviorData() { }
        public void RegisterEvents() { }
    }

    private sealed class WarActionFixture
    {
        private readonly Kingdom _faction1, _faction2;
        public Kingdom Faction2 => _faction2;
        internal WarActionFixture(Kingdom home, Kingdom target) { _faction1 = home; _faction2 = target; }
    }

    private static readonly List<Kingdom> Realms = new List<Kingdom>();
    private static readonly Dictionary<Clan, Kingdom> Homes = new Dictionary<Clan, Kingdom>();
    private static readonly Dictionary<Kingdom, Clan> Rulers = new Dictionary<Kingdom, Clan>();
    private static readonly Dictionary<string, Clan> Houses = new Dictionary<string, Clan>();
    private static FeudalTitleBehavior _titles;
    private static IReadOnlyCollection<FeudalTitleRecord> _allTitles;
    private static Clan _source;
    private static Hero _leader;
    private static Type _motiveType;
    private static bool _legacy;
    private static bool _openingEnabled;
    private static FactionType? _openingIdeology;
    private static float _day;
    private static int _registryRequests, _claimRequests, _heldTitleRequests, _legacyVisits;
    private static int _targetVisits;
    private static MBReadOnlyList<IFaction> _fronts;
    private static KingdomDecision _queuedWar;
    private static TextObject _blockedWar;
    private static T Blank<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));
    private static bool AllClans(ref MBReadOnlyList<Clan> __result) { __result = new MBReadOnlyList<Clan>(Homes.Keys.ToList()); return false; }
    private static bool AllRealms(ref MBReadOnlyList<Kingdom> __result) { __result = new MBReadOnlyList<Kingdom>(Realms.AsEnumerable().Reverse().ToList()); return false; }
    private static bool Home(Clan __instance, ref Kingdom __result) { __result = Homes[__instance]; return false; }
    private static bool Ruler(Kingdom __instance, ref Clan __result) { __result = Rulers[__instance]; return false; }
    private static bool RealmClans(Kingdom __instance, ref MBReadOnlyList<Clan> __result)
    { __result = new MBReadOnlyList<Clan>(Homes.Where(p => p.Value == __instance).Select(p => p.Key).ToList()); return false; }
    private static bool NoStance(ref StanceLink __result) { __result = null; return false; }
    private static bool Leader(ref Hero __result) { __result = _leader; return false; }
    private static bool Name(Kingdom __instance, ref TextObject __result) { __result = new TextObject(__instance.StringId); return false; }
    private static bool Enemies(ref MBReadOnlyList<IFaction> __result) { __result = _fronts ?? new MBReadOnlyList<IFaction>(new List<IFaction>()); return false; }
    private static bool Influence(ref float __result) { __result = 1000f; return false; }
    private static bool QueueWar(KingdomDecision __0) { _queuedWar = __0; return false; }
    private static bool BlockWar(TextObject __0) { _blockedWar = __0; return false; }
    private static bool No(ref bool __result) { __result = false; return false; }
    private static int _clientWarCancellations;
    private static bool CancelledWar()
    {
        _clientWarCancellations++;
        return false;
    }
    private static bool Yes(ref bool __result) { __result = true; return false; }
    private static bool IsAtWar(IFaction __0, ref bool __result) { __result = __0?.StringId == "realm_09"; return false; }
    private static bool Neutral(ref float __result) { __result = 0f; return false; }
    private static bool Strength(ref float __result) { __result = 100f; return false; }
    private static bool Trait(ref TraitObject __result) { __result = null; return false; }
    private static bool TraitLevel(ref int __result) { __result = 0; return false; }
    private static bool OpeningEnabled(ref bool __result) { __result = _openingEnabled; return false; }
    private static bool OpeningIdeology(ref FactionType? __result) { __result = _openingIdeology; return false; }
    private static bool RealmStrength(Kingdom __instance, ref float __result)
    { __result = __instance.StringId == "realm_07" || __instance.StringId == "realm_08" ? 70f : 100f; return false; }
    private static bool CurrentDay(ref float __result) { __result = _day; return false; }
    private static bool Time(ref CampaignTime __result) { __result = default; return false; }
    private static bool Days(ref double __result) { __result = _day; return false; }
    private static bool Land(string targetKey, ref bool __result) { __result = targetKey.StartsWith("realm:realm_07", StringComparison.Ordinal); return false; }
    private static bool Sea(string targetKey, ref bool __result) { __result = targetKey.StartsWith("realm:realm_08", StringComparison.Ordinal); return false; }
    private static void CountRegistry() => _registryRequests++;
    private static void CountClaims() => _claimRequests++;
    private static void CountHeldTitles() => _heldTitleRequests++;
    private static void CountTarget() => _targetVisits++;

    // Reference implementation: the former per-realm full scan, injected into the otherwise unchanged ranker.
    private static bool LegacyClaimScore(Kingdom targetKingdom, List<string> reasons, IList motives, ref float __result)
    {
        if (!_legacy) return true;
        var seen = new HashSet<string>();
        float score = 0f;
        bool TargetControls(FeudalTitleRecord title) => title?.IsActive == true
            && Houses.TryGetValue(title.DeFactoHolderClanId, out Clan holder) && holder.Kingdom == targetKingdom;
        void Add(FeudalTitleRecord title, float value, string type, string reason)
        {
            score += value;
            reasons.Add(reason);
            object motive = Activator.CreateInstance(_motiveType, nonPublic: true);
            var motiveType = _motiveType.GetProperty("Type");
            motiveType.SetValue(motive, Enum.Parse(motiveType.PropertyType, type));
            _motiveType.GetProperty("Score").SetValue(motive, value);
            _motiveType.GetProperty("Subject").SetValue(motive, new TextObject(title.Name ?? string.Empty));
            motives.Add(motive);
        }
        foreach (var claim in _titles.GetActiveClaimsByClan(_source))
        {
            var title = _titles.GetTitle(claim.TargetTitleId);
            if (!TargetControls(title) || !seen.Add(title.TitleId)) continue;
            bool strong = claim.Strength == FeudalClaimStrength.Strong;
            float value = strong ? 45f : 25f;
            Add(title, value, strong ? "StrongClaim" : "WeakClaim", $"{claim.Strength.ToString().ToLowerInvariant()} claim to {title.Name} +{value:0}");
        }
        foreach (var title in _allTitles)
        {
            _legacyVisits++;
            if (title?.IsActive == true && title.DeJureHolderClanId == _source.StringId
                && title.DeFactoHolderClanId != _source.StringId && TargetControls(title) && seen.Add(title.TitleId))
                Add(title, 35f, "DeJureReclamation", $"legal title occupied: {title.Name} +{35f:0}");
        }
        __result = Math.Min(100f, score);
        return false;
    }

    internal static void Run(Action<bool, string> check)
    {
        var harmony = new Harmony("bellum.test.war_target_performance");
        var mod = typeof(FeudalTitleBehavior).Assembly;
        var scorer = mod.GetType("BellumCivile.WarPeace.WarTargetScoringService", throwOnError: true);
        var scoreType = mod.GetType("BellumCivile.WarPeace.WarTargetScore", throwOnError: true);
        _motiveType = mod.GetType("BellumCivile.WarPeace.WarTargetMotive", throwOnError: true);
        void Patch(MethodBase target, string prefix) => harmony.Patch(target, prefix: new HarmonyMethod(typeof(WarTargetPerformanceTests), prefix));
        void Getter(Type type, string name, string prefix) => Patch(AccessTools.PropertyGetter(type, name), prefix);
        void Count(string target, string prefix) => Patch(AccessTools.Method(typeof(FeudalTitleBehavior), target), prefix);
        var setTitles = AccessTools.PropertySetter(typeof(FeudalTitleBehavior), "Instance");
        var setClients = AccessTools.PropertySetter(typeof(ClientKingdomBehavior), "Instance");
        var setCampaign = AccessTools.PropertySetter(typeof(Campaign), "Current");
        var previousTitles = FeudalTitleBehavior.Instance;
        var previousClients = ClientKingdomBehavior.Instance;
        var previousCampaign = Campaign.Current;
        var options = mod.GetType("BellumCivile.BellumCivileOptions", true);
        var settingsField = AccessTools.Field(options, "_settings");
        var originalSettings = settingsField.GetValue(null);
        _day = 42f;
        _leader = Blank<Hero>();
        _titles = new FeudalTitleBehavior();
        var registry = (Dictionary<string, FeudalTitleRecord>)AccessTools.Field(typeof(FeudalTitleBehavior), "_titlesById").GetValue(_titles);
        var claims = (List<FeudalClaimRecord>)AccessTools.Field(typeof(FeudalTitleBehavior), "_claims").GetValue(_titles);
        void Reindex() => AccessTools.Method(typeof(FeudalTitleBehavior), "RebuildRuntimeIndexes").Invoke(_titles, new object[] { true, false });
        Clan House(string id, Kingdom realm)
        {
            var clan = Blank<Clan>();
            clan.StringId = id;
            Homes.Add(clan, realm);
            Houses.Add(id, clan);
            return clan;
        }
        FeudalTitleRecord Title(string id, Clan legal, string holder, bool active = true)
        {
            var title = new FeudalTitleRecord(id, id, FeudalTitleType.Barony, legal?.StringId, holder, "", "", Realms[0].StringId, 0, 0, active);
            registry.Add(id, title);
            return title;
        }
        void Claim(string id, string title, FeudalClaimStrength strength, float expiry = -1f)
            => claims.Add(new FeudalClaimRecord(id, _source.StringId, title, strength, "fixture", "", "", 0, expiry));
        object Read(object score, string key) => scoreType.GetProperty(key).GetValue(score);
        Kingdom Target(object score) => (Kingdom)Read(score, "TargetKingdom");
        bool Flag(object score, string key) => (bool)Read(score, key);
        string[] Reasons(object score) => ((IEnumerable<string>)Read(score, "Reasons")).ToArray();
        string Signature(object score)
        {
            var motives = ((IEnumerable)Read(score, "Motives")).Cast<object>().Select(note =>
                string.Join(":", new[] { "Type", "Score", "Subject" }.Select(key => _motiveType.GetProperty(key).GetValue(note)?.ToString())));
            return string.Join("|", new object[] { Target(score).StringId, Read(score, "Score"), Read(score, "ReinforcementPenaltyApplied"),
                Flag(score, "IsClaimTarget"), Flag(score, "IsActiveWar"), Flag(score, "IsLiberationTarget"), Flag(score, "IsNeighboringRealm"),
                Flag(score, "IsMaritimeNeighbor"), Flag(score, "IsLocalLandNeighbor"), Flag(score, "IsLocalMaritimeNeighbor"),
                string.Join(";", Reasons(score)), string.Join(";", motives) });
        }

        try
        {
            var campaign = Blank<Campaign>();
            campaign.AddCampaignBehaviorManager(new EmptyCampaignBehaviors());
            setCampaign.Invoke(null, new object[] { campaign });
            setTitles.Invoke(null, new object[] { _titles });
            setClients.Invoke(null, new object[] { null });
            Getter(typeof(CampaignTime), "Now", nameof(Time));
            Getter(typeof(CampaignTime), "ToDays", nameof(Days));
            Getter(typeof(Clan), "All", nameof(AllClans));
            Getter(typeof(Clan), "Kingdom", nameof(Home));
            Getter(typeof(Clan), "Leader", nameof(Leader));
            Getter(typeof(Kingdom), "All", nameof(AllRealms));
            Getter(typeof(Kingdom), "RulingClan", nameof(Ruler));
            Getter(typeof(Kingdom), "Name", nameof(Name));
            Getter(typeof(Kingdom), "CurrentTotalStrength", nameof(RealmStrength));
            Getter(typeof(Kingdom), "FactionsAtWarWith", nameof(Enemies));
            Getter(typeof(Hero), "IsDead", nameof(No));
            Getter(typeof(FeudalTitleBehavior), "CurrentDay", nameof(CurrentDay));
            Patch(AccessTools.Method(typeof(Kingdom), "IsAtWarWith"), nameof(IsAtWar));
            Patch(AccessTools.Method(typeof(Campaign), "GetAverageDistanceBetweenClosestTwoTownsWithNavigationType"), nameof(Strength));
            Patch(AccessTools.Method(scorer, "IsNavalDlcLoaded"), nameof(Yes));
            Patch(AccessTools.Method(scorer, "HasLandFrontier"), nameof(Land));
            Patch(AccessTools.Method(scorer, "HasMaritimeRoute"), nameof(Sea));
            foreach (string name in new[] { "CalculateFrontierPredationWeight", "CalculateRelationScore", "CalculateDiplomaticPactScore", "CalculateCrossRealmTieScore" })
                Patch(AccessTools.Method(scorer, name), nameof(Neutral));
            Patch(AccessTools.Method(scorer, "CalculateClaimScore"), nameof(LegacyClaimScore));
            Count("GetAllTitles", nameof(CountRegistry));
            Count("GetActiveClaimsByClan", nameof(CountClaims));
            Count("GetTitlesHeldByClan", nameof(CountHeldTitles));

            for (int i = 0; i < 55; i++)
            {
                var realm = Blank<Kingdom>();
                realm.StringId = i == 54 ? "bc_feud_fixture" : $"realm_{i:00}";
                Realms.Add(realm);
                Rulers.Add(realm, House($"clan_{i:00}", realm));
            }
            _source = Rulers[Realms[0]];
            var controller = House("occupier", Realms[1]);
            string Holder(int i) => Rulers[Realms[i]].StringId;
            for (int i = 0; i < 3200; i++) Title($"other_{i}", Rulers[Realms[3]], Holder(3 + i % 51));
            var occupied = Title("occupied_before_claim", _source, controller.StringId);
            var contested = Title("distant_claim", _source, controller.StringId);
            Title("another_weak", null, controller.StringId);
            Title("also_occupied", _source, controller.StringId);
            Title("tie_a", null, Holder(4));
            Title("tie_b", null, Holder(5));
            Title("inactive", _source, Holder(2), active: false);
            Title("expired", null, Holder(2));
            Title("fief_already_held", _source, _source.StringId);
            Title("holder_missing", _source, "unknown");
            Title("landless_holder", _source, House("independent_holder", null).StringId);
            Title("feud_title", _source, Holder(54));
            Claim("first", "distant_claim", FeudalClaimStrength.Strong);
            Claim("duplicate", "distant_claim", FeudalClaimStrength.Weak);
            Claim("weak", "another_weak", FeudalClaimStrength.Weak);
            Claim("tie_a", "tie_a", FeudalClaimStrength.Weak);
            Claim("tie_b", "tie_b", FeudalClaimStrength.Weak);
            Claim("inactive", "inactive", FeudalClaimStrength.Strong);
            Claim("expired", "expired", FeudalClaimStrength.Strong, 20);
            Claim("missing", "not_found", FeudalClaimStrength.Strong);
            Reindex();
            _allTitles = _titles.GetAllTitles();

            object service = Activator.CreateInstance(scorer, nonPublic: true);
            var rank = AccessTools.Method(scorer, "RankTargets");
            object[] Rank(bool legacy)
            {
                _legacy = legacy;
                return ((IEnumerable)rank.Invoke(service, new object[] { _source })).Cast<object>().ToArray();
            }
            _registryRequests = _claimRequests = _heldTitleRequests = _legacyVisits = 0;
            var indexed = Rank(false);
            check(_registryRequests == 0 && _claimRequests == 1 && _heldTitleRequests == 1,
                "A complete ranking reads the source clan's claim and legal-holding indexes once each, without requesting all titles");
            var legacy = Rank(true);
            check(indexed.Select(Signature).SequenceEqual(legacy.Select(Signature)), "55-realm ranking preserves every score, reason, motive, flag and tie order");
            check(_legacyVisits == _allTitles.Count * 53, "Legacy scoring visits the entire registry once for every eligible target realm");
            Console.WriteLine($"Large-map fixture (55 realms, {_allTitles.Count} titles): full registry title visits {_legacyVisits} -> 0 per clan ranking.");
            object First(int i) => indexed.Single(score => Target(score) == Realms[i]);
            var reasonHelper = mod.GetType("BellumCivile.WarPeace.WarDeclarationReasonTextHelper", true);
            var primary = AccessTools.Method(reasonHelper, "SelectPrimaryMotive", new[] { scoreType })
                .Invoke(null, new[] { First(1) });
            var marshalWarRecord = Blank<ActiveForeignWarRecord>();
            var subjectId = AccessTools.PropertyGetter(typeof(ActiveForeignWarRecord), "PublicDeclarationSubjectId");
            check((string)subjectId.Invoke(marshalWarRecord, null) == "", "Older war records have no assumed Marshal target");
            _motiveType.GetProperty("Subject").SetValue(primary, new TextObject("A translated title"));
            AccessTools.Method(typeof(ActiveForeignWarRecord), "SetPublicDeclarationMotive").Invoke(marshalWarRecord, new[] { primary });
            check((string)subjectId.Invoke(marshalWarRecord, null) == "occupied_before_claim" && marshalWarRecord.TargetTitleIds.Count == 0,
                "Grouped declaration keeps the first tied de jure target ID independently of its name and peace objectives");
            check(Flag(First(1), "IsClaimTarget") && !Flag(First(1), "IsNeighboringRealm") && (float)Read(First(1), "Score") == 100f
                && Reasons(First(1)).SequenceEqual(new[] { "strong claim to distant_claim +45", "weak claim to another_weak +25",
                    "legal title occupied: occupied_before_claim +35", "legal title occupied: also_occupied +35" }),
                "Distant claims, scoring cap, explicit claim precedence and registry order are preserved");
            var tied = indexed.Where(score => Target(score) == Realms[4] || Target(score) == Realms[5]).ToArray();
            check(tied.Length == 2 && Target(tied[0]) == Realms[4] && (float)Read(tied[0], "Score") == (float)Read(tied[1], "Score"),
                "Equal scores retain name-based ordering even when target enumeration is reversed");
            check(Flag(First(7), "IsNeighboringRealm") && Flag(First(8), "IsMaritimeNeighbor") && Flag(First(9), "IsActiveWar"),
                "Land frontier, maritime frontier and active war still qualify without claims");
            check(indexed.All(score => Target(score) != Realms[2] && Target(score) != Realms[54]),
                "Expired claims, inactive titles and temporary feud realms stay excluded");

            Homes[controller] = Realms[6];
            indexed = Rank(false);
            check(indexed.Select(Signature).SequenceEqual(Rank(true).Select(Signature))
                && indexed.All(score => Target(score) != Realms[1]) && Flag(First(6), "IsClaimTarget"),
                "A controller's defection moves the claims to its new realm on the next evaluation without a title rebuild");
            contested.SetDeFactoHolder(Holder(4));
            Reindex();
            indexed = Rank(false);
            check(indexed.Select(Signature).SequenceEqual(Rank(true).Select(Signature))
                && Reasons(First(4)).First() == "strong claim to distant_claim +45", "A fief transfer is reflected immediately in fresh rankings");
            occupied.SetDeJureHolder(controller.StringId);
            Reindex();
            indexed = Rank(false);
            check(indexed.Select(Signature).SequenceEqual(Rank(true).Select(Signature))
                && !Reasons(First(6)).Any(reason => reason.Contains("occupied_before_claim")), "Transferring legal ownership removes the old owner's reclamation motive");

            _legacy = false;
            var warType = typeof(WarPeaceRevampBehavior);
            var royalist = House("royalist_vassal", Realms[0]);
            Patch(AccessTools.Method(warType, "GetIdeology"), nameof(OpeningIdeology));
            Patch(AccessTools.Method(warType, "IsRevampEnabled"), nameof(OpeningEnabled));
            Patch(AccessTools.Method(warType, "IsValidEvaluatedClan"), nameof(Yes));
            Patch(AccessTools.Method(mod.GetType("BellumCivile.StorylineWarProtectionHelper", true), "IsPeaceBlocked"), nameof(No));
            Patch(AccessTools.Method(scorer, "ScoreTarget"), nameof(CountTarget));
            Getter(typeof(Kingdom), "Clans", nameof(RealmClans));
            Patch(AccessTools.Method(typeof(Kingdom), "GetStanceWith"), nameof(NoStance));
            foreach (string trait in new[] { "Valor", "Mercy", "Honor" }) Getter(typeof(DefaultTraits), trait, nameof(Trait));
            Patch(AccessTools.Method(typeof(Hero), "GetTraitLevel"), nameof(TraitLevel));
            object WarCall(WarPeaceRevampBehavior war, string name, params object[] args) => AccessTools.Method(warType, name).Invoke(war, args);
            bool Near(float expected, object result) => Math.Abs(expected - (float)result) < .001f;
            var target = Realms[4];
            foreach (var (bloc, attack, defense, multi, ranks) in new (FactionType?, float, float, float, int)[]
            {
                (FactionType.Nobility, 12f, 27.5f, -15f, 1),
                (FactionType.Glory, 12.5f, 27.5f, -8f, 0),
                (FactionType.Liberty, 5f, 28.75f, -30f, 0),
                (FactionType.Royalists, 13f, 28.75f, -15f, 2),
                (null, 10f, 25f, -20f, 0)
            })
            {
                _openingIdeology = bloc;
                Clan clan = bloc == FactionType.Royalists ? royalist : _source;
                var war = new WarPeaceRevampBehavior();
                _claimRequests = 0;
                check(Near(attack, WarCall(war, "CalculateWarStartShock", clan, target, false))
                    && Near(defense, WarCall(war, "CalculateWarStartShock", clan, target, true))
                    && Near(multi, WarCall(war, "CalculateMultipleFrontShock", clan, target, 2f))
                    && _claimRequests == ranks,
                    "Opening and multiple-front shocks preserve values and only rank necessary claimants: " + bloc);
            }
            _openingIdeology = FactionType.Nobility;
            check(Near(10f, WarCall(new WarPeaceRevampBehavior(), "CalculateWarStartShock", royalist, target, false)),
                "Nobility still requires the voting clan's own claim, not the ruling clan's claim");

            _openingEnabled = true; _openingIdeology = FactionType.Glory;
            var declaration = new WarPeaceRevampBehavior();
            var will = (Dictionary<string, float>)AccessTools.Field(warType, "_warWillByClanId").GetValue(declaration);
            foreach (var clan in new[] { _source, royalist, Rulers[target] }) will[clan.StringId] = 50f;
            WarCall(declaration, "GetRankedTargets", _source, false);
            _claimRequests = _targetVisits = 0;
            WarCall(declaration, "OnWarDeclared", Realms[0], target, DeclareWarAction.DeclareWarDetail.Default);
            object[] voter = { _source, target, 0f };
            check(declaration.GetWarWill(_source) == 62.5f && declaration.GetWarWill(Rulers[target]) == 77.5f
                && !(bool)WarCall(declaration, "TryGetCachedTargetScore", voter) && _claimRequests == 0,
                "A real declaration invalidates stale rankings and still applies both sides' enthusiasm shocks without ranking unrelated blocs");
            object[] unrelatedVoter = { Rulers[Realms[3]], target, 0f };
            check(!(bool)WarCall(declaration, "TryGetPactVoterTargetScore", unrelatedVoter) && _claimRequests == 0,
                "Pact previews do not rank a clan on an ordinary cache miss");
            check((bool)WarCall(declaration, "TryGetPactVoterTargetScore", voter)
                && Near((float)Read(First(4), "Score"), voter[2]) && _claimRequests == 1 && _targetVisits == 1
                && (bool)WarCall(declaration, "TryGetPactVoterTargetScore", voter) && _targetVisits == 1,
                "The first pact vote recovers exactly its own ranked score, then reuses it without scoring other realms");
            object[] defender = { Rulers[target], Realms[0], 0f };
            WarCall(declaration, "InvalidateKingdom", target);
            check(!(bool)WarCall(declaration, "TryGetPactVoterTargetScore", defender) && _claimRequests == 1,
                "A later invalidation clears a deferred war ranking as well as an existing cache entry");

            var clients = new ClientKingdomBehavior();
            var records = (List<ClientKingdomRecord>)AccessTools.Field(typeof(ClientKingdomBehavior), "_clients").GetValue(clients);
            records.Add(new ClientKingdomRecord(Realms[0].StringId, Realms[4].StringId, 0, false, 0));
            setClients.Invoke(null, new object[] { clients });
            var assessment = new ClientLibertyAssessment { ClientKingdom = Realms[0], SuzerainKingdom = Realms[4] };
            var preview = AccessTools.Method(scorer, "ScoreLiberationTarget");
            _legacy = false;
            object indexedPreview = preview.Invoke(service, new object[] { _source, assessment });
            _legacy = true;
            object legacyPreview = preview.Invoke(service, new object[] { _source, assessment });
            check(Flag(indexedPreview, "IsLiberationTarget") && Flag(indexedPreview, "IsClaimTarget")
                && Signature(indexedPreview) == Signature(legacyPreview), "The single-target liberation preview preserves its claims and other motives");

            setClients.Invoke(null, new object[] { null });
            _legacy = false;
            AccessTools.Property(typeof(Campaign), "PlayerDefaultFaction").SetValue(campaign, _source);
            Getter(typeof(Clan), "IsUnderMercenaryService", nameof(No));
            Patch(AccessTools.Method(typeof(CampaignTime), "HoursFromNow"), nameof(Time));
            var action = new WarActionFixture(Realms[0], target);
            var playerDecision = new DeclareWarDecision(_source, target);
            var npcDecision = new DeclareWarDecision(royalist, target);
            Type PatchType(string name) => mod.GetType("BellumCivile.Patches." + name, throwOnError: true);
            var ui = AccessTools.Method(PatchType("ForeignPolicyDiplomacyButtonPatch"), "Postfix");
            var nativeUi = AccessTools.Method(typeof(KingdomDiplomacyVM), "GetIsProposingWarEnabledWithReason");
            var decisionAvailability = AccessTools.Method(PatchType("ClientLiberationDecisionAvailabilityPatch"), "Postfix");
            bool ButtonAllows(bool nativeAllows = true)
            {
                object[] args = { nativeUi, action, nativeAllows, new TextObject("Native rule") };
                ui.Invoke(null, args);
                return (bool)args[2];
            }
            bool DecisionAllows(DeclareWarDecision decision, bool nativeAllows = true)
            {
                object[] args = { decision, nativeAllows };
                decisionAvailability.Invoke(null, args);
                return (bool)args[1];
            }
            float Support(DeclareWarDecision decision)
            {
                object[] args = { decision, _source, true, 0f };
                if (!(bool)WarCall(declaration, "TryEvaluateWarSupport", args)) throw new InvalidOperationException("Missing war vote evaluation");
                return (float)args[3];
            }
            float firstFront = Support(playerDecision);
            _fronts = new MBReadOnlyList<IFaction>(new IFaction[] { Realms[9] });
            check(ButtonAllows() && DecisionAllows(playerDecision) && !DecisionAllows(npcDecision),
                "An outmatched player can propose a second front, but an AI clan in the same realm cannot");
            check(!ButtonAllows(nativeAllows: false) && !DecisionAllows(playerDecision, nativeAllows: false),
                "A player-sponsored second war still respects native diplomacy restrictions");
            check(Near(firstFront - 30f - 15f * .35f, Support(playerDecision)) && Support(npcDecision) <= -100f,
                "A risky player proposal gets the council and target penalties instead of the AI veto");

            Getter(typeof(Clan), "Influence", nameof(Influence));
            Patch(AccessTools.Method(typeof(KingdomDecision), "CanMakeDecision"), nameof(Yes));
            Patch(AccessTools.Method(typeof(Kingdom), "AddDecision"), nameof(QueueWar));
            Patch(AccessTools.Method(PatchType("DiplomacyRuntimeCompatibilityHelper"), "ShowUnavailable"), nameof(BlockWar));
            var external = AccessTools.Method(PatchType("DiplomacyDirectWarCompatibilityPatch"), "Prefix");
            _queuedWar = null; _blockedWar = null;
            bool ranExternalAction = (bool)external.Invoke(null, new object[] { action });
            check(!ranExternalAction && _queuedWar is DeclareWarDecision queued && queued.ProposerClan == _source && _blockedWar == null,
                "The Diplomacy compatibility route files an outmatched player proposal as a council decision");

            _fronts = new MBReadOnlyList<IFaction>(new IFaction[] { Realms[9], Realms[10] });
            _queuedWar = null;
            check(!ButtonAllows() && !DecisionAllows(playerDecision) && Support(playerDecision) <= -100f
                && !(bool)external.Invoke(null, new object[] { action }) && _queuedWar == null && _blockedWar != null,
                "A third offensive front is still blocked in both entry points and in council support");

            _fronts = new MBReadOnlyList<IFaction>(Array.Empty<IFaction>());
            records.Clear();
            setClients.Invoke(null, new object[] { clients });
            var addDecision = AccessTools.Method(PatchType("BlockVanillaForeignPolicyDecisionPatch"), "Prefix");
            var applyBallot = AccessTools.Method(PatchType("OwnClientWarElectionPatch"), "Prefix");
            var resultText = AccessTools.Method(PatchType("OwnClientWarElectionResultPatch"), "Prefix");
            check(ButtonAllows() && DecisionAllows(playerDecision)
                && (bool)addDecision.Invoke(null, new object[] { playerDecision }),
                "An otherwise valid target can be proposed before it becomes a client");

            records.Add(new ClientKingdomRecord(target.StringId, Realms[0].StringId, 0, false, 0));
            var rankCandidate = AccessTools.Method(scorer, "ScoreRankedCandidate", new[] { typeof(Clan), typeof(Kingdom) });
            _targetVisits = 0;
            check(rankCandidate.Invoke(service, new object[] { _source, target }) == null && _targetVisits == 0,
                "An own client is filtered out of AI war targets before frontier scoring");
            check(!ButtonAllows() && !DecisionAllows(playerDecision) && !DecisionAllows(npcDecision)
                && !(bool)addDecision.Invoke(null, new object[] { playerDecision })
                && !(bool)addDecision.Invoke(null, new object[] { npcDecision }),
                "Own-client status blocks the player action and both player and NPC admission");
            check(!(bool)external.Invoke(null, new object[] { action }) && _queuedWar == null
                && _blockedWar?.GetID() == "BC_UI_OwnClientWarDisabled", "Diplomacy compatibility gives the same clientage block");

            var pending = new MBList<KingdomDecision> { playerDecision };
            AccessTools.Field(typeof(Kingdom), "_unresolvedDecisions").SetValue(Realms[0], pending);
            AccessTools.Property(typeof(Campaign), "CampaignEventDispatcher").SetValue(campaign, Blank<CampaignEventDispatcher>());
            Patch(AccessTools.Method(typeof(CampaignEventDispatcher), "OnKingdomDecisionCancelled"), nameof(CancelledWar));
            _clientWarCancellations = 0;
            check(!(bool)applyBallot.Invoke(null, new object[] { playerDecision }) && pending.Count == 0
                && !(bool)applyBallot.Invoke(null, new object[] { playerDecision }) && _clientWarCancellations == 1,
                "A stale own-client ballot is removed before the native election charges influence or applies its outcome");
            object[] cancellation = { playerDecision, null };
            check(!(bool)resultText.Invoke(null, cancellation) && ((TextObject)cancellation[1]).GetID() == "BC_OwnClientWarVoteCancelled",
                "The stale ballot shows a clientage cancellation instead of saying war was declared");
            records.Clear();
            check(ButtonAllows() && DecisionAllows(playerDecision) && (bool)applyBallot.Invoke(null, new object[] { playerDecision }),
                "Former clients return to normal war rules");

            var revise = AccessTools.Method(typeof(ClientKingdomBehavior), "AdvanceRuntimeRevision");
            records.Add(new ClientKingdomRecord(target.StringId, Realms[5].StringId, 0, false, 0));
            records.Add(new ClientKingdomRecord(Realms[7].StringId, Realms[5].StringId, 0, false, 0));
            revise.Invoke(clients, null);
            var protectedTarget = WarFrontReadinessService.Assess(Realms[0], target);
            check(protectedTarget.ProposedTargetStrength == 270 && protectedTarget.ClientReinforcements == 170
                && WarFrontReadinessService.Assess(Realms[0], Realms[5]).ProposedTargetStrength == 270
                && WarFrontReadinessService.Assess(Realms[0], Realms[7]).ProposedTargetStrength == 270,
                "A client, sibling client and overlord all expose the same combined military opposition");
            check(WarFrontReadinessService.Assess(Realms[5], target).ProposedTargetStrength == 100
                && WarFrontReadinessService.Assess(target, Realms[5]).ProposedTargetStrength == 170,
                "Punitive expeditions exclude the overlord; liberation counts only the remaining loyal clients");
            check(Near(firstFront - 35f * .35f, Support(playerDecision)),
                "Council support charges the protection penalty once, including any part hidden by the ranking floor or cap");
            _fronts = new MBReadOnlyList<IFaction>(new IFaction[] { target, Realms[5], Realms[7] });
            var combined = WarFrontReadinessService.Assess(Realms[0], Realms[6]);
            check(combined.ExistingForeignWarCount == 1 && combined.ExistingEnemyStrength == 270
                && combined.CombinedOppositionStrength == 370 && !combined.IsThirdOrLaterFront,
                "Three linked enemy stances count as one front without losing or duplicating defensive power");
            _fronts = new MBReadOnlyList<IFaction>(Array.Empty<IFaction>());
            records.Clear();
            revise.Invoke(clients, null);
            check(WarFrontReadinessService.Assess(Realms[0], target).ProposedTargetStrength == 100
                && Near(firstFront, Support(playerDecision)), "Client release immediately clears protection from the vote and target");

            var settings = Activator.CreateInstance(settingsField.FieldType, nonPublic: true);
            settingsField.SetValue(null, settings);
            void Configure(string name, int value) => AccessTools.Property(settings.GetType(), name).SetValue(settings, value);
            int Option(string name) => (int)AccessTools.Property(options, name).GetValue(null);
            const string recovery = "PeacetimeWarEnthusiasmRecoveryPercent", duration = "PostwarReluctanceDays";
            check(Option(recovery) == 100 && Option(duration) == 30, "MCM defaults leave recovery unchanged and apply 30 days of reluctance");
            Configure(recovery, 0); Configure(duration, -1);
            check(Option(recovery) == 25 && Option(duration) == 0, "Out-of-range settings cannot disable all recovery");
            Configure(recovery, 300); Configure(duration, 101);
            check(Option(recovery) == 200 && Option(duration) == 100, "Both live options respect their upper limits");

            float Tick(FactionType bloc, float initial)
            {
                _openingIdeology = bloc;
                will[_source.StringId] = initial;
                WarCall(declaration, "ApplyDailyWarWillDrift", _source);
                return declaration.GetWarWill(_source);
            }
            check(Near(100f, Tick(FactionType.Glory, 99.5f)), "Fast recovery never exceeds 100");
            Configure(recovery, 50);
            check(Near(25.5f, Tick(FactionType.Glory, 25)) && Near(85.45f, Tick(FactionType.Glory, 85))
                && Near(40.2f, Tick(FactionType.Liberty, 40)) && Near(80.4f, Tick(FactionType.Nobility, 80)),
                "The live multiplier applies before and after each soft cap, including a claim target");
            _fronts = new MBReadOnlyList<IFaction>(new IFaction[] { Realms[9] });
            check(Near(79.75f, Tick(FactionType.Glory, 80)) && Near(78.75f, Tick(FactionType.Liberty, 80)),
                "The peacetime setting never scales wartime exhaustion");
            _fronts = new MBReadOnlyList<IFaction>(Array.Empty<IFaction>());
            Configure(recovery, 100); Configure(duration, 30);
            float beforePeace = Support(playerDecision);
            WarCall(declaration, "RecordForeignPeace", Realms[0], _day);
            check(ButtonAllows() && DecisionAllows(playerDecision) && Near(beforePeace - 30, Support(playerDecision))
                && Near(beforePeace - 30, Support(npcDecision)) && declaration.GetWarWill(_source) == 78.75f,
                "Reluctance changes both ballots without vetoing a player proposal or spending enthusiasm");
            will[royalist.StringId] = 100f;
            object[] proposal = { royalist, null, null };
            _targetVisits = 0;
            check(!(bool)WarCall(declaration, "TryCreateWarDecision", proposal)
                && ((string)proposal[2]).StartsWith("war will too low") && _targetVisits == 0,
                "Even a fully enthusiastic AI proposer waits before ranking targets");
            string diagnostics = declaration.BuildKingdomDebugReport(Realms[0]);
            check(diagnostics.Contains("days_to_enthusiasm_threshold~5") && declaration.GetWarWill(royalist) == 100,
                "The forecast incorporates expiring reluctance without advancing the campaign");
            float Effective() => (float)WarCall(declaration, "OffensiveWarWill", royalist);
            _day += 5;
            check(Effective() == 75f, "A fully enthusiastic clan meets the ordinary threshold after five days");
            Configure(duration, 60);
            check(Effective() == 72.5f, "Longer timers stretch the thirty-point penalty without increasing its strength");
            Configure(duration, 10);
            check(Effective() == 95f, "Shorter timers decay one point per day");
            Configure(duration, 0);
            check(Effective() == 100f && Near(beforePeace, Support(playerDecision)), "Zero removes all postwar reluctance immediately");
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
            settingsField.SetValue(null, originalSettings);
            setTitles.Invoke(null, new object[] { previousTitles });
            setClients.Invoke(null, new object[] { previousClients });
            setCampaign.Invoke(null, new object[] { previousCampaign });
            Realms.Clear(); Homes.Clear(); Rulers.Clear(); Houses.Clear();
            _titles = null; _allTitles = null; _source = null; _leader = null; _legacy = false;
            _fronts = null; _queuedWar = null; _blockedWar = null;
        }
    }
}
