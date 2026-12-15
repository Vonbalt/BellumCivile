using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;

namespace BellumCivile.Behaviors
{
    // Keep roster order independent of frame rate. Leave an hour before the next
    // daily event, which may run either before or after that hour's listener.
    internal sealed class RealmReviewBatch
    {
        private const int Window = 23;
        private List<Kingdom> _realms = new List<Kingdom>();
        private int _cursor;

        internal void Sync(IDataStore store)
        {
            store.SyncData("BC_CouncilReviewRealms", ref _realms);
            store.SyncData("BC_CouncilReviewCursor", ref _cursor);
            if (_realms == null) _realms = new List<Kingdom>();
            if (_cursor < 0 || _cursor >= _realms.Count) Clear();
        }

        internal void Clear()
        {
            _realms.Clear();
            _cursor = 0;
        }

        internal void Enqueue(Kingdom realm) => _realms.Add(realm);

        internal void Advance(Action<Kingdom> review, bool finish = false)
        {
            if (_realms.Count == 0) return;
            int end = finish ? _realms.Count : Math.Min(_realms.Count, _cursor + (_realms.Count + Window - 1) / Window);
            while (_cursor < end)
            {
                var realm = _realms[_cursor++];
                if (realm != null) review(realm);
            }
            if (_cursor >= _realms.Count) Clear();
        }
    }
}
