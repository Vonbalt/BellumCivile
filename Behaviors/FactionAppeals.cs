using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Conversation.Persuasion;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    internal static class FactionAppeals
    {
        private static readonly PersuasionArgumentStrength[] Strengths =
        {
            PersuasionArgumentStrength.VeryHard, PersuasionArgumentStrength.Hard, PersuasionArgumentStrength.Normal,
            PersuasionArgumentStrength.Easy, PersuasionArgumentStrength.VeryEasy
        };

        internal static int Interest(float intent, float threshold) =>
            intent >= threshold ? 4 : intent >= threshold * .75f ? 3 : intent >= threshold * .5f ? 2
                : intent >= threshold * .25f ? 1 : 0;

        // Intent already includes loyalty, the ruler's relations and royal marriage ties.
        // Only adjust the particular argument that speaks to this lord's interests.
        internal static PersuasionArgumentStrength Strength(int interest, bool recruiting, int fit, int circumstance) =>
            Strengths[Math.Max(0, Math.Min(4, (recruiting ? interest : 4 - interest) + Math.Sign(fit) + Math.Sign(circumstance)))];

        internal static void AddArguments(CampaignGameStarter starter, string prefix, string variablePrefix,
            string argue, string answer, Func<bool> active, Func<int, PersuasionOptionArgs> argument, Action onUse = null)
        {
            for (int i = 0; i < 4; i++)
            {
                int slot = i;
                string variable = variablePrefix + slot;
                starter.AddPlayerLine(prefix + i, argue, answer, "{=!}{" + variable + "}",
                    () =>
                    {
                        if (!active()) return false;
                        MBTextManager.SetTextVariable(variable, argument(slot).Line);
                        return true;
                    },
                    () =>
                    {
                        onUse?.Invoke();
                        argument(slot).BlockTheOption(true);
                    }, 120 - i,
                    (out TextObject hint) =>
                    {
                        hint = new TextObject("{=9ACJsI6S}Blocked");
                        return active() && !argument(slot).IsBlocked;
                    }, () => argument(slot));
            }
        }

        internal static PersuasionOptionArgs[] Prepare(FactionNegotiation meeting, int interest)
        {
            var faction = meeting.Faction;
            var speaker = meeting.Speaker;
            Clan house = speaker.Clan;
            bool recruit = meeting.Recruiting;
            var traits = PoliticalContextBehavior.For(speaker);
            var power = faction.CalculatePowerProjection();
            int momentum = power.FactionPower >= power.LoyalistPower || faction.Discontent >= 75f ? 1
                : power.FactionPower < power.LoyalistPower * .5f && faction.Discontent < 25f ? -1 : 0;
            bool tied = speaker.GetRelation(meeting.Player) >= BellumCivileConstants.TreasonSolidarityFriendRelationThreshold
                || CivilWarSolidarityHelper.AreCloseDynasticKin(house, meeting.Player.Clan)
                || MarriageAllianceHelper.HasMarriageAlliance(house, meeting.Player.Clan);

            PersuasionOptionArgs Appeal(string text, TraitObject trait, int fit, int circumstance = 0)
            {
                var strength = Strength(interest, recruit, fit, circumstance);
                return new PersuasionOptionArgs(DefaultSkills.Charm, trait, TraitEffect.Positive, strength, false,
                    new TextObject(text), new[] { Tuple.Create(trait, 1) }, false, false, false);
            }

            int cause = Stake(faction, house);
            int prudence = speaker.GetTraitLevel(DefaultTraits.Calculating);
            if (recruit)
            {
                bool vassal = IdeologyBehavior.CalculateHierarchicalRebelLeaderPull(house, faction.Leader)
                    >= BellumCivileConstants.RebelFactionHierarchicalLoyaltyJoinThreshold;
                return new[]
                {
                    tied || vassal
                        ? Appeal("{=BC_Plot_StandByMine}Our houses are bound to one another. I ask you to stand by mine now.",
                            DefaultTraits.Honor, speaker.GetTraitLevel(DefaultTraits.Honor) - traits.Suspicion, 1)
                        : Appeal("{=BC_Plot_Grievances}How much longer must our houses endure the Crown's injustices?",
                            DefaultTraits.Valor, traits.Retribution - traits.Resolve, speaker.GetRelation(meeting.Player) < 0 ? -1 : 0),
                    Appeal("{=BC_Plot_Advancement}Should we prevail, I shall not forget which houses stood with me.",
                        DefaultTraits.Generosity, traits.Ambition - speaker.GetTraitLevel(DefaultTraits.Generosity) - traits.Suspicion),
                    Appeal("{=BC_Plot_Numbers}One voice at court is easily ignored. How many of us can the Crown afford to turn away?",
                        DefaultTraits.Calculating, prudence * momentum, momentum),
                    Appeal(CauseArgument(faction.Type, true), DefaultTraits.Honor, -traits.Resolve, cause)
                };
            }

            int loyaltyToLeader = !meeting.Disbanding && speaker.GetRelation(faction.Leader.Leader)
                >= BellumCivileConstants.TreasonSolidarityFriendRelationThreshold ? 1 : 0;
            return new[]
            {
                Appeal(tied
                    ? "{=BC_Plot_Trust}Our houses have ties beyond the oath you swore me. Can you not put your trust in me?"
                    : "{=BC_Plot_Oath}You gave me your oath of allegiance. I ask that you remember it now.",
                    DefaultTraits.Honor, speaker.GetTraitLevel(DefaultTraits.Honor) - traits.Suspicion, (tied ? 1 : 0) - loyaltyToLeader),
                Appeal(meeting.Disbanding && faction.Members.Count > 1
                    ? "{=BC_Plot_Followers}Others have put their trust in you. Think what it will cost them if we come to blows."
                    : "{=BC_Plot_Peace}Would you see our people suffer for a quarrel between their lords?",
                    DefaultTraits.Mercy, speaker.GetTraitLevel(DefaultTraits.Mercy) - traits.Plunder),
                Appeal("{=BC_Plot_Risk}Consider well what your house stands to lose should this come to blows.",
                    DefaultTraits.Calculating, prudence - speaker.GetTraitLevel(DefaultTraits.Valor), -momentum),
                Appeal(CauseArgument(faction.Type, false), DefaultTraits.Honor, -traits.Retribution - traits.Resolve, -cause)
            };
        }

        private static int Stake(FactionObject faction, Clan house)
        {
            if (house == faction.Leader) return 1;
            switch (faction.Type)
            {
                case FactionType.Independence:
                    return IdeologyBehavior.HasIndependenceStake(house, faction.ParentKingdom) ? 1 : -1;
                case FactionType.InstallRuler:
                    var manager = Campaign.Current.GetCampaignBehavior<FactionManagerBehavior>();
                    if (RoyalistClaimHelper.IsRoyalistSupporterOfClaimant(house, faction.Leader, faction.ParentKingdom, manager)) return 1;
                    if (RoyalistClaimHelper.HasRestorationClaim(house, faction.ParentKingdom, manager)) return -1;
                    return RoyalistClaimHelper.HasKingdomTitleClaim(faction.Leader, faction.ParentKingdom, FeudalClaimStrength.Strong) ? 1 : 0;
                case FactionType.CrownTitleClaim:
                    return FactionManagerBehavior.GetCrownClaimStrength(FeudalTitleBehavior.Instance, faction.Leader, faction.CrownClaimTitle)
                        == FeudalClaimStrength.Strong ? 1 : 0;
                default: return 0;
            }
        }

        private static string CauseArgument(FactionType cause, bool recruit)
        {
            switch (cause)
            {
                case FactionType.Independence: return recruit
                    ? "{=BC_Plot_SelfRule}Why send the fruits of our labour to court when we could govern our own lands?"
                    : "{=BC_Plot_CommonDefence}When an enemy crosses your borders, would you rather face them alone or with the whole realm at your back?";
                case FactionType.InstallRuler: return recruit
                    ? "{=BC_Plot_Rightful}You know my claim to the throne. I ask only that you uphold it."
                    : "{=BC_Plot_Contested}A claim may be pressed in good faith. Is it worth dividing the realm over who wears the crown?";
                case FactionType.CrownTitleClaim: return recruit
                    ? "{=BC_Plot_Precedent}If the Crown can set aside my claim today, what assurance have you that yours will be heard tomorrow?"
                    : "{=BC_Plot_TitleHearing}I will hear the claim on its merits. Must every lord at court take sides over it?";
                default: return recruit
                    ? "{=BC_Plot_StepDown}The realm deserves a better ruler. Stand with me when I ask our liege to step down."
                    : "{=BC_Plot_Amends}If I have done you wrong, tell me how I might put it right. Must I give up my crown for that?";
            }
        }
    }
}
