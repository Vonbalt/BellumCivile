using System;
using System.Collections.Generic;
using System.Linq;
using BellumCivile.WarPeace;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.Core;
using TaleWorlds.CampaignSystem.Settlements;

namespace BellumCivile.Behaviors
{
    internal enum MarshalGoal { Battle = 0, Defend = 1, Liberation = 2, Take = 3, Reclaim = 4, Raid = 5, Ancestral = 6, Punish = 7, Restore = 8, Capture = 9, Occupy = 10, Guard = 11, Sanctuary = 12 }

    internal sealed class MarshalCampaignPlan
    {
        internal MarshalGoal Goal;
        internal SanctuaryOrder Order;
        internal string SiteFaithId;
        internal Settlement PlunderSite;
        internal int Required;
        internal List<string> Targets = new List<string>();

        internal Hero Wanted;
        internal string Disputed;
        internal bool CivilWar;

        internal static int Occupations(int count) => Math.Min(3, (count + 1) / 2);

        internal static MarshalCampaignPlan Delegable(Kingdom enemy, WarScoreRecord war)
        {
            var holdings = war.FiefSnapshots.Where(s => s.OriginalOwnerKingdomId == enemy.StringId)
                .Select(s => Settlement.Find(s.SettlementId)).Where(s => s?.IsFortification == true && s.MapFaction == enemy)
                .Select(s => s.StringId).Distinct().ToList();
            return holdings.Count == 0 ? null : new MarshalCampaignPlan { Goal = MarshalGoal.Occupy, Required = 1,
                Targets = holdings };
        }

        internal static int[] Weights(FactionType type, int mercy, int calculation, int valor, int honor, bool busy)
        {
            // Capture, occupation, plunder, battle, defence.
            int[] w = type == FactionType.InstallRuler ? new[] { 70, 15, 5, 10, 0 } :
                type == FactionType.Independence ? new[] { 10, 65, 10, 15, 0 } :
                type == FactionType.Abdication ? new[] { 20, 10, 45, 25, 0 } : new[] { 25, 0, 0, 10, 65 };
            if (calculation < 0 || honor > 0) w[0] *= 2;
            if (calculation > 0) w[1] *= 2;
            if (mercy != 0) w[2] *= mercy > 0 ? 0 : 2;
            if (valor > 0 || mercy > 0) w[3] *= 2;
            if (busy) w[3] /= 4;
            if (honor > 0) w[4] *= 2;
            return w;
        }

        internal static MarshalCampaignPlan Civil(Kingdom realm, Kingdom enemy, WarScoreRecord war, FactionObject faction, bool busy)
        {
            var ruler = realm.Leader;
            var w = Weights(faction.Type, ruler.GetTraitLevel(DefaultTraits.Mercy), ruler.GetTraitLevel(DefaultTraits.Calculating),
                ruler.GetTraitLevel(DefaultTraits.Valor), ruler.GetTraitLevel(DefaultTraits.Honor), busy);
            var leader = faction.Leader;
            var wanted = SuccessionChallengeBehavior.Instance?.GetWarRecord(faction)?.Challenger ?? leader?.Leader;
            if (wanted?.IsAlive != true || wanted.IsPrisoner || wanted.Clan?.Kingdom != enemy || wanted.IsChild) w[0] = 0;

            var holdings = war.FiefSnapshots.Where(s => s.OriginalOwnerKingdomId == enemy.StringId)
                .Select(s => Settlement.Find(s.SettlementId)).Where(s => s?.IsFortification == true &&
                    (s.MapFaction == realm || s.MapFaction == enemy)).Distinct().ToList();
            var seat = holdings.Where(s => s.MapFaction == enemy && s.OwnerClan == leader)
                .OrderByDescending(s => s.IsTown).ThenByDescending(s => s.Town.Prosperity).FirstOrDefault();
            if (holdings.Count == 0 || (faction.Type == FactionType.InstallRuler && seat == null)) w[1] = 0;
            if (seat == null || !seat.BoundVillages.Any()) w[2] = 0;
            else w[2] = PoliticalContextBehavior.For(ruler).PlunderWeight(w[2]);
            var guard = new List<string>();
            if (w[4] > 0 && faction.CrownClaimTitle is FeudalTitleRecord title)
            {
                var ids = new HashSet<string>(FeudalTitleBehavior.Instance.GetDescendantBaronyTitles(title).Select(t => t.CapitalSettlementId));
                if (title.TitleType == FeudalTitleType.Barony) ids.Add(title.CapitalSettlementId);
                guard = war.FiefSnapshots.Where(s => s.OriginalOwnerKingdomId == realm.StringId && ids.Contains(s.SettlementId))
                    .Select(s => Settlement.Find(s.SettlementId)).Where(s => s?.IsFortification == true &&
                        (s.MapFaction == realm || s.MapFaction == enemy)).Select(s => s.StringId).Distinct().ToList();
            }
            if (guard.Count == 0) w[4] = 0;
            var plan = new MarshalCampaignPlan { CivilWar = true, Required = 1 };
            int roll = MBRandom.RandomInt(w.Sum());
            if ((roll -= w[0]) < 0) { plan.Goal = MarshalGoal.Capture; plan.Wanted = wanted; }
            else if ((roll -= w[1]) < 0)
            {
                if (faction.Type == FactionType.InstallRuler)
                {
                    plan.Goal = MarshalGoal.Take;
                    plan.Targets.Add(seat.StringId);
                }
                else
                {
                    plan.Goal = MarshalGoal.Occupy;
                    plan.Targets = holdings.Select(s => s.StringId).ToList();
                    plan.Required = Occupations(holdings.Count);
                }
            }
            else if ((roll -= w[2]) < 0)
            {
                plan.Goal = MarshalGoal.Raid;
                plan.PlunderSite = seat;
                plan.Targets = seat.BoundVillages.Select(v => v.Settlement.StringId).ToList();
                plan.Required = plan.Targets.Count;
            }
            else if (roll < w[3]) { plan.Goal = MarshalGoal.Battle; plan.Required = 2; }
            else
            {
                plan.Goal = MarshalGoal.Guard;
                plan.Disputed = faction.CrownClaimTitleId;
                plan.Targets = guard;
                plan.Required = guard.Count;
            }
            return plan;
        }

        internal static int RequiredCount(MarshalGoal goal, int count)
        {
            if (goal == MarshalGoal.Battle) return 3;
            if (goal == MarshalGoal.Punish) return 2;
            if (goal == MarshalGoal.Reclaim) return Math.Min(3, count / 2 + 1);
            if (goal == MarshalGoal.Ancestral) return Math.Min(3, count);
            if (goal == MarshalGoal.Raid) return count;
            return goal == MarshalGoal.Defend ? count : 1;
        }

        internal static MarshalGoal GoalFor(bool defending, WarTargetMotiveType? motive)
        {
            if (defending) return MarshalGoal.Defend;
            switch (motive)
            {
                case WarTargetMotiveType.Liberation: return MarshalGoal.Liberation;
                case WarTargetMotiveType.PunitiveExpedition: return MarshalGoal.Punish;
                case WarTargetMotiveType.HolySiteRecovery:
                case WarTargetMotiveType.WarAgainstHeresy:
                case WarTargetMotiveType.ReligiousEnmity: return MarshalGoal.Sanctuary;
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

        internal static MarshalGoal CampaignGoal(WarScoreRecord war, string realm, WarTargetMotiveType? motive)
        {
            bool defending = war.DefenderKingdomId == realm;
            string enemy = defending ? war.AttackerKingdomId : war.DefenderKingdomId;
            if (war.RestoresClientage(realm, enemy))
                return war.PunitiveExpedition ? MarshalGoal.Punish : MarshalGoal.Restore;
            if (war.RestoresClientage(enemy, realm))
                return war.PunitiveExpedition ? MarshalGoal.Defend : MarshalGoal.Liberation;
            return GoalFor(defending, motive);
        }

        internal static MarshalCampaignPlan Choose(Kingdom realm, Kingdom enemy, WarScoreRecord war,
            WarTargetMotiveType? motive, string subject, string siteFaithId = null)
        {
            var plan = new MarshalCampaignPlan { Goal = CampaignGoal(war, realm.StringId, motive) };
            var battle = new MarshalCampaignPlan { Goal = MarshalGoal.Battle, Required = RequiredCount(MarshalGoal.Battle, 0) };
            if (plan.Goal == MarshalGoal.Battle) return battle;
            if (plan.Goal == MarshalGoal.Sanctuary)
            {
                var site = PoliticalContextBehavior.CampaignSite(subject, siteFaithId, realm, enemy);
                if (site == null) return battle;
                plan.Targets.Add(site.StringId);
                plan.SiteFaithId = siteFaithId;
                plan.Required = 1;
                plan.Order = PoliticalContextBehavior.OrdersFor(site, realm, motive);
                return plan;
            }
            if (plan.Goal == MarshalGoal.Liberation || plan.Goal == MarshalGoal.Restore)
            {
                string client = plan.Goal == MarshalGoal.Liberation ? realm.StringId : enemy.StringId;
                plan.Targets = war.FiefSnapshots.Where(s => s?.OriginalOwnerKingdomId == client)
                    .Select(s => s.SettlementId).Distinct().ToList();
                plan.Required = 1;
                return plan;
            }

            plan.Targets = TerritorialTargets(realm, enemy, war, plan.Goal, motive, subject, out plan.PlunderSite)
                .Select(s => s.StringId).Distinct().ToList();
            if (plan.Targets.Count == 0) return battle;
            plan.Required = RequiredCount(plan.Goal, plan.Targets.Count);
            return plan;
        }

        // Shared with campaign AI integrations. No quest creation, random rolls or fallback objectives.
        internal static IEnumerable<Settlement> TerritorialTargets(Kingdom realm, Kingdom enemy, WarScoreRecord war,
            MarshalGoal goal, WarTargetMotiveType? motive, string subject, out Settlement plunderSite)
        {
            plunderSite = null;
            // Include occupied objectives when the player takes office partway through the war.
            var original = goal == MarshalGoal.Defend ? realm : enemy;
            var pool = war.FiefSnapshots.Where(s => s != null && s.OriginalOwnerKingdomId == original.StringId)
                .Select(s => Settlement.Find(s.SettlementId)).Where(s => s?.IsFortification == true &&
                    (s.MapFaction == realm || s.MapFaction == enemy)).Distinct().ToList();
            IEnumerable<Settlement> candidates = pool;
            switch (goal)
            {
                case MarshalGoal.Reclaim:
                    var titles = Campaign.Current.GetCampaignBehavior<FeudalTitleBehavior>();
                    var title = string.IsNullOrEmpty(subject) ? null : titles?.GetTitle(subject);
                    if (title?.IsActive != true) return Array.Empty<Settlement>();
                    var ids = new HashSet<string>(titles.GetDescendantBaronyTitles(title).Select(t => t.CapitalSettlementId));
                    if (title.TitleType == FeudalTitleType.Barony) ids.Add(title.CapitalSettlementId);
                    candidates = pool.Where(s => ids.Contains(s.StringId));
                    break;
                case MarshalGoal.Ancestral:
                    candidates = pool.Where(s => !string.IsNullOrEmpty(subject) && s.Culture?.StringId == subject);
                    break;
                case MarshalGoal.Raid:
                    var prize = pool.FirstOrDefault(s => s.StringId == subject && s.MapFaction == enemy);
                    if (prize == null) return Array.Empty<Settlement>();
                    plunderSite = prize;
                    candidates = prize.BoundVillages.Select(v => v.Settlement);
                    break;
                case MarshalGoal.Take:
                    if (motive == WarTargetMotiveType.RichFrontierPrize)
                        candidates = pool.Where(s => s.StringId == subject);
                    else
                    {
                        bool sea = motive == WarTargetMotiveType.LocalMaritimeFrontier || motive == WarTargetMotiveType.RealmMaritimeReach;
                        var bases = realm.Settlements.Where(s => s.IsFortification && (!sea || s.HasPort)).ToList();
                        if (bases.Count == 0) return Array.Empty<Settlement>();
                        candidates = pool.Where(s => s.MapFaction == enemy && (!sea || s.HasPort))
                            .Select(s => new { Fief = s, Distance = bases.Min(b =>
                                Campaign.Current.Models.MapDistanceModel.GetDistance(b, s, sea, sea, MobileParty.NavigationType.All)) })
                            .Where(x => x.Distance >= 0 && x.Distance < float.MaxValue)
                            .OrderBy(x => x.Distance).ThenBy(x => x.Fief.StringId, StringComparer.Ordinal)
                            .Take(1).Select(x => x.Fief);
                    }
                    break;
            }
            return candidates;
        }
    }
}
