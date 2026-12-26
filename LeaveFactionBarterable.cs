using BellumCivile.Behaviors;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.BarterSystem.Barterables;
using TaleWorlds.Core;
using TaleWorlds.Core.ImageIdentifiers;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace BellumCivile
{
    public class LeaveFactionBarterable : Barterable
    {
        internal FactionNegotiation Meeting { get; }
        private readonly int _price;

        public LeaveFactionBarterable(FactionObject faction, Hero targetVassal, Hero liege)
            : base(liege, liege.PartyBelongedTo?.Party)
        {
            Meeting = new FactionNegotiation(faction, targetVassal, liege, false);
            // Quote once, not on every change to the gold slider. Negative intent
            // must not turn withdrawal into an offer to pay the Crown.
            float intent = Campaign.Current.GetCampaignBehavior<IdeologyBehavior>()?.CalculateRebellionScore(targetVassal.Clan) ?? 0f;
            float cost = 25000f + faction.Discontent * 500f + intent * 1000f;
            _price = (int)(MathF.Max(25000f, cost) * (Meeting.Disbanding ? 3f : 1f));
        }

        public override string StringID => "leave_faction_barterable";
        public override TextObject Name => new TextObject(Meeting.Disbanding
            ? "{=BC_Barter_DisbandFaction}Disband Faction" : "{=BC_Barter_LeaveFaction}Withdraw Support");

        public override int GetUnitValueForFaction(IFaction factionToEvaluate)
        {
            if (factionToEvaluate == Meeting.Speaker.Clan) return -_price;
            if (factionToEvaluate == Meeting.Player.Clan) return 100000;

            return 0;
        }

        public override void CheckBarterLink(Barterable linkedBarterable) { }

        public override ImageIdentifier GetVisualIdentifier()
        {
            return null;
        }

        public override void Apply() => Meeting.TryAgree(paid: true);
    }
}
