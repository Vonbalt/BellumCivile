using System;
using System.Collections.Generic;
using System.Linq;
using BellumCivile.WarPeace;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Map;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using Death = TaleWorlds.CampaignSystem.Actions.KillCharacterAction.KillCharacterActionDetail;

namespace BellumCivile.Behaviors
{
    public sealed partial class CrownAccessionBehavior
    {
        private List<SuccessionDispatch> _riders = new List<SuccessionDispatch>();
        private SuccessionDispatch _reading;
        private double _nextDelivery;

        private void SyncSuccessionNews(IDataStore store)
        {
            store.SyncData("BC_SuccessionNews", ref _riders);
            store.SyncData("BC_NextSuccessionNews", ref _nextDelivery);
            if (!store.IsLoading) return;
            _reading = null;
            _riders = _riders ?? new List<SuccessionDispatch>();
            _riders.RemoveAll(r => r?.Realm == null || r.Sovereign == null);
        }

        // The death hook has already identified the legal predecessor. Capture the scene
        // before native death processing detaches the party and changes the hero's titles.
        private void CaptureDeathNews(Hero victim, Hero killer, Death detail, bool notify)
        {
            var house = victim?.Clan;
            if (house == null || house.Kingdom?.RulingClan != house) return;
            try
            {
                var record = _accessions.LastOrDefault(r => !r.Completed && !r.RegentReplacement && r.Predecessor == victim);
                if (record == null || BellumCivileOptions.SuccessionNews == SuccessionNewsScope.Disabled) return;
                record.DeathReport = new SuccessionDispatch
                {
                    Previous = victim, FormerName = victim.Name?.ToString(), DeathDetail = (int)detail,
                    Illness = detail == Death.DiedOfOldAge && victim == Hero.MainHero && Campaign.Current.MainHeroIllDays > 0,
                    Killer = killer != victim ? killer : null,
                    Place = detail == Death.DiedInBattle ? BattleSite(victim.PartyBelongedTo) : null
                };
            }
            catch (Exception ex) { ReportNewsError(ex); }
        }

        private static string BattleSite(MobileParty party)
        {
            if (party == null) return null;
            Settlement closest = party.MapEvent?.MapEventSettlement;
            if (closest != null) return closest.Name?.ToString();
            var position = party.Position;
            if (position == CampaignVec2.Invalid) return null;
            float best = 25 * 25;
            foreach (var site in Settlement.All)
            {
                if (!site.IsTown && !site.IsCastle && !site.IsVillage) continue;
                float distance = position.DistanceSquared(site.Position);
                if (distance < best) { closest = site; best = distance; }
            }
            return closest?.Name?.ToString();
        }

        private void RecordBloodFeud(Clan clan, Hero executed, ChangeBloodFeudStateAction.ChangeBloodFeudActionDetail detail)
        {
            if (executed == null || clan?.HasBloodFeudWithPlayer != true) return;
            // An election can outlast the execution, or an immediate accession can already be in transit.
            var report = _riders.LastOrDefault(r => r.Previous == executed)
                ?? _accessions.LastOrDefault(r => r.Predecessor == executed && !r.Completed)?.DeathReport;
            if (report != null && (report.DeathDetail == (int)Death.Executed
                || report.DeathDetail == (int)Death.ExecutionAfterMapEvent)) report.Feud = clan;
        }

        private void RecordAccessionNews(CrownAccessionRecord record)
        {
            if (record.RegentReplacement || !record.Completed || !record.TitleTransferred) return;
            var report = record.DeathReport;
            record.DeathReport = null;
            // A deposition election can elect its own caretaker. The old ruler is the excluded candidate.
            var previous = record.DepositionElection ? record.ElectiveExcluded : record.Predecessor;
            if (previous == record.Heir) return;
            if (report == null || report.Previous != previous) report = new SuccessionDispatch { Previous = previous };
            report.Elected = record.ElectiveElection || record.Emergency;
            report.Change = SuccessionDispatch.Classify(record);
            SendNews(report, record.Realm, record.Heir);
        }

        internal void ReportSurrender(Kingdom realm, Hero displaced, Hero successor)
        {
            if (displaced != null)
                SendNews(new SuccessionDispatch { Previous = displaced, Change = CrownChange.Surrender }, realm, successor);
        }

        // Install-ruler victories do not pass through the ordinary accession journal.
        // An abdication may already have settled there or may still be awaiting an election.
        internal void ReportCivilVictory(ConflictOutcomeNotice notice, FactionObject faction, Kingdom realm)
        {
            if (notice == null || notice.Ready || realm == null || BellumCivileOptions.SuccessionNews == SuccessionNewsScope.Disabled)
                return;
            try
            {
                var ruler = ElectiveSuccessionBehavior.LegalHead(realm.RulingClan);
                if (ruler?.IsAlive != true || realm.IsEliminated || IsPending(realm)) return;
                SuccessionDispatch report;
                if (faction.Type == FactionType.InstallRuler && faction.Leader == realm.RulingClan)
                {
                    if (!IdeologyEventShockBehavior.IsCompletedLegalAccession(realm, ruler)) return;
                    notice.Names.TryGetValue("FORMER_SOVEREIGN", out string previous);
                    report = new SuccessionDispatch { FormerName = previous, Change = CrownChange.Conquest };
                    SendNews(report, realm, ruler);
                }
                else if (faction.Type == FactionType.Abdication)
                    report = _riders.FirstOrDefault(r => r.Realm == realm && r.Sovereign == ruler
                        && r.Change == CrownChange.Deposition && r.Previous == faction.AbdicationMonarch);
                else return;
                if (!notice.PlayerInvolved || report?.Sovereign == null) return;
                notice.Names["COURT_NEWS"] = SuccessionNewsWriter.Aftermath(report);
                _riders.Remove(report);
            }
            catch (Exception ex) { ReportNewsError(ex); }
        }

        private static SuccessionNewsScope Reach(Kingdom realm, SuccessionNewsScope scope)
        {
            var player = Clan.PlayerClan?.Kingdom;
            var home = SuccessionLawBehavior.Instance?.ResolvePermanentRealm(player) ?? player;
            if (realm == home) return SuccessionNewsScope.Home;
            if (scope != SuccessionNewsScope.Neighbors) return SuccessionNewsScope.All;
            if (home != null)
                return new WarTargetScoringService().ProtectionReach(home, realm) != CourtProtectionReach.None
                    ? SuccessionNewsScope.Neighbors : SuccessionNewsScope.All;

            var position = Hero.MainHero?.GetCampaignPosition() ?? CampaignVec2.Invalid;
            if (position == CampaignVec2.Invalid) return SuccessionNewsScope.All;
            float range = Campaign.Current.GetAverageDistanceBetweenClosestTwoTownsWithNavigationType(MobileParty.NavigationType.All);
            if (range <= 0) range = Campaign.MapDiagonal * 0.15f;
            return realm.Settlements.Any(s => (s.IsTown || s.IsCastle) && position.DistanceSquared(s.Position) <= range * range)
                ? SuccessionNewsScope.Neighbors : SuccessionNewsScope.All;
        }

        private void SendNews(SuccessionDispatch report, Kingdom realm, Hero successor)
        {
            try
            {
                if (realm == null || successor == null || successor == report.Previous) return;
                _riders.RemoveAll(n => n.Realm == realm);
                var scope = BellumCivileOptions.SuccessionNews;
                if (scope == SuccessionNewsScope.Disabled || realm.IsEliminated || !successor.IsAlive
                    || BellumKingdomVisibilityHelper.IsTemporaryBellumKingdom(realm)
                    || ElectiveSuccessionBehavior.LegalHead(realm.RulingClan) != successor) return;
                report.Reach = (int)Reach(realm, scope);
                if (report.Reach > (int)scope) return;
                report.Realm = realm;
                report.Sovereign = successor;
                report.Due = CampaignTime.Now.ToDays + RoyalMessenger.TravelDays(successor);
                _riders.Insert(0, report);
            }
            catch (Exception ex) { ReportNewsError(ex); }
        }

        private static void ReportNewsError(Exception ex) =>
            BellumCivileLogger.Log($"Succession news unavailable; succession is unaffected. {ex}");

        private static bool CanReadNews() => Game.Current?.GameStateManager?.ActiveState is MapState
            && Hero.OneToOneConversationHero == null && !InformationManager.IsAnyInquiryActive()
            && ConflictOutcomeBehavior.Current?.HasPending != true;

        private void DeliverSuccessionNews(float dt)
        {
            if (_riders.Count == 0 || _reading != null) return;
            double now = CampaignTime.Now.ToDays;
            var news = _riders[0];
            try
            {
                // Compose only after death callbacks, blood-feud events and accession reactions finish.
                if (news.Body != null && (news.Due > now || now < _nextDelivery || !CanReadNews())) return;
                if (news.Reach > (int)BellumCivileOptions.SuccessionNews || news.Realm.IsEliminated
                    || news.Sovereign?.IsAlive != true || IsPending(news.Realm)
                    || ElectiveSuccessionBehavior.LegalHead(news.Realm.RulingClan) != news.Sovereign)
                {
                    _riders.RemoveAt(0);
                    return;
                }
                if (news.Body == null)
                {
                    SuccessionNewsWriter.Compose(news);
                    _riders.Sort((a, b) => (a.Body == null ? -1d : a.Due).CompareTo(b.Body == null ? -1d : b.Due));
                    if (news != _riders[0] || news.Due > now || now < _nextDelivery || !CanReadNews()) return;
                }
                _reading = news;
                InformationManager.ShowInquiry(new InquiryData(news.Title, news.Body, true, false,
                    new TextObject("{=BC_Result_Continue}Continue").ToString(), "", () =>
                    {
                        _riders.Remove(news);
                        _reading = null;
                        _nextDelivery = CampaignTime.Now.ToDays + 0.25;
                    }, null), true);
            }
            catch (Exception ex)
            {
                _riders.Remove(news);
                _reading = null;
                ReportNewsError(ex);
            }
        }
    }
}
