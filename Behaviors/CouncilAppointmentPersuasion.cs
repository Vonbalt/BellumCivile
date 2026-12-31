using System;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Conversation;
using TaleWorlds.CampaignSystem.Conversation.Persuasion;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    public sealed partial class CouncilAppointmentDeliberationBehavior
    {
        private void RegisterAppointmentPersuasion(CampaignGameStarter starter)
        {
            const string opening = "council_appointment_opening", choices = "bc_appointment_arguments", result = "council_appointment_persuasion_result";
            starter.AddDialogLine(opening, opening, choices,
                "{=BC_Office_Hear}Very well. What would the realm gain by such an appointment?", null, null);
            for (int i = 0; i < _appointmentArguments.Length; i++)
            {
                int slot = i;
                starter.AddPlayerLine(choices + i, choices, result, "{BC_OFFICE_ARG_" + i + "}",
                    () =>
                    {
                        MBTextManager.SetTextVariable("BC_OFFICE_ARG_" + slot, AppointmentArgumentText(slot));
                        return true;
                    }, () => _appointmentArguments[slot].BlockTheOption(true), 120 - i,
                    (out TextObject hint) => DeliberationDialogueHelper.Clickable(!_appointmentArguments[slot].IsBlocked, out hint),
                    () => _appointmentArguments[slot]);
            }
            starter.AddPlayerLine(choices + "_leave", choices, "lord_pretalk",
                "{=BC_Office_Withdraw}I shall trouble you no further.", null, () =>
                {
                    if (_appointmentArguments.Any(a => a.IsBlocked)) ApplyPersuasionFailure();
                    else { ConversationManager.EndPersuasion(); ClearConversation(); }
                }, 50);
            starter.AddDialogLine(result + "_closed", result, "lord_pretalk",
                "{=BC_Office_Closed}It seems the matter has passed out of our hands.",
                () => !PersuasionClickable(out _) || !CanSelectCandidate(_selectedCandidate)
                    || !_pendingVoteDate.ContainsKey(BuildPendingKey(_conversationKingdom, _conversationOffice)),
                () => { ConversationManager.EndPersuasion(); ClearConversation(); }, 200);
            string verdict = DeliberationDialogueHelper.AddFinalReaction(starter, result, AppointmentFailed);
            starter.AddDialogLine(result + "_yes", verdict, "lord_pretalk",
                "{=BC_Office_Won}You have made your case. When the names are called, my house will speak for your choice.",
                () => ConversationManager.GetPersuasionProgressSatisfied(), ApplyPersuasionSuccess, 120);
            starter.AddDialogLine(result + "_no", verdict, "lord_pretalk",
                "{=BC_Office_Lost}I have heard you out. On this matter I shall keep my own counsel.",
                AppointmentFailed, ApplyPersuasionFailure, 110);
            starter.AddDialogLine(result + "_more", result, choices,
                "{=BC_Office_More}That is worth weighing. What else can you tell me?", null, null);
        }

        private bool AppointmentFailed() => ConversationManager.GetPersuasionIsFailure()
            || ConversationManager.GetPersuasionChosenOptions()?.LastOrDefault()?.Item2 == PersuasionOptionResult.CriticalFailure
            || _appointmentArguments.All(a => a.IsBlocked);

        private TextObject AppointmentArgumentText(int slot)
        {
            if (slot == 0)
            {
                switch (_conversationOffice)
                {
                    case Chaplaincy.Seat when Chaplaincy.Enabled:
                        return new TextObject("{=BC_Office_Chaplain}When even kin will not share a table, we need a chaplain whose counsel both would hear. I know of no better choice.");
                    case PrivyCouncilOffice.Marshal:
                        return new TextObject("{=BC_Office_Marshal}An army of proud lords is a harder thing to lead than a company of spears. We need someone they will follow.");
                    case PrivyCouncilOffice.Seneschal:
                        return new TextObject("{=BC_Office_Seneschal}When the granaries run low, fine speeches will not feed our towns. Let us put their keeping in capable hands.");
                    case PrivyCouncilOffice.Spymaster:
                        return new TextObject("{=BC_Office_Spymaster}A loose tongue at council can cost us a castle. I would trust this choice with the very keys to my gates.");
                    case PrivyCouncilOffice.Chancellor:
                        return new TextObject("{=BC_Office_Chancellor}How many feuds might we spare our children if we had a voice at court that both sides would heed?");
                    default:
                        return new TextObject("{=BC_Office_Counsel}The Crown has flatterers enough. Let us give it a voice that will speak plainly, even when the truth is unwelcome.");
                }
            }
            if (slot == 1) return new TextObject("{=BC_Office_Justice}We ask our vassals to serve faithfully. What is that faith worth if we pass over good service whenever a friend asks a favour?");
            if (slot == 2) return new TextObject("{=BC_Office_Accord}If our two houses speak with one voice, the others may yet set their quarrels aside. Let us give them cause to do so.");
            return new TextObject(_selectedCandidate == Clan.PlayerClan
                ? "{=BC_Office_FavourSelf}Give me your voice today, and when next your house has business before the council, you shall have my ear."
                : _selectedCandidate == _conversationVoter
                ? "{=BC_Office_FavourYou}Why leave your affairs to the good offices of others when you could speak for your house in council yourself?"
                : "{=BC_Office_FavourOther}A friend at the council table is worth a dozen in the hall outside. Let us give {NAME} cause to remember us.")
                .SetTextVariable("NAME", _selectedCandidate.Leader.Name);
        }

        private void StartAppointmentPersuasion()
        {
            PoliticalContextBehavior.Parley();
            var council = Campaign.Current.GetCampaignBehavior<PrivyCouncilBehavior>();
            float Merit(Clan house) => CouncilAppointmentNominationHelper.ScoreCandidate(
                _conversationVoter, house, _conversationKingdom, _conversationOffice, council)?.Score ?? 0f;
            float gap = Merit(_conversationNominee) - Merit(_selectedCandidate);
            var lord = _conversationVoter.Leader;
            var traits = new[] { DefaultTraits.Calculating, DefaultTraits.Honor, DefaultTraits.Mercy, DefaultTraits.Generosity };
            var strengths = new[] { PersuasionArgumentStrength.ExtremelyEasy, PersuasionArgumentStrength.VeryEasy,
                PersuasionArgumentStrength.Easy, PersuasionArgumentStrength.Normal, PersuasionArgumentStrength.Hard,
                PersuasionArgumentStrength.VeryHard, PersuasionArgumentStrength.ExtremelyHard };
            for (int i = 0; i < traits.Length; i++)
            {
                int fit = lord.GetTraitLevel(traits[i]);
                if (i == 0)
                {
                    float competence = PrivyCouncilBehavior.CalculateCompetence(_selectedCandidate.Leader, _conversationOffice);
                    fit += competence >= 70f ? 1 : competence < 30f ? -1 : 0;
                }
                if (i == 3) fit = Math.Max(-fit, lord.GetTraitLevel(DefaultTraits.Calculating));
                int step = ElectionLobbyingRules.Difficulty(gap, Hero.MainHero.GetRelation(lord), fit,
                    _conversationNominee == _conversationVoter && _selectedCandidate != _conversationVoter, false);
                _appointmentArguments[i] = new PersuasionOptionArgs(DefaultSkills.Charm, traits[i],
                    i == 3 ? TraitEffect.Negative : TraitEffect.Positive, strengths[3 + step], false, AppointmentArgumentText(i),
                    new Tuple<TraitObject, int>[0], false, false, false);
            }
            ConversationManager.StartPersuasion(2, 1, 0, 2, 1, 0, PersuasionDifficulty.Medium);
        }
    }
}
