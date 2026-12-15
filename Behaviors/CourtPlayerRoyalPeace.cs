using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    public sealed partial class CourtAgendaBehavior
    {
        private InquiryElement RoyalPeaceAction(Kingdom realm)
        {
            var preview = RoyalExecutor?.GetRealmPreview(realm, Clan.PlayerClan);
            bool pending = HasPendingRoyalPeace(realm);
            var hint = pending && _royalPeaceCases.Exists(c => c.Realm == realm && !c.Closed && c.Agenda?.SessionDate.IsPast == true)
                ? RoyalPeaceWaiting()
                : pending ? new TextObject("{=BC_RoyalPeaceAlreadyAnnounced}A Royal Peace decree has already been announced.")
                : RoyalExecutor?.SettlementProgress(realm) ?? preview?.Hint ?? new TextObject("{=BC_RoyalPeace_ErrUnavailable}The realm's peace cannot be enforced right now.");
            return new InquiryElement(CourtRoyalPeaceRules.Kind, new TextObject("{=BC_RoyalPeace_Button}Enforce Peace").ToString(),
                null, !pending && preview?.IsEnabled == true, hint.ToString());
        }

        private static TextObject RoyalPeaceWaiting() => new TextObject("{=BC_RoyalPeaceWaiting}Royal Peace: The Crown awaits a lull in the fighting before recalling the feuding houses.");

        public void ShowPlayerRoyalPeace(Kingdom realm, Action refresh)
        {
            if (!CanUseCrownActions(realm) || HasPendingRoyalPeace(realm)) return;
            var preview = RoyalExecutor?.GetRealmPreview(realm, Clan.PlayerClan);
            if (preview?.IsEnabled != true) return;
            var ruler = realm.Leader;
            var description = new TextObject("{=BC_RealmPeaceConfirm}{DETAIL}\n\nFrom {DATE}, the Crown will recall each house as soon as fighting permits. The full cost is paid when the first dispute can be settled. Until then, a higher price or a change between war and peace will cancel the decree. No council vote is held.")
                .SetTextVariable("DETAIL", preview.Hint)
                .SetTextVariable("DATE", CampaignTime.Days((float)CourtRoyalPeaceRules.ExecutionDay(CampaignTime.Now.ToDays,
                    BellumCivileOptions.PoliticalDeliberationDays)).ToString());
            InformationManager.ShowInquiry(new InquiryData(new TextObject("{=BC_RoyalPeace_ConfirmTitle}Enforce Peace").ToString(),
                description.ToString(), true, true, new TextObject("{=BC_RoyalPeaceAnnounce}Announce Decree").ToString(),
                new TextObject("{=BC_UI_Cancel}Cancel").ToString(), () => {
                    if (!CanUseCrownActions(realm) || realm.Leader != ruler) return;
                    var current = RoyalExecutor?.GetRealmPreview(realm, Clan.PlayerClan);
                    string report = null;
                    if (current?.IsEnabled != true
                        || !CourtRoyalPeaceRules.QuoteStillValid(preview.Wartime, preview.InfluenceCost, current.Wartime, current.InfluenceCost)
                        || !TryScheduleRoyalPeace(realm, Clan.PlayerClan, out report))
                        BellumCivileNotifications.ShowPersonal(new TextObject("{=BC_CrownActionChanged}This undertaking can no longer proceed. Its conditions or cost have changed."), BellumNotificationColors.Warning);
                    refresh?.Invoke();
                }, null), true);
        }
    }
}
