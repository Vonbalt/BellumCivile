using System.Xml;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.Prefabs2;
using Bannerlord.UIExtenderEx.ViewModels;
using JetBrains.Annotations;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement.Decisions.ItemTypes;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace BellumCivile.ViewModelMixin
{
    [ViewModelMixin("RefreshValues", true)]
    [UsedImplicitly]
    internal sealed class CrownFiefDecreeMixin : BaseViewModelMixin<DecisionItemBaseVM>
    {
        public CrownFiefDecreeMixin(DecisionItemBaseVM vm) : base(vm) { }

        [DataSourceProperty] public bool ShowCrownDecree => CrownFiefDecree.Review(ViewModel) != null;
        [DataSourceProperty] public bool CanIssueCrownDecree => CrownFiefDecree.Review(ViewModel) is CrownFiefDecree offer
            && Clan.PlayerClan.Influence >= offer.Cost;
        [DataSourceProperty] public string CrownDecreeText => new TextObject("{=BC_Decree_Keep}Keep for the Crown").ToString();
        [DataSourceProperty] public HintViewModel CrownDecreeHint
        {
            get
            {
                var offer = CrownFiefDecree.Review(ViewModel);
                return new HintViewModel(offer == null ? TextObject.GetEmpty() :
                    new TextObject(Clan.PlayerClan.Influence >= offer.Cost
                        ? "{=BC_Decree_Hint}Spend {COST} influence to set aside the vote and keep this fief. The houses you overrule will resent it."
                        : "{=BC_Decree_Poor}You need {COST} influence to set aside the claims of the other houses.")
                    .SetTextVariable("COST", offer.Cost));
            }
        }

        [DataSourceMethod]
        public void ExecuteCrownDecree()
        {
            var offer = CrownFiefDecree.Review(ViewModel);
            if (offer == null || Clan.PlayerClan.Influence < offer.Cost || InformationManager.IsAnyInquiryActive()) return;
            var message = new TextObject("{=BC_Decree_Confirm}The court has not put your house forward for {FIEF}. Will you set aside its counsel and keep these lands for the Crown?\n\nThis will cost {COST} influence. Besides the jealousy of your vassals, each house whose vote you overrule will lose 5 relation with you.")
                .SetTextVariable("FIEF", offer.Decision.Settlement.Name).SetTextVariable("COST", offer.Cost).ToString();
            if (offer.LeadingHouse != null)
                message += "\n" + new TextObject("{=BC_Decree_Leader}As the court's first choice, {HOUSE} will lose a further 5 relation.")
                    .SetTextVariable("HOUSE", offer.LeadingHouse.Name);
            InformationManager.ShowInquiry(new InquiryData(CrownDecreeText, message, true, true,
                new TextObject("{=BC_Decree_Seal}Seal the decree").ToString(),
                new TextObject("{=BC_Decree_Return}Return to the vote").ToString(),
                () =>
                {
                    offer.Confirm(ViewModel);
                    ViewModel.OnPropertyChanged(nameof(ShowCrownDecree));
                }, null));
        }
    }

    [PrefabExtension("KingdomDecision", "descendant::ListPanel[Children/RichTextWidget[@Text='@InfluenceCostText']]")]
    [UsedImplicitly]
    internal sealed class CrownFiefDecreeExtension : PrefabExtensionInsertPatch
    {
        public override InsertType Type => InsertType.Append;

        [PrefabExtensionXmlNode]
        [UsedImplicitly]
        public XmlDocument GetPrefabExtension()
        {
            var xml = new XmlDocument();
            xml.LoadXml(@"
                <Widget Id='BellumCrownDecree' WidthSizePolicy='Fixed' SuggestedWidth='280'
                        HeightSizePolicy='Fixed' SuggestedHeight='40' HorizontalAlignment='Right'
                        VerticalAlignment='Bottom' MarginBottom='50' MarginRight='80' IsVisible='@ShowCrownDecree'>
                  <Children>
                    <ButtonWidget WidthSizePolicy='StretchToParent' HeightSizePolicy='StretchToParent'
                        DoNotPassEventsToChildren='true' Brush='Kingdom.Voter.DoneButton' UpdateChildrenStates='true'
                        IsEnabled='@CanIssueCrownDecree' Command.Click='ExecuteCrownDecree'>
                      <Children>
                        <TextWidget WidthSizePolicy='StretchToParent' HeightSizePolicy='StretchToParent'
                            HorizontalAlignment='Center' Brush='Kingdom.GeneralButtons.Text' Text='@CrownDecreeText' />
                      </Children>
                    </ButtonWidget>
                    <HintWidget DataSource='{CrownDecreeHint}' WidthSizePolicy='StretchToParent' HeightSizePolicy='StretchToParent'
                        Command.HoverBegin='ExecuteBeginHint' Command.HoverEnd='ExecuteEndHint' />
                  </Children>
                </Widget>");
            return xml;
        }
    }
}
