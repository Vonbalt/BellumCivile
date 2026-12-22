using System;
using System.Threading;
using TaleWorlds.CampaignSystem;

namespace BellumCivile.Behaviors
{
    public sealed partial class BellumIntegrationBehavior : CampaignBehaviorBase
    {
        internal static BellumIntegrationBehavior Current => Campaign.Current?.CampaignBehaviorManager?.GetBehavior<BellumIntegrationBehavior>();
        private int _threadId = Thread.CurrentThread.ManagedThreadId;
        internal bool IsCampaignThread => Thread.CurrentThread.ManagedThreadId == _threadId;

        internal static void RequireCampaignThread()
        {
            if (Current?.IsCampaignThread != true)
                throw new InvalidOperationException("Bellum integration requires an active campaign and its campaign thread.");
        }

        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this,
                _ => _threadId = Thread.CurrentThread.ManagedThreadId);
            CampaignEvents.TickEvent.AddNonSerializedListener(this, DispatchPartitions);
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, InitializeVotes);
            CampaignEvents.KingdomDecisionAdded.AddNonSerializedListener(this, TrackVote);
            CampaignEvents.TickEvent.AddNonSerializedListener(this, DispatchCouncilAppointments);
            CampaignEvents.OnSettlementOwnerChangedEvent.AddNonSerializedListener(this, (s, o, n, p, c, d) => _aimTargets.Clear());
            CampaignEvents.OnClanChangedKingdomEvent.AddNonSerializedListener(this, (c, oldRealm, newRealm, d, notify) => _aimTargets.Clear());
            CampaignEvents.MakePeace.AddNonSerializedListener(this, (a, b, detail) =>
            {
                _plannerWars.Clear();
                _aimTargets.Clear();
            });
        }
        public override void SyncData(IDataStore store) { SyncLegitimacy(store); SyncPartitions(store); SyncVotes(store); }
    }
}
