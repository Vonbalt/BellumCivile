using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Issues;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Settlements;

namespace BellumCivile.Behaviors
{
    public sealed partial class DynamicRenownBehavior
    {
        private readonly Dictionary<Hero, Clan> _dyingHeads = new Dictionary<Hero, Clan>();

        internal static float DissolutionLoss(Clan house, FeudalTitleType type)
        {
            float cost = type == FeudalTitleType.County ? 10 : type == FeudalTitleType.Duchy ? 25
                : type == FeudalTitleType.Kingdom ? 50 : type == FeudalTitleType.Empire ? 100 : 0;
            return Math.Min(house.Renown, Scaled(cost));
        }

        internal static int MarriageGap(int tierGap, int rankGap)
        {
            // Count the stronger distinction in full, the other at half weight, including opposing gaps.
            int gap = Math.Abs(tierGap) >= Math.Abs(rankGap) ? 2 * tierGap + rankGap : 2 * rankGap + tierGap;
            return Math.Max(-4, Math.Min(4, gap / 2));
        }

        internal static void Wedding(Clan first, Clan second)
        {
            if (!BellumCivileOptions.DynamicRenown || !Eligible(first) || !Eligible(second) || Current == null) return;
            int Rank(Clan clan) => (int?)FeudalPoliticalWeightHelper.GetHighestHeldTitleRank(clan) ?? -1;
            int gap = MarriageGap(first.Tier - second.Tier, Rank(first) - Rank(second));
            int steps = Math.Abs(gap);
            if (steps == 0) return;
            Reward(gap > 0 ? second : first, steps == 1 ? 5 : steps == 2 ? 10 : steps == 3 ? 20 : 30);
            Lose(gap > 0 ? first : second, steps == 1 ? 2 : steps == 2 ? 5 : steps == 3 ? 10 : 15, RenownLoss.Marriage);
        }

        private void RegisterReputationEvents()
        {
            CampaignEvents.MapEventEnded.AddNonSerializedListener(this, OnBattle);
            CampaignEvents.OnSettlementOwnerChangedEvent.AddNonSerializedListener(this, OnFiefChanged);
            CampaignEvents.BeforeHeroKilledEvent.AddNonSerializedListener(this, (victim, killer, cause, notify) => CaptureHead(victim));
            CampaignEvents.HeroKilledEvent.AddNonSerializedListener(this, OnDeath);
            CampaignEvents.OnQuestCompletedEvent.AddNonSerializedListener(this, OnQuest);
        }

        internal static int DefeatCost(float enemyToOwnStrength, int combatants, bool assault)
        {
            // Native StrengthRatio is enemy / own, adjusted for fortifications before combat.
            bool major = combatants >= BellumCivileConstants.WarScoreMajorBattleStrength;
            int minimum = assault || major ? 5 : 1;
            int maximum = assault ? 15 : major ? 25 : 10;
            float upset = Math.Max(0f, Math.Min(1f, (2f - enemyToOwnStrength) / 1.5f));
            return minimum + (int)Math.Round((maximum - minimum) * upset);
        }

        private static HashSet<Clan> DefeatedHouses(MapEvent battle, out Clan commander, out int cost)
        {
            commander = null;
            cost = 0;
            if (!BellumCivileOptions.DynamicRenown || battle?.Winner == null
                || !(battle.IsFieldBattle || battle.IsSiegeAssault || battle.IsSiegeOutside
                    || battle.IsSallyOut || battle.IsBlockade || battle.IsBlockadeSallyOut)) return null;
            var losers = battle.Winner == battle.AttackerSide ? battle.DefenderSide : battle.AttackerSide;
            if (losers == null || losers.TroopCasualties == 0) return null;
            // A successful assault costs the dispossessed house on the ownership event, not here.
            if (battle.IsSiegeAssault && losers == battle.DefenderSide) return null;
            commander = losers.LeaderParty?.MobileParty?.ActualClan;
            HashSet<Clan> defeated = null;
            int count = 0;
            foreach (var entry in losers.Parties)
            {
                count += entry.HealthyManCountAtStart;
                var party = entry.Party?.MobileParty;
                if (party == null || !(party.IsLordParty || party.IsMainParty) || !Eligible(party.ActualClan)) continue;
                if (defeated == null) defeated = new HashSet<Clan>();
                defeated.Add(party.ActualClan);
            }
            if (defeated == null) return null;
            foreach (var entry in battle.Winner.Parties) count += entry.HealthyManCountAtStart;
            cost = DefeatCost(losers.StrengthRatio, count, battle.IsSiegeAssault);
            return defeated;
        }

        private static float BattleLoss(Clan house, Clan commander, int cost) =>
            Scaled(house == commander ? cost : cost * 0.5f);

        private static float FiefLoss(Settlement fief) => Scaled(fief.IsTown ? 20 : 10);

        private void OnBattle(MapEvent battle)
        {
            var defeated = DefeatedHouses(battle, out Clan commander, out int cost);
            if (defeated != null)
            {
                foreach (Clan clan in defeated)
                {
                    float loss = BattleLoss(clan, commander, cost);
                    bool reported = battle == _reportedBattle && clan == Clan.PlayerClan && MatchesReport(clan, loss);
                    Debit(clan, loss, reported ? RenownLoss.Silent : RenownLoss.Battle);
                }
            }
            if (battle == _reportedBattle) _reportedBattle = null;
        }

        private void OnFiefChanged(Settlement fief, bool open, Hero newOwner, Hero oldOwner, Hero capturer,
            ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail detail)
        {
            if (detail != ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.BySiege
                || BellumTreatyTransferContext.IsTreatyTransfer || fief == null || !(fief.IsTown || fief.IsCastle)) return;
            Clan before = oldOwner?.Clan;
            Clan after = newOwner?.Clan ?? fief.OwnerClan;
            if (Eligible(before) && after != null && before.MapFaction != after.MapFaction)
            {
                float loss = FiefLoss(fief);
                bool reported = fief == _reportedFief && before == Clan.PlayerClan && MatchesReport(before, loss);
                Debit(before, loss, reported ? RenownLoss.Silent : fief.IsTown ? RenownLoss.Town : RenownLoss.Castle);
            }
            if (fief == _reportedFief) _reportedFief = null;
        }

        internal void CaptureHead(Hero victim)
        {
            Clan clan = victim?.Clan;
            if (Eligible(clan) && BellumCivileOptions.DynamicRenown
                && (RegencyBehavior.Instance?.GetLegalClanHead(clan) ?? clan.Leader) == victim)
                _dyingHeads[victim] = clan;
        }

        private void OnDeath(Hero victim, Hero killer, KillCharacterAction.KillCharacterActionDetail cause, bool notify)
        {
            if (victim == null || !_dyingHeads.TryGetValue(victim, out Clan house)) return;
            _dyingHeads.Remove(victim);
            if (!Eligible(house) || cause == KillCharacterAction.KillCharacterActionDetail.Lost
                || cause == KillCharacterAction.KillCharacterActionDetail.None) return;
            float surplus = Math.Max(0f, house.Renown - Threshold(house));
            Debit(house, Math.Min(surplus, Scaled(Math.Min(100f, surplus * 0.1f))), RenownLoss.Succession);
        }

        private static void OnQuest(QuestBase quest, QuestBase.QuestCompleteDetails result)
        {
            if (result != QuestBase.QuestCompleteDetails.Fail && result != QuestBase.QuestCompleteDetails.Timeout
                && result != QuestBase.QuestCompleteDetails.FailWithBetrayal) return;
            // These contracts distinguish cancellations (including peace) from an actual failure.
            if (quest is CaravanAmbushIssueBehavior.CaravanAmbushIssueQuest
                || quest is ScoutEnemyGarrisonsIssueBehavior.ScoutEnemyGarrisonsQuest)
                Lose(Clan.PlayerClan, 1.5f, RenownLoss.Quest);
            else if (quest is RaidAnEnemyTerritoryIssueBehavior.RaidAnEnemyTerritoryQuest)
                Lose(Clan.PlayerClan, 2.5f, RenownLoss.Quest);
        }
    }
}
