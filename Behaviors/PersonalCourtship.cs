using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Conversation.Persuasion;
using TaleWorlds.Localization;
using Level = TaleWorlds.CampaignSystem.Romance.RomanceLevelEnum;

namespace BellumCivile.Behaviors
{
    public partial class SpecificMarriageProposalBehavior
    {
        // Native romance remembers which stage failed, not how badly or when it happened.
        private Dictionary<string, double> _rebuffs = new Dictionary<string, double>();
        private Hero _suitor;

        // The native barter conclusion normally pays this XP. Bellum uses its own
        // barter, so reward only this suitor's successful arguments at the wedding.
        private static void RewardCourtship(Hero first, Hero second, bool notify)
        {
            var terms = PlayerMarriageValidationScope.Current;
            if (terms?.Negotiated != true || terms.Player != Hero.MainHero || !BellumCivileOptions.EnableBellumStrategicMarriageLogic
                || !(first == terms.Player && second == terms.Other || first == terms.Other && second == terms.Player)
                || Romance.GetRomanticLevel(first, second) != Level.CoupleAgreedOnMarriage) return;
            var attempts = CourtshipAttempts(Campaign.Current.GetCampaignBehavior<RomanceCampaignBehavior>());
            if (attempts == null) return;
            foreach (var attempt in attempts)
            {
                if (attempt.PersuadedHero != terms.Other || !attempt.IsSuccesful() || attempt.Args == null) continue;
                int amount = 50 * Math.Max(1, -(int)attempt.Args.ArgumentStrength);
                if (attempt.Result == PersuasionOptionResult.CriticalSuccess) amount *= 2;
                SkillLevelingManager.OnPersuasionSucceeded(terms.Player, attempt.Args.SkillUsed, PersuasionDifficulty.Medium, amount);
            }
        }

        internal void RecordRebuff(Hero partner, bool critical)
        {
            if (partner?.StringId == null || Hero.MainHero == null) return;
            if (_suitor != Hero.MainHero) _rebuffs.Clear();
            _suitor = Hero.MainHero;
            double now = CampaignTime.Now.ToDays;
            foreach (string key in _rebuffs.Where(x => x.Value <= now).Select(x => x.Key).ToList()) _rebuffs.Remove(key);
            _rebuffs.Remove(partner.StringId);
            _rebuffs.Remove("critical:" + partner.StringId);
            _rebuffs[(critical ? "critical:" : "") + partner.StringId] = now + CampaignTime.DaysInSeason;
        }

        internal static float InterestFor(Level level, int threshold, int rebuff)
        {
            if (level == Level.FailedInCompatibility || level == Level.FailedInPracticalities) return rebuff;
            int bonus = level == Level.CoupleAgreedOnMarriage ? 15 : level == Level.CoupleDecidedThatTheyAreCompatible ? 5 : 0;
            return bonus * Math.Min(1f, threshold / 95f);
        }

        private float CourtshipInterest(Hero partner, int threshold)
        {
            if (partner?.StringId == null || Campaign.Current?.Romance == null
                || !BellumCivileOptions.EnableBellumStrategicMarriageLogic) return 0;
            int penalty = 0;
            if (_suitor == Hero.MainHero)
            {
                if (_rebuffs.TryGetValue("critical:" + partner.StringId, out double end) && end > CampaignTime.Now.ToDays)
                    penalty = -10;
                else if (_rebuffs.TryGetValue(partner.StringId, out end) && end > CampaignTime.Now.ToDays)
                    penalty = -5;
            }
            return InterestFor(Romance.GetRomanticLevel(Hero.MainHero, partner), threshold, penalty);
        }

        private void RegisterCourtship(CampaignGameStarter starter, string household)
        {
            const string ending = "lord_conclude_courtship_stage_2";
            starter.AddDialogLine("bc_woo_head", ending, "close_window",
                "{=BC_Woo_Head}You have my answer. Now we must consider what our marriage would mean for both our houses.",
                () => BellumCivileOptions.EnableBellumStrategicMarriageLogic && Hero.OneToOneConversationHero != null
                    && Hero.OneToOneConversationHero.Clan?.Leader == Hero.OneToOneConversationHero,
                LeaveCourtship, 150);
            starter.AddDialogLine("bc_woo_blessing", ending, "close_window",
                "{=BC_Woo_Blessing}Were the choice mine alone, you would have my answer already. Speak with {BC_WOO_HEAD}. I shall make my wishes known.",
                () =>
                {
                    if (!BellumCivileOptions.EnableBellumStrategicMarriageLogic || Hero.OneToOneConversationHero?.Clan?.Leader == null) return false;
                    MBTextManager.SetTextVariable("BC_WOO_HEAD", Hero.OneToOneConversationHero.Clan.Leader.Name);
                    return true;
                }, LeaveCourtship, 140);

            starter.AddPlayerLine("bc_woo_terms", "hero_main_options", household + "_prompt",
                "{=BC_Woo_Terms}We have spoken of our wishes. Shall we now settle the terms of our marriage?",
                () => AgreedPartner(true) != null, () => ChooseCourted(true), 121,
                (out TextObject hint) => CanDiscussTerms(true, out hint));
            starter.AddPlayerLine("bc_woo_family", "hero_main_options", household + "_prompt",
                "{=BC_Woo_Family}I have spoken with {BC_COURTED}, and we are of one mind concerning our marriage. I have come to seek your blessing.",
                () =>
                {
                    Hero partner = AgreedPartner(false);
                    if (partner == null) return false;
                    MBTextManager.SetTextVariable("BC_COURTED", partner.Name);
                    return true;
                }, () => ChooseCourted(false), 120, (out TextObject hint) => CanDiscussTerms(false, out hint));
            starter.AddDialogLine("bc_woo_reaction", household + "_prompt", household,
                "{=BC_Marriage_SpokenReply}{BC_MARRIAGE_REPLY}", CourtshipReply, SetHouseholdChoices, 115);
        }

        private static void LeaveCourtship()
        {
            if (TaleWorlds.CampaignSystem.Encounters.PlayerEncounter.Current != null)
                TaleWorlds.CampaignSystem.Encounters.PlayerEncounter.LeaveEncounter = true;
        }

        private static Hero AgreedPartner(bool self)
        {
            Hero speaker = Hero.OneToOneConversationHero;
            if (!BellumCivileOptions.EnableBellumStrategicMarriageLogic || Hero.MainHero?.Clan == null || Hero.MainHero.Spouse != null
                || speaker?.Clan?.Leader == null || (!self && speaker.Clan.Leader != speaker)
                || Campaign.Current?.Romance == null) return null;
            // A new house head can change the partner's standing after consent. The negotiated
            // terms, not the opening courtship rules, decide whether the marriage can proceed.
            if (speaker.Clan == Hero.MainHero.Clan) return null;
            if (self) return Romance.GetRomanticLevel(Hero.MainHero, speaker) == Level.CoupleAgreedOnMarriage
                && speaker.IsAlive && speaker.Spouse == null ? speaker : null;
            Hero match = null;
            foreach (var romance in Romance.RomanticStateList)
            {
                if (romance.Level != Level.CoupleAgreedOnMarriage) continue;
                Hero partner = romance.Partner(Hero.MainHero);
                if (partner?.Clan != speaker.Clan || partner == speaker || !partner.IsAlive || partner.Spouse != null) continue;
                // With two possible spouses, use the regular named picker instead of guessing.
                if (match != null) return null;
                match = partner;
            }
            return match;
        }

        private bool CanDiscussTerms(bool self, out TextObject hint) =>
            CanDiscussTermsWith(AgreedPartner(self), out hint);

        private bool CanDiscussTermsWith(Hero partner, out TextObject hint)
        {
            var speaker = Hero.OneToOneConversationHero;
            hint = null;
            if (partner == null) return false;
            if (partner.Clan.Leader != speaker)
                hint = new TextObject("{=BC_Woo_AskHead}You have agreed to wed. Seek the blessing of {HEAD}, who speaks for the house.")
                    .SetTextVariable("HEAD", partner.Clan.Leader.Name);
            else if (speaker.IsPrisoner)
                hint = new TextObject("{=BC_Marriage_CandidatePrisoner}{HERO} is being held prisoner.").SetTextVariable("HERO", speaker.Name);
            else if (FactionManager.IsAtWarAgainstFaction(Hero.MainHero.MapFaction, speaker.MapFaction))
                hint = new TextObject("{=BC_Woo_War}Courtship must wait until your houses are at peace.");
            else if (!CanOpenSpecificMarriageProposal())
                hint = new TextObject("{=BC_Woo_Restricted}You cannot pursue this courtship at present.");
            return hint == null && CanSelectPair(Hero.MainHero, partner, speaker.Clan, out hint);
        }

        private Hero CourtshipPartner(bool self)
        {
            var partner = AgreedPartner(self);
            return CanDiscussTermsWith(partner, out _) ? partner : null;
        }

        private void ChooseCourted(bool self)
        {
            ClearSelection();
            SetPlayerCandidate(Hero.MainHero);
            _selectedOtherHero = CourtshipPartner(self);
        }

        private bool CourtshipReply()
        {
            if (!PlayerIsSpouse || _selectedOtherHero == null || _selectedOtherHero.IsChild) return false;
            float interest = CourtshipInterest(_selectedOtherHero, 95);
            if (interest == 0 || interest == 5 || !HasSelectedMarriagePair()) return false;
            string line;
            if (SpeakerIsSpouse)
                line = interest > 0 ? "{=BC_Woo_MyTerms}You know my heart. Now tell me what you propose for our two houses."
                    : interest < -5 ? "{=BC_Woo_MyRebuff}I have not forgotten our last conversation. You had best have a very good reason for asking me again."
                    : "{=BC_Woo_MyDoubts}You know my reservations. Still, I owe it to my house to hear your terms.";
            else
                line = interest > 0 ? "{=BC_Woo_Happy}{HERO} has spoken most favorably of you. I am glad of it. Now, what terms do you propose?"
                    : interest < -5 ? "{=BC_Woo_Upset}{HERO} has told me quite plainly what passed between you. I would need a very good reason to press the matter further."
                    : "{=BC_Woo_Wary}I hear your suit was not well received by {HERO}. Still, there are other considerations. I shall hear your terms.";
            return ShowReply(new TextObject(line).SetTextVariable("HERO", _selectedOtherHero.Name));
        }
    }
}
