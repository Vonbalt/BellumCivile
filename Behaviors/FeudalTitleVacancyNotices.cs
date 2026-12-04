using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    public partial class FeudalTitleBehavior
    {
        private const string VacancyWithClaim = "claim";
        private const string VacancyLegal = "legal";
        private const string VacancyActual = "actual";
        private Dictionary<string, string> _playerTitleVacancies = new Dictionary<string, string>();
        private bool _playerTitleVacanciesReady;
        private bool _titleVacancyNoticeOpen;

        private void SyncTitleVacancyNotices(IDataStore store)
        {
            store.SyncData("BellumCivile_PlayerTitleVacancies", ref _playerTitleVacancies);
            _playerTitleVacancies = _playerTitleVacancies ?? new Dictionary<string, string>();
            if (!store.IsLoading) return;
            _playerTitleVacanciesReady = false;
            _titleVacancyNoticeOpen = false;
        }

        private void QueueTitleVacancyNotice(Clan holder, FeudalTitleRecord title, bool wasLegalHolder)
        {
            if (holder != Clan.PlayerClan) return;
            _playerTitleVacancies[title.TitleId] = !wasLegalHolder ? VacancyActual
                : GetStrongestActiveClaim(holder, title)?.Strength == FeudalClaimStrength.Strong
                    ? VacancyWithClaim : VacancyLegal;
            _playerTitleVacanciesReady = false;
        }

        private bool HasQueuedPlayerTitleVacancyCascade()
        {
            Clan player = Clan.PlayerClan;
            if (player == null || Campaign.Current?.GetCampaignBehavior<PartitionSuccessionBehavior>()
                    ?.HasPendingUpperTitleSettlement(player) == true) return false;

            foreach (var entry in _upperTitleFootingLosses)
            {
                if (entry.Value != player.StringId) continue;
                string[] receipt = entry.Key.Split('|');
                if (receipt.Length != 4 || !_playerTitleVacancies.ContainsKey(receipt[1])) continue;
                FeudalTitleRecord parent = GetTitle(receipt[0]);
                // Wait for a cascade queued behind other work, but not for another unsettled transfer.
                if (IsOrdinaryUpperRank(parent) && GetUndisputedUpperHolder(parent) == player.StringId
                    && !parent.IsInTribunalCustody(player.StringId) && !IsUpperTitleSuccessionProtected(parent)
                    && !IsUpperTitleFootingTransferPending(receipt)
                    && !HasOtherPendingUpperTitleTransfer(parent.TitleId, player.StringId, entry.Key))
                    return true;
            }
            return false;
        }

        private bool CanShowTitleVacancyNotice()
        {
            var map = Game.Current?.GameStateManager?.ActiveState as MapState;
            return _sessionLaunched && map != null && !map.AtMenu && !map.MapConversationActive
                && map.NextIncident == null && !map.IsSimulationActive
                && Campaign.Current?.CurrentMenuContext == null && Hero.OneToOneConversationHero == null
                && Campaign.Current?.ConversationManager?.IsConversationInProgress != true
                && !InformationManager.IsAnyInquiryActive() && ConflictOutcomeBehavior.Current?.HasPending != true;
        }

        private void TryShowTitleVacancyNotice()
        {
            if (!_playerTitleVacanciesReady || _titleVacancyNoticeOpen || _playerTitleVacancies.Count == 0
                || !CanShowTitleVacancyNotice()) return;

            try
            {
                var batch = _playerTitleVacancies.ToList();
                string heading = batch.Count == 1
                    ? new TextObject("{=BC_TitleVacancy_Heading}A Title Falls Vacant").ToString()
                    : new TextObject("{=BC_TitleVacancy_HeadingPlural}Titles Fall Vacant").ToString();
                string body = string.Join("\n\n", batch.Select(entry =>
                    (Id: entry.Key, Status: entry.Value, Title: GetTitle(entry.Key)))
                    .OrderByDescending(entry => entry.Title?.TitleType ?? FeudalTitleType.Barony)
                    .ThenBy(entry => entry.Id, StringComparer.Ordinal)
                    .Select(entry => BuildTitleVacancyParagraph(entry.Title, entry.Id, entry.Status)));
                _titleVacancyNoticeOpen = true;
                InformationManager.ShowInquiry(new InquiryData(heading, body, true, false,
                    new TextObject("{=BC_Result_Continue}Continue").ToString(), "", () =>
                    {
                        foreach (var entry in batch)
                            _playerTitleVacancies.Remove(entry.Key);
                        _titleVacancyNoticeOpen = false;
                    }, null), true);
            }
            catch (Exception ex)
            {
                _titleVacancyNoticeOpen = false;
                _playerTitleVacanciesReady = false;
                BellumCivileLogger.Log("Could not show the title vacancy notice: " + ex);
            }
        }

        private static string BuildTitleVacancyParagraph(FeudalTitleRecord title, string titleId, string status)
        {
            var text = status == VacancyActual
                ? new TextObject("{=BC_TitleVacancy_Actual}The last lands that upheld your hold on the {TITLE} have passed out of your hands. The title now stands vacant.")
                : new TextObject("{=BC_TitleVacancy_Legal}The last lands that upheld your house's right to the {TITLE} have passed out of your hands. The title now stands vacant.");
            text.SetTextVariable("TITLE", title == null ? titleId : FeudalTitleDisplayHelper.FormatTitleName(title, Clan.PlayerClan));
            return status == VacancyWithClaim
                ? text + " " + new TextObject("{=BC_TitleVacancy_Claim}Your house retains a strong claim to it.")
                : text.ToString();
        }
    }
}
