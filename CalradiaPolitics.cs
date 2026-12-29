using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;

namespace BellumCivile
{
    internal enum FaithAffinity { Unknown, Same, Communion, Different, Hostile }

    // Bind the public APIs once, without loading third-party assemblies or storing their objects in saves.
    internal sealed partial class CalradiaPolitics : IDisposable
    {
        internal const string TraitsApi = "TraitsOfCalradia.TraitsApi";
        internal const string FaithApi = "Faiths.FaithsApi";
        private readonly int _thread = Thread.CurrentThread.ManagedThreadId;
        private readonly List<Action> _unsubscribe = new List<Action>();
        private readonly Dictionary<string, PoliticalTraits> _traits =
            new Dictionary<string, PoliticalTraits>(StringComparer.Ordinal);
        private readonly Dictionary<string, (string Faith, int LastRead)> _faiths =
            new Dictionary<string, (string, int)>(StringComparer.Ordinal);
        private readonly Queue<string> _review = new Queue<string>();
        private const int ReviewBudget = 12;
        private int _hour, _traitDay = -1;
        private readonly Action<string> _invalidate;
        private readonly HashSet<string> _errors = new HashSet<string>();
        private readonly Func<bool> _traitsActive, _faithActive;
        private readonly Func<string, IReadOnlyList<string>> _view;
        private readonly Func<string, string, bool> _known;
        private readonly Func<string, string, float, bool> _together;
        private readonly HashSet<(string, string)> _rivalries = new HashSet<(string, string)>();
        private readonly Func<string, string> _faith, _devotion;
        private readonly Func<string, string[]> _faithInfo;
        private readonly Func<string, string, bool> _communion, _hostile;
        private bool _traitsReady, _faithReady;
        private const string PullOwner = "BellumCivile";
        private readonly Func<string, Func<string, string[]>, bool> _registerPull;
        private readonly Func<string, bool> _unregisterPull;
        private readonly Func<string, int, string, bool> _addDevotion;
        private bool _pullRegistered;
        internal bool OnThread => Thread.CurrentThread.ManagedThreadId == _thread;
        internal bool HasFaith => OnThread && _faithReady;
        internal bool HasTraits => OnThread && _traitsReady;
        // Never treat a failed read or a provider still starting up as removal of a saved faction.
        internal bool FaithInactive => OnThread && _inactiveHours >= 24;
        private int _inactiveHours;

        internal CalradiaPolitics(Type traits, Type faiths, Action<string> invalidate)
        {
            _invalidate = invalidate;
            if (traits != null)
            {
                _traitsActive = Bind<Func<bool>>(traits, "IsActive");
                _view = Bind<Func<string, IReadOnlyList<string>>>(traits, "View");
                _known = Bind<Func<string, string, bool>>(traits, "IsKnown");
                _together = Bind<Func<string, string, float, bool>>(traits, "Together");
                var register = Bind<Func<string, Func<string, string>, bool>>(traits, "RegisterEffects");
                var unregister = Bind<Func<string, bool>>(traits, "UnregisterEffects");
                if (_view != null && register != null && unregister != null)
                {
                    try
                    {
                        if (register(PullOwner, PoliticalTraits.Effects))
                            _unsubscribe.Add(() => unregister(PullOwner));
                    }
                    catch (Exception ex) { Warn("Trait descriptions", ex); }
                }
                if (_view == null || _traitsActive == null) Warn("Unsupported Traits of Calradia API");
                else Listen(traits, "Changed", (Action<string, string, bool>)TraitChanged);
            }
            if (faiths != null)
            {
                _invocation = Bind<Func<string, string[]>>(faiths, "Invocation");
                _canConvert = Bind<Func<string, string, string, string>>(faiths, "CanConvertHero");
                _convert = Bind<Func<string, string, string, string, string>>(faiths, "TryConvertHero");
                _holySites = Bind<Func<string, string[]>>(faiths, "HolySiteFaiths");
                _siteInfo = Bind<Func<string, string[]>>(faiths, "HolySite");
                _heresyOf = Bind<Func<string, string[]>>(faiths, "HeresyOf");
                if (_holySites != null)
                {
                    Listen(faiths, "HolySiteChanged", (Action<string, string, string, string, string>)SiteChanged);
                    var taking = faiths.Assembly.GetType("Faiths.HolyTaking");
                    HasTaking = taking != null && Listen(taking, "Taken", (Action<string, string, string>)Taken);
                }
                _faithActive = Bind<Func<bool>>(faiths, "IsActive");
                _faith = Bind<Func<string, string>>(faiths, "HeroFaithId");
                _devotion = Bind<Func<string, string>>(faiths, "Devotion");
                _registerPull = Bind<Func<string, Func<string, string[]>, bool>>(faiths, "RegisterPull");
                _unregisterPull = Bind<Func<string, bool>>(faiths, "UnregisterPull");
                _addDevotion = Bind<Func<string, int, string, bool>>(faiths, "AddDevotion");
                _faithInfo = Bind<Func<string, string[]>>(faiths, "FaithInfo");
                _communion = Bind<Func<string, string, bool>>(faiths, "InCommunion");
                _hostile = Bind<Func<string, string, bool>>(faiths, "FaithsAtOdds");
                if (_faith == null || _faithActive == null) Warn("Unsupported Faiths of Calradia API");
                else
                {
                    Listen(faiths, "HeroFaithChanged", (Action<string, string, string>)FaithChanged);
                    Listen(faiths, "PlayerFaithChanged", (Action<string, string, string, string>)PlayerChanged);
                    Listen(faiths, "DevotionChanged", (Action<string, string, string>)DevotionChanged);
                }
            }
            Refresh(hourly: false);
        }

        private T Bind<T>(Type type, string name) where T : class
        {
            try
            {
                foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Static))
                    if (method.Name == name && !method.ContainsGenericParameters
                        && Delegate.CreateDelegate(typeof(T), method, false) is T bound) return bound;
            }
            catch (Exception ex) { Warn(name, ex); }
            return null;
        }

        private bool Listen(Type type, string name, Delegate handler)
        {
            try
            {
                var signal = type.GetEvent(name, BindingFlags.Public | BindingFlags.Static);
                if (signal?.EventHandlerType != handler.GetType()) return false;
                signal.AddEventHandler(null, handler);
                _unsubscribe.Add(() => signal.RemoveEventHandler(null, handler));
                return true;
            }
            catch (Exception ex) { Warn(name, ex); return false; }
        }

        private void Warn(string operation, Exception ex = null)
        {
            if (_errors.Add(operation)) BellumCivileLogger.Log($"Political integration: {operation}. {ex?.Message}");
        }

        private void TraitChanged(string id, string trait, bool added)
        {
            if (!OnThread || string.IsNullOrEmpty(id)) return;
            _traits.Remove(id);
            if (string.Equals(trait, "excommunicated", StringComparison.OrdinalIgnoreCase))
                Chaplaincy.QualificationChanged(id);
        }

        private void DevotionChanged(string id, string before, string after)
        {
            if (HasFaith && before != after) Chaplaincy.QualificationChanged(id);
        }

        private void PlayerChanged(string id, string before, string after, string reason) =>
            FaithChanged(id, before, after);

        private void FaithChanged(string id, string before, string after)
        {
            if (!HasFaith || string.IsNullOrEmpty(id) || !_faiths.ContainsKey(id)) return;
            SetFaith(id, after ?? "");
        }

        private void SetFaith(string id, string next)
        {
            var previous = _faiths[id];
            if (previous.Faith == next) return;
            _faiths[id] = (next, previous.LastRead);
            _invalidate?.Invoke(id);
        }

        // Eventless changes (initial deals, inherited faith and settlement conversions) are checked
        // only for previously requested heroes, with a fixed hourly budget.
        internal void Refresh(bool hourly = true)
        {
            if (!OnThread) return;
            try
            {
                _traitsReady = _view != null && _traitsActive?.Invoke() == true;
                if (!_traitsReady) _traits.Clear();
            }
            catch (Exception ex) { _traitsReady = false; Warn("Traits readiness", ex); }
            try
            {
                bool ready = _faith != null && _faithActive?.Invoke() == true;
                if (ready) _inactiveHours = 0;
                else if (hourly) _inactiveHours = Math.Min(24, _inactiveHours + 1);
                if (ready != _faithReady)
                {
                    _faithReady = ready;
                    _rivalries.Clear();
                    _sites.Clear();
                    _faiths.Clear();
                    _review.Clear();
                    _invalidate?.Invoke(null);
                }
                if (!ready || !hourly) return;
                _hour++;
                if (_hour % 24 == 0) _sites.Clear();
                // Recognition can end a schism without changing either hero's faith.
                if (_hour % 24 == 0 && _rivalries.Count != 0)
                {
                    try
                    {
                        if (_rivalries.RemoveWhere(pair => !_hostile(pair.Item1, pair.Item2)) != 0)
                            _invalidate?.Invoke(null);
                    }
                    catch (Exception ex) { Warn("Heresy recognition", ex); }
                }
                int budget = Math.Min(ReviewBudget, _review.Count);
                for (int i = 0; i < budget; i++)
                {
                    string hero = _review.Dequeue();
                    // Retain identities at least as long as a cached relation foundation (30 days).
                    if (_hour - _faiths[hero].LastRead > 31 * 24)
                    {
                        _faiths.Remove(hero);
                        continue;
                    }
                    _review.Enqueue(hero);
                    // A failed read for one hero must not disable religion for every realm.
                    string faith;
                    try { faith = _faith(hero); }
                    catch (Exception ex) { Warn("Faith lookup", ex); continue; }
                    SetFaith(hero, faith ?? "");
                }
            }
            catch (Exception ex)
            {
                _inactiveHours = 0;
                if (_faithReady)
                {
                    _faithReady = false;
                    _invalidate?.Invoke(null);
                }
                Warn("Faith refresh", ex);
            }
        }

        internal bool Known(string hero, string trait)
        {
            if (!HasTraits || _known == null) return true;
            try { return _known(hero, trait); }
            catch (Exception ex) { Warn("Trait discovery", ex); return false; }
        }

        internal void Parley(string hero)
        {
            if (!HasTraits || _together == null || string.IsNullOrEmpty(hero)) return;
            // One shared occasion: renegotiating terms or trying a bribe isn't another day together.
            try { _together(hero, "bellum:court", 1f); }
            catch (Exception ex) { Warn("Political conversation", ex); }
        }

        internal PoliticalTraits Traits(string id, int day)
        {
            if (!HasTraits || string.IsNullOrEmpty(id)) return default;
            if (_traitDay != day)
            {
                _traits.Clear();
                _traitDay = day;
            }
            if (_traits.TryGetValue(id, out var cached)) return cached;
            try
            {
                var profile = PoliticalTraits.Read(_view(id));
                _traits[id] = profile;
                return profile;
            }
            catch (Exception ex) { Warn("Trait lookup", ex); return default; }
        }

        internal string Faith(string id)
        {
            if (!HasFaith || string.IsNullOrEmpty(id)) return "";
            if (_faiths.TryGetValue(id, out var known))
            {
                if (known.LastRead != _hour) _faiths[id] = (known.Faith, _hour);
                return known.Faith;
            }
            try
            {
                string value = _faith(id) ?? "";
                _faiths.Add(id, (value, _hour));
                _review.Enqueue(id);
                return value;
            }
            catch (Exception ex) { Warn("Faith lookup", ex); return ""; }
        }

        internal string FaithName(string faith)
        {
            if (!HasFaith || string.IsNullOrEmpty(faith)) return "";
            try
            {
                var info = _faithInfo?.Invoke(faith);
                return info?.Length > 1 ? info[1] : "";
            }
            catch (Exception ex) { Warn("Faith name", ex); return ""; }
        }

        internal string Devotion(string id)
        {
            if (Faith(id).Length == 0) return "";
            try { return _devotion?.Invoke(id) ?? ""; }
            catch (Exception ex) { Warn("Devotion lookup", ex); return ""; }
        }

        internal FaithAffinity Compare(string a, string b)
        {
            if (!HasFaith || string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return FaithAffinity.Unknown;
            if (string.Equals(a, b, StringComparison.Ordinal)) return FaithAffinity.Same;
            try
            {
                if (_communion?.Invoke(a, b) == true) return FaithAffinity.Communion;
                if (_hostile?.Invoke(a, b) == true)
                {
                    _rivalries.Add(string.CompareOrdinal(a, b) < 0 ? (a, b) : (b, a));
                    return FaithAffinity.Hostile;
                }
                return FaithAffinity.Different;
            }
            catch (Exception ex) { Warn("Faith comparison", ex); return FaithAffinity.Unknown; }
        }

        internal bool EnableChaplain(Func<string, string[]> pull)
        {
            if (!HasFaith || _devotion == null || _addDevotion == null
                || _registerPull == null || _unregisterPull == null) return false;
            if (_pullRegistered) return true;
            try { return _pullRegistered = _registerPull(PullOwner, pull); }
            catch (Exception ex) { Warn("Chaplain registration", ex); return false; }
        }

        internal void StrengthenDevotion(string id, int points = 1)
        {
            if (!HasFaith || !_pullRegistered || points <= 0 || string.IsNullOrEmpty(id)) return;
            try { _addDevotion(id, points, "BellumCivile.Chaplain"); }
            catch (Exception ex) { Warn("Chaplain devotion", ex); }
        }

        public void Dispose()
        {
            if (_pullRegistered)
            {
                try { _unregisterPull(PullOwner); }
                catch (Exception ex) { Warn("Chaplain removal", ex); }
                _pullRegistered = false;
            }
            foreach (Action remove in _unsubscribe)
                try { remove(); } catch (Exception ex) { Warn("Removing provider listeners", ex); }
            _unsubscribe.Clear();
            _faithReady = _traitsReady = false;
            _traits.Clear();
            _faiths.Clear();
            _review.Clear();
            _rivalries.Clear();
            _sites.Clear();
        }
    }
}
