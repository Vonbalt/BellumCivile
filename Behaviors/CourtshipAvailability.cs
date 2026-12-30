using System;
using System.Collections.Generic;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Conversation;
using TaleWorlds.CampaignSystem.Conversation.Persuasion;
using TaleWorlds.Localization;
using Level = TaleWorlds.CampaignSystem.Romance.RomanceLevelEnum;

namespace BellumCivile.Behaviors
{
    public partial class SpecificMarriageProposalBehavior
    {
        private static List<PersuasionAttempt> CourtshipAttempts(RomanceCampaignBehavior romance) =>
            romance == null ? null : AccessTools.Field(typeof(RomanceCampaignBehavior), "_previousRomancePersuasionAttempts")
                ?.GetValue(romance) as List<PersuasionAttempt>;

        internal static bool IsRetry(Level level) => level == Level.FailedInCompatibility || level == Level.FailedInPracticalities;

        private static bool CourtshipMatch(Hero player, Hero partner)
        {
            bool Adult(Hero hero) => hero?.Clan != null && hero.IsLord && hero.IsAlive && hero.Spouse == null
                && !hero.IsChild && !hero.IsNotable && !hero.IsTemplate && !hero.IsMinorFactionHero
                && RegencyBehavior.Instance?.IsGeneratedRegent(hero) != true;
            return Adult(player) && Adult(partner) && player.IsFemale != partner.IsFemale
                && partner.MapFaction?.IsMinorFaction != true && HouseholdMembership.Supports(partner.Clan)
                && !partner.Clan.IsRebelClan && MarriageParticipantPolicy.IsDynasticPair(player, partner)
                && !BetrothalBehavior.KinWithin(player, partner, 3);
        }

        internal static void AttachCourtshipHint(ConversationSentence line, RomanceCampaignBehavior romance)
        {
            var native = line.OnCondition;
            Func<Level, bool> atStage;
            switch (line.Id)
            {
                case "lord_special_request_flirt":
                    atStage = level => level == Level.Untested || IsRetry(level);
                    break;
                case "hero_romance_task_pt1":
                    atStage = level => level == Level.CourtshipStarted || level == Level.MatchMadeByFamily;
                    break;
                case "hero_romance_task_pt2":
                    atStage = level => level == Level.CoupleDecidedThatTheyAreCompatible;
                    break;
                case "hero_romance_task_blocked":
                    // The vanilla condition can reject the suit simply by opening the menu during a war.
                    line.OnCondition = () => !BellumCivileOptions.EnableBellumStrategicMarriageLogic && native();
                    return;
                default: return;
            }

            var clickable = line.OnClickableCondition;
            TextObject obstacle = null;
            line.OnCondition = () =>
            {
                obstacle = null;
                if (!BellumCivileOptions.EnableBellumStrategicMarriageLogic) return native();
                var player = Hero.MainHero;
                var partner = Hero.OneToOneConversationHero;
                if (player == null || partner == null || player.Clan == partner.Clan) return false;
                var level = Romance.GetRomanticLevel(player, partner);
                if (!atStage(level) || !CourtshipMatch(player, partner)) return false;

                bool available = native();
                if (!available && line.Id == "lord_special_request_flirt")
                {
                    // Native only fills this variable when its condition succeeds.
                    MBTextManager.SetTextVariable("FLIRTATION_LINE", IsRetry(level)
                        ? (player.IsFemale ? "{=2WnhUBMM}My lord, may you give me another chance to prove myself?"
                            : "{=4iTaEZKg}My lady, may you give me another chance to prove myself?")
                        : (player.IsFemale ? "{=bjJs0eeB}My lord, I note that you have not yet taken a wife."
                            : "{=v1hC6Aem}My lady, I wish to profess myself your most ardent admirer."));
                }
                obstacle = CourtshipObstacle(player, partner, level, romance, available);
                return true;
            };
            line.OnClickableCondition = (out TextObject hint) =>
            {
                hint = obstacle;
                return hint == null && (clickable == null || clickable(out hint));
            };
        }

        private static TextObject CourtshipObstacle(Hero player, Hero partner, Level level,
            RomanceCampaignBehavior romance, bool available)
        {
            if (FactionManager.IsAtWarAgainstFaction(player.MapFaction, partner.MapFaction))
                return new TextObject("{=BC_Woo_War}Courtship must wait until your houses are at peace.");
            var reason = CandidateCircumstances(player) ?? CandidateCircumstances(partner);
            if (reason != null) return reason;
            bool retry = IsRetry(level);
            if (!retry && available) return null;

            // A pause between rounds uses the last argument. A rejected suit uses only failed arguments.
            PersuasionAttempt latest = null;
            var attempts = CourtshipAttempts(romance);
            if (attempts != null)
                foreach (var attempt in attempts)
                    if (attempt.PersuadedHero == partner && (!retry || !attempt.IsSuccesful())
                        && (latest == null || attempt.GameTime > latest.GameTime)) latest = attempt;

            if (latest != null && retry && romance.IsPersuiasionAttemptInCooldown(latest.GameTime))
            {
                int days = (int)Math.Ceiling(latest.GameTime.ToDays + CampaignTime.DaysInSeason - CampaignTime.Now.ToDays);
                return new TextObject(days <= 1
                    ? "{=BC_Woo_RetrySoon}Give {HERO} time to reconsider. You may ask again tomorrow."
                    : "{=BC_Woo_RetryDays}Give {HERO} time to reconsider. You may ask again in {DAYS} days.")
                    .SetTextVariable("HERO", partner.Name).SetTextVariable("DAYS", days);
            }
            if (latest != null && !retry && level != Level.Untested && latest.GameTime >= CampaignTime.DaysFromNow(-1f))
                return new TextObject("{=BC_Woo_NextVisit}Let a full day pass before you speak of your future together again.");

            // Vanilla offers a retry without checking whether the pair can still marry.
            return available && BellumMarriageModel.CanPropose(player, partner) ? null
                : new TextObject("{=BC_Woo_Restricted}You cannot pursue this courtship at present.");
        }
    }
}
