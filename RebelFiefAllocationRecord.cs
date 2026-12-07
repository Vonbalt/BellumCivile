using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.SaveSystem;

namespace BellumCivile
{
    internal enum RebelFiefDisposition { Wartime, Return, Keep }

    internal sealed class RebelFiefAllocationRecord
    {
        [SaveableField(1)] internal Settlement Holding;
        [SaveableField(2)] internal Kingdom Rebels;
        [SaveableField(3)] internal Kingdom Crown;
        [SaveableField(4)] internal Clan PreviousHolder;
        [SaveableField(5)] internal Clan Holder;
        [SaveableField(6)] internal bool Awarded;
        [SaveableField(7)] internal string ClaimAgainst;
        [SaveableField(8)] internal RebelFiefDisposition Disposition;
        [SaveableField(9)] internal Kingdom Destination;
        [SaveableField(10)] internal Clan OpeningHolder;
        [SaveableField(11)] internal SettlementClaimantDecision Ballot;

        internal static bool Supports(FactionType type) =>
            type == FactionType.InstallRuler || type == FactionType.Abdication || type == FactionType.Independence;
    }
}
