using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.SaveSystem;

namespace BellumCivile.Behaviors
{
    internal enum CampIssue
    {
        None, Raid, Sack, Devastation, Mercy, Execution, Release, Abandon, Gamble, Triumph,
        Hunger, Pay, Spirits, Favor, Quarrel, Fellowship, Rescue, FieldAttack, SiegeWorks, ForeignTown
    }

    // FamilyBond is reserved for saves in which an adult was due to follow a departing parent.
    internal enum ServiceNotice { None, Objection, Praise, Warning, Resignation, Audience, Bound, Leaving, FamilyBond }
    internal enum Parting { None, Peaceful, Dismissed, Hostile, BrokenWord }

    internal sealed class CompanionService
    {
        [SaveableField(1)] internal Hero Member;
        [SaveableField(2)] internal ServiceNotice Notice;
        [SaveableField(3)] internal double Due;
        [SaveableField(4)] internal CampIssue Subject;
        [SaveableField(5)] internal CampIssue Grudge;
        [SaveableField(6)] internal Hero Rival;
        [SaveableField(7)] internal Hero Friend;
        [SaveableField(8)] internal CampIssue Word;
        [SaveableField(9)] internal double Deadline;
        [SaveableField(10)] internal bool Final;
        [SaveableField(11)] internal double DishonoredUntil;
        [SaveableField(12)] internal double Warned;
        [SaveableField(13)] internal double Roll;
        [SaveableField(14)] internal double Reconsider;
        [SaveableField(15)] internal double SpeakAgain;
        [SaveableField(16)] internal double Bond;
        [SaveableField(17)] internal Parting Exit;
        [SaveableField(18)] internal Parting Stayed;
        [SaveableField(19)] internal Hero Parent;
        [SaveableField(20)] internal double NextPay;
        [SaveableField(21)] internal double NextMeal;
        [SaveableField(22)] internal double PromisedAgain;
        [SaveableField(23)] internal double GrudgeDay;
        [SaveableField(24)] internal double NextCheck;
        [SaveableField(25)] internal bool Deferred;
        [SaveableField(26)] internal int FollowUp;
        [SaveableField(27)] internal CampIssue LastAct;
        [SaveableField(28)] internal double WitnessDay;
        [SaveableField(29)] internal bool Approved;
        [SaveableField(30)] internal double NextAttack;
        [SaveableField(31)] internal double NextWorks;
        [SaveableField(32)] internal double NextJourney;
        [SaveableField(33)] internal string LastForeignTown;
        [SaveableField(34)] internal double NextRequest;
        [SaveableField(35)] internal string Reminiscence;
        [SaveableField(36)] internal bool AwaitingMercy;
        [SaveableField(37)] internal int LastInvitation;
        [SaveableField(38)] internal double SocialAgain;
        [SaveableField(39)] internal Clan ReleaseEmployer;
        internal bool Negotiating => Notice >= ServiceNotice.Resignation;

        // Cooldowns belong to the witness, not to everyone travelling with the captain.
        internal bool TakeNotice(CampIssue issue, double day, string town)
        {
            switch (issue)
            {
                case CampIssue.FieldAttack:
                    if (day < NextAttack) return false;
                    NextAttack = day + 7;
                    break;
                case CampIssue.SiegeWorks:
                    if (day < NextWorks) return false;
                    NextWorks = day + 14;
                    break;
                case CampIssue.ForeignTown:
                    if (day < NextJourney || string.IsNullOrEmpty(town) || town == LastForeignTown) return false;
                    NextJourney = day + 21;
                    LastForeignTown = town;
                    break;
            }
            return true;
        }
    }

    public sealed partial class CompanionLoyaltyBehavior : CampaignBehaviorBase
    {
        internal static CompanionLoyaltyBehavior Current => Campaign.Current?.CampaignBehaviorManager == null
            ? null : Campaign.Current.GetCampaignBehavior<CompanionLoyaltyBehavior>();
        internal static bool Enabled => BellumCivileOptions.EnableCompanionLoyalty && Current != null;
        private static double Now => CampaignTime.Now.ToDays;
        internal static int DialogueDays(int days) => Math.Max(1,
            (int)Math.Round(days * 100d / BellumCivileOptions.CompanionDialogueFrequency, MidpointRounding.AwayFromZero));

        private static void PauseSpeaker(CompanionService s, int days = 7)
        {
            // Friendship and rivalry checks keep the original rest period regardless of dialogue frequency.
            double day = Now;
            s.SocialAgain = day + days;
            s.SpeakAgain = day + DialogueDays(days);
        }
        private static float Days(int days) => (float)days / Math.Max(1, CampaignTime.DaysInYear);
        private List<CompanionService> _company = new List<CompanionService>();
        private Hero _captain;
        private double _nextIncident, _nextMorale, _nextTalk;
        private Dictionary<Hero, double> _released = new Dictionary<Hero, double>();

        public override void SyncData(IDataStore store)
        {
            store.SyncData("BC_Company", ref _company);
            store.SyncData("BC_CompanyCaptain", ref _captain);
            store.SyncData("BC_CompanyIncident", ref _nextIncident);
            store.SyncData("BC_CompanyMorale", ref _nextMorale);
            store.SyncData("BC_CompanyTalk", ref _nextTalk);
            store.SyncData("BC_CompanyReleased", ref _released);
            store.SyncData("BC_WanderingHouseholds", ref _households);
            SyncCampTalk(store);
            if (!store.IsLoading) return;
            RestoreHouseholds();
            _company = _company ?? new List<CompanionService>();
            _released = _released ?? new Dictionary<Hero, double>();
            foreach (var s in _company)
            {
                if (s == null) continue;
                if (s.SocialAgain == 0) s.SocialAgain = s.SpeakAgain;
                if (s.Notice == ServiceNotice.FamilyBond)
                {
                    s.Notice = ServiceNotice.None;
                    s.Subject = CampIssue.None;
                }
            }
        }

        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, starter =>
            {
                Dialogues(starter);
                RegisterCampTalk(starter);
                Reconcile();
            });
            CampaignEvents.OnPlayerCharacterChangedEvent.AddNonSerializedListener(this, (_, next, party, changed) => Reconcile());
            CampaignEvents.ConversationEnded.AddNonSerializedListener(this, _ => CloseTalk());
            CampaignEvents.NewCompanionAdded.AddNonSerializedListener(this, RejoinEmployer);
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, Daily);
            CampaignEvents.HourlyTickEvent.AddNonSerializedListener(this, Deliver);
            CampaignEvents.HourlyTickEvent.AddNonSerializedListener(this, ReviewRequest);
            RegisterRequestEvents();
            CampaignEvents.PlayerDesertedBattleEvent.AddNonSerializedListener(this, count => { if (count > 0) Witness(CampIssue.Abandon); });
            CampaignEvents.VillageStateChanged.AddNonSerializedListener(this, (v, old, state, party) =>
            {
                if (state == Village.VillageStates.Looted && old != state && party == MobileParty.MainParty) Witness(CampIssue.Raid);
            });
            CampaignEvents.OnSiegeAftermathAppliedEvent.AddNonSerializedListener(this, (party, site, choice, old, contributors) =>
            {
                if (party != MobileParty.MainParty) return;
                if (choice == SiegeAftermathAction.SiegeAftermath.ShowMercy) Witness(CampIssue.Mercy);
                if (choice == SiegeAftermathAction.SiegeAftermath.Pillage) Witness(CampIssue.Sack);
                if (choice == SiegeAftermathAction.SiegeAftermath.Devastate) Witness(CampIssue.Devastation);
            });
            CampaignEvents.HeroKilledEvent.AddNonSerializedListener(this, (victim, killer, cause, show) =>
            {
                ForgetWanderer(victim);
                if (killer == Hero.MainHero && (cause == KillCharacterAction.KillCharacterActionDetail.Executed ||
                    cause == KillCharacterAction.KillCharacterActionDetail.ExecutionAfterMapEvent)) Witness(CampIssue.Execution);
            });
            CampaignEvents.MapEventEnded.AddNonSerializedListener(this, Battle);
            CampaignEvents.MapEventEnded.AddNonSerializedListener(this, RequestBattle);
            CampaignEvents.SiegeEngineBuiltEvent.AddNonSerializedListener(this, (siege, side, engine) =>
            {
                if (side == BattleSideEnum.Attacker && siege?.BesiegerCamp?.LeaderParty?.IsMainParty == true
                    && PoliticalContextBehavior.HasTraits && engine != null && engine != DefaultSiegeEngineTypes.Preparations)
                    Witness(CampIssue.SiegeWorks);
            });
            CampaignEvents.SettlementEntered.AddNonSerializedListener(this, (party, town, _) =>
            {
                if (party?.IsMainParty != true || !PoliticalContextBehavior.HasTraits || !Enabled
                    || town?.IsTown != true || town.IsUnderSiege || town.Culture == null
                    || party.LeaderHero != Hero.MainHero || party.AttachedTo != null || party.MapEvent != null
                    || town.MapFaction?.IsAtWarWith(party.MapFaction) != false) return;
                Witness(CampIssue.ForeignTown, town: town);
            });
        }

        internal static bool Retainer(Hero h) => h?.Clan == Clan.PlayerClan && ServiceMember(h);
        private static bool ServiceMember(Hero h) => h?.Clan != null && h.IsAlive && !h.IsDisabled && h.CharacterObject != null
            && !h.IsTemplate && !h.IsSpecial && h != Hero.MainHero && h != h.Clan?.Leader && HouseholdMembership.IsRetainer(h)
            && RegencyBehavior.Instance?.IsGeneratedRegent(h) != true;
        private static bool InCamp(Hero h) => Retainer(h) && !h.IsChild && h.IsActive && !h.IsPrisoner
            && h.PartyBelongedTo != null && h.PartyBelongedTo == MobileParty.MainParty;
        private static int Opinion(Hero h) => CharacterRelationManager.GetHeroRelation(Hero.MainHero, h);
        private static int Trait(Hero h, TraitObject trait) => h.GetTraitLevel(trait);
        internal CompanionService Find(Hero hero) => _company.FirstOrDefault(s => s.Member == hero);
        private CompanionService Entry(Hero h)
        {
            var s = Find(h);
            if (s != null) return s;
            s = new CompanionService { Member = h, Bond = Now + 30 };
            _company.Add(s);
            return s;
        }

        private void Reconcile()
        {
            ReviewReleases();
            if (_captain != Hero.MainHero || !Enabled)
            {
                // Accepted external releases are irrevocable, even on a change of captain.
                _company.RemoveAll(s => s?.ReleaseEmployer == null || s.ReleaseEmployer != Clan.PlayerClan);
                _nextIncident = Now + 14;
                _nextMorale = Now + 7;
                _nextTalk = 0;
                _testMember = null;
                _lastRoad = null;
                _captain = Hero.MainHero;
                CloseTalk();
            }
            if (!Enabled || _captain == null) return;
            _company.RemoveAll(s => s == null || !Retainer(s.Member) || s.Member.IsChild);
            foreach (var h in HouseholdMembership.Members(Clan.PlayerClan))
                if (Retainer(h) && !h.IsChild) Entry(h);
        }

        private static void Remember(Hero h, int delta, string key, float years = 1, int cap = 20, Hero other = null)
        {
            DynamicRelationBehavior.Instance?.RecordService(h, other ?? Hero.MainHero, delta, "company_" + key, years, cap);
        }

        private void Battle(MapEvent battle)
        {
            if (!Enabled || battle?.Winner == null || !(battle.IsFieldBattle || battle.IsSiegeOutside)) return;
            var side = battle.AttackerSide.LeaderParty == PartyBase.MainParty ? battle.AttackerSide :
                battle.DefenderSide.LeaderParty == PartyBase.MainParty ? battle.DefenderSide : null;
            if (side == null) return;
            int ours = side.Parties.Sum(p => p.HealthyManCountAtStart);
            int theirs = (side == battle.AttackerSide ? battle.DefenderSide : battle.AttackerSide).Parties.Sum(p => p.HealthyManCountAtStart);
            var issue = BattleIssue(ours, theirs, side == battle.Winner, side == battle.AttackerSide,
                PoliticalContextBehavior.HasTraits && battle.IsFieldBattle && battle.DefenderSide.LeaderParty?.MobileParty?.IsLordParty == true);
            if (issue != CampIssue.None) Witness(issue);
        }

        internal static CampIssue BattleIssue(int ours, int theirs, bool won, bool attacking, bool fieldAgainstLord)
        {
            if (ours <= 0 || theirs < 10) return CampIssue.None;
            if (won && theirs * 2 >= ours * 3) return CampIssue.Triumph;
            if (!won && attacking && theirs >= ours * 2) return CampIssue.Gamble;
            return won && attacking && fieldAgainstLord ? CampIssue.FieldAttack : CampIssue.None;
        }

        internal static int Reaction(CampIssue issue, int mercy, int honor, int daring, int calculating, int generous,
            PoliticalTraits traits)
        {
            bool humane = mercy > 0 || traits.Severity < 0;
            bool kind = humane || traits.Plunder < 0;
            bool harsh = mercy < 0 || traits.Plunder > 0;
            switch (issue)
            {
                case CampIssue.Raid: return kind ? -5 : harsh ? 2 : 0;
                case CampIssue.Sack: return kind ? -4 : harsh ? 2 : 0;
                case CampIssue.Devastation: return kind ? -8 : harsh ? 4 : 0;
                case CampIssue.Mercy: return kind ? 4 : harsh ? -2 : 0;
                case CampIssue.Execution: return honor > 0 || humane ? -8 : traits.Severity > 0 || mercy < 0 ? 2 : 0;
                case CampIssue.Release: return honor > 0 || humane ? 2 : traits.Severity > 0 || generous < 0 ? -2 : 0;
                case CampIssue.Abandon: return daring > 0 || honor > 0 ? -5 : calculating > 0 ? 2 : 0;
                case CampIssue.Gamble: return calculating > 0 || daring < 0 || traits.WarLean < 0 ? -5 : 0;
                case CampIssue.Triumph: return daring > 0 || traits.WarLean > 0 ? 4 : 1;
                case CampIssue.Rescue: return honor > 0 || humane ? 3 : 1;
                case CampIssue.FieldAttack: return 2 * Math.Sign(traits.WarLean);
                case CampIssue.SiegeWorks: return 2 * Math.Sign(traits.Diligence);
                case CampIssue.ForeignTown: return 2 * Math.Sign(traits.Enterprise);
                case CampIssue.Hunger:
                case CampIssue.Pay: return generous > 0 ? -5 : -3;
                case CampIssue.Favor: return traits.Jealous ? -4 : generous > 0 ? 1 : 0;
                default: return 0;
            }
        }

        private static bool Routine(CampIssue issue) =>
            issue == CampIssue.FieldAttack || issue == CampIssue.SiegeWorks || issue == CampIssue.ForeignTown;

        internal static bool CanYield(CompanionService pending, CampIssue issue) =>
            (pending.Notice == ServiceNotice.Objection || pending.Notice == ServiceNotice.Praise)
            && Routine(pending.Subject) && !Routine(issue);

        internal void Witness(CampIssue issue, Hero favored = null, Settlement town = null)
        {
            if (!Enabled || Hero.MainHero == null || MobileParty.MainParty == null) return;
            if (_captain != Hero.MainHero) Reconcile();
            // A captain cannot get out of a promise by sending the complainant away.
            foreach (var pledged in _company)
                if (Retainer(pledged.Member) && Breaches(pledged.Word, issue))
                    SettleWord(pledged, Now >= pledged.Deadline);
            bool routine = Routine(issue);
            var pending = _company.FirstOrDefault(x => x.Notice == ServiceNotice.Objection || x.Notice == ServiceNotice.Praise);
            // The siege may have kept a comment about the engines waiting until the town fell.
            bool canSpeak = CommentFits(Now, _nextTalk) && (pending == null || pending != _speaker && CanYield(pending, issue));
            CompanionService speaker = null;
            int strongest = 0;
            foreach (var h in HouseholdMembership.Members(Clan.PlayerClan))
            {
                if (h == favored || !InCamp(h)) continue;
                if (issue == CampIssue.ForeignTown && (h.Culture == null || h.Culture == town?.Culture)) continue;
                var s = Entry(h);
                if (s.Notice == ServiceNotice.Leaving) continue;
                if (s.AwaitingMercy && issue == CampIssue.Mercy && BellumCivileOptions.EnableCompanionConversations)
                {
                    s.AwaitingMercy = false;
                    s.Reminiscence = "shield";
                }
                if (issue == CampIssue.Pay && Now < s.NextPay || issue == CampIssue.Hunger && Now < s.NextMeal) continue;
                var t = PoliticalContextBehavior.For(h);
                int delta = Reaction(issue, Trait(h, DefaultTraits.Mercy), Trait(h, DefaultTraits.Honor), Trait(h, DefaultTraits.Valor),
                    Trait(h, DefaultTraits.Calculating), Trait(h, DefaultTraits.Generosity), t);
                if (delta == 0 || !s.TakeNotice(issue, Now, town?.StringId)) continue;
                if (issue == CampIssue.Pay) s.NextPay = Now + 7;
                if (issue == CampIssue.Hunger) s.NextMeal = Now + 7;
                if (issue != CampIssue.Pay && issue != CampIssue.Hunger)
                {
                    s.LastAct = issue;
                    s.WitnessDay = Now;
                    s.Approved = delta > 0;
                }
                Remember(h, delta, issue.ToString(), routine ? Days(42) : 1, routine ? 6 : delta > 0 ? 8 : 25);
                int priority = delta < 0 ? 10 - delta : delta;
                if (delta < 0) { s.Grudge = issue; s.GrudgeDay = Now; }
                if (canSpeak && (s.Notice == ServiceNotice.None || s == pending) && s.SpeakAgain <= Now && priority > strongest)
                { speaker = s; strongest = priority; }
            }
            if (speaker == null) return;
            if (pending != null && pending != speaker)
            {
                pending.Notice = ServiceNotice.None;
                pending.Subject = CampIssue.None;
            }
            Schedule(speaker, strongest > 10 ? ServiceNotice.Objection : ServiceNotice.Praise, issue);
        }

        internal static int Morale(float morale) => morale >= 80 ? 2 : morale >= 65 ? 1 : morale >= 40 ? 0 : morale >= 25 ? -1 : -3;

        private void Daily()
        {
            ReviewHouseholds();
            Reconcile();
            // A brief spell with another captain must not reset the player's waiting period.
            foreach (var h in _released.Keys.Where(h => !h.IsAlive || h.IsDisabled || h.Clan == Clan.PlayerClan
                || h.Clan != null && !Refuses(h)).ToList()) _released.Remove(h);
            if (!Enabled || _captain == null || MobileParty.MainParty == null) return;
            if (PartyBase.MainParty.IsStarving) Witness(CampIssue.Hunger);
            if (MobileParty.MainParty.HasUnpaidWages > 0) Witness(CampIssue.Pay);
            bool weekly = Now >= _nextMorale;
            if (weekly) _nextMorale = Now + 7;
            foreach (var s in _company)
            {
                Hero h = s.Member;
                if (s.Notice == ServiceNotice.Leaving || h.IsPrisoner || !h.IsActive) continue;
                if (Now >= s.Bond)
                {
                    s.Bond = Now + 30;
                    if (Opinion(h) > -10) Remember(h, 2, "service", Days(210), 12);
                }
                if (weekly && InCamp(h))
                {
                    int morale = Morale(MobileParty.MainParty.Morale);
                    if (morale != 0) Remember(h, morale, "morale", Days(42), 10);
                    if (InCamp(s.Friend)) Remember(h, PoliticalContextBehavior.For(h).Shy ? 2 : 1, "companionship", Days(42), 5);
                    if (InCamp(s.Rival)) Remember(h, -1, "friction", Days(42), 5);
                    if (morale < 0 && Now - s.GrudgeDay >= 7) { s.Grudge = CampIssue.Spirits; s.GrudgeDay = Now; }
                }
                Review(s, Opinion(h));
            }
            if (Now >= _nextIncident) Incident();
        }

        internal string Test(string action, string id)
        {
            Reconcile();
            if (action == "list")
                return "civilwars.test_companion raid|quarrel|warning|leave|confidence|tale|request <ID> (real consequences, test saves only)\n"
                    + "Or specify a request instead of request: " + string.Join(", ", Enum.GetNames(typeof(CampFavor))) + "\n"
                    + string.Join("\n", _company.Select(x => $"{x.Member.StringId}: {x.Member.Name}, {Opinion(x.Member)}, "
                        + $"{(InCamp(x.Member) ? "in camp" : "away")}, {x.Notice}, promise: {x.Word}"));
            var s = _company.Find(x => x.Member.StringId == id);
            if (action == "confidence" || action == "tale" || action == "request" || Enum.TryParse(action, true, out CampFavor _))
                return TestCampTalk(s, action);
            if (s == null || s.Notice != ServiceNotice.None || Pending(s.Member) || s.Word != CampIssue.None || ProtectedEstate(s.Member))
                return "Choose an available retainer with no business pending. Use civilwars.test_companion list.";
            if (action == "raid" || action == "quarrel")
            {
                if (!InCamp(s.Member)) return "Choose someone riding with you.";
                if (action == "quarrel")
                {
                    var b = _company.FirstOrDefault(x => x != s && InCamp(x.Member) && x.Member != s.Member.Spouse
                        && x.Notice == ServiceNotice.None && !Retainer(x.Rival) && x.Member != s.Friend
                        && !HouseholdMembership.IsBloodRelative(x.Member, s.Member));
                    if (b == null || Retainer(s.Rival)) return "Two unrelated companions without existing rivals must ride with you.";
                    s.Rival = b.Member;
                    b.Rival = s.Member;
                }
                Schedule(s, ServiceNotice.Objection, action == "raid" ? CampIssue.Raid : CampIssue.Quarrel);
            }
            else if (action == "warning" || action == "leave")
            {
                int target = action == "warning" ? -25 : -40;
                Remember(s.Member, Math.Min(0, target - Opinion(s.Member)), "dismissed", 1, 200);
                Schedule(s, action == "warning" ? ServiceNotice.Warning : ServiceNotice.Resignation, CampIssue.Raid);
            }
            else return "Use civilwars.test_companion list.";
            _nextTalk = Now;
            return $"Queued {action} for {s.Member.Name}. Resume time on the map. This changes the campaign.";
        }
    }
}
