using System;
using System.Collections.Generic;
using System.Linq;
using BellumCivile.WarPeace;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    public sealed partial class ClientKingdomBehavior
    {
        private const int SubmissionFavor = 5;
        private const int SubmissionGrievanceYears = 5;

        private sealed class SubmissionOffer
        {
            internal Hero Player, Recipient;
            internal Kingdom Client, Suzerain;
            internal bool Accepted, Sworn;
        }

        private SubmissionOffer _submission;
        private void ClearSubmissionOffer() => _submission = null;
        private static TextObject SubmissionChanged() =>
            new TextObject("{=BC_Submit_Changed}Much has changed since we began these talks. Let us leave the matter for another day.");

        private bool CanDiscussSubmission()
        {
            if (!IsRulerConversation()) return false;
            Hero player = Hero.MainHero, recipient = Hero.OneToOneConversationHero;
            Kingdom client = player?.Clan?.Kingdom, suzerain = recipient?.Clan?.Kingdom;
            return CanNegotiateAsRulers(player, recipient, client, suzerain) && !IsClientKingdom(suzerain)
                && !ModIntegrationHelper.IsDiplomacyRebelKingdom(client) && !ModIntegrationHelper.IsDiplomacyRebelKingdom(suzerain);
        }

        private bool CurrentSubmission(SubmissionOffer offer) =>
            offer != null && offer.Player == Hero.MainHero && offer.Recipient == Hero.OneToOneConversationHero
            && offer.Client == offer.Player?.Clan?.Kingdom && offer.Suzerain == offer.Recipient?.Clan?.Kingdom
            && CanDiscussSubmission();

        private static bool UnsettledCrown(Kingdom realm) =>
            CivilWarConflictBehavior.IsRealmTransferPending(realm) || CrownAccessionBehavior.Instance?.IsPending(realm) == true
            || CourtAgendaBehavior.Current?.HasProtectionOffer(realm) == true
            || realm.UnresolvedDecisions.Any(d => d is DeclareWarDecision);

        private static bool ConflictingPact(Kingdom client, Kingdom suzerain)
        {
            var pacts = Campaign.Current.GetCampaignBehavior<DefensivePactBehavior>();
            if (pacts?.IsMemberAgainst(client.StringId, suzerain.StringId) == true
                || pacts?.IsMemberAgainst(suzerain.StringId, client.StringId) == true) return true;
            var hostages = Campaign.Current.GetCampaignBehavior<HostagePactBehavior>();
            foreach (var other in Kingdom.All)
            {
                if (other == client || other == suzerain || !IsValidPermanentRealm(other)) continue;
                if (hostages?.HasPactBetween(client, other) == true
                    || !ModIntegrationHelper.TryReadDiplomacyNonAggressionPact(client, other, out bool pact) || pact)
                    return true;
            }
            return false;
        }

        private TextObject SubmissionRefusal(SubmissionOffer offer, out bool lawful)
        {
            lawful = false;
            if (!CurrentSubmission(offer)) return SubmissionChanged();
            var client = offer.Client;
            var suzerain = offer.Suzerain;
            if (!CanEstablishClientKingdom(client, suzerain, out _))
                return new TextObject("{=BC_Submit_Clients}You have rulers sworn to you already. I will not take their oaths at second hand.");
            if (client.Fiefs.Count == 0 || suzerain.Fiefs.Count == 0)
                return new TextObject("{=BC_Submit_Landless}Let us speak of such an oath when we both have lands to defend.");
            if (WarPeaceRevampBehavior.HasInternalConflict(client) || WarPeaceRevampBehavior.HasInternalConflict(suzerain))
                return new TextObject("{=BC_Submit_Strife}While our own lords take up arms against one another, what is an oath between us worth?");
            // Establishment aligns wars in both directions. Never use a personal oath
            // to end an applicant's war or to drag it into the protector's campaign.
            if (client.FactionsAtWarWith.OfType<Kingdom>().Any())
                return new TextObject("{=BC_Submit_ClientWar}You would have me take up your quarrel. If you seek aid in this war, send a formal appeal for protection through your court.");
            if (suzerain.FactionsAtWarWith.OfType<Kingdom>().Any())
                return new TextObject("{=BC_Submit_ProtectorWar}My armies are already in the field. I cannot pledge them to your defence until this war is over.");
            if (UnsettledCrown(client) || UnsettledCrown(suzerain))
                return new TextObject("{=BC_Submit_Unsettled}There is business still before our courts that must be settled before we can swear such an oath.");
            if (ConflictingPact(client, suzerain))
                return new TextObject("{=BC_Submit_Pact}There are pledges standing between us and other rulers. Let us settle those before we make new ones.");
            double own = client.CurrentTotalStrength, protector = suzerain.CurrentTotalStrength;
            if (protector <= own)
                return new TextObject("{=BC_Submit_Strength}You command a host that rivals my own, yet you would have me answer for your defence? I see little wisdom in such an arrangement.");
            var reach = new WarTargetScoringService().ProtectionReach(client, suzerain);
            if (reach == CourtProtectionReach.None)
                return new TextObject("{=BC_Submit_Distance}By the time my banners reached your borders, your enemies would have made themselves at home.");
            var alliances = Campaign.Current.GetCampaignBehavior<IAllianceCampaignBehavior>();
            if (alliances == null || Campaign.Current.GetCampaignBehavior<ITradeAgreementsCampaignBehavior>() == null)
                return SubmissionChanged();
            lawful = IsLawfulClientage(client, suzerain);
            var ruler = offer.Recipient;
            var score = CourtProtectionRules.PeacetimeScore(own, protector, reach, lawful, alliances.IsAllyWithKingdom(client, suzerain),
                ruler.GetRelation(offer.Player), ruler.GetTraitLevel(DefaultTraits.Valor), PoliticalContextBehavior.For(ruler).Ambition);
            if (score == null) return SubmissionChanged();
            if (score.WouldAccept) return null;
            return score.Relations < 0
                ? new TextObject("{=BC_Submit_Trust}An oath is worth little between those who cannot trust one another. I must decline.")
                : new TextObject("{=BC_Submit_Decline}I would be bound to defend your lands as well as my own. Your oath alone is not worth so dear a pledge.");
        }

        private static int SubmissionPenalty(FactionType type, bool foreignCulture, bool lawful, FaithAffinity faith)
        {
            switch (type)
            {
                case FactionType.Glory: return -10;
                case FactionType.Liberty: return foreignCulture ? -5 : 0;
                case FactionType.Nobility: return lawful ? 0 : -5;
                case FactionType.Tradition:
                    return faith == FaithAffinity.Different || faith == FaithAffinity.Hostile || faith == FaithAffinity.Communion ? -5 : 0;
                default: return 0;
            }
        }

        private static bool HasSubmissionMemory(Hero player, Hero other, string source) =>
            DynamicRelationBehavior.Instance?.HasActivePersonalMemory(player, other, source) == true;

        private static IEnumerable<(FactionObject Faction, Hero Leader, int Penalty)> SubmissionObjections(SubmissionOffer offer, bool lawful)
        {
            var factions = FactionManagerBehavior.Instance;
            if (factions == null) yield break;
            foreach (var clan in offer.Client.Clans)
            {
                if (!CourtMembershipEligibility.CanBelong(clan, offer.Client) || clan.Leader?.IsAlive != true) continue;
                var faction = factions.GetIdeologicalFaction(clan);
                if (faction?.ParentKingdom != offer.Client) continue;
                bool foreign = clan.Culture != null && offer.Suzerain.Culture != null && clan.Culture != offer.Suzerain.Culture;
                var faith = faction.Type == FactionType.Tradition
                    ? PoliticalContextBehavior.Compare(faction.TraditionFaith, offer.Recipient) : FaithAffinity.Unknown;
                int penalty = SubmissionPenalty(faction.Type, foreign, lawful, faith);
                if (penalty != 0 && !HasSubmissionMemory(offer.Player, clan.Leader, RelationMemorySources.SurrenderedIndependence))
                    yield return (faction, clan.Leader, penalty);
            }
        }

        private bool SubmissionHint(out TextObject hint)
        {
            var offer = _submission;
            hint = SubmissionChanged();
            if (offer?.Accepted != true || offer.Sworn || !CurrentSubmission(offer)) return false;
            var lines = new List<string> {
                new TextObject("{=BC_Submit_Hint}You keep your crown, lands and laws. {REALM} will defend you and decide matters of war and peace. Your other alliances and trade agreements will end.").SetTextVariable("REALM", offer.Suzerain.Name).ToString(),
                new TextObject("{=BC_Submit_Binding}You cannot seek independence for {DAYS} days. Your overlord may later seek to annex your realm.")
                    .SetTextVariable("DAYS", BellumCivileConstants.ClientLiberationCooldownDays).ToString()
            };
            if (!HasSubmissionMemory(offer.Player, offer.Recipient, RelationMemorySources.VoluntaryClientage))
                lines.Add(new TextObject("{=BC_Submit_Favor}Relations with {RULER}: +{AMOUNT}").SetTextVariable("RULER", offer.Recipient.Name)
                    .SetTextVariable("AMOUNT", SubmissionFavor).ToString());
            foreach (var group in SubmissionObjections(offer, IsLawfulClientage(offer.Client, offer.Suzerain)).GroupBy(r => r.Faction))
                lines.Add(new TextObject("{=BC_Submit_Objection}{FACTION} ({COUNT}): {AMOUNT} relations")
                    .SetTextVariable("FACTION", group.Key.GetProseName()).SetTextVariable("AMOUNT", group.First().Penalty)
                    .SetTextVariable("COUNT", group.Count()).ToString());
            hint = new TextObject("{=!}" + string.Join("\n", lines));
            return true;
        }

        private void SwearSubmission()
        {
            var offer = _submission;
            if (offer?.Accepted != true || offer.Sworn) return;
            var refusal = SubmissionRefusal(offer, out bool lawful);
            if (refusal == null)
            {
                // Capture the dissenting houses before diplomacy callbacks change court membership.
                var objections = SubmissionObjections(offer, lawful).ToList();
                if (TryEstablishClientKingdom(offer.Client, offer.Suzerain, true, out _))
                {
                    offer.Sworn = true;
                    if (!HasSubmissionMemory(offer.Player, offer.Recipient, RelationMemorySources.VoluntaryClientage))
                        RelationMemoryService.ApplyChangeWithDefaultDuration(offer.Player, offer.Recipient, SubmissionFavor, true,
                            RelationMemorySources.VoluntaryClientage, RelationMemoryScope.Personal);
                    foreach (var objection in objections)
                        RelationMemoryService.ApplyChange(offer.Player, objection.Leader, objection.Penalty, false,
                            RelationMemorySources.SurrenderedIndependence, SubmissionGrievanceYears);
                    return;
                }
            }
            offer.Accepted = false;
            MBTextManager.SetTextVariable("BC_SUBMIT_REPLY", refusal ?? SubmissionChanged());
        }

        private void AddVoluntarySubmissionDialogues(CampaignGameStarter starter)
        {
            const string discussion = "lord_talk_speak_diplomacy_2";
            starter.AddPlayerLine("bc_submit_open", discussion, "bc_submit_opening",
                "{=BC_Submit_Open}I would speak of placing my realm under your protection.", CanDiscussSubmission,
                () => _submission = new SubmissionOffer { Player = Hero.MainHero, Recipient = Hero.OneToOneConversationHero,
                    Client = Clan.PlayerClan?.Kingdom, Suzerain = Hero.OneToOneConversationHero?.Clan?.Kingdom }, 120);
            starter.AddDialogLine("bc_submit_question", "bc_submit_opening", "bc_submit_proposal",
                "{=BC_Submit_Question}You have my ear. What would you offer in return?", null, null);
            starter.AddPlayerLine("bc_submit_propose", "bc_submit_proposal", "bc_submit_response",
                "{=BC_Submit_Propose}I would swear fealty to you, provided I keep my crown and the right to govern my own people.", null,
                () =>
                {
                    PoliticalContextBehavior.Parley();
                    var refusal = SubmissionRefusal(_submission, out _);
                    if (_submission != null) _submission.Accepted = refusal == null;
                    if (refusal != null) MBTextManager.SetTextVariable("BC_SUBMIT_REPLY", refusal);
                    else MBTextManager.SetTextVariable("BC_SUBMIT_REALM", _submission.Suzerain.Name);
                }, 120);
            starter.AddDialogLine("bc_submit_refuse", "bc_submit_response", discussion, "{=BC_Submit_Reply}{BC_SUBMIT_REPLY}",
                () => _submission?.Accepted != true, ClearSubmissionOffer);
            starter.AddDialogLine("bc_submit_accept", "bc_submit_response", "bc_submit_confirmation",
                "{=BC_Submit_Accept}Then keep your crown. Your lords shall still answer to you, but in matters of war and peace you shall answer to me. Will you swear to that?",
                () => _submission?.Accepted == true, null);
            starter.AddPlayerLine("bc_submit_confirm", "bc_submit_confirmation", "bc_submit_result",
                "{=BC_Submit_Confirm}I swear it. From this day forth, my realm shall owe allegiance to {BC_SUBMIT_REALM}.",
                null, SwearSubmission, 120, SubmissionHint);
            foreach (var state in new[] { "bc_submit_proposal", "bc_submit_confirmation" })
                starter.AddPlayerLine(state + "_cancel", state, discussion,
                    "{=BC_ClientRelease_Cancel}I must give this more thought.", null, ClearSubmissionOffer, 100);
            starter.AddDialogLine("bc_submit_sworn", "bc_submit_result", discussion,
                "{=BC_Submit_Sworn}Then let it be known that your realm is under my protection. Whoever takes up arms against you shall answer to me.",
                () => _submission?.Sworn == true, ClearSubmissionOffer);
            starter.AddDialogLine("bc_submit_failed", "bc_submit_result", discussion, "{=BC_Submit_Reply}{BC_SUBMIT_REPLY}",
                () => _submission?.Sworn != true, ClearSubmissionOffer);
        }
    }
}
