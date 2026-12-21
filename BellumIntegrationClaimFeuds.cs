using System;
using System.Collections.Generic;
using BellumCivile.Behaviors;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Localization;

namespace BellumCivile
{
    // Suppression is a separate realm-wide Crown action, not a verdict.
    public enum ClaimFeudVerdict { UpholdClaimant = 1, UpholdHolder = 2, Abstain = 3 }

    /// <summary>One active private dispute. Supporters exclude the two principals and unconfirmed projections.</summary>
    public sealed class ClaimFeudSnapshot
    {
        public string Id { get; }
        public Kingdom Realm { get; }
        public Hero Ruler { get; }
        public Clan Claimant { get; }
        public Hero ClaimantLeader { get; }
        public Clan Holder { get; }
        public Hero HolderLeader { get; }
        public string TitleId { get; }
        public string TitleName { get; }
        public FeudalClaimStrength ClaimStrength { get; }
        public ClaimFeudState Stage { get; }
        public float Intensity { get; }
        public ClaimFeudJudgment Judgment { get; }
        public IReadOnlyList<Clan> ClaimantSupporters { get; }
        public IReadOnlyList<Clan> HolderSupporters { get; }
        public bool CanJudge { get; }

        internal ClaimFeudSnapshot(ClaimFeudRecord record, Kingdom realm, Clan claimant, Clan holder,
            string titleName, IReadOnlyList<Clan> claimantSupporters, IReadOnlyList<Clan> holderSupporters, bool canJudge)
        {
            Id = record.IntegrationId;
            Realm = realm;
            Ruler = realm.RulingClan?.Leader;
            Claimant = claimant;
            ClaimantLeader = claimant.Leader;
            Holder = holder;
            HolderLeader = holder.Leader;
            TitleId = record.TargetTitleId;
            TitleName = titleName;
            ClaimStrength = record.ClaimStrength;
            Stage = record.State;
            Intensity = record.Pressure;
            Judgment = record.Judgment;
            ClaimantSupporters = claimantSupporters;
            HolderSupporters = holderSupporters;
            CanJudge = canJudge;
        }
    }

    public static partial class BellumIntegration
    {
        private static ClaimFeudBehavior ClaimFeuds
        {
            get
            {
                BellumIntegrationBehavior.RequireCampaignThread();
                return Campaign.Current.GetCampaignBehavior<ClaimFeudBehavior>();
            }
        }

        /// <summary>Active private feuds of the parent realm, not dormant title claims or Crown rebellions.</summary>
        public static IReadOnlyList<ClaimFeudSnapshot> GetClaimFeuds(Kingdom realm) =>
            ClaimFeuds?.GetFeudSnapshots(realm) ?? Array.Empty<ClaimFeudSnapshot>();

        /// <summary>Notifies when a petition is queued. Unanswered petitions follow Bellum's normal daily processing.</summary>
        public static event Action<ClaimFeudSnapshot> ClaimFeudPetitionReady
        {
            add { var feuds = ClaimFeuds; if (feuds != null) feuds.PetitionReady += value; }
            remove { var feuds = ClaimFeuds; if (feuds != null) feuds.PetitionReady -= value; }
        }

        internal static TextObject UnavailablePetition() => new TextObject(
            "{=BC_Integration_PetitionUnavailable}This feud is not awaiting judgment by this ruler.");

        public static bool CanJudgeClaimFeud(Hero ruler, string feudId, out TextObject reason)
        {
            var feuds = ClaimFeuds;
            if (feuds != null) return feuds.TryHandlePetition(ruler, feudId, null, out reason);
            reason = UnavailablePetition();
            return false;
        }

        /// <summary>True means the Crown's verdict was recorded, not that the losing house obeyed it.</summary>
        public static bool TryJudgeClaimFeud(Hero ruler, string feudId, ClaimFeudVerdict verdict, out TextObject reason)
        {
            var feuds = ClaimFeuds;
            if (feuds != null) return feuds.TryHandlePetition(ruler, feudId, verdict, out reason);
            reason = UnavailablePetition();
            return false;
        }
    }
}
