using System.Xml;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.Prefabs2;
using Bannerlord.UIExtenderEx.ViewModels;
using BellumCivile.Behaviors;
using JetBrains.Annotations;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection.ClanManagement;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace BellumCivile.ViewModelMixin
{
    [ViewModelMixin("RefreshValues", true)]
    [UsedImplicitly]
    internal sealed class ClanHouseholdSuccessionMixin : BaseViewModelMixin<ClanManagementVM>
    {
        public ClanHouseholdSuccessionMixin(ClanManagementVM vm) : base(vm) => RefreshAction();

        [DataSourceProperty] public string RelinquishText => CrownAccessionBehavior.Instance?.WaitingBranch != null
            ? new TextObject("{=BC_Dynasty_ReviewChoice}Review Succession").ToString()
            : new TextObject("{=BC_Handover_Title}Relinquish Leadership").ToString();
        [DataSourceProperty] public bool CanRelinquish { get; private set; }
        [DataSourceProperty] public HintViewModel RelinquishHint { get; private set; }

        public override void OnRefresh() => RefreshAction();

        private void RefreshAction()
        {
            Hero hero = Hero.MainHero;
            if (hero == null || ViewModel == null) return;
            var behavior = CrownAccessionBehavior.Instance;
            var waiting = behavior?.WaitingBranch;
            TextObject block = waiting != null ? null : behavior?.RelinquishBlock(hero);
            CanRelinquish = behavior != null && block == null;
            RelinquishHint = new HintViewModel(waiting != null
                ? new TextObject("{=BC_Dynasty_ReviewHint}You await word from {HOUSE}. Reconsider which branch to follow.")
                    .SetTextVariable("HOUSE", waiting.Name)
                : block ?? new TextObject("{=BC_Handover_Hint}Step aside and continue as an adult heir of your blood."));
            ViewModel.OnPropertyChangedWithValue(CanRelinquish, nameof(CanRelinquish));
            ViewModel.OnPropertyChangedWithValue(RelinquishHint, nameof(RelinquishHint));
            ViewModel.OnPropertyChanged(nameof(RelinquishText));
        }

        [DataSourceMethod]
        public void ExecuteRelinquish()
        {
            var behavior = CrownAccessionBehavior.Instance;
            if (behavior?.WaitingBranch == null) behavior?.SelectHouseholdHeir(Hero.MainHero);
            else
            {
                behavior.ReviewDynasticChoice();
                RefreshAction();
            }
        }
    }

    // Add a sibling of the name panel. Neither the editable name nor the
    // selected member's action strip needs to be replaced or resized.
    [PrefabExtension("ClanScreen", "descendant::Widget[@Id='TopPanel']//Widget[Children/Widget/Children/ButtonWidget[@Command.Click='ExecuteChangeClanName']]")]
    [UsedImplicitly]
    internal sealed class ClanHouseholdSuccessionExtension : PrefabExtensionInsertPatch
    {
        public override InsertType Type => InsertType.Append;

        [PrefabExtensionXmlNode]
        [UsedImplicitly]
        public XmlDocument GetPrefabExtension()
        {
            var xml = new XmlDocument();
            xml.LoadXml(@"
                <Widget Id='BellumHouseholdLeadership' WidthSizePolicy='Fixed' SuggestedWidth='280'
                        HeightSizePolicy='Fixed' SuggestedHeight='70' HorizontalAlignment='Right'
                        VerticalAlignment='Top' MarginRight='290'>
                  <Children>
                    <ButtonWidget DoNotPassEventsToChildren='true' WidthSizePolicy='StretchToParent'
                        HeightSizePolicy='StretchToParent' Brush='Popup.Delete.Button' GamepadNavigationIndex='3'
                        IsEnabled='@CanRelinquish' Command.Click='ExecuteRelinquish'>
                      <Children>
                        <TextWidget WidthSizePolicy='StretchToParent' HeightSizePolicy='StretchToParent'
                            Brush='Popup.Button.Text' Brush.FontSize='23' Text='@RelinquishText' />
                      </Children>
                    </ButtonWidget>
                    <HintWidget DataSource='{RelinquishHint}' WidthSizePolicy='StretchToParent' HeightSizePolicy='StretchToParent'
                        Command.HoverBegin='ExecuteBeginHint' Command.HoverEnd='ExecuteEndHint' />
                  </Children>
                </Widget>");
            return xml;
        }
    }
}
