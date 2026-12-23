using System;
using System.Collections.Generic;
using HarmonyLib;
using SandBox;
using SandBox.Missions.MissionLogics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.AgentOrigins;
using TaleWorlds.CampaignSystem.Encounters;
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
        private MissionFightHandler _streetFight;
        private const int SuspectEscaped = -2;

        private void ClearTravellers(MobileParty party, Settlement site)
        {
            if (party != MobileParty.MainParty || _street == null) return;
            if (_streetFight != null) EndStreetFight(_streetFight.IsPlayerSideWon);
            foreach (var visitor in _visitors)
                if (visitor != null && _street.ContainsCharacter(visitor)) _street.RemoveLocationCharacter(visitor);
            Array.Clear(_visitors, 0, _visitors.Length);
            Array.Clear(_travellers, 0, _travellers.Length);
            _street = null;
        }

        private static CharacterObject TravellerTemplate(CharacterObject local)
        {
            // Use local faces and equipment without renaming the shared troop or registering a new campaign troop.
            var traveller = new CharacterObject { StringId = "bc_suspicious_traveller" };
            AccessTools.Method(typeof(BasicCharacterObject), "FillFrom").Invoke(traveller, new object[] { local });
            AccessTools.Method(typeof(BasicCharacterObject), "SetName").Invoke(traveller,
                new object[] { new TextObject("{=BC_SpySuspect}Suspicious Traveller") });
            return traveller;
        }

        private void PlaceTravellers(IMission mission)
        {
            var task = TaskInHand;
            if (task?.Investigation != true || !AtTaskSite(task) || _streetFight != null) return;
            var street = task.Site.LocationComplex?.GetLocationWithId("center");
            var local = task.Site.Culture?.BasicTroop;
            if (street == null || local == null || SandBoxManager.Instance?.AgentBehaviorManager == null) return;
            try
            {
                task.Accused = 0;
                _street = street;
                var troop = TravellerTemplate(local);
                var monster = TaleWorlds.Core.FaceGen.GetMonsterWithSuffix(troop.Race, "_settlement");
                if (monster == null) return;
                for (int i = 0; i < _visitors.Length; i++)
                {
                    if (_visitors[i] != null && street.ContainsCharacter(_visitors[i])) continue;
                    int index = i;
                    var data = new AgentData(new SimpleAgentOrigin(troop)).Monster(monster).NoHorses(true);
                    var character = new LocationCharacter(data, SandBoxManager.Instance.AgentBehaviorManager.AddFixedCharacterBehaviors,
                        "alley_" + (i + 1), true, default, ActionSetCode.GenerateActionSetNameWithSuffix(monster, troop.IsFemale, "_villain"),
                        false, isVisualTracked: true, afterAgentCreated: a => _travellers[index] = a);
                    _visitors[i] = character;
                    street.AddCharacter(character);
                }
            }
            catch (Exception ex)
            {
                BellumCivileLogger.Log("Council investigation: could not place the travellers. " + ex);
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
                () => TravellerIndex() >= 0 && _streetFight == null && AtTaskSite(TaskInHand), null, 250);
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
                    Campaign.Current.ConversationManager.ConversationEndOneShot += () => StartStreetFight(task, index);
                });
            starter.AddPlayerLine("bc_traveller_leave", "bc_accuse", "close_window",
                "{=BC_SpyGo}That will do. Stay within the gates until I send for you.", null, null);
        }

        private void StartStreetFight(CouncilBrief task, int index)
        {
            if (!AtTaskSite(task) || _streetFight != null) return;
            var fight = Mission.Current?.GetMissionBehavior<MissionFightHandler>();
            var suspect = _travellers[index] as Agent;
            if (fight == null || fight.IsThereActiveFight() || Agent.Main?.IsActive() != true
                || suspect?.IsActive() != true || suspect.Mission != Mission.Current
                || Mission.Current.PlayerTeam == null || Mission.Current.PlayerEnemyTeam == null)
            {
                MBInformationManager.AddQuickInformation(new TextObject("{=BC_SpyInterrupted}The arrest was interrupted. Confront the traveller again when the streets are quiet."));
                return;
            }
            task.Accused = index + 1;
            _streetFight = fight;
            fight.StartCustomFight(new List<Agent> { Agent.Main }, new List<Agent> { suspect },
                dropWeapons: false, isItemUseDisabled: false,
                onFightEndDelegate: won => Campaign.Current?.GetCampaignBehavior<PrivyCouncilBehavior>()?.EndStreetFight(won));
        }

        private void EndStreetFight(bool won)
        {
            if (_streetFight == null) return;
            _streetFight = null;
            var task = TaskInHand;
            if (task?.Investigation == true && task.Accused > 0) Arrest(task, task.Accused - 1, won);
        }

        private void EndStreetVisit(IMission mission)
        {
            if (_street == null) return;
            // A forced mission exit may bypass the native fight's delayed completion callback.
            if (_streetFight != null && (_streetFight.Mission == null || _streetFight.Mission == mission))
                EndStreetFight(_streetFight.IsPlayerSideWon);
            if (TaskInHand?.Verdict != 0) ClearTravellers(MobileParty.MainParty, Settlement.CurrentSettlement);
            else Array.Clear(_travellers, 0, _travellers.Length);
        }

        private void NoteEvidence(CouncilBrief task, int index)
        {
            if (task == null || task != TaskInHand || index < 0 || (task.Evidence & (1 << index)) != 0) return;
            task.Evidence |= 1 << index;
            _councilQuest.Record(Testimony(task.Clue, task.Suspect, index));
        }

        private void Arrest(CouncilBrief task, int index, bool won)
        {
            if (task != TaskInHand || task.Verdict != 0) return;
            task.Accused = 0;
            task.Verdict = !won ? SuspectEscaped : task.Suspect == index ? 1 : -1;
            task.GuardReport = true;
            _councilQuest.Record(new TextObject(won
                ? "{=BC_SpyResisted}The traveller drew steel rather than submit to arrest. You were forced to kill him. The captain of the watch will meet you at the gates when you leave town."
                : "{=BC_SpyFled}The traveller struck you down and fled. The captain of the watch will meet you at the gates when you leave town."));
        }

        private static TextObject WatchReport(int verdict)
        {
            if (verdict == SuspectEscaped)
                return new TextObject("{=BC_SpyEscape}The captain of the watch meets you at the gate. \"We searched every inn and stable, but there's no trace of the man. By now he could be halfway across the realm.\"");
            return new TextObject(verdict > 0
                ? "{=BC_SpyProof}The captain of the watch draws you aside at the gate. \"We found a letter in cipher sewn into the dead man's coat. You had the right man. May I see the warrant?\""
                : "{=BC_SpyMistake}The captain of the watch stops you at the gate. \"The man you killed was no spy. Our informant saw the one you wanted slip through the gate in the confusion. Let me see your warrant.\"");
        }

        private void PresentWarrant(CouncilBrief task)
        {
            if (Settlement.CurrentSettlement != null || InformationManager.IsAnyInquiryActive()
                || !(Game.Current?.GameStateManager?.ActiveState is MapState map) || map.AtMenu || map.MapConversationActive
                || map.NextIncident != null || PlayerEncounter.Current != null || Campaign.Current.CurrentMenuContext != null) return;
            if (!ValidTask(task)) { CancelTask(); return; }
            var note = WatchReport(task.Verdict);
            InformationManager.ShowInquiry(new InquiryData(task.Title.ToString(), note.ToString(), true, false,
                new TextObject("{=BC_SpySeal}Show the royal seal").ToString(), null,
                () => AnswerWatch(task), null), true);
        }

        private void AnswerWatch(CouncilBrief task)
        {
            if (task != TaskInHand || !task.GuardReport || task.Verdict == 0 || Settlement.CurrentSettlement != null) return;
            if (!ValidTask(task)) { CancelTask(); return; }
            if (Campaign.Current.GetCampaignBehavior<ProxyWarBehavior>()?.ResolveInvestigatedPlot(task) != true)
                CancelTask();
        }
    }
}
