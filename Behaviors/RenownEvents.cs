using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using SandBox.Issues;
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
            if (!Eligible(first) || !Eligible(second) || (!AppliesTo(first) && !AppliesTo(second)) || Current == null) return;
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
                if (party == null || !(party.IsLordParty || party.IsMainParty) || !AppliesTo(party.ActualClan)) continue;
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
            if (AppliesTo(before) && after != null && before.MapFaction != after.MapFaction)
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
            if (AppliesTo(clan)
                && (RegencyBehavior.Instance?.GetLegalClanHead(clan) ?? clan.Leader) == victim)
                _dyingHeads[victim] = clan;
        }

        private void OnDeath(Hero victim, Hero killer, KillCharacterAction.KillCharacterActionDetail cause, bool notify)
        {
            if (victim == null || !_dyingHeads.TryGetValue(victim, out Clan house)) return;
            _dyingHeads.Remove(victim);
            if (!Eligible(house) || cause == KillCharacterAction.KillCharacterActionDetail.Lost
                || cause == KillCharacterAction.KillCharacterActionDetail.None) return;
            Lose(house, house.Renown * 0.1f, RenownLoss.Succession);
        }

        // Personal contracts only. Match the ordinary reward, not perks, delegated rewards
        // or bonuses for a particular solution (e.g. killing a rival instead of capturing him).
        private static readonly Dictionary<Type, int> ContractLosses = new Dictionary<Type, int>
        {
            [typeof(ExtortionByDesertersIssueBehavior.ExtortionByDesertersIssueQuest)] = 1,
            [typeof(FamilyFeudIssueBehavior.FamilyFeudIssueQuest)] = 1,
            [typeof(HeadmanNeedsGrainIssueBehavior.HeadmanNeedsGrainIssueQuest)] = 1,
            [typeof(LadysKnightOutIssueBehavior.LadysKnightOutIssueQuest)] = 1,
            [typeof(LandLordTheArtOfTheTradeIssueBehavior.LandLordTheArtOfTheTradeIssueQuest)] = 1,
            [typeof(LesserNobleRevoltIssueBehavior.LesserNobleRevoltIssueQuest)] = 1,
            [typeof(LordNeedsGarrisonTroopsIssueQuestBehavior.LordNeedsGarrisonTroopsIssueQuest)] = 1,
            [typeof(LordNeedsHorsesIssueBehavior.LordNeedsHorsesIssueQuest)] = 1,
            [typeof(MerchantArmyOfPoachersIssueBehavior.MerchantArmyOfPoachersIssueQuest)] = 1,
            [typeof(MerchantNeedsHelpWithOutlawsIssueQuestBehavior.MerchantNeedsHelpWithOutlawsIssueQuest)] = 1,
            [typeof(NearbyBanditBaseIssueBehavior.NearbyBanditBaseIssueQuest)] = 1,
            [typeof(ProdigalSonIssueBehavior.ProdigalSonIssueQuest)] = 1,
            [typeof(RivalGangMovingInIssueBehavior.RivalGangMovingInIssueQuest)] = 1,
            [typeof(RuralNotableInnAndOutIssueBehavior.RuralNotableInnAndOutIssueQuest)] = 1,
            [typeof(TheSpyPartyIssueQuestBehavior.TheSpyPartyIssueQuest)] = 1,

            [typeof(ArmyNeedsSuppliesIssueBehavior.ArmyNeedsSuppliesIssueQuest)] = 2,
            [typeof(BettingFraudIssueBehavior.BettingFraudQuest)] = 2,
            [typeof(GangLeaderNeedsWeaponsIssueQuestBehavior.GangLeaderNeedsWeaponsIssueQuest)] = 2,
            [typeof(LandlordTrainingForRetainersIssueBehavior.LandlordTrainingForRetainersIssueQuest)] = 2,
            [typeof(NotableWantsDaughterFoundIssueBehavior.NotableWantsDaughterFoundIssueQuest)] = 2,

            [typeof(CaravanAmbushIssueBehavior.CaravanAmbushIssueQuest)] = 3,
            [typeof(ScoutEnemyGarrisonsIssueBehavior.ScoutEnemyGarrisonsQuest)] = 3,
            [typeof(LordsNeedsTutorIssueBehavior.LordsNeedsTutorIssueQuest)] = 5,
            [typeof(RaidAnEnemyTerritoryIssueBehavior.RaidAnEnemyTerritoryQuest)] = 5,
            [typeof(TheConquestOfSettlementIssueBehavior.TheConquestOfSettlementIssueQuest)] = 5,
            [typeof(LordWantsRivalCapturedIssueBehavior.LordWantsRivalCapturedIssueQuest)] = 6
        };

        private readonly ConditionalWeakTable<QuestBase, object> _resolvedContracts = new ConditionalWeakTable<QuestBase, object>();

        private void OnQuest(QuestBase quest, QuestBase.QuestCompleteDetails result)
        {
            if (quest == null || !BellumCivileOptions.DynamicRenown
                || !ContractLosses.TryGetValue(quest.GetType(), out int cost)) return;

            // Lesser Noble Revolt can emit Fail inside OnTimedOut, followed by Timeout.
            if (_resolvedContracts.TryGetValue(quest, out _)) return;
            _resolvedContracts.Add(quest, new object());
            if (result != QuestBase.QuestCompleteDetails.Fail && result != QuestBase.QuestCompleteDetails.Timeout
                && result != QuestBase.QuestCompleteDetails.FailWithBetrayal) return;

            // Vanilla reports these endings as ordinary failures. Use the final journal
            // entry's localization ID, never the displayed text or the current language.
            var entries = quest.JournalEntries;
            string ending = entries != null && entries.Count > 0 ? entries[entries.Count - 1]?.LogText?.GetID() : null;
            if (quest is NearbyBanditBaseIssueBehavior.NearbyBanditBaseIssueQuest && ending == "4Bub0GY6") return; // Another party cleared it.
            if (quest is LordsNeedsTutorIssueBehavior.LordsNeedsTutorIssueQuest && ending == "JiD05yDw") return; // The pupil inherited.

            bool betrayal = result == QuestBase.QuestCompleteDetails.FailWithBetrayal
                || (quest is BettingFraudIssueBehavior.BettingFraudQuest && ending == "nb0wqaGA");
            Lose(Clan.PlayerClan, betrayal ? cost * 1.5f : cost, RenownLoss.Quest);
        }
    }
}
