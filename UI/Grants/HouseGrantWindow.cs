using System;
using System.Collections.Generic;
using System.Linq;
using BellumCivile.Behaviors;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.ImageIdentifiers;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Engine;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.ScreenSystem;

namespace BellumCivile.UI.Grants
{
    // Only the active overlay owns focus. The underlying Kingdom or conversation
    // screen owns its own sprite resources and must survive cancellation.
    internal sealed class HouseGrantWindow
    {
        private static HouseGrantWindow _open;
        private GauntletLayer _layer;
        private GauntletMovieIdentifier _movie;
        private HouseGrantVM _view;
        private ScreenBase _screen;
        private Action<bool> _done;
        private CampaignTimeControlMode _speed;

        internal static bool Show(FeudalTitleRecord title, Hero relative, FeudalTitleType rank, Action<bool> done, Settlement village = null)
        {
            if (_open != null || ScreenManager.TopScreen == null || Campaign.Current == null) return false;
            var window = new HouseGrantWindow { _screen = ScreenManager.TopScreen, _done = done,
                _speed = Campaign.Current.TimeControlMode };
            _open = window;
            try
            {
                window._view = new HouseGrantVM(title, relative, rank, window.Close, village);
                window._layer = new GauntletLayer("BellumGrantLayer", 240);
                window._layer.InputRestrictions.SetInputRestrictions();
                window._layer.Input.RegisterHotKeyCategory(HotKeyManager.GetCategory("GenericCampaignPanelsGameKeyCategory"));
                window._layer.IsFocusLayer = true;
                window._screen.AddLayer(window._layer);
                ScreenManager.TrySetFocus(window._layer);
                UIResourceManager.LoadSpriteCategory("ui_barter");
                UIResourceManager.LoadSpriteCategory("ui_kingdom");
                UIResourceManager.LoadSpriteCategory("ui_encyclopedia");
                window._movie = window._layer.LoadMovie("BellumHouseGrant", window._view);
                Campaign.Current.SetTimeSpeed(0);
                return true;
            }
            catch (Exception ex)
            {
                BellumCivileLogger.Log("Grant overlay failed to open: " + ex);
                window.Dispose();
                return false;
            }
        }

        internal static void Tick()
        {
            if (_open == null) return;
            if (_open._screen != ScreenManager.TopScreen) { _open.Dispose(); return; }
            if (_open._layer.Input.IsHotKeyReleased("Exit")) _open.Close(null);
        }

        internal static void Reset() => _open?.Dispose();

        private void Dispose()
        {
            _open = null;
            _view?.CloseHints();
            if (_movie != null) _layer.ReleaseMovie(_movie);
            if (_layer != null) _screen.RemoveLayer(_layer);
            if (Campaign.Current != null) Campaign.Current.TimeControlMode = _speed;
        }

        private void Close(FeudalGrantPlan plan, Hero holder = null)
        {
            if (_open != this) return;
            Dispose();
            if (holder != null)
            {
                var service = LordshipBehavior.Instance;
                TextObject reason = null;
                bool granted = service?.Ready == true && service.TryGrantFromPlayerHouse(_view.Village, holder, out reason);
                if (!granted) BellumCivileNotifications.ShowPersonal(reason ?? LordshipBehavior.Text(
                    "BC_Lordship_Changed", "This grant is no longer available."), BellumNotificationColors.Warning);
                _done(granted);
                return;
            }
            if (plan == null) { _done(false); return; }
            void Deliver(string name)
            {
                bool success = false;
                try
                {
                    success = Campaign.Current.GetCampaignBehavior<PartitionSuccessionBehavior>()
                        .TryGrant(plan, name, out var reason);
                    if (!success) BellumCivileNotifications.ShowPersonal(reason, BellumNotificationColors.Warning);
                }
                catch (Exception ex) { BellumCivileLogger.Log("Grant failed: " + ex); }
                finally { _done(success); }
            }
            if (plan.Audience == GrantAudience.Retainers)
                InformationManager.ShowTextInquiry(new TextInquiryData(
                    new TextObject("{=BC_Grant_HouseName}Name the new house of {HERO}").SetTextVariable("HERO", plan.Recipient.Name).ToString(),
                    string.Empty, true, true, GameTexts.FindText("str_done").ToString(), GameTexts.FindText("str_cancel").ToString(),
                    Deliver, () => _done(false), false, FactionHelper.IsClanNameApplicable));
            else Deliver(null);
        }
    }

    public sealed class GrantChoiceVM : ViewModel
    {
        private readonly Action<GrantChoiceVM> _choose;
        private BasicTooltipViewModel _hint;
        private bool _selected;
        internal readonly Hero Hero;
        internal readonly FeudalTitleRecord Title;
        internal GrantChoiceVM(Hero hero, FeudalTitleRecord title, string label, Action<GrantChoiceVM> choose)
        {
            Hero = hero;
            Title = title;
            Label = label ?? string.Empty;
            _choose = choose;
            ShowPortrait = label == null;
            if (!ShowPortrait) return;
            ShowBabyPortrait = PortraitAppearance.NeedsBabyPortrait(hero);
            if (!ShowBabyPortrait && hero.CharacterObject != null)
                Portrait = new CharacterImageIdentifierVM(PortraitAppearance.Create(hero.CharacterObject));
            if (hero.Clan?.Banner != null)
                BannerVisual = new BannerImageIdentifierVM(hero.Clan.Banner, true);
        }
        [DataSourceProperty] public bool ShowPortrait { get; }
        [DataSourceProperty] public bool ShowTitle => !ShowPortrait;
        [DataSourceProperty] public int RowHeight => ShowPortrait ? 90 : 56;
        [DataSourceProperty] public bool ShowBabyPortrait { get; }
        [DataSourceProperty] public CharacterImageIdentifierVM Portrait { get; }
        [DataSourceProperty] public BannerImageIdentifierVM BannerVisual { get; }
        [DataSourceProperty] public string Label { get; }
        [DataSourceProperty] public bool Selected
        {
            get => _selected;
            set { _selected = value; OnPropertyChangedWithValue(value, nameof(Selected)); }
        }
        public void ExecuteChoose() => _choose(this);

        public void ExecuteBeginHint()
        {
            if (!ShowPortrait || _hint != null) return;
            var rows = RecipientHint(Hero);
            _hint = new BasicTooltipViewModel(() => rows);
            _hint.ExecuteBeginHint();
        }

        public void ExecuteEndHint()
        {
            _hint?.ExecuteEndHint();
            _hint = null;
        }

        private static List<TooltipProperty> RecipientHint(Hero hero)
        {
            const int limit = 5;
            var rows = new List<TooltipProperty>
            {
                new TooltipProperty(hero.Name.ToString(), string.Empty, 0, false, TooltipProperty.TooltipPropertyFlags.Title),
                new TooltipProperty(new TextObject("{=BC_SuccessionLine_Age}Age").ToString(), ((int)hero.Age).ToString(), 0),
                new TooltipProperty(new TextObject("{=BC_UI_DefaultClan}Clan").ToString(), hero.Clan?.Name?.ToString() ?? string.Empty, 0),
                new TooltipProperty(new TextObject("{=BC_Grant_RelationLabel}Relation").ToString(),
                    hero.GetRelation(Hero.MainHero).ToString("+0;-0;0"), 0)
            };
            // Only the lawful head holds the house's titles. Personal village grants are separate.
            var head = RegencyBehavior.Instance?.GetLegalClanHead(hero.Clan) ?? hero.Clan?.Leader;
            var titles = hero == head ? FeudalTitleDisplayHelper.GetOrderedHeldTitles(hero.Clan) : null;
            var village = LordshipBehavior.Instance?.GetGrant(hero)?.Village;
            int count = (titles?.Count ?? 0) + (village == null ? 0 : 1);
            string heading = new TextObject("{=BC_HeroTitles_Header}Titles").ToString();
            if (count == 0)
                rows.Add(new TooltipProperty(heading, new TextObject("{=BC_Grant_None}None").ToString(), 0));
            else
            {
                rows.Add(new TooltipProperty(string.Empty, string.Empty, 0, false, TooltipProperty.TooltipPropertyFlags.DefaultSeperator));
                rows.Add(new TooltipProperty(heading, string.Empty, 0, false, TooltipProperty.TooltipPropertyFlags.Title));
                void AddTitle(string name) => rows.Add(new TooltipProperty(string.Empty, name, 0, false, TooltipProperty.TooltipPropertyFlags.MultiLine));
                if (titles != null)
                    foreach (var title in titles.Take(limit))
                    {
                        var name = FeudalTitleDisplayHelper.FormatTitleName(title, hero.Clan);
                        var status = FeudalTitleDisplayHelper.GetHeldTitleStatus(hero.Clan, title);
                        AddTitle(string.IsNullOrWhiteSpace(status) ? name : $"{name} ({status})");
                    }
                if (village != null && count <= limit) AddTitle(LordshipBehavior.Name(village).ToString());
                if (count > limit)
                    AddTitle(new TextObject("{=BC_Grant_Remaining}And {COUNT} more").SetTextVariable("COUNT", count - limit).ToString());
            }
            return rows;
        }
    }

    public sealed class HouseGrantVM : ViewModel
    {
        private readonly FeudalTitleRecord _title;
        private readonly Hero _relative;
        private readonly FeudalTitleType _rank;
        private readonly Action<FeudalGrantPlan, Hero> _close;
        internal readonly Settlement Village;
        private readonly int _income;
        private TextObject _villageBlock;
        private GrantAudience _audience;
        private GrantChoiceVM _choice;
        private FeudalGrantPlan _plan;
        private bool _include;

        internal HouseGrantVM(FeudalTitleRecord title, Hero relative, FeudalTitleType rank,
            Action<FeudalGrantPlan, Hero> close, Settlement village)
        {
            _title = title;
            _relative = relative;
            _rank = rank;
            _close = close;
            Village = village;
            if (village != null)
                _income = LordshipBehavior.EffectiveVillageIncome(Clan.PlayerClan, village, Campaign.Current.Models.ClanFinanceModel,
                    LordshipHapIncome.Preview(Clan.PlayerClan));
            SelectTab(relative == null && Candidates(GrantAudience.Vassals).Any() ? GrantAudience.Vassals
                : village != null && !Candidates(GrantAudience.Family).Any() ? GrantAudience.Retainers : GrantAudience.Family);
        }

        private IEnumerable<Hero> Candidates(GrantAudience audience) => Village != null
            ? LordshipBehavior.VillageRecipients(audience) : FeudalGrantPlan.Candidates(audience);

        [DataSourceProperty] public string Heading => _title != null || Village != null
            ? new TextObject("{=BC_Grant_Heading}Grant the {TITLE}{NEWLINE}to")
                .SetTextVariable("TITLE", Village != null ? LordshipBehavior.Name(Village).ToString() : FeudalGrantPlan.Name(_title))
                .SetTextVariable("NEWLINE", "\n").ToString()
            : new TextObject("{=BC_Grant_ToRelative}Grant a title to {HERO}").SetTextVariable("HERO", _relative.Name).ToString();
        [DataSourceProperty] public int PickerWidth => ShowTabs ? 166 : 282;
        [DataSourceProperty] public int BodyTop => ShowTabs ? 132 : 88;
        [DataSourceProperty] public string VassalsText => new TextObject("{=BC_Grant_Vassals}Vassals").ToString();
        [DataSourceProperty] public string FamilyText => new TextObject("{=BC_Grant_Family}Family").ToString();
        [DataSourceProperty] public string RetainersText => new TextObject("{=BC_Grant_Retainers}Retainers").ToString();
        [DataSourceProperty] public string IncludeText => new TextObject("{=BC_Grant_IncludeLabel}Include subordinate titles and holdings").ToString();
        [DataSourceProperty] public string ConfirmText => new TextObject("{=BC_Hierarchy_ActionGrant}Grant").ToString();
        [DataSourceProperty] public string CancelText => new TextObject("{=BC_UI_Cancel}Cancel").ToString();
        [DataSourceProperty] public bool ShowTabs => _relative == null;
        [DataSourceProperty] public bool Vassals => _audience == GrantAudience.Vassals;
        [DataSourceProperty] public bool Family => _audience == GrantAudience.Family;
        [DataSourceProperty] public bool Retainers => _audience == GrantAudience.Retainers;
        [DataSourceProperty] public bool CanBundle => Village == null && (_title?.TitleType ?? _rank) > FeudalTitleType.Barony;
        [DataSourceProperty] public MBBindingList<GrantChoiceVM> Choices { get; } = new MBBindingList<GrantChoiceVM>();
        [DataSourceProperty] public bool Include => _include;
        [DataSourceProperty] public bool Disabled => Village != null ? _choice == null || _villageBlock != null : _plan == null || _plan.Block != null;
        [DataSourceProperty] public string Reason => (_villageBlock ?? _plan?.Block)?.ToString() ?? (_choice == null
            ? new TextObject("{=BC_Grant_Empty}There is no one here to receive this grant.").ToString() : string.Empty);
        [DataSourceProperty] public string Influence => _plan?.Influence.ToString() ?? string.Empty;
        [DataSourceProperty] public bool HasCost => _plan != null;
        [DataSourceProperty] public string Gold => _plan?.Gold.ToString("N0") ?? string.Empty;

        public void ExecuteCancel() => _close(null, null);
        public void ExecuteConfirm() { if (!Disabled) _close(_plan, Village == null ? null : _choice.Hero); }
        public void ExecuteVassals() { if (!Vassals) SelectTab(GrantAudience.Vassals); }
        public void ExecuteFamily() { if (!Family) SelectTab(GrantAudience.Family); }
        public void ExecuteRetainers() { if (!Retainers) SelectTab(GrantAudience.Retainers); }
        public void ExecuteToggle() { _include = !_include; RefreshTerms(); }

        internal void CloseHints()
        {
            foreach (var choice in Choices) choice.ExecuteEndHint();
        }

        private void SelectTab(GrantAudience audience)
        {
            CloseHints();
            _audience = audience;
            _include = CanBundle && !Vassals;
            Choices.Clear();
            if (ShowTabs)
            {
                foreach (var h in Candidates(audience).OrderBy(h => h.Name.ToString()))
                    Choices.Add(new GrantChoiceVM(h, _title, null, Choose));
            }
            else
                foreach (var title in PartitionSuccessionBehavior.GrantableRank(_rank).OrderBy(FeudalGrantPlan.Name))
                    Choices.Add(new GrantChoiceVM(_relative, title, FeudalGrantPlan.Name(title), Choose));
            OnPropertyChanged(nameof(Vassals));
            OnPropertyChanged(nameof(Family));
            OnPropertyChanged(nameof(Retainers));
            Choose(Choices.FirstOrDefault());
        }

        private void Choose(GrantChoiceVM choice)
        {
            _choice = choice;
            foreach (var item in Choices) item.Selected = item == choice;
            RefreshTerms();
        }

        private void RefreshTerms()
        {
            _villageBlock = null;
            if (Village != null && _choice != null)
                LordshipBehavior.Instance.CanGrantFromPlayerHouse(Village, _choice.Hero, out _villageBlock);
            _plan = _choice == null || Village != null ? null : new FeudalGrantPlan(_choice.Title, _choice.Hero, _audience, _include);
            OnPropertyChanged(nameof(Include));
            OnPropertyChanged(nameof(Disabled));
            OnPropertyChanged(nameof(Reason));
            OnPropertyChanged(nameof(Influence));
            OnPropertyChanged(nameof(Gold));
            OnPropertyChanged(nameof(HasCost));
            OnPropertyChanged(nameof(Terms));
            OnPropertyChanged(nameof(RelationText));
        }

        [DataSourceProperty]
        public string RelationText
        {
            get
            {
                if (Village == null && (_plan == null || _plan.Relation <= 0)) return string.Empty;
                var beneficiary = Village != null ? _choice?.Hero : _plan.RoyalGrant ? _plan.Destination?.Leader : _plan.Recipient;
                if (beneficiary == null) return string.Empty;
                bool tracked = Campaign.Current.GetCampaignBehavior<DynamicRelationBehavior>()
                    ?.ManagesPair(Village == null ? _plan.Donor : Clan.PlayerClan.Leader, beneficiary) == true;
                if (Village != null) return RelationPreview(beneficiary.Name, 10, tracked,
                    BellumCivileOptions.RelationMemoryDurationMultiplier, "lordship_granted", 5f);
                return FormatRelation(beneficiary.Name, _plan.Relation, Retainers, tracked,
                    BellumCivileOptions.RelationMemoryDurationMultiplier);
            }
        }

        internal static string FormatRelation(TextObject hero, int gain, bool retainer, bool tracked, float durationScale)
        {
            var memory = FeudalTitlePlayerActionService.GrantMemory(retainer);
            return RelationPreview(hero, gain, tracked, durationScale, memory.Source, memory.Years);
        }

        private static string RelationPreview(TextObject hero, int gain, bool tracked, float durationScale, string source, float years)
        {
            var text = tracked
                ? new TextObject("{=BC_Grant_RelationMemory}{HERO} would gain {GAIN} relation with you for {YEARS} years ({MEMORY}).")
                : new TextObject("{=BC_Grant_Relation}{HERO} would gain {GAIN} relation with you.");
            text.SetTextVariable("HERO", hero);
            text.SetTextVariable("GAIN", $"<a style=\"IncreaseStyle\">+{gain}</a>");
            if (tracked)
            {
                text.SetTextVariable("YEARS", (years * durationScale).ToString("0.##"));
                text.SetTextVariable("MEMORY", RelationMemorySources.GetDisplayText(source, null));
            }
            return text.ToString();
        }

        private static string RecipientName(Hero hero)
        {
            if (hero.Father != Hero.MainHero && hero.Mother != Hero.MainHero) return hero.Name.ToString();
            int place = Hero.MainHero.Children.Where(h => h.IsFemale == hero.IsFemale)
                .OrderByDescending(h => h.Age).ToList().IndexOf(hero);
            string label = hero.IsFemale
                ? (place == 0 ? "{=BC_Grant_EldestDaughter}{HERO}, your eldest daughter" : place == 1
                    ? "{=BC_Grant_SecondDaughter}{HERO}, your second daughter" : "{=BC_Grant_Daughter}{HERO}, your daughter")
                : (place == 0 ? "{=BC_Grant_EldestSon}{HERO}, your eldest son" : place == 1
                    ? "{=BC_Grant_SecondSon}{HERO}, your second son" : "{=BC_Grant_Son}{HERO}, your son");
            return new TextObject(label).SetTextVariable("HERO", hero.Name).ToString();
        }

        [DataSourceProperty]
        public string Terms
        {
            get
            {
                if (Village != null && _choice != null)
                {
                    var provision = Vassals
                        ? new TextObject("{=BC_Estate_Vassal}The revenues of {VILLAGE}, now some {INCOME} denars a day, will support the holder's house.")
                        : new TextObject("{=BC_Estate_Household}The holder will collect the revenues of {VILLAGE}, now some {INCOME} denars a day.");
                    var linesOfGrant = new List<string>
                    {
                        new TextObject("{=BC_Grant_Preview}You will grant the {TITLE} to {HERO}.")
                            .SetTextVariable("TITLE", LordshipBehavior.Name(Village)).SetTextVariable("HERO", RecipientName(_choice.Hero)).ToString(),
                        provision.SetTextVariable("VILLAGE", Village.Name).SetTextVariable("INCOME", _income).ToString(),
                        new TextObject("{=BC_Estate_Tenure}This grant is not hereditary. You may revoke it at will, at a cost of 15 relation with the holder.").ToString()
                    };
                    if (Family) linesOfGrant.Add(new TextObject("{=BC_Estate_Kin}This grant will not count against any future inheritance.").ToString());
                    if (Retainers) linesOfGrant.Add(new TextObject("{=BC_Estate_Service}Your retainer may now command a party or govern a settlement in your name.").ToString());
                    return string.Join("\n\n", linesOfGrant);
                }
                if (_plan == null) return string.Empty;
                var p = _plan;
                var lines = new List<string> { new TextObject("{=BC_Grant_Preview}You will grant the {TITLE} to {HERO}.")
                    .SetTextVariable("TITLE", FeudalGrantPlan.Name(p.Root)).SetTextVariable("HERO", RecipientName(p.Recipient)).ToString() };
                foreach (var fief in p.Fiefs)
                    foreach (var village in fief.BoundVillages)
                    {
                        var grant = LordshipBehavior.Instance?.GetGrant(village.Settlement);
                        if (grant?.IsMarriageSettlement == true)
                            lines.Add(new TextObject("{=BC_Estate_Follows}The revenues of {VILLAGE} will remain with {HERO} for life.")
                                .SetTextVariable("VILLAGE", village.Name).SetTextVariable("HERO", grant.Holder.Name).ToString());
                    }
                if (p.Titles.Count > 1)
                {
                    lines.Add(new TextObject("{=BC_Grant_Included}These lands and titles will go with it:").ToString());
                    lines.Add(string.Join("\n", p.Titles.Skip(1).Select(t => FeudalGrantPlan.Name(t))));
                }
                if (p.Destination == null)
                    lines.Add(new TextObject(Retainers
                        ? "{=BC_Grant_Founding}Your retainer will be raised to the nobility and found a new house."
                        : p.Recipient.Age < SuccessionLawHelper.GetAgeOfMajority()
                            ? "{=BC_Grant_Ward}A regent will govern the new house until its head comes of age."
                            : "{=BC_Grant_Cadet}A new branch of your house will be established.").ToString());
                if (p.Independent)
                    lines.Add(new TextObject("{=BC_Grant_Independent}This house will leave your realm and rule in its own right.").ToString());
                else if (p.Peer && p.IsHeir)
                    lines.Add(new TextObject("{=BC_Grant_Equal}The two houses will stand as peers within the realm.").ToString());
                if (Family && p.IsHeir)
                    lines.Add(new TextObject("{=BC_Grant_Advance}These lands will count towards your heir's share of the family estate.").ToString());
                if (p.Root.DeJureHolderClanId != p.Source.StringId)
                    lines.Add(new TextObject("{=BC_Grant_Possession}Only possession will pass. The lawful claim to the title remains with its holder.").ToString());
                else if (p.Root.DeFactoHolderClanId != p.Source.StringId)
                    lines.Add(new TextObject("{=BC_Grant_Legal}Only the lawful title will pass. Possession will not change hands.").ToString());
                return string.Join("\n\n", lines);
            }
        }
    }
}
