using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;

namespace BellumCivile.Behaviors
{
    public partial class SpecificMarriageProposalBehavior
    {
        internal const int FirstProposalDay = 50, HouseholdConsent = 60;
        private const int MinimumCourtshipRelation = 10;
        private Dictionary<string, double> _service = new Dictionary<string, double>();
        private Dictionary<string, double> _declined = new Dictionary<string, double>();
        private Clan _serviceHouse;

        private void SyncPersonalProposals(IDataStore store)
        {
            store.SyncData("BC_CourtshipHero", ref _suitor);
            store.SyncData("BC_CourtshipRebuffs", ref _rebuffs);
            store.SyncData("BC_CourtshipHouse", ref _serviceHouse);
            store.SyncData("BC_RetainerService", ref _service);
            store.SyncData("BC_RetainerProposals", ref _declined);
            if (!store.IsLoading) return;
            _service = _service ?? new Dictionary<string, double>();
            _rebuffs = _rebuffs ?? new Dictionary<string, double>();
            _declined = _declined ?? new Dictionary<string, double>();
        }

        private void RegisterServiceEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, _ => IndexHousehold());
            CampaignEvents.OnPlayerCharacterChangedEvent.AddNonSerializedListener(this, (_, next, party, changed) => IndexHousehold());
            CampaignEvents.NewCompanionAdded.AddNonSerializedListener(this, EnterService);
            CampaignEvents.HeroComesOfAgeEvent.AddNonSerializedListener(this, EnterService);
            CampaignEvents.CompanionRemoved.AddNonSerializedListener(this, (hero, reason) => LeaveService(hero));
            CampaignEvents.OnHeroChangedClanEvent.AddNonSerializedListener(this, (hero, old) =>
            {
                if (old == _serviceHouse && hero?.Clan != old) LeaveService(hero);
                if (hero?.Clan == Clan.PlayerClan) EnterService(hero);
            });
            CampaignEvents.HeroKilledEvent.AddNonSerializedListener(this, (hero, killer, cause, notify) => LeaveService(hero));
            CampaignEvents.ConversationEnded.AddNonSerializedListener(this, _ => EndHouseholdTalk());
        }

        private void IndexHousehold()
        {
            var clan = Clan.PlayerClan;
            if (clan == null) return;
            if (_suitor != Hero.MainHero)
            {
                _suitor = Hero.MainHero;
                _rebuffs.Clear();
                _declined.Clear();
            }
            if (_serviceHouse != clan)
            {
                _serviceHouse = clan;
                _service.Clear();
            }
            // Old saves have no hiring dates. Credit existing adults the minimum, not the maximum.
            var current = new HashSet<string>();
            foreach (var member in HouseholdMembership.Members(clan).Where(Serving))
            {
                current.Add(member.StringId);
                if (!_service.ContainsKey(member.StringId))
                    _service[member.StringId] = CampaignTime.Now.ToDays - FirstProposalDay;
            }
            foreach (string key in _service.Keys.Where(key => !current.Contains(key)).ToList()) _service.Remove(key);
            foreach (string key in _declined.Where(x => x.Value <= CampaignTime.Now.ToDays).Select(x => x.Key).ToList())
                _declined.Remove(key);
        }

        private static bool Serving(Hero member) => member?.Clan != null && member.Clan == Clan.PlayerClan
            && member.IsAlive && !member.IsChild && !member.IsSpecial && !member.IsTemplate && !member.IsNotable
            && member.StringId != null && MarriageParticipantPolicy.IsParticipant(member)
            && RegencyBehavior.Instance?.IsGeneratedRegent(member) != true && HouseholdMembership.IsRetainer(member);

        private void EnterService(Hero member)
        {
            if (!Serving(member)) return;
            if (!_service.ContainsKey(member.StringId)) _service[member.StringId] = CampaignTime.Now.ToDays;
        }

        private void LeaveService(Hero member)
        {
            if (member?.StringId != null) _service.Remove(member.StringId);
        }

        internal double ServiceDays(Hero member)
        {
            if (_serviceHouse != Clan.PlayerClan || _suitor != Hero.MainHero) IndexHousehold();
            EnterService(member);
            return _service.TryGetValue(member.StringId, out double start) ? CampaignTime.Now.ToDays - start : 0;
        }

        internal static int HouseholdInterest(int relation, double days, bool exceptional)
        {
            if (days < FirstProposalDay || relation < MinimumCourtshipRelation) return 0;
            int service = 10 + (int)((Math.Min(150, days) - FirstProposalDay) / 5);
            return Math.Min(50, relation) + service + (exceptional ? 30 : 20);
        }

        private static int PersonalRelation(Hero partner) => DynamicRelationBehavior.Instance?.ManagesPair(Hero.MainHero, partner) == true
            ? CharacterRelationManager.GetHeroRelation(Hero.MainHero, partner) : (int)partner.GetRelationWithPlayer();

        private static bool CanWooAtHome(Hero partner) =>
            IsHouseholdMatch(partner) && PersonalRelation(partner) >= MinimumCourtshipRelation;

        private static bool IsHouseholdMatch(Hero partner)
        {
            Hero player = Hero.MainHero;
            if (!BellumCivileOptions.EnableBellumStrategicMarriageLogic || player?.Clan == null || partner == player
                || player.Clan != Clan.PlayerClan || player.Clan.Leader != player || player.IsChild || player.Spouse != null
                || partner == null || partner.Spouse != null || !Serving(partner) || player.IsFemale == partner.IsFemale
                || HouseholdMembership.IsBloodRelative(player, partner) || !HouseholdMembership.IsFamily(player)
                || CandidateReason(player) != null || CandidateReason(partner) != null
                || StrategicMarriageBehavior.HasMarriageOfferFor(player) || StrategicMarriageBehavior.HasMarriageOfferFor(partner)) return false;
            using (new HouseholdWedding(player, partner))
                return Campaign.Current.Models.MarriageModel.IsCoupleSuitableForMarriage(player, partner);
        }
    }
}
