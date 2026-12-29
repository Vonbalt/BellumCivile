using System;
using System.Globalization;
using TaleWorlds.CampaignSystem;

namespace BellumCivile
{
    internal enum InvitationResult { Unavailable, Declined, Converted }

    internal sealed partial class CalradiaPolitics
    {
        private readonly Func<string, string[]> _invocation;
        private readonly Func<string, string, string, string> _canConvert;
        private readonly Func<string, string, string, string, string> _convert;
        internal bool HasInvitations => HasFaith && _canConvert != null && _convert != null;

        internal string Divinity(string hero, string requiredFaith = null)
        {
            if (!HasFaith || _invocation == null || string.IsNullOrEmpty(hero)) return null;
            try
            {
                var words = _invocation(hero);
                return words?.Length >= 3 && !string.IsNullOrEmpty(words[0]) &&
                    (requiredFaith == null || words[0] == requiredFaith) && !string.IsNullOrWhiteSpace(words[2])
                    ? words[2] : null;
            }
            catch (Exception ex) { Warn("Invocation", ex); return null; }
        }

        // Invitations may survive a save. Check the actual faith, not the hourly relation cache.
        internal bool StillFollows(string id, string faith)
        {
            if (!HasFaith || string.IsNullOrEmpty(id) || string.IsNullOrEmpty(faith)) return false;
            try { return _faith(id) == faith; }
            catch (Exception ex) { Warn("Court faith", ex); return false; }
        }

        internal bool CanInvite(string id, string faith)
        {
            if (!HasInvitations || string.IsNullOrEmpty(id) || string.IsNullOrEmpty(faith)) return false;
            try
            {
                string answer = _canConvert(id, faith, PullOwner);
                return answer?.StartsWith("ok:", StringComparison.Ordinal) == true &&
                    float.TryParse(answer.Substring(3), NumberStyles.Float, CultureInfo.InvariantCulture, out float chance)
                    && chance > 0f && chance <= 1f;
            }
            catch (Exception ex) { Warn("Court invitation", ex); return false; }
        }

        internal InvitationResult Invite(string id, string from, string faith, string reason)
        {
            if (from == faith || !StillFollows(id, from) || !CanInvite(id, faith)) return InvitationResult.Unavailable;
            try
            {
                switch (_convert(id, faith, PullOwner, reason))
                {
                    case "converted":
                        FaithChanged(id, from, faith);
                        return InvitationResult.Converted;
                    case "refused:devotion": return InvitationResult.Declined;
                }
            }
            catch (Exception ex) { Warn("Court conversion", ex); }
            return InvitationResult.Unavailable;
        }
    }
}

namespace BellumCivile.Behaviors
{
    internal sealed partial class PoliticalContextBehavior
    {
        internal static CalradiaPolitics Invitations => _api?.HasInvitations == true ? _api : null;
        internal static string Divinity(Hero hero, string faith = null) => _api?.Divinity(hero?.StringId, faith);

        internal static int Appointment(Hero candidate, PrivyCouncilOffice office)
        {
            bool chaplain = Chaplaincy.IsChaplain(office);
            return For(candidate).AppointmentMerit(office, chaplain, chaplain ? Faith(candidate) : null);
        }
    }
}
