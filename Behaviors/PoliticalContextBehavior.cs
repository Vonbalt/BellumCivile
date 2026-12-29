using TaleWorlds.CampaignSystem;

namespace BellumCivile.Behaviors
{
    internal sealed partial class PoliticalContextBehavior : CampaignBehaviorBase
    {
        private static CalradiaPolitics _api;
        private static bool? _sixthSeatMode;
        internal static bool HasFaith => _api?.HasFaith == true;
        internal static bool HasTraits => _api?.HasTraits == true;
        internal static bool FaithProviderPresent { get; private set; }
        internal static bool FaithUnavailable => Started && (!FaithProviderPresent || _api?.FaithInactive == true);
        internal static bool Started { get; private set; }

        public override void RegisterEvents()
        {
            Clear();
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, Start);
            CampaignEvents.OnAfterSessionLaunchedEvent.AddNonSerializedListener(this, _ => Refresh(hourly: false));
            CampaignEvents.HourlyTickEvent.AddNonSerializedListener(this, () => Refresh(hourly: true));
            CampaignEvents.OnSettlementOwnerChangedEvent.AddNonSerializedListener(this, (s, open, owner, former, captor, detail) => Chaplaincy.MarkDirty());
            CampaignEvents.OnSettlementOwnerChangedEvent.AddNonSerializedListener(this, OnSacredConquest);
            CampaignEvents.OnClanChangedKingdomEvent.AddNonSerializedListener(this, (clan, from, to, detail, notify) => Chaplaincy.MarkDirty());
        }

        public override void SyncData(IDataStore dataStore) { }

        private void Start(CampaignGameStarter starter)
        {
            Clear();
            var traits = FindApi(CalradiaPolitics.TraitsApi);
            var faith = FindApi(CalradiaPolitics.FaithApi);
            Started = true;
            FaithProviderPresent = faith != null;
            if (traits == null && faith == null) return;
            var relations = Campaign.Current?.GetCampaignBehavior<DynamicRelationBehavior>();
            _api = new CalradiaPolitics(traits, faith, id =>
            {
                relations?.InvalidateFaith(id);
                Chaplaincy.MarkDirty();
            });
            Chaplaincy.Sync(_api);
            if (faith != null) Patches.FaithRealmTracking.Install(faith.Assembly);
            BellumCivileLogger.Log($"Political integrations at launch: traits={_api.HasTraits}; faith={_api.HasFaith}.");
        }

        private static void Refresh(bool hourly)
        {
            _api?.Refresh(hourly);
            Chaplaincy.Sync(_api);
            if (_sixthSeatMode != Chaplaincy.Enabled && (HasFaith || FaithUnavailable))
            {
                Campaign.Current?.GetCampaignBehavior<PrivyCouncilBehavior>()?.ReconcileSixthSeat();
                _sixthSeatMode = Chaplaincy.Enabled;
            }
            if (Chaplaincy.Enabled)
                Chaplaincy.Refresh(Campaign.Current?.GetCampaignBehavior<PrivyCouncilBehavior>());
        }

        internal static System.Type FindApi(string name)
        {
            try { return ModIntegrationHelper.FindLoadedType(name); }
            catch (System.Exception ex)
            {
                BellumCivileLogger.Log($"Cannot load optional provider {name}: {ex.Message}");
                return null;
            }
        }

        internal static void Clear()
        {
            _api?.Dispose();
            Chaplaincy.Clear();
            _sixthSeatMode = null;
            _api = null;
            Started = false;
            FaithProviderPresent = false;
        }

        internal static PoliticalTraits For(Hero hero) =>
            _api?.HasTraits == true && hero != null ? _api.Traits(hero.StringId, (int)CampaignTime.Now.ToDays) : default;

        // Presentation only. The provider may show a false reputation, never use it for AI.
        internal static bool Known(Hero hero, string trait) => hero == null || _api?.Known(hero.StringId, trait) != false;
        internal const string PrivateInclinations = "{=BC_PersonalPrivate}Private inclinations";

        internal static void Parley()
        {
            if (HasTraits) _api.Parley(Hero.OneToOneConversationHero?.StringId);
        }

        internal static void CrownFavor(Kingdom realm, Clan recipient)
        {
            var memory = DynamicRelationBehavior.Instance;
            if (!HasTraits || memory == null || !BellumCivileOptions.EnableDynamicRelationDrift ||
                realm?.Leader == null || recipient?.Leader == null || realm.RulingClan == recipient ||
                BellumKingdomVisibilityHelper.IsTemporaryBellumKingdom(realm)) return;
            foreach (var house in realm.Clans)
            {
                var lord = house.Leader;
                if (lord == null || house == recipient || house == realm.RulingClan || house == Clan.PlayerClan ||
                    !CourtMembershipEligibility.CanBelong(house, realm) || !For(lord).Jealous ||
                    lord.GetRelation(recipient.Leader) > -40 ||
                    memory.HasActivePersonalMemory(lord, realm.Leader, RelationMemorySources.FavoredRival)) continue;
                RelationMemoryService.ApplyChange(lord, realm.Leader, -3, false, RelationMemorySources.FavoredRival,
                    30f / CampaignTime.DaysInYear, RelationMemoryScope.Personal, recipient.Name.ToString());
            }
        }

        internal static int VoteChange(Hero voter, bool switching) => switching ? For(voter).ChangeVote : 0;

        internal static string FaithName(string faith) => HasFaith ? _api.FaithName(faith) : "";
        internal static string Faith(Hero hero) => HasFaith ? _api.Faith(hero?.StringId) : "";
        internal static string Devotion(Hero hero) => HasFaith ? _api.Devotion(hero?.StringId) : "";
        internal static FaithAffinity Compare(string faith, Hero hero) =>
            HasFaith ? _api.Compare(faith, Faith(hero)) : FaithAffinity.Unknown;

        internal static FaithAffinity Relationship(Hero first, Hero second) =>
            HasFaith
                ? _api.Compare(_api.Faith(first?.StringId), _api.Faith(second?.StringId))
                : FaithAffinity.Unknown;
    }
}
