using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.BarterSystem;
using TaleWorlds.CampaignSystem.BarterSystem.Barterables;
using TaleWorlds.CampaignSystem.Conversation;
using TaleWorlds.CampaignSystem.Conversation.Persuasion;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    public class AppeasementBehavior : CampaignBehaviorBase
    {
        private Dictionary<string, CampaignTime> _retryDates = new Dictionary<string, CampaignTime>();
        private FactionNegotiation _meeting;
        private PersuasionOptionArgs[] _arguments;
        private int _interest;

        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
            CampaignEvents.ConversationEnded.AddNonSerializedListener(this, OnConversationEnded);
        }

        public override void SyncData(IDataStore dataStore)
        {
            dataStore.SyncData("BellumCivile_FactionPersuasionRetries", ref _retryDates);
            if (_retryDates == null) _retryDates = new Dictionary<string, CampaignTime>();
        }

        private void OnSessionLaunched(CampaignGameStarter starter)
        {
            const string reply = "bc_plot_reply", choice = "bc_plot_choice", begin = "bc_plot_begin",
                argue = "bc_plot_argue", answer = "bc_plot_answer";
            const string closed = "{=BC_Plot_Closed}There is nothing more for us to settle.";
            starter.AddPlayerLine("bc_plot_start", "lord_talk_speak_diplomacy_2", reply,
                "{=!}{BC_PLOT_OPENING}", Opening, null);
            starter.AddDialogLine("bc_plot_army", reply, "hero_main_options",
                "{=BC_Appeasement_RecruitArmy}There are too many ears in this camp. Let us speak of this in private another time.",
                () => DeliberationDialogueHelper.IsConversationInArmy(Hero.OneToOneConversationHero), Clear, 150);
            starter.AddDialogLine("bc_plot_relative", reply, "hero_main_options",
                "{=BC_Appeasement_RecruitNotLeader}Such matters are for {CLAN_LEADER} to decide. I would not presume to speak for our house.",
                ReferToLeader, Clear, 140);
            starter.AddDialogLine("bc_plot_reply", reply, choice, "{=!}{BC_PLOT_REPLY}", Reply, null, 120);
            starter.AddDialogLine("bc_plot_closed", reply, "lord_pretalk", closed, null, Clear, 50);

            starter.AddPlayerLine("bc_plot_recruit", choice, begin,
                "{=BC_Plot_MakeCase}Hear me out. I believe our interests are much alike.",
                () => _meeting?.Recruiting == true, Begin, 120, CanPersuade, null);
            starter.AddPlayerLine("bc_plot_appease", choice, begin,
                "{=BC_Plot_Reconcile}Surely we can settle our differences without going to such lengths?",
                () => _meeting?.Recruiting == false, Begin, 120, CanPersuade, null);
            starter.AddPlayerLine("bc_plot_offer", choice, "lord_pretalk",
                "{=BC_Appeasement_DiscussTerms}Perhaps I could make it worth your while.",
                () => _meeting?.Recruiting == true, Barter, 110);
            starter.AddPlayerLine("bc_plot_terms", choice, "lord_pretalk",
                "{=BC_Plot_Terms}Perhaps a more generous arrangement would satisfy your house.",
                () => _meeting?.Recruiting == false, Barter, 110);
            starter.AddPlayerLine("bc_plot_back", choice, "lord_pretalk",
                "{=BC_Plot_Back}Let us speak of something else.", null, Clear, 90);

            starter.AddDialogLine("bc_plot_begin_closed", begin, "lord_pretalk", closed, () => !Active(), Clear, 150);
            starter.AddDialogLine("bc_plot_begin", begin, argue,
                "{=BC_Plot_Hearing}Very well. What would you have me consider?", null, null);
            for (int i = 0; i < 4; i++)
            {
                int slot = i;
                string variable = "BC_PLOT_ARGUMENT_" + slot;
                starter.AddPlayerLine("bc_plot_arg_" + i, argue, answer, "{=!}{" + variable + "}",
                    () =>
                    {
                        if (!Active()) return false;
                        MBTextManager.SetTextVariable(variable, _arguments[slot].Line);
                        return true;
                    },
                    () => _arguments[slot].BlockTheOption(true), 120 - i,
                    (out TextObject hint) =>
                    {
                        hint = new TextObject("{=9ACJsI6S}Blocked");
                        return Active() && !_arguments[slot].IsBlocked;
                    }, () => _arguments[slot]);
            }
            starter.AddPlayerLine("bc_plot_stop", argue, "lord_pretalk",
                "{=BC_Plot_Stop}Let us leave the matter there for now.", null, Clear, 50);

            starter.AddDialogLine("bc_plot_answer_closed", answer, "lord_pretalk", closed,
                () => !Active() || !_meeting.CanAgree(), Clear, 200);
            starter.AddDialogLine("bc_plot_agreed", answer, "lord_pretalk", "{=!}{BC_PLOT_AGREEMENT}",
                Agreement, Accept, 150);
            starter.AddDialogLine("bc_plot_lost", answer, choice,
                "{=BC_Plot_Refusal}You speak well, but I remain unconvinced.", Exhausted, EndAttempt, 140);
            starter.AddDialogLine("bc_plot_more", answer, argue,
                "{=BC_Plot_Doubt}There is some truth in that. What else have you to say?", null, null);
        }

        private bool Opening()
        {
            _meeting = FactionNegotiation.Find(Hero.OneToOneConversationHero);
            if (_meeting == null) return false;
            var faction = _meeting.Faction;
            TextObject line;
            if (_meeting.Speaker != _meeting.Speaker.Clan.Leader)
                line = new TextObject(_meeting.Recruiting
                    ? "{=BC_Plot_AskHouse}I have a matter to put before the Crown. Could I count on the support of your house?"
                    : "{=BC_Plot_AskGrievance}I hear your house has grievances against the Crown. Can we come to terms?");
            else if (!_meeting.Recruiting && !_meeting.Disbanding)
                line = new TextObject("{=BC_Appeasement_AppeaseStart}Word has reached me that your house has lent its support to {LEADER}'s cause. What would it take for you to reconsider?")
                    .SetTextVariable("LEADER", faction.Leader.Leader.Name);
            else
            {
                line = new TextObject(OpeningLine(faction.Type, _meeting.Recruiting));
                if (faction.Type == FactionType.CrownTitleClaim) line.SetTextVariable("TITLE", faction.CrownClaimTitleName());
                if (_meeting.Recruiting) line.SetTextVariable("RULER", faction.ParentKingdom.RulingClan.Leader.Name);
            }
            MBTextManager.SetTextVariable("BC_PLOT_OPENING", line);
            return true;
        }

        private static string OpeningLine(FactionType cause, bool recruit)
        {
            switch (cause)
            {
                case FactionType.Independence: return recruit
                    ? "{=BC_Plot_SeekIndependence}I mean to ask {RULER} to release us from our oaths. Would your house stand with mine?"
                    : "{=BC_Plot_KeepRealm}Word reaches me that you would sooner rule your own lands. Is there nothing I can offer to change your mind?";
                case FactionType.InstallRuler: return recruit
                    ? "{=BC_Plot_SeekCrown}I mean to press my claim to the throne. May I count on your support?"
                    : "{=BC_Plot_KeepCrown}I hear you have designs upon my crown. Perhaps there is another way to satisfy your ambitions?";
                case FactionType.CrownTitleClaim: return recruit
                    ? "{=BC_Plot_SeekTitle}I intend to press my claim to {TITLE} before the Crown. Will you speak for me?"
                    : "{=BC_Plot_KeepTitle}I know of your claim to {TITLE}. Perhaps we might come to an understanding?";
                default: return recruit
                    ? "{=BC_Appeasement_RecruitStart}I believe it is time for {RULER} to step down. Would you lend your voice to mine?"
                    : "{=BC_Plot_KeepRule}I hear you have been gathering support for my abdication. Can we settle our differences before matters go any further?";
            }
        }

        private bool ReferToLeader()
        {
            Hero speaker = Hero.OneToOneConversationHero;
            if (speaker?.Clan?.Leader == null || speaker == speaker.Clan.Leader) return false;
            MBTextManager.SetTextVariable("CLAN_LEADER", speaker.Clan.Leader.Name);
            return true;
        }

        private bool Live() => _meeting != null && _meeting.Speaker == Hero.OneToOneConversationHero && _meeting.CanAgree();

        private bool Reply()
        {
            if (!Live()) return false;
            float intent = RebellionIntentCalculator.Assess(_meeting.Speaker.Clan).Total;
            _interest = FactionAppeals.Interest(intent, BellumCivileOptions.RebelliousIntentThreshold);
            string reply;
            if (_meeting.Disbanding)
                reply = _meeting.Faction.Members.Count > 1
                    ? "{=BC_Plot_Spokesman}I have given my word to those who stand with me, my liege. Yet if we come to terms, I am prepared to call them off."
                    : "{=BC_Plot_Alone}I speak for my own house, my liege. If you are willing to hear our grievances, I shall hear you in turn.";
            else if (!_meeting.Recruiting)
                reply = "{=BC_Appeasement_AppeaseLeader}My house has grievances of its own, my liege. See them addressed, and I shall have little reason to lend my support to others.";
            else if (_interest >= 3)
                reply = "{=BC_Plot_Sympathetic}You are not alone in your concerns. Still, I would hear more before I give you my word.";
            else if (_interest >= 1)
                reply = "{=BC_Appeasement_RecruitLeader}I have my own grievances with the Crown, but lending my name to your cause is another matter.";
            else
                reply = "{=BC_Plot_Loyal}I have little cause to quarrel with my liege. You would need a very good reason to convince me otherwise.";
            MBTextManager.SetTextVariable("BC_PLOT_REPLY", new TextObject(reply));
            return true;
        }

        private bool CanPersuade(out TextObject hint)
        {
            hint = new TextObject("{=BC_Plot_Closed}There is nothing more for us to settle.");
            if (!Live() || ConversationManager.GetPersuasionIsActive()) return false;
            if (!_retryDates.TryGetValue(_meeting.RetryKey, out var until) || !until.IsFuture) return true;
            hint = new TextObject("{=BC_Plot_Retry}This house will not hear another appeal on the matter before {DATE}.")
                .SetTextVariable("DATE", until.ToString());
            return false;
        }

        private void Begin()
        {
            if (!CanPersuade(out _)) return;
            _arguments = FactionAppeals.Prepare(_meeting, _interest);
            ConversationManager.StartPersuasion(_meeting.Disbanding ? 3 : 2, 1, 0, 2, 1, 0, PersuasionDifficulty.Medium);
        }

        private bool Active() => _arguments != null && _meeting != null && _meeting.Speaker == Hero.OneToOneConversationHero
            && ConversationManager.GetPersuasionIsActive();

        private bool Exhausted() => Active() && (ConversationManager.GetPersuasionIsFailure()
            || ConversationManager.GetPersuasionChosenOptions()?.LastOrDefault()?.Item2 == PersuasionOptionResult.CriticalFailure
            || _arguments.All(a => a.IsBlocked));

        private bool Agreement()
        {
            if (!Active() || !ConversationManager.GetPersuasionProgressSatisfied()) return false;
            TextObject line;
            if (_meeting.Recruiting)
                line = new TextObject("{=BC_Plot_Join}Very well. When the time comes to speak before the Crown, you may count on my house.");
            else if (!_meeting.Disbanding)
                line = new TextObject("{=BC_Plot_Leave}You have given me much to consider, my liege. I shall tell {LEADER} that my house no longer supports this cause.")
                    .SetTextVariable("LEADER", _meeting.Faction.Leader.Leader.Name);
            else
                line = new TextObject(_meeting.Faction.Members.Count > 1
                    ? "{=BC_Plot_Disband}Perhaps I let my grievances cloud my judgement. I shall speak to those who rallied behind me and put an end to this."
                    : "{=BC_Plot_Withdraw}You have my word, my liege. I shall take this matter no further.");
            MBTextManager.SetTextVariable("BC_PLOT_AGREEMENT", line);
            return true;
        }

        private void Accept()
        {
            if (!Active() || !ConversationManager.GetPersuasionProgressSatisfied()) return;
            FinishAttempt(_meeting.TryAgree(paid: false));
            _meeting = null;
        }

        private void EndAttempt() => FinishAttempt(false);

        private void FinishAttempt(bool agreed)
        {
            if (_arguments == null) return;
            if (!agreed && _meeting != null && _arguments.Any(a => a.IsBlocked))
            {
                foreach (var key in _retryDates.Where(kv => !kv.Value.IsFuture).Select(kv => kv.Key).ToList())
                    _retryDates.Remove(key);
                _retryDates[_meeting.RetryKey] = CampaignTime.Now + CampaignTime.Days(BellumCivileConstants.RebelFactionPersuasionRetryDays);
            }
            _arguments = null;
            ConversationManager.EndPersuasion();
        }

        private void Clear()
        {
            EndAttempt();
            _meeting = null;
        }

        private void OnConversationEnded(IEnumerable<CharacterObject> speakers) => Clear();

        private void Barter()
        {
            if (!Live()) { Clear(); return; }
            Hero speaker = _meeting.Speaker;
            Barterable offer = _meeting.Recruiting
                ? (Barterable)new JoinFactionBarterable(_meeting.Faction, speaker, Hero.MainHero)
                : new LeaveFactionBarterable(_meeting.Faction, speaker, Hero.MainHero);
            Clear();
            BarterManager.Instance.StartBarterOffer(Hero.MainHero, speaker, PartyBase.MainParty, speaker.PartyBelongedTo?.Party,
                null, (item, data, context) => true, 0, false, new[] { offer });
        }
    }
}
