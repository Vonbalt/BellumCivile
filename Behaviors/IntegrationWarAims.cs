using System;
using System.Collections.Generic;
using System.Linq;
using BellumCivile.WarPeace;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;

namespace BellumCivile.Behaviors
{
    public sealed partial class BellumIntegrationBehavior
    {
        // The score ledger includes past wars. Share a live record across the planner's hourly
        // reads, but never cache misses or reuse an ended or retargeted war.
        private readonly Dictionary<string, WarScoreRecord> _plannerWars = new Dictionary<string, WarScoreRecord>();

        internal WarScoreRecord PlannerWar(Kingdom realm, Kingdom enemy)
        {
            string key = WarScoreRecord.PairKey(realm.StringId, enemy.StringId);
            if (_plannerWars.TryGetValue(key, out var war) && war.IsActive && war.WarKey == key)
                return war;
            war = Campaign.Current.GetCampaignBehavior<WarScoreBehavior>()?.GetActiveWar(key);
            if (war != null) _plannerWars[key] = war;
            else _plannerWars.Remove(key);
            return war;
        }

        // Session-local, lazy and directional. Never cache a quest, an AI choice or a live collection.
        private readonly Dictionary<(WarScoreRecord, Kingdom), AimSnapshot> _aimTargets =
            new Dictionary<(WarScoreRecord, Kingdom), AimSnapshot>();

        private sealed class AimSnapshot
        {
            internal string Type, Subject;
            internal WarTargetMotiveType? Motive;
            internal int TitleRevision, FiefCount;
            internal IReadOnlyList<Settlement> Targets;
        }

        internal static string DescribeAim(Kingdom realm, Kingdom enemy, WarScoreRecord war,
            out MarshalGoal goal, out WarTargetMotiveType? motive, out string subject)
        {
            goal = MarshalGoal.Battle;
            motive = null;
            subject = null;
            if (war.ConflictType == WarScoreConflictType.ClaimFeud) return "ClaimFeud";
            if (war.ConflictType == WarScoreConflictType.CivilWar)
            {
                var manager = Campaign.Current.GetCampaignBehavior<FactionManagerBehavior>();
                var revolt = manager?.GetFactionByRebelKingdom(realm);
                if (revolt?.ParentKingdom != enemy)
                {
                    revolt = manager?.GetFactionByRebelKingdom(enemy);
                    if (revolt?.ParentKingdom != realm) return "CivilWar";
                }
                switch (revolt.Type)
                {
                    case FactionType.InstallRuler: return "InstallRuler";
                    case FactionType.Abdication: return "Abdication";
                    case FactionType.Independence:
                        subject = revolt.ParentKingdom == realm ? enemy.StringId : realm.StringId;
                        return "Independence";
                    case FactionType.CrownTitleClaim:
                        subject = revolt.CrownClaimTitleId;
                        return "CrownTitleClaim";
                    default: return "CivilWar";
                }
            }

            var declaration = Campaign.Current.GetCampaignBehavior<ForeignPolicyBehavior>()?.GetActiveWar(realm, enemy);
            if (declaration?.HasPublicDeclarationMotive == true && declaration.AttackerKingdomId == realm.StringId)
            {
                motive = declaration.PublicDeclarationMotiveType;
                subject = declaration.PublicDeclarationSubjectId;
            }
            goal = MarshalCampaignPlan.CampaignGoal(war, realm.StringId, motive);
            switch (goal)
            {
                case MarshalGoal.Sanctuary:
                    if (PoliticalContextBehavior.CampaignSite(subject, declaration?.SiteFaithId, realm, enemy) == null)
                        subject = null;
                    return motive.Value.ToString();
                case MarshalGoal.Defend: return "Defend";
                case MarshalGoal.Reclaim: return "Reclaim";
                case MarshalGoal.Ancestral: return "CulturalUnification";
                case MarshalGoal.Raid: return "Plunder";
                case MarshalGoal.Take: return motive == WarTargetMotiveType.RichFrontierPrize ? "Conquest" : "Frontier";
                case MarshalGoal.Punish: return "PunitiveExpedition";
                case MarshalGoal.Liberation: subject = realm.StringId; return "Liberation";
                case MarshalGoal.Restore: subject = enemy.StringId; return "RestoreClientage";
                default: return "Battle";
            }
        }

        internal IReadOnlyList<Settlement> AimTargets(Kingdom realm, Kingdom enemy, WarScoreRecord war)
        {
            string type = DescribeAim(realm, enemy, war, out var goal, out var motive, out var subject);
            if (goal == MarshalGoal.Sanctuary && subject == null) return Array.Empty<Settlement>();
            if (goal == MarshalGoal.Punish || (goal == MarshalGoal.Battle && type != "CrownTitleClaim" && type != "Independence"))
                return Array.Empty<Settlement>();

            int revision = goal == MarshalGoal.Reclaim || type == "CrownTitleClaim"
                ? Campaign.Current.GetCampaignBehavior<FeudalTitleBehavior>()?.RuntimeRevision ?? 0 : 0;
            var key = (war, realm);
            if (!_aimTargets.TryGetValue(key, out var cached) || cached.Type != type || cached.Subject != subject
                || cached.Motive != motive || cached.TitleRevision != revision || cached.FiefCount != war.FiefSnapshots.Count)
            {
                IEnumerable<Settlement> candidates;
                if (goal == MarshalGoal.Sanctuary)
                {
                    candidates = new[] { Settlement.Find(subject) };
                }
                else if (type == "CrownTitleClaim")
                {
                    candidates = BellumIntegration.TitleSettlements(new[] { subject }, FeudalHierarchyMode.DeJure)
                        .Where(s => s.MapFaction == realm || s.MapFaction == enemy);
                }
                else if (type == "Independence" || goal == MarshalGoal.Liberation || goal == MarshalGoal.Restore)
                {
                    candidates = war.FiefSnapshots.Where(s => s?.OriginalOwnerKingdomId == subject)
                        .Select(s => Settlement.Find(s.SettlementId)).Where(s => s?.IsFortification == true
                            && (s.MapFaction == realm || s.MapFaction == enemy));
                }
                else
                {
                    candidates = MarshalCampaignPlan.TerritorialTargets(realm, enemy, war, goal, motive, subject, out var site);
                    if (site != null) candidates = new[] { site }.Concat(candidates);
                }
                cached = new AimSnapshot
                {
                    Type = type, Subject = subject, Motive = motive, TitleRevision = revision,
                    FiefCount = war.FiefSnapshots.Count, Targets = candidates.Distinct().ToList().AsReadOnly()
                };
                _aimTargets[key] = cached;
            }
            // Siege starts and relief do not require an ownership change.
            if (goal == MarshalGoal.Defend)
                return cached.Targets.Where(s => s.MapFaction == enemy || s.SiegeEvent?.BesiegerCamp?.MapFaction == enemy)
                    .ToList().AsReadOnly();
            return cached.Targets;
        }
    }
}
