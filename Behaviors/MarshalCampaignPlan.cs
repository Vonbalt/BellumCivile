using System;
using System.Collections.Generic;
using System.Linq;
using BellumCivile.WarPeace;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace BellumCivile.Behaviors
{
    internal enum MarshalGoal { Battle = 0, Defend = 1, Liberation = 2, Take = 3, Reclaim = 4, Raid = 5, Ancestral = 6 }

    internal sealed class MarshalCampaignPlan
    {
        internal MarshalGoal Goal;
        internal int Required;
        internal List<string> Targets = new List<string>();

        internal static int Priority(bool liberation, bool defending, bool occupied, float score, bool territorial)
            => liberation ? 5 : defending && occupied ? 4 : score <= -25 ? 3 : territorial ? 2 : 1;

        internal static int RequiredCount(MarshalGoal goal, int count)
        {
            if (goal == MarshalGoal.Battle) return 3;
            if (goal == MarshalGoal.Reclaim) return Math.Min(3, count / 2 + 1);
            if (goal == MarshalGoal.Ancestral) return Math.Min(3, count);
            if (goal == MarshalGoal.Raid) return Math.Min(2, count);
            return goal == MarshalGoal.Defend ? count : 1;
        }

        internal static MarshalGoal GoalFor(bool defending, WarTargetMotiveType? motive)
        {
            if (defending) return MarshalGoal.Defend;
            switch (motive)
            {
                case WarTargetMotiveType.Liberation: return MarshalGoal.Liberation;
                case WarTargetMotiveType.StrongClaim:
                case WarTargetMotiveType.WeakClaim:
                case WarTargetMotiveType.DeJureReclamation: return MarshalGoal.Reclaim;
                case WarTargetMotiveType.CulturalUnification: return MarshalGoal.Ancestral;
                case WarTargetMotiveType.RealmPlunderOpportunity: return MarshalGoal.Raid;
                case WarTargetMotiveType.RichFrontierPrize:
                case WarTargetMotiveType.LocalLandFrontier:
                case WarTargetMotiveType.RealmLandFrontier:
                case WarTargetMotiveType.LocalMaritimeFrontier:
                case WarTargetMotiveType.RealmMaritimeReach: return MarshalGoal.Take;
                default: return MarshalGoal.Battle;
            }
        }

        internal static MarshalCampaignPlan Choose(Kingdom realm, Kingdom enemy, WarScoreRecord war,
            WarTargetMotiveType? motive, string subject)
        {
            var plan = new MarshalCampaignPlan { Goal = GoalFor(war.DefenderKingdomId == realm.StringId, motive) };
            var battle = new MarshalCampaignPlan { Goal = MarshalGoal.Battle, Required = 3 };
            if (plan.Goal == MarshalGoal.Battle) return battle;
            if (plan.Goal == MarshalGoal.Liberation) { plan.Required = 1; return plan; }

            // Include occupied objectives when the player takes office partway through the war.
            var original = plan.Goal == MarshalGoal.Defend ? realm : enemy;
            var pool = war.FiefSnapshots.Where(s => s != null && s.OriginalOwnerKingdomId == original.StringId)
                .Select(s => Settlement.Find(s.SettlementId)).Where(s => s?.IsFortification == true &&
                    (s.MapFaction == realm || s.MapFaction == enemy)).Distinct().ToList();
            IEnumerable<Settlement> candidates = pool;
            switch (plan.Goal)
            {
                case MarshalGoal.Reclaim:
                    var titles = FeudalTitleBehavior.Instance;
                    var title = string.IsNullOrEmpty(subject) ? null : titles?.GetTitle(subject);
                    if (title?.IsActive != true) return battle;
                    var ids = new HashSet<string>(titles.GetDescendantBaronyTitles(title).Select(t => t.CapitalSettlementId));
                    if (title.TitleType == FeudalTitleType.Barony) ids.Add(title.CapitalSettlementId);
                    candidates = pool.Where(s => ids.Contains(s.StringId));
                    break;
                case MarshalGoal.Ancestral:
                    candidates = pool.Where(s => !string.IsNullOrEmpty(subject) && s.Culture?.StringId == subject);
                    break;
                case MarshalGoal.Raid:
                    var prize = pool.FirstOrDefault(s => s.StringId == subject && s.MapFaction == enemy);
                    if (prize == null || !Hero.MainHero.CanRaid) return battle;
                    candidates = prize.BoundVillages.Where(v => RoyalArmyOrdersBehavior.RaidAvailable(v, enemy))
                        .Select(v => v.Settlement);
                    break;
                case MarshalGoal.Take:
                    if (motive == WarTargetMotiveType.RichFrontierPrize)
                        candidates = pool.Where(s => s.StringId == subject);
                    else
                    {
                        bool sea = motive == WarTargetMotiveType.LocalMaritimeFrontier || motive == WarTargetMotiveType.RealmMaritimeReach;
                        var bases = realm.Settlements.Where(s => s.IsFortification && (!sea || s.HasPort)).ToList();
                        if (bases.Count == 0) return battle;
                        candidates = pool.Where(s => s.MapFaction == enemy && (!sea || s.HasPort))
                            .Select(s => new { Fief = s, Distance = bases.Min(b =>
                                Campaign.Current.Models.MapDistanceModel.GetDistance(b, s, sea, sea, MobileParty.NavigationType.All)) })
                            .Where(x => x.Distance >= 0 && x.Distance < float.MaxValue)
                            .OrderBy(x => x.Distance).ThenBy(x => x.Fief.StringId, StringComparer.Ordinal)
                            .Take(1).Select(x => x.Fief);
                    }
                    break;
            }
            plan.Targets = candidates.Select(s => s.StringId).Distinct().ToList();
            if (plan.Targets.Count == 0) return battle;
            plan.Required = RequiredCount(plan.Goal, plan.Targets.Count);
            return plan;
        }
    }
}
