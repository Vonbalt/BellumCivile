using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    public sealed partial class CourtAgendaBehavior
    {
        // Tribunal rewards use the same consent as court grants, but are not motions:
        // no influence payment, faction approval, or second goodwill award.
        private List<CourtTitleGrantRecord> _tribunalOffers = new List<CourtTitleGrantRecord>();

        internal void OfferTribunalTitle(Kingdom realm, FeudalTitleRecord source, FeudalTitleRecord reward, Clan recipient)
        {
            if (TitleReserved(realm, reward.TitleId)) return;
            var offer = CourtTitleGrantObjectiveSource.Snapshot(realm, reward, recipient);
            offer.TribunalSourceTitleId = source.TitleId;
            _tribunalOffers.Add(offer);
        }

        internal void OfferTribunalFief(Kingdom realm, Settlement fief, Clan recipient)
        {
            var titles = CourtTitleGrantObjectiveSource.Titles;
            if (titles == null || !titles.TryGetBarony(fief, out var barony) || TitleReserved(realm, barony.TitleId)) return;
            _tribunalOffers.Add(new CourtTitleGrantRecord { Realm = realm, Grantor = realm.RulingClan, Ruler = realm.Leader,
                Recipient = recipient, Beneficiary = recipient.Leader, TribunalFief = fief, TitleId = barony.TitleId,
                OldLegal = barony.DeJureHolderClanId, OldPractical = barony.DeFactoHolderClanId });
        }

        private static bool ValidTribunalOffer(CourtTitleGrantRecord p)
        {
            if (!TitleOfferNeedsConsent(p) || !GrantIdentity(p) || p.Grantor == p.Recipient
                || p.Ruler.GetRelation(p.Beneficiary) < 0) return false;
            var titles = CourtTitleGrantObjectiveSource.Titles;
            var title = titles?.GetTitle(p.TitleId);
            if (title == null || title.DeJureHolderClanId != p.OldLegal || title.DeFactoHolderClanId != p.OldPractical) return false;
            if (p.TribunalFief != null)
                return FiefDeliberationBehavior.Current?.IsPendingRebelFiefReturn(p.TribunalFief) != true
                    && CourtClientGrantObjectiveSource.AvailableCrownFief(p.Realm, p.TribunalFief);

            return !string.IsNullOrEmpty(p.TribunalSourceTitleId)
                && titles.TribunalRewardTitles(p.Realm, titles.GetTitle(p.TribunalSourceTitleId)).Contains(title)
                && titles.CanReceiveTribunalReward(p.Grantor, p.Recipient, title, new TitleGrantHoldings(titles, title), p.ByPossession);
        }

        private bool ProcessTribunalRewardInquiry()
        {
            while (_tribunalOffers.Count > 0)
            {
                var p = _tribunalOffers[0];
                if (!ValidTribunalOffer(p)) { _tribunalOffers.RemoveAt(0); continue; }
                ShowTitleOffer(p, accept => AnswerTribunalReward(p, accept));
                return true;
            }
            return false;
        }

        private void AnswerTribunalReward(CourtTitleGrantRecord p, bool accept)
        {
            if (!_tribunalOffers.Remove(p)) return;
            if (ValidTribunalOffer(p))
            {
                if (!accept) { ApplyTitleRefusal(p); return; }
                var titles = CourtTitleGrantObjectiveSource.Titles;
                bool delivered = p.TribunalFief != null
                    ? titles.DeliverTribunalFief(p)
                    : titles.TryGrantTitleByRuler(p.Grantor, p.Recipient, titles.GetTitle(p.TitleId), false, out _, out _);
                if (delivered)
                {
                    BellumCivileNotifications.Show(TitleText(p, new TextObject("{=BC_TribunalRewardAccepted}{RULER} has bestowed {TITLE} upon {RECIPIENT} for their loyalty during the rebellion.")),
                        BellumNotificationColors.Land, primaryKingdom: p.Realm, primaryClan: p.Recipient);
                    return;
                }
            }
            BellumCivileNotifications.ShowPersonal(new TextObject("{=BC_TitleGrantOfferUnavailable}The Crown's offer is no longer before you. No reply was sent."), BellumNotificationColors.Warning);
        }
    }
}
