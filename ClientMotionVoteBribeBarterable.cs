using BellumCivile.Behaviors;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.BarterSystem.Barterables;
using TaleWorlds.Core.ImageIdentifiers;
using TaleWorlds.Localization;

namespace BellumCivile
{
    internal sealed class ClientMotionVoteBribeBarterable : Barterable, IInfluenceVotePledgeBarterable
    {
        private readonly CourtAgendaRecord _agenda;
        private readonly Hero _speaker;
        private readonly Clan _voter;
        private readonly bool _approve;
        private readonly int _price;
        private bool _secured;

        internal ClientMotionVoteBribeBarterable(CourtAgendaRecord agenda, Hero speaker, bool approve)
            : base(Hero.MainHero, Hero.MainHero.PartyBelongedTo?.Party)
        {
            _agenda = agenda;
            _speaker = speaker;
            _voter = speaker.Clan;
            _approve = approve;
            _price = CourtAgendaBehavior.ClientMotionBribePrice(agenda, speaker, approve);
        }

        public override string StringID => "bc_client_motion_vote_bribe";
        public override TextObject Name => new TextObject(_approve
                ? "{=BC_ClientLobbyBarterFor}Vote for: {MOTION}" : "{=BC_ClientLobbyBarterAgainst}Vote against: {MOTION}")
            .SetTextVariable("MOTION", CourtClientMotionRules.Label(_agenda.ObjectiveData.Kind == CourtClientMotionRules.Integrate, _agenda.ClientMotion.Client));
        public override ImageIdentifier GetVisualIdentifier() => null;
        public override void CheckBarterLink(Barterable other) { }
        public override int GetUnitValueForFaction(IFaction faction) => faction == _voter ? -_price : faction == Clan.PlayerClan ? _price : 0;

        bool IInfluenceVotePledgeBarterable.TrySecure(Hero offerer, Hero other)
        {
            if (_secured || other != _speaker || !VotePledgeService.IsBarterParticipant(offerer, other, _voter, _agenda.Realm)) return false;
            return _secured = CourtAgendaBehavior.Current?.CommitClientMotionPledge(_agenda, _speaker, _approve, true) == true;
        }

        // The shared finalization prefix secures the vote before payment.
        public override void Apply() { }
    }
}
