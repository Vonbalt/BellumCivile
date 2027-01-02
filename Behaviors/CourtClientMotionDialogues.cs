using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.BarterSystem;
using TaleWorlds.CampaignSystem.BarterSystem.Barterables;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Conversation;
using TaleWorlds.CampaignSystem.Conversation.Persuasion;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    public sealed partial class CourtAgendaBehavior
    {
        private CourtAgendaRecord _clientLobbyAgenda;
        private MotionSurvey _clientSurvey;
        private Hero _clientLobbySpeaker;
        private bool _clientLobbyApprove;
        private double _clientLobbyResistance;
        private readonly PersuasionOptionArgs[] _clientLobbyArguments = new PersuasionOptionArgs[3];

        private const string ClientLobbyLeave = "{=BC_Deliberation_Back}Never mind. Let us speak of something else.";
        private const string ClientLobbyStale = "{=BC_ClientLobbyStale}That matter is no longer before us. There is nothing left to settle.";
        private static readonly string[][] ClientLobbyArgumentTexts =
        {
            new[] {
                "{=BC_ClientLobbyIntegrateHonor}Their lords would keep their lands. Better to bind them by the same oaths as ours than leave their allegiance in doubt.",
                "{=BC_ClientLobbyIntegrateMercy}Think of those who would suffer if the old quarrel began again. Give their houses a place among ours.",
                "{=BC_ClientLobbyIntegratePrudence}One crown can muster its own lords without bargaining for every levy." },
            new[] {
                "{=BC_ClientLobbyKeepHonor}They have kept their oaths. Why repay that service by taking away their crown?",
                "{=BC_ClientLobbyKeepMercy}It is their villages that will pay if we drive their lords to take up arms.",
                "{=BC_ClientLobbyKeepPrudence}We gain little by making new rivals for every fief and office." },
            new[] {
                "{=BC_ClientLobbyPunishHonor}An oath must count for something. If we let them defy it openly, none of our sworn lords will take it seriously.",
                "{=BC_ClientLobbyPunishMercy}If they rise in their own time, it will be our border villages that suffer first.",
                "{=BC_ClientLobbyPunishPrudence}If we wait until they have chosen their ground, we shall fight on their terms." },
            new[] {
                "{=BC_ClientLobbySpareHonor}Let them bear the blame if they break the peace. There is no honor in doing it for them.",
                "{=BC_ClientLobbySpareMercy}Think of the families who will bury the men we send. The client has yet to raise a sword against us.",
                "{=BC_ClientLobbySparePrudence}Save our strength for a war that wins us more than the obedience we already have." },
            new[] {
                "{=BC_ExchangeForHonor}Those who took up arms at our call deserve more than to be left to buy their own freedom.",
                "{=BC_ExchangeForMercy}Think of the families on both sides waiting for word. We could send their kin home today.",
                "{=BC_ExchangeForPrudence}Every captain we bring home can muster a fresh company. What use is a captive to us beside that?" },
            new[] {
                "{=BC_ExchangeAgainstHonor}Our lords won those captives at the risk of their lives. By what right do we give away their ransoms?",
                "{=BC_ExchangeAgainstMercy}Many a widow looks to her lord for bread. A good ransom could keep those families through winter.",
                "{=BC_ExchangeAgainstPrudence}We may trade one for one and still come off worse. Think what their best captains could do once free." }
        };
        private static readonly PersuasionArgumentStrength[] ClientLobbyArgumentStrengths =
        {
            PersuasionArgumentStrength.ExtremelyEasy, PersuasionArgumentStrength.VeryEasy, PersuasionArgumentStrength.Easy,
            PersuasionArgumentStrength.Normal, PersuasionArgumentStrength.Hard, PersuasionArgumentStrength.VeryHard,
            PersuasionArgumentStrength.ExtremelyHard
        };

        private void RegisterClientMotionDialogues(CampaignGameStarter starter)
        {
            const string prefix = "bc_client_lobby";
            const string pick = prefix + "_pick", answer = prefix + "_answer", choices = prefix + "_choices";
            const string ask = prefix + "_ask", methods = prefix + "_methods", argue = prefix + "_argue", result = prefix + "_result";
            const string bargain = prefix + "_bargain", barter = prefix + "_barter";
            MotionSurvey.Register(starter, choices, () => _clientSurvey);
            starter.AddPlayerLine(prefix + "_integration", "hero_main_options", answer,
                "{=BC_ClientLobbyAskIntegration}What do you make of the Crown's proposal to bring {BC_CLIENT_LOBBY_CLIENT} into our realm?",
                () => ShowSingleClientMotion(true), SelectSingleClientMotion, 100);
            starter.AddPlayerLine(prefix + "_expedition", "hero_main_options", answer,
                "{=BC_ClientLobbyAskExpedition}What do you make of the Crown's proposal to take up arms against {BC_CLIENT_LOBBY_CLIENT}?",
                () => ShowSingleClientMotion(false), SelectSingleClientMotion, 100);
            starter.AddPlayerLine(prefix + "_exchange", "hero_main_options", answer,
                "{=BC_ExchangeAsk}What say you to the proposed exchange of prisoners with {BC_CLIENT_LOBBY_CLIENT}?",
                () => ShowSingleClientMotion(false, true), SelectSingleClientMotion, 100);
            starter.AddPlayerLine(prefix + "_multiple", "hero_main_options", pick + "_prompt",
                "{=BC_ClientLobbyAskBusiness}I would speak with you about the business before the Crown.",
                () => ClientMotionsForLobby(Hero.OneToOneConversationHero).Skip(1).Any(), null, 100);
            starter.AddDialogLine(pick + "_prompt", pick + "_prompt", pick,
                "{=BC_ClientLobbyWhichMotion}Which matter did you have in mind?", null,
                () => ConversationSentence.SetObjectsToRepeatOver(ClientMotionsForLobby(Hero.OneToOneConversationHero).ToList()));
            starter.AddRepeatablePlayerLine(pick + "_motion", pick, answer,
                "{=BC_ClientLobbyPickMotion}{BC_CLIENT_LOBBY_MOTION} (vote on {BC_CLIENT_LOBBY_DATE})",
                "{=BC_ClientLobbyOtherMotions}What of the other motions?", pick + "_next",
                ShowClientMotionOption, () => SelectClientMotion(ConversationSentence.SelectedRepeatObject as CourtAgendaRecord), 120);
            starter.AddDialogLine(pick + "_next", pick + "_next", pick,
                "{=BC_ClientLobbyWhichMotion}Which matter did you have in mind?", null, null);
            starter.AddDialogLine(answer + "_closed", answer, "lord_pretalk", ClientLobbyStale, () => !ClientLobbyLive(), ClearClientLobby, 200);
            starter.AddDialogLine(answer + "_pledged_for", answer, choices,
                "{=BC_ClientLobbyPledgedFor}My word is given. I shall speak for the motion when it comes before the Crown.",
                () => ClientLobbyLive() && ClientMotionPledge(_clientLobbyAgenda, _clientLobbySpeaker.Clan) == 1, null, 150);
            starter.AddDialogLine(answer + "_pledged_against", answer, choices,
                "{=BC_ClientLobbyPledgedAgainst}My word is given. I shall speak against the motion when it comes before the Crown.",
                () => ClientLobbyLive() && ClientMotionPledge(_clientLobbyAgenda, _clientLobbySpeaker.Clan) == -1, null, 150);
            starter.AddDialogLine(answer + "_opinion", answer, choices,
                "{=BC_ClientLobbyOpinion}{BC_CLIENT_LOBBY_STANCE} {BC_CLIENT_LOBBY_REASON}", SetClientLobbyOpinion, null, 100);
            starter.AddPlayerLine(choices + "_for", choices, ask,
                "{=BC_ClientLobbyRequestFor}I ask you to lend your voice to the motion.",
                ClientLobbyCanAsk, () => _clientLobbyApprove = true, 120);
            starter.AddPlayerLine(choices + "_against", choices, ask,
                "{=BC_ClientLobbyRequestAgainst}I ask you to speak against the motion.",
                ClientLobbyCanAsk, () => _clientLobbyApprove = false, 110);
            starter.AddDialogLine(ask + "_closed", ask, "lord_pretalk", ClientLobbyStale, () => !ClientLobbyLive(), ClearClientLobby, 200);
            starter.AddDialogLine(ask, ask, methods,
                "{=BC_ClientLobbyHearYou}And why should I give you my word on that?", null, null);
            starter.AddPlayerLine(methods + "_persuade", methods, argue + "_intro",
                "{=BC_ClientLobbyMakeCase}Hear me out. I believe I can make the case.", null, StartClientLobbyPersuasion, 120, ClientLobbyPersuasionClickable, null);
            starter.AddPlayerLine(methods + "_barter", methods, bargain,
                "{=BC_ClientLobbyBargain}There may be a private arrangement that would satisfy us both.",
                null, null, 110, ClientLobbyBribeClickable, null);
            starter.AddPlayerLine(methods + "_back", methods, answer,
                "{=BC_ClientLobbyReconsider}Let us speak again of how you mean to vote.", null, null, 100);
            starter.AddDialogLine(bargain + "_closed", bargain, "lord_pretalk", ClientLobbyStale, () => !ClientLobbyLive(), ClearClientLobby, 200);
            starter.AddDialogLine(bargain, bargain, barter,
                "{=BC_ClientLobbyBargainReply}I will hear your terms. But my word would bind me on this vote alone.", null, null);
            starter.AddPlayerLine(barter + "_open", barter, "lord_pretalk",
                "{=BC_PolicyDelib_DiscussTerms}Let us discuss terms.", null, LaunchClientLobbyBarter, 120, ClientLobbyBribeClickable, null);
            foreach (string token in new[] { pick, choices, methods, barter })
                starter.AddPlayerLine(token + "_leave", token, "lord_pretalk", ClientLobbyLeave, null, ClearClientLobby, 50);
            starter.AddDialogLine(argue + "_intro", argue + "_intro", argue,
                "{=BC_PolicyDelib_PersuasionResponse}You may try. What argument do you offer?", null, null);
            for (int i = 0; i < _clientLobbyArguments.Length; i++)
            {
                int slot = i;
                starter.AddPlayerLine(argue + "_" + i, argue, result,
                    "{=BC_ClientLobbyArgument}{BC_CLIENT_LOBBY_ARGUMENT}",
                    () => SetClientLobbyArgument(slot), () => ClientLobbyArgument(slot).BlockTheOption(true), 120 - i,
                    (out TextObject hint) => DeliberationDialogueHelper.Clickable(ClientLobbyLive() && !ClientLobbyArgument(slot).IsBlocked, out hint),
                    () => ClientLobbyArgument(slot));
            }
            starter.AddPlayerLine(argue + "_leave", argue, "lord_pretalk", ClientLobbyLeave, null, EndClientLobbyPersuasion, 50);
            starter.AddDialogLine(result + "_closed", result, "lord_pretalk", ClientLobbyStale,
                () => !ClientLobbyPersuasionClickable(out _), EndClientLobbyPersuasion, 200);
            string verdict = DeliberationDialogueHelper.AddFinalReaction(starter, result, ClientLobbyPersuasionLost);
            starter.AddDialogLine(result + "_for", verdict, "lord_pretalk",
                "{=BC_ClientLobbyPersuadedFor}Very well. When the vote is called, I shall speak in favor.",
                () => _clientLobbyApprove && ConversationManager.GetPersuasionProgressSatisfied(), SecureClientLobbyPersuasion, 150);
            starter.AddDialogLine(result + "_against", verdict, "lord_pretalk",
                "{=BC_ClientLobbyPersuadedAgainst}Very well. When the vote is called, I shall speak against it.",
                () => !_clientLobbyApprove && ConversationManager.GetPersuasionProgressSatisfied(), SecureClientLobbyPersuasion, 150);
            starter.AddDialogLine(result + "_failed", verdict, "lord_pretalk",
                "{=BC_ClientLobbyNotPersuaded}I have heard you out, but you have not changed my mind.", ClientLobbyPersuasionLost,
                () => { CommitClientMotionPledge(_clientLobbyAgenda, _clientLobbySpeaker, _clientLobbyApprove, false, failed: true); EndClientLobbyPersuasion(); }, 140);
            starter.AddDialogLine(result + "_continue", result, argue,
                "{=BC_PolicyDelib_PersuasionContinue}You have not convinced me yet. What else can you say?", null, null);
        }

        private bool ShowSingleClientMotion(bool integration, bool exchange = false)
        {
            var motions = ClientMotionsForLobby(Hero.OneToOneConversationHero).Take(2).ToArray();
            if (motions.Length != 1 || IsExchange(motions[0]) != exchange || IsIntegratingClient(motions[0]) != integration) return false;
            MBTextManager.SetTextVariable("BC_CLIENT_LOBBY_CLIENT", exchange ? motions[0].Exchange.Target.Name : motions[0].ClientMotion.Client.Name);
            return true;
        }

        private void SelectSingleClientMotion() => SelectClientMotion(ClientMotionsForLobby(Hero.OneToOneConversationHero).FirstOrDefault());
        private void SelectClientMotion(CourtAgendaRecord agenda)
        {
            ClearClientLobby();
            _clientLobbyAgenda = agenda;
            _clientLobbySpeaker = Hero.OneToOneConversationHero;
            if (agenda == null) return;
            int Promise(Clan voter)
            {
                int pledge = ClientMotionPledge(agenda, voter);
                return IsClientMotionPromise(pledge) ? pledge : 0;
            }
            string PledgeKey(Clan voter) => VotePledgeService.ClientMotionKey(agenda.Realm, agenda.IntegrationId, voter);
            if (IsExchange(agenda))
            {
                var plan = PrisonerExchange.Read(agenda.Realm, agenda.Exchange.Target);
                if (plan == null) return;
                _clientSurvey = new MotionSurvey(agenda.Realm, "{=BC_Preview_Swap}Offer an exchange", "{=BC_Preview_Hold}Keep the captives",
                    house => house == agenda.Sponsor ? 1 : PrisonerExchangeDecision.Opinion(plan, house).Stance, Promise, PledgeKey,
                    "{=BC_Preview_ExchangeYes}Many a house has an empty chair at its table. Most would gladly forgo a ransom to see their kin come home.",
                    "{=BC_Preview_ExchangeNo}Those who took the prisoners have been busy at court. Few now seem willing to give them up in exchange.",
                    "{=BC_Preview_ThinSwap}Many would trade captives gladly. I have seen men go from door to door begging others to speak for the exchange. Their own word carries little weight just now.",
                    "{=BC_Preview_ThinHold}There is much talk of the ransoms we would forgo. But some of those counting the silver have few friends left who owe them a favour.");
                return;
            }

            bool integrate = IsIntegratingClient(agenda);
            Kingdom client = agenda.ClientMotion.Client;
            var common = ClientMotionSharedOpinion(agenda.Realm, client, integrate);
            _clientSurvey = new MotionSurvey(agenda.Realm,
                integrate ? "{=BC_Preview_Integrate}Unite the realms" : "{=BC_Preview_Expedition}Send an expedition",
                integrate ? "{=BC_Preview_Separate}Keep the realms apart" : "{=BC_Preview_Stay}Stay the Crown's hand",
                house => house == agenda.Sponsor ? 1 : CourtClientMotionDecision.AddVoterOpinion(common, house, client, integrate).Stance, Promise, PledgeKey,
                integrate ? "{=BC_Preview_JoinYes}Most are ready to welcome their lords to our council. They say it is time those who owe us fealty lived under our laws as well."
                    : "{=BC_Preview_PunishYes}There is a great deal of rattling of swords at court. Many fear that if one oath goes unheeded, others will soon follow.",
                integrate ? "{=BC_Preview_JoinNo}Our lords are content enough to take their tribute. Sharing the honours and offices of the realm with them is another matter."
                    : "{=BC_Preview_PunishNo}Most would send an envoy before they send an army. I doubt the Crown will find many eager to ride on this errand.",
                integrate ? "{=BC_Preview_ThinJoin}Many speak of bringing both realms under one law. Some have little influence left to spend on it, though. I would not make room at the council table just yet."
                    : "{=BC_Preview_ThinPunish}You would think from the talk in the hall that we march at dawn. Yet some who cry loudest for punishment have little sway in council.",
                integrate ? "{=BC_Preview_ThinSeparate}Most would rather take the tribute and leave those lords to their own affairs. Whether they still have the influence to keep them out of our council is another question."
                    : "{=BC_Preview_ThinStay}Many would sooner send a letter than a levy. But some of those urging restraint have few favours left to call in.");
        }

        private static bool ShowClientMotionOption()
        {
            if (!(ConversationSentence.CurrentProcessedRepeatObject is CourtAgendaRecord agenda)) return false;
            MBTextManager.SetTextVariable("BC_CLIENT_LOBBY_MOTION", ExecutiveObjectiveText(agenda));
            MBTextManager.SetTextVariable("BC_CLIENT_LOBBY_DATE", new TextObject(agenda.VoteDate.ToString()));
            return true;
        }

        private void ClearClientLobby()
        {
            _clientLobbyAgenda = null;
            _clientSurvey = null;
            _clientLobbySpeaker = null;
            Array.Clear(_clientLobbyArguments, 0, _clientLobbyArguments.Length);
        }

        private bool ClientLobbyLive() => _clientLobbySpeaker == Hero.OneToOneConversationHero
            && CanLobbyClientMotion(_clientLobbyAgenda, _clientLobbySpeaker);
        private bool ClientLobbyCanAsk() => ClientLobbyLive() && !IsClientMotionPromise(ClientMotionPledge(_clientLobbyAgenda, _clientLobbySpeaker.Clan));

        private bool SetClientLobbyOpinion()
        {
            if (!ClientLobbyLive()) return false;
            var opinion = ClientMotionOpinionFor(_clientLobbyAgenda, _clientLobbySpeaker.Clan);
            var stance = opinion.Stance;
            MBTextManager.SetTextVariable("BC_CLIENT_LOBBY_STANCE", new TextObject(stance > 0
                ? "{=BC_ClientLobbyLeanFor}I am inclined to speak for it."
                : stance < 0 ? "{=BC_ClientLobbyLeanAgainst}I am inclined to speak against it."
                : "{=BC_ClientLobbyUndecided}I have yet to make up my mind. Both courses have their merits."));
            MBTextManager.SetTextVariable("BC_CLIENT_LOBBY_REASON", new TextObject(IsExchange(_clientLobbyAgenda)
                ? ExchangeMotive(opinion.Reason, stance > 0) : ClientLobbyMotive(opinion.Reason, IsIntegratingClient(_clientLobbyAgenda), stance > 0)));
            return true;
        }

        private static string ExchangeMotive(ClientMotionMotive reason, bool approve)
        {
            switch (reason)
            {
                case ClientMotionMotive.ExchangeFamily: return "{=BC_ExchangeKin}My own kin are among those who would come home.";
                case ClientMotionMotive.ExchangeFriend: return "{=BC_ExchangeFriend}There is a dear friend of mine on that list. I would see us reunited.";
                case ClientMotionMotive.ExchangeCaptor: return "{=BC_ExchangeCaptor}It is easy to be generous when it is my house that must forgo the ransom.";
                case ClientMotionMotive.ExchangePeace: return "{=BC_ExchangePeace}We have made our peace. It is time those taken in the fighting came home.";
                case ClientMotionMotive.ExchangeMercy: return approve
                    ? "{=BC_ExchangeMercy}I would spare our captives another night in chains, theirs as well as ours."
                    : "{=BC_ExchangeCruel}Let them sit in irons a while longer. They may learn something from it.";
                case ClientMotionMotive.ExchangeFront: return approve
                    ? "{=BC_ExchangeLosing}The war goes against us. We need every captain we can get back."
                    : "{=BC_ExchangeWinning}We have the upper hand. Why give them back their captains now?";
                case ClientMotionMotive.CourtFaction: return approve
                    ? "{=BC_ExchangeFreedom}A house should not have to sell its last acre to ransom a son who fought for us all."
                    : "{=BC_ExchangeGlory}Our victories were dearly bought. I would not give up the spoils so readily.";
                default: return string.Empty;
            }
        }

        private static string ClientLobbyMotive(ClientMotionMotive reason, bool integration, bool approve)
        {
            switch (reason)
            {
                case ClientMotionMotive.Allegiance: return "{=BC_ClientLobbyMotiveAllegiance}Their houses have answered to our Crown for years. Let them take their seats among us and owe the same duties we do.";
                case ClientMotionMotive.OpenDefiance: return approve
                    ? "{=BC_ClientLobbyMotiveDefiance}They are already talking of casting off their oaths. I would rather face them now than let them choose the hour."
                    : "{=BC_ClientLobbyMotiveNoDefiance}I have yet to see enough open defiance to justify calling up our levies.";
                case ClientMotionMotive.LawfulAuthority: return "{=BC_ClientLobbyMotiveLawful}We have a lawful right to demand their obedience. We should make good on it.";
                case ClientMotionMotive.DoubtfulAuthority: return "{=BC_ClientLobbyMotiveDoubtful}Our right to command them is not so clear that I would spill blood over it.";
                case ClientMotionMotive.SharedCustoms: return "{=BC_ClientLobbyMotiveCustoms}They live by much the same customs we do. I see no reason their houses should not have a place among ours.";
                case ClientMotionMotive.RulerTrust: return approve
                    ? "{=BC_ClientLobbyMotiveTrust}Their ruler has kept faith with ours. We may never have a better chance to settle the matter."
                    : "{=BC_ClientLobbyMotiveUneasyTrust}There is too little trust between our rulers to ask their houses for a new oath.";
                case ClientMotionMotive.Resistance: return "{=BC_ClientLobbyMotiveResistance}Take away their crown and their houses may put aside their quarrels long enough to rise against us.";
                case ClientMotionMotive.NewRivals: return "{=BC_ClientLobbyMotiveRivals}We have enough houses already contending for every fief and office.";
                case ClientMotionMotive.MilitaryThreat: return "{=BC_ClientLobbyMotiveThreat}They can put a sizeable host in the field. We should not give them time to pick their ground.";
                case ClientMotionMotive.OtherFronts: return "{=BC_ClientLobbyMotiveFronts}We have enemies enough already. I would not send my men to open another front.";
                case ClientMotionMotive.Punishment: return approve
                    ? "{=BC_ClientChastise}Let them hear our answer in the tramp of marching feet."
                    : "{=BC_ClientSpare}I would have us send an envoy before we send an army.";
                case ClientMotionMotive.CourtFaction: return integration
                    ? approve ? "{=BC_ClientLobbyMotiveLibertyIntegrate}Better to give their houses a voice at our court than keep them at the Crown's mercy."
                        : "{=BC_ClientLobbyMotiveNobility}Our houses have earned their place at court. I would not set newcomers beside them by decree."
                    : approve ? "{=BC_ClientLobbyMotiveGlory}If we let them defy us without answer, no one will take our Crown's word seriously."
                        : "{=BC_ClientLobbyMotiveLibertySpare}A realm should have room to govern its own affairs. That alone is no cause for war.";
                case ClientMotionMotive.Friendship: return integration
                    ? "{=BC_ClientLobbyMotiveWelcomeFriend}I have had good dealings with their ruler. I would welcome that house among us."
                    : "{=BC_ClientLobbyMotiveSpareFriend}Their ruler has dealt fairly with me. I would rather not repay that with war.";
                case ClientMotionMotive.Enmity: return integration
                    ? "{=BC_ClientLobbyMotiveDistrust}I would not trust their ruler with a place at our own table."
                    : "{=BC_ClientLobbyMotiveEnemy}I know what their ruler's assurances are worth. I would not wager the peace on them.";
                case ClientMotionMotive.Marriage: return integration
                    ? "{=BC_ClientLobbyMotiveUniteKin}Our houses are already bound by marriage. I see no harm in binding them beneath one crown."
                    : "{=BC_ClientLobbyMotiveSpareKin}Our houses are bound by marriage. I will not be quick to draw steel against them.";
                default: return string.Empty;
            }
        }

        private bool ClientLobbyPersuasionClickable(out TextObject hint) =>
            CanSeekClientLobbyPledge(false, out hint);
        private bool ClientLobbyBribeClickable(out TextObject hint) =>
            CanSeekClientLobbyPledge(true, out hint);
        private bool CanSeekClientLobbyPledge(bool barter, out TextObject hint)
        {
            hint = new TextObject("{=BC_ClientLobbyClosed}That motion is no longer open to negotiation.");
            return _clientLobbySpeaker == Hero.OneToOneConversationHero
                && CanSeekClientMotionPledge(_clientLobbyAgenda, _clientLobbySpeaker, _clientLobbyApprove, barter, out hint);
        }

        private void StartClientLobbyPersuasion()
        {
            if (!ClientLobbyPersuasionClickable(out _)) return;
            PoliticalContextBehavior.Parley();
            Array.Clear(_clientLobbyArguments, 0, _clientLobbyArguments.Length);
            _clientLobbyResistance = ClientMotionResistance(_clientLobbyAgenda, _clientLobbySpeaker, _clientLobbyApprove);
            ConversationManager.StartPersuasion(2, 1, 0, 2, 1, 0, PersuasionDifficulty.Medium);
        }

        private bool SetClientLobbyArgument(int slot)
        {
            if (!ClientLobbyLive()) return false;
            MBTextManager.SetTextVariable("BC_CLIENT_LOBBY_ARGUMENT", ClientLobbyArgumentText(slot));
            return true;
        }

        private TextObject ClientLobbyArgumentText(int slot) =>
            new TextObject(ClientLobbyArgumentTexts[(IsExchange(_clientLobbyAgenda) ? 4 : IsIntegratingClient(_clientLobbyAgenda) ? 0 : 2)
                + (_clientLobbyApprove ? 0 : 1)][slot]);

        private PersuasionOptionArgs ClientLobbyArgument(int slot)
        {
            if (_clientLobbyArguments[slot] != null) return _clientLobbyArguments[slot];
            var trait = slot == 0 ? DefaultTraits.Honor : slot == 1 ? DefaultTraits.Mercy : DefaultTraits.Calculating;
            int fit = _clientLobbySpeaker?.GetTraitLevel(trait) ?? 0;
            if (slot == 1) fit = Math.Max(fit, _clientLobbySpeaker?.GetTraitLevel(DefaultTraits.Generosity) ?? 0);
            int difficulty = (_clientLobbyResistance > 50 ? 2 : _clientLobbyResistance > 10 ? 1 : 0) - Math.Sign(fit);
            return _clientLobbyArguments[slot] = new PersuasionOptionArgs(DefaultSkills.Charm, trait, TraitEffect.Positive,
                ClientLobbyArgumentStrengths[3 + difficulty], false, ClientLobbyArgumentText(slot),
                new[] { Tuple.Create(trait, 1) }, false, false, false);
        }

        private bool ClientLobbyPersuasionLost() => ConversationManager.GetPersuasionIsFailure()
            || ConversationManager.GetPersuasionChosenOptions()?.LastOrDefault()?.Item2 == PersuasionOptionResult.CriticalFailure
            || _clientLobbyArguments.All(option => option?.IsBlocked == true);

        private void SecureClientLobbyPersuasion()
        {
            CommitClientMotionPledge(_clientLobbyAgenda, _clientLobbySpeaker, _clientLobbyApprove, false);
            EndClientLobbyPersuasion();
        }

        private void EndClientLobbyPersuasion()
        {
            ConversationManager.EndPersuasion();
            ClearClientLobby();
        }

        private void LaunchClientLobbyBarter()
        {
            if (!ClientLobbyBribeClickable(out _)) return;
            PoliticalContextBehavior.Parley();
            Hero speaker = _clientLobbySpeaker;
            var item = new ClientMotionVoteBribeBarterable(_clientLobbyAgenda, speaker, _clientLobbyApprove);
            ClearClientLobby();
            // Native barter registers the pledge from defaultBarterables; the context admits payment items.
            BarterManager.Instance.StartBarterOffer(Hero.MainHero, speaker, PartyBase.MainParty, speaker.PartyBelongedTo?.Party,
                null, (barterable, data, context) => true,
                0, false, new Barterable[] { item });
        }
    }
}
