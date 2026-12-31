using System.Collections.Generic;
using HarmonyLib;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Conversation;
using TaleWorlds.Localization;

namespace BellumCivile.Patches
{
    [HarmonyPatch(typeof(LordConversationsCampaignBehavior), "AddHeroGeneralConversations")]
    internal static class KingdomServiceDialoguePatch
    {
        private static void Postfix(LordConversationsCampaignBehavior __instance)
        {
            var manager = Campaign.Current?.ConversationManager;
            if (manager == null || !(AccessTools.Field(typeof(ConversationManager), "_sentences")?.GetValue(manager)
                is List<ConversationSentence> sentences)) return;

            foreach (var line in sentences)
            {
                if (line.OnCondition?.Target != __instance) continue;
                switch (line.Id)
                {
                    case "player_is_offering_mercenary":
                        AttachOfferHint(line, false);
                        break;
                    case "player_is_offering_vassalage":
                        AttachOfferHint(line, true);
                        break;
                    case "player_is_offering_vassalage_while_mercenary":
                        AttachPromotionHint(line);
                        break;
                }
            }
        }

        private static void AttachOfferHint(ConversationSentence line, bool vassal)
        {
            var clickable = line.OnClickableCondition;
            if (clickable == null) return;
            line.OnClickableCondition = (out TextObject hint) =>
            {
                bool allowed = clickable(out hint);
                if (!allowed) hint = OfferHint(hint, vassal);
                return allowed;
            };
        }

        private static TextObject OfferHint(TextObject original, bool vassal)
        {
            // Replace only the native relation, tier and catch-all hints, never another mod's veto.
            switch (original?.GetID())
            {
                case "S9yOQgb1": case "x3y4bSJz": case "9P3atGKL": case "D1JTdYt6": case "FOYSHPoA":
                    break;
                default: return original;
            }

            var kingdom = Hero.OneToOneConversationHero?.MapFaction as Kingdom;
            var ruler = kingdom?.Leader;
            var clan = Clan.PlayerClan;
            if (ruler == null || clan == null) return original;
            var models = Campaign.Current.Models;
            int minimum = models.DiplomacyModel.MinimumRelationWithConversationCharacterToJoinKingdom;
            int relation = (int)ruler.GetRelationWithPlayer();
            if (vassal && (clan.Tier < models.ClanTierModel.VassalEligibleTier || relation < minimum))
                return new TextObject("{=BC_Oath_Requirements}Only {RULER} can accept your oath.{newline}Clan tier: {TIER} (minimum {REQUIRED}){newline}Relation with {RULER}: {CURRENT} (minimum {MINIMUM})")
                    .SetTextVariable("RULER", ruler.Name).SetTextVariable("TIER", clan.Tier)
                    .SetTextVariable("REQUIRED", models.ClanTierModel.VassalEligibleTier)
                    .SetTextVariable("CURRENT", relation).SetTextVariable("MINIMUM", minimum)
                    .SetTextVariable("newline", "\n");
            if (relation < minimum) return RelationHint(ruler, relation, minimum);

            // A hostile intermediary can mask the actual land or war restriction.
            if (!vassal && clan.Settlements.Count != 0)
                return new TextObject("{=fJxnOIHS}Clans that own a settlement are not considered as mercenaries.");
            if (original.GetID() != "S9yOQgb1" && original.GetID() != "9P3atGKL") return original;

            // Only recheck ambiguous refusals. Let vanilla filter out negligible enemies.
            List<IFaction> playerWars, kingdomWars;
            if (vassal) FactionHelper.CanPlayerOfferVassalage(kingdom, out playerWars, out kingdomWars);
            else FactionHelper.CanPlayerOfferMercenaryService(kingdom, out playerWars, out kingdomWars);
            if (playerWars != null && kingdomWars != null && playerWars.Exists(enemy => enemy != kingdom && !kingdomWars.Contains(enemy)))
                return new TextObject("{=BC_Oath_Wars}Your clan is at war with a realm that is at peace with {KINGDOM}.")
                    .SetTextVariable("KINGDOM", kingdom.InformalName);
            return original;
        }

        private static void AttachPromotionHint(ConversationSentence line)
        {
            var visible = line.OnCondition;
            var clickable = line.OnClickableCondition;
            TextObject obstacle = null;
            line.OnCondition = () =>
            {
                obstacle = null;
                if (visible()) return true;
                var speaker = Hero.OneToOneConversationHero;
                var player = Hero.MainHero;
                if (player?.Clan?.IsUnderMercenaryService != true || speaker?.Clan == null || speaker.IsPrisoner
                    || speaker.Clan == player.Clan || speaker.Clan.IsUnderMercenaryService
                    || player.MapFaction != speaker.MapFaction) return false;

                // This separate native line checks the speaker, not the sovereign.
                var models = Campaign.Current.Models;
                int tier = models.ClanTierModel.VassalEligibleTier;
                if (player.Clan.Tier < tier)
                    obstacle = new TextObject("{=D1JTdYt6}Your Clan Tier needs to be {TIER} to become a vassal.")
                        .SetTextVariable("TIER", tier);
                else
                {
                    int minimum = models.DiplomacyModel.MinimumRelationWithConversationCharacterToJoinKingdom;
                    int relation = (int)speaker.GetRelationWithPlayer();
                    if (relation >= minimum) return false;
                    obstacle = RelationHint(speaker, relation, minimum);
                }
                speaker.SetTextVariables();
                return true;
            };
            line.OnClickableCondition = (out TextObject hint) =>
            {
                hint = obstacle;
                return hint == null && (clickable == null || clickable(out hint));
            };
        }

        private static TextObject RelationHint(Hero hero, int relation, int minimum) =>
            new TextObject("{=BC_Oath_Relation}You need a relation of at least {MINIMUM} with {HERO}.{newline}Current relation: {CURRENT}")
                .SetTextVariable("HERO", hero.Name).SetTextVariable("MINIMUM", minimum)
                .SetTextVariable("CURRENT", relation).SetTextVariable("newline", "\n");
    }
}
