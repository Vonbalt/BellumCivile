using System;
using System.Collections.Generic;
using TaleWorlds.SaveSystem;

namespace BellumCivile
{
    public class FeudalTitleRecord
    {
        [SaveableField(1)] private string _titleId;
        [SaveableField(2)] private string _name;
        [SaveableField(3)] private FeudalTitleType _titleType;
        [SaveableField(4)] private string _deJureHolderClanId;
        [SaveableField(5)] private string _deFactoHolderClanId;
        [SaveableField(6)] private string _parentTitleId;
        [SaveableField(7)] private string _capitalSettlementId;
        [SaveableField(8)] private string _associatedKingdomId;
        [SaveableField(9)] private float _createdDay;
        [SaveableField(10)] private float _lastSyncedDay;
        [SaveableField(11)] private bool _isActive;
        [SaveableField(12)] private string _deFactoParentTitleId;
        [SaveableField(13)] private string _fallbackCultureRef;
        [SaveableField(14)] private bool _isDeliberatelyDissolved;
        [SaveableField(15)] private string _tribunalCustodianClanId;

        // Only live titles have a registry. Detached succession snapshots must not
        // validate their links against the current campaign.
        [NonSerialized] private IReadOnlyDictionary<string, FeudalTitleRecord> _registry;

        public string TitleId => _titleId;
        public string Name => _name;
        public FeudalTitleType TitleType => _titleType;
        public string DeJureHolderClanId => _deJureHolderClanId;
        public string DeFactoHolderClanId => _deFactoHolderClanId;
        public string ParentTitleId => _parentTitleId;
        public string CapitalSettlementId => _capitalSettlementId;
        public string AssociatedKingdomId => _associatedKingdomId;
        public float CreatedDay => _createdDay;
        public float LastSyncedDay => _lastSyncedDay;
        public bool IsActive => _isActive;
        public string DeFactoParentTitleId => _deFactoParentTitleId ?? string.Empty;
        public string FallbackCultureRef => _fallbackCultureRef ?? string.Empty;
        public bool IsDeliberatelyDissolved => _isDeliberatelyDissolved;
        internal bool IsInTribunalCustody(string clanId)
            => !string.IsNullOrEmpty(clanId) && _tribunalCustodianClanId == clanId;

        internal void SetTribunalCustodian(string clanId) => _tribunalCustodianClanId = clanId;

        public FeudalTitleRecord(
            string titleId,
            string name,
            FeudalTitleType titleType,
            string deJureHolderClanId,
            string deFactoHolderClanId,
            string parentTitleId,
            string capitalSettlementId,
            string associatedKingdomId,
            float createdDay,
            float lastSyncedDay,
            bool isActive = true,
            string fallbackCultureRef = "")
        {
            _titleId = titleId ?? string.Empty;
            _name = name ?? string.Empty;
            _titleType = titleType;
            _deJureHolderClanId = deJureHolderClanId ?? string.Empty;
            _deFactoHolderClanId = deFactoHolderClanId ?? string.Empty;
            _parentTitleId = string.Equals(parentTitleId, _titleId, StringComparison.OrdinalIgnoreCase)
                ? string.Empty : parentTitleId ?? string.Empty;
            _deFactoParentTitleId = _parentTitleId;
            _capitalSettlementId = capitalSettlementId ?? string.Empty;
            _associatedKingdomId = associatedKingdomId ?? string.Empty;
            _createdDay = createdDay;
            _lastSyncedDay = lastSyncedDay;
            _isActive = isActive;
            _fallbackCultureRef = fallbackCultureRef ?? string.Empty;
        }

        public void SetName(string name)
        {
            _name = name ?? string.Empty;
        }

        public void SetDeJureHolder(string clanId)
        {
            _deJureHolderClanId = clanId ?? string.Empty;
            ClearDepartedTribunalCustodian();
        }

        public void SetDeFactoHolder(string clanId)
        {
            _deFactoHolderClanId = clanId ?? string.Empty;
            ClearDepartedTribunalCustodian();
        }

        private void ClearDepartedTribunalCustodian()
        {
            if (_tribunalCustodianClanId != _deJureHolderClanId && _tribunalCustodianClanId != _deFactoHolderClanId)
                _tribunalCustodianClanId = null;
        }

        internal void BindRegistry(IReadOnlyDictionary<string, FeudalTitleRecord> registry)
        {
            _registry = registry;
        }

        internal static bool WouldCreateCycle(IReadOnlyDictionary<string, FeudalTitleRecord> registry,
            string parentId, string childId, bool deFacto)
        {
            // More links than registered titles means the proposed ancestry already loops.
            int remaining = registry?.Count ?? 0;
            while (!string.IsNullOrWhiteSpace(parentId))
            {
                if (string.Equals(parentId, childId, StringComparison.OrdinalIgnoreCase)) return true;
                if (registry == null || !registry.TryGetValue(parentId, out var parent) || parent == null) break;
                if (remaining-- == 0) return true;
                parentId = deFacto ? parent.DeFactoParentTitleId : parent.ParentTitleId;
            }
            return false;
        }

        public void SetParentTitle(string titleId)
        {
            if (WouldCreateCycle(_registry, titleId, _titleId, false)) return;
            _parentTitleId = titleId ?? string.Empty;
        }

        public void SetDeFactoParentTitle(string titleId)
        {
            if (WouldCreateCycle(_registry, titleId, _titleId, true)) return;
            _deFactoParentTitleId = titleId ?? string.Empty;
        }

        public void InitializeDeFactoParentFromDeJure(bool force)
        {
            if (force || _deFactoParentTitleId == null)
                SetDeFactoParentTitle(_parentTitleId);
        }

        public void SetAssociatedKingdom(string kingdomId)
        {
            _associatedKingdomId = kingdomId ?? string.Empty;
        }

        public void SetFallbackCulture(string cultureRef)
        {
            _fallbackCultureRef = cultureRef ?? string.Empty;
        }

        public void SetCapitalSettlement(string settlementId)
        {
            _capitalSettlementId = settlementId ?? string.Empty;
        }

        public void MarkSynced(float day)
        {
            _lastSyncedDay = day;
        }

        public void SetActive(bool active)
        {
            _isActive = active;
            if (active)
                _isDeliberatelyDissolved = false;
        }

        public void SetDeliberatelyDissolved(bool dissolved)
        {
            _isDeliberatelyDissolved = dissolved;
            if (dissolved)
                _isActive = false;
        }
    }
}
