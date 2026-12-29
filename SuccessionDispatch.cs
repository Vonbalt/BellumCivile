using TaleWorlds.CampaignSystem;
using TaleWorlds.SaveSystem;

namespace BellumCivile
{
    internal enum SuccessionNewsScope { Disabled, Home, Neighbors, All }
    internal enum CrownChange { Inheritance, Election, Emergency, Retirement, Deposition, Surrender, Conquest }

    internal sealed class SuccessionDispatch
    {
        [SaveableField(1)] internal Kingdom Realm;
        [SaveableField(2)] internal Hero Previous;
        [SaveableField(3)] internal string FormerName;
        [SaveableField(4)] internal Hero Sovereign;
        [SaveableField(5)] internal Hero Killer;
        [SaveableField(6)] internal string Place;
        [SaveableField(7)] internal int DeathDetail;
        [SaveableField(8)] internal bool Illness;
        [SaveableField(9)] internal Clan Feud;
        [SaveableField(10)] internal CrownChange Change;
        [SaveableField(11)] internal bool Elected;
        [SaveableField(12)] internal double Due;
        [SaveableField(13)] internal string Title;
        [SaveableField(14)] internal string Body;
        [SaveableField(15)] internal int Reach;

        internal static CrownChange Classify(CrownAccessionRecord record) =>
            record.ForcedAbdication || record.DepositionElection ? CrownChange.Deposition
            : record.VoluntaryAbdication ? CrownChange.Retirement
            : record.Emergency ? CrownChange.Emergency
            : record.ElectiveElection ? CrownChange.Election : CrownChange.Inheritance;
    }
}
