using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Xml;
using BellumCivile;
using BellumCivile.Behaviors;
using BellumCivile.Patches;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Conversation;
using static BellumCivile.Behaviors.CompanionLoyaltyBehavior;

internal static partial class CompanionLoyaltyTests
{
    private sealed class SavedCompany : IDataStore
    {
        internal List<CompanionService> Members = new List<CompanionService>();
        internal List<WanderingHousehold> Homes;
        public bool IsLoading => true;
        public bool IsSaving => false;
        public bool SyncData<T>(string key, ref T value)
        {
            if (key == "BC_WanderingHouseholds") { value = (T)(object)Homes; return true; }
            if (key != "BC_Company") return false;
            value = (T)(object)Members;
            return true;
        }
    }
    private static readonly Dictionary<string, (string From, string To, bool Player)> Lines =
        new Dictionary<string, (string, string, bool)>();
    private static double _day;
    private static int _opinion;
    private static bool Day(ref double __result) { __result = _day; return false; }
    private static bool Memory(int __1) { _opinion += __1; return false; }
    private static bool Skip() => false;

    private static bool Capture(MethodBase __originalMethod, object[] __args, ref ConversationSentence __result)
    {
        Lines.Add((string)__args[0], ((string)__args[1], (string)__args[2], __originalMethod.Name == "AddPlayerLine"));
        __result = null;
        return false;
    }

    private static void CheckGameStories(Action<bool, string> check, string game)
    {
        var tales = (System.Collections.IDictionary)AccessTools.Field(typeof(CompanionLoyaltyBehavior), "Landmarks").GetValue(null);
        var matched = new HashSet<string>();
        foreach (string module in new[] { "SandBox", "NavalDLC" })
        {
            bool naval = module == "NavalDLC";
            string folder = Path.Combine(game, "Modules", module, "ModuleData");
            if (naval && !Directory.Exists(folder)) continue;
            var xml = new XmlDocument { XmlResolver = null };
            xml.Load(Path.Combine(folder, naval ? "naval_dialog_strings.xml" : "wanderer_strings.xml"));
            var stories = xml.SelectNodes("//string[starts-with(@id,'backstory_a.spc_wanderer_')]").Cast<XmlElement>().ToArray();
            check(stories.Length == (naval ? 11 : 67) && stories.All(x =>
                CampStories.Personal(x.GetAttribute("id").Split('.')[1]) != null), "Every installed backstory is recognized: " + module);
            xml.Load(Path.Combine(folder, "settlements.xml"));
            foreach (XmlElement place in xml.SelectNodes("//Settlement"))
            {
                string id = place.GetAttribute("id");
                if (!tales.Contains(id)) continue;
                var entries = (Array)tales[id];
                string attribute = place.HasAttribute("text") ? "text" : "name";
                string key = place.GetAttribute(attribute).Split('}')[0].Substring(2);
                foreach (object story in entries)
                    check(((string[])AccessTools.Field(story.GetType(), "Entries").GetValue(story)).Contains(key),
                        "Map and tale agree: " + module + " " + id);
                matched.Add(id);
            }
        }
        check(tales.Count == 58 && matched.Count >= 51 && tales.Values.Cast<Array>().Sum(a => a.Length) == 60,
            "Landmark coverage including the three readings of Pravend");
    }

    internal static void Run(Action<bool, string> check, string game)
    {
        CheckGameStories(check, game);
        check(ResolveRequest(CampFavor.Spar, true, false, false, false) == RequestStatus.Pending &&
            ResolveRequest(CampFavor.Spar, true, true, false, false) == RequestStatus.Excused &&
            ResolveRequest(CampFavor.Spar, true, true, false, true) == RequestStatus.Broken,
            "Missed sparring only counts if a usable arena was offered");
        foreach (CampFavor type in Enum.GetValues(typeof(CampFavor)))
            check(ResolveRequest(type, false, false, false, true) == RequestStatus.Excused &&
                ResolveRequest(type, true, true, true, true) == RequestStatus.Excused &&
                ResolveRequest(type, true, true, false, true) == RequestStatus.Broken,
                "Invalid or interrupted requests do not penalize the captain: " + type);
        check(ConfidenceChance(39, 100) == 0 && ConfidenceChance(90, 29.99) == 0 &&
            ConfidenceChance(40, 30) == 25 && ConfidenceChance(100, 30) == 55, "Trust and time in service both matter");
        var names = new[] { ("empire", 12), ("sturgia", 10), ("battania", 10), ("vlandia", 13), ("aserai", 11), ("khuzait", 11) }
            .SelectMany(pair => Enumerable.Range(0, pair.Item2).Select(i => pair.Item1 + "_" + i))
            .Concat(new[] { "vlandia_0n", "empire_0n", "aserai_0n" })
            .Concat(Enumerable.Range(0, 8).Select(i => "nord_" + i + "n"));
        var scenes = names.Select(n => CampStories.Personal("spc_wanderer_" + n)).ToList();
        check(scenes.All(scene => scene != null) && scenes.Select(scene => scene.Opening.Split('}').Last()).Distinct().Count() == 78,
            "All 78 vanilla and naval companions get distinct confidences");
        check(CampStories.Personal("unrelated_hero") == null &&
            CampStories.General(default, 1, 0, 0).Opening != CampStories.General(default, -1, 0, 0).Opening,
            "Custom companions speak for their own convictions");
        var offers = Enum.GetValues(typeof(CampFavor)).Cast<CampFavor>().Select(FavorStory.For).ToArray();
        check(offers.Select(o => o.Title).Distinct().Count() == 11 &&
            offers.All(o => o.Task.Contains("{NAME}") && o.Task.Contains("{PLACE}") == o.Offer.Opening.Contains("{PLACE}")),
            "Every invitation has a journal objective for the right companion and destination");
        foreach (var scene in scenes.Concat(offers.Select(o => o.Offer)))
            check(scene.Choices.Distinct().Count() == 3 && scene.Replies.All(line => !string.IsNullOrWhiteSpace(line)),
                "Distinct responses to " + scene.Opening.Split('}').First());
        var request = (CompanionRequestQuest)FormatterServices.GetUninitializedObject(typeof(CompanionRequestQuest));
        foreach (var kind in new[] { CampFavor.Train, CampFavor.Wager })
        {
            AccessTools.Field(typeof(CompanionRequestQuest), "_favor").SetValue(request, (int)kind);
            request.Progress = 1;
            request.Advance(int.MaxValue);
            check(request.Progress == (kind == CampFavor.Train ? 3 : 300), "Progress cannot overshoot: " + kind);
        }
        int React(CampIssue e, int mercy = 0, int honor = 0, int valor = 0, int prudent = 0,
            int generous = 0, string trait = null) =>
            Reaction(e, mercy, honor, valor, prudent, generous, PoliticalTraits.Read(new[] { trait }));
        check(React(CampIssue.Raid, 1) == -5 && React(CampIssue.Raid, -1) == 2 && React(CampIssue.Raid) == 0,
            "Raiding divides witnesses without rewarding indifference");
        check(React(CampIssue.Devastation, 1) == -8 && React(CampIssue.Mercy, 1) == 4 &&
            React(CampIssue.Devastation, trait: "raider") == 4 && React(CampIssue.Mercy, trait: "raider") == -2, "Plunder and mercy");
        check(React(CampIssue.Execution, honor: 1) == -8 && React(CampIssue.Release, honor: 1) == 2
            && React(CampIssue.Release, trait: "violent") < 0, "Prisoner treatment");
        check(React(CampIssue.Abandon, valor: 1) == -5 && React(CampIssue.Abandon, prudent: 1) > 0
            && React(CampIssue.Gamble, prudent: 1) < 0 && React(CampIssue.Triumph, valor: 1) == 4, "Military judgment");
        check(React(CampIssue.Hunger) == -3 && React(CampIssue.Pay, generous: 1) == -5
            && React(CampIssue.Favor, trait: "jealous") < 0, "Pay, food and patronage");
        check(React(CampIssue.Execution, trait: "gentle") == -8 && React(CampIssue.Execution, 1, trait: "gentle") == -8
            && React(CampIssue.Raid, trait: "gentle") < 0 && React(CampIssue.Mercy, trait: "gentle") > 0
            && React(CampIssue.Rescue, trait: "gentle") == 3 && React(CampIssue.Release, trait: "gentle") > 0,
            "Gentle companions oppose cruelty without stacking the same response with Mercy");
        check(BattleIssue(50, 50, true, true, true) == CampIssue.FieldAttack
            && BattleIssue(50, 50, true, false, true) == CampIssue.None
            && BattleIssue(50, 50, true, true, false) == CampIssue.None
            && BattleIssue(50, 9, true, true, true) == CampIssue.None
            && BattleIssue(50, 50, false, true, true) == CampIssue.None,
            "Only a victorious offensive field engagement with a lord qualifies");
        check(BattleIssue(50, 75, true, true, true) == CampIssue.Triumph
            && BattleIssue(50, 100, false, true, true) == CampIssue.Gamble
            && React(CampIssue.Triumph, trait: "bellicose") == 4 && React(CampIssue.Gamble, trait: "pacifist") == -5,
            "Exceptional battles get one judgment, never a second ordinary battle memory");
        foreach (var (issue, likes, dislikes, interval) in new[] {
            (CampIssue.FieldAttack, "bellicose", "pacifist", 7), (CampIssue.SiegeWorks, "diligent", "lazy", 14),
            (CampIssue.ForeignTown, "adventurous", "homebody", 21) })
        {
            check(React(issue, trait: likes) == 2 && React(issue, trait: dislikes) == -2 && React(issue) == 0
                && Patience(issue) == 0, issue + ": opposite opinions, neutral without provider, no false pledge");
            var witness = new CompanionService();
            check(witness.TakeNotice(issue, 10, "a") && !witness.TakeNotice(issue, 10 + interval - .1, "b")
                && witness.TakeNotice(issue, 10 + interval, "b") && new CompanionService().TakeNotice(issue, 10, "a"),
                issue + ": cooldown is personal and expires at the boundary");
            if (issue == CampIssue.ForeignTown)
                check(!witness.TakeNotice(issue, 90, "b") && !witness.TakeNotice(issue, 90, null)
                    && witness.TakeNotice(issue, 90, "c"), "Re-entering the same town is not another journey");
        }
        var outgoing = PoliticalTraits.Read(new[] { "sociable", "bellicose", "diligent", "adventurous", "violent" });
        var reserved = PoliticalTraits.Read(new[] { "shy", "pacifist", "lazy", "homebody", "gentle" });
        check(Outlook(outgoing, reserved) == -4 && Outlook(reserved, reserved) == 4
            && Outlook(outgoing, default) == 0, "Opposing outlooks feed rivalry, shared ones feed friendships");
        check(FriendshipThreshold(outgoing, default, 0) == 1 && FriendshipThreshold(default, default, 0) == 2
            && FriendshipThreshold(reserved, outgoing, 0) == 3 && FriendshipThreshold(outgoing, reserved, 1) == 2,
            "Sociable companions warm quickly but shy companions need a stronger bond or common experience");
        check(new[] { 24,25,39,40,64,65,79,80 }.Select(v => Morale(v)).SequenceEqual(new[] {-3,-1,-1,0,0,1,1,2}), "Morale boundaries");
        check(Patience(CampIssue.Hunger) == 3 && Patience(CampIssue.Quarrel) == 7 && Patience(CampIssue.Spirits) == 14
            && Patience(CampIssue.Execution) == 30 && Patience(CampIssue.Favor) == 0, "Actionable promises only");
        check(Breaches(CampIssue.Raid, CampIssue.Raid) && !Breaches(CampIssue.Hunger, CampIssue.Hunger)
            && !Breaches(CampIssue.Raid, CampIssue.Execution) && Breaches(CampIssue.Sack, CampIssue.Devastation)
            && !Breaches(CampIssue.Devastation, CampIssue.Sack), "Breach applies only to the actual undertaking");
        var s = new CompanionService();
        var works = new CompanionService { Notice = ServiceNotice.Objection, Subject = CampIssue.SiegeWorks };
        check(CanYield(works, CampIssue.Mercy) && CanYield(works, CampIssue.Devastation)
            && !CanYield(works, CampIssue.ForeignTown), "Siege aftermath takes precedence over a routine complaint");
        works.Notice = ServiceNotice.Warning;
        check(!CanYield(works, CampIssue.Sack), "A warning about departure is never displaced");
            var a = new CompanionService { LastAct = CampIssue.Raid, Approved = true, WitnessDay = 90 };
            var b1 = new CompanionService { LastAct = CampIssue.Raid, Approved = false, WitnessDay = 90 };
            check(SharedExperience(a, b1, 99) == -2 && SharedExperience(a, b1, 121) == 0, "A witnessed dispute can spark a quarrel, not a permanent modifier");
            b1.Approved = true;
            check(SharedExperience(a, b1, 99) == 1 && SharedExperience(a, s, 99) == 0, "Shared opinions require a common incident");
        check(!ReadyForRoll(s,-100,100) && s.Roll == 0, "Even a despised captain must receive warning first");
        s.Warned = 101;
        check(!ReadyForRoll(s,-40,101) && !ReadyForRoll(s,-40,107.9) && ReadyForRoll(s,-40,108)
            && !ReadyForRoll(s,-90,109) && ReadyForRoll(s,-90,115), "Seven consecutive days and then weekly");
        check(!ReadyForRoll(s,-39,121) && !ReadyForRoll(s,-40,122) && s.Roll == 129, "Recovery resets the count");
        s.Word = CampIssue.Pay;
        check(!ReadyForRoll(s,-100,130), "Give the player time to keep a promise");
        s.Word = CampIssue.None;
        s.Reconsider = 160;
        check(!ReadyForRoll(s,-100,148) && !ReadyForRoll(s,-100,160) && ReadyForRoll(s,-40,167), "Negotiated respite");
        check(DepartureChance(-40,0,0,0,false,false,false,false,0,0) == 40 &&
            DepartureChance(-100,-1,2,2,true,false,true,false,0,-100) == 90 &&
            DepartureChance(-40,1,-1,0,false,true,false,true,9,100) == 10, "Loyalty, home ties, grudges and chance bounds");
        foreach (int year in new[] { 24, 84, 365 })
        {
            check(RehireDelay(Parting.Peaceful, year) == 30 && RehireDelay(Parting.Dismissed, year) == 30,
                "Ordinary departures use thirty days in a year of " + year);
            check(RehireDelay(Parting.Hostile, year) == year && RehireDelay(Parting.BrokenWord, year) == year,
                "Hostile departures and broken promises use a campaign year of " + year);
        }
        var legacy = new CompanionService { Notice = ServiceNotice.FamilyBond, Stayed = Parting.Hostile, Grudge = CampIssue.Raid, SpeakAgain = 107 };
        var ownBond = new CompanionService { Notice = ServiceNotice.Bound, SpeakAgain = 128, SocialAgain = 107 };
        var voluntary = new CompanionService { Notice = ServiceNotice.Leaving, Exit = Parting.Peaceful };
        new CompanionLoyaltyBehavior().SyncData(new SavedCompany { Members = { legacy, ownBond, voluntary } });
        check(!legacy.Negotiating && legacy.Notice == ServiceNotice.None && legacy.Stayed == Parting.Hostile
            && legacy.Grudge == CampIssue.Raid, "Old family bond is cleared, preserving the adult's greeting and grievance");
        check(ownBond.Notice == ServiceNotice.Bound && voluntary.Notice == ServiceNotice.Leaving,
            "Personal obligations and voluntary departures survive the migration");
        check(legacy.SocialAgain == 107 && ownBond.SocialAgain == 107 && ownBond.SpeakAgain == 128,
            "Older saves inherit the original social pause; newer saves keep both dates");
        check(CommentFits(100, 105) && !CommentFits(100, 105.01),
            "An ordinary comment must still be timely when the party can speak again");
        check(!CanDeliver(ServiceNotice.Objection, 100, 112) && !CanDeliver(ServiceNotice.Praise, 100, 112)
            && CanDeliver(ServiceNotice.Objection, 112, 112) && CanDeliver(ServiceNotice.Warning, 100, 112)
            && CanDeliver(ServiceNotice.Resignation, 100, 112) && CanDeliver(ServiceNotice.Audience, 100, 112),
            "Quiet periods never delay urgent loyalty notices");

        check(RetentionPrice(100, -40) == 500 && RetentionPrice(300, -60) == 600,
            "The minimum retention offer applies before the relations surcharge");
        check(RetentionPrice(10000, -40) == 10000 && RetentionPrice(10000, -60) == 12000
            && RetentionPrice(10000, -100) == 16000 && RetentionPrice(int.MaxValue, -100) == int.MaxValue,
            "Retention uses today's hiring price, with a surcharge below -40 and no overflow");

        var harmony = new Harmony("bellum.tests.loyalty");
        var config = AccessTools.Field(typeof(BellumCivileOptions), "_settings");
        var original = config.GetValue(null);
        var pacing = (BellumCivileSettings)FormatterServices.GetUninitializedObject(typeof(BellumCivileSettings));
        try
        {
            config.SetValue(null, pacing);
            int[] intervals = { 2, 3, 5, 7, 14, 30, 60, 84 };
            pacing.CompanionDialogueFrequency = 100;
            check(intervals.Select(DialogueDays).SequenceEqual(intervals), "Default frequency keeps every original interval");
            pacing.CompanionDialogueFrequency = 50;
            check(intervals.All(days => DialogueDays(days) == days * 2), "Half frequency doubles the time between conversations");
            pacing.CompanionDialogueFrequency = 200;
            check(intervals.Select(DialogueDays).SequenceEqual(new[] { 1, 2, 3, 4, 7, 15, 30, 42 }),
                "Double frequency rounds half days up");
            pacing.CompanionDialogueFrequency = 0;
            check(DialogueDays(84) == 336, "Out-of-range low frequency is clamped to 25 percent");
            pacing.CompanionDialogueFrequency = 400;
            check(DialogueDays(1) == 1 && DialogueDays(3) == 1 && DialogueDays(7) == 2 && DialogueDays(84) == 28,
                "Frequency is capped at 300 percent with a one-day minimum");
            pacing.CompanionDialogueFrequency = 100;
            foreach (var patch in new[] { typeof(CompanyGrievances), typeof(CompanyGrievanceDelivery),
                typeof(CompanyDesertion), typeof(CompanyDismissal), typeof(CompanyRehire),
                typeof(HouseholdDepartureTown), typeof(HouseholdBirthTown), typeof(HouseholdPartyCommand),
                typeof(HouseholdAdulthood), typeof(HouseholdClanDestruction), typeof(HouseholdTownSwap),
                typeof(HouseholdTavernCleanup) })
                check(harmony.CreateClassProcessor(patch).Patch().Count == 1, "Patches native " + patch.Name);
            foreach (var m in typeof(CampaignGameStarter).GetMethods().Where(x => x.Name == "AddPlayerLine" || x.Name == "AddDialogLine"))
                harmony.Patch(m, prefix: new HarmonyMethod(typeof(CompanionLoyaltyTests), nameof(Capture)));
            Lines.Clear();
            var b = new CompanionLoyaltyBehavior();
            AccessTools.Method(typeof(CompanionLoyaltyBehavior), "Dialogues").Invoke(b,
                new[] { FormatterServices.GetUninitializedObject(typeof(CampaignGameStarter)) });
            harmony.Patch(AccessTools.Method(typeof(CampaignGameStarter), "AddGameMenuOption"),
                prefix: new HarmonyMethod(typeof(CompanionLoyaltyTests), nameof(Skip)));
            AccessTools.Method(typeof(CompanionLoyaltyBehavior), "RegisterCampTalk").Invoke(b,
                new[] { FormatterServices.GetUninitializedObject(typeof(CampaignGameStarter)) });
            check(Lines.Values.Count(x => x.From == "bc_fire_answer" && x.Player) == 3 &&
                Lines.Values.Count(x => x.From == "bc_debate_choices" && x.Player) == 3, "Confidences and debates each allow three answers");
            foreach (var line in Lines)
            {
                var next = line.Value.To;
                if (line.Key == "bc_cl_answer_reaction")
                {
                    check(!line.Value.Player && Lines["bc_cl_won"].From == next && Lines["bc_cl_lost"].From == next,
                        "The final argument gets a reaction before either verdict");
                    continue;
                }
                check(next == "close_window" || next == "hero_main_options" || Lines.Values.Any(x =>
                    x.From == next && x.Player != line.Value.Player), "Dialogue has a reply: " + line.Key);
            }
            check(Lines.Values.Count(l => l.From == "bc_cl_argue" && l.To == "bc_cl_answer") == 4,
                "Four native persuasion arguments");
            check(Lines["bc_cl_complaint"].To == Lines["bc_cl_warning"].To && Lines["bc_cl_leave"].To != Lines["bc_cl_warning"].To,
                "Early complaint and final departure do not share farewell choices");

            var type = typeof(CompanionLoyaltyBehavior);
            void Patch(MethodInfo m, string prefix) => harmony.Patch(m, prefix: new HarmonyMethod(typeof(CompanionLoyaltyTests), prefix));
            Patch(AccessTools.PropertyGetter(type, "Now"), nameof(Day));
            Patch(AccessTools.Method(type, "Remember"), nameof(Memory));
            Patch(AccessTools.Method(type, "News"), nameof(Skip));
            var pledge = AccessTools.Method(type, "Pledge");
            var settle = AccessTools.Method(type, "SettleWord");
            _day = 100;
            var wanderer = (Hero)FormatterServices.GetUninitializedObject(typeof(Hero));
            var service = new CompanionService { Member = wanderer };
            ((List<CompanionService>)AccessTools.Field(type, "_company").GetValue(b)).Add(service);
            var talk = AccessTools.Field(type, "_campTalk");
            var sceneData = Activator.CreateInstance(talk.FieldType, true);
            AccessTools.Field(talk.FieldType, "Member").SetValue(sceneData, wanderer);
            talk.SetValue(b, sceneData);
            pacing.CompanionDialogueFrequency = 25;
            for (int rotation = 0; rotation < 3; rotation++)
            {
                AccessTools.Field(talk.FieldType, "Rotation").SetValue(sceneData, rotation);
                for (int slot = 0; slot < 3; slot++)
                {
                    _opinion = 0;
                    AccessTools.Method(type, "AnswerCampTalk").Invoke(b, new object[] { slot });
                    check(_opinion == new[] { 5, 0, -5 }[(slot + rotation) % 3], "Choice moves with its reply and consequence");
                }
            }
            pacing.CompanionDialogueFrequency = 100;
            check(service.SpeakAgain == 128 && service.SocialAgain == 107,
                "Changing frequency preserves the scheduled conversation date and the original social pause");
            check(((List<string>)AccessTools.Field(type, "_confidants").GetValue(b)).Count == 1 && service.Word == CampIssue.None,
                "One personal confidence receipt and no interference with loyalty promises");
            var cooldowns = (Dictionary<Hero, double>)AccessTools.Field(type, "_released").GetValue(b);
            cooldowns[wanderer] = _day + RehireDelay(Parting.Peaceful, 84);
            _day = 129.99;
            check(b.Refuses(wanderer), "A former retainer cannot return early");
            _day = 130;
            check(!b.Refuses(wanderer), "Bellum's rehire block ends on the recorded deadline");
            var spouse = (Hero)FormatterServices.GetUninitializedObject(typeof(Hero));
            var child = (Hero)FormatterServices.GetUninitializedObject(typeof(Hero));
            var household = b.Track(new List<Hero> { wanderer, spouse }, new List<Hero> { child }, null, 365);
            check(household.CleanupAfter == 525 && !b.CanLead(spouse) && !b.CanLead(child)
                && b.TryCleanup(spouse) && b.TryCleanup(wanderer) && b.TryCleanup(child),
                "No early retirement or independent movement, even in a 365-day campaign");
            var loaded = new CompanionLoyaltyBehavior();
            loaded.SyncData(new SavedCompany { Homes = new List<WanderingHousehold> { household } });
            check(loaded.Wandering(spouse) == loaded.Wandering(child) && loaded.Wandering(child)?.Head == wanderer,
                "Reload rebuilds the household index for both spouses and dependents");
            loaded.ForgetWanderer(wanderer);
            check(loaded.Wandering(child)?.Head == spouse && loaded.Wandering(wanderer) == null,
                "The surviving spouse assumes the lead on a real death");
            loaded.ForgetWanderer(spouse);
            check(loaded.IsFreeDependent(child) && loaded.Wandering(child).Head == null && !loaded.CanLead(child),
                "An orphan remains protected without being hireable");
            check(HiringObstacle(2, 1, 2, 60, 60)?.GetID() == "BC_CL_Slots"
                && HiringObstacle(2, 2, 1, 60, 60)?.GetID() == "BC_CL_PartyFull"
                && HiringObstacle(2, 2, 2, 60, 59)?.GetID() == "BC_CL_Wages"
                && HiringObstacle(2, 2, 2, 60, 60) == null && HiringObstacle(1, 1, 1, 30, 30) == null,
                "Require both wages, both companion slots and both party places, none for dependents");
            _day = 100;
            _opinion = 0;
            s = new CompanionService { Subject = CampIssue.Raid, Notice = ServiceNotice.Objection };
            pacing.CompanionDialogueFrequency = 25;
            pledge.Invoke(b, new object[] { s });
            check(s.SpeakAgain == 128 && s.Deadline == 130, "A slow complaint cooldown does not extend the captain's promise");
            pacing.CompanionDialogueFrequency = 100;
            check(_opinion == 0 && s.Deadline == 130 && !s.Final && s.Word == CampIssue.Raid, "Promising earns nothing");
            _day = 105;
            settle.Invoke(b, new object[] { s, false });
            check(_opinion == -10 && s.Word == CampIssue.None && s.Exit == Parting.None, "First breach hurts without forced removal");
            s.Subject = CampIssue.Raid;
            pledge.Invoke(b, new object[] { s });
            check(s.Word == CampIssue.None, "No immediate repeat promise");
            _day = 131;
            s.Notice = ServiceNotice.Resignation;
            pledge.Invoke(b, new object[] { s });
            check(s.Final && s.Word == CampIssue.Raid, "One last undertaking can stay a resignation");
            s.DishonoredUntil = 200;
            settle.Invoke(b, new object[] { s, false });
            check(_opinion == -25 && s.Exit == Parting.BrokenWord && s.Notice == ServiceNotice.Leaving,
                "Breaking a final promise after an earlier breach costs fifteen and triggers departure");
            s = new CompanionService { Subject = CampIssue.Execution, Notice = ServiceNotice.Resignation };
            pledge.Invoke(b, new object[] { s });
            _day += 30;
            settle.Invoke(b, new object[] { s, true });
            check(_opinion == -20 && s.Reconsider == _day + 30 && !s.Final,
                "Keeping the final promise grants five, not five plus the negotiated bonus");
            TestEmployment(check, harmony);
        }
        finally
        {
            config.SetValue(null, original);
            harmony.UnpatchAll(harmony.Id);
        }
    }
}
