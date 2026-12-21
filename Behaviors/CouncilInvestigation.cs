using System;
using System.Collections.Generic;
using SandBox;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.AgentOrigins;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Settlements.Locations;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;

namespace BellumCivile.Behaviors
{
    public sealed partial class PrivyCouncilBehavior
    {
        private readonly IAgent[] _travellers = new IAgent[3];
        private readonly LocationCharacter[] _visitors = new LocationCharacter[3];
        private Location _street;

        private void ClearTravellers(MobileParty party, Settlement site)
        {
            if (party != MobileParty.MainParty || _street == null) return;
            foreach (var visitor in _visitors)
                if (visitor != null && _street.ContainsCharacter(visitor)) _street.RemoveLocationCharacter(visitor);
            Array.Clear(_visitors, 0, _visitors.Length);
            Array.Clear(_travellers, 0, _travellers.Length);
            _street = null;
        }

        private void PlaceTravellers(IMission mission)
        {
            var task = TaskInHand;
            if (task?.Investigation != true || !AtTaskSite(task) || task.Accused != 0) return;
            var street = task.Site.LocationComplex?.GetLocationWithId("center");
            var troop = task.Site.Culture?.BasicTroop;
            if (street == null || troop == null || SandBoxManager.Instance?.AgentBehaviorManager == null) return;
            try
            {
                _street = street;
                for (int i = 0; i < _visitors.Length; i++)
                {
                    if (_visitors[i] != null && street.ContainsCharacter(_visitors[i])) continue;
                    int index = i;
                    var monster = TaleWorlds.Core.FaceGen.GetMonsterWithSuffix(troop.Race, "_settlement");
                    if (monster == null) return;
                    var data = new AgentData(new SimpleAgentOrigin(troop)).Monster(monster);
                    var character = new LocationCharacter(data, SandBoxManager.Instance.AgentBehaviorManager.AddFixedCharacterBehaviors,
                        "alley_" + (i + 1), true, default, ActionSetCode.GenerateActionSetNameWithSuffix(monster, troop.IsFemale, "_villain"),
                        false, isVisualTracked: true, afterAgentCreated: a => _travellers[index] = a);
                    _visitors[i] = character;
                    street.AddCharacter(character);
                }
            }
            catch (Exception ex)
            {
                BellumCivileLogger.Log("Council investigation: using the town inquiry instead of street witnesses. " + ex.Message);
            }
        }

        private int TravellerIndex()
        {
            if (_street == null) return -1;
            var agent = Campaign.Current.ConversationManager.OneToOneConversationAgent;
            return agent == null ? -1 : Array.IndexOf(_travellers, agent);
        }

        // One witness shares the route and another shares the purchase. Only the agent matches both.
        internal static TextObject Testimony(int clue, int suspect, int index)
        {
            int variant = (index - suspect + 3) % 3;
            switch (clue * 3 + variant)
            {
                case 0: return new TextObject("{=BC_SpyA0}It was dark by the time I passed the mill. The innkeeper made a great fuss over a little silver missing from the rim of my coin.");
                case 1: return new TextObject("{=BC_SpyA1}I crossed by the mill after sundown. I slept in the stable in return for tending the horses. I had no coin for a bed.");
                case 2: return new TextObject("{=BC_SpyA2}I paid with a clipped coin, true enough. But I came in by the river gate at noon. Ask the watch.");
                case 3: return new TextObject("{=BC_SpyB0}The north road, at first light. I asked after the old man who works the ferry. Is there some law against that?");
                case 4: return new TextObject("{=BC_SpyB1}I came down the north road at sunrise. I asked for a farrier. My mare had thrown a shoe.");
                case 5: return new TextObject("{=BC_SpyB2}I was looking for the ferryman, yes. I came up from the south with the drovers.");
                case 6: return new TextObject("{=BC_SpyC0}I walked alongside the salt wagons. All I wanted was a little wax to seal a letter home.");
                case 7: return new TextObject("{=BC_SpyC1}I drove one of the salt carts. Bought a leather strap for my harness and nothing else.");
                default: return new TextObject("{=BC_SpyC2}Sealing wax? Aye, I asked for some. I came here on foot a day ahead of the salt merchants.");
            }
        }

        private void RegisterTravellerDialogue(CampaignGameStarter starter)
        {
            starter.AddDialogLine("bc_traveller", "start", "bc_question",
                "{=BC_SpyGreeting}What would you have of me? I have scarcely set foot in this town.",
                () => TravellerIndex() >= 0 && AtTaskSite(TaskInHand), null, 250);
            starter.AddPlayerLine("bc_traveller_question", "bc_question", "bc_account",
                "{=BC_SpyAsk}Tell me how you came here. Who can vouch for you?", null, null);
            starter.AddDialogLine("bc_traveller_account", "bc_account", "bc_accuse", "{=BC_SpyAccount}{BC_TRAVELLER_STORY}",
                () =>
                {
                    int index = TravellerIndex();
                    var task = TaskInHand;
                    if (index < 0 || task == null) return false;
                    MBTextManager.SetTextVariable("BC_TRAVELLER_STORY", Testimony(task.Clue, task.Suspect, index));
                    return true;
                }, () => NoteEvidence(TaskInHand, TravellerIndex()));
            starter.AddPlayerLine("bc_traveller_charge", "bc_accuse", "bc_denial",
                "{=BC_SpyCharge}Your story betrays you. In the Crown's name, lay down your arms.", null, null);
            starter.AddDialogLine("bc_traveller_defy", "bc_denial", "close_window",
                "{=BC_SpyDefy}I will not go to the dungeons on the word of a stranger. Stand aside!", null, () =>
                {
                    var task = TaskInHand;
                    int index = TravellerIndex();
                    if (index < 0 || !AtTaskSite(task)) return;
                    task.Accused = index + 1;
                    Campaign.Current.ConversationManager.ConversationEndOneShot += EndStreetEncounter;
                });
            starter.AddPlayerLine("bc_traveller_leave", "bc_accuse", "close_window",
                "{=BC_SpyGo}That will do. Stay within the gates until I send for you.", null, null);
        }

        private void EndStreetEncounter()
        {
            if (TaskInHand?.Accused > 0 && Mission.Current != null)
            {
                var arena = LocationComplex.Current?.GetLocationWithId("arena");
                if (arena != null) Campaign.Current.GameMenuManager.NextLocation = arena;
                Mission.Current.EndMission();
            }
        }

        private void MeetSuspect(MenuCallbackArgs args)
        {
            var task = TaskInHand;
            if (task?.Investigation != true || task.Accused == 0 || args.MenuContext?.GameMenu?.StringId != "town"
                || !AtTaskSite(task)) return;
            int index = task.Accused - 1;
            task.Accused = 0;
            try
            {
                var arena = task.Site.LocationComplex?.GetLocationWithId("arena");
                string scene = arena?.GetSceneName(task.Site.Town.GetWallLevel());
                if (!string.IsNullOrEmpty(scene) && task.Site.Culture?.BasicTroop != null &&
                    GameStateManager.Current.ActiveState is MapState && Campaign.Current.GameMenuManager.NextLocation == arena)
                {
                    CampaignMission.OpenArenaDuelMission(scene, arena, task.Site.Culture.BasicTroop, false, false,
                        winner => Arrest(task, index, winner == CharacterObject.PlayerCharacter), 150f);
                    return;
                }
            }
            catch (Exception ex) { BellumCivileLogger.Log("Council investigation: missing duel scene. " + ex.Message); }
            Arrest(task, index, true);
        }

        private void NoteEvidence(CouncilBrief task, int index)
        {
            if (task == null || task != TaskInHand || index < 0 || (task.Evidence & (1 << index)) != 0) return;
            task.Evidence |= 1 << index;
            _councilQuest.Record(Testimony(task.Clue, task.Suspect, index));
        }

        // The watch can summon the same witnesses even when an overhaul has no suitable street or arena.
        private void QuestionTravellers(CouncilBrief task)
        {
            var choices = new List<InquiryElement>();
            for (int i = 0; i < 3; i++)
                choices.Add(new InquiryElement(i, new TextObject("{=BC_SpyTraveller}Traveller {N}")
                    .SetTextVariable("N", i + 1).ToString(), null));
            Choose(task, task.Instructions(), choices, chosen =>
            {
                int index = (int)chosen;
                NoteEvidence(task, index);
                InformationManager.ShowInquiry(new InquiryData(task.Title.ToString(),
                    Testimony(task.Clue, task.Suspect, index).ToString(), true, true,
                    new TextObject("{=BC_SpyWarrant}Order an arrest").ToString(),
                    new TextObject("{=BC_SpyNext}Question another").ToString(),
                    () => { if (AtTaskSite(task)) Arrest(task, index, true); },
                    () => { if (AtTaskSite(task)) QuestionTravellers(task); }), true);
            });
        }

        private void Arrest(CouncilBrief task, int index, bool won)
        {
            if (task != TaskInHand || task.Verdict != 0) return;
            task.Verdict = won && task.Suspect == index ? 1 : -1;
            task.GuardReport = true;
        }

        private void PresentWarrant(CouncilBrief task)
        {
            if (InformationManager.IsAnyInquiryActive() || !(Game.Current?.GameStateManager?.ActiveState is MapState)) return;
            task.GuardReport = false;
            var note = new TextObject(task.Verdict > 0
                ? "{=BC_SpyProof}The captain of the watch lays a sealed purse and a letter in cipher before you. \"These were sewn into the lining of the prisoner's coat. Have you a warrant for this arrest?\""
                : "{=BC_SpyMistake}The captain shakes his head. \"We found nothing. Half the town knows who we are looking for by now. Let me see your warrant.\"");
            _councilQuest.Record(note);
            InformationManager.ShowInquiry(new InquiryData(task.Title.ToString(), note.ToString(), true, false,
                new TextObject("{=BC_SpySeal}Show the royal seal").ToString(), null, null, null), true);
        }
    }
}
