using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Conversation;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    public sealed partial class CompanionLoyaltyBehavior
    {
        private static bool ReadyToSpeak() => Hero.MainHero?.IsActive == true && !Hero.MainHero.IsPrisoner
            && MobileParty.MainParty != null && MobileParty.MainParty.MapEvent == null && MobileParty.MainParty.SiegeEvent == null
            && !MobileParty.MainParty.IsCurrentlyAtSea && !MobileParty.MainParty.IsTransitionInProgress
            && Game.Current?.GameStateManager?.ActiveState is MapState map && !map.AtMenu && !map.MapConversationActive
            && map.NextIncident == null && Campaign.Current.CurrentMenuContext == null && PlayerEncounter.Current == null
            && CampaignMission.Current == null && !InformationManager.IsAnyInquiryActive()
            && !Campaign.Current.ConversationManager.IsConversationInProgress && !ConversationManager.GetPersuasionIsActive();

        // A long quiet period should not leave an already stale comment blocking a more recent event.
        internal static bool CommentFits(double due, double earliest) => earliest <= due + 5;

        internal static bool CanDeliver(ServiceNotice notice, double day, double nextTalk) =>
            notice >= ServiceNotice.Warning || day >= nextTalk;

        private void Deliver()
        {
            if (!Enabled || _company.Count == 0 || _captain != Hero.MainHero || MobileParty.MainParty == null) return;
            CompanionService next = null;
            bool? ready = null;
            foreach (var s in _company)
            {
                if (s.ReleaseEmployer != null) continue;
                if (s.Word != CampIssue.None && Now >= s.Deadline && Retainer(s.Member)) SettleWord(s, Kept(s, s.Word));
                if (s.Notice == ServiceNotice.None || s.Notice == ServiceNotice.Bound
                    || !Retainer(s.Member)) continue;
                if ((s.Notice == ServiceNotice.Objection || s.Notice == ServiceNotice.Praise)
                    && !CommentFits(s.Due, Math.Max(Now, _nextTalk)))
                {
                    s.Notice = ServiceNotice.None;
                    s.Subject = CampIssue.None;
                    continue;
                }
                ready = ready ?? ReadyToSpeak();
                if (!ready.Value) continue;
                if (s.Notice == ServiceNotice.Leaving)
                {
                    if (s.NextCheck <= Now) { Depart(s); return; }
                    continue;
                }
                if (!s.Member.IsActive || s.Member.IsPrisoner) continue;
                bool inCamp = InCamp(s.Member);
                if (s.Notice == ServiceNotice.Audience ? !inCamp || s.Due <= Now : s.Due > Now) continue;
                if (s.Notice == ServiceNotice.Objection || s.Notice == ServiceNotice.Praise)
                {
                    if (!inCamp || s.Subject == CampIssue.Quarrel && !InCamp(s.Rival)
                        || s.Subject == CampIssue.Fellowship && !InCamp(s.Friend)
                        || s.Subject == CampIssue.Hunger && !PartyBase.MainParty.IsStarving
                        || s.Subject == CampIssue.Pay && MobileParty.MainParty.HasUnpaidWages <= 0)
                    { Clear(s); continue; }
                }
                if (s.Notice == ServiceNotice.Warning && Opinion(s.Member) > -25 ||
                    s.Notice == ServiceNotice.Resignation && Opinion(s.Member) > -40)
                { Clear(s); continue; }
                if (s.Subject == CampIssue.Quarrel && !Retainer(s.Rival)) s.Subject = CampIssue.None;
                if (next == null || s.Notice > next.Notice) next = s;
            }
            if (next == null) { OfferCampTalk(); return; }
            if (!CanDeliver(next.Notice, Now, _nextTalk)) return;
            _nextTalk = Now + DialogueDays(next.Notice == ServiceNotice.Praise ? 5 : 3);
            if (!InCamp(next.Member)) { Letter(next); return; }
            _speaker = next;
            CampaignMapConversation.OpenConversation(new ConversationCharacterData(Hero.MainHero.CharacterObject, PartyBase.MainParty),
                new ConversationCharacterData(next.Member.CharacterObject));
        }

        private void Letter(CompanionService s)
        {
            var notice = s.Notice;
            bool Valid() => Enabled && _captain == Hero.MainHero && _company.Contains(s) && Retainer(s.Member) && s.Notice == notice;
            var title = Line(s, "{=BC_CL_Heading}Word from {NAME}").ToString();
            var text = Line(s, "{=BC_CL_Letter}A rider brings you a folded letter.\n\n\"{CAPTAIN},\n\n{BODY}\n\n{NAME}\"")
                .SetTextVariable("BODY", Petition(s)).ToString();
            if (notice == ServiceNotice.Warning)
            {
                InformationManager.ShowInquiry(new InquiryData(title, text, true, false,
                    new TextObject("{=BC_CL_Read}I shall remember this.").ToString(), string.Empty,
                    () => { if (Valid()) Warn(s); }, null), true);
                return;
            }
            var choices = new List<InquiryElement>();
            void Add(Action result, TextObject choice, bool allowed = true, string hint = "") =>
                choices.Add(new InquiryElement(result, choice.ToString(), null, allowed, hint));
            Add(() => { s.Notice = ServiceNotice.Audience; s.Due = Now + 14; },
                Line(s, "{=BC_CL_MeetMe}Give me fourteen days to speak with you in person."));
            if (MayPromise(s)) Add(() => Pledge(s), Promise(s, s.Subject), hint: PromiseHint(s).ToString());
            int silver = Price(s);
            var obstacle = PaymentObstacle(s, silver);
            Add(() => Pay(s, silver), Line(s, "{=BC_CL_SendGold}Send {GOLD} denars and ask for another chance.")
                .SetTextVariable("GOLD", silver), obstacle == null, obstacle?.ToString() ?? string.Empty);
            if (Contract(s.Member) != null) Add(() => Enforce(s), Line(s, "{=BC_CL_Hold}Insist the household honor its bond."));
            Add(() => Leave(s, Parting.Peaceful), Line(s, "{=BC_CL_Allow}Grant the household leave to go."));
            Add(() => DriveOut(s), Line(s, "{=BC_CL_Insult}Tell them never to show their faces again."));
            MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(title, text, choices, false, 1, 1,
                new TextObject("{=BC_CL_Reply}Send Reply").ToString(), string.Empty, selected =>
                {
                    if (!Valid() || !(selected?.FirstOrDefault()?.Identifier is Action reply)) return;
                    reply();
                    if (s.Notice == ServiceNotice.Audience)
                        InformationManager.DisplayMessage(new InformationMessage(Line(s,
                            "{=BC_CL_MeetBy}Speak to {NAME} before {DATE} or the household will leave your service.")
                            .SetTextVariable("DATE", Date(s.Due)).ToString()));
                }, null), true);
        }
    }
}
