using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;

namespace BellumCivile.Behaviors
{
    public sealed partial class HostagePactBehavior : CampaignBehaviorBase
    {
        private List<HostagePactRecord> _pacts = new List<HostagePactRecord>();
        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, RegisterHostageDialogues);
            CampaignEvents.TickEvent.AddNonSerializedListener(this, ProcessHostageJudgment);
            CampaignEvents.HourlyTickEvent.AddNonSerializedListener(this, MaintainCustody);
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, MaintainDailyCustody);
            CampaignEvents.OnSettlementOwnerChangedEvent.AddNonSerializedListener(this, OnHoldingOwnerChanged);
            CampaignEvents.WarDeclared.AddNonSerializedListener(this, OnPactWarDeclared);
        }
        public override void SyncData(IDataStore dataStore)
        {
            dataStore.SyncData("BellumCivile_HostagePacts", ref _pacts);
            if (_pacts == null) _pacts = new List<HostagePactRecord>();
        }
        internal bool IsProtectedHostage(Hero hero) => hero != null && _pacts.Any(p => p?.Protects(hero) == true);
        internal HostageStatusSnapshot GetStatusSnapshot(Hero hero)
        {
            if (hero == null) return null;
            foreach (var pact in _pacts.Where(p => p != null).Reverse())
            {
                var slot = pact.FirstHostage?.Hero == hero ? pact.FirstHostage
                    : pact.SecondHostage?.Hero == hero ? pact.SecondHostage : null;
                if (slot == null) continue;
                bool custody = slot.CustodyEstablished && InTreatyCustody(slot);
                if (pact.Phase == HostagePactPhase.Preparing && !slot.CustodyEstablished)
                    return new HostageStatusSnapshot(pact, slot, HostageStatus.Reserved, false, false);
                if (!IsContinuingCustody(slot, hero)) continue;
                bool active = GetActivePacts(pact.FirstRealm).Contains(pact);
                var status = !pact.Protects(hero) ? HostageStatus.OrdinaryPrisoner
                    : active && custody ? HostageStatus.PeacePledge : HostageStatus.AwaitingDisposition;
                return new HostageStatusSnapshot(pact, slot, status, active, custody);
            }
            return null;
        }
        internal bool HasPendingPartitionCustody(Kingdom realm) => realm != null && _pacts.Any(p => p != null
            && p.Phase != HostagePactPhase.Ended && (p.FirstRealm == realm || p.SecondRealm == realm));
        internal bool HasPactBetween(Kingdom first, Kingdom second) => first != null && second != null && first != second
            && _pacts.Any(p => p != null && p.Phase != HostagePactPhase.Ended
                && ((p.FirstRealm == first && p.SecondRealm == second) || (p.FirstRealm == second && p.SecondRealm == first)));
        internal bool IsPreparingPactBetween(Kingdom first, Kingdom second)
            => _pacts.Any(p => p?.Phase == HostagePactPhase.Preparing
                && ((p.FirstRealm == first && p.SecondRealm == second) || (p.FirstRealm == second && p.SecondRealm == first)));
        internal HostagePactRecord GetProtectedPact(Hero hero)
            => hero == null ? null : _pacts.FirstOrDefault(p => p?.Protects(hero) == true);
        internal IEnumerable<HostagePactRecord> GetHistory(Hero hero)
            => _pacts.Where(p => hero != null && p != null && p.Phase != HostagePactPhase.Preparing && p.EndDay > 0
                && (p.FirstHostage?.Hero == hero || p.SecondHostage?.Hero == hero));
        internal IReadOnlyList<HostagePactRecord> GetActivePacts(Kingdom realm)
        {
            if (realm == null || !BellumCivileOptions.EnableWarPeaceLogicRevamp)
                return new HostagePactRecord[0];
            double day = CampaignTime.Now.ToDays;
            return _pacts.Where(p => IsCurrentAgreement(p, realm, day)
                && !p.FirstRealm.IsEliminated && !p.SecondRealm.IsEliminated
                && p.FirstRealm.RulingClan == p.FirstHouse && p.SecondRealm.RulingClan == p.SecondHouse
                && !p.FirstRealm.IsAtWarWith(p.SecondRealm)
                && !Dead(p.FirstHostage) && !Dead(p.SecondHostage)).ToList();
        }

        internal bool HasActiveVoluntaryPact(Kingdom first, Kingdom second)
        {
            if (first == null || second == null || first == second || first.IsEliminated || second.IsEliminated
                || !BellumCivileOptions.EnableWarPeaceLogicRevamp || first.IsAtWarWith(second)) return false;
            double day = CampaignTime.Now.ToDays;
            foreach (HostagePactRecord pact in _pacts)
            {
                if (pact?.VoluntaryPeacetime != true || !IsCurrentAgreement(pact, first, day)
                    || !((pact.FirstRealm == first && pact.SecondRealm == second)
                        || (pact.FirstRealm == second && pact.SecondRealm == first))
                    || pact.FirstRealm.RulingClan != pact.FirstHouse || pact.SecondRealm.RulingClan != pact.SecondHouse)
                    continue;
                if (InTreatyCustody(pact.FirstHostage) && InTreatyCustody(pact.SecondHostage)) return true;
            }
            return false;
        }

        internal static bool IsCurrentAgreement(HostagePactRecord pact, Kingdom realm, double day)
            => realm != null && pact?.Phase == HostagePactPhase.Active
                && pact.FirstRealm != null && pact.SecondRealm != null
                && (pact.FirstRealm == realm || pact.SecondRealm == realm)
                && pact.EndDay > day && !double.IsInfinity(pact.EndDay)
                && !double.IsNaN(day) && !double.IsInfinity(day);
        internal bool IsHostageOriginCaptive(Hero hero) => hero?.IsPrisoner == true && _pacts.Any(p => p != null
            && (IsContinuingCustody(p.FirstHostage, hero) || IsContinuingCustody(p.SecondHostage, hero)));
        private static bool IsContinuingCustody(TreatyHostageRecord record, Hero hero)
            => record?.Hero == hero && record.CustodyEstablished
                && SameCaptivity(record)
                && (!record.ActionCompleted || record.Outcome == HostageCustodyOutcome.Retain);
        internal bool IsReserved(Hero hero) => hero != null && _pacts.Any(p => p != null
            && p.Phase != HostagePactPhase.Ended && (p.FirstHostage?.Hero == hero || p.SecondHostage?.Hero == hero));
    }
}
