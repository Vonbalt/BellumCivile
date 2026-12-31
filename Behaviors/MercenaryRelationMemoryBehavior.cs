using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.SaveSystem;

namespace BellumCivile.Behaviors
{
    internal sealed class CompanyServiceRecord
    {
        [SaveableField(1)] internal Clan Company;
        [SaveableField(2)] internal Kingdom Employer;
        [SaveableField(3)] internal double Completed;
        [SaveableField(4)] internal double Started = -1;

        internal double Days(double today) => Completed + (Started < 0 ? 0 : Math.Max(0, today - Started));
    }

    /// <summary>
    /// Records the political history shared by mercenary houses and their employers without
    /// turning temporary civil-war transfers into lasting favors or grievances.
    /// </summary>
    public sealed class MercenaryRelationMemoryBehavior : CampaignBehaviorBase
    {
        private const float ServiceMemoryYears = 3f;
        private const float LongServiceMemoryYears = 5f;
        private const float SettledContractMemoryYears = 3f;
        internal const int LongServiceDays = 100;
        internal const int ExperiencedDays = 50;
        internal const int RenownedRealms = 3;

        private List<CompanyServiceRecord> _service = new List<CompanyServiceRecord>();
        private readonly Dictionary<Clan, List<CompanyServiceRecord>> _byCompany = new Dictionary<Clan, List<CompanyServiceRecord>>();

        private Dictionary<string, float> _contractStartDaysByClanId = new Dictionary<string, float>(StringComparer.Ordinal);
        private readonly HashSet<string> _honorablySettledDepartures = new HashSet<string>(StringComparer.Ordinal);

        public static MercenaryRelationMemoryBehavior Instance { get; private set; }

        public MercenaryRelationMemoryBehavior()
        {
            Instance = this;
        }

        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
            CampaignEvents.OnClanChangedKingdomEvent.AddNonSerializedListener(this, OnClanChangedKingdom);
            // Native service can also end on becoming a vassal, without a LeaveAsMercenary notification.
            CampaignEvents.OnMercenaryServiceStartedEvent.AddNonSerializedListener(this, (clan, _) =>
            {
                if (RecordsService(clan)) BeginService(clan, clan.Kingdom, CampaignTime.Now.ToDays);
            });
            CampaignEvents.OnMercenaryServiceEndedEvent.AddNonSerializedListener(this, (clan, _) =>
                EndService(clan, CampaignTime.Now.ToDays));
        }

        public override void SyncData(IDataStore dataStore)
        {
            dataStore.SyncData("BellumCivile_MercenaryRelationContractStarts", ref _contractStartDaysByClanId);
            dataStore.SyncData("BC_CompanyServiceByRealm", ref _service);
            if (dataStore.IsLoading)
            {
                _service = _service ?? new List<CompanyServiceRecord>();
                _byCompany.Clear();
                _service.RemoveAll(record => record?.Company == null || record.Employer == null);
                foreach (var record in _service) Index(record);
            }
            EnsureCollectionsInitialized();
            Instance = this;
        }

        private static bool RecordsService(Clan clan) => clan?.Kingdom != null && clan.IsUnderMercenaryService
            && DynamicRelationBehavior.IsRelationshipMercenaryClan(clan)
            && !BellumKingdomVisibilityHelper.IsTemporaryBellumKingdom(clan.Kingdom);

        private void Index(CompanyServiceRecord record)
        {
            if (!_byCompany.TryGetValue(record.Company, out var entries))
                _byCompany[record.Company] = entries = new List<CompanyServiceRecord>();
            entries.Add(record);
        }

        internal void BeginService(Clan clan, Kingdom realm, double day)
        {
            CompanyServiceRecord current = null;
            if (_byCompany.TryGetValue(clan, out var entries))
                foreach (var record in entries)
                {
                    if (record.Employer == realm) current = record;
                    else if (record.Started >= 0) Complete(record, day);
                }
            if (current == null)
            {
                current = new CompanyServiceRecord { Company = clan, Employer = realm };
                _service.Add(current);
                Index(current);
            }
            if (current.Started < 0) current.Started = day;
        }

        private static void Complete(CompanyServiceRecord record, double day)
        {
            record.Completed = record.Days(day);
            record.Started = -1;
        }

        internal void EndService(Clan clan, double day)
        {
            if (clan == null || !_byCompany.TryGetValue(clan, out var entries)) return;
            foreach (var record in entries)
                if (record.Started >= 0) Complete(record, day);
        }

        internal (bool Experienced, bool Renowned, bool Established) Reputation(Clan clan, Kingdom local, double day)
        {
            if (!_byCompany.TryGetValue(clan, out var entries)) return default;
            double total = 0;
            int realms = 0;
            bool established = false;
            foreach (var record in entries)
            {
                double days = record.Days(day);
                total += days;
                if (days >= ExperiencedDays) realms++;
                if (record.Employer == local && days >= LongServiceDays) established = true;
            }
            return (total >= ExperiencedDays, realms >= RenownedRealms, established);
        }

        internal void MarkPlayerDebtPaid(Clan mercenaryClan)
        {
            if (mercenaryClan != null && DynamicRelationBehavior.IsRelationshipMercenaryClan(mercenaryClan))
                _honorablySettledDepartures.Add(mercenaryClan.StringId);
        }

        internal static string GetRealmContext(Kingdom kingdom)
        {
            if (kingdom == null)
                return string.Empty;

            string conciseName = FeudalTitleDisplayHelper.ResolveConciseSovereignTitleName(kingdom);
            return string.IsNullOrWhiteSpace(conciseName) ? kingdom.Name?.ToString() ?? kingdom.StringId : conciseName;
        }

        private void OnSessionLaunched(CampaignGameStarter starter)
        {
            EnsureCollectionsInitialized();
            Instance = this;

            foreach (Clan clan in Clan.All)
            {
                if (!RecordsService(clan)) continue;
                // Older saves only know the start of the current contract.
                if (!_contractStartDaysByClanId.TryGetValue(clan.StringId, out float start))
                {
                    start = CurrentDay - Math.Max(0f, clan.LastFactionChangeTime.ElapsedDaysUntilNow);
                    _contractStartDaysByClanId[clan.StringId] = start;
                }
                BeginService(clan, clan.Kingdom, Math.Min(CurrentDay, Math.Max(0, start)));
            }
        }

        private void OnClanChangedKingdom(
            Clan clan,
            Kingdom oldKingdom,
            Kingdom newKingdom,
            ChangeKingdomAction.ChangeKingdomActionDetail detail,
            bool showNotification)
        {
            if (clan == null || !DynamicRelationBehavior.IsRelationshipMercenaryClan(clan))
                return;

            if (detail == ChangeKingdomAction.ChangeKingdomActionDetail.JoinAsMercenary)
            {
                if (oldKingdom != null && oldKingdom != newKingdom)
                    FinalizeContract(clan, oldKingdom, showNotification);
                StartContract(clan, newKingdom);
                return;
            }

            if (detail == ChangeKingdomAction.ChangeKingdomActionDetail.LeaveAsMercenary)
                FinalizeContract(clan, oldKingdom, showNotification);
        }

        private void StartContract(Clan mercenaryClan, Kingdom employerKingdom)
        {
            _honorablySettledDepartures.Remove(mercenaryClan.StringId);
            if (employerKingdom == null || BellumKingdomVisibilityHelper.IsTemporaryBellumKingdom(employerKingdom))
            {
                _contractStartDaysByClanId.Remove(mercenaryClan.StringId);
                return;
            }

            _contractStartDaysByClanId[mercenaryClan.StringId] = CurrentDay;
            ApplyHouseMemory(
                mercenaryClan,
                employerKingdom,
                5,
                RelationMemorySources.MercenaryService,
                ServiceMemoryYears);
        }

        private void FinalizeContract(Clan mercenaryClan, Kingdom employerKingdom, bool showNotification)
        {
            bool hadStart = _contractStartDaysByClanId.TryGetValue(mercenaryClan.StringId, out float startDay);
            _contractStartDaysByClanId.Remove(mercenaryClan.StringId);
            bool settledHonorably = _honorablySettledDepartures.Remove(mercenaryClan.StringId);

            if (!showNotification
                || employerKingdom == null
                || BellumKingdomVisibilityHelper.IsTemporaryBellumKingdom(employerKingdom))
            {
                return;
            }

            if (hadStart && CurrentDay - startDay >= LongServiceDays)
            {
                ApplyHouseMemory(
                    mercenaryClan,
                    employerKingdom,
                    3,
                    RelationMemorySources.LongMercenaryService,
                    LongServiceMemoryYears);
            }

            if (settledHonorably)
            {
                ApplyHouseMemory(
                    mercenaryClan,
                    employerKingdom,
                    3,
                    RelationMemorySources.MercenaryContractSettled,
                    SettledContractMemoryYears);
            }
        }

        private static void ApplyHouseMemory(
            Clan mercenaryClan,
            Kingdom employerKingdom,
            int relationChange,
            string sourceId,
            float durationYears)
        {
            Hero mercenaryLeader = mercenaryClan?.Leader;
            Hero employer = employerKingdom?.RulingClan?.Leader;
            if (mercenaryLeader == null || employer == null || mercenaryLeader == employer)
                return;

            RelationMemoryService.ApplyChange(
                mercenaryLeader,
                employer,
                relationChange,
                false,
                sourceId,
                durationYears,
                RelationMemoryScope.House,
                GetRealmContext(employerKingdom));
        }

        private void EnsureCollectionsInitialized()
        {
            if (_contractStartDaysByClanId == null)
                _contractStartDaysByClanId = new Dictionary<string, float>(StringComparer.Ordinal);
        }

        private static float CurrentDay => (float)CampaignTime.Now.ToDays;
    }
}
