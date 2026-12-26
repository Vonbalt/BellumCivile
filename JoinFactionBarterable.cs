using BellumCivile.Behaviors;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.BarterSystem.Barterables;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.Core;
using TaleWorlds.Core.ImageIdentifiers;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace BellumCivile
{
    public class JoinFactionBarterable : Barterable
    {
        internal FactionNegotiation Meeting { get; }
        private Hero _targetHero => Meeting.Speaker;
        private Hero _proposer => Meeting.Player;

        public JoinFactionBarterable(FactionObject faction, Hero targetHero, Hero proposer) : base(proposer, proposer.PartyBelongedTo?.Party)
        {
            Meeting = new FactionNegotiation(faction, targetHero, proposer, true);
        }

        public override string StringID => "join_rebellion_barterable";
        public override TextObject Name => new TextObject("{=BC_Barter_JoinRebellion}Pledge Support");

        public override ImageIdentifier GetVisualIdentifier()
        {
            return null;
        }

        public override void CheckBarterLink(Barterable linkedBarterable) { }

        public override int GetUnitValueForFaction(IFaction faction)
        {
            if (faction == _proposer.Clan)
                return 100000; 

            if (faction == _targetHero.Clan)
            {
                Hero ruler = _targetHero.Clan.Kingdom?.RulingClan?.Leader;
                float relationWithRuler = ruler != null ? _targetHero.GetRelation(ruler) : 0f;
                float relationWithPlayer = _targetHero.GetRelation(_proposer);

                float cost = 150000f;
                cost += (_targetHero.Clan.Tier * 50000f);
                cost += (relationWithRuler * 2000f);
                cost -= (relationWithPlayer * 1000f);

                int honor = _targetHero.GetTraitLevel(DefaultTraits.Honor);
                int calculating = _targetHero.GetTraitLevel(DefaultTraits.Calculating);

                int proposerHonor = _proposer.GetTraitLevel(DefaultTraits.Honor);
                if (proposerHonor >= 1) cost -= 50000f;
                if (proposerHonor <= -1) cost += 50000f;

                if (honor > 0) cost += 100000f;
                if (calculating > 0) cost += 50000f;
                
                if (_targetHero.Clan.Fiefs.Count == 0) cost += 100000f; 

                return -(int)MathF.Clamp(cost, 50000f, 1500000f);
            }

            return 0;
        }

        public override void Apply() => Meeting.TryAgree(paid: true);
    }
}
