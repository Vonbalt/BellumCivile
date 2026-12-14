using System;
using System.Runtime.CompilerServices;
using BellumCivile.UI.VanillaTabs.Kingdoms.Hierarchy;
using SandBox.View;
using SandBox.View.Map;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.Generic;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.ScreenSystem;

namespace BellumCivile
{
    public sealed class HeroTitleLinkVM : StringPairItemVM
    {
        internal string TitleId { get; }
        private readonly string _villageId;
        private readonly string _context;

        internal HeroTitleLinkVM(string definition, string value, string titleId, string villageId = null, string context = null)
            : base(definition, value)
        {
            TitleId = titleId;
            _villageId = villageId;
            _context = context;
            Hint = new BasicTooltipViewModel(Describe);
        }

        [DataSourceProperty] public bool CanNavigate => TitleId != null && HierarchyNavigation.AccessProblem() == null;
        [DataSourceProperty] public Color LinkColor => Color.ConvertStringToColor(TitleId == null ? "#EED4A9CC"
            : CanNavigate ? "#EAB153FF" : "#A69986FF");

        private string Describe()
        {
            if (TitleId == null || Campaign.Current == null) return _context ?? string.Empty;
            var reason = HierarchyNavigation.AccessProblem();
            if (reason == null && KingdomHierarchyTabVM.Destination(TitleId, out _) == null)
                reason = HierarchyNavigation.Unavailable;
            var action = reason ?? new TextObject("{=BC_Hierarchy_Link}Click to view this title in the realm hierarchy.");
            return string.IsNullOrEmpty(_context) ? action.ToString() : _context + "\n\n" + action;
        }

        public void ExecuteBeginTitleHint()
        {
            OnPropertyChangedWithValue(Color.ConvertStringToColor("#FFF2C4FF"), nameof(LinkColor));
            Hint.ExecuteBeginHint();
        }

        public void ExecuteEndTitleHint()
        {
            OnPropertyChangedWithValue(LinkColor, nameof(LinkColor));
            Hint.ExecuteEndHint();
        }

        public void ExecuteOpenTitle()
        {
            if (CanNavigate) HierarchyNavigation.Open(TitleId, _villageId);
        }
    }

    public static class HierarchyNavigation
    {
        // State keys let the base and naval screens share a route without retaining closed screens.
        private static readonly ConditionalWeakTable<KingdomState, Func<KingdomHierarchyTabVM>> Screens =
            new ConditionalWeakTable<KingdomState, Func<KingdomHierarchyTabVM>>();

        public static void Register(Func<KingdomHierarchyTabVM> select)
        {
            if (!(Game.Current?.GameStateManager?.ActiveState is KingdomState state)) return;
            Screens.Remove(state);
            Screens.Add(state, select);
        }

        private sealed class Request
        {
            internal Campaign Campaign;
            internal string Title, Village;
            internal bool Opening;
            internal int Frames;
        }

        private static Request _pending;
        internal static TextObject Unavailable => new TextObject("{=BC_Hierarchy_NoEntry}This title is not presently represented in any realm hierarchy.");
        private static TextObject Blocked => new TextObject("{=BC_Hierarchy_Blocked}The realm hierarchy cannot be opened at present.");

        internal static TextObject AccessProblem()
        {
            if (Clan.PlayerClan?.Kingdom == null)
                return new TextObject("{=BC_Hierarchy_JoinRealm}You must belong to a kingdom to consult the realm hierarchy.");
            var map = MapScreen.Instance;
            if (map?.EncyclopediaScreenManager == null || map.NavigationHandler == null
                || Hero.MainHero?.IsAlive != true || Campaign.Current?.SaveHandler?.IsSaving == true) return Blocked;
            if (map.NavigationHandler.IsNavigationLocked) return Blocked;
            if (Game.Current.GameStateManager.ActiveState is KingdomState state)
                return Screens.TryGetValue(state, out _) ? null : Blocked;
            if (ScreenManager.TopScreen is IChangeableScreen changes && changes.AnyUnsavedChanges()) return Blocked;
            var nav = map.NavigationHandler.GetElement("kingdom");
            // Vanilla disables the entire navigation bar while the encyclopedia covers the map.
            if (nav == null || (!(ScreenManager.TopScreen is MapScreen) && !nav.Permission.IsAuthorized)) return Blocked;
            return null;
        }

        private static void Report(TextObject reason) =>
            InformationManager.DisplayMessage(new InformationMessage(reason.ToString()));

        internal static void Open(string title, string village)
        {
            if (_pending != null || MapScreen.Instance?.EncyclopediaScreenManager?.IsEncyclopediaOpen != true) return;
            if (KingdomHierarchyTabVM.Destination(title, out _) == null) { Report(Unavailable); return; }
            _pending = new Request { Campaign = Campaign.Current, Title = title, Village = village };
            InformationManager.HideTooltip();
            MapScreen.Instance.EncyclopediaScreenManager.CloseEncyclopedia();
        }

        internal static void Tick()
        {
            var request = _pending;
            if (request == null) return;
            _pending = null;
            if (request.Campaign != Campaign.Current || Clan.PlayerClan?.Kingdom == null) return;
            try
            {
                var map = MapScreen.Instance;
                if (map?.EncyclopediaScreenManager == null || map.EncyclopediaScreenManager.IsEncyclopediaOpen) return;
                if (Game.Current.GameStateManager.ActiveState is KingdomState state)
                {
                    if (Screens.TryGetValue(state, out var select))
                    {
                        if (select()?.FocusTitle(request.Title, request.Village) != true) Report(Unavailable);
                        return;
                    }
                }
                else if (!request.Opening)
                {
                    var nav = map.NavigationHandler?.GetElement("kingdom");
                    if (nav == null || !nav.Permission.IsAuthorized) { Report(Blocked); return; }
                    request.Opening = true;
                    nav.OpenView();
                }
                // Never carry a failed request into a later manual opening.
                if (++request.Frames < 8) _pending = request;
                else Report(Blocked);
            }
            catch (Exception ex)
            {
                BellumCivileLogger.Log("Hierarchy link failed: " + ex);
                Report(Blocked);
            }
        }
    }
}
