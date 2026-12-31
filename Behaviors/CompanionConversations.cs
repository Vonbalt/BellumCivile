using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Conversation;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    // Choices travel with their answers. Rotate the order once, never while evaluating a dialogue condition.
    internal sealed class CampExchange
    {
        internal readonly string Opening;
        internal readonly string[] Choices, Replies;
        internal CampExchange(string opening) { Opening = opening; }
        internal CampExchange(string opening, string welcome, string pleased, string listen, string offend, string hurt,
            string neutral) : this(opening)
        {
            Choices = new[] { welcome, listen, offend };
            Replies = new[] { pleased, neutral, hurt };
        }
    }

    public sealed partial class CompanionLoyaltyBehavior
    {
        private sealed class CampTalk
        {
            internal Hero Member;
            internal CampExchange Text;
            internal string Tale;
            internal bool Shieldmaiden;
            internal CampFavor? Favor;
            internal Settlement Site;
            internal int Rotation, Answer;
        }

        private CampTalk _campTalk;
        private string _testAction;
        private Hero _testMember;
        private List<string> _confidants = new List<string>(), _tales = new List<string>();
        private double _nextConfidence, _nextRequest, _nextStory, _nextVisit;
        private CompanionRequestQuest _outing;

        private void SyncCampTalk(IDataStore store)
        {
            store.SyncData("BC_Confidants", ref _confidants);
            store.SyncData("BC_Tales", ref _tales);
            store.SyncData("BC_ConfidenceDay", ref _nextConfidence);
            store.SyncData("BC_FavorDay", ref _nextRequest);
            store.SyncData("BC_StoryDay", ref _nextStory);
            store.SyncData("BC_VisitDay", ref _nextVisit);
            store.SyncData("BC_CompanionRequest", ref _outing);
            if (!store.IsLoading) return;
            _confidants = _confidants ?? new List<string>();
            _tales = _tales ?? new List<string>();
        }

        internal static int ConfidenceChance(int relation, double service) =>
            service < 30 || relation < 40 ? 0 : 25 + (Math.Min(100, relation) - 40) / 2;

        private static bool FreeToTalk(CompanionService s) => s.Notice == ServiceNotice.None &&
            s.Word == CampIssue.None && s.SpeakAgain <= Now && InCamp(s.Member) && !s.Member.IsWounded;

        private void OfferCampTalk()
        {
            if (!BellumCivileOptions.EnableCompanionConversations || _campTalk != null) return;
            bool testing = _testMember != null;
            double day = Now;
            if (!testing && (day < _nextTalk || day < _nextVisit ||
                day < _nextConfidence && day < _nextRequest && day < _nextStory)) return;
            var party = MobileParty.MainParty;
            if (!testing && (party.HasUnpaidWages > 0 || PartyBase.MainParty.IsStarving || party.Morale < 40 ||
                party.AttachedTo != null || _company.Any(x => x.Notice != ServiceNotice.None && x.Notice != ServiceNotice.Bound && InCamp(x.Member)))) return;
            if (!ReadyToSpeak()) return;

            CampTalk talk = null;
            if (testing)
            {
                var s = Find(_testMember);
                var action = _testAction;
                _testMember = null;
                if (s == null || !InCamp(s.Member) || s.Notice != ServiceNotice.None) return;
                if (action == "confidence") talk = Confidence(s.Member);
                else if (action == "tale") talk = SampleTale(s.Member);
                else talk = Invitation(s, action);
            }
            else
            {
                if (day >= _nextConfidence)
                {
                    _nextConfidence = day + DialogueDays(7);
                    var service = Campaign.Current.GetCampaignBehavior<SpecificMarriageProposalBehavior>();
                    foreach (var s in _company.Where(FreeToTalk))
                    {
                        var h = s.Member;
                        if (_confidants.Contains(h.StringId) || Opinion(h) < 40) continue;
                        if (MBRandom.RandomInt(100) < ConfidenceChance(Opinion(h), service?.ServiceDays(h) ?? 0))
                        { talk = Confidence(h); break; }
                    }
                }
                if (talk == null && day >= _nextRequest)
                {
                    _nextRequest = day + DialogueDays(MBRandom.RandomInt(14, 31));
                    if (_outing == null)
                    {
                        var service = Campaign.Current.GetCampaignBehavior<SpecificMarriageProposalBehavior>();
                        var eligible = _company.Where(s => FreeToTalk(s) && day >= s.NextRequest &&
                            Opinion(s.Member) >= 20 && service?.ServiceDays(s.Member) >= 30).ToList();
                        if (eligible.Count > 0) talk = Invitation(eligible[MBRandom.RandomInt(eligible.Count)]);
                    }
                }
                if (talk == null && day >= _nextStory) talk = PassingTale(party);
            }
            if (talk == null) return;
            _nextTalk = day + DialogueDays(5);
            _nextVisit = day + DialogueDays(7);
            _campTalk = talk;
            talk.Rotation = MBRandom.RandomInt(3);
            CampaignMapConversation.OpenConversation(new ConversationCharacterData(Hero.MainHero.CharacterObject, PartyBase.MainParty),
                new ConversationCharacterData(talk.Member.CharacterObject));
        }

        // Vanilla reserves the full biography for the first wanderer met with this template.
        private static readonly FieldInfo Introductions = typeof(LordConversationsCampaignBehavior)
            .GetField("_previouslyMetWandererTemplates", BindingFlags.Instance | BindingFlags.NonPublic);

        private static CampTalk Confidence(Hero h)
        {
            var vanilla = Campaign.Current.GetCampaignBehavior<LordConversationsCampaignBehavior>();
            CampExchange speech = null;
            if (!BellumWorldProfile.Current.IsActive && h.Template != null && vanilla != null &&
                Introductions?.GetValue(vanilla) is Dictionary<CharacterObject, CharacterObject> seen &&
                seen.TryGetValue(h.Template, out var first) && first == h.CharacterObject)
                speech = CampStories.Personal(h.Template.StringId);

            var nature = PoliticalContextBehavior.For(h);
            return new CampTalk { Member = h, Shieldmaiden = speech != null && h.Template.StringId == "spc_wanderer_sturgia_8",
                Text = speech ?? CampStories.General(nature,
                Trait(h, DefaultTraits.Mercy), Trait(h, DefaultTraits.Valor), Trait(h, DefaultTraits.Honor)) };
        }

        private void RegisterCampTalk(CampaignGameStarter c)
        {
            RegisterOutings(c);
            c.AddDialogLine("bc_fire_observation", "start", "close_window", Reply,
                () => IsCampTalk() && _campTalk.Text.Choices == null && Say(new TextObject(_campTalk.Text.Opening)),
                () => Hear(_campTalk), 410);
            c.AddDialogLine("bc_fire_start", "start", "bc_fire_answer", Reply,
                () => IsCampTalk() && _campTalk.Text.Choices != null && Say(new TextObject(_campTalk.Text.Opening)
                    .SetTextVariable("PLACE", _campTalk.Site?.Name ?? TextObject.GetEmpty())), null, 410);
            for (int i = 0; i < 3; i++)
            {
                int slot = i;
                string key = "BC_FIRE_" + slot;
                c.AddPlayerLine("bc_fire_answer_" + i, "bc_fire_answer", "bc_fire_close", "{=!}{" + key + "}",
                    () => IsCampTalk() && Say(new TextObject(_campTalk.Text.Choices[(slot + _campTalk.Rotation) % 3]), key),
                    () => AnswerCampTalk(slot), 120 - i);
            }
            c.AddDialogLine("bc_fire_close", "bc_fire_close", "close_window", Reply, CampReply, null);
            c.AddDialogLine("bc_fire_recall", "start", "hero_main_options", Reply, Reminisce,
                () => Find(Partner).Reminiscence = null, 123);
        }

        private bool IsCampTalk() => _campTalk != null && _campTalk.Member == Partner;
        private bool CampReply()
        {
            if (!IsCampTalk()) return false;
            return Say(new TextObject(_campTalk.Text.Replies[_campTalk.Answer]));
        }

        private void Hear(CampTalk talk)
        {
            var s = Find(talk.Member);
            PauseSpeaker(s);
            if (talk.Tale != null)
            {
                if (!_tales.Contains(talk.Tale)) _tales.Add(talk.Tale);
                _nextStory = Now + DialogueDays(MBRandom.RandomInt(7, 15));
            }
            else if (!talk.Favor.HasValue && !_confidants.Contains(s.Member.StringId))
                _confidants.Add(s.Member.StringId);
        }

        private void AnswerCampTalk(int slot)
        {
            var t = _campTalk;
            t.Answer = (slot + t.Rotation) % 3;
            Hear(t);
            var s = Find(t.Member);
            if (t.Favor.HasValue)
            {
                s.LastInvitation = 1 + (int)t.Favor.Value;
                s.NextRequest = Now + DialogueDays(MBRandom.RandomInt(60, 85));
                if (t.Answer == 0) AcceptRequest(s, t.Favor.Value);
                else if (t.Answer == 2) Remember(t.Member, -2, "scorn", 1, 4);
                return;
            }
            if (t.Answer == 1) return;
            bool good = t.Answer == 0;
            if (t.Tale != null) Remember(t.Member, good ? 2 : -2, good ? "agreed" : "disagreed", 1, 4);
            else
            {
                Remember(t.Member, good ? 5 : -5, good ? "confided" : "rebuff", 1, 5);
                if (good)
                {
                    s.AwaitingMercy = t.Shieldmaiden;
                    s.Reminiscence = "trust";
                }
            }
        }

        private bool Reminisce()
        {
            if (!BellumCivileOptions.EnableCompanionConversations || Partner == null || !InCamp(Partner)) return false;
            var s = Find(Partner);
            if (s?.Reminiscence == null || !FreeToTalk(s) || Opinion(Partner) < 20) return false;
            string line;
            switch (s.Reminiscence)
            {
                case "shield":
                    line = "{=BC_Fire_ShieldAgain}Remember what you told me about my sword, Captain? When you gave the order to spare those folk, I was proud to draw it for you.";
                    break;
                case "won":
                    if (s.Rival != null && InCamp(s.Rival))
                        return Say(new TextObject("{=BC_Fire_Rival}You know who swore I'd eat sand before you broke a sweat? {RIVAL}. I wish I'd had the sense to put a few coins on it.")
                            .SetTextVariable("RIVAL", s.Rival.Name));
                    line = "{=BC_Fire_Rematch}Come to ask for another bout, Captain? I knew you'd be wanting your revenge.";
                    break;
                case "lost": line = "{=BC_Fire_Practice}I've been practising that stroke of yours, Captain. You won't catch me with it twice."; break;
                case "drill": line = "{=BC_Fire_Tutor}Caught one of our youngsters showing a new hand how to stand, just the way you taught him. I let him get on with it."; break;
                case "wager": line = "{=BC_Fire_Profit}They've stopped talking about your skill as a merchant, Captain. A pity. I was doing rather well out of it."; break;
                case "road": line = "{=BC_Fire_Carts}I like to think there's a carter grumbling about a dull journey today, thanks to us."; break;
                case "supper":
                    if (s.Friend != null && InCamp(s.Friend))
                        return Say(new TextObject("{=BC_Fire_Friend}Next time we sit down to a pie, let's bring {FRIEND}. You ought to hear the tales I hear on watch.")
                            .SetTextVariable("FRIEND", s.Friend.Name));
                    line = "{=BC_Fire_Cook}I've given our cook a full account of that supper, Captain. I'm afraid we'll have to make our own breakfast tomorrow.";
                    break;
                default:
                    line = "{=BC_Fire_Thanks}You kept what we spoke of to yourself. There aren't many in this company who can hold their tongues so well.";
                    break;
            }
            return Say(new TextObject(line));
        }

        private string TestCampTalk(CompanionService s, string action)
        {
            if (!BellumCivileOptions.EnableCompanionConversations) return "Enable Companion Conversations first.";
            if (s == null || !InCamp(s.Member) || s.Notice != ServiceNotice.None || s.Word != CampIssue.None)
                return "Choose an available companion riding with you.";
            if (action != "confidence" && action != "tale" && _outing != null) return "Finish the current request first.";
            if (action != "confidence" && action != "tale" && action != "request" &&
                (!Enum.TryParse(action, true, out CampFavor type) || !Enum.IsDefined(typeof(CampFavor), type)
                || !CanInvite(s, type))) return "That request has no suitable opportunity at present.";
            _testAction = action;
            _testMember = s.Member;
            return $"Queued {action} for {s.Member.Name}. Resume time on the map. This changes the campaign.";
        }
    }
}
