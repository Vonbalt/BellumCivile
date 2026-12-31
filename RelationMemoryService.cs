using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.Localization;

namespace BellumCivile
{
    public static class RelationMemorySources
    {
        public const string PriorHistory = "prior_history";
        public const string RevokedMyTitle = "revoked_my_title";
        public const string SupportedCouncilAdvice = "supported_council_advice";
        public const string RejectedCouncilAdvice = "rejected_council_advice";
        public const string ChancellorAppeasement = "chancellor_appeasement";
        public const string ChancellorDiplomacy = "chancellor_diplomacy";
        public const string SidelinedFromCouncil = "sidelined_from_council";
        public const string FavoredRival = "favored_rival";
        public const string MarshalCampaign = "marshal_campaign";
        public const string CouncilWork = "council_work";
        public const string CivilWarLoyalty = "civil_war_loyalty";
        public const string CivilWarApathy = "civil_war_apathy";
        public const string CourtNeutrality = "court_neutrality";
        public const string EncouragedFiefNomination = "encouraged_fief_nomination";
        public const string CadetHouseFounded = "cadet_house_founded";
        public const string SovereignDeparture = "sovereign_departure";
        public const string FeudHarassment = "feud_harassment";
        public const string FeudEscalation = "feud_escalation";
        public const string UpheldMyTitleRights = "upheld_my_title_rights";
        public const string RejectedMyTitleRights = "rejected_my_title_rights";
        public const string SuppressedMyClaim = "suppressed_my_claim";
        public const string WithheldFeudJudgment = "withheld_feud_judgment";
        public const string DefiedFeudJudgment = "defied_feud_judgment";
        public const string ForgedMyTitleClaim = "forged_my_title_claim";
        public const string ClaimForgeryScandal = "claim_forgery_scandal";
        public const string TreatyRoyalMarriage = "treaty_royal_marriage";
        public const string HumiliatedMe = "humiliated_me";
        public const string DiscreditedMe = "discredited_me";
        public const string HumiliatedOurRealm = "humiliated_our_realm";
        public const string DiscreditedOurRealm = "discredited_our_realm";
        public const string FreedMySubject = "freed_my_subject";
        public const string TreatySeparation = "treaty_separation";
        public const string ForcedVassalization = "forced_vassalization";
        public const string VoluntaryClientage = "voluntary_clientage";
        public const string SurrenderedIndependence = "surrendered_independence";
        public const string ForcedClientage = "forced_clientage";
        public const string SupportedMyRebellion = "supported_my_rebellion";
        public const string ExposedForeignInterference = "exposed_foreign_interference";
        public const string SolidarityAgainstInterference = "solidarity_against_interference";
        public const string BrokeHostagePeace = "broke_hostage_peace";
        public const string BetrayedHostagePledge = "betrayed_hostage_pledge";
        public const string SparedTreatyHostage = "spared_treaty_hostage";
        public const string ReleasedTreatyHostageEarly = "released_treaty_hostage_early";
        public const string PriorPersonalHistory = "prior_personal_history";
        public const string ProtectedSettlement = "protected_settlement";
        public const string ProtectedVillagers = "protected_villagers";
        public const string ProtectedCaravan = "protected_caravan";
        public const string PlunderedSettlement = "plundered_settlement";
        public const string DevastatedSettlement = "devastated_settlement";
        public const string InterferedInAffairs = "interfered_in_affairs";
        public const string CelebratedMarriage = "celebrated_marriage";
        public const string OffendedInCourtship = "offended_in_courtship";
        public const string BrokeBetrothal = "broke_betrothal";
        public const string FulfilledRequest = "fulfilled_request";
        public const string FailedRequest = "failed_request";
        public const string BetrayedTrust = "betrayed_trust";
        public const string HelpedCommunity = "helped_community";
        public const string FailedCommunity = "failed_community";
        public const string KeptPeace = "kept_peace";
        public const string AllowedLawlessness = "allowed_lawlessness";
        public const string LocalGoodwill = "local_goodwill";
        public const string RaidedLands = "raided_lands";
        public const string DisregardedAncestralClaims = "disregarded_ancestral_claims";
        public const string SatisfiedSuccessionDemand = "satisfied_succession_demand";
        public const string RecentFavor = "recent_favor";
        public const string CourtTitleGrant = "court_title_grant";
        public const string RefusedCourtTitleGrant = "refused_court_title_grant";
        public const string ClientLandGrant = "client_land_grant";
        public const string GrantedRealmIndependence = "granted_realm_independence";
        public const string DeliveredNoblePrisoners = "delivered_noble_prisoners";
        public const string RecentGrievance = "recent_grievance";
        public const string KilledKinsman = "killed_kinsman";
        public const string KilledCloseFamily = "killed_close_family";
        public const string ExecutedCloseFamily = "executed_close_family";
        public const string MurderedCloseFamily = "murdered_close_family";
        public const string MurderedKinsman = "murdered_kinsman";
        public const string ExecutedKinsman = "executed_kinsman";
        public const string KilledFriend = "killed_friend";
        public const string KilledEnemy = "killed_enemy";
        public const string SharedBattle = "shared_battle";
        public const string BlamedForDefeat = "blamed_for_defeat";
        public const string AbandonedInCaptivity = "abandoned_in_captivity";
        public const string LostMyFief = "lost_my_fief";
        public const string VoteAlignment = "vote_alignment";
        public const string PolicyMandateOutsideAgenda = "policy_mandate_outside_agenda";
        public const string PolicyMandateBetrayal = "policy_mandate_betrayal";
        public const string BackedCrownPolicyVote = "backed_crown_policy_vote";
        public const string OpposedCrownPolicyVote = "opposed_crown_policy_vote";
        public const string BackedCrownFiefVote = "backed_crown_fief_vote";
        public const string OpposedCrownFiefVote = "opposed_crown_fief_vote";
        public const string BetrayedFactionAgenda = "betrayed_faction_agenda";
        public const string BackedMySuccession = "backed_my_succession";
        public const string OpposedMySuccession = "opposed_my_succession";
        public const string HonoredCallToArms = "honored_call_to_arms";
        public const string RefusedCallToArms = "refused_call_to_arms";
        public const string AbandonedMyCause = "abandoned_my_cause";
        public const string FeudOathbreaker = "feud_oathbreaker";
        public const string DefectedFromMyCause = "defected_from_my_cause";
        public const string FeudalService = "feudal_service";
        public const string TitleUsurpation = "title_usurpation";
        public const string CivilWarSettlement = "civil_war_settlement";
        public const string WarOfIndependence = "war_of_independence";
        public const string CourtPolitics = "court_politics";
        public const string CourtCooperation = "court_cooperation";
        public const string CourtObstruction = "court_obstruction";
        public const string UnfulfilledFactionAgenda = "unfulfilled_faction_agenda";
        public const string AllowedMyDispossession = "allowed_my_dispossession";
        public const string SeizedMyFief = "seized_my_fief";
        public const string ClaimedFiefForCrown = "claimed_fief_for_crown";
        public const string FiefVoteOverruled = "fief_vote_overruled";
        public const string FiefWithheldByCrown = "fief_withheld_by_crown";
        public const string ExpelledMyFriend = "expelled_my_friend";
        public const string AgreedOnTreatyPosition = "agreed_on_treaty_position";
        public const string OverruledTreatyPosition = "overruled_treaty_position";
        public const string SharedTreatyPosition = "shared_treaty_position";
        public const string OpposedTreatyPosition = "opposed_treaty_position";
        public const string PardonedMyHouse = "pardoned_my_house";
        public const string ConfiscatedMyHouse = "confiscated_my_house";
        public const string ExiledMyHouse = "exiled_my_house";
        public const string EnforcedPeaceOnMyFeud = "enforced_peace_on_my_feud";
        public const string AppointedMeToCouncil = "appointed_me_to_council";
        public const string CouncilResignation = "council_resignation";
        public const string DismissedMeFromCouncil = "dismissed_me_from_council";
        public const string RelievedDuringCaptivity = "relieved_during_captivity";
        public const string OverruledMyCouncilVote = "overruled_my_council_vote";
        public const string OverruledMyFaction = "overruled_my_faction";
        public const string ReleasedMyKinsman = "released_my_kinsman";
        public const string PaidRansom = "paid_my_ransom";
        public const string PeaceRelease = "secured_peace_release";
        public const string ExchangeRelease = "secured_exchange_release";
        public const string RescuedFromCaptivity = "rescued_from_captivity";
        public const string GrantedFreedom = "granted_freedom";
        public const string AcceptedPrisonerExchange = "accepted_prisoner_exchange";
        public const string RefusedPrisonerExchange = "refused_prisoner_exchange";
        public const string LiberatedMyRealm = "liberated_my_realm";
        public const string BrokeTreatyOrAlliance = "broke_treaty_or_alliance";
        public const string MercenaryService = "mercenary_service";
        public const string LongMercenaryService = "long_mercenary_service";
        public const string MercenaryContractSettled = "mercenary_contract_settled";
        public const string MercenaryCompanyDismissed = "mercenary_company_dismissed";
        public const string MercenaryWagesWithheld = "mercenary_wages_withheld";
        public const string ChangedSuccessionLaws = "changed_succession_laws";
        public const string EnfeoffedMyHouse = "enfeoffed_my_house";
        public const string SupportedMyMercenaryVenture = "supported_my_mercenary_venture";
        public const string BlessedMyMercenaryDeparture = "blessed_my_mercenary_departure";
        public const string AskedMeToAbandonMercenaryVenture = "asked_me_to_abandon_mercenary_venture";
        public const string ForbadeMyMercenaryDeparture = "forbade_my_mercenary_departure";
        public const string PatronizedMyMercenaryCompany = "patronized_my_mercenary_company";
        public const string OpposedMyCompanyRecruitment = "opposed_my_company_recruitment";

        public static string GetDisplayText(string sourceId, string contextText)
        {
            TextObject text;
            switch (sourceId ?? string.Empty)
            {
                case "company_Raid": text = new TextObject("{=BC_CL_M_Raid}Raided a village"); break;
                case "company_Sack": text = new TextObject("{=BC_CL_M_Sack}Gave the troops leave to plunder"); break;
                case "company_Devastation": text = new TextObject("{=BC_CL_M_Devastation}Put a settlement to the torch"); break;
                case "company_Mercy": text = new TextObject("{=BC_CL_M_Mercy}Spared a conquered settlement"); break;
                case "company_Execution": text = new TextObject("{=BC_CL_M_Execution}Put a captive to death"); break;
                case "company_Release": text = new TextObject("{=BC_CL_M_Release}Released a captive lord"); break;
                case "company_Abandon": text = new TextObject("{=BC_CL_M_Abandon}Left troops behind"); break;
                case "company_Gamble": text = new TextObject("{=BC_CL_M_Gamble}Led us to disaster"); break;
                case "company_Triumph": text = new TextObject("{=BC_CL_M_Triumph}Won against the odds"); break;
                case "company_FieldAttack": text = new TextObject("{=BC_CL_M_FieldAttack}Took the fight to an enemy lord"); break;
                case "company_SiegeWorks": text = new TextObject("{=BC_CL_M_SiegeWorks}Put us to work on the siege engines"); break;
                case "company_ForeignTown": text = new TextObject("{=BC_CL_M_ForeignTown}Led us into unfamiliar lands"); break;
                case "company_Hunger": text = new TextObject("{=BC_CL_M_Hunger}Went hungry on campaign"); break;
                case "company_Pay": text = new TextObject("{=BC_CL_M_Pay}Went without pay"); break;
                case "company_Favor": text = new TextObject("{=BC_CL_M_Favor}Rewarded another with land"); break;
                case "company_Rescue": text = new TextObject("{=BC_CL_M_Rescue}Freed a fellow prisoner"); break;
                case "company_service": text = new TextObject("{=BC_CL_M_service}Long service together"); break;
                case "company_confided": text = new TextObject("{=BC_Fire_Trust}Understood my convictions"); break;
                case "company_rebuff": text = new TextObject("{=BC_Fire_Slight}Made light of my concerns"); break;
                case "company_outing": text = new TextObject("{=BC_Fire_Time}Made time for me"); break;
                case "company_stoodup": text = new TextObject("{=BC_Fire_Forgot}Forgot a promise to me"); break;
                case "company_scorn": text = new TextObject("{=BC_Fire_Scorn}Scoffed at my request"); break;
                case "company_agreed": text = new TextObject("{=BC_Fire_Agreed}Shared my views"); break;
                case "company_disagreed": text = new TextObject("{=BC_Fire_Disagreed}Offended my convictions"); break;
                case "company_morale": text = new TextObject("{=BC_CL_M_morale}Spirits in the ranks"); break;
                case "company_broken": text = new TextObject("{=BC_CL_M_broken}Broke a promise to me"); break;
                case "company_kept": text = new TextObject("{=BC_CL_M_kept}Kept a promise to me"); break;
                case "company_dismissed": text = new TextObject("{=BC_CL_M_dismissed}Silenced my objections"); break;
                case "company_friend": text = new TextObject("{=BC_CL_M_friend}Comrades in arms"); break;
                case "company_companionship": text = new TextObject("{=BC_CL_M_companionship}Serving alongside a friend"); break;
                case "company_friction": text = new TextObject("{=BC_CL_M_friction}Serving alongside a rival"); break;
                case "company_rival": text = new TextObject("{=BC_CL_M_rival}Bitter quarrel"); break;
                case "company_sided": text = new TextObject("{=BC_CL_M_sided}Took my side"); break;
                case "company_against": text = new TextObject("{=BC_CL_M_against}Favored my rival"); break;
                case "company_peace": text = new TextObject("{=BC_CL_M_peace}Settled our quarrel"); break;
                case "company_trust": text = new TextObject("{=BC_CL_M_trust}Renewed my faith"); break;
                case "company_contract": text = new TextObject("{=BC_CL_M_contract}Denied my release"); break;
                case "company_family": text = new TextObject("{=BC_CL_M_family}Parted with my family"); break;
                case "company_insult": text = new TextObject("{=BC_CL_M_insult}Drove me away"); break;
                case CouncilWork: text = new TextObject("{=BC_CouncilWorkMemory}Service to the Crown"); break;
                case "lordship_granted": text = new TextObject("{=BC_RelationMemory_LordshipGranted}Granted me a lordship"); break;
                case "lordship_revoked": text = new TextObject("{=BC_RelationMemory_LordshipRevoked}Revoked my lordship"); break;
                case "lordship_returned": text = new TextObject("{=BC_RelationMemory_LordshipReturned}Returned a granted lordship"); break;
                case "asylum_granted": text = new TextObject("{=BC_RelationMemory_AsylumGranted}Granted our house asylum"); break;
                case "asylum_refused": text = new TextObject("{=BC_RelationMemory_AsylumRefused}Refused our house asylum"); break;
                case RevokedMyTitle: text = new TextObject("{=BC_RelationMemory_RevokedMyTitle}Revoked my title"); break;
                case SupportedCouncilAdvice: text = new TextObject("{=BC_RelationMemory_SupportedCouncilAdvice}Supported my council advice"); break;
                case RejectedCouncilAdvice: text = new TextObject("{=BC_RelationMemory_RejectedCouncilAdvice}Rejected my council advice"); break;
                case ChancellorAppeasement: text = new TextObject("{=BC_RelationMemory_ChancellorAppeasement}Appeased by the Chancellor"); break;
                case ChancellorDiplomacy: text = new TextObject("{=BC_RelationMemory_ChancellorDiplomacy}Goodwill fostered by the Chancellor"); break;
                case SidelinedFromCouncil: text = new TextObject("{=BC_RelationMemory_SidelinedFromCouncil}Left me without council duties"); break;
                case FavoredRival: text = new TextObject("{=BC_FavoredRival}Favored a rival house"); break;
                case MarshalCampaign: text = new TextObject("{=BC_MarshalQuest_Memory}Service as Marshal"); break;
                case CivilWarLoyalty: text = new TextObject("{=BC_RelationMemory_CivilWarLoyalty}Recognized loyalty during the civil war"); break;
                case CivilWarApathy: text = new TextObject("{=BC_RelationMemory_CivilWarApathy}Resented apathy during the civil war"); break;
                case CourtNeutrality: text = new TextObject("{=BC_RelationMemory_CourtNeutrality}Distrusted my neutrality at court"); break;
                case EncouragedFiefNomination: text = new TextObject("{=BC_RelationMemory_EncouragedFiefNomination}Encouraged my nomination for a fief"); break;
                case CadetHouseFounded: text = new TextObject("{=BC_RelationMemory_CadetHouseFounded}Founding of our cadet house"); break;
                case SovereignDeparture: text = new TextObject("{=BC_RelationMemory_SovereignDeparture}Left our realm to establish a separate crown"); break;
                case FeudHarassment: text = new TextObject("{=BC_RelationMemory_FeudHarassment}Harassment over a disputed title"); break;
                case FeudEscalation: text = new TextObject("{=BC_RelationMemory_FeudEscalation}Escalated our feud"); break;
                case UpheldMyTitleRights: text = new TextObject("{=BC_RelationMemory_UpheldMyTitleRights}Upheld my rights in a title dispute"); break;
                case RejectedMyTitleRights: text = new TextObject("{=BC_RelationMemory_RejectedMyTitleRights}Ruled against me in a title dispute"); break;
                case SuppressedMyClaim: text = new TextObject("{=BC_RelationMemory_SuppressedMyClaim}Suppressed my claim"); break;
                case WithheldFeudJudgment: text = new TextObject("{=BC_RelationMemory_WithheldFeudJudgment}Refused to judge our title dispute"); break;
                case DefiedFeudJudgment: text = new TextObject("{=BC_RelationMemory_DefiedFeudJudgment}Defied the Crown's judgment"); break;
                case ForgedMyTitleClaim: text = new TextObject("{=BC_RelationMemory_ForgedMyTitleClaim}Fabricated a claim against my title"); break;
                case ClaimForgeryScandal: text = new TextObject("{=BC_RelationMemory_ClaimForgeryScandal}Exposed claim forgery"); break;
                case TreatyRoyalMarriage: text = new TextObject("{=BC_RelationMemory_TreatyRoyalMarriage}Sealed our peace with a royal marriage"); break;
                case HumiliatedMe: text = new TextObject("{=BC_RelationMemory_HumiliatedMe}Humiliated me by treaty"); break;
                case DiscreditedMe: text = new TextObject("{=BC_RelationMemory_DiscreditedMe}Discredited me by treaty"); break;
                case HumiliatedOurRealm: text = new TextObject("{=BC_RelationMemory_HumiliatedOurRealm}Our ruler accepted a humiliating peace"); break;
                case DiscreditedOurRealm: text = new TextObject("{=BC_RelationMemory_DiscreditedOurRealm}Our ruler was discredited by the peace treaty"); break;
                case FreedMySubject: text = new TextObject("{=BC_RelationMemory_FreedMySubject}Freed a realm from our suzerainty"); break;
                case TreatySeparation: text = new TextObject("{=BC_RelationMemory_TreatySeparation}Separation from our former liege by treaty"); break;
                case ForcedVassalization: text = new TextObject("{=BC_RelationMemory_ForcedVassalization}Forced our realm into vassalage"); break;
                case VoluntaryClientage: text = new TextObject("{=BC_RelationMemory_VoluntaryClientage}Accepted our voluntary clientage"); break;
                case SurrenderedIndependence: text = new TextObject("{=BC_RelationMemory_SurrenderedIndependence}Surrendered our independence"); break;
                case ForcedClientage: text = new TextObject("{=BC_RelationMemory_ForcedClientage}Forced our realm into clientage"); break;
                case SupportedMyRebellion: text = new TextObject("{=BC_RelationMemory_SupportedMyRebellion}Supported my rebellion"); break;
                case ExposedForeignInterference: text = new TextObject("{=BC_RelationMemory_ExposedForeignInterference}Discovered foreign interference in our realm"); break;
                case SolidarityAgainstInterference: text = new TextObject("{=BC_RelationMemory_SolidarityAgainstInterference}Solidarity after foreign interference was exposed"); break;
                case BrokeHostagePeace: text = new TextObject("{=BC_RelationMemory_BrokeHostagePeace}Broke our pledge of peace"); break;
                case BetrayedHostagePledge: text = new TextObject("{=BC_RelationMemory_BetrayedHostagePledge}Betrayed the pledge and executed our hostage"); break;
                case ReleasedTreatyHostageEarly: text = new TextObject("{=BC_RelationMemory_ReleasedTreatyHostageEarly}Honorably returned our hostage before the pledge expired"); break;
                case SparedTreatyHostage: text = new TextObject("{=BC_RelationMemory_SparedTreatyHostage}Returned our hostage despite our breach"); break;
                case ProtectedSettlement: text = new TextObject("{=BC_RelationMemory_ProtectedSettlement}Defended our village from raiders"); break;
                case ProtectedVillagers: text = new TextObject("{=BC_RelationMemory_ProtectedVillagers}Came to the aid of our villagers"); break;
                case ProtectedCaravan: text = new TextObject("{=BC_RelationMemory_ProtectedCaravan}Came to the aid of my caravan"); break;
                case PlunderedSettlement: text = new TextObject("{=BC_RelationMemory_PlunderedSettlement}Plundered our settlement"); break;
                case DevastatedSettlement: text = new TextObject("{=BC_RelationMemory_DevastatedSettlement}Laid waste to our settlement"); break;
                case InterferedInAffairs: text = new TextObject("{=BC_RelationMemory_InterferedInAffairs}Interfered in my affairs"); break;
                case KilledCloseFamily: text = new TextObject("{=BC_RelationMemory_KilledCloseFamily}Killed a close member of my family"); break;
                case ExecutedCloseFamily: text = new TextObject("{=BC_RelationMemory_ExecutedCloseFamily}Executed a close member of my family"); break;
                case MurderedCloseFamily: text = new TextObject("{=BC_RelationMemory_MurderedCloseFamily}Murdered a close member of my family"); break;
                case MurderedKinsman: text = new TextObject("{=BC_RelationMemory_MurderedKinsman}Murdered a member of our house"); break;
                case CelebratedMarriage: text = new TextObject("{=BC_RelationMemory_CelebratedMarriage}Celebrated a marriage"); break;
                case OffendedInCourtship: text = new TextObject("{=BC_RelationMemory_OffendedInCourtship}Gave offense during courtship"); break;
                case BrokeBetrothal: text = new TextObject("{=BC_RelationMemory_BrokeBetrothal}Broke a betrothal"); break;
                case FulfilledRequest: text = new TextObject("{=BC_RelationMemory_FulfilledRequest}Fulfilled my request"); break;
                case FailedRequest: text = new TextObject("{=BC_RelationMemory_FailedRequest}Failed my request"); break;
                case BetrayedTrust: text = new TextObject("{=BC_RelationMemory_BetrayedTrust}Betrayed my trust"); break;
                case HelpedCommunity: text = new TextObject("{=BC_RelationMemory_HelpedCommunity}Helped our community"); break;
                case FailedCommunity: text = new TextObject("{=BC_RelationMemory_FailedCommunity}Failed our community in its need"); break;
                case KeptPeace: text = new TextObject("{=BC_RelationMemory_KeptPeace}Kept the peace in our town"); break;
                case AllowedLawlessness: text = new TextObject("{=BC_RelationMemory_AllowedLawlessness}Allowed lawlessness to flourish"); break;
                case LocalGoodwill: text = new TextObject("{=BC_RelationMemory_LocalGoodwill}Earned the goodwill of our village"); break;
                case RaidedLands: text = new TextObject("{=BC_RelationMemory_RaidedLands}Raided our lands"); break;
                case RelievedDuringCaptivity:
                    text = new TextObject("{=BC_RelationMemory_CaptiveDismissal}Relieved me of office during captivity");
                    break;
                case FeudOathbreaker:
                    text = new TextObject("{=BC_RelationMemory_FeudOathbreaker}Oathbreaker");
                    break;
                case DisregardedAncestralClaims:
                    text = new TextObject("{=BC_RelationMemory_DisregardedAncestralClaims}Disregarded our ancestral claims");
                    break;
                case SatisfiedSuccessionDemand:
                    text = new TextObject("{=BC_RelationMemory_SatisfiedSuccessionDemand}Satisfied my succession demand");
                    break;
                case PriorHistory:
                    text = new TextObject("{=BC_RelationMemory_PriorHistory}Prior history");
                    break;
                case PriorPersonalHistory:
                    text = new TextObject("{=BC_Relation_OpeningHistory}Prior personal history");
                    break;
                case ClientLandGrant:
                    text = new TextObject("{=BC_ClientGrantMemory}Enlarged our realm");
                    break;
                case RecentFavor:
                case CourtTitleGrant:
                    text = sourceId == CourtTitleGrant ? new TextObject("{=BC_TitleGrantMemory}Granted me a title")
                        : new TextObject("{=BC_RelationMemory_RecentFavor}Recent favor");
                    break;
                case DeliveredNoblePrisoners:
                    text = new TextObject("{=BC_RelationMemory_DeliveredNoblePrisoners}Delivered noble prisoners");
                    break;
                case RecentGrievance:
                    text = new TextObject("{=BC_RelationMemory_RecentGrievance}Recent grievance");
                    break;
                case RefusedCourtTitleGrant:
                    text = new TextObject("{=BC_TitleGrantOfferRefusalMemory}Refused my title grant");
                    break;
                case KilledKinsman:
                    text = new TextObject("{=BC_RelationMemory_KilledKinsman}Killed my kinsman");
                    break;
                case ExecutedKinsman:
                    text = new TextObject("{=BC_RelationMemory_ExecutedKinsman}Executed my kinsman");
                    break;
                case KilledFriend:
                    text = new TextObject("{=BC_RelationMemory_KilledFriend}Killed my friend");
                    break;
                case KilledEnemy:
                    text = new TextObject("{=BC_RelationMemory_KilledEnemy}Killed my enemy");
                    break;
                case SharedBattle:
                    text = new TextObject("{=BC_RelationMemory_SharedBattle}Fought at my side");
                    break;
                case BlamedForDefeat:
                    text = new TextObject("{=BC_RelationMemory_BlamedForDefeat}Blamed for our defeat");
                    break;
                case AbandonedInCaptivity:
                    text = new TextObject("{=BC_RelationMemory_AbandonedInCaptivity}Left me in captivity");
                    break;
                case LostMyFief:
                    text = new TextObject("{=BC_RelationMemory_LostMyFief}Failed to protect my lands");
                    break;
                case VoteAlignment:
                    text = new TextObject("{=BC_RelationMemory_VoteAlignment}Remembered political support");
                    break;
                case PolicyMandateOutsideAgenda:
                    text = new TextObject("{=BC_RelationMemory_PolicyMandateOutsideAgenda}Used a policy mandate outside the faction agenda");
                    break;
                case PolicyMandateBetrayal:
                    text = new TextObject("{=BC_RelationMemory_PolicyMandateBetrayal}Betrayed the faction's policy mandate");
                    break;
                case BackedCrownPolicyVote:
                    text = new TextObject("{=BC_RelationMemory_BackedCrownPolicyVote}Backed the crown in a policy vote");
                    break;
                case OpposedCrownPolicyVote:
                    text = new TextObject("{=BC_RelationMemory_OpposedCrownPolicyVote}Opposed the crown in a policy vote");
                    break;
                case BackedCrownFiefVote:
                    text = new TextObject("{=BC_RelationMemory_BackedCrownFiefVote}Backed the crown in a fief vote");
                    break;
                case OpposedCrownFiefVote:
                    text = new TextObject("{=BC_RelationMemory_OpposedCrownFiefVote}Opposed the crown in a fief vote");
                    break;
                case BetrayedFactionAgenda:
                    text = new TextObject("{=BC_RelationMemory_BetrayedFactionAgenda}Betrayed the faction agenda in a policy vote");
                    break;
                case BackedMySuccession:
                    text = new TextObject("{=BC_RelationMemory_BackedMySuccession}Backed my succession");
                    break;
                case OpposedMySuccession:
                    text = new TextObject("{=BC_RelationMemory_OpposedMySuccession}Opposed my succession");
                    break;
                case HonoredCallToArms:
                    text = new TextObject("{=BC_RelationMemory_HonoredCallToArms}Honored my call to arms");
                    break;
                case RefusedCallToArms:
                    text = new TextObject("{=BC_RelationMemory_RefusedCallToArms}Refused my call to arms");
                    break;
                case AbandonedMyCause:
                    text = new TextObject("{=BC_RelationMemory_AbandonedMyCause}Abandoned my cause");
                    break;
                case DefectedFromMyCause:
                    text = new TextObject("{=BC_RelationMemory_DefectedFromMyCause}Defected from my cause");
                    break;
                case FeudalService:
                    text = new TextObject("{=BC_RelationMemory_FeudalService}Changed feudal obligations");
                    break;
                case TitleUsurpation:
                    text = new TextObject("{=BC_RelationMemory_TitleUsurpation}Usurped my title");
                    break;
                case CivilWarSettlement:
                    text = new TextObject("{=BC_RelationMemory_CivilWarSettlement}Civil-war settlement");
                    break;
                case WarOfIndependence:
                    text = new TextObject("{=BC_RelationMemory_WarOfIndependence}War of independence");
                    break;
                case CourtPolitics:
                    text = new TextObject("{=BC_RelationMemory_CourtPolitics}Court politics");
                    break;
                case CourtCooperation:
                    text = new TextObject("{=BC_RelationMemory_CourtCooperation}Cooperation at court");
                    break;
                case CourtObstruction:
                    text = new TextObject("{=BC_RelationMemory_CourtObstruction}Obstruction at court");
                    break;
                case UnfulfilledFactionAgenda:
                    text = new TextObject("{=BC_RelationMemory_UnfulfilledFactionAgenda}Failed to deliver the faction's promised agenda");
                    break;
                case AllowedMyDispossession:
                    text = new TextObject("{=BC_RelationMemory_AllowedMyDispossession}Allowed my house to be dispossessed");
                    break;
                case SeizedMyFief:
                    text = new TextObject("{=BC_RelationMemory_SeizedMyFief}Seized my house's fief");
                    break;
                case ClaimedFiefForCrown:
                    text = new TextObject("{=BC_RelationMemory_ClaimedFiefForCrown}Claimed a fief for the crown");
                    break;
                case FiefVoteOverruled:
                    text = new TextObject("{=BC_Preview_Overruled}Set aside our vote to keep a fief for the Crown");
                    break;
                case FiefWithheldByCrown:
                    text = new TextObject("{=BC_Preview_PassedOver}Denied our house a fief despite the court's support");
                    break;
                case ExpelledMyFriend:
                    text = new TextObject("{=BC_RelationMemory_ExpelledMyFriend}Expelled my friend from the realm");
                    break;
                case AgreedOnTreatyPosition:
                    text = new TextObject("{=BC_RelationMemory_AgreedOnTreatyPosition}Agreed with my treaty position");
                    break;
                case OverruledTreatyPosition:
                    text = new TextObject("{=BC_RelationMemory_OverruledTreatyPosition}Overruled my treaty position");
                    break;
                case SharedTreatyPosition:
                    text = new TextObject("{=BC_RelationMemory_SharedTreatyPosition}Backed the same treaty position");
                    break;
                case OpposedTreatyPosition:
                    text = new TextObject("{=BC_RelationMemory_OpposedTreatyPosition}Opposed me over treaty terms");
                    break;
                case PardonedMyHouse:
                    text = new TextObject("{=BC_RelationMemory_PardonedMyHouse}Pardoned my house");
                    break;
                case ConfiscatedMyHouse:
                    text = new TextObject("{=BC_RelationMemory_ConfiscatedMyHouse}Confiscated my house's lands");
                    break;
                case ExiledMyHouse:
                    text = new TextObject("{=BC_RelationMemory_ExiledMyHouse}Exiled my house");
                    break;
                case EnforcedPeaceOnMyFeud:
                    text = new TextObject("{=BC_RelationMemory_EnforcedPeaceOnMyFeud}Imposed peace upon my feud");
                    break;
                case AppointedMeToCouncil:
                    text = new TextObject("{=BC_RelationMemory_AppointedMeToCouncil}Appointed me to the council");
                    break;
                case CouncilResignation:
                    text = new TextObject("{=BC_RelationMemory_CouncilResignation}Resigned from the council");
                    break;
                case DismissedMeFromCouncil:
                    text = new TextObject("{=BC_RelationMemory_DismissedMeFromCouncil}Dismissed me from the council");
                    break;
                case OverruledMyCouncilVote:
                    text = new TextObject("{=BC_RelationMemory_OverruledMyCouncilVote}Overruled my council vote");
                    break;
                case OverruledMyFaction:
                    text = new TextObject("{=BC_RelationMemory_OverruledMyFaction}Overruled my faction");
                    break;
                case ReleasedMyKinsman:
                    text = new TextObject("{=BC_RelationMemory_ReleasedMyKinsman}Released my kinsman");
                    break;
                case PaidRansom:
                    text = new TextObject("{=BC_RelationMemory_PaidRansom}Paid my ransom");
                    break;
                case PeaceRelease:
                    text = new TextObject("{=BC_RelationMemory_PeaceRelease}Secured my release in the peace settlement");
                    break;
                case ExchangeRelease:
                    text = new TextObject("{=BC_RelationMemory_ExchangeRelease}Secured my release in a prisoner exchange");
                    break;
                case RescuedFromCaptivity:
                    text = new TextObject("{=BC_RelationMemory_Rescue}Rescued me from captivity");
                    break;
                case GrantedFreedom:
                    text = new TextObject("{=BC_RelationMemory_GrantedFreedom}Granted me my freedom");
                    break;
                case AcceptedPrisonerExchange:
                    text = new TextObject("{=BC_ExchangeMemoryAccepted}Agreed to exchange prisoners");
                    break;
                case RefusedPrisonerExchange:
                    text = new TextObject("{=BC_ExchangeMemoryRefused}Refused to exchange prisoners");
                    break;
                case LiberatedMyRealm:
                    text = new TextObject("{=BC_RelationMemory_LiberatedMyRealm}Liberated my realm");
                    break;
                case GrantedRealmIndependence:
                    text = new TextObject("{=BC_RelationMemory_GrantedRealmIndependence}Granted my realm its independence");
                    break;
                case BrokeTreatyOrAlliance:
                    text = new TextObject("{=BC_RelationMemory_BrokeTreatyOrAlliance}Broke a treaty or alliance");
                    break;
                case MercenaryService:
                    text = new TextObject("{=BC_RelationMemory_MercenaryService}Mercenary service");
                    break;
                case LongMercenaryService:
                    text = new TextObject("{=BC_RelationMemory_LongMercenaryService}Long mercenary service");
                    break;
                case MercenaryContractSettled:
                    text = new TextObject("{=BC_RelationMemory_MercenaryContractSettled}Contract settled honorably");
                    break;
                case MercenaryCompanyDismissed:
                    text = new TextObject("{=BC_RelationMemory_MercenaryCompanyDismissed}Mercenary company dismissed");
                    break;
                case MercenaryWagesWithheld:
                    text = new TextObject("{=BC_RelationMemory_MercenaryWagesWithheld}Mercenary wages withheld");
                    break;
                case ChangedSuccessionLaws:
                    text = new TextObject("{=BC_RelationMemory_ChangedSuccessionLaws}Changed the laws of succession");
                    break;
                case EnfeoffedMyHouse:
                    text = new TextObject("{=BC_RelationMemory_EnfeoffedMyHouse}Founded and enfeoffed my house");
                    break;
                case SupportedMyMercenaryVenture:
                    text = new TextObject("{=BC_RelationMemory_SupportedMyMercenaryVenture}Supported my mercenary venture");
                    break;
                case BlessedMyMercenaryDeparture:
                    text = new TextObject("{=BC_RelationMemory_BlessedMyMercenaryDeparture}Blessed my mercenary departure");
                    break;
                case AskedMeToAbandonMercenaryVenture:
                    text = new TextObject("{=BC_RelationMemory_AskedMeToAbandonMercenaryVenture}Asked me to abandon my mercenary venture");
                    break;
                case ForbadeMyMercenaryDeparture:
                    text = new TextObject("{=BC_RelationMemory_ForbadeMyMercenaryDeparture}Forbade my mercenary departure");
                    break;
                case PatronizedMyMercenaryCompany:
                    text = new TextObject("{=BC_RelationMemory_PatronizedMyMercenaryCompany}Patronized my mercenary company");
                    break;
                case OpposedMyCompanyRecruitment:
                    text = new TextObject("{=BC_RelationMemory_OpposedMyCompanyRecruitment}Opposed my company's recruitment");
                    break;
                default:
                    text = new TextObject("{=BC_RelationMemory_PoliticalMemory}Political memory");
                    break;
            }

            string label = text.ToString();
            // Older feud memories stored the localized root verbatim, without a title ID or rank.
            if ((sourceId == FeudOathbreaker || sourceId == HonoredCallToArms || sourceId == RefusedCallToArms)
                && contextText?.StartsWith("{=", StringComparison.Ordinal) == true)
                contextText = new TextObject(contextText).ToString();
            return string.IsNullOrWhiteSpace(contextText) ? label : label + ": " + contextText;
        }
    }

    internal sealed class RelationMemoryDescriptor
    {
        public string SourceId { get; }
        public string ContextText { get; }
        public float DurationDays { get; }
        public RelationMemoryScope Scope { get; }
        public string EventId { get; }
        public bool UsesDefaultDuration { get; }

        public RelationMemoryDescriptor(string sourceId, string contextText, float durationDays, RelationMemoryScope scope, string eventId = null, bool usesDefaultDuration = false)
        {
            SourceId = sourceId ?? string.Empty;
            ContextText = contextText ?? string.Empty;
            DurationDays = Math.Max(1f, durationDays);
            Scope = scope;
            EventId = eventId ?? string.Empty;
            UsesDefaultDuration = usesDefaultDuration;
        }
    }

    public static class RelationMemoryService
    {
        [ThreadStatic] private static RelationMemoryDescriptor _currentDescriptor;
        [ThreadStatic] private static NativeLabelScope _nativeLabels;
        [ThreadStatic] private static Hero _personalChangeFirst;
        [ThreadStatic] private static Hero _personalChangeSecond;

        internal static bool UsesOriginalPersonalPair(Hero first, Hero second) =>
            BellumCivileOptions.EnableDynamicRelationDrift && first != null && second != null
            && first == _personalChangeFirst && second == _personalChangeSecond;

        internal static RelationMemoryDescriptor CurrentDescriptor => _currentDescriptor;

        internal static Action CaptureContext(Action action)
        {
            var descriptor = _currentDescriptor;
            string positive = _nativeLabels?.Positive;
            string negative = _nativeLabels?.Negative;
            return () =>
            {
                using (Push(descriptor))
                using (BeginNativeLabels(positive, negative))
                    action();
            };
        }

        internal static IDisposable BeginNativeLabels(string positive, string negative)
        {
            var scope = new NativeLabelScope(positive, negative, _nativeLabels);
            _nativeLabels = scope;
            return scope;
        }

        internal static RelationMemoryDescriptor ResolveCapturedDescriptor(int change)
        {
            if (_currentDescriptor != null)
            {
                // Native modifiers and relation caps can change the amount actually applied.
                return _currentDescriptor.UsesDefaultDuration
                    ? new RelationMemoryDescriptor(_currentDescriptor.SourceId, _currentDescriptor.ContextText,
                        BuildFallbackDescriptor(change).DurationDays, _currentDescriptor.Scope, _currentDescriptor.EventId)
                    : _currentDescriptor;
            }
            var fallback = BuildFallbackDescriptor(change);
            string source = change > 0 ? _nativeLabels?.Positive : change < 0 ? _nativeLabels?.Negative : null;
            return string.IsNullOrEmpty(source) ? fallback : new RelationMemoryDescriptor(
                source, null, fallback.DurationDays, RelationMemoryScope.Personal);
        }

        private sealed class NativeLabelScope : IDisposable
        {
            internal readonly string Positive;
            internal readonly string Negative;
            private readonly NativeLabelScope _previous;
            private bool _disposed;
            internal NativeLabelScope(string positive, string negative, NativeLabelScope previous)
            { Positive = positive; Negative = negative; _previous = previous; }
            public void Dispose()
            {
                if (_disposed) return;
                _nativeLabels = _previous;
                _disposed = true;
            }
        }

        public static void ApplyChange(
            Hero firstHero,
            Hero secondHero,
            int relationChange,
            bool showNotification,
            string sourceId,
            float durationYears,
            RelationMemoryScope scope = RelationMemoryScope.Personal,
            string contextText = null)
        {
            ApplyChangeWithDescriptor(firstHero, secondHero, relationChange, showNotification,
                new RelationMemoryDescriptor(sourceId, contextText,
                    Math.Max(0.01f, durationYears) * Math.Max(1, CampaignTime.DaysInYear), scope));
        }

        private static void ApplyChangeWithDescriptor(Hero firstHero, Hero secondHero, int relationChange,
            bool showNotification, RelationMemoryDescriptor descriptor)
        {
            if (firstHero == null || secondHero == null || relationChange == 0)
                return;

            Hero previousFirst = _personalChangeFirst;
            Hero previousSecond = _personalChangeSecond;
            try
            {
                _personalChangeFirst = descriptor.Scope == RelationMemoryScope.Personal ? firstHero : null;
                _personalChangeSecond = descriptor.Scope == RelationMemoryScope.Personal ? secondHero : null;
                using (Push(descriptor))
                    ChangeRelationAction.ApplyRelationChangeBetweenHeroes(firstHero, secondHero, relationChange, showNotification);
            }
            finally
            {
                _personalChangeFirst = previousFirst;
                _personalChangeSecond = previousSecond;
            }
        }

        public static IDisposable Begin(
            string sourceId,
            float durationYears,
            RelationMemoryScope scope = RelationMemoryScope.Personal,
            string contextText = null)
        {
            int daysInYear = Math.Max(1, CampaignTime.DaysInYear);
            return Push(new RelationMemoryDescriptor(sourceId, contextText, Math.Max(0.01f, durationYears) * daysInYear, scope));
        }

        internal static IDisposable Push(RelationMemoryDescriptor descriptor)
        {
            RelationMemoryDescriptor previous = _currentDescriptor;
            _currentDescriptor = descriptor;
            return new ContextScope(previous);
        }

        // Naming a legacy effect must not silently lengthen its decay, especially for weekly ticks.
        internal static void ApplyChangeWithDefaultDuration(
            Hero firstHero, Hero secondHero, int relationChange, bool showNotification,
            string sourceId, RelationMemoryScope scope, string contextText = null)
        {
            ApplyChangeWithDescriptor(firstHero, secondHero, relationChange, showNotification,
                new RelationMemoryDescriptor(sourceId, contextText, BuildFallbackDescriptor(relationChange).DurationDays,
                    scope, usesDefaultDuration: true));
        }

        private static float GetDefaultDurationYears(int relationChange)
        {
            return Math.Max(0.25f, Math.Min(10f, Math.Abs(relationChange) / 3f));
        }

        internal static RelationMemoryDescriptor BuildFallbackDescriptor(int relationChange)
        {
            int daysInYear = Math.Max(1, CampaignTime.DaysInYear);
            float years = GetDefaultDurationYears(relationChange);
            return new RelationMemoryDescriptor(
                relationChange >= 0 ? RelationMemorySources.RecentFavor : RelationMemorySources.RecentGrievance,
                null,
                years * daysInYear,
                RelationMemoryScope.Personal);
        }

        private sealed class ContextScope : IDisposable
        {
            private readonly RelationMemoryDescriptor _previous;
            private bool _disposed;

            public ContextScope(RelationMemoryDescriptor previous)
            {
                _previous = previous;
            }

            public void Dispose()
            {
                if (_disposed)
                    return;

                _currentDescriptor = _previous;
                _disposed = true;
            }
        }
    }
}
