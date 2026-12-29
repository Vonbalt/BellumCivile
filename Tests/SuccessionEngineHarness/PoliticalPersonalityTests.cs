using System;
using BellumCivile;
using BellumCivile.WarPeace;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Linq;
using System.Reflection;
using TaleWorlds.SaveSystem;

internal static class PoliticalPersonalityTests
{
    private static class Provider
    {
        internal static bool Ready;
        internal static string[] Traits;
        internal static int Reads, IdentityReads;
        internal static string HeroFaith;
        internal static bool Recognized;
        internal static Func<string, string> Effects;
        internal static int Meetings;
        public static bool RegisterEffects(string mod, Func<string, string> describe) { Effects = describe; return true; }
        public static bool UnregisterEffects(string mod) { Effects = null; return true; }
        public static bool Together(string hero, string occasion, float weight) { Meetings++; return true; }
        public static bool IsKnown(string id, string trait) => trait == "loyal";
        public static bool IsActive() => Ready;
        public static IReadOnlyList<string> View(string id) { Reads++; return Traits; }
        internal static string Unreadable;
        public static string HeroFaithId(string id)
        {
            IdentityReads++;
            if (id == Unreadable) throw new InvalidOperationException("Hero unavailable");
            return HeroFaith;
        }
        public static string[] FaithInfo(string id) => new[] { id, "Test faith" };
        public static string Devotion(string id) => "devout";
        internal static string ConversionCheck, Response;
        internal static int Requests, SiteReads;
        public static string[] Invocation(string id) => new[] { "a", "", "the Four", "By the Four", "1" };
        public static string CanConvertHero(string id, string faith, string source) => ConversionCheck;
        public static string TryConvertHero(string id, string faith, string source, string why)
        {
            Requests++;
            return Response;
        }
        public static string[] HolySiteFaiths(string id) { SiteReads++; return new[] { "a", "b" }; }
        public static event Action<string, string, string, string, string> HolySiteChanged;
        internal static void NewSite() => HolySiteChanged?.Invoke("seat", "Seat", "a", "arose", "");
        internal static int Registrations, Blessings;
        internal static Func<string, string[]> Pull;
        public static bool RegisterPull(string key, Func<string, string[]> get)
        {
            Registrations++;
            Pull = get;
            return true;
        }
        public static bool UnregisterPull(string key) { Pull = null; return true; }
        public static bool AddDevotion(string id, int points, string why) { Blessings += points; return true; }
        public static bool InCommunion(string a, string b) => a + b == "ab";
        public static bool FaithsAtOdds(string a, string b) => a + b == "ac" && !Recognized;
        public static string[] HeresyOf(string id) => id == "c" ? new[] { "a", "" } : null;
        public static event Action<string, string, bool> Changed;
        public static event Action<string, string, string> HeroFaithChanged;
        public static event Action<string, string, string> DevotionChanged;
        public static event Action<string, string, string, string> PlayerFaithChanged;
        internal static void Update() => Changed?.Invoke("hero", "loyal", true);
        internal static void Convert(bool player)
        {
            if (player) PlayerFaithChanged?.Invoke("hero", "b", "c", "chosen");
            else HeroFaithChanged?.Invoke("hero", "a", "b");
        }
        internal static bool Detached => Changed == null && HeroFaithChanged == null && PlayerFaithChanged == null
            && HolySiteChanged == null && DevotionChanged == null;
    }

    private static void Tradition(Action<bool, string> check)
    {
        var slots = typeof(FactionObject).GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
            .SelectMany(field => field.GetCustomAttributesData().Where(a => a.AttributeType == typeof(SaveableFieldAttribute))
                .Select(a => new { field.Name, Id = Convert.ToInt32(a.ConstructorArguments[0].Value) }))
            .ToDictionary(field => field.Name, field => field.Id);
        check(slots.Values.Distinct().Count() == slots.Count, "Unique save IDs across all partial FactionObject definitions");
        check(slots["_crownClaimTitleId"] == 39 && slots["_crownClaimant"] == 40 && slots["_crownClaimLastLoyalistStrongholdId"] == 46
            && slots["_traditionFaith"] == 47 && slots["_faithProvider"] == 48, "Tradition appends fields after the original Crown claims");
        check(slots["_singleHouseTerms"] == 49, "Court isolation counter appends a new field without reusing old save IDs");

        var faction = (FactionObject)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(FactionObject));
        var type = typeof(FactionObject).GetField("_type", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        type.SetValue(faction, FactionType.Tradition);
        check((int)FactionType.Tradition == 9 && (int)FactionType.CrownTitleClaim == 8 && (int)FactionType.Royalists == 4
            && faction.IsIdeology, "Saved Tradition is always a court faction, even without the provider");
        faction.NormalizeCourtFactionLegacyState();
        check(faction.Type == FactionType.Tradition, "Legacy royalist migration does not change Tradition");
        check(slots["_holyRespectUntil"] == 52 && slots["_holyProfanedUntil"] == 55, "Sacred sites append new save slots");
        faction.SacredDeed("respect", 10);
        faction.SacredDeed("sack", 10);
        check(faction.SacredFavor(39) == 5 && faction.SacredFavor(40) == 0 &&
            faction.SacredOffense(69) == -10 && faction.SacredOffense(70) == 0, "Respect and plunder have distinct lifetimes");
        faction.SacredDeed("restored", 70);
        faction.SacredDeed("respect", 120);
        faction.SacredDeed("profane", 70);
        faction.SacredDeed("sack", 120);
        check(faction.SacredFavor(129) == 10 && faction.SacredFavor(130) == 5 &&
            faction.SacredOffense(153) == -20 && faction.SacredOffense(154) == -10, "The strongest deed on each side counts once");
        typeof(FactionObject).GetField("_faithProvider", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(faction, CalradiaPolitics.FaithApi);
        typeof(FactionObject).GetField("_traditionFaith", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(faction, "a");
        faction.ReviewTraditionFaith(new[] { "b", "b", "b" });
        check(faction.TraditionFaith == "b" && faction.SacredFavor(121) == 0 && faction.SacredOffense(121) == 0,
            "New court faith does not inherit another faith's grievances");
        check(SacredInterest.Weight(true, false, false, false) == 5 && SacredInterest.Weight(true, true, false, false) == 8
            && SacredInterest.Weight(true, true, true, true) == 15 && SacredInterest.Weight(false, true, true, true) == 5
            && SacredInterest.Weight(false, true, true, false) == 0, "A sacred interest is specific to the faith and capped");
        type.SetValue(faction, FactionType.CrownTitleClaim);
        check(!faction.IsIdeology, "Crown title rebels are still armed factions");

        string Review(params string[] houses) => TraditionRules.TermFaith("a", houses);
        check(Review("b", "b", "a") == "b" && Review("c", "c") == "c", "Two or more houses can carry a majority");
        check(Review("b") == "a" && Review("b", "b", "a", "a") == "a", "A solitary conversion or a tie cannot change the faith");
        check(Review("a", "b", "b", "c", "c") == "a" && Review("b", "b", "", null) == "a",
            "Different creeds cannot combine and missing identities still count in the denominator");
        check(!CrownFavorSelectionRules.CanSelect(true, true, CrownFavorSelectionRules.SpentWithoutFaction, 30, 1)
            && CrownFavorSelectionRules.CanSelect(true, true, -1, 35, 31), "No second favor before the next term");
        check(TraditionRules.Standing(1, true, FaithAffinity.Same) == 4
            && TraditionRules.Standing(3, false, FaithAffinity.Hostile) == 1
            && TraditionRules.Standing(0, false, FaithAffinity.Unknown) == 0,
            "Rank is capped, culture and faith sway rather than veto affiliation");
        check(TraditionRules.RulerFaith(FaithAffinity.Different) == -8 && TraditionRules.RulerFaith(FaithAffinity.Same) == 8
            && TraditionRules.RulerFaith(FaithAffinity.Communion) == 3 && TraditionRules.RulerFaith(FaithAffinity.Unknown) == 0,
            "The Crown's creed affects approval independently of affiliation");
        check(TraditionRules.Affiliation(1, 1, 1, "devout", 3) == 18
            && TraditionRules.Affiliation(0, 0, 0, "sceptical", 0) == -6
            && TraditionRules.Affiliation(0, 0, 0, "", 0) == 0, "Devotion and observance without training normalization");
        check(TraditionRules.RulerDevotion(FaithAffinity.Same, "devout", true) == -10
            && TraditionRules.RulerDevotion(FaithAffinity.Same, "practising", false) == 2
            && TraditionRules.RulerDevotion(FaithAffinity.Different, "devout", false) == 0,
            "A foreign faith does not give a devotion bonus; excommunication replaces it");
        check(TraditionRules.WarPreference(FaithAffinity.Same, true) == -8
            && TraditionRules.WarPreference(FaithAffinity.Hostile, false) == 8
            && TraditionRules.WarPreference(FaithAffinity.Different, null) == 0, "War preferences respect culture and faith");
        check(TraditionRules.OffensiveMomentum(FaithAffinity.Same) == .5f
            && TraditionRules.OffensiveMomentum(FaithAffinity.Communion) == .75f
            && TraditionRules.OffensiveMomentum(FaithAffinity.Different) == 1f
            && TraditionRules.OffensiveMomentum(FaithAffinity.Hostile) == 1.5f, "Offensive momentum preserves settings and trait scaling");
        check(Math.Abs(TraditionRules.DailyWarStep(FaithAffinity.Same, true) + 1.15f) < .001f
            && Math.Abs(TraditionRules.DailyWarStep(FaithAffinity.Hostile, false) + .25f) < .001f
            && TraditionRules.DailyWarStep(FaithAffinity.Unknown, null) == -.65f, "Wartime enthusiasm by faith and culture");
        check(TraditionRules.PeaceWeight(FaithAffinity.Same, true) == 2d
            && TraditionRules.PeaceWeight(FaithAffinity.Same, false) == 1.5d
            && TraditionRules.PeaceWeight(FaithAffinity.Hostile, true) == 1d, "Prolonged wars against fellow believers weigh more");

        Provider.Ready = false;
        using (var api = new CalradiaPolitics(null, typeof(Provider), null))
        {
            check(!api.FaithInactive, "Do not dissolve a saved faction while the provider starts");
            api.Refresh(hourly: false);
            for (int i = 0; i < 23; i++) api.Refresh();
            check(!api.FaithInactive, "Launch readiness probes do not count against the 24 campaign hours");
            api.Refresh();
            check(api.FaithInactive, "Persistent provider inactivity can retire a faction");
            Provider.Ready = true;
            api.Refresh();
            check(!api.FaithInactive && api.FaithName("a") == "Test faith", "Recovered provider supplies a display name");
            check(api.Compare("a", "b") == FaithAffinity.Communion
                && TraditionRules.RulerFaith(api.Compare("a", "c")) == -15,
                "A converted ruler can disagree with the original faith");
        }
    }

    private static void Chaplain(Action<bool, string> check)
    {
        var seat = Chaplaincy.Seat;
        bool IsAdvisor() => !Chaplaincy.Enabled
            && PrivyCouncilAssignmentRegistry.GetDefaultAssignment(seat).Id == "second_advisor_none"
            && PrivyCouncilAssignmentRegistry.GetAssignment(Chaplaincy.Concord) == null
            && PrivyCouncilAssignmentRegistry.GetAssignments(seat).All(d => !Chaplaincy.IsDuty(d.Id));
        check(IsAdvisor() && (int)seat == 5 && Enum.GetValues(typeof(PrivyCouncilOffice)).Length == 6,
            "No religion provider: ordinary sixth seat, no new saved enum value");
        check(Chaplaincy.Qualified("a", "a", "practising", false) == true
            && Chaplaincy.Qualified("a", "a", "devout", false) == true
            && Chaplaincy.Qualified("a", "b", "devout", false) == false
            && Chaplaincy.Qualified("a", "a", "lukewarm", false) == false
            && Chaplaincy.Qualified("a", "a", "devout", true) == false
            && Chaplaincy.Qualified("", "a", "devout", false) == null,
            "Chaplain must share Crown faith and practise it; missing information is not grounds for dismissal");
        check(Chaplaincy.PullWeight(50) == 5 && Chaplaincy.PullWeight(120) == 10
            && Chaplaincy.Relief(DynamicRelationBaselineHelper.FaithOpinion(FaithAffinity.Hostile, null), Chaplaincy.ConcordRate(50)) == 5
            && Chaplaincy.Relief(DynamicRelationBaselineHelper.FaithOpinion(FaithAffinity.Different, null), Chaplaincy.ConcordRate(100)) == 4
            && Chaplaincy.Relief(DynamicRelationBaselineHelper.FaithOpinion(FaithAffinity.Same, null), Chaplaincy.ConcordRate(100)) == 0,
            "Chaplain influence is capped; concord softens only negative religious opinions");
        Provider.Ready = true;
        Provider.Registrations = Provider.Blessings = 0;
        try
        {
            using (var api = new CalradiaPolitics(null, typeof(Provider), null))
            {
                Chaplaincy.Sync(api);
                Chaplaincy.Sync(api);
                check(Chaplaincy.Enabled && Provider.Registrations == 1 && Provider.Pull("missing") == null,
                    "Register the settlement callback once; unknown settlements receive nothing");
                var duties = PrivyCouncilAssignmentRegistry.GetAssignments(seat);
                check(PrivyCouncilAssignmentRegistry.GetAssignment("second_advisor_counsel_crown") == null
                    && PrivyCouncilAssignmentRegistry.GetDefaultAssignment(seat).Id == "chaplain_none"
                    && duties.Count == 4 && duties.All(d => Chaplaincy.IsDuty(d.Id)),
                    "Only the Chaplain's assignments are available on the reused seat");
                var petitions = duties.Skip(1).SelectMany(d => CouncilIncidentRegistry.GetEligibleDefinitions(seat, d.Id)).ToList();
                check(petitions.Select(p => p.Id).Distinct().Count() == 9 && duties.Skip(1).All(d =>
                    petitions.Count(p => p.AssignmentId == d.Id) == 3 && petitions.Any(p => p.Id == d.Id + "_petition")),
                    "Each duty draws three distinct petitions, retaining the original saved event");
                check(Chaplaincy.PullWeight(100, 2f) == 20 && Chaplaincy.ConcordRate(100, 2f) == 1f,
                    "Incidents modify the trained Chaplain's benefit without reversing a religious penalty");
                api.StrengthenDevotion("hero");
                Provider.Ready = false;
                api.Refresh();
                Chaplaincy.Sync(api);
                api.StrengthenDevotion("hero");
                check(Chaplaincy.Enabled && Provider.Blessings == 1, "Brief provider outage suspends effects without swapping offices");
                for (int i = 1; i < 24; i++) api.Refresh();
                Chaplaincy.Sync(api);
                check(IsAdvisor(), "Long outage restores ordinary Advisor assignments");
                Provider.Ready = true;
                api.Refresh();
                Chaplaincy.Sync(api);
                check(Chaplaincy.Enabled && Provider.Registrations == 1, "Recovery reuses the existing callback");
            }
            check(Provider.Pull == null && Provider.Detached, "Unregister the settlement callback on campaign exit");
        }
        finally { Chaplaincy.Clear(); }
    }

    private static void OptionalMods(Action<bool, string> check)
    {
        check(PoliticalTraits.Read(new[] { "schemer", "unused" }).Equals(default(PoliticalTraits)),
            "Hidden and unknown traits have no effect");
        var first = PoliticalTraits.Read(new[] { "AMBITIOUS", "loyal", "adventurous", "paranoid", "vengeful",
            "stubborn", "manipulator", "raider", "pilgrim", "zealous", "excommunicated" });
        check(first.RevoltIntent == -8 && first.NewClaim == 6 && first.DepartureFactor == 1.1f
            && first.Detection == .04f && first.Sponsorship == .05f && first.ChangeVote == -5
            && first.PlunderWeight(20) == 25 && first.PlunderWeight(0) == 0 && first.Observance == 3
            && first.Excommunicated, "Political tendencies and faith flags are independent and capped");
        var second = PoliticalTraits.Read(new[] { "disloyal", "content", "homebody", "trusting", "forgiving", "fickle", "peaceable" });
        check(second.RevoltIntent == 8 && second.NewClaim == -6 && second.DepartureFactor == .9f
            && second.Detection == -.04f && second.ChangeVote == 5 && second.PlunderWeight(45) == 0,
            "Opposing tendencies affect only the intended decisions");
        check(first.Confiscation(.2f, false) == .2f && first.Confiscation(.2f, true) > .23f
            && second.Confiscation(.2f, true) < .17f && first.Confiscation(0, true) == 0,
            "A personal wrong changes conditional confiscation, not disabled outcomes");

        var dirty = new List<string>();
        Provider.Ready = false;
        Provider.Reads = 0;
        using (var api = new CalradiaPolitics(typeof(Provider), typeof(Provider), dirty.Add))
        {
            check(!api.HasTraits && !api.HasFaith && api.Compare("a", "a") == FaithAffinity.Unknown,
                "Installed but inactive providers are neutral");
            Provider.Ready = true;
            api.Refresh();
            Provider.Traits = new[] { "loyal" };
            check(api.Traits("hero", 1).Fidelity == 2 && api.Traits("hero", 1).Fidelity == 2 && Provider.Reads == 1,
                "Lazy materialization only once per hero and day");
            Provider.Traits = new[] { "disloyal" };
            Provider.Update();
            check(api.Traits("hero", 1).Fidelity == -2 && Provider.Reads == 2, "Trait event invalidates only the hero");
            check(!api.Known("hero", "disloyal") && api.Known("hero", "loyal") && api.Traits("hero", 1).RevoltIntent == 8,
                "A false reputation never replaces the real personality");
            api.Parley("hero");
            check(Provider.Meetings == 1 && Provider.Effects != null && Provider.Effects("unused") == "", "Optional discoveries and effect annotations");
            Provider.Traits = new string[0];
            check(api.Traits("hero", 2).Fidelity == 0, "Silent changes refreshed on next evaluation day");
            check(Task.Run(() => api.Traits("worker", 2).Fidelity == 0 && !api.HasFaith).Result && Provider.Reads == 3,
                "Worker reads never invoke campaign providers");
            check(api.Compare("", "") == FaithAffinity.Unknown && api.Compare("a", "a") == FaithAffinity.Same
                && api.Compare("a", "b") == FaithAffinity.Communion && api.Compare("a", "c") == FaithAffinity.Hostile
                && api.Compare("a", "d") == FaithAffinity.Different, "Five faith outcomes");
            Provider.HeroFaith = "a";
            check(api.ReligiousDispute("a", "c") == WarTargetMotiveType.WarAgainstHeresy &&
                api.ReligiousDispute("a", "d") == null && api.ReligiousDispute("a", "b") == null
                && api.ReligiousDispute("a", "") == null, "Only an active schism, not a different or unknown faith, justifies war");
            check(SacredInterest.DisputeWeight(WarTargetMotiveType.WarAgainstHeresy, true, true, true) == 20
                && SacredInterest.DisputeWeight(WarTargetMotiveType.ReligiousEnmity, true, true, true) == 15
                && SacredInterest.DisputeWeight(null, true, true, true) == 0, "Religious motives have independent ceilings");
            int Opinion() => DynamicRelationBaselineHelper.FaithOpinion(api.Compare("a", api.Faith("hero")), null);
            check(Opinion() == 10 && DynamicRelationBaselineHelper.FaithOpinion(FaithAffinity.Different, null) == -5
                && DynamicRelationBaselineHelper.FaithOpinion(FaithAffinity.Unknown, null) == 0, "Known and unknown starting faith");
            dirty.Clear();
            Provider.Convert(false);
            check(Opinion() == 5, "NPC conversion replaces shared faith with communion");
            Provider.Convert(true);
            check(Opinion() == -10 && dirty.Count == 2, "Player conversion replaces previous bonus with hostility");
            api.Refresh();
            check(api.Faith("hero") == "a" && dirty.Count == 3, "Bounded silent identity refresh");
            Provider.Recognized = true;
            check(api.ReligiousDispute("a", "c") == null, "Permanent ancestry alone cannot sustain a recognized schism");
            dirty.Clear();
            for (int hour = 0; hour < 48; hour++) api.Refresh();
            check(dirty.Count == 1 && dirty[0] == null && api.Compare("a", "c") == FaithAffinity.Different,
                "Recognition without conversion refreshes relations once");
            Provider.Recognized = false;
            check(api.Worshippers("seat").Length == 2 && api.Worshippers("seat")[1] == "b" && Provider.SiteReads == 1,
                "A shared site is read only once");
            Provider.NewSite();
            check(api.Worshippers("seat").Length == 2 && Provider.SiteReads == 2, "An emerging site invalidates its own entry");
            check(api.Divinity("hero", "a") == "the Four" && api.Divinity("hero", "b") == null,
                "Prayer uses the speaker's faith, never a different court faith");
            Provider.Response = "converted";
            foreach (string block in new[] { null, "ok:0", "ok:NaN", "ok:2", "refused:kingdom_cap", "refused:veto:quest", "refused:too_soon" })
            {
                Provider.ConversionCheck = block;
                check(api.Invite("hero", "a", "b", "test") == InvitationResult.Unavailable && Provider.Requests == 0,
                    "Conversion restrictions honored: " + block);
            }
            Provider.ConversionCheck = "ok:0.5";
            check(!Task.Run(() => api.CanInvite("hero", "b") || api.HasSites).Result &&
                api.Invite("hero", "c", "b", "test") == InvitationResult.Unavailable && Provider.Requests == 0,
                "No off-thread or stale-faith invitation");
            Provider.Response = "refused:devotion";
            check(api.Invite("hero", "a", "b", "test") == InvitationResult.Declined && api.Faith("hero") == "a",
                "The provider may decline a valid request");
            Provider.Response = "converted";
            check(api.Invite("hero", "a", "b", "test") == InvitationResult.Converted && api.Faith("hero") == "b" && Provider.Requests == 2,
                "Only successful conversions update the cached identity");
        }
        check(Provider.Detached && Provider.Effects == null, "Listeners and effects detached when leaving campaign");
        using (var missing = new CalradiaPolitics(null, null, null))
            check(!missing.HasTraits && !missing.HasFaith && missing.Traits("hero", 1).RevoltIntent == 0
                && missing.Faith("hero") == "" && missing.Divinity("hero") == null && !missing.HasSites && !missing.HasInvitations,
                "Missing providers leave all adjustments neutral");
        using (var bulk = new CalradiaPolitics(null, typeof(Provider), null))
        {
            Provider.IdentityReads = 0;
            for (int i = 0; i < 2400; i++) bulk.Faith("lord" + (i % 1200));
            check(Provider.IdentityReads == 1200, "Repeated pair comparisons reuse hero identities");
            bulk.Refresh();
            check(Provider.IdentityReads == 1212, "1,200 cached identities still cost at most 12 refreshes per hour");
            for (int hour = 0; hour < 900; hour++) bulk.Refresh();
            int idle = Provider.IdentityReads;
            bulk.Refresh();
            check(Provider.IdentityReads == idle, "Unused identities age out of the refresh queue");
        }
        using (var traits = new CalradiaPolitics(typeof(Provider), null, null))
        using (var faith = new CalradiaPolitics(null, typeof(Provider), null))
        {
            check(!traits.HasFaith && traits.HasTraits && faith.HasFaith && !faith.HasTraits, "Independent providers");
            Provider.HeroFaith = "a";
            faith.Faith("missing");
            faith.Faith("other");
            Provider.HeroFaith = "b";
            Provider.Unreadable = "missing";
            faith.Refresh();
            check(faith.HasFaith && faith.Faith("missing") == "a" && faith.Faith("other") == "b",
                "A broken hero lookup does not disable other faiths or discard the last known identity");
            Provider.Unreadable = null;
            faith.Refresh();
            check(faith.Faith("missing") == "b", "A failed hero lookup is retried within the normal refresh budget");
        }
    }

    private static void ExpandedPreferences(Action<bool, string> check)
    {
        PoliticalTraits Profile(params string[] names) => PoliticalTraits.Read(names);
        foreach (var priest in new[] { ("crusader","four"), ("vindicator","three"), ("justiciar","heavens"),
            ("mist_weaver","old_ways"), ("alp_eren","eternal_sky"), ("water_dervish","wells_stars"),
            ("vodarsworn","thunder_root"), ("galdr_singer","north") })
            check(Profile(priest.Item1).AppointmentMerit(Chaplaincy.Seat, true, priest.Item2) == 5 &&
                Profile(priest.Item1).AppointmentMerit(Chaplaincy.Seat, true, "other") == 0 &&
                Profile(priest.Item1).AppointmentMerit(Chaplaincy.Seat, false, priest.Item2) == 0 &&
                Profile(priest.Item1, "zealous").AppointmentMerit(Chaplaincy.Seat, true, priest.Item2) == 5,
                "Non-stacking preacher merit: " + priest.Item1);
        var dove = Profile("pacifist", "gentle", "wild");
        var hawk = Profile("bellicose", "violent", "civilized");
        check(dove.ExchangeSupport == 9 && dove.RoyalPeace == 8 && hawk.PunitiveSupport == 9 &&
            dove.RaidPreference == 0 && hawk.RaidPreference == 0, "New personalities do not duplicate external war votes");
        check(dove.WarAlignment(FactionType.Liberty) == 5 && hawk.WarAlignment(FactionType.Glory) == 5 &&
            hawk.CustomAlignment(FactionType.Nobility) == 3 && dove.CustomAlignment(FactionType.Liberty) == 3,
            "Optional personalities pull toward distinct courts");
        check(dove.Judgment(.5f) < .5f && hawk.Judgment(.5f) > .5f && hawk.Judgment(0) == 0 && dove.Judgment(1) == 1,
            "Personal judgment cannot undo fixed outcomes");
        check(dove.DefianceThreshold == .05f && hawk.DefianceThreshold == -.05f &&
            Profile("gentle", "violent").DefianceThreshold == 0, "Defiance adjusts the power required, not its outcome");
        var ambitious = Profile("ambitious", "vengeful", "zealous", "raider");
        var content = Profile("content", "forgiving", "pilgrim", "peaceable");
        var neutral = Profile("unmapped");
        check(ambitious.WouldContestRival(true, false, false)
            && !ambitious.WouldContestRival(false, false, false)
            && !ambitious.WouldContestRival(true, true, false)
            && !ambitious.WouldContestRival(true, false, true)
            && !content.WouldContestRival(true, false, false), "Only a weak rival without kinship or recognition invites a competing bid");

        double Loyalty(int honor, int mercy, PoliticalTraits traits) => HereditaryLoyaltyRules.Assess(
            honor, mercy, false, false, 0, 0, 0, false, false, false, 0, 0, 0, traits.SuccessionLoyalty).Raw;
        check(Loyalty(0, 0, ambitious) == Loyalty(0, 0, neutral) - 10
            && Loyalty(0, 0, content) == Loyalty(0, 0, neutral) + 10
            && Loyalty(-2, -2, ambitious) == Loyalty(-2, -2, neutral)
            && Loyalty(2, 2, content) == Loyalty(2, 2, neutral), "Ambition and contentment share the hereditary personality cap");
        double Acceptance(bool winning, PoliticalTraits traits) => ElectiveAcceptanceRules.Assess(
            winning, 0, 0, 0, 0, 50, 0, 1, 1, 1, ambition: traits.SuccessionLoyalty).Total;
        check(Acceptance(true, ambitious) == 100 && Acceptance(false, ambitious) == 40
            && Acceptance(false, content) == 60 && Acceptance(false, neutral) == 50, "Only losing candidates weigh ambition in accepting defeat");
        var slots = typeof(ElectiveContestCandidate).GetFields()
            .SelectMany(f => f.GetCustomAttributesData().Where(a => a.AttributeType == typeof(SaveableFieldAttribute))
                .Select(a => new { f.Name, Id = Convert.ToInt32(a.ConstructorArguments[0].Value) }))
            .ToDictionary(f => f.Id, f => f.Name);
        check(slots[27] == nameof(ElectiveContestCandidate.Ambition) && new ElectiveContestCandidate().Ambition == 0,
            "Contest snapshots append a unique, neutral ambition field");

        check(ambitious.FeudDisposition(-30, false) == 0 && ambitious.FeudDisposition(-31, false) == 1
            && content.FeudDisposition(-31, false) == -1 && content.FeudDisposition(40, false) == 0
            && content.FeudDisposition(40, true) == -1 && ambitious.FeudDisposition(-90, true) == 1
            && neutral.FeudDisposition(-90, true) == 0, "Personal loss or severe hostility opens one feud adjustment, never two");

        check(ambitious.RaidPreference == 5 && content.RaidPreference == -5 && neutral.RaidPreference == 0,
            "Raider and Peaceable have opposite views of ordinary war");
        check(ambitious.ReligiousWarPreference(FaithAffinity.Same) == -5
            && ambitious.ReligiousWarPreference(FaithAffinity.Hostile) == 5
            && ambitious.ReligiousWarPreference(FaithAffinity.Different) == 0
            && ambitious.ReligiousWarPreference(FaithAffinity.Unknown) == 0
            && content.ReligiousWarPreference(FaithAffinity.Same) == -3
            && content.ReligiousWarPreference(FaithAffinity.Communion) == -3
            && content.ReligiousWarPreference(FaithAffinity.Hostile) == 0, "Religious preferences distinguish communion, hostility and mere difference");
        check(TraditionRules.WarPreference(FaithAffinity.Hostile, false, 5) == 10
            && TraditionRules.WarPreference(FaithAffinity.Same, true, -5) == -10
            && TraditionRules.WarPreference(FaithAffinity.Hostile, false) == 8
            && TraditionRules.WarPreference(FaithAffinity.Hostile, null, -5) == 1, "Faith caps at eight before culture, even when lord and faction disagree");
        WarScoreRecord War(WarScoreConflictType kind) => new WarScoreRecord("a-b", "a", "b", 1, null, kind);
        var punitive = War(WarScoreConflictType.ForeignWar);
        var liberation = War(WarScoreConflictType.ForeignWar);
        punitive.RecordClientWar("a", "b", true);
        liberation.RecordClientWar("b", "a", false);
        check(War(WarScoreConflictType.ForeignWar).IsOrdinaryForeignWar && !punitive.IsOrdinaryForeignWar
            && !liberation.IsOrdinaryForeignWar && !War(WarScoreConflictType.CivilWar).IsOrdinaryForeignWar
            && !War(WarScoreConflictType.ClaimFeud).IsOrdinaryForeignWar, "Client wars and internal conflicts stay out of ordinary war preferences");

        check(ambitious.MarriageClaimInterest == .2f && content.MarriageClaimInterest == -.2f
            && neutral.MarriageClaimInterest == 0, "Prospective claims matter more to ambitious houses");
        check(ambitious.MarriageFaith(FaithAffinity.Hostile) == -10 && ambitious.MarriageFaith(FaithAffinity.Same) == 5
            && ambitious.MarriageFaith(FaithAffinity.Communion) == 0 && ambitious.MarriageFaith(FaithAffinity.Different) == 0
            && ambitious.MarriageFaith(FaithAffinity.Unknown) == 0 && content.MarriageFaith(FaithAffinity.Hostile) == 0,
            "Only zealous heads score a match by shared or explicitly hostile faith");

        var cabinet = Profile("professional_commander", "sociable", "wise_governor", "able_governor", "manipulator", "scholar");
        check(cabinet.AppointmentMerit(PrivyCouncilOffice.Marshal, false) == 5
            && cabinet.AppointmentMerit(PrivyCouncilOffice.Chancellor, false) == 3
            && cabinet.AppointmentMerit(PrivyCouncilOffice.Seneschal, false) == 5
            && cabinet.AppointmentMerit(PrivyCouncilOffice.Spymaster, false) == 5
            && cabinet.AppointmentMerit(PrivyCouncilOffice.FirstAdvisor, false) == 5
            && cabinet.AppointmentMerit(PrivyCouncilOffice.SecondAdvisor, false) == 5,
            "Council merit uses the relevant specialty and the highest governor grade");
        check(cabinet.AppointmentMerit(PrivyCouncilOffice.SecondAdvisor, true) == 0
            && ambitious.AppointmentMerit(PrivyCouncilOffice.SecondAdvisor, true) == 5
            && content.AppointmentMerit(PrivyCouncilOffice.SecondAdvisor, true) == 3
            && content.AppointmentMerit(PrivyCouncilOffice.SecondAdvisor, false) == 0, "Chaplain rewards observance instead of scholarship");
        check(Profile("beloved_governor", "diligent", "wise_governor").AppointmentMerit(PrivyCouncilOffice.Seneschal, false) == 8
            && Profile("lazy").AppointmentMerit(PrivyCouncilOffice.Marshal, false) == -3
            && Profile("diligent", "lazy").AppointmentMerit(PrivyCouncilOffice.Marshal, false) == 0
            && neutral.AppointmentMerit(PrivyCouncilOffice.SecondAdvisor, true) == 0, "Appointment merit is bounded and neutral without applicable traits");
    }

    internal static void Run(Action<bool, string> check)
    {
        OptionalMods(check);
        ExpandedPreferences(check);
        Tradition(check);
        Chaplain(check);
        int profiles = 0;
        for (int h = -2; h <= 2; h++)
        for (int m = -2; m <= 2; m++)
        for (int c = -2; c <= 2; c++)
        for (int v = -2; v <= 2; v++)
        for (int g = -2; g <= 2; g++)
        {
            var succession = PoliticalPersonality.Succession(h, m);
            var expected = h * 10 + m * 5;
            if (succession.Honor != h * 10 || succession.Mercy != m * 5
                || succession.Cap != Math.Max(-25, Math.Min(25, expected)) - expected)
                throw new Exception("Succession components changed");
            foreach (float chance in new[] { 0f, .1f, .2f, .95f, 1f })
            {
                var tribunal = PoliticalPersonality.Tribunal(m, g, chance, chance);
                if (tribunal.Execution != Math.Max(0, Math.Min(1, chance - m * .05f))
                    || tribunal.Confiscation != Math.Max(0, Math.Min(1, chance - g * .05f)))
                    throw new Exception("Tribunal probabilities changed");
            }
            if (PoliticalPersonality.RevoltThreshold(c, v) != Math.Max(.4f, .8f + c * .1f - v * .1f))
                throw new Exception("Revolt threshold changed");
            double Original(double value) => value - h * (h > 0 ? 25 : 20) - m * (m > 0 ? 15 : 10)
                - g * (g > 0 ? 10 : 20) + c * (c > 0 ? 10 : 5);
            foreach (int relation in new[] { -120, -59, 0, 73, 120 })
            {
                int r = Math.Max(-100, Math.Min(100, relation));
                if (CourtMandateRules.Openness(30, relation, h, m, g, c) != Original(50 + r * .4 - 7.5)
                    || ElectionLobbyingRules.Openness(relation, 30, h, m, g, c) != Original(50 + (double)r * .4f - 7.5))
                    throw new Exception("Openness changed");
                double factor = Math.Max(.25, Math.Min(2, 1 - r * .003 + h * .25 - g * .1));
                if (CourtMandateRules.Price(30, relation, h, g) != (int)(100000 * factor)
                    || ElectionLobbyingRules.Price(10, 50, relation, h, g) != (int)Math.Round(200000 * factor))
                    throw new Exception("Price rounding changed");
            }
            profiles++;
        }
        check(profiles == 3125, "Vanilla tribunal, succession, revolt and lobbying parity across 3,125 personalities");
        check(PoliticalPersonality.RevoltThreshold(-4, 6) == PoliticalPersonality.RevoltThreshold(-2, 2)
            && PoliticalPersonality.Succession(3, -3).Honor == 20, "Values beyond the normal trait range stay capped");
    }
}
