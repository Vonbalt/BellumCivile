using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;

namespace BellumCivile
{
    public sealed class TreatyCouncilMemberEvaluation
    {
        public Clan Clan { get; }
        public float Enthusiasm { get; }
        public float Influence { get; }
        public float Utility { get; }
        public TreatyCouncilVoteStance Stance { get; }
        public int InfluenceCommitment { get; }
        internal bool WouldVetoTreaty => Stance == TreatyCouncilVoteStance.Nay
            && Utility <= BellumCivileConstants.TreatyRulerStrongRejectionUtility;
        public TreatyCouncilAbstentionReason AbstentionReason { get; }
        public IReadOnlyList<TreatyCouncilReason> Reasons { get; }
        public TreatyCouncilReason PrimaryReason => Reasons.OrderByDescending(reason => System.Math.Abs(reason.Amount)).FirstOrDefault();

        public TreatyCouncilMemberEvaluation(Clan clan, float enthusiasm, float influence, float utility, TreatyCouncilVoteStance stance, int influenceCommitment, IEnumerable<TreatyCouncilReason> reasons)
            : this(clan, enthusiasm, influence, utility, stance, influenceCommitment, reasons, TreatyCouncilAbstentionReason.None)
        {
        }

        public TreatyCouncilMemberEvaluation(Clan clan, float enthusiasm, float influence, float utility, TreatyCouncilVoteStance stance, int influenceCommitment, IEnumerable<TreatyCouncilReason> reasons, TreatyCouncilAbstentionReason abstentionReason)
        {
            Clan = clan;
            Enthusiasm = enthusiasm;
            Influence = influence;
            Utility = utility;
            Stance = stance;
            InfluenceCommitment = influenceCommitment;
            AbstentionReason = abstentionReason;
            Reasons = reasons?.ToList() ?? new List<TreatyCouncilReason>();
        }
    }
}
