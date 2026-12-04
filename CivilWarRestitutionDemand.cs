using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.SaveSystem;

namespace BellumCivile
{
    public sealed class CivilWarRestitutionDemand
    {
        [SaveableField(1)] public Kingdom Rebel;
        [SaveableField(2)] public Kingdom Crown;
        [SaveableField(3)] public Kingdom Occupier;
        [SaveableField(4)] public List<WarScoreFiefSnapshotRecord> Holdings = new List<WarScoreFiefSnapshotRecord>();
        [SaveableField(5)] public Dictionary<string, float> SiegeDays = new Dictionary<string, float>();
        [SaveableField(6)] public bool ReturnAgreed;
        [SaveableField(7)] public bool RestitutionWarDeclared;

        internal static bool ShouldKeep(bool protectedPact, float strengthRatio, float enthusiasm, float conflictLoad,
            int valor, int calculating, int honor, int occupationValue)
        {
            if (protectedPact || strengthRatio < 0.9f || enthusiasm < 45f) return false;
            float score = (Math.Min(2f, strengthRatio) - 1f) * 45f + (enthusiasm - 50f) * 0.6f
                - conflictLoad * 15f + valor * 5f - calculating * 3f - honor * 3f
                + Math.Min(occupationValue, 40) * 0.3f;
            return score >= 30f;
        }
    }

    // Native OnWarDeclared listeners run before ApplyByKingdomDecision returns.
    internal sealed class RestitutionWarContext
    {
        private static RestitutionWarContext _active;
        private readonly Kingdom _crown;
        private readonly Kingdom _occupier;
        private readonly HostagePactRecord _brokenPact;
        internal readonly IReadOnlyList<WarScoreFiefSnapshotRecord> Holdings;

        internal RestitutionWarContext(Kingdom crown, Kingdom occupier, IReadOnlyList<WarScoreFiefSnapshotRecord> holdings,
            HostagePactRecord brokenPact)
        {
            _crown = crown;
            _occupier = occupier;
            Holdings = holdings;
            _brokenPact = brokenPact;
        }

        internal static RestitutionWarContext For(Kingdom crown, Kingdom occupier)
            => _active != null && crown != null && occupier != null && _active._crown == crown && _active._occupier == occupier ? _active : null;

        internal Kingdom PactBreaker(HostagePactRecord pact) => pact != null && pact == _brokenPact ? _occupier : null;

        internal void Run(Action action)
        {
            var previous = _active;
            _active = this;
            try { action(); }
            finally { _active = previous; }
        }
    }
}
