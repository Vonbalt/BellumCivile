using System;
using System.Xml;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.Prefabs2;
using Bannerlord.UIExtenderEx.ViewModels;
using BellumCivile.Behaviors;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.ViewModelCollection;
using TaleWorlds.CampaignSystem.ViewModelCollection.ClanManagement;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace BellumCivile.ViewModelMixin
{
    [ViewModelMixin("RefreshValues", true)]
    internal sealed class ClanMaritalResidenceMixin : BaseViewModelMixin<ClanLordItemVM>
    {
        private Settlement _seat;

        public ClanMaritalResidenceMixin(ClanLordItemVM vm) : base(vm) { RefreshOrder(); }
        public override void OnRefresh() => RefreshOrder();

        [DataSourceProperty] public bool ShowResidence { get; private set; }
        [DataSourceProperty] public bool CanSendToCourt { get; private set; }
        [DataSourceProperty] public HintViewModel ResidenceHint { get; private set; }

        private void RefreshOrder()
        {
            Hero member = ViewModel.GetHero();
            ShowResidence = MarriageAllianceBehavior.HasResidenceOption(member) && !member.IsTraveling;
            _seat = ShowResidence ? MarriageAllianceBehavior.MaritalSeat(member.Spouse.Clan) : null;
            TextObject hint = TextObject.GetEmpty();
            if (ShowResidence && _seat != null && member.CurrentSettlement == _seat && member.PartyBelongedTo == null)
            {
                ShowResidence = false;
                if (member.IsActive && !member.IsPrisoner && member.GovernorOf == null)
                    ViewModel.LocationText = new TextObject("{=BC_Residence_AtCourt}At {SPOUSE}'s court in {SEAT}")
                        .SetTextVariable("SPOUSE", member.Spouse.FirstName)
                        .SetTextVariable("SEAT", _seat.EncyclopediaLinkWithName).ToString();
            }
            CanSendToCourt = ShowResidence && CampaignUIHelper.GetMapScreenActionIsEnabledWithReason(out hint)
                && (hint = MarriageAllianceBehavior.ResidenceBlock(member, _seat)) == null;
            if (CanSendToCourt)
                hint = new TextObject("{=BC_Residence_Hint}Send {MEMBER} to stay with {SPOUSE} at {SEAT}. You may recall them after their arrival.")
                    .SetTextVariable("MEMBER", member.FirstName).SetTextVariable("SPOUSE", member.Spouse.Name)
                    .SetTextVariable("SEAT", _seat.Name);
            ResidenceHint = new HintViewModel(hint ?? TextObject.GetEmpty());
            ViewModel.OnPropertyChangedWithValue(ShowResidence, nameof(ShowResidence));
            ViewModel.OnPropertyChangedWithValue(CanSendToCourt, nameof(CanSendToCourt));
            ViewModel.OnPropertyChangedWithValue(ResidenceHint, nameof(ResidenceHint));
        }

        [DataSourceMethod]
        public void ExecuteResidence()
        {
            RefreshOrder();
            if (!CanSendToCourt) return;
            var member = ViewModel.GetHero();
            var seat = _seat;
            int hours = (int)Math.Ceiling(Campaign.Current.Models.DelayedTeleportationModel
                .GetTeleportationDelayAsHours(member, seat.Party).ResultNumber);
            var text = new TextObject("{=BC_Residence_Confirm}Send {MEMBER} to stay with {SPOUSE} at {SEAT}? The journey will take {TIME}. {MEMBER} will remain a member of your house.")
                .SetTextVariable("MEMBER", member.FirstName).SetTextVariable("SPOUSE", member.Spouse.Name)
                .SetTextVariable("SEAT", seat.Name).SetTextVariable("TIME", CampaignUIHelper.GetHoursAndDaysTextFromHourValue(hours));
            InformationManager.ShowInquiry(new InquiryData(new TextObject("{=BC_Residence_Title}Send to Spouse's Court").ToString(),
                text.ToString(), true, true, GameTexts.FindText("str_yes").ToString(), GameTexts.FindText("str_no").ToString(),
                () =>
                {
                    if (ViewModel.GetHero() != member || !CampaignUIHelper.GetMapScreenActionIsEnabledWithReason(out _)) return;
                    MarriageAllianceBehavior.Instance?.SendToCourt(member, seat);
                    ViewModel.RefreshValues();
                }, null));
        }
    }

    [PrefabExtension("ClanMembers", "descendant::Widget[@Id='TalkToHeroButton']")]
    internal sealed class ClanResidenceButton : PrefabExtensionInsertPatch
    {
        public override InsertType Type => InsertType.Append;

        [PrefabExtensionXmlNode]
        public XmlDocument GetPrefabExtension()
        {
            var xml = new XmlDocument();
            xml.LoadXml(@"
                <Widget Id='SpouseCourt' WidthSizePolicy='Fixed' HeightSizePolicy='Fixed' SuggestedWidth='50' SuggestedHeight='50'
                        VerticalAlignment='Center' MarginLeft='10' IsVisible='@ShowResidence'>
                  <Children>
                    <HintWidget DataSource='{ResidenceHint}' WidthSizePolicy='StretchToParent' HeightSizePolicy='StretchToParent'
                        IsHidden='@CanSendToCourt' Command.HoverBegin='ExecuteBeginHint' Command.HoverEnd='ExecuteEndHint' />
                    <ButtonWidget WidthSizePolicy='StretchToParent' HeightSizePolicy='StretchToParent' Command.Click='ExecuteResidence'
                            IsEnabled='@CanSendToCourt' DoNotPassEventsToChildren='true' UpdateChildrenStates='true' GamepadNavigationIndex='1'>
                      <Children>
                        <Widget Sprite='Clan\moving_icon' Color='#D7B27AFF' WidthSizePolicy='StretchToParent' HeightSizePolicy='StretchToParent' />
                        <HintWidget DataSource='{ResidenceHint}' WidthSizePolicy='StretchToParent' HeightSizePolicy='StretchToParent'
                            Command.HoverBegin='ExecuteBeginHint' Command.HoverEnd='ExecuteEndHint' />
                      </Children>
                    </ButtonWidget>
                  </Children>
                </Widget>");
            return xml;
        }
    }
}
