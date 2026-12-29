using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BellumCivile.Behaviors;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.SaveSystem;
using C = BellumCivile.BellumCivileConstants;
using O = BellumCivile.BellumCivileOptions;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace BellumCivile
{
    public enum FactionType { Independence = 0, Abdication = 1, InstallRuler = 2, Royalists = 4, Glory = 5, Nobility = 6, Liberty = 7, CrownTitleClaim = 8, Tradition = 9 }

    public enum UltimatumResolution
    {
        Failed,
        PendingPlayerChoice,
        DemandsAccepted,
        RebellionStarted
    }

    /// <summary>
    /// Why did I do this file?
    /// To serve as the fundamental data structure of the mod, representing both armed rebellions and permanent ideological parties. It handles rosters, power calculations, and the execution of demands.
    /// </summary>
    public partial class FactionObject
    {
        private const int AcceptedUltimatumPacifiedDays = 30;

        [SaveableField(1)] private string _name;
        [SaveableField(2)] private Kingdom _parentKingdom;
        [SaveableField(3)] private Clan _leader;
        [SaveableField(4)] private List<Clan> _members;
        [SaveableField(5)] private FactionType _type;
        [SaveableField(6)] private float _discontent;
        [SaveableField(7)] private float _mood; 
        [SaveableField(8)] private Clan _loyalClan; 
        [SaveableField(9)] private CampaignTime _creationDate;
        [SaveableField(10)] private Kingdom _rebelKingdom;
        [SaveableField(11)] private string _rebelKingdomStringId;
        [SaveableField(12)] private List<Clan> _civilWarStartFiefClans;
        [SaveableField(13)] private List<int> _civilWarStartFiefCounts;
        [SaveableField(14)] private List<Clan> _civilWarStartInfluenceClans;
        [SaveableField(15)] private List<float> _civilWarStartInfluenceValues;
        [SaveableField(16)] private bool _isGrandCoalition;
        [SaveableField(17)] private FactionType _grandCoalitionSourceIdeology;
        [SaveableField(18)] private bool _hasGrandCoalitionSourceIdeology;
        [SaveableField(19)] private bool _ultimatumPending;
        [SaveableField(20)] private bool _ultimatumResolved;
        [SaveableField(21)] private bool _solidarityRecruitmentApplied;
        [SaveableField(22)] private bool _rebellionCreationStarted;
        [SaveableField(23)] private bool _rebellionCreationCompleted;
        [SaveableField(24)] private float _peakDiscontent;
        [SaveableField(25)] private Clan _declaredLoyalist;
        [SaveableField(26)] private Hero _abdicationMonarch;
        [SaveableField(27)] private bool _hereditaryAbdication;
        [SaveableField(28)] private HouseSuccessionLaw _abdicationHouseLaw;
        [SaveableField(29)] private GenderSuccessionLaw _abdicationGenderLaw;
        [SaveableField(30)] private string _abdicationCauseId;
        [SaveableField(31)] private string _successionChallengeId;
        [SaveableField(32)] private bool _challengeShellInitialized;
        [SaveableField(33)] private bool _challengeWarRegistered;
        [SaveableField(34)] private bool _challengeWarAnnounced;
        [SaveableField(35)] private string _civilWarOriginShellPrefix;
        [SaveableField(36)] internal CourtAppeasementRecord CrownAccommodation;
        [SaveableField(37)] private bool _judgmentResistance;
        [SaveableField(38)] private bool _committedCourtChallenge;
        // Save IDs 39-46 belong to the partial definition in Behaviors/CrownTitleClaimRebellion.cs.
        [SaveableField(47)] private string _traditionFaith;
        [SaveableField(48)] private string _faithProvider;
        [SaveableField(49)] private int _singleHouseTerms;
        // Original private-war save slot; both kinds of court absence use the same return rules.
        [SaveableField(50)] private List<Clan> _awayAtPrivateWar;
        [SaveableField(51)] private Clan _absentCourtLeader;
        [SaveableField(52)] private float _holyRespectUntil;
        [SaveableField(53)] private float _holyRestoredUntil;
        [SaveableField(54)] private float _holyPlunderUntil;
        [SaveableField(55)] private float _holyProfanedUntil;

        internal void SacredDeed(string deed, float day)
        {
            if (Type != FactionType.Tradition) return;
            switch (deed)
            {
                case "respect": _holyRespectUntil = day + 30; break;
                case "restored": _holyRestoredUntil = day + 60; break;
                case "sack": _holyPlunderUntil = day + 60; break;
                case "profane": _holyProfanedUntil = day + 84; break;
            }
        }

        // Only the strongest living memory of each kind counts, regardless of the number of sites.
        internal int SacredFavor(float day) => day < _holyRestoredUntil ? 10 : day < _holyRespectUntil ? 5 : 0;
        internal int SacredOffense(float day) => day < _holyProfanedUntil ? -20 : day < _holyPlunderUntil ? -10 : 0;
        internal string TraditionFaith => _faithProvider == CalradiaPolitics.FaithApi ? _traditionFaith : null;

        internal void ReviewTraditionFaith(IEnumerable<string> houseFaiths)
        {
            if (Type == FactionType.Tradition && !string.IsNullOrEmpty(TraditionFaith))
            {
                var next = TraditionRules.TermFaith(_traditionFaith, houseFaiths);
                if (next != _traditionFaith)
                    _holyRespectUntil = _holyRestoredUntil = _holyPlunderUntil = _holyProfanedUntil = 0;
                _traditionFaith = next;
            }
        }
        internal void MarkCommittedCourtChallenge() => _committedCourtChallenge = true;
        internal bool IsJudgmentResistance => _judgmentResistance;
        internal void MarkJudgmentResistance() => _judgmentResistance = true;
        internal bool HasStartedCivilWar => _rebellionCreationCompleted;
        internal bool IsRebellionCreationPending => _rebellionCreationStarted && !_rebellionCreationCompleted;
        internal bool IsCommittedCrownChallenge => IsUltimatumPending || _ultimatumResolved
            || _rebellionCreationStarted || !string.IsNullOrEmpty(_successionChallengeId) || _committedCourtChallenge;
        public bool IsChallengeStartupPending => !string.IsNullOrEmpty(_successionChallengeId) && !_rebellionCreationCompleted;
        internal void BindSuccessionChallenge(string id)
        {
            if (_successionChallengeId != null && _successionChallengeId != id) throw new InvalidOperationException("Challenge identity changed");
            _successionChallengeId = id;
            _ultimatumResolved = true;
            _solidarityRecruitmentApplied = true;
        }
        internal bool StartFrozenSuccessionRebellion(out string failure)
        {
            failure = "Missing Install Ruler challenge identity";
            return Type == FactionType.InstallRuler && !string.IsNullOrEmpty(_successionChallengeId)
                && StartOpenRebellion(null, false, out failure, resumeChallenge: true);
        }
        public string AbdicationCauseId => _abdicationCauseId;
        public Hero AbdicationMonarch => _abdicationMonarch;
        public bool IsHereditaryAbdication => Type == FactionType.Abdication && _hereditaryAbdication;
        public SuccessionLawSet AbdicationLaws => new SuccessionLawSet(_abdicationGenderLaw, _abdicationHouseLaw);

        internal bool HasLoyaltyDeclaration(Clan clan) => clan != null && _declaredLoyalist == clan && clan.Kingdom == ParentKingdom;
        internal void RecordLoyaltyDeclaration(Clan clan)
        {
            if (clan != null && clan == Clan.PlayerClan && clan.Kingdom == ParentKingdom) _declaredLoyalist = clan;
        }

        [System.NonSerialized] private RebellionPowerProjection _cachedPowerProjection;
        [System.NonSerialized] private int _cachedPowerProjectionDay = int.MinValue;
        [System.NonSerialized] private int _cachedPowerProjectionKingdomClanCount = -1;
        [System.NonSerialized] private bool _cachedPowerProjectionIncludesSupport;
        [System.NonSerialized] private int _cachedPowerProjectionHierarchyRevision;
        [System.NonSerialized] private int _cachedPowerProjectionServiceRevision;

        public string Name { get => _name; private set => _name = value; }
        public Kingdom ParentKingdom { get => _parentKingdom; private set => _parentKingdom = value; }
        public Clan Leader { get => _leader; set => _leader = value; }
        public List<Clan> Members { get => _members; private set => _members = value; }
        public FactionType Type { get => _type; private set => _type = value; }
        public float Discontent { get => _discontent; private set => _discontent = value; }
        public float PeakDiscontent => TaleWorlds.Library.MathF.Max(_peakDiscontent, Discontent);
        public CampaignTime CreationDate { get => _creationDate; private set => _creationDate = value; }
        public bool HasTrackedRebelKingdom => !string.IsNullOrEmpty(_rebelKingdomStringId) || _rebelKingdom != null;
        internal string TrackedRebelKingdomId => _rebelKingdom?.StringId ?? _rebelKingdomStringId;
        public bool IsUltimatumPending => _ultimatumPending && !_ultimatumResolved;
        public bool IsGrandCoalition => _isGrandCoalition || IsLegacyGrandCoalitionName(Name);
        internal bool AwaitingPlayerEscalation => Discontent >= C.DiscontentTrigger
            && Leader != null && Leader == Clan.PlayerClan && !IsIdeology && !IsGrandCoalition
            && !IsJudgmentResistance && !IsCommittedCrownChallenge && !HasTrackedRebelKingdom;

        public bool IsIdeology => Type == FactionType.Glory || Type == FactionType.Nobility
            || Type == FactionType.Liberty || Type == FactionType.Tradition;
        internal float UnderlyingMood { get => _mood; set => _mood = value; }
        internal float AccommodationBonus => CrownAccommodation?.Active == true ? CourtAppeasementRules.Bonus : 0;
        public float Mood
        {
            get => AccommodationBonus == 0 ? _mood : CourtAppeasementRules.Effective(_mood, AccommodationBonus);
            set => _mood = CourtAppeasementRules.SetEffective(_mood, value, AccommodationBonus);
        }
        internal bool IsCoalitionFrom(FactionType source) => IsGrandCoalition
            && _hasGrandCoalitionSourceIdeology && _grandCoalitionSourceIdeology == source;
        
        // Field 8 and enum value 4 remain reserved for existing saves.
        // Court affiliation no longer stores or confers dynastic legitimacy.
        internal void NormalizeCourtFactionLegacyState()
        {
            if (Type == FactionType.Royalists)
                Type = FactionType.Nobility;
            if (_loyalClan != null)
                _loyalClan = null;

            if (Type == FactionType.InstallRuler && IsGrandCoalition
                && ((_hasGrandCoalitionSourceIdeology && _grandCoalitionSourceIdeology == FactionType.Royalists)
                    || (!_hasGrandCoalitionSourceIdeology && Name?.EndsWith("Grand Restoration") == true)))
            {
                Type = FactionType.Abdication;
                MarkAsGrandCoalition(FactionType.Nobility);
                Name = "Nobility Grand Coalition";
            }
            if (_hasGrandCoalitionSourceIdeology && _grandCoalitionSourceIdeology == FactionType.Royalists)
                _grandCoalitionSourceIdeology = FactionType.Nobility;
        }

        public FactionObject(string name, Kingdom parentKingdom, Clan leader, FactionType type)
        {
            Name = name; ParentKingdom = parentKingdom; Leader = leader; Type = type;
            Members = new List<Clan> { leader };
            if (type == FactionType.Tradition)
            {
                _faithProvider = CalradiaPolitics.FaithApi;
                _traditionFaith = PoliticalContextBehavior.Faith(leader?.Leader);
            }
            Discontent = 0f;
            Mood = 0f;
            CreationDate = CampaignTime.Now;
            if (type == FactionType.Abdication)
                _abdicationMonarch = RegencyBehavior.Instance?.GetLegalClanHead(parentKingdom?.RulingClan)
                    ?? parentKingdom?.Leader;
            if (type == FactionType.Abdication && CrownAccessionBehavior.IsHereditaryRealm(parentKingdom))
            {
                _hereditaryAbdication = true;
                _abdicationCauseId = Guid.NewGuid().ToString("N");
                var laws = SuccessionLawHelper.GetLawsForKingdom(parentKingdom);
                _abdicationHouseLaw = laws.SuccessionLaw;
                _abdicationGenderLaw = laws.GenderLaw;
            }
            _civilWarStartFiefClans = new List<Clan>();
            _civilWarStartFiefCounts = new List<int>();
            _civilWarStartInfluenceClans = new List<Clan>();
            _civilWarStartInfluenceValues = new List<float>();
            

        }

        public void MarkAsGrandCoalition(FactionType sourceIdeology)
        {
            _isGrandCoalition = true;
            _grandCoalitionSourceIdeology = sourceIdeology;
            _hasGrandCoalitionSourceIdeology = true;
        }

        public TextObject GetDisplayName()
        {
            if (IsGrandCoalition)
                return GetGrandCoalitionDisplayName();

            TextObject name;
            switch (Type)
            {
                case FactionType.Independence:
                    name = new TextObject("{=BC_FacName_Indep}{CLAN_NAME} Secessionists");
                    break;
                case FactionType.Abdication:
                    name = new TextObject("{=BC_FacName_Abdic}{CLAN_NAME} Coalition");
                    break;
                case FactionType.InstallRuler:
                    name = new TextObject("{=BC_FacName_Install}{CLAN_NAME} Claimants");
                    break;
                case FactionType.CrownTitleClaim:
                    return new TextObject("{=BC_CrownTitleClaim_Name}{TITLE} Claimants").SetTextVariable("TITLE", CrownClaimTitleName());
                case FactionType.Royalists:
                    return GetIdeologyDisplayName(FactionType.Royalists, ParentKingdom);
                case FactionType.Glory:
                    return GetIdeologyDisplayName(FactionType.Glory, ParentKingdom);
                case FactionType.Nobility:
                    return GetIdeologyDisplayName(FactionType.Nobility, ParentKingdom);
                case FactionType.Liberty:
                    return GetIdeologyDisplayName(FactionType.Liberty, ParentKingdom);
                case FactionType.Tradition:
                    return GetIdeologyDisplayName(Type, ParentKingdom);
                default:
                    return new TextObject(Name ?? string.Empty);
            }

            name.SetTextVariable("CLAN_NAME", Leader?.Name ?? new TextObject(""));
            return name;
        }

        private TextObject GetGrandCoalitionDisplayName()
        {
            TextObject realmName = DynamicKingdomTitleNameHelper.GetRanklessNameText(ParentKingdom);
            if (!_hasGrandCoalitionSourceIdeology)
            {
                TextObject legacyName = new TextObject("{=BC_FacName_GrandCoalitionLegacy}{KINGDOM_NAME} Grand Coalition");
                legacyName.SetTextVariable("KINGDOM_NAME", realmName);
                return legacyName;
            }

            TextObject localizedName = new TextObject("{=BC_FacName_GrandCoalition}{KINGDOM_NAME} {FACTION_NAME} Grand Coalition");
            localizedName.SetTextVariable("KINGDOM_NAME", realmName);
            localizedName.SetTextVariable("FACTION_NAME", GetIdeologyDisplayName(_grandCoalitionSourceIdeology, ParentKingdom));
            return localizedName;
        }

        internal TextObject GetProseName()
        {
            TextObject name = GetDisplayName();
            return IsIdeology && !IsGrandCoalition ? CourtInstitutionDisplayHelper.FormatCourtFactionReference(name) : name;
        }

        internal static TextObject GetIdeologyDisplayName(FactionType type, Kingdom kingdom)
        {
            return CourtInstitutionDisplayHelper.GetCourtFactionName(type, kingdom);
        }

        private static bool IsLegacyGrandCoalitionName(string name)
        {
            return !string.IsNullOrWhiteSpace(name)
                && (name.EndsWith("Grand Coalition") || name.EndsWith("Grand Restoration"));
        }

        public Kingdom GetRebelKingdom()
        {
            Kingdom tracked = GetTrackedRebelKingdomIncludingEliminated();
            return tracked != null && !tracked.IsEliminated ? tracked : null;
        }

        public Kingdom GetTrackedRebelKingdomIncludingEliminated()
        {
            if (IsIdeology || HasInvalidRebelKingdomReference) return null;

            if (_rebelKingdom != null)
                return _rebelKingdom;

            if (!string.IsNullOrEmpty(_rebelKingdomStringId))
                return _rebelKingdom = Kingdom.All.FirstOrDefault(k => k.StringId == _rebelKingdomStringId);

            return null;
        }

        public bool IsTrackedRebelKingdom(Kingdom kingdom)
        {
            if (kingdom == null || IsIdeology || HasInvalidRebelKingdomReference) return false;

            if (_rebelKingdom != null && _rebelKingdom == kingdom)
                return true;

            return !string.IsNullOrEmpty(_rebelKingdomStringId) && kingdom.StringId == _rebelKingdomStringId;
        }

        public bool IsTrackedRebelKingdomId(string kingdomId)
        {
            if (string.IsNullOrEmpty(kingdomId) || IsIdeology || HasInvalidRebelKingdomReference) return false;

            return (_rebelKingdom != null && _rebelKingdom.StringId == kingdomId)
                || (!string.IsNullOrEmpty(_rebelKingdomStringId) && _rebelKingdomStringId == kingdomId);
        }

        public void SetRebelKingdom(Kingdom kingdom)
        {
            _rebelKingdom = kingdom;
            _rebelKingdomStringId = kingdom?.StringId ?? string.Empty;
            if (kingdom != null && string.IsNullOrEmpty(_civilWarOriginShellPrefix))
                _civilWarOriginShellPrefix = kingdom.StringId;
            InvalidatePowerProjection();
            Campaign.Current?.GetCampaignBehavior<FactionManagerBehavior>()?.InvalidateFactionLookupCache();
        }

        public void ClearRebelKingdom()
        {
            _rebelKingdom = null;
            _rebelKingdomStringId = string.Empty;
            InvalidatePowerProjection();
            Campaign.Current?.GetCampaignBehavior<FactionManagerBehavior>()?.InvalidateFactionLookupCache();
        }

        public bool TryBackfillRebelKingdomFromLeaderKingdom()
        {
            Kingdom legacyKingdom = Leader?.Kingdom;
            if (!CanBackfillRebelKingdom(legacyKingdom))
                return false;

            SetRebelKingdom(legacyKingdom);
            return true;
        }

        internal bool CanBackfillRebelKingdom(Kingdom kingdom)
        {
            return !IsIdeology && !HasTrackedRebelKingdom
                && kingdom != null && !kingdom.IsEliminated && kingdom != ParentKingdom
                && ParentKingdom != null && !ParentKingdom.IsEliminated
                && Leader != null && !Leader.IsEliminated
                && Leader.Kingdom == kingdom && kingdom.RulingClan == Leader
                && MatchesRebelKingdomId(kingdom.StringId) && kingdom.IsAtWarWith(ParentKingdom)
                && Campaign.Current?.GetCampaignBehavior<FactionManagerBehavior>()
                    ?.IsRebelKingdomClaimedByAnotherFaction(this, kingdom) != true;
        }

        internal bool HasInvalidRebelKingdomReference
        {
            get
            {
                if (IsIdeology || !HasTrackedRebelKingdom) return false;
                string id = _rebelKingdom?.StringId ?? _rebelKingdomStringId;
                if (string.IsNullOrEmpty(id) || id == ParentKingdom?.StringId
                    || (_rebelKingdom != null && !string.IsNullOrEmpty(_rebelKingdomStringId)
                        && id != _rebelKingdomStringId)) return true;
                if (!string.IsNullOrEmpty(_civilWarOriginShellPrefix))
                    return id != _civilWarOriginShellPrefix;

                // Old automatic backfills had no creation receipt. Real wars keep their
                // saved shell even if their founding clan has since been replaced.
                return !_rebellionCreationStarted && !_rebellionCreationCompleted
                    && !MatchesRebelKingdomId(id);
            }
        }

        internal bool DiscardInvalidRebelKingdomReference()
        {
            if (!HasInvalidRebelKingdomReference) return false;
            BellumCivileLogger.Log($"Discarded invalid rebel kingdom reference without war consequences; faction={Name}; leader={Leader?.StringId ?? "none"}; rebel={_rebelKingdom?.StringId ?? _rebelKingdomStringId}; parent={ParentKingdom?.StringId ?? "none"}.");
            ClearRebelKingdom();
            return true;
        }

        internal bool MatchesRebelKingdomId(string kingdomId)
        {
            if (IsIdeology || string.IsNullOrEmpty(kingdomId)) return false;
            if (!string.IsNullOrEmpty(_civilWarOriginShellPrefix))
                return kingdomId == _civilWarOriginShellPrefix;
            string prefix = GetDeterministicRebelKingdomIdPrefix();
            if (string.IsNullOrEmpty(prefix)) return false;
            if (kingdomId == prefix) return true;
            // Creation appends only a numeric collision suffix, never another clan id.
            if (!kingdomId.StartsWith(prefix + "_", StringComparison.Ordinal)) return false;
            string suffix = kingdomId.Substring(prefix.Length + 1);
            return suffix.Length > 0 && suffix.All(c => c >= '0' && c <= '9');
        }

        internal string GetDeterministicRebelKingdomIdPrefix()
        {
            if (!string.IsNullOrEmpty(_civilWarOriginShellPrefix)) return _civilWarOriginShellPrefix;
            if (IsIdeology || ParentKingdom == null || Leader == null)
                return string.Empty;

            return !string.IsNullOrEmpty(_successionChallengeId)
                ? ParentKingdom.StringId + "_rebels_challenge_" + _successionChallengeId
                : ParentKingdom.StringId + "_rebels_" + Leader.StringId;
        }

        internal bool RetargetCivilWarParent(Kingdom expectedParent, Kingdom successor)
        {
            var shell = GetTrackedRebelKingdomIncludingEliminated();
            if (IsIdeology || expectedParent == null || successor?.IsEliminated != false
                || shell == null || shell.IsEliminated || shell == successor) return false;
            if (ParentKingdom == successor) return true;
            if (ParentKingdom != expectedParent) return false;
            // Shell identity belongs to the rebellion, not to its replaceable opponent.
            if (string.IsNullOrEmpty(_civilWarOriginShellPrefix))
                _civilWarOriginShellPrefix = shell.StringId;
            ParentKingdom = successor;
            InvalidatePowerProjection();
            Campaign.Current?.GetCampaignBehavior<FactionManagerBehavior>()?.InvalidateFactionLookupCache();
            return true;
        }

        internal bool TryAdoptExistingRebelKingdom(Kingdom rebelKingdom, out string failureReason)
        {
            failureReason = null;
            if (IsIdeology)
            {
                failureReason = "ideological factions cannot own rebel kingdoms";
                return false;
            }

            if (ParentKingdom == null || ParentKingdom.IsEliminated)
            {
                failureReason = "the parent kingdom is missing or eliminated";
                return false;
            }

            if (Leader == null || Leader.IsEliminated)
            {
                failureReason = "the faction leader is missing or eliminated";
                return false;
            }

            if (rebelKingdom == null || rebelKingdom.IsEliminated || rebelKingdom == ParentKingdom)
            {
                failureReason = "the candidate rebel kingdom is invalid";
                return false;
            }

            if (!MatchesRebelKingdomId(rebelKingdom.StringId))
            {
                failureReason = "the candidate kingdom does not match the faction's deterministic rebel-shell id";
                return false;
            }

            if (Campaign.Current?.GetCampaignBehavior<FactionManagerBehavior>()
                ?.IsRebelKingdomClaimedByAnotherFaction(this, rebelKingdom) == true)
            {
                failureReason = "the candidate rebel kingdom is already tracked by another faction";
                return false;
            }

            if (!rebelKingdom.IsAtWarWith(ParentKingdom))
            {
                failureReason = "the candidate rebel kingdom is not at war with the parent kingdom";
                return false;
            }

            if (Leader.Kingdom != ParentKingdom && Leader.Kingdom != rebelKingdom)
            {
                failureReason = "the faction leader belongs to an unrelated kingdom";
                return false;
            }

            if (!TryGetRebellionCrown(out Clan crown, out failureReason)) return false;
            if (!KingdomCreationSafetyHelper.PrepareRuler(rebelKingdom, Leader, "adopt rebel kingdom"))
            {
                failureReason = "the rebel kingdom has no valid intended ruler";
                return false;
            }
            _rebellionCreationStarted = true;
            SetRebelKingdom(rebelKingdom);
            CaptureCivilWarStartFiefCounts(ParentKingdom.Clans);
            CaptureCivilWarStartFiefCounts(Members);
            CaptureCivilWarStartInfluence(ParentKingdom.Clans);
            CaptureCivilWarStartInfluence(Members);

            if (!RebellionCrownUnchanged(crown, out failureReason)) return false;
            if (Leader.Kingdom == ParentKingdom)
                MoveClanToKingdomPreservingCivilWarInfluence(Leader, rebelKingdom, preserveCustomBanner: true, showNotification: false);

            rebelKingdom.RulingClan = Leader;
            foreach (Clan member in Members.ToList())
            {
                if (!RebellionCrownUnchanged(crown, out failureReason)) return false;
                if (member != null
                    && member != Leader
                    && member != crown
                    && !member.IsEliminated
                    && member.Kingdom == ParentKingdom)
                {
                    MoveClanToKingdomPreservingCivilWarInfluence(member, rebelKingdom, preserveCustomBanner: true, showNotification: false);
                }
            }

            if (!RebellionCrownUnchanged(crown, out failureReason)
                || !TryValidateActiveRebellion(out _, out failureReason))
                return false;

            _ultimatumPending = false;
            _ultimatumResolved = true;
            _solidarityRecruitmentApplied = true;
            _rebellionCreationCompleted = true;
            CivilWarConflictBehavior.Instance?.Observe(this, rebelKingdom,
                Campaign.Current.GetCampaignBehavior<WarScoreBehavior>()?.GetActiveWar(rebelKingdom, ParentKingdom));

            Campaign.Current.GetCampaignBehavior<WarScoreBehavior>()?.RegisterCivilWar(this, rebelKingdom);
            Campaign.Current.GetCampaignBehavior<CivilWarInterventionBehavior>()?.ApplyLock(rebelKingdom, 30);
            Campaign.Current.GetCampaignBehavior<ClaimFeudBehavior>()
                ?.CooldownFeudsForCivilWarParticipants(Members, $"reconciled civil war led by {Name}");
            return true;
        }

        internal void InitializeOpeningRebellion(Kingdom rebelKingdom)
        {
            Members = rebelKingdom.Clans.Where(clan => clan?.Kingdom == rebelKingdom
                && NobleClanEligibilityHelper.IsLiveNobleClan(clan)).Distinct().ToList();
            SetRebelKingdom(rebelKingdom);
            CaptureCivilWarStartFiefCounts(ParentKingdom.Clans);
            CaptureCivilWarStartFiefCounts(Members);
            CaptureCivilWarStartInfluence(ParentKingdom.Clans);
            CaptureCivilWarStartInfluence(Members);
            _ultimatumResolved = true;
            _solidarityRecruitmentApplied = true;
            _rebellionCreationStarted = true;
            _rebellionCreationCompleted = true;
        }

        internal bool TryCompletePartialRebellionCreation(out string failureReason)
        {
            failureReason = null;
            if (IsIdeology || !_rebellionCreationStarted || _rebellionCreationCompleted)
                return false;

            Kingdom rebelKingdom = GetRebelKingdom();
            if (ParentKingdom == null
                || ParentKingdom.IsEliminated
                || Leader == null
                || Leader.IsEliminated
                || rebelKingdom == null
                || rebelKingdom.IsEliminated)
            {
                failureReason = "the partial transition is missing its parent, leader, or rebel kingdom";
                return false;
            }

            if (Leader.Kingdom != ParentKingdom && Leader.Kingdom != rebelKingdom)
            {
                failureReason = "the faction leader belongs to an unrelated kingdom";
                return false;
            }

            if (!TryGetRebellionCrown(out Clan crown, out failureReason)) return false;
            if (!KingdomCreationSafetyHelper.PrepareRuler(rebelKingdom, Leader, "recover partial rebellion"))
            {
                failureReason = "the rebel kingdom has no valid intended ruler";
                return false;
            }
            SetRebelKingdom(rebelKingdom);
            CaptureCivilWarStartFiefCounts(ParentKingdom.Clans);
            CaptureCivilWarStartFiefCounts(Members);
            CaptureCivilWarStartInfluence(ParentKingdom.Clans);
            CaptureCivilWarStartInfluence(Members);

            if (!RebellionCrownUnchanged(crown, out failureReason)) return false;
            if (Leader.Kingdom == ParentKingdom)
                MoveClanToKingdomPreservingCivilWarInfluence(Leader, rebelKingdom, preserveCustomBanner: true, showNotification: false);

            rebelKingdom.RulingClan = Leader;
            Campaign.Current.GetCampaignBehavior<FactionManagerBehavior>()
                ?.ValidateTransitionRulerOnce(rebelKingdom, Leader, $"partial civil-war recovery against {ParentKingdom.StringId}");

            foreach (Clan member in (Members ?? new List<Clan>()).ToList())
            {
                if (!RebellionCrownUnchanged(crown, out failureReason)) return false;
                if (member != null
                    && member != Leader
                    && member != crown
                    && !member.IsEliminated
                    && member.Kingdom == ParentKingdom)
                {
                    MoveClanToKingdomPreservingCivilWarInfluence(member, rebelKingdom, preserveCustomBanner: true, showNotification: false);
                }
            }

            if (!RebellionCrownUnchanged(crown, out failureReason)) return false;
            if (!rebelKingdom.IsAtWarWith(ParentKingdom))
            {
                ModIntegrationHelper.ExecuteWithAIInfluenceDiplomacyBypass(
                    () => DeclareWarAction.ApplyByDefault(rebelKingdom, ParentKingdom));
            }

            if (!RebellionCrownUnchanged(crown, out failureReason)
                || !TryValidateActiveRebellion(out _, out failureReason))
                return false;

            _ultimatumPending = false;
            _ultimatumResolved = true;
            _solidarityRecruitmentApplied = true;
            _rebellionCreationCompleted = true;
            Campaign.Current.GetCampaignBehavior<WarScoreBehavior>()?.RegisterCivilWar(this, rebelKingdom);
            CivilWarConflictBehavior.Instance?.Observe(this, rebelKingdom,
                Campaign.Current.GetCampaignBehavior<WarScoreBehavior>()?.GetActiveWar(rebelKingdom, ParentKingdom));
            Campaign.Current.GetCampaignBehavior<CivilWarInterventionBehavior>()?.ApplyLock(rebelKingdom, 30);
            Campaign.Current.GetCampaignBehavior<ClaimFeudBehavior>()
                ?.CooldownFeudsForCivilWarParticipants(Members, $"recovered civil war led by {Name}");
            Campaign.Current.GetCampaignBehavior<RebellionSummaryBehavior>()?.RecordCivilWarStarted(this, rebelKingdom);
            return true;
        }

        public bool IsCivilWarActive()
        {
            if (IsChallengeStartupPending) return false;
            Kingdom rebelKingdom = GetRebelKingdom();
            return rebelKingdom != null
                && ParentKingdom != null
                && rebelKingdom != ParentKingdom
                && !rebelKingdom.IsEliminated
                && !ParentKingdom.IsEliminated
                && rebelKingdom.IsAtWarWith(ParentKingdom);
        }

        internal bool HasSpentThreeTermsAlone => _singleHouseTerms >= 3;

        // Keep absent houses out of Members: that list also pledges troops, influence and votes.
        internal IReadOnlyList<Clan> AbsentHouses => (IReadOnlyList<Clan>)_awayAtPrivateWar ?? Array.Empty<Clan>();
        internal bool HasAbsentHouses => _awayAtPrivateWar?.Count > 0;
        internal bool DormantCourt => HasAbsentHouses && Members.Count == 0;
        internal bool HasActingLeader => _absentCourtLeader != null && Leader != null;
        internal Clan DisplayLeader => Leader ?? _absentCourtLeader ?? _awayAtPrivateWar?.FirstOrDefault();
        internal bool IsAwayAtWar(Clan house) => house != null && _awayAtPrivateWar?.Contains(house) == true;
        // For political ties and reactions only. Use Members for participation and power.
        internal bool HasCourtSeat(Clan house) => IsIdeology && house != null && (Members.Contains(house) || IsAwayAtWar(house));

        internal void SuspendCourtHouse(Clan house)
        {
            if (!IsIdeology || house == null || !Members.Contains(house)) return;
            if (_awayAtPrivateWar == null) _awayAtPrivateWar = new List<Clan>();
            if (!_awayAtPrivateWar.Contains(house)) _awayAtPrivateWar.Add(house);
            if (Leader == house && _absentCourtLeader == null) _absentCourtLeader = house;
            int terms = _singleHouseTerms;
            RemoveMember(house);
            _singleHouseTerms = terms;
        }

        internal void EndCourtAbsence(Clan house, bool restore)
        {
            if (_awayAtPrivateWar?.Remove(house) != true) return;
            bool heldLeadership = house != null && _absentCourtLeader == house;
            if (heldLeadership) _absentCourtLeader = null;
            if (!restore || !CourtMembershipEligibility.CanBelong(house, ParentKingdom)) return;
            int terms = _singleHouseTerms;
            AddMember(house);
            if (!Members.Contains(house)) return;
            if (Members.Count == 1) _singleHouseTerms = terms;
            if (heldLeadership && house.Leader?.IsAlive == true && !house.Leader.IsDisabled)
                Leader = house;
        }

        // The first opening starts the clock. Three full terms have elapsed at the fourth opening.
        internal bool BeginSingleHouseTerm()
        {
            if (HasAbsentHouses) return false;
            if (HasSpentThreeTermsAlone) return true;
            _singleHouseTerms++;
            return false;
        }

        public void AddMember(Clan clan)
        {
            if (clan == null || (IsIdeology && !CourtMembershipEligibility.CanBelong(clan, ParentKingdom))) return;
            if (Type == FactionType.Tradition && !TraditionCourt.CanJoin(clan, this)) return;
            if (!IsIdeology && clan == ParentKingdom?.RulingClan) return;
            if (Campaign.Current?.GetCampaignBehavior<FactionManagerBehavior>()?.IsCivilWarGraceBlocked(this) == true) return;
            if (clan == Clan.PlayerClan && !Members.Contains(clan)
                && Campaign.Current?.GetCampaignBehavior<FactionManagerBehavior>()?.CivilWarGraceJoinBlock(this) != null) return;
            if (_declaredLoyalist == clan) _declaredLoyalist = null;
            if (!Members.Contains(clan))
            {
                Members.Add(clan);
                if (IsIdeology && Leader == null) Leader = clan;
                _singleHouseTerms = 0;
                InvalidatePowerProjection();
                Campaign.Current?.GetCampaignBehavior<FactionManagerBehavior>()?.InvalidateFactionLookupCache();
            }

            if (HasTrackedRebelKingdom || IsCivilWarActive())
            {
                CaptureCivilWarStartFiefCount(clan);
                CaptureCivilWarStartInfluence(clan);
            }
        }

        public void RemoveMember(Clan clan)
        {
            if (HasTrackedRebelKingdom || IsCivilWarActive())
            {
                CaptureCivilWarStartFiefCount(clan);
                CaptureCivilWarStartInfluence(clan);
            }

            if (Members.Contains(clan))
            {
                Members.Remove(clan);
                _singleHouseTerms = 0;
                InvalidatePowerProjection();
                Campaign.Current?.GetCampaignBehavior<FactionManagerBehavior>()?.InvalidateFactionLookupCache();
                if (clan == Leader && HasAbsentHouses)
                    Leader = IdeologyBehavior.GetRankedCourtFactionLeadershipCandidates(this, ParentKingdom).FirstOrDefault();
                else if (clan == Leader && Members.Count > 0 && Type != FactionType.CrownTitleClaim)
                    Leader = Members.Where(c => !c.IsEliminated).OrderByDescending(c => c.Influence).FirstOrDefault()
                             ?? Members.First();
            }
        }

        internal RebellionPowerProjection CalculatePowerProjection(bool forceRefresh = false)
        {
            bool includeProjectedSupport = !IsCivilWarActive();
            int currentDay = Campaign.Current != null ? (int)CampaignTime.Now.ToDays : int.MinValue;
            int kingdomClanCount = ParentKingdom?.Clans?.Count ?? 0;
            int hierarchyRevision = includeProjectedSupport
                ? Campaign.Current?.GetCampaignBehavior<FeudalTitleBehavior>()?.RuntimeRevision ?? 0 : 0;
            int serviceRevision = includeProjectedSupport
                ? Campaign.Current?.GetCampaignBehavior<FeudalServiceBehavior>()?.RuntimeRevision ?? 0 : 0;

            if (!forceRefresh
                && _cachedPowerProjection != null
                && _cachedPowerProjectionDay == currentDay
                && _cachedPowerProjectionKingdomClanCount == kingdomClanCount
                && _cachedPowerProjectionIncludesSupport == includeProjectedSupport
                && _cachedPowerProjectionHierarchyRevision == hierarchyRevision
                && _cachedPowerProjectionServiceRevision == serviceRevision)
            {
                return _cachedPowerProjection;
            }

            _cachedPowerProjection = RebellionPowerHelper.CalculateProjectedConflictPower(
                ParentKingdom,
                Members,
                Leader,
                this,
                includeProjectedSupport);
            _cachedPowerProjectionDay = currentDay;
            _cachedPowerProjectionKingdomClanCount = kingdomClanCount;
            _cachedPowerProjectionIncludesSupport = includeProjectedSupport;
            _cachedPowerProjectionHierarchyRevision = hierarchyRevision;
            _cachedPowerProjectionServiceRevision = serviceRevision;
            return _cachedPowerProjection;
        }

        private void InvalidatePowerProjection()
        {
            _cachedPowerProjection = null;
            _cachedPowerProjectionDay = int.MinValue;
            _cachedPowerProjectionKingdomClanCount = -1;
        }

        public float CalculateFactionPower() => CalculatePowerProjection().FactionPower;
        
        // What does this complex formula do?
        // Calculates the defensive power of the kingdom using "Feudal Apathy." Non-rebel lords contribute only a fraction of their true military strength to the King's defense depending on their ideological mood.
        public float CalculateLoyalistPower()
        {
            return CalculatePowerProjection().LoyalistPower;
        }

        public string GetDemandDescription()
        {
            switch (Type)
            {
                case FactionType.Independence: return new TextObject("{=BC_DemandDesc_Indep}Independence from the realm").ToString();
                case FactionType.Abdication: TextObject abd = new TextObject("{=BC_DemandDesc_Abdic}The abdication of {RULER_NAME}"); abd.SetTextVariable("RULER_NAME", ParentKingdom.RulingClan?.Leader?.Name ?? new TextObject("?")); return abd.ToString();
                case FactionType.InstallRuler: TextObject inst = new TextObject("{=BC_DemandDesc_Install}Crown {LEADER_NAME} as ruler"); inst.SetTextVariable("LEADER_NAME", Leader?.Leader?.Name ?? new TextObject("?")); return inst.ToString();
                case FactionType.CrownTitleClaim: return CrownClaimDemand().ToString();
                case FactionType.Royalists: return new TextObject("{=BC_DemandDesc_Roy}Centralize power to the crown").ToString();
                case FactionType.Glory: return new TextObject("{=BC_DemandDesc_Mil}Prioritize military campaigns and conquest").ToString();
                case FactionType.Nobility: return new TextObject("{=BC_DemandDesc_Ari}Protect the rights of the nobility").ToString();
                case FactionType.Liberty: return new TextObject("{=BC_DemandDesc_Pop}Empower the common folk").ToString();
                case FactionType.Tradition: return new TextObject("{=BC_TraditionDemand}Uphold our faith and the customs of the realm").ToString();
                default: return new TextObject("{=BC_DemandDesc_Unknown}Unknown demands").ToString();
            }
        }

        // What does this complex formula do?
        // Evaluates an armed rebellion's faction power ratio against the loyalist power. If it exceeds a dynamic threshold modified by the leader's traits (Calculating/Valor), discontent rises daily until it hits 100.
        public void DailyTick()
        {
            if (IsChallengeStartupPending) return;
            if (IsIdeology) return;

            if (IsCivilWarActive() || IsUltimatumPending || HasTrackedRebelKingdom)
                return;
            if (Type == FactionType.CrownTitleClaim && CrownClaimState() != CrownTitleClaimState.Valid)
            {
                Campaign.Current?.GetCampaignBehavior<FactionManagerBehavior>()?.RemoveFaction(this);
                return;
            }
            var manager = Campaign.Current?.GetCampaignBehavior<FactionManagerBehavior>();
            if (manager?.IsCivilWarGraceBlocked(this) == true) return;

            // The saved discontent is the pending decision; do not decay it while the player is waiting to answer.
            if (AwaitingPlayerEscalation)
            {
                manager?.TryShowPlayerUltimatumChoice(this);
                return;
            }

            Hero factionLeader = Leader?.Leader;
            if (factionLeader == null) return;

            RebellionPowerProjection projection = CalculatePowerProjection(forceRefresh: true);
            float factionPower = projection.FactionPower;
            float loyalistPower = projection.LoyalistPower;

            float dynamicThreshold = RebellionPowerHelper.CalculateRebellionPowerThreshold(factionLeader);

            if (factionPower >= loyalistPower * dynamicThreshold)
            {
                float powerRatio = loyalistPower > 0f ? factionPower / (loyalistPower * dynamicThreshold) : 1f;
                float conspiracyGrowth = O.DiscontentGainBase * powerRatio;
                PrivyCouncilBehavior council = Campaign.Current?.GetCampaignBehavior<PrivyCouncilBehavior>();
                conspiracyGrowth *= council?.GetRebelConspiracyGrowthMultiplier(ParentKingdom) ?? 1f;
                Discontent += conspiracyGrowth;
                _peakDiscontent = TaleWorlds.Library.MathF.Max(_peakDiscontent, Discontent);

                if (Discontent >= C.DiscontentTrigger)
                {
                    Discontent = C.DiscontentTrigger;
                    _peakDiscontent = TaleWorlds.Library.MathF.Max(_peakDiscontent, Discontent);
                    if (AwaitingPlayerEscalation)
                        manager?.TryShowPlayerUltimatumChoice(this);
                    else
                        ResolveUltimatum(null, false, null, null, null, timing: null, dailyProjection: projection);
                }
            }
            else
            {
                Discontent -= O.DiscontentDecayPerDay;
                if (Discontent < 0f) Discontent = 0f;
            }
        }

        // What does this complex formula do?
        // Resolves an ultimatum by either forcing the player to choose, or having an AI King evaluate the probability of folding out of fear vs fighting back, based heavily on the power ratio and their personality traits.
        private string _lastUltimatumPreflightFailure;

        public bool TriggerUltimatum()
        {
            return TriggerUltimatum(null, suppressAutomaticPlayerChoice: false);
        }

        internal bool TriggerUltimatum(CivilWarPlayerCallContext playerCallContext, bool suppressAutomaticPlayerChoice)
        {
            return TriggerUltimatumDetailed(playerCallContext, suppressAutomaticPlayerChoice) != UltimatumResolution.Failed;
        }

        internal UltimatumResolution TriggerUltimatumDetailed(
            CivilWarPlayerCallContext playerCallContext,
            bool suppressAutomaticPlayerChoice,
            Action<UltimatumResolution> deferredCompletion = null,
            Clan committedRevocationDefier = null,
            Func<bool> revocationStillCurrent = null) =>
            ResolveUltimatum(playerCallContext, suppressAutomaticPlayerChoice, deferredCompletion,
                committedRevocationDefier, revocationStillCurrent, timing: null);

        internal UltimatumResolution TriggerCourtUltimatum(CivilWarPlayerCallContext playerCallContext, CourtCoalitionTiming timing) =>
            ResolveUltimatum(playerCallContext, false, null, null, null, timing);

        private UltimatumResolution ResolveUltimatum(
            CivilWarPlayerCallContext playerCallContext,
            bool suppressAutomaticPlayerChoice,
            Action<UltimatumResolution> deferredCompletion,
            Clan committedRevocationDefier,
            Func<bool> revocationStillCurrent,
            CourtCoalitionTiming timing,
            RebellionPowerProjection dailyProjection = null)
        {
            if (!CanTriggerUltimatum(out Settlement unsafeSettlement))
            {
                if (unsafeSettlement != null)
                {
                    Discontent = C.DiscontentTrigger;
                    _peakDiscontent = TaleWorlds.Library.MathF.Max(_peakDiscontent, Discontent);
                }

                string failure = $"leader={Leader?.StringId ?? "none"}; parent={ParentKingdom?.StringId ?? "none"}; reason={GetUltimatumPreflightFailure(unsafeSettlement)}";
                if (_lastUltimatumPreflightFailure != failure)
                    BellumCivileLogger.Log($"Ultimatum delayed at preflight; faction={Name}; {failure}.");
                _lastUltimatumPreflightFailure = failure;

                return UltimatumResolution.Failed;
            }

            _lastUltimatumPreflightFailure = null;
            _ultimatumPending = true;
            Campaign.Current.GetCampaignBehavior<RebellionSummaryBehavior>()?.RecordUltimatumIssued(this);

            if (ParentKingdom.RulingClan == Clan.PlayerClan)
            {
                NotificationHelper.ShowUltimatumToPlayer(
                    this,
                    () => CompleteDeferredUltimatum(
                        revocationStillCurrent == null || revocationStillCurrent()
                            ? ResolvePlayerUltimatum(true, playerCallContext, suppressAutomaticPlayerChoice, committedRevocationDefier, timing)
                            : UltimatumResolution.Failed,
                        deferredCompletion),
                    () => CompleteDeferredUltimatum(
                        revocationStillCurrent == null || revocationStillCurrent()
                            ? ResolvePlayerUltimatum(false, playerCallContext, suppressAutomaticPlayerChoice, committedRevocationDefier, timing)
                            : UltimatumResolution.Failed,
                        deferredCompletion));
                return UltimatumResolution.PendingPlayerChoice;
            }
            else
            {
                Hero ruler = ParentKingdom.RulingClan?.Leader;
                if (ruler == null)
                    return ResolveRefusedUltimatum(playerCallContext, suppressAutomaticPlayerChoice, committedRevocationDefier, timing);

                long started = timing != null ? Stopwatch.GetTimestamp() : 0;
                // The daily tick reaches this NPC response synchronously, after preflight but before any war changes.
                RebellionPowerProjection projection = dailyProjection ?? CalculatePowerProjection(forceRefresh: true);
                var (factionStrength, liegeStrength) = projection.GetConcessionPower();
                timing?.Finish(CourtCoalitionTiming.Phase.RulerForecast, started);

                if (factionStrength < liegeStrength)
                    return ResolveRefusedUltimatum(playerCallContext, suppressAutomaticPlayerChoice, committedRevocationDefier, timing);

                double acceptanceChance = UltimatumAcceptanceRules.Calculate(factionStrength, liegeStrength,
                    Kingdom.All.Any(k => k != ParentKingdom && k.IsAtWarWith(ParentKingdom)),
                    ruler.GetTraitLevel(DefaultTraits.Calculating), ruler.GetTraitLevel(DefaultTraits.Valor),
                    ruler.GetTraitLevel(DefaultTraits.Mercy));

                if (MBRandom.RandomFloat < acceptanceChance)
                    return ResolveAcceptedUltimatum(timing);

                return ResolveRefusedUltimatum(playerCallContext, suppressAutomaticPlayerChoice, committedRevocationDefier, timing);
            }
        }

        private UltimatumResolution ResolvePlayerUltimatum(bool accepts, CivilWarPlayerCallContext playerCallContext,
            bool suppressAutomaticPlayerChoice, Clan committedRevocationDefier, CourtCoalitionTiming launchTiming)
        {
            var timing = launchTiming?.ForPlayerResponse(CampaignTime.Now.ToDays);
            try
            {
                var result = accepts ? ResolveAcceptedUltimatum(timing)
                    : ResolveRefusedUltimatum(playerCallContext, suppressAutomaticPlayerChoice, committedRevocationDefier, timing);
                if (timing != null) timing.Result = result;
                return result;
            }
            finally { timing?.Report(); }
        }

        private UltimatumResolution ResolveAcceptedUltimatum(CourtCoalitionTiming timing)
        {
            if (timing == null) return AcceptDemands();
            long started = Stopwatch.GetTimestamp();
            try { return AcceptDemands(); }
            finally { timing.Finish(CourtCoalitionTiming.Phase.Concession, started); }
        }

        private static void CompleteDeferredUltimatum(
            UltimatumResolution resolution,
            Action<UltimatumResolution> deferredCompletion)
        {
            deferredCompletion?.Invoke(resolution);
        }

        private string GetUltimatumPreflightFailure(Settlement unsafeSettlement)
        {
            if (IsIdeology) return "ideological factions cannot issue armed ultimatums";
            if (IsCivilWarActive()) return "the faction already has an active civil war";
            if (HasTrackedRebelKingdom) return "the faction already tracks a rebel kingdom";
            if (_ultimatumPending) return "an ultimatum is already pending";
            if (_ultimatumResolved) return "the ultimatum was already resolved";
            if (_rebellionCreationStarted) return "rebellion creation already started";
            if (_rebellionCreationCompleted) return "rebellion creation already completed";
            if (Leader == null) return "the faction has no leader";
            if (ParentKingdom == null) return "the faction has no parent kingdom";
            if (!TryGetRebellionCrown(out _, out string crownFailure)) return crownFailure;
            if (!FactionManagerBehavior.SuccessionOpportunityReady(ParentKingdom)) return "the crown transition is still pending";
            if (Leader.Kingdom != ParentKingdom) return "the faction leader no longer belongs to the parent kingdom";
            if (Type == FactionType.CrownTitleClaim && CrownClaimState() != CrownTitleClaimState.Valid)
                return "the claim against the Crown is no longer enforceable";
            if (unsafeSettlement != null) return $"the faction leader is in settlement {unsafeSettlement.StringId}, which would become hostile upon rebellion";
            return "an unknown preflight condition failed";
        }

        internal bool CanTriggerUltimatum(out Settlement unsafeSettlement)
        {
            unsafeSettlement = null;
            if (Campaign.Current?.GetCampaignBehavior<FactionManagerBehavior>()?.IsCivilWarGraceBlocked(this) == true) return false;

            if (IsIdeology
                || IsCivilWarActive()
                || HasTrackedRebelKingdom
                || _ultimatumPending
                || _ultimatumResolved
                || _rebellionCreationStarted
                || _rebellionCreationCompleted)
            {
                return false;
            }

            if (!KingdomCreationSafetyHelper.IsValidFounder(Leader) || !TryGetRebellionCrown(out _, out _)
                || Leader.Kingdom != ParentKingdom || !FactionManagerBehavior.SuccessionOpportunityReady(ParentKingdom))
                return false;
            if (Type == FactionType.CrownTitleClaim && CrownClaimState() != CrownTitleClaimState.Valid)
                return false;

            return !ShouldDelayUltimatumForUnsafeLeaderLocation(out unsafeSettlement);
        }

        private bool ShouldDelayUltimatumForUnsafeLeaderLocation(out Settlement unsafeSettlement)
        {
            return IsLeaderUnsafeForRebellion(Leader, ParentKingdom, Members, out unsafeSettlement);
        }

        internal static bool IsLeaderUnsafeForRebellion(
            Clan leader,
            Kingdom parentKingdom,
            IEnumerable<Clan> rebelMembers,
            out Settlement unsafeSettlement)
        {
            unsafeSettlement = null;

            Hero leaderHero = leader?.Leader;
            if (leaderHero == null || leaderHero == Hero.MainHero)
                return false;

            Settlement settlement = leaderHero.CurrentSettlement;
            if (settlement == null || !settlement.IsFortification)
                return false;

            if (settlement.MapFaction != parentKingdom)
                return false;

            Clan ownerClan = settlement.OwnerClan;
            if (ownerClan != null && (rebelMembers ?? Enumerable.Empty<Clan>()).Contains(ownerClan))
                return false;

            unsafeSettlement = settlement;
            return true;
        }

        private float CalculateLiegePower()
        {
            return CalculatePowerProjection().LoyalistPower;
        }

        private UltimatumResolution AcceptDemands()
        {
            if (!KingdomCreationSafetyHelper.IsValidFounder(Leader)
                || !TryGetRebellionCrown(out _, out _) || !FactionManagerBehavior.SuccessionOpportunityReady(ParentKingdom))
                return UltimatumResolution.Failed;

            if (!TryResolveUltimatum("accepted"))
                return UltimatumResolution.Failed;

            List<Clan> pacifiedMembers = Members
                .Where(c => c != null && !c.IsEliminated && !c.IsMinorFaction && !c.IsUnderMercenaryService)
                .ToList();

            TextObject acceptedDemandDetail = new TextObject("{=BC_Msg_AvoidedWar_Generic}to settle the crisis");

            switch (Type)
            {
                case FactionType.Independence:
                    Clan independenceLeader = Leader;
                    CivilWarResolutionBehavior independenceResolution = Campaign.Current.GetCampaignBehavior<CivilWarResolutionBehavior>();
                    if (independenceResolution == null
                        || !independenceResolution.TryAcceptIndependence(this, out List<Kingdom> independentKingdoms))
                    {
                        _ultimatumResolved = false;
                        return UltimatumResolution.Failed;
                    }

                    // Membership callbacks may have elected another faction leader during departure.
                    // Keep the original sponsor for the completed ultimatum's notice and summary.
                    Leader = independenceLeader;
                    acceptedDemandDetail = independentKingdoms.Count == 1
                        ? new TextObject("{=BC_Msg_AvoidedWar_Independence}to recognize the independence of the {REALM_NAME}")
                            .SetTextVariable("REALM_NAME", independentKingdoms[0].Name)
                        : new TextObject("{=BC_Msg_AvoidedWar_IndependenceRealms}to recognize the independence of these realms: {REALM_NAMES}")
                            .SetTextVariable("REALM_NAMES", string.Join(", ", independentKingdoms.Select(k => k.Name.ToString())));
                    break;

                case FactionType.Abdication:
                    Clan formerRulingClan = ParentKingdom.RulingClan;
                    CivilWarResolutionBehavior resolutionBehavior = Campaign.Current.GetCampaignBehavior<CivilWarResolutionBehavior>();
                    if (IsHereditaryAbdication)
                    {
                        bool recorded = CrownAccessionBehavior.Instance?.BeginForcedAbdication(
                            ParentKingdom, formerRulingClan, AbdicationMonarch, AbdicationLaws, AbdicationCauseId) == true;
                        if (!recorded)
                        {
                            _ultimatumResolved = false;
                            return UltimatumResolution.Failed;
                        }
                        acceptedDemandDetail = new TextObject("{=BC_Msg_AvoidedWar_Abdication}to abdicate the throne");
                        break;
                    }
                    bool successionStarted = resolutionBehavior?.TryBeginAcceptedAbdicationVote(
                        ParentKingdom,
                        Leader,
                        formerRulingClan) ?? false;

                    if (!successionStarted && ElectiveSuccessionBehavior.UsesElection(ParentKingdom))
                    {
                        _ultimatumResolved = false;
                        return UltimatumResolution.Failed;
                    }

                    // Accepted abdication must never become a purely cosmetic outcome. If the
                    // election machinery cannot retain a valid decision, honor the concession
                    // through a direct legal handoff to the faction leader.
                    if (!successionStarted
                        && Leader != null
                        && Leader != formerRulingClan
                        && NobleClanEligibilityHelper.IsValidRulingClan(Leader, ParentKingdom))
                    {
                        resolutionBehavior?.ClearSuccessionStateForKingdom(
                            ParentKingdom,
                            "accepted abdication election fallback");
                        ParentKingdom.RulingClan = Leader;
                        if (Campaign.Current.GetCampaignBehavior<FeudalTitleBehavior>()
                            ?.TrySetKingdomTitleRuler(
                                ParentKingdom,
                                Leader,
                                legalTransfer: true,
                                reason: "accepted abdication fallback") == true)
                            CrownAccessionBehavior.Instance?.ReportSurrender(ParentKingdom, ElectiveSuccessionBehavior.LegalHead(formerRulingClan),
                                ElectiveSuccessionBehavior.LegalHead(Leader));
                        BellumCivileLogger.Log(
                            $"Applied direct accepted-abdication fallback; kingdom={ParentKingdom.StringId}; former={formerRulingClan?.StringId ?? "none"}; successor={Leader.StringId}.");
                    }

                    if (!successionStarted && ParentKingdom.RulingClan != Leader)
                    {
                        BellumCivileLogger.Log(
                            $"Could not honor accepted abdication; kingdom={ParentKingdom.StringId}; former={formerRulingClan?.StringId ?? "none"}; candidate={Leader?.StringId ?? "none"}. The ultimatum will proceed as refused instead of reporting a false abdication.");
                        _ultimatumResolved = false;
                        return RefuseDemandsAndRebel(null, suppressAutomaticPlayerChoice: false);
                    }

                    acceptedDemandDetail = new TextObject("{=BC_Msg_AvoidedWar_Abdication}to abdicate the throne");
                    break;

                case FactionType.InstallRuler:
                    Hero displaced = ElectiveSuccessionBehavior.LegalHead(ParentKingdom.RulingClan);
                    Campaign.Current.GetCampaignBehavior<DynasticHeirBehavior>()?.MarkAsUsurper(ParentKingdom);
                    Campaign.Current.GetCampaignBehavior<CivilWarResolutionBehavior>()
                        ?.ClearSuccessionStateForKingdom(ParentKingdom, "accepted install-ruler ultimatum");
                    ParentKingdom.RulingClan = Leader;
                    if (Campaign.Current.GetCampaignBehavior<FeudalTitleBehavior>()
                        ?.TrySetKingdomTitleRuler(ParentKingdom, Leader, legalTransfer: true, reason: "accepted install-ruler ultimatum") == true)
                        CrownAccessionBehavior.Instance?.ReportSurrender(ParentKingdom, displaced, ElectiveSuccessionBehavior.LegalHead(Leader));
                    acceptedDemandDetail = new TextObject("{=BC_Msg_AvoidedWar_InstallRuler}to surrender the crown to {LEADER_NAME} of the {CLAN_NAME}");
                    acceptedDemandDetail.SetTextVariable("LEADER_NAME", Leader?.Leader?.Name ?? Leader?.Name);
                    acceptedDemandDetail.SetTextVariable("CLAN_NAME", Leader?.Name ?? new TextObject(""));
                    break;

                case FactionType.CrownTitleClaim:
                    if (!TrySettleAcceptedCrownClaim())
                    {
                        _ultimatumResolved = false;
                        return UltimatumResolution.Failed;
                    }
                    acceptedDemandDetail = CrownClaimDemand();
                    break;

                case FactionType.Royalists:
                case FactionType.Glory:
                case FactionType.Nobility:
                case FactionType.Liberty:
                case FactionType.Tradition:
                    break;
            }

            Campaign.Current.GetCampaignBehavior<IdeologyBehavior>()
                ?.ApplyAcceptedUltimatumPacification(ParentKingdom, pacifiedMembers, AcceptedUltimatumPacifiedDays);

            TextObject msg = new TextObject("{=BC_Msg_AvoidedWar}{KINGDOM_NAME} has avoided civil war by accepting the demands of the {FACTION_NAME} {DEMAND_DETAIL}.");
            msg.SetTextVariable("KINGDOM_NAME", ParentKingdom.Name);
            msg.SetTextVariable("FACTION_NAME", GetDisplayName());
            msg.SetTextVariable("DEMAND_DETAIL", acceptedDemandDetail);
            BellumCivileNotifications.Show(msg, BellumNotificationColors.Warning, primaryKingdom: ParentKingdom, primaryClan: Leader);
            Campaign.Current.GetCampaignBehavior<RebellionSummaryBehavior>()?.RecordOutcome(this, RebellionSummaryOutcome.AcceptedUltimatum);
            Campaign.Current.GetCampaignBehavior<FactionManagerBehavior>()?.RemoveFaction(this);
            return UltimatumResolution.DemandsAccepted;
        }

        internal bool TryPrepareRevocationResistance(out bool wasJudgmentResistance, out string failure)
        {
            wasJudgmentResistance = _judgmentResistance;
            MarkJudgmentResistance();
            if (CanTriggerUltimatum(out Settlement unsafeSettlement))
            {
                failure = null;
                return true;
            }

            _judgmentResistance = wasJudgmentResistance;
            failure = GetUltimatumPreflightFailure(unsafeSettlement);
            return false;
        }

        internal void CancelRevocationResistance(bool wasJudgmentResistance)
        {
            _judgmentResistance = wasJudgmentResistance;
            _ultimatumPending = false;
        }

        internal UltimatumResolution StartImmediateRevocationResistance(Clan holder)
        {
            if (Type != FactionType.Abdication || Leader != holder || !CanTriggerUltimatum(out _))
                return UltimatumResolution.Failed;

            return RefuseDemandsAndRebel(null, suppressAutomaticPlayerChoice: false, committedRevocationDefier: holder);
        }

        private UltimatumResolution RefuseDemandsAndRebel(CivilWarPlayerCallContext explicitPlayerCall, bool suppressAutomaticPlayerChoice,
            Clan committedRevocationDefier = null) =>
            ResolveRefusedUltimatum(explicitPlayerCall, suppressAutomaticPlayerChoice, committedRevocationDefier, timing: null);

        private UltimatumResolution ResolveRefusedUltimatum(CivilWarPlayerCallContext explicitPlayerCall, bool suppressAutomaticPlayerChoice,
            Clan committedRevocationDefier, CourtCoalitionTiming timing)
        {
            if (Type == FactionType.CrownTitleClaim && CrownClaimState() != CrownTitleClaimState.Valid)
            {
                _ultimatumPending = false;
                return UltimatumResolution.Failed;
            }
            if (!TryGetRebellionCrown(out _, out _) || !FactionManagerBehavior.SuccessionOpportunityReady(ParentKingdom))
                return UltimatumResolution.Failed;
            if (!TryResolveUltimatum("refused"))
                return UltimatumResolution.Failed;

            bool playerWasRebelFactionMember = Clan.PlayerClan != null
                && Clan.PlayerClan != Leader
                && Clan.PlayerClan != committedRevocationDefier
                && Members.Contains(Clan.PlayerClan);
            if (playerWasRebelFactionMember)
                RemoveMember(Clan.PlayerClan);

            long started = timing != null ? Stopwatch.GetTimestamp() : 0;
            RallyAiSupportersOnce();
            timing?.Finish(CourtCoalitionTiming.Phase.Rally, started);
            CivilWarPlayerCallContext playerCall = suppressAutomaticPlayerChoice
                || (committedRevocationDefier != null && Clan.PlayerClan == committedRevocationDefier)
                ? null
                : CivilWarSolidarityHelper.BuildPlayerCallContext(this, playerWasRebelFactionMember, explicitPlayerCall);

            started = timing != null ? Stopwatch.GetTimestamp() : 0;
            bool warStarted = StartOpenRebellion(playerCall, clearStandaloneLeaderWar: false, out string failureReason);
            timing?.Finish(CourtCoalitionTiming.Phase.WarCreation, started);
            if (warStarted)
                return UltimatumResolution.RebellionStarted;

            BellumCivileLogger.Log(
                $"Ultimatum refusal failed to create a rebellion; faction={Name}; leader={Leader?.StringId ?? "none"}; parent={ParentKingdom?.StringId ?? "none"}; reason={failureReason ?? "unknown"}.");

            // A clean failure remains retryable. Partial transitions retain their flags so the
            // daily legacy-state reconciler can finish adopting the rebel kingdom safely.
            if (!HasTrackedRebelKingdom && Leader?.Kingdom == ParentKingdom)
            {
                _ultimatumPending = false;
                _ultimatumResolved = false;
                _rebellionCreationStarted = false;
                _rebellionCreationCompleted = false;
            }

            return UltimatumResolution.Failed;
        }

        /// <summary>
        /// Starts a landed player's secession directly from the kingdom-menu choice, before
        /// vanilla detaches the clan into a clan-level war. Keeping the parent membership intact
        /// until supporters are assessed lets feudal and personal calls to arms resolve normally.
        /// </summary>
        internal bool StartImmediateSecessionFromParentRealm()
        {
            if (Campaign.Current?.GetCampaignBehavior<FactionManagerBehavior>()?.IsCivilWarGraceBlocked(this) == true) return false;
            if (IsIdeology
                || IsCivilWarActive()
                || HasTrackedRebelKingdom
                || Leader == null
                || Leader.IsEliminated
                || ParentKingdom == null
                || ParentKingdom.IsEliminated
                || Leader.Kingdom != ParentKingdom
                || ParentKingdom.RulingClan == Leader)
            {
                return false;
            }

            RallyAiSupportersOnce();
            return StartOpenRebellion(playerCall: null, clearStandaloneLeaderWar: false, out _);
        }

        /// <summary>
        /// Adopts Bannerlord's clan-versus-kingdom war after a landed clan leaves its realm
        /// with its holdings. The player's departure choice already serves as the ultimatum,
        /// so this enters the armed independence phase directly.
        /// </summary>
        internal bool StartImmediateSecessionAfterVanillaDeparture()
        {
            if (IsIdeology
                || IsCivilWarActive()
                || HasTrackedRebelKingdom
                || Leader == null
                || Leader.IsEliminated
                || ParentKingdom == null
                || ParentKingdom.IsEliminated
                || Leader.Kingdom != null
                || !Leader.IsAtWarWith(ParentKingdom))
            {
                return false;
            }

            RallyAiSupportersOnce();
            CivilWarPlayerCallContext playerCall = CivilWarSolidarityHelper.BuildPlayerCallContext(
                this,
                playerWasRebelFactionMember: false,
                explicitContext: null);

            return StartOpenRebellion(playerCall, clearStandaloneLeaderWar: true, out _);
        }

        private bool StartOpenRebellion(
            CivilWarPlayerCallContext playerCall,
            bool clearStandaloneLeaderWar,
            out string failureReason,
            bool resumeChallenge = false)
        {
            failureReason = null;
            if (!KingdomCreationSafetyHelper.IsValidFounder(Leader))
            {
                failureReason = "the faction has no living clan leader";
                return false;
            }

            if (_rebellionCreationStarted && !resumeChallenge)
            {
                failureReason = "rebellion creation was already started";
                return false;
            }

            if (_rebellionCreationCompleted)
            {
                if (resumeChallenge) return TryValidateActiveRebellion(out _, out failureReason);
                failureReason = "rebellion creation was already completed";
                return false;
            }

            if (IsCivilWarActive() && !resumeChallenge)
            {
                failureReason = "the civil war is already active";
                return false;
            }

            if (HasTrackedRebelKingdom && !resumeChallenge)
            {
                failureReason = "the faction already tracks a rebel kingdom";
                return false;
            }

            if (!TryGetRebellionCrown(out Clan crown, out failureReason)) return false;
            if (!resumeChallenge && !FactionManagerBehavior.SuccessionOpportunityReady(ParentKingdom))
            { failureReason = "the crown transition is still pending"; return false; }
            long startupStarted = Stopwatch.GetTimestamp();
            if (Members.Contains(crown)) RemoveMember(crown);
            TextObject rebelName;

            if (IsGrandCoalition)
            {
                rebelName = GetDisplayName();
            }
            else
            {
                switch (Type)
                {
                    case FactionType.Independence: rebelName = new TextObject("{=BC_FacName_Indep}{CLAN_NAME} Secessionists"); break;
                    case FactionType.InstallRuler: rebelName = new TextObject("{=BC_FacName_Install}{CLAN_NAME} Claimants"); break;
                    case FactionType.CrownTitleClaim: rebelName = GetDisplayName(); break;
                    case FactionType.Abdication:
                    default: rebelName = new TextObject("{=BC_FacName_Abdic}{CLAN_NAME} Coalition"); break;
                }
            }

            rebelName.SetTextVariable("CLAN_NAME", Leader.Name);

            string uniqueRebelId = resumeChallenge ? ParentKingdom.StringId + "_rebels_challenge_" + _successionChallengeId
                : ParentKingdom.StringId + "_rebels_" + Leader.StringId;
            Kingdom rebelKingdom = resumeChallenge ? GetTrackedRebelKingdomIncludingEliminated() : null;
            rebelKingdom = rebelKingdom ?? Kingdom.All.FirstOrDefault(k => k.StringId == uniqueRebelId && (!k.IsEliminated || resumeChallenge));
            if (rebelKingdom?.IsEliminated == true) { failureReason = "the recorded challenge shell was eliminated"; return false; }
            if (rebelKingdom == null)
            {
                string rebelId = uniqueRebelId;
                int idSuffix = 0;
                while (Kingdom.All.Any(k => k.StringId == rebelId))
                    rebelId = uniqueRebelId + "_" + (++idSuffix);
                rebelKingdom = KingdomCreationSafetyHelper.CreateKingdom(rebelId, Leader);
            }
            if (resumeChallenge) SetRebelKingdom(rebelKingdom);

            if (!KingdomCreationSafetyHelper.PrepareRuler(rebelKingdom, Leader, "start rebellion"))
            {
                failureReason = "the rebel kingdom has no valid intended ruler";
                return false;
            }
            _rebellionCreationStarted = true;

            Settlement rebelSettlement = Leader.Settlements.FirstOrDefault() ?? ParentKingdom.Settlements.FirstOrDefault() ?? Settlement.All.FirstOrDefault(s => s.IsTown || s.IsCastle);

            var rebelVisuals = KingdomVisualHelper.ResolveBreakawayKingdomVisuals(ParentKingdom, Leader, rebelKingdom.StringId);

            if (!resumeChallenge || !_challengeShellInitialized)
            {
                rebelKingdom.InitializeKingdom(rebelName, rebelName, Leader?.Culture ?? ParentKingdom.Culture, rebelVisuals.Banner, rebelVisuals.PrimaryColor, rebelVisuals.SecondaryColor, rebelSettlement, new TextObject(""), new TextObject(""), new TextObject(""));
                if (resumeChallenge) _challengeShellInitialized = true;
            }
            KingdomVisualHelper.ApplyKingdomPalette(rebelKingdom, rebelVisuals);
            RebelPolicyHelper.ApplyIndependencePolicyProfile(this, rebelKingdom);
            SetRebelKingdom(rebelKingdom);
            long shellReady = Stopwatch.GetTimestamp();
            CaptureCrownClaimStartingFiefs();
            CaptureCivilWarStartFiefCounts(ParentKingdom.Clans);
            CaptureCivilWarStartFiefCounts(Members);
            CaptureCivilWarStartInfluence(ParentKingdom.Clans);
            CaptureCivilWarStartInfluence(Members);
            Campaign.Current.GetCampaignBehavior<ClaimFeudBehavior>()
                ?.CooldownFeudsForCivilWarParticipants(Members, $"civil war started by {Name}");

            bool preserveRebelClanBanners = !rebelVisuals.RecolorMemberClans;
            Dictionary<Clan, Banner> preservedRebelBanners = preserveRebelClanBanners
                ? KingdomVisualHelper.CaptureClanBannersToPreserve(Members)
                : null;

            if (clearStandaloneLeaderWar && Leader.IsAtWarWith(ParentKingdom))
            {
                // This is a representation change, not a negotiated peace. Clear the short-lived
                // clan stance silently before the same conflict is declared between realm shells.
                FactionManager.SetNeutral(Leader, ParentKingdom);
                FactionHelper.FinishAllRelatedHostileActionsOfFactionToFaction(Leader, ParentKingdom);
                FactionHelper.FinishAllRelatedHostileActionsOfFactionToFaction(ParentKingdom, Leader);
            }

            int transferCalls = 0;
            long prepared = Stopwatch.GetTimestamp();
            long transferred;
            var pendingVisualRefresh = new HashSet<Clan>();
            try
            {
                if (!RebellionCrownUnchanged(crown, out failureReason)) return false;
                if (Leader.Kingdom != rebelKingdom)
                {
                    TransferCivilWarClan(Leader, rebelKingdom, preserveRebelClanBanners, showNotification: false, pendingVisualRefresh);
                    transferCalls++;
                }
                rebelKingdom.RulingClan = Leader;
                Campaign.Current.GetCampaignBehavior<FactionManagerBehavior>()
                    ?.ValidateTransitionRulerOnce(rebelKingdom, Leader, $"civil war creation against {ParentKingdom.StringId}");

                foreach (Clan member in Members.ToList())
                {
                    if (!RebellionCrownUnchanged(crown, out failureReason)) return false;
                    if (member != null && member != Leader && member != crown && !member.IsEliminated && member.Kingdom == ParentKingdom)
                    {
                        TransferCivilWarClan(member, rebelKingdom, preserveRebelClanBanners, showNotification: false, pendingVisualRefresh);
                        transferCalls++;
                    }
                }

                if (Leader?.Kingdom == rebelKingdom && rebelKingdom.RulingClan != Leader)
                    rebelKingdom.RulingClan = Leader;

                transferred = Stopwatch.GetTimestamp();
                if (preserveRebelClanBanners)
                    KingdomVisualHelper.RestoreClanBannersAndQueueVisualRefresh(preservedRebelBanners, pendingVisualRefresh);
                else
                    KingdomVisualHelper.ReapplyKingdomPaletteAfterClanChanges(rebelKingdom, rebelVisuals);
            }
            finally
            {
                // Membership and banner changes are immediate. Only the visual dirty flags are combined.
                KingdomVisualHelper.RefreshQueuedClanVisuals(pendingVisualRefresh);
            }
            long visualsReady = Stopwatch.GetTimestamp();

            if (!RebellionCrownUnchanged(crown, out failureReason)) return false;
            if (!rebelKingdom.IsAtWarWith(ParentKingdom))
                ModIntegrationHelper.ExecuteWithAIInfluenceDiplomacyBypass(
                    () => DeclareWarAction.ApplyByDefault(rebelKingdom, ParentKingdom));
            long declared = Stopwatch.GetTimestamp();

            if (!RebellionCrownUnchanged(crown, out failureReason)
                || !TryValidateActiveRebellion(out _, out failureReason))
            {
                BellumCivileLogger.Log(
                    $"Rebellion creation failed postcondition validation; faction={Name}; rebel={rebelKingdom?.StringId ?? "none"}; parent={ParentKingdom?.StringId ?? "none"}; reason={failureReason ?? "unknown"}.");
                return false;
            }

            if (!resumeChallenge || !_challengeWarRegistered)
            {
                Campaign.Current.GetCampaignBehavior<WarScoreBehavior>()?.RegisterCivilWar(this, rebelKingdom);
                Campaign.Current.GetCampaignBehavior<CivilWarInterventionBehavior>()?.ApplyLock(rebelKingdom, 30);
                Campaign.Current.GetCampaignBehavior<RebellionSummaryBehavior>()?.RecordCivilWarStarted(this, rebelKingdom);
                if (!resumeChallenge)
                    Campaign.Current.GetCampaignBehavior<PrivyCouncilBehavior>()?.OnConspiracyErupted(ParentKingdom);
                if (resumeChallenge) _challengeWarRegistered = true;
            }
            _rebellionCreationCompleted = true;

            TextObject msg2 = new TextObject("{=BC_Msg_RealmFractures}The realm fractures. {LEADER_NAME} has raised their banners in open rebellion against {KINGDOM_NAME}.");
            CivilWarConflictBehavior.Instance?.Observe(this, rebelKingdom,
                Campaign.Current.GetCampaignBehavior<WarScoreBehavior>()?.GetActiveWar(rebelKingdom, ParentKingdom));
            msg2.SetTextVariable("LEADER_NAME", Leader.Name);
            msg2.SetTextVariable("KINGDOM_NAME", ParentKingdom.Name);
            if (!resumeChallenge || !_challengeWarAnnounced)
            {
                if (resumeChallenge) _challengeWarAnnounced = true;
                BellumCivileNotifications.Show(msg2, BellumNotificationColors.Rebellion, primaryKingdom: ParentKingdom, secondaryKingdom: rebelKingdom, primaryClan: Leader, isMajorEvent: true);
            }

            if (playerCall != null)
                NotificationHelper.ShowCivilWarSolidarityChoiceToPlayer(this, playerCall);

            long completed = Stopwatch.GetTimestamp();
            if (completed - startupStarted >= Stopwatch.Frequency / 100)
            {
                string day = CampaignTime.Now.ToDays.ToString("0.###", CultureInfo.InvariantCulture);
                BellumCivileLogger.Log($"Rebellion startup timing; day={day}; realm={ParentKingdom?.StringId}; rebel={rebelKingdom.StringId}; "
                    + $"transfer_calls={transferCalls}; refreshed_clans={pendingVisualRefresh.Count}; total_ms={StartupMs(completed - startupStarted)}; "
                    + $"shell_ms={StartupMs(shellReady - startupStarted)}; prepare_ms={StartupMs(prepared - shellReady)}; "
                    + $"transfer_ms={StartupMs(transferred - prepared)}; visuals_ms={StartupMs(visualsReady - transferred)}; "
                    + $"declare_ms={StartupMs(declared - visualsReady)}; finalize_ms={StartupMs(completed - declared)}");
            }

            return true;
        }

        private static string StartupMs(long ticks) => (ticks * 1000d / Stopwatch.Frequency).ToString("0.###", CultureInfo.InvariantCulture);

        private bool TryGetRebellionCrown(out Clan crown, out string failureReason)
        {
            crown = ParentKingdom?.RulingClan;
            failureReason = null;
            if (ParentKingdom == null || ParentKingdom.IsEliminated
                || !NobleClanEligibilityHelper.IsValidRulingClan(crown, ParentKingdom))
                failureReason = "the parent kingdom has no valid reigning clan";
            else if (Leader == crown)
                failureReason = "the faction leader is the parent kingdom's reigning clan";
            return failureReason == null;
        }

        private bool RebellionCrownUnchanged(Clan expected, out string failureReason)
        {
            if (!TryGetRebellionCrown(out Clan current, out failureReason)) return false;
            if (current == expected) return true;
            failureReason = "the parent kingdom's ruler changed during rebellion startup";
            return false;
        }

        internal bool TryValidateActiveRebellion(out Kingdom rebelKingdom, out string failureReason)
        {
            rebelKingdom = GetRebelKingdom();
            failureReason = null;

            if (ParentKingdom == null || ParentKingdom.IsEliminated)
            {
                failureReason = "the parent kingdom is missing or eliminated";
                return false;
            }

            if (Leader == null || Leader.IsEliminated)
            {
                failureReason = "the faction leader is missing or eliminated";
                return false;
            }

            if (rebelKingdom == null || rebelKingdom.IsEliminated)
            {
                failureReason = "the rebel kingdom is missing or eliminated";
                return false;
            }

            if (!IsTrackedRebelKingdom(rebelKingdom))
            {
                failureReason = "the faction does not track the rebel kingdom";
                return false;
            }

            if (Leader.Kingdom != rebelKingdom)
            {
                failureReason = "the faction leader was not transferred to the rebel kingdom";
                return false;
            }

            if (rebelKingdom.RulingClan != Leader)
            {
                failureReason = "the faction leader is not the rebel kingdom's ruling clan";
                return false;
            }

            if (!rebelKingdom.IsAtWarWith(ParentKingdom))
            {
                failureReason = "the rebel kingdom is not at war with its parent kingdom";
                return false;
            }

            return true;
        }

        private bool TryResolveUltimatum(string outcome)
        {
            if (_ultimatumResolved)
            {
                BellumCivileLogger.Log($"Ignored duplicate ultimatum callback; faction={Name}; outcome={outcome ?? "unknown"}.");
                return false;
            }

            _ultimatumPending = false;
            _ultimatumResolved = true;
            return true;
        }

        private void RallyAiSupportersOnce()
        {
            if (_solidarityRecruitmentApplied)
                return;

            _solidarityRecruitmentApplied = true;
            CivilWarSolidarityHelper.RallyAiSupporters(this);
        }

        internal static int CalculateDesiredFiefs(Clan clan)
        {
            return ClanFiefDesireHelper.CalculateDesiredFiefs(clan);
        }

        public void CaptureCivilWarStartFiefCounts(IEnumerable<Clan> clans)
        {
            EnsureCivilWarFiefSnapshotInitialized();

            foreach (Clan clan in clans ?? Enumerable.Empty<Clan>())
                CaptureCivilWarStartFiefCount(clan);
        }

        public void CaptureCivilWarStartInfluence(IEnumerable<Clan> clans)
        {
            EnsureCivilWarInfluenceSnapshotInitialized();

            foreach (Clan clan in clans ?? Enumerable.Empty<Clan>())
                CaptureCivilWarStartInfluence(clan);
        }

        public void CaptureCivilWarStartFiefCount(Clan clan)
        {
            if (clan == null) return;

            EnsureCivilWarFiefSnapshotInitialized();
            if (_civilWarStartFiefClans.Contains(clan))
                return;

            _civilWarStartFiefClans.Add(clan);
            _civilWarStartFiefCounts.Add(clan.Fiefs.Count);
        }

        public void CaptureCivilWarStartInfluence(Clan clan)
        {
            if (clan == null) return;

            EnsureCivilWarInfluenceSnapshotInitialized();
            if (_civilWarStartInfluenceClans.Contains(clan))
                return;

            _civilWarStartInfluenceClans.Add(clan);
            _civilWarStartInfluenceValues.Add(TaleWorlds.Library.MathF.Max(0f, clan.Influence));
        }

        public void MoveClanToKingdomPreservingCivilWarInfluence(Clan clan, Kingdom targetKingdom, bool preserveCustomBanner = true, bool showNotification = false)
            => TransferCivilWarClan(clan, targetKingdom, preserveCustomBanner, showNotification, null);

        private void TransferCivilWarClan(Clan clan, Kingdom targetKingdom, bool preserveCustomBanner, bool showNotification,
            HashSet<Clan> pendingVisualRefresh)
        {
            if (clan == null || targetKingdom == null || clan.IsUnderMercenaryService)
                return;

            CaptureCivilWarStartInfluence(clan);

            if (pendingVisualRefresh != null)
                KingdomVisualHelper.JoinWithBannerPolicy(clan, targetKingdom, preserveCustomBanner, showNotification, pendingVisualRefresh);
            else if (preserveCustomBanner)
                KingdomVisualHelper.ApplyJoinToKingdomPreservingCustomBanner(clan, targetKingdom, showNotification);
            else
                KingdomVisualHelper.ApplyJoinToKingdomWithBannerPolicy(clan, targetKingdom, preserveCustomBanner: false, showNotification: showNotification);

            RestoreCivilWarInfluenceSnapshot(clan);
        }

        public void RestoreCivilWarInfluenceSnapshots(IEnumerable<Clan> clans)
        {
            EnsureCivilWarInfluenceSnapshotInitialized();

            foreach (Clan clan in clans ?? Enumerable.Empty<Clan>())
                RestoreCivilWarInfluenceSnapshot(clan);
        }

        public void RestoreCivilWarInfluenceSnapshot(Clan clan)
        {
            if (clan == null)
                return;

            EnsureCivilWarInfluenceSnapshotInitialized();
            int index = _civilWarStartInfluenceClans.IndexOf(clan);
            if (index < 0 || index >= _civilWarStartInfluenceValues.Count)
                return;

            float snapshot = TaleWorlds.Library.MathF.Max(0f, _civilWarStartInfluenceValues[index]);
            if (clan.Influence < snapshot)
                clan.Influence = snapshot;
        }

        public string ExportCivilWarStartFiefSnapshot()
        {
            EnsureCivilWarFiefSnapshotInitialized();

            List<string> entries = new List<string>();
            int count = TaleWorlds.Library.MathF.Min(_civilWarStartFiefClans.Count, _civilWarStartFiefCounts.Count);
            for (int i = 0; i < count; i++)
            {
                Clan clan = _civilWarStartFiefClans[i];
                if (clan == null || string.IsNullOrEmpty(clan.StringId))
                    continue;

                entries.Add(clan.StringId + ":" + _civilWarStartFiefCounts[i]);
            }

            return string.Join(",", entries);
        }

        private void EnsureCivilWarFiefSnapshotInitialized()
        {
            if (_civilWarStartFiefClans == null) _civilWarStartFiefClans = new List<Clan>();
            if (_civilWarStartFiefCounts == null) _civilWarStartFiefCounts = new List<int>();
        }

        private void EnsureCivilWarInfluenceSnapshotInitialized()
        {
            if (_civilWarStartInfluenceClans == null) _civilWarStartInfluenceClans = new List<Clan>();
            if (_civilWarStartInfluenceValues == null) _civilWarStartInfluenceValues = new List<float>();
        }

        public void HandleClanDestroyed(Clan clan)
        {
            _loyalClan = null;
        }
    }
}
