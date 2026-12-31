using System;
using System.Linq;
using System.Reflection;
using TaleWorlds.CampaignSystem;

namespace BellumCivile
{
    // Resolve once per campaign, after the optional module loader has loaded its game assembly.
    internal sealed class WandererEmployment
    {
        private const string ModId = "BellumCivile";
        private readonly Func<string, Hero, bool, string> _release;
        private readonly Func<Hero, bool> _leaving;
        private readonly Func<Hero, Hero, bool> _refuses;
        private readonly Func<string, bool> _remove;
        private readonly Func<bool> _continuity, _cultureMatch;
        private bool _reported;

        internal static Type FindApi() => AppDomain.CurrentDomain.GetAssemblies()
            .FirstOrDefault(a => a.GetName().Name == "NoblesAndWanderersInAIParties")
            ?.GetType("WanderersInParties.WanderersIntegration");

        private static T Bind<T>(Type type, string name, params Type[] parameters) where T : Delegate
        {
            var method = type?.GetMethod(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static,
                null, parameters, null);
            return method == null ? null : Delegate.CreateDelegate(typeof(T), method, false) as T;
        }

        private WandererEmployment(Type api, int version)
        {
            _release = Bind<Func<string, Hero, bool, string>>(api, "RequestRelease", typeof(string), typeof(Hero), typeof(bool));
            _leaving = Bind<Func<Hero, bool>>(api, "IsLeaving", typeof(Hero));
            _remove = Bind<Func<string, bool>>(api, "RemoveListener", typeof(string));
            if (version >= 2)
                _refuses = Bind<Func<Hero, Hero, bool>>(api, "RefusesToServe", typeof(Hero), typeof(Hero));
            // 1.5.8.1 has live MCM/XML getters only. Prefer public queries when available.
            Type settings = api.Assembly.GetType("WanderersInParties.Core.ModSettings");
            _continuity = Bind<Func<bool>>(api, "IsWandererContinuityEnabled") ?? Bind<Func<bool>>(settings, "get_WandererContinuity");
            _cultureMatch = Bind<Func<bool>>(api, "IsTavernCultureMatchEnabled") ?? Bind<Func<bool>>(settings, "get_TavernCultureMatch");
        }

        internal static WandererEmployment Connect(Type api, Action<string, Hero, Clan, string> listener)
        {
            try
            {
                if (!(api?.GetField("ApiVersion")?.GetValue(null) is int version) || version < 1) return null;
                var bridge = new WandererEmployment(api, version);
                var register = Bind<Func<string, Action<string, Hero, Clan, string>, bool>>(api,
                    "RegisterListener", typeof(string), typeof(Action<string, Hero, Clan, string>));
                if (bridge._release != null && bridge._leaving != null && bridge._remove != null
                    && register?.Invoke(ModId, listener) == true) return bridge;
                BellumCivileLogger.Log("Wanderer employment API unavailable; keeping Bellum departures.");
            }
            catch (Exception ex) { BellumCivileLogger.Log("Cannot connect to wanderer employment: " + ex.Message); }
            return null;
        }

        private void Report(Exception ex)
        {
            if (_reported) return;
            _reported = true;
            BellumCivileLogger.Log("Wanderer employment integration: " + ex.Message);
        }

        internal void Disconnect()
        {
            try { _remove(ModId); }
            catch (Exception ex) { Report(ex); }
        }

        internal bool? IsLeaving(Hero hero)
        {
            try { return _leaving(hero); }
            catch (Exception ex) { Report(ex); return null; }
        }

        internal string Release(Hero hero, bool angry)
        {
            try { return _release(ModId, hero, angry); }
            catch (Exception ex) { Report(ex); return null; }
        }

        // Joint release and this query ship together. Never send a family to the v1 single release.
        internal bool SupportsHouseholds => _refuses != null;

        internal bool RefusesToServe(Hero wanderer, Hero employer)
        {
            if (_refuses == null || wanderer == null || employer == null) return false;
            try { return _refuses(wanderer, employer); }
            catch (Exception ex) { Report(ex); return true; }
        }

        private bool Setting(Func<bool> read, bool fallback)
        {
            try { return read?.Invoke() ?? fallback; }
            catch (Exception ex) { Report(ex); return fallback; }
        }

        internal bool PreserveWanderers => Setting(_continuity, true);
        internal bool ReplacesTownSwaps => Setting(_cultureMatch, false);
    }
}
