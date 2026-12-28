using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.Core;
using TaleWorlds.Library;
using C = BellumCivile.BellumCivileConstants;

namespace BellumCivile.Behaviors
{
    /// <summary>
    /// Staggers separate dynasty and household opportunities for each NPC house within a review cycle.
    /// Replaces native matchmaking and automatic offers while strategic marriage is enabled.
    /// </summary>
    public partial class StrategicMarriageBehavior : CampaignBehaviorBase
    {
        private int _summaryYearIndex = -1;
        private int _lastPlayerOfferDay = -100000;
        // The original save keys use "Year". Their values now identify review cycles,
        // including the in-progress calendar year when loading a pre-pacing save.
        private int _reviewStartDay;
        private int _reviewDays;
        private int _reviewIndex;
        private Dictionary<string, int> _lastHouseEvaluationYear = new Dictionary<string, int>();
        private Dictionary<string, int> _pendingMarriageYear = new Dictionary<string, int>();
        private Dictionary<string, int> _nextMarriageSearchDay = new Dictionary<string, int>();
        private Dictionary<string, int> _marriageSearchCount = new Dictionary<string, int>();
        private Dictionary<string, int> _lastHouseholdEvaluationYear = new Dictionary<string, int>();
        private Dictionary<string, int> _pendingHouseholdMarriageYear = new Dictionary<string, int>();
        private Dictionary<string, int> _nextHouseholdSearchDay = new Dictionary<string, int>();
        private Dictionary<string, int> _householdSearchCount = new Dictionary<string, int>();
        private MarriageYearlySummary _yearlySummary = new MarriageYearlySummary();
        private static readonly MethodInfo IsThereActiveOfferGetter =
            AccessTools.PropertyGetter(typeof(MarriageOfferCampaignBehavior), "IsThereActiveMarriageOffer");
        private static readonly FieldInfo OfferedPlayer = AccessTools.Field(typeof(MarriageOfferCampaignBehavior), "_currentOfferedPlayerClanHero");
        private static readonly FieldInfo OfferedOther = AccessTools.Field(typeof(MarriageOfferCampaignBehavior), "_currentOfferedOtherClanHero");
        private static readonly FieldInfo LastNativeOffer = AccessTools.Field(typeof(MarriageOfferCampaignBehavior), "_lastMarriageOfferTime");

        internal static bool HasMarriageOfferFor(Hero hero)
        {
            var offers = Campaign.Current?.GetCampaignBehavior<MarriageOfferCampaignBehavior>();
            if (hero == null || offers == null || OfferedPlayer == null || OfferedOther == null) return true;
            return offers.IsHeroEngaged(hero) || OfferedPlayer.GetValue(offers) == hero || OfferedOther.GetValue(offers) == hero;
        }

        internal bool TrySendCourtMarriageOffer(BellumMarriageMatch match)
        {
            if (!CanSendPlayerOffer() || match?.Outcome?.StillMatches() != true
                || HasMarriageOfferFor(match.Suitor) || HasMarriageOfferFor(match.Candidate)) return false;
            TrySendPlayerMarriageOffer(match);
            return HasMarriageOfferFor(match.Suitor) && HasMarriageOfferFor(match.Candidate);
        }
        internal bool CanSendCourtMarriageOffer => CanSendPlayerOffer();

        internal bool HasCourtMarriageOpportunity(Clan house, double deadline)
        {
            if (house == Clan.PlayerClan) return true;
            if (!BellumCivileOptions.EnableBellumStrategicMarriageLogic || house == null) return false;
            return CampaignTime.Now.ToDays + 1 <= deadline;
        }

        public override void RegisterEvents()
        {
            CampaignEvents.DailyTickClanEvent.AddNonSerializedListener(this, OnDailyTickClan);
            CampaignEvents.HourlyTickEvent.AddNonSerializedListener(this, ProcessScheduledMarriageSearches);
        }

        public override void SyncData(IDataStore dataStore)
        {
            dataStore.SyncData("BellumCivile_LastStrategicPlayerMarriageOfferDay", ref _lastPlayerOfferDay);
            dataStore.SyncData("BellumCivile_MarriageReviewStartDay", ref _reviewStartDay);
            dataStore.SyncData("BellumCivile_MarriageReviewDays", ref _reviewDays);
            dataStore.SyncData("BellumCivile_MarriageReviewIndex", ref _reviewIndex);
            dataStore.SyncData("BellumCivile_LastMarriageHouseEvaluationYear", ref _lastHouseEvaluationYear);
            if (_lastHouseEvaluationYear == null) _lastHouseEvaluationYear = new Dictionary<string, int>();
            dataStore.SyncData("BellumCivile_PendingMarriageYear", ref _pendingMarriageYear);
            dataStore.SyncData("BellumCivile_NextMarriageSearchDay", ref _nextMarriageSearchDay);
            dataStore.SyncData("BellumCivile_MarriageSearchCount", ref _marriageSearchCount);
            if (_pendingMarriageYear == null) _pendingMarriageYear = new Dictionary<string, int>();
            if (_nextMarriageSearchDay == null) _nextMarriageSearchDay = new Dictionary<string, int>();
            if (_marriageSearchCount == null) _marriageSearchCount = new Dictionary<string, int>();
            dataStore.SyncData("BellumCivile_LastHouseholdMarriageYear", ref _lastHouseholdEvaluationYear);
            dataStore.SyncData("BellumCivile_PendingHouseholdMarriageYear", ref _pendingHouseholdMarriageYear);
            dataStore.SyncData("BellumCivile_NextHouseholdMarriageSearchDay", ref _nextHouseholdSearchDay);
            dataStore.SyncData("BellumCivile_HouseholdMarriageSearchCount", ref _householdSearchCount);
            if (_lastHouseholdEvaluationYear == null) _lastHouseholdEvaluationYear = new Dictionary<string, int>();
            if (_pendingHouseholdMarriageYear == null) _pendingHouseholdMarriageYear = new Dictionary<string, int>();
            if (_nextHouseholdSearchDay == null) _nextHouseholdSearchDay = new Dictionary<string, int>();
            if (_householdSearchCount == null) _householdSearchCount = new Dictionary<string, int>();
            SyncMarriageProspects(dataStore);
            SyncScheduledMarriageSearches(dataStore);
        }

        private int CurrentReviewIndex
        {
            get
            {
                int day = CurrentDay;
                if (_reviewDays <= 0)
                {
                    bool legacy = _lastHouseEvaluationYear.Count > 0 || _lastHouseholdEvaluationYear.Count > 0
                        || _queuedDynastySearches.Count > 0 || _queuedHouseholdSearches.Count > 0;
                    _reviewDays = legacy ? GetCampaignDaysInYear() : BellumCivileOptions.MarriageEvaluationIntervalDays;
                    _reviewStartDay = day - day % _reviewDays;
                    _reviewIndex = day / _reviewDays;
                }
                else if (day >= _reviewStartDay + _reviewDays)
                {
                    // Finish the saved cycle before changing its length. Skip missed cycles without replaying rolls.
                    _reviewStartDay += _reviewDays;
                    _reviewDays = BellumCivileOptions.MarriageEvaluationIntervalDays;
                    int missed = (day - _reviewStartDay) / _reviewDays;
                    _reviewStartDay += missed * _reviewDays;
                    _reviewIndex += 1 + missed;
                }
                return _reviewIndex;
            }
        }

        private void OnDailyTickClan(Clan clan)
        {
            if (!BellumCivileOptions.EnableBellumStrategicMarriageLogic)
                return;

            FlushSummaryIfYearChanged();

            MigrateMarriageProspectPurposes();
            bool dynastyBusy = ProcessMarriageProspect(clan);
            if (!dynastyBusy) dynastyBusy = CourtAgendaBehavior.Current?.PursueDynasticMarriage(clan, this) == true;
            bool householdBusy = ProcessHouseholdMarriageProspect(clan);
            if (!dynastyBusy) QueueMarriageOpportunity(clan, false);
            if (!householdBusy) QueueMarriageOpportunity(clan, true);
        }

        private void QueueMarriageOpportunity(Clan clan, bool household)
        {
            if (!CanScheduleClan(clan) || _scheduledMarriageKeys.Contains((clan, household))) return;
            var receipts = ScheduledMarriageReceipts(household);
            int year = CurrentReviewIndex;
            bool queuedBeforeLoad = receipts.TryGetValue(clan.StringId, out int scheduledYear);
            if (queuedBeforeLoad && scheduledYear < year - 1)
            {
                CloseMarriageOpportunity(clan, household);
                queuedBeforeLoad = false;
            }
            if (!queuedBeforeLoad && (household ? !ShouldEvaluateOpportunity(clan, true) : !ShouldEvaluateToday(clan))) return;

            var last = household ? _lastHouseholdEvaluationYear : _lastHouseEvaluationYear;
            var pendingYears = household ? _pendingHouseholdMarriageYear : _pendingMarriageYear;
            Hero hero = FindMarriageInitiator(clan, household);
            if (hero == null) { _yearlySummary.AvailabilityDeferrals++; return; }
            float chance = BellumMarriageStrategyHelper.CalculateMarriageOpportunity(hero, household, out float dynasticNeed);
            bool continuing = queuedBeforeLoad || pendingYears.TryGetValue(clan.StringId, out int pending) && pending == year;
            if (!continuing)
            {
                last[clan.StringId] = year;
                float roll = MBRandom.RandomFloat;
                _yearlySummary.RecordEligibleInitiator(hero, household);
                TraceMarriage($"evaluating {HeroLabel(hero)}; purpose={(household ? "household" : "dynasty")}; cycleDays={_reviewDays}; need={dynasticNeed:0.##}; cycleChance={chance:P0}; roll={roll:P0}.");
                if (chance <= 0f || roll > chance)
                {
                    _yearlySummary.ChanceRollFailed++;
                    CloseMarriageOpportunity(clan, household);
                    return;
                }
                _yearlySummary.MarriageAttemptsRolled++;
                pendingYears[clan.StringId] = year;
                (household ? _householdSearchCount : _marriageSearchCount)[clan.StringId] = 0;
            }
            ScheduleMarriageSearch(clan, household, hero, dynasticNeed, queuedBeforeLoad ? scheduledYear : year);
        }

        private static Hero FindMarriageInitiator(Clan clan, bool household)
        {
            var members = HouseholdMembership.Members(clan).Where(h => HouseholdMembership.IsFamily(h) != household).ToList();
            return members.FirstOrDefault(BellumMarriageStrategyHelper.IsStrategicMarriageInitiator)
                ?? members.FirstOrDefault(BellumMarriageStrategyHelper.MarriageProspectEligible)
                ?? (!household && BetrothalBehavior.Instance != null && BetrothalBehavior.CanArrange
                    ? members.FirstOrDefault(BetrothalBehavior.Potential) : null);
        }

        private void FinishMarriageOpportunity(Clan clan, bool household, Hero hero, float dynasticNeed,
            BellumMarriageMatch bestCandidate, BellumMarriageEvaluationStats evaluationStats)
        {
            var counts = household ? _householdSearchCount : _marriageSearchCount;
            var nextDays = household ? _nextHouseholdSearchDay : _nextMarriageSearchDay;
            counts.TryGetValue(clan.StringId, out int searches);
            counts[clan.StringId] = searches + 1;
            nextDays[clan.StringId] = CurrentDay + 3;
            _yearlySummary.Searches++;
            _yearlySummary.Merge(evaluationStats);
            if (bestCandidate == null)
            {
                _yearlySummary.NoValidMatchFound++;
                if (evaluationStats.LegalPairs == 0) _yearlySummary.NoLegalPairSearches++;
                else _yearlySummary.RefusedPairSearches++;
                if (!household) _yearlySummary.RecordEndangeredUnmatched(clan, dynasticNeed);
                TraceMarriage($"no marriage accepted; house={clan.StringId}; purpose={(household ? "household" : "dynasty")}; legal_pairs={evaluationStats.LegalPairs}; first_refused={evaluationStats.FirstHouseRefused}; second_refused={evaluationStats.SecondHouseRefused}; best_rejected={evaluationStats.BestRejectedScore}; temporary_participants={evaluationStats.TemporaryParticipants}.");
                var refused = evaluationStats.ClosestRefusedMatch;
                if (refused != null) TraceMarriage($"closest refused pair: {HeroLabel(refused.Suitor)} + {HeroLabel(refused.Candidate)}; reasons={FormatReasons(refused)}.");
                if (evaluationStats.LegalPairs > 0 || evaluationStats.TemporaryParticipants == 0 && !evaluationStats.MarketHasTemporaryParticipants)
                    CloseMarriageOpportunity(clan, household);
                return;
            }

            int threshold = BellumCivileOptions.MarriageAcceptanceThreshold;
            TraceMarriage(
                $"best candidate for {HeroLabel(hero)} is {HeroLabel(bestCandidate.Candidate)}; score={bestCandidate.Score:0}; threshold={threshold}; reasons={FormatReasons(bestCandidate)}.");

            BellumMarriageMatch match = bestCandidate.Score >= threshold ? bestCandidate : null;
            if (match == null)
            {
                CloseMarriageOpportunity(clan, household);
                _yearlySummary.BestMatchBelowThreshold++;
                _yearlySummary.RecordRejectedScore(bestCandidate.Score);
                if (!household) _yearlySummary.RecordEndangeredUnmatched(hero.Clan, dynasticNeed);
                TraceMarriage($"skipped {HeroLabel(hero)}: best score below threshold.");
                return;
            }

            // The search can span several ticks. Recheck the winning pair against live state.
            match = BellumMarriageStrategyHelper.RevalidateScheduledMarriage(match, household, CanSendPlayerOffer());
            if (match == null) return;

            if (!BellumMarriageStrategyHelper.MarriageParticipantReady(match.Suitor)
                || !BellumMarriageStrategyHelper.MarriageParticipantReady(match.Candidate))
            {
                QueueMarriageProspect(clan, match);
                CloseMarriageOpportunity(clan, household);
                return;
            }

            CompleteStrategicMatch(clan, match, hero, dynasticNeed);
        }

        private void CompleteStrategicMatch(Clan clan, BellumMarriageMatch match, Hero hero, float dynasticNeed)
        {
            if (!BellumMarriageStrategyHelper.MarriageParticipantReady(match.Suitor)
                || !BellumMarriageStrategyHelper.MarriageParticipantReady(match.Candidate)) return;
            if (match.Outcome?.StillMatches() != true
                || !BellumMarriageModel.CanPropose(match.Suitor, match.Candidate))
            {
                _yearlySummary.VanillaModelRejectedBellumMatch++;
                _yearlySummary.RecordRejectedScore(match.Score);
                if (!match.HouseholdOpportunity) _yearlySummary.RecordEndangeredUnmatched(hero.Clan, dynasticNeed);
                TraceMarriage($"skipped {HeroLabel(hero)} + {HeroLabel(match.Candidate)}: household terms or marriage eligibility changed before execution.");
                return;
            }

            if (match.Suitor.Clan == Clan.PlayerClan || match.Candidate.Clan == Clan.PlayerClan)
            {
                if (TrySendCourtMarriageOffer(match)) CloseMarriageOpportunity(clan, match.HouseholdOpportunity);
                return;
            }

            Clan destination = match.Outcome.Destination;
            Clan sending = destination == match.Outcome.FirstHouse ? match.Outcome.SecondHouse : match.Outcome.FirstHouse;
            Hero holder = destination == match.Outcome.FirstHouse ? match.Candidate : match.Suitor;
            if (!MarriageEstate.Valid(match.Estate, destination, holder, holder == match.Candidate ? match.Suitor : match.Candidate,
                match.Outcome.Separate)) return;
            var payment = MarriagePayments.Reserve(match.Suitor, match.Candidate, destination, sending, match.Dowry);
            if (payment == null) return;
            payment.PromiseEstate(match.Estate, holder);
            CloseMarriageOpportunity(clan, match.HouseholdOpportunity);
            try
            {
                using (payment)
                using (new NpcMarriageClanContext(match.Suitor, match.Candidate, match.Outcome.Destination, match.Outcome.Separate))
                    MarriageAction.Apply(match.Suitor, match.Candidate);
            }
            catch (Exception ex)
            {
                BellumCivileLogger.Log($"Strategic marriage action failed; first={match.Suitor.StringId}; second={match.Candidate.StringId}; error={ex}");
                return;
            }
            if (!payment.Settled)
            {
                TraceMarriage("marriage outcome did not match its forecast; completion not recorded.");
                return;
            }
            _yearlySummary.RecordCompletedMarriage(match);
            BellumCivileLogger.Log(
                $"Strategic marriage: {match.Suitor.StringId} ({match.Outcome.FirstHouse.StringId}) + {match.Candidate.StringId} ({match.Outcome.SecondHouse.StringId}); score={match.Score:0}; reasons={string.Join(", ", match.Reasons)}.");
            TraceMarriage($"completed strategic marriage: {HeroLabel(match.Suitor)} + {HeroLabel(match.Candidate)}; score={match.Score:0}; reasons={FormatReasons(match)}.");

        }

        private bool TrySendPlayerMarriageOffer(BellumMarriageMatch match)
        {
            if (match?.Suitor?.Clan != Clan.PlayerClan && match?.Candidate?.Clan != Clan.PlayerClan)
                return false;

            int threshold = BellumCivileOptions.MarriageAcceptanceThreshold;
            if (match.Score < threshold)
            {
                _yearlySummary.BestMatchBelowThreshold++;
                _yearlySummary.RecordRejectedScore(match.Score);
                TraceMarriage($"player-clan match skipped: score={match.Score:0} threshold={threshold:0}; {HeroLabel(match.Suitor)} + {HeroLabel(match.Candidate)}; reasons={FormatReasons(match)}.");
                return true;
            }

            if (CurrentDay - _lastPlayerOfferDay < C.MarriagePlayerOfferCooldownDays)
            {
                TraceMarriage($"player-clan match held by global player-offer cooldown: {HeroLabel(match.Suitor)} + {HeroLabel(match.Candidate)}; score={match.Score:0}; reasons={FormatReasons(match)}.");
                return true;
            }

            MarriageOfferCampaignBehavior offerBehavior = Campaign.Current.CampaignBehaviorManager.GetBehavior<MarriageOfferCampaignBehavior>();
            if (offerBehavior == null)
            {
                TraceMarriage("player-clan match skipped: vanilla MarriageOfferCampaignBehavior was not available.");
                return true;
            }

            if (HasActiveMarriageOffer(offerBehavior))
            {
                TraceMarriage($"player-clan match held: another marriage offer is already active; {HeroLabel(match.Suitor)} + {HeroLabel(match.Candidate)}.");
                return true;
            }

            Hero playerClanHero = match.Suitor.Clan == Clan.PlayerClan ? match.Suitor : match.Candidate;
            Hero otherClanHero = match.Suitor.Clan == Clan.PlayerClan ? match.Candidate : match.Suitor;
            if (playerClanHero == null || otherClanHero == null || playerClanHero.Clan != Clan.PlayerClan || otherClanHero.Clan == Clan.PlayerClan)
                return true;

            if (offerBehavior.IsHeroEngaged(playerClanHero) || offerBehavior.IsHeroEngaged(otherClanHero))
            {
                TraceMarriage($"player-clan match skipped: one hero is already engaged; {HeroLabel(playerClanHero)} + {HeroLabel(otherClanHero)}.");
                return true;
            }

            if (!PlayerMarriageAgreementBehavior.TryCreateOffer(match)) return true;
            _lastPlayerOfferDay = CurrentDay;
            _yearlySummary.RecordPlayerOffer(match);
            if (match.RoutineRank.HasValue)
                _yearlySummary.RecordRoutineOffer(match.Outcome.Destination == Clan.PlayerClan, false, match.MatrilinealReason);
            BellumCivileLogger.Log(
                $"Strategic player marriage offer: player={playerClanHero.StringId} ({playerClanHero.Clan?.StringId}) other={otherClanHero.StringId} ({otherClanHero.Clan?.StringId}); score={match.Score:0}; reasons={string.Join(", ", match.Reasons)}.");
            TraceMarriage($"sending player offer: {HeroLabel(playerClanHero)} + {HeroLabel(otherClanHero)}; score={match.Score:0}; threshold={threshold:0}; reasons={FormatReasons(match)}.");

            return true;
        }

        private void FlushSummaryIfYearChanged()
        {
            int daysPerYear = GetCampaignDaysInYear();
            int currentYearIndex = (int)(CampaignTime.Now.ToDays / daysPerYear);
            if (_summaryYearIndex < 0)
            {
                _summaryYearIndex = currentYearIndex;
                return;
            }

            if (currentYearIndex == _summaryYearIndex)
                return;

            if (_yearlySummary.HasActivity)
                BellumCivileDebug.TraceYearlyReport(
                    "marriage",
                    _yearlySummary.Format(_summaryYearIndex, daysPerYear, CountRulingClansWithLowMarriageReserve()));

            _yearlySummary = new MarriageYearlySummary();
            _summaryYearIndex = currentYearIndex;
        }

        private bool ShouldEvaluateToday(Clan clan) => ShouldEvaluateOpportunity(clan, false);

        private bool ShouldEvaluateOpportunity(Clan clan, bool household)
        {
            if (!CanScheduleClan(clan)) return false;
            int year = CurrentReviewIndex;
            int days = _reviewDays;
            int offset = MarriageOutcome.AnnualOffset(clan.StringId, days);
            if (household) offset = (offset + Math.Max(1, days / 2)) % days;
            if (!MarriageMatchmakingRules.InWindow(CurrentDay - _reviewStartDay, days, offset))
            { CloseMarriageOpportunity(clan, household); return false; }
            var last = household ? _lastHouseholdEvaluationYear : _lastHouseEvaluationYear;
            var pendingYears = household ? _pendingHouseholdMarriageYear : _pendingMarriageYear;
            var counts = household ? _householdSearchCount : _marriageSearchCount;
            var nextDays = household ? _nextHouseholdSearchDay : _nextMarriageSearchDay;
            if (!last.TryGetValue(clan.StringId, out int previous) || previous != year) return true;
            return pendingYears.TryGetValue(clan.StringId, out int pending) && pending == year
                && counts.TryGetValue(clan.StringId, out int count) && count < 3
                && nextDays.TryGetValue(clan.StringId, out int next) && CurrentDay >= next;
        }

        private void CloseMarriageSearch(Clan clan) => CloseMarriageOpportunity(clan, false);

        private void CloseMarriageOpportunity(Clan clan, bool household)
        {
            ScheduledMarriageReceipts(household).Remove(clan.StringId);
            (household ? _pendingHouseholdMarriageYear : _pendingMarriageYear).Remove(clan.StringId);
            (household ? _nextHouseholdSearchDay : _nextMarriageSearchDay).Remove(clan.StringId);
            (household ? _householdSearchCount : _marriageSearchCount).Remove(clan.StringId);
        }

        internal void RecordCourtMarriageOpportunity(Clan house, BellumMarriageMatch match, bool married)
        {
            _lastHouseEvaluationYear[house.StringId] = CurrentReviewIndex;
            CloseMarriageSearch(house);
            if (married) _yearlySummary.RecordCompletedMarriage(match);
        }

        private static int GetCampaignDaysInYear()
        {
            return Math.Max(1, CampaignTime.DaysInYear > 0 ? CampaignTime.DaysInYear : C.MarriageStrategyDaysPerYear);
        }

        private bool CanSendPlayerOffer()
        {
            if (CurrentDay - _lastPlayerOfferDay < C.MarriagePlayerOfferCooldownDays) return false;
            if (BetrothalBehavior.Instance?.HasIncomingOffer == true) return false;
            var offers = Campaign.Current.GetCampaignBehavior<MarriageOfferCampaignBehavior>();
            return offers != null && !HasActiveMarriageOffer(offers) && LastNativeOffer != null
                && ((CampaignTime)LastNativeOffer.GetValue(offers)).ElapsedDaysUntilNow >= C.MarriagePlayerOfferCooldownDays;
        }

        private static int CurrentDay => (int)CampaignTime.Now.ToDays;

        private static bool HasActiveMarriageOffer(MarriageOfferCampaignBehavior offerBehavior)
        {
            if (offerBehavior == null || IsThereActiveOfferGetter == null)
                return true;

            try
            {
                return IsThereActiveOfferGetter.Invoke(offerBehavior, null) is bool active && active;
            }
            catch
            {
                return true;
            }
        }

        private static void TraceMarriage(string message)
        {
            BellumCivileDebug.TraceIfEnabled("marriage", message, requestInGameDisplay: true);
        }

        private static string HeroLabel(Hero hero)
        {
            if (hero == null)
                return "null";

            return $"{hero.StringId}({hero.Name}, clan={hero.Clan?.StringId ?? "none"})";
        }

        private static string FormatReasons(BellumMarriageMatch match)
        {
            return match?.Reasons != null && match.Reasons.Count > 0
                ? string.Join(", ", match.Reasons)
                : "none";
        }

        private static int CountRulingClansWithLowMarriageReserve()
        {
            return Kingdom.All.Count(k => k != null
                                       && !k.IsEliminated
                                       && BellumMarriageStrategyHelper.MarriagePoliticalRealm(k.RulingClan) == k
                                       && CountUnmarriedAdultNobles(k.RulingClan) < C.MarriageRoyalMinimumSpareAdultsForForeign);
        }

        private static int CountUnmarriedAdultNobles(Clan clan)
        {
            if (clan == null)
                return 0;

            return clan.Heroes.Count(h => BellumMarriageStrategyHelper.HouseholdMarriageProspect(h)
                && (h == clan.Leader || SuccessionLawHelper.IsBloodRelative(h, clan.Leader)));
        }

        private sealed class MarriageYearlySummary
        {
            private readonly HashSet<string> _checkedClans = new HashSet<string>();
            private readonly HashSet<string> _endangeredUnmatchedClans = new HashSet<string>();

            public int EligibleUnmarriedNoblesFound;
            public int DynastyOpportunities, HouseholdOpportunities;
            public int FamilyPairs, RetainerPairs, MixedPairs;
            public int MarriageAttemptsRolled;
            public int Searches, AvailabilityDeferrals;
            public int MarriageMarketBuilds, PeakSearchQueue;
            private long _scheduledWork;
            private int _peakHourlyWork;
            private double _scheduledMilliseconds, _peakHourlyMilliseconds;
            public int NoLegalPairSearches, RefusedPairSearches;
            public int ChanceRollFailed;
            public int BellumMarriagesCompleted;
            public int PlayerMarriageOffersSent;
            public int BetrothalOffersOrPledges;
            private int _incomingSpouseOffers, _outgoingSpouseOffers, _playerBetrothalOffers;
            private int _matrilinealForSuccession, _matrilinealForSurvival;
            public int VanillaModelRejectedBellumMatch;
            public int NoValidMatchFound;
            public int BestMatchBelowThreshold;
            public int DynasticSurvivalMarriages;
            public int SameRealmPoliticalMarriages;
            public int RoyalVassalPacificationMarriages;
            public int ForeignRoyalAllianceMarriages;
            public int SameCultureMarriages;
            public int CrossCultureMarriages;
            public int AcceptedScoreTotal;
            public float HighestAcceptedScore;
            public float HighestRejectedScore;
            public BellumMarriageEvaluationStats Rejections { get; } = new BellumMarriageEvaluationStats();

            public bool HasActivity => AvailabilityDeferrals > 0 || EligibleUnmarriedNoblesFound > 0
                                    || MarriageAttemptsRolled > 0
                                    || BellumMarriagesCompleted > 0
                                    || PlayerMarriageOffersSent > 0
                                    || BetrothalOffersOrPledges > 0
                                    || NoValidMatchFound > 0
                                    || BestMatchBelowThreshold > 0;

            public void RecordEligibleInitiator(Hero hero, bool household)
            {
                EligibleUnmarriedNoblesFound++;
                if (household) HouseholdOpportunities++; else DynastyOpportunities++;
                if (hero?.Clan != null)
                    _checkedClans.Add(hero.Clan.StringId);
            }

            public void Merge(BellumMarriageEvaluationStats stats)
            {
                Rejections.Merge(stats);
            }

            public void RecordScheduledSearchTick(int work, double milliseconds)
            {
                _scheduledWork += work;
                _peakHourlyWork = Math.Max(_peakHourlyWork, work);
                _scheduledMilliseconds += milliseconds;
                _peakHourlyMilliseconds = Math.Max(_peakHourlyMilliseconds, milliseconds);
            }

            public void RecordCompletedMarriage(BellumMarriageMatch match)
            {
                if (match == null)
                    return;

                BellumMarriagesCompleted++;
                RecordMatrilinealOutcome(match.MatrilinealReason);
                RecordPairClass(match);
                AcceptedScoreTotal += (int)match.Score;
                HighestAcceptedScore = MathF.Max(HighestAcceptedScore, match.Score);

                if (match.HasDynasticContinuity)
                    DynasticSurvivalMarriages++;

                if (match.IsDomestic)
                    SameRealmPoliticalMarriages++;

                if (match.HasRoyalPolitics)
                    RoyalVassalPacificationMarriages++;

                if (match.HasForeignPolitics)
                    ForeignRoyalAllianceMarriages++;

                if (match.Suitor?.Culture != null && match.Suitor.Culture == match.Candidate?.Culture)
                    SameCultureMarriages++;
                else
                    CrossCultureMarriages++;
            }

            public void RecordPlayerOffer(BellumMarriageMatch match)
            {
                PlayerMarriageOffersSent++;
                RecordPairClass(match);
                RecordAcceptedOrOfferedType(match);
            }

            public void RecordRoutineOffer(bool playerReceives, bool betrothal, MatrilinealJustification reason)
            {
                if (playerReceives) _incomingSpouseOffers++; else _outgoingSpouseOffers++;
                if (betrothal) _playerBetrothalOffers++;
                RecordMatrilinealOutcome(reason);
            }

            public void RecordMatrilinealOutcome(MatrilinealJustification reason)
            {
                if (reason == MatrilinealJustification.LawfulSuccession) _matrilinealForSuccession++;
                if (reason == MatrilinealJustification.EndangeredLine) _matrilinealForSurvival++;
            }

            private void RecordPairClass(BellumMarriageMatch match)
            {
                if (match?.PairClass == "family") FamilyPairs++;
                else if (match?.PairClass == "retainers") RetainerPairs++;
                else if (match?.PairClass == "mixed") MixedPairs++;
            }

            private void RecordAcceptedOrOfferedType(BellumMarriageMatch match)
            {
                if (match == null)
                    return;

                if (match.HasDynasticContinuity)
                    DynasticSurvivalMarriages++;

                if (match.IsDomestic)
                    SameRealmPoliticalMarriages++;

                if (match.HasRoyalPolitics)
                    RoyalVassalPacificationMarriages++;

                if (match.HasForeignPolitics)
                    ForeignRoyalAllianceMarriages++;

                if (match.Suitor?.Culture != null && match.Suitor.Culture == match.Candidate?.Culture)
                    SameCultureMarriages++;
                else
                    CrossCultureMarriages++;
            }

            public void RecordRejectedScore(float score)
            {
                HighestRejectedScore = MathF.Max(HighestRejectedScore, score);
            }

            public void RecordEndangeredUnmatched(Clan clan, float dynasticNeed)
            {
                if (clan != null && dynasticNeed >= C.MarriageNeedNoFertileCouple)
                    _endangeredUnmatchedClans.Add(clan.StringId);
            }

            public string Format(int yearIndex, int daysPerYear, int rulingClansWithLowMarriageReserve)
            {
                int averageScore = BellumMarriagesCompleted > 0 ? AcceptedScoreTotal / BellumMarriagesCompleted : 0;
                return "yearly summary "
                    + $"year_index={yearIndex} days_per_year={daysPerYear} "
                    + $"checked_clans={_checkedClans.Count} initiating_heroes={EligibleUnmarriedNoblesFound} searches={Searches} availability_deferrals={AvailabilityDeferrals} "
                    + $"chance_failed={ChanceRollFailed} attempts={MarriageAttemptsRolled} completed={BellumMarriagesCompleted} player_offers={PlayerMarriageOffersSent} "
                    + $"opportunities: dynasty={DynastyOpportunities} household={HouseholdOpportunities}; pairs_completed_or_offered: family={FamilyPairs} retainers={RetainerPairs} mixed={MixedPairs}; "
                    + $"types: dynastic={DynasticSurvivalMarriages} same_realm={SameRealmPoliticalMarriages} royal_pacification={RoyalVassalPacificationMarriages} foreign_alliance={ForeignRoyalAllianceMarriages} same_culture={SameCultureMarriages} cross_culture={CrossCultureMarriages}; "
                    + $"outcomes: no_match={NoValidMatchFound} no_legal_pair_searches={NoLegalPairSearches} house_refusal_searches={RefusedPairSearches} low_score={BestMatchBelowThreshold} vanilla_rejected={VanillaModelRejectedBellumMatch}; "
                    + $"search_evaluations: participants={Rejections.ParticipantChecks} eligible={Rejections.EligibleParticipants} temporary={Rejections.TemporaryParticipants} legal_pairs={Rejections.LegalPairs} accepted_pairs={Rejections.AcceptedPairs} unaffordable_pairs={Rejections.UnaffordablePairs} first_refused={Rejections.FirstHouseRefused} second_refused={Rejections.SecondHouseRefused} best_rejected={(float.IsNegativeInfinity(Rejections.BestRejectedScore) ? "none" : Rejections.BestRejectedScore.ToString("0"))}; "
                    + $"scheduled_searches: roster_builds={MarriageMarketBuilds} work={_scheduledWork} peak_hour_work={_peakHourlyWork} peak_queue={PeakSearchQueue} total_ms={_scheduledMilliseconds:0.##} peak_hour_ms={_peakHourlyMilliseconds:0.##}; "
                    + $"geography: distant_passes={Rejections.DistantPasses} distant_pair_checks={Rejections.DistantPairChecks}; "
                    + $"betrothals: proposed_or_accepted={BetrothalOffersOrPledges} legal_pairs={Rejections.BetrothalLegalPairs} distant_pairs={Rejections.DistantBetrothalPairs}; "
                    + $"routine_offers: joins_player={_incomingSpouseOffers} leaves_player={_outgoingSpouseOffers} player_betrothals={_playerBetrothalOffers} usefulness_filtered={Rejections.PlayerOffersFiltered}; matrilineal: succession={_matrilinealForSuccession} survival={_matrilinealForSurvival}; "
                    + $"rejections: already_married={Rejections.RejectedAlreadyMarried} too_young={Rejections.RejectedTooYoung} female_above_max={Rejections.RejectedFemaleAboveMaxAge} player_clan={Rejections.RejectedPlayerClan} minor_or_neutral={Rejections.RejectedMinorMercenaryOrNeutralClan} eliminated={Rejections.RejectedEliminatedClan} invalid={Rejections.RejectedInvalidOrInactiveHero} no_kingdom={Rejections.RejectedNoKingdom} war={Rejections.RejectedKingdomAtWar} war_kingdom_skips={Rejections.KingdomsSkippedAtWar} civil_war={Rejections.RejectedOppositeCivilWarSides} cannot_marry={Rejections.RejectedCannotMarry} vanilla_model={Rejections.RejectedVanillaModel} other={Rejections.RejectedOther}; "
                    + $"health: endangered_unmatched={_endangeredUnmatchedClans.Count} ruling_low_reserve={rulingClansWithLowMarriageReserve} avg_score={averageScore} highest_accepted={HighestAcceptedScore:0} highest_rejected={HighestRejectedScore:0}.";
            }
        }
    }
}
