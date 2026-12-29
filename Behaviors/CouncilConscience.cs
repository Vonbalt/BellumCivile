using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    public sealed partial class CouncilIncidentBehavior
    {
        private Hero _guest;
        private string _guestFaith, _crownFaith;

        // A special audience, not a fourth generic Spread the Faith assignment modifier.
        private static readonly CouncilIncidentDefinition Conscience = new CouncilIncidentDefinition(
            "chaplain_conscience", Chaplaincy.Spread, Chaplaincy.Seat,
            IncidentsCampaignBehaviour.IncidentType.FiefManagement, 1f,
            c => new TextObject("{=BC_ConscienceTitle}A Question of Conscience"),
            c => c.IncidentBehavior.Audience(c),
            c => c.IncidentBehavior.InvitationOptions(c));

        private static bool AtCourt(Kingdom realm, Clan chaplain, Hero guest) =>
            guest != null && guest.IsActive && !guest.IsChild && !guest.IsPrisoner &&
            guest.Clan?.Leader == guest && guest.Clan.Kingdom == realm &&
            guest.Clan != realm.RulingClan && guest.Clan != chaplain &&
            CourtMembershipEligibility.CanBelong(guest.Clan, realm) &&
            RegencyBehavior.Instance?.TryGetRegency(guest.Clan, out _) != true;

        private bool FindGuest(Kingdom realm, PrivyCouncilBehavior council)
        {
            var api = PoliticalContextBehavior.Invitations;
            var chaplain = council.GetOfficeHolder(realm, Chaplaincy.Seat);
            if (api == null || !Chaplaincy.Enabled || realm.Clans.Count == 0 ||
                Chaplaincy.Qualified(realm, chaplain) != true) return false;

            string faith = PoliticalContextBehavior.Faith(realm.RulingClan.Leader);
            int first = MBRandom.RandomInt(realm.Clans.Count);
            for (int i = 0; i < Math.Min(realm.Clans.Count, 12); i++)
            {
                var guest = realm.Clans[(first + i) % realm.Clans.Count].Leader;
                if (!AtCourt(realm, chaplain, guest)) continue;
                string from = PoliticalContextBehavior.Faith(guest);
                if (string.IsNullOrEmpty(from) || from == faith || !api.CanInvite(guest.StringId, faith)) continue;
                _guest = guest;
                _guestFaith = from;
                _crownFaith = faith;
                return true;
            }
            return false;
        }

        private TextObject Audience(CouncilIncidentContext context)
        {
            var divinity = PoliticalContextBehavior.Divinity(context.Holder.Leader, _crownFaith);
            var question = divinity == null
                ? new TextObject("{=BC_ConscienceQuery}what it means to keep our faith")
                : new TextObject("{=BC_ConsciencePrayer}how we pray to {DIVINITY}").SetTextVariable("DIVINITY", divinity);
            return new TextObject("{=BC_ConsciencePetition}After supper your Chaplain, {CHAPLAIN}, draws you aside.\n\n\"{GUEST} stayed behind when the others left and asked me {QUESTION}. With your blessing I shall invite our guest to hear the preachers in private. Let no one at court mistake an honest question for a pledge.\"")
                .SetTextVariable("CHAPLAIN", context.Holder.Leader.Name).SetTextVariable("GUEST", _guest.Name)
                .SetTextVariable("QUESTION", question);
        }

        private bool CanHear(CouncilIncidentContext context, CalradiaPolitics api) =>
            context != null && api != null && Chaplaincy.Enabled && AtCourt(context.Kingdom, context.Holder, _guest)
            && Chaplaincy.Qualified(context.Kingdom, context.Holder) == true
            && api.StillFollows(context.Kingdom.RulingClan.Leader.StringId, _crownFaith)
            && api.StillFollows(context.Holder.Leader.StringId, _crownFaith)
            && api.StillFollows(_guest.StringId, _guestFaith);

        private List<CouncilIncidentOptionDefinition> InvitationOptions(CouncilIncidentContext context)
        {
            var options = new List<CouncilIncidentOptionDefinition>();
            var api = PoliticalContextBehavior.Invitations;
            if (!CanHear(context, api) || !api.CanInvite(_guest.StringId, _crownFaith)) return options;
            Hero guest = _guest;
            int serial = _incidentSerial;
            bool answered = false;
            List<TextObject> Answer(bool invite)
            {
                if (answered || serial != _incidentSerial || _pendingEventId != Conscience.Id || _guest != guest)
                    return new List<TextObject>();
                answered = true;
                if (!invite) return new List<TextObject> { new TextObject("{=BC_ConscienceLeave}Your Chaplain agrees to let the matter rest.") };
                var current = PoliticalContextBehavior.Invitations;
                var outcome = CanHear(ResolvePendingContext(), current)
                    ? current.Invite(guest.StringId, _guestFaith, _crownFaith,
                        new TextObject("{=BC_ConscienceReason}after a private audience with the Chaplain").ToString())
                    : InvitationResult.Unavailable;
                return new List<TextObject> { new TextObject(outcome == InvitationResult.Converted
                    ? "{=BC_ConscienceAccepted}After hearing the preachers, {GUEST} has embraced your faith."
                    : outcome == InvitationResult.Declined
                        ? "{=BC_ConscienceDeclined}{GUEST} listened with courtesy but chose to keep the old faith."
                        : "{=BC_ConscienceAbsent}The opportunity for a private audience with {GUEST} has passed.")
                    .SetTextVariable("GUEST", guest.Name) };
            }
            options.Add(new CouncilIncidentOptionDefinition(new TextObject("{=BC_ConscienceInvite}Invite {GUEST}. Ask for no oath.")
                .SetTextVariable("GUEST", guest.Name), "{=BC_ConscienceInviteHint}Your guest may freely embrace your faith or decline.", c => Answer(true)));
            options.Add(new CouncilIncidentOptionDefinition(new TextObject("{=BC_ConsciencePass}Leave such matters to the conscience of each house."),
                "{=BC_ConsciencePassHint}No invitation will be sent.", c => Answer(false)));
            return options;
        }
    }
}
