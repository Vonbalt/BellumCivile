using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    public sealed partial class CompanionLoyaltyBehavior
    {
        private IMission _sparring;
        private CharacterObject _winner;

        private static string ArenaScene(Settlement place)
        {
            if (place?.IsTown != true) return null;
            var name = place.LocationComplex?.GetLocationWithId("arena")?.GetSceneName(place.Town.GetWallLevel());
            return string.IsNullOrWhiteSpace(name) ? null : name;
        }

        private void BeginSpar(CompanionRequestQuest q)
        {
            var place = Settlement.CurrentSettlement;
            var scene = ArenaScene(place);
            if (scene == null || CampaignMission.Current != null) return;
            _winner = null;
            // Native arena duels use the contestants' own kits, equal health and unconscious knockouts.
            _sparring = CampaignMission.OpenArenaDuelMission(scene, place.LocationComplex.GetLocationWithId("arena"),
                q.QuestGiver.CharacterObject, false, false, RecordWinner, 100f);
        }

        // The game holds this callback in a static field until an agent falls. Don't capture a campaign here.
        private static void RecordWinner(CharacterObject winner)
        {
            var owner = Current;
            if (owner != null && owner._sparring != null && owner._sparring == TaleWorlds.MountAndBlade.Mission.Current)
                owner._winner = winner;
        }

        private void EndSpar(IMission mission)
        {
            if (_sparring == null || mission != _sparring) return;
            _sparring = null;
            if (!ReadyFor(CampFavor.Spar) || _winner == null) return;
            var s = Find(_outing.QuestGiver);
            bool won = _winner == CharacterObject.PlayerCharacter;
            if (!won && _winner != _outing.QuestGiver.CharacterObject) return;
            _winner = null;
            if (s != null) s.Reminiscence = won ? "lost" : "won";
            Fulfil(won
                ? "{=BC_Fire_Victor}I won our bout. As we left the sand my companion caught my wrist. \"There! That's the turn I meant. Show me that again, slowly this time.\""
                : "{=BC_Fire_Defeat}I lost our bout. A hand reached down to pull me up. \"I'll be insufferable company for the next few days, Captain. You have only yourself to blame.\"");
        }

        private bool CanDebate() => _outing != null && Partner != null && _outing.QuestGiver == Partner &&
            (ReadyFor(CampFavor.History) || ReadyFor(CampFavor.Tactics));

        private void RegisterDebate(CampaignGameStarter c)
        {
            foreach (string token in new[] { "hero_main_options", "companion_role" })
                c.AddPlayerLine("bc_debate_" + token, token, "bc_debate_question",
                    "{=BC_Fire_Debate}I've a moment now. What was it you wished to discuss?", CanDebate, null, 140);
            c.AddDialogLine("bc_debate_question", "bc_debate_question", "bc_debate_choices", Reply,
                () => CanDebate() && Say(new TextObject(DebateQuestion())), null);
            for (int i = 0; i < 3; i++)
            {
                int choice = i;
                string key = "BC_DEBATE_" + i;
                c.AddPlayerLine("bc_debate_" + i, "bc_debate_choices", "bc_debate_end_" + i, "{=!}{" + key + "}",
                    () => CanDebate() && Say(new TextObject(DebateChoice(choice)), key), null, 130 - i);
                c.AddDialogLine("bc_debate_end_" + i, "bc_debate_end_" + i, "hero_main_options", Reply,
                    () => CanDebate() && Say(new TextObject(DebateResponse(choice))), () => Fulfil());
            }
        }

        private string DebateQuestion()
        {
            if (_outing.Favor == CampFavor.Tactics)
            {
                var s = Find(Partner);
                if (s != null && s.LastAct == CampIssue.Triumph && Now - s.WitnessDay < 30)
                    return "{=BC_Fire_Outnumbered}I've been thinking about that fight we won against the odds. Suppose next time we break their left and our lads scatter in pursuit. Then I spot fresh horsemen coming at our right. Where do you want me?";
                return "{=BC_Fire_TacticsQ}These stones are our line. The enemy breaks here, on the left. Half our lads run after them. Over here on the right I can see fresh horsemen, still some way off. What would you have me do?";
            }
            if (_tales.Contains("town_V3") && !BellumWorldProfile.Current.IsActive)
                return "{=BC_Fire_OsricQ}I've been thinking about the surrender of Paravenos to Osric. Suppose you'd sworn to hold those gates, but your senators ordered you to open them to spare the town. To whom did you owe your sword?";
            return "{=BC_Fire_HistoryQ}A captain swears to hold a town for his king. The king marches away. Food runs short. The elders bargain for the lives of the townsfolk and order him to open the gates. To whom does he owe his sword?";
        }

        private string DebateChoice(int i)
        {
            if (_outing.Favor == CampFavor.Tactics)
                return i == 0 ? "{=BC_Fire_Right}Close up on the right. Let the runners find their own way back."
                    : i == 1 ? "{=BC_Fire_Left}Go with the pursuit. Make sure those men stay beaten."
                    : "{=BC_Fire_Horn}Sound the recall. I'd have every shield in place before those riders come.";
            return i == 0 ? "{=BC_Fire_Oath}To the one who took his oath. He must bar the gates."
                : i == 1 ? "{=BC_Fire_Folk}To the folk whose lives he's guarding. Open the gates."
                : "{=BC_Fire_Terms}Offer himself as a hostage until his lord can be reached.";
        }

        private string DebateResponse(int choice)
        {
            var traits = PoliticalContextBehavior.For(Partner);
            if (_outing.Favor == CampFavor.Tactics)
            {
                bool bold = Trait(Partner, DefaultTraits.Valor) > 0 || traits.Resolve > 0;
                if (choice == 1) return bold
                    ? "{=BC_Fire_Press}Aye! Give them time to breathe and they'll remember they outnumber us. I thought you'd see it my way."
                    : "{=BC_Fire_Flank}Then I'll take my fastest men. I want to be on the way back before those riders find our flank.";
                if (choice == 0) return "{=BC_Fire_Fold}So we make the line shorter and twice as deep. I'd put the longest spears here, just behind your shoulder.";
                return bold ? "{=BC_Fire_Chance}And let the enemy rally? I'd have cursed that horn. Still, it's good to know what you'll expect of me."
                    : "{=BC_Fire_Ranks}Good. I've seen more men killed chasing a victory than winning one. I'll teach the new hands the call.";
            }
            if (choice == 2) return "{=BC_Fire_Hostage}I'd have called that a clever bargain, sitting here by the fire. I wonder whether I'd have the courage to walk out alone.";
            bool oath = Trait(Partner, DefaultTraits.Honor) + traits.Fidelity > Trait(Partner, DefaultTraits.Mercy);
            return choice == 0
                ? oath ? "{=BC_Fire_Bar}Aye. How can a lord entrust a gate to a man if the key belongs to whoever last spoke to him?"
                    : "{=BC_Fire_Hungry}And every morning he'd have to walk past the hungry children on his way to the wall. I couldn't do it."
                : oath ? "{=BC_Fire_Price}I think I'd have called him a traitor. I'm glad to have heard the case for him from someone I'd follow."
                    : "{=BC_Fire_Lives}I thought so too. What use is keeping faith with a lord if you leave him an empty town?";
        }
    }
}
