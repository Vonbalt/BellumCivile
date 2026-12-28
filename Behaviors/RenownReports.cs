using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    internal enum RenownLoss
    {
        Silent, Other, Battle, Town, Castle, Marriage, Succession, Quest, Dissolution, Treaty,
        Rebellion, Feud, Campaign, Disgrace
    }

    public sealed partial class DynamicRenownBehavior
    {
        // Native results precede MapEventEnded and, for a successful assault, the ownership event.
        // These receipts suppress duplicate notices only. They never authorize a debit.
        private MapEvent _reportedBattle;
        private Settlement _reportedFief;
        private float _reportedAmount;

        private bool MatchesReport(Clan clan, float loss) => Math.Min(clan.Renown, loss) == _reportedAmount;

        internal void AddDefeatReport(MapEvent battle, MBBindingList<BattleResultVM> results)
        {
            if (results == null || !BellumCivileOptions.DynamicRenown || battle?.Winner == null
                || battle.DefeatedSide != battle.PlayerSide) return;
            Clan house = Clan.PlayerClan;
            if (!Eligible(house)) return;
            Settlement fief = null;
            float loss;
            TextObject reason;
            if (battle.IsSiegeAssault && battle.Winner == battle.AttackerSide)
            {
                fief = battle.MapEventSettlement;
                if (fief == null || !(fief.IsTown || fief.IsCastle) || fief.OwnerClan != house) return;
                loss = FiefLoss(fief);
                reason = new TextObject("{=BC_Renown_FiefResult}Loss of {FIEF}").SetTextVariable("FIEF", fief.Name);
            }
            else
            {
                var defeated = DefeatedHouses(battle, out var commander, out int cost);
                if (defeated == null || !defeated.Contains(house)) return;
                loss = BattleLoss(house, commander, cost);
                reason = new TextObject(battle.IsSiegeAssault ? "{=BC_Renown_AssaultResult}Failed assault"
                    : "{=BC_Renown_BattleResult}Defeat in battle");
            }

            loss = Math.Min(loss, house.Renown);
            if (!(loss > 0f)) return;
            string amount = loss.ToString("0.0##");
            var message = new TextObject("{=BC_Renown_DefeatResult}You lost {AMOUNT} renown.").SetTextVariable("AMOUNT", amount);
            results.Insert(0, new BattleResultVM(message.ToString(), () => new List<TooltipProperty>
            {
                new TooltipProperty(reason.ToString(), "-" + amount, -1)
            }));
            _reportedBattle = fief == null ? battle : null;
            _reportedFief = fief;
            _reportedAmount = loss;
        }

        private static void ReportLoss(RenownLoss reason, float lost, float remaining)
        {
            string line;
            switch (reason)
            {
                case RenownLoss.Battle: line = "{=BC_Renown_LostBattle}Defeat in battle cost your house {AMOUNT} renown."; break;
                case RenownLoss.Town: line = "{=BC_Renown_LostTown}Your house lost {AMOUNT} renown with the fall of a town."; break;
                case RenownLoss.Castle: line = "{=BC_Renown_LostCastle}Your house lost {AMOUNT} renown with the fall of a castle."; break;
                case RenownLoss.Marriage: line = "{=BC_Renown_LostMarriage}Marrying beneath your station cost your house {AMOUNT} renown."; break;
                case RenownLoss.Succession: line = "{=BC_Renown_LostHead}Your house lost {AMOUNT} renown with the death of its head."; break;
                case RenownLoss.Quest: line = "{=BC_Renown_LostQuest}Failing in your undertaking cost your house {AMOUNT} renown."; break;
                case RenownLoss.Dissolution: line = "{=BC_Renown_LostTitle}Dissolving the title cost your house {AMOUNT} renown."; break;
                case RenownLoss.Treaty: line = "{=BC_Renown_LostTreaty}The terms of peace cost your house {AMOUNT} renown."; break;
                case RenownLoss.Rebellion: line = "{=BC_Renown_LostRebellion}The defeat of your rebellion cost your house {AMOUNT} renown."; break;
                case RenownLoss.Feud: line = "{=BC_Renown_LostFeud}Defeat in a private war cost your house {AMOUNT} renown."; break;
                case RenownLoss.Campaign: line = "{=BC_Renown_LostCampaign}The failed campaign cost your house {AMOUNT} renown."; break;
                case RenownLoss.Disgrace: line = "{=BC_Renown_LostOffice}Dismissal in disgrace cost your house {AMOUNT} renown."; break;
                default: line = "{=BC_Renown_Lost}Your house lost {AMOUNT} renown."; break;
            }
            var report = new TextObject(line).SetTextVariable("AMOUNT", lost.ToString("0.###"));
            MBInformationManager.AddQuickInformation(new TextObject("{=BC_Renown_Standing}{REPORT} Renown: {TOTAL}.")
                .SetTextVariable("REPORT", report).SetTextVariable("TOTAL", remaining.ToString("0.##")));
        }
    }
}
