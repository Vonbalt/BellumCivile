# Bellum Civile - Maintainer Guide

Bellum Civile extends Mount & Blade II: Bannerlord with a connected political simulation: court factions, feudal titles, dynastic succession, internal wars, and negotiated foreign affairs. Relationships, personality, legal rights, wealth, influence, and military strength feed into these systems through shared services.

This README provides a technical orientation and maintenance reference for contributors. Players can find the gameplay guide in **Encyclopedia > Concepts > Bellum Civile**.

For download of released versions go to the mod nexus page in: https://www.nexusmods.com/mountandblade2bannerlord/mods/10609

| Item | Current state |
| --- | --- |
| Documentation revision | December 31, 2026 |
| Module version | See [the checked-in manifest](_Module/SubModule.xml) |
| Target game version | Bannerlord 1.5.8 (War Sails 1.3.8 when enabled) |
| Core runtime | .NET Framework 4.7.2 (`net472`) |
| Required mod dependencies | Harmony, UIExtenderEx, Mod Configuration Menu v5 |
| Optional integrations | Traits of Calradia, Faiths of Calradia, Diplomacy, True Noble Opinion, HAP, RBM Campaign, encyclopedia/banner integrations, Naval DLC / War Sails |
| Branches | `main` for public releases; `bug-fixes` for local development |
| License | [CC BY-NC-SA 4.0](LICENSE.txt) |

### Reading This Guide

Start with the project map and invariants, then follow the section for the system being changed. Balance numbers describe compiled defaults unless a setting or modifier is named. A **day** means a campaign day; durations expressed in **years** use the campaign calendar rather than an assumed 84-day year. Relation-memory durations are quoted at the default 1x multiplier.

The mod centers on term-based court agendas, three-way policy stances, separate legal and actual title hierarchies, personal succession and realm inheritance, bilateral marriage evaluation, relation memories, and score-budgeted peace treaties with hostage pledges. The sections below describe their rules, shared state, and integration points.

## Contents

- [Project Map](#project-map)
- [Critical Invariants](#critical-invariants)
- [Court Politics and Council](#court-politics-and-council)
- [Rebellions and Claim Feuds](#rebellions-and-claim-feuds)
- [Titles, Claims, and Service](#titles-claims-and-service)
- [Succession, Marriage, and Households](#succession-marriage-and-households)
- [Personal Unions and Realm Partition](#personal-unions-and-realm-partition)
- [War and Peace](#war-and-peace)
- [Relations and Personal Politics](#relations-and-personal-politics)
- [Interfaces and Localization](#interfaces-and-localization)
- [Configuration and Extension Points](#configuration-and-extension-points)
- [Persistence and Recovery](#persistence-and-recovery)
- [Optional Integrations](#optional-integrations)
- [Build and Packaging](#build-and-packaging)
- [Verification and Diagnostics](#verification-and-diagnostics)
- [Maintenance](#maintenance)
- [License](#license)

## Project Map

### Runtime Structure

[SubModule.cs](SubModule.cs) initializes Harmony and UIExtenderEx, loads configuration, registers campaign behaviors and models, and schedules deferred UI work. Campaign behaviors own durable state and lifecycle events. Models and calculation services supply shared rules. Harmony patches and UI extensions connect those rules to native actions and screens.

Shared records and services mostly live at the project root. Campaign owners are under `Behaviors/`, native interception under `Patches/`, ViewModels/extensions under `UI/`, and assets under `GUI/` and `ModuleData/`. Several large behaviors are split into partial-class files; inspect those files before assuming the main behavior contains the complete lifecycle.

| Area | Primary entry points and responsibilities |
| --- | --- |
| Court membership and pressure | [FactionManagerBehavior](Behaviors/FactionManagerBehavior.cs), [IdeologyBehavior](Behaviors/IdeologyBehavior.cs), `RebellionPowerHelper.cs` |
| Political scheduling | [CourtAgendaBehavior](Behaviors/CourtAgendaBehavior.cs) and its partial files; objectives, mandates, crises, and execution receipts |
| Council | [PrivyCouncilBehavior](Behaviors/PrivyCouncilBehavior.cs), `PrivyCouncilAssignmentRegistry.cs`, `CouncilIncidentRegistry.cs`, appointment and controversy behaviors |
| Internal conflicts | `CivilWarConflictBehavior`, `CivilWarResolutionBehavior`, `InternalPeaceSettlementBehavior`, `ClaimFeudBehavior`, `ClaimFeudWarBehavior`, `ConflictCallResponseBehavior` under `Behaviors/` |
| Titles and ownership | [FeudalTitleBehavior](Behaviors/FeudalTitleBehavior.cs), `FeudalTitlePlayerActionService.cs`, `FeudalTitleUsurpationAssessmentService.cs`, `FeudalTitleConfig.cs` |
| Title presentation | `FeudalTitleDisplayHelper.cs`, `RealmSovereignSelection.cs`, `RealmNameConfig.cs`, `DynamicKingdomTitleNameHelper.cs`, `Patches/FeudalTitleHeroNamePatch.cs` |
| Crown succession | [CrownAccessionBehavior](Behaviors/CrownAccessionBehavior.cs), elective succession, hereditary loyalty, succession challenge, regency, and dynastic-heir behaviors |
| Estates and realms | [PartitionSuccessionBehavior](Behaviors/PartitionSuccessionBehavior.cs), `FeudalInheritancePlanner.cs`, `Behaviors/CrownPartition*.cs`, `Behaviors/CrownRealmUnion*.cs`, shared `RealmUnion*.cs` services |
| Marriage and betrothals | [StrategicMarriageBehavior](Behaviors/StrategicMarriageBehavior.cs) and scheduler, [RoutineMarriageOffers](Behaviors/RoutineMarriageOffers.cs), [SpecificMarriageProposalBehavior](Behaviors/SpecificMarriageProposalBehavior.cs), [BetrothalBehavior](Behaviors/BetrothalBehavior.cs), [MarriagePayments](MarriagePayments.cs) |
| Household service | [LordshipBehavior](Behaviors/LordshipBehavior.cs), `Behaviors/RetainerIndentures.cs`, `LordshipEligibility.cs`, `LordshipIncome.cs`; household status is not a native occupation |
| War readiness and targeting | [WarPeaceRevampBehavior](Behaviors/WarPeaceRevampBehavior.cs), [WarTargetScoringService](WarPeace/WarTargetScoringService.cs) |
| Conflict score | [WarScoreBehavior](Behaviors/WarScoreBehavior.cs), [PeaceReadiness](PeaceReadiness.cs) |
| Treaties | [ForeignTreatyBehavior](Behaviors/ForeignTreatyBehavior.cs), `TreatyAiDraftService.cs`, `TreatyDraftService.cs`, `TreatyRatificationService.cs`, `TreatyWarScoreAccounting.cs` |
| Hostages and clients | `HostagePactBehavior`, `VoluntaryPactProposalBehavior`, `RetainedTreatyPrisonerBehavior`, `HouseholdRansomBehavior`, `ClientKingdomBehavior` under `Behaviors/` |
| Defensive pacts and threat | [DefensivePactBehavior](Behaviors/DefensivePactBehavior.cs), [DefensivePactThreatBehavior](Behaviors/DefensivePactThreatBehavior.cs), `DefensivePactEligibilityRules.cs`, `DefensivePactFrontierCache.cs`, `DefensivePactTreatyJournal.cs` |
| Relations | [DynamicRelationBehavior](Behaviors/DynamicRelationBehavior.cs), `DynamicRelationBaselineHelper.cs`, `RelationMemoryService.cs`, `RelationMemoryRecord.cs` |
| Shared spending | [NpcInfluenceBudgetService](NpcInfluenceBudgetService.cs); reserves, payments, refunds, and telemetry |
| Settings and saves | `BellumCivileSettings.cs`, `BellumCivileOptions.cs`, `BellumCivileConstants.cs`, [BellumCivileSaveDefiner](BellumCivileSaveDefiner.cs) |

### Models and Decisions

`BellumFeudalClanFinanceModel` supplies title/service accounting and visible council salaries. `BellumClanPoliticsModel` adds council influence. Council settlement models wrap patrol, militia, construction, and food calculations. `DynamicArmyManagementModel` wraps the preceding army model supplied by Bannerlord's generic `AddModel<T>`. It respects earlier refusals, filters the approved roster, and applies Bellum's cost and logistics modifiers. `DynamicSuccessionModel`, `BellumMarriageModel`, and `BellumAgeModel` connect succession, matching, and adulthood to native systems.

Fief, policy, expulsion, and council deliberation behaviors prepare their respective votes; `DelayedVoteReliability` handles stale decisions and pending records. Bellum-created decisions must enter through `IdeologyBehavior.AddDecisionAsModAction` where required, so native-decision interception does not block Bellum's own proposals.

Wrapped models capture the model already registered at startup and delegate unrelated calculations to it. This is why load order matters for economy and diplomacy integrations. Army management, succession, and marriage have their own registered models; do not assume every model uses the same wrapping strategy.

### Shared Terminology

| Term | Meaning in this project |
| --- | --- |
| House / clan | A noble family and its engine `Clan`; household membership can change without erasing a person's dynastic rights |
| Realm / kingdom shell | The engine `Kingdom` that owns political membership, wars, policies, and decisions |
| Crown | A sovereign political title; its legal tree can outlive or differ from its kingdom shell |
| De jure / de facto | Legal ownership and hierarchy / actual possession and hierarchy |
| Agenda / motion | Scheduled political business / the specific action or objective selected for it |
| Filing mandate | A faction leader's time-limited authority to submit a policy or council proposal |
| Elective mandate | The sitting ruler's term of office, governed by realm law |
| Receipt / journal | Saved evidence of a completed action / the record coordinating a multi-stage transition |

## Critical Invariants

- **Legal ownership and possession are separate.** De jure titles establish rights and legal hierarchy. De facto control determines possession, service, military authority, and displayed rank. Capture alone does not confer legal ownership.
- **A campaign kingdom and a legal Crown are different objects.** Temporary war kingdoms conduct conflicts without becoming sovereign legal roots. A legitimate Crown may survive destruction or absorption of its kingdom shell.
- **Court affiliation does not create a military alliance.** Calls to arms require a qualifying title-vassal, marriage, or friendship tie; ideology can modify acceptance.
- **The court agenda schedules NPC political business.** Do not restore independent random meeting or vacancy schedulers. Player rulers retain paid, on-demand actions under ordinary legal rules.
- **The ruler cannot occupy a council seat.** Appointment, dismissal, and override powers do not make the ruler a candidate.
- **Peace willingness, treaty acceptability, and War Score are separate.** Exhaustion encourages settlement; it cannot authorize unavailable terms or over-budget demands.
- **The revamp toggle is a behavior boundary.** With it off, native war and peace must remain functional. With it on, foreign peace uses the Parley lifecycle, including redirects from stale native decisions.
- **Saved decisions are not rerolled on load.** Preserve heirs, agenda dates, selected targets, ballots, and legal history. Repair impossible references conservatively.
- **Multi-stage transfers require evidence of completion.** A started native action is not proof that it returned successfully. Reconcile journals before retrying irreversible work.
- **Presentation refreshes do not rewrite rights.** XML/style changes may refresh configured names, but preserve legal owners, historical origins, and explicit player renames.
- **Identifiers are stable; names are presentation.** Never use localized text as a save key, title identity, or integration lookup.
- **Optional integrations remain optional.** Core systems must load without their assemblies. Cache reflection and report unsupported paths without corrupting campaign state.

## Court Politics and Council

### Crown and Court Blocs

Permanent realms have three standard member blocs: **Nobility**, **Glory**, and **Liberty**. With a ready Faiths of Calradia provider, **Tradition** can also form. The **Crown** represents the ruling house separately.

| Bloc | Main interests |
| --- | --- |
| Nobility | Landed rights, claims, hierarchy, noble representation, and dynastic diplomacy |
| Glory | Military standing, campaigns, conquest, subjugation, and victory |
| Liberty | Prosperity, trade, peace, limits on royal power, and shorter elective mandates |
| Tradition (optional) | The faith upheld by its houses, local customs, lawful inheritance and internal peace |

Affiliation combines the leader's traits and training, legal rank or clan tier, and bounded social ties. Tradition uses faith, devotion, observance and culture instead of the ordinary training bonus. The ruler cannot be an ordinary member. Legacy faction identities remain reserved for save migration.

**Court Alignment** on a court leader or member portrait explains present affinity, not the historical reason for joining. [CourtAlignment](Behaviors/CourtAlignment.cs) uses the term scorer and incumbent switch rule for one house per hover. It does not roll ties, review faith, advance isolation, or predict other houses' decisions. Founding and disbandment are conditional; player allegiance stays voluntary. [CourtAlignmentTooltip](UI/CourtAlignmentTooltip.cs) uses the realm's configured faction names. Check `--player-court-affiliation`, `Tests/CourtPoliticalPosition.Tests.ps1` and `Tests/CrownPanelCleanup.Tests.ps1`.

NPCs need two willing houses to found a court faction. Initial and daily assignments consider only unaffiliated NPCs; the court term review also considers members willing to switch (a 4-point lead, or 8 for leaders). Score all candidates before changing memberships. An unsupported first choice falls back to the best eligible existing or newly viable faction. If at least two unassigned houses have no option, they found the mutually eligible faction with the highest combined score. Rank founders by clan power, influence, tier and finally clan ID. The player can still found alone for 100 influence. Single-house factions can recruit but need a second eligible house to propose motions; remove empty factions only after transfers settle.

Court members and leaders can ask another vassal house to consider their faction through Charm or a gift. [CourtAppealDialogue.cs](Behaviors/CourtAppealDialogue.cs) prices the gift and sets argument difficulty from the house's unmodified preferences. The first argument spends that house's persuasion attempt; failure still allows a gift. Both methods share a limit of three successes per realm per court term. Gifts use the vote barter pre-payment check but promise no vote and reserve no influence.

[CourtAppeals.cs](Behaviors/CourtAppeals.cs) saves the speaker, house and original faction. Only the portrait forecast and the next opening membership review add the eight points, outside the social bonus cap. The review still applies the normal switching thresholds. A replacement head or a re-founded faction does not inherit the agreement. Expire attempts and successes when that realm opens its term, including for absent houses, not when term preparation is queued. A sworn player house counts on either side of a social tie even if flagged as minor.

At each term opening, after recruitment, a lone NPC house starts or advances its isolation counter (saved on the faction). After three full terms alone it joins its preferred eligible alternative without the leadership threshold. Receiving a second member resets the count. A faction without a destination or with unfinished business waits rather than losing its last house. A lone player house is never reassigned, and a pending player return from a temporary realm protects its faction.

During a civil war, keep rebel houses in `FactionObject.AbsentHouses`, separate from the court's active `Members`. Both sides of an armed private feud use the same rule. Plots alone do not suspend membership. Absent houses contribute no court votes, power or influence and cannot join a second revolt through their court faction. Their actual war roster is separate. Pause isolation, use the strongest eligible house as acting leader, and preserve a dormant faction if everyone is away. Restore the original leader and affiliation only for eligible houses returning to the same court. The player's existing return record still handles successor realms.

Joining or leaving creates no direct relation award or penalty. A live condition supplies +10 for shared affiliation or -10 for different blocs within the same realm. Unaffiliated and cross-realm pairs receive neither.

The ruler may favor a bloc once per term for **100 influence**, or remain impartial for free. NPC choices respect influence reserves. Favor can extend applicable faction-objective support to the ruler without making the Crown a faction member.

### Terms, Motions, and Mandates

Ordinary agendas open once per configured term, default **84 days**. Nomination lasts one eighth of the term (rounded down, minimum one day). A term-bound ballot cannot use more deliberation days than remain after its session. Rally support lasts up to a quarter of the recorded term or until the objective deadline, whichever comes first. Membership and leadership settle before motion selection. Eligible blocs normally require two houses. Registered candidate sources propose weighted, valid business; a bloc without viable business waits for the next term.

Term dates stay aligned when many realms are due at once. `CourtTermScheduler` normally budgets five realm preparations per day, spreads openings across campaign hours, and raises the budget where necessary to meet filing deadlines. The Factions tab shows that the agenda is still to be announced while its preparation is queued. Regular maintenance and deadline-sensitive business continue separately.

Player faction leaders receive **Approve / Block / Substitute** choices. Taking leadership at term opening also triggers review of the pending motion. Substitution exposes eligible alternatives and has an influence cost. Policy and council motions can grant a filing mandate: the leader uses the normal Policies or Privy Council buttons during that window. Missing an unused mandate angers the faction; unrelated decisions do not consume it.

The agenda saves dates, targets, deadlines, outcomes, and execution receipts. Success, failure, invalidation, and player neglect are distinct results. An objective can encourage war, marriage, trade, or peace without guaranteeing acceptance by the relevant parties.

For higher-title motions, [CourtTitleGrantObjectiveSource](CourtTitleGrantObjectiveSource.cs) ranks eligible recipients before the selector considers one house per title. Nobility petitions require a claim or existing legal right. The Crown may also recognize a house without a claim if the Crown owns both rights, the house personally controls **all** immediate de jure children (at least one), and ruler relations are **+30** or better. Do not count a county's baronies as direct control of a duchy. Territorial fit adds +30 for full control, +15 for a strict majority, 0 for half or -10 for less; subtract 20 for a Crown majority and 25 for skipping a rank. The NPC court threshold remains 60. Recheck the original basis of the grant before payment.

An authorized higher-title court grant to the player opens **A Royal Honor**, offering **Accept the honor / Refuse** before the Crown spends influence or transfers rights. Acceptance uses the ordinary grant rewards; refusal withdraws matching motions without charging the Crown or penalizing a nobility petition, and adds a **-10 personal grievance for two in-game years** under the normal relation-memory rules. The offer describes legal and/or practical rights, never transfers subordinate settlements, and does not change settlement votes or direct hierarchy grants. Recipient responses are saved; already-paid grants from older saves retain their recovery path. Focused engine checks: `--court-title-grants`.

| Motion family | Main owners and purpose |
| --- | --- |
| Laws and council | Eligible blocs propose policies or appointments; Nobility seeks longer elective terms and Liberty shorter ones |
| Campaigns and claims | Glory pursues war, subjugation, and rallying; Nobility pursues claimant campaigns and title grants |
| Foreign relations | Nobility pursues dynastic marriage/alliance objectives; Liberty pursues peace, trade and prisoner exchanges; Tradition may seek peace |
| Crown government | Land/title grants, treason/revocation business, faction accommodation, and council replacement |
| Crown foreign affairs | Seeking protection, preparing client liberation, granting a barony to a client, integrating a long-standing client, and punitive expeditions against a defiant client |
| Crises and activities | Political challenges, council vacancies, feud peace enforcement, and mood-driven session activities |

The **player ruler does not receive the NPC term-opening Crown business invitation**. Existing policy, council, title, and expulsion interfaces remain available. Special prerogatives live in **Crown Actions**. Non-rulers see a disabled control with an explanation. Current agenda reflects active proceedings without imposing another scheduling gate on the player.

| Crown Action | Cost and reuse rules |
| --- | --- |
| Appease a court faction | 100 influence plus 25 per member house; +20 mood accommodation; one full-term cooldown across appeasement targets; cannot stack or refresh |
| Prepare for liberation | 100 influence; +20 Liberty Desire preparation; one full-term cooldown; ordinary readiness and declaration rules still apply |
| Seek foreign protection | 100 influence even if refused; one full-term cooldown after sending the appeal |
| Grant land to a client | 100 influence plus the transferred holding; excludes the last fief, sieges, disputes, wartime occupations, and pending distribution |
| Integrate a client / Launch a punitive expedition | 100 influence to file either motion; normal Crown ballot afterward, with separate eligibility and deadlines under [Client Kingdoms](#client-kingdoms) |
| Enforce Peace | Realm-wide decree: 100 influence includes one conflict (an armed one first), plus 50 per additional unarmed feud and 75 per additional private war; triple cost in peacetime; 84 days of Royal Peace |

Cooldowns are saved per realm and action, not reset by switching a target or ruler. This is separate from the active benefit: ruler replacement ends an appeasement accommodation, while changed rulership or clientage ends liberation preparation. See `Behaviors/CourtPlayerCrownActions.cs` and `Behaviors/CourtCrownActionCooldowns.cs` for presentation and receipts.

### Mood and Policy Stances

Mood ranges from -100 to +100. Material baselines reflect landholding, law, centralization, welfare, war, and council representation. Event shocks are separate; their temporary history entries use the rule that magnitude `N` remains listed for `N` days. This display duration is not a personal relation-memory duration or a replacement for an activity's saved lifetime. Mood-driven activities compete in the agenda pool rather than running as an independent scheduler.

[ModuleData/bellum_policy_agendas.xml](ModuleData/bellum_policy_agendas.xml) distinguishes **Support**, **Neutral**, and **Oppose**. Unlisted non-Crown policies are neutral. Crown-designated centralizing policies use current bloc mood:

| Faction | Oppose | Neutral | Support |
| --- | --- | --- | --- |
| Nobility, Glory, Liberty | 20 or below | Above 20, below 60 | 60 or above |
| Tradition | -20 or below | Above -20, below 0 | 0 or above |

[CourtPolicyStanceRules.cs](CourtPolicyStanceRules.cs) supplies the shared rule. Eligibility, voting, mandates, and card colors use the same stance: blue for support, untinted for neutral, red for opposition. Reactions use pre-outcome stances, so a result's own mood shock cannot redefine betrayal retroactively.

Enacted laws affect baseline mood through their **configured interests**, never through the current vote. Each supported law gives +10 and each opposed law costs 10. The three core factions also lose 5 per Crown law regardless of stance. Tradition instead earns +5 per supported Crown law (maximum +20 total) in place of the usual +10, with no centralization penalty. The default roster covers 32 base-game and 11 War Sails policies; each core faction supports 13 and opposes 14 across both sets.

### Political Power and Challenges

Projected conflict power combines military strength and influence, not wealth. Pledged houses contribute their own power and are the only sponsors that can draw expected support. Uncommitted houses do not sponsor chains of vassals or friends. An eligible direct vassal is capped by its service share; qualifying friends, marriage allies and close dynastic kin are capped at 50% before willingness is applied. Multiple routes do not stack. Opposing commitments are excluded, loyalist mood affects commitment, and the ruling house belongs to the loyalist side. An NPC ruler assessing whether to concede uses a more conservative estimate than the faction's displayed forecast.

At the ordinary rebellious mood threshold of **-60**, a bloc can challenge the ruler when projected support is credible. Other hostile blocs may form a grand coalition. Emergency -100 attempts have bounded retry rules. These conflicts seek abdication through the appropriate succession handler; faction mood cannot manufacture a throne claim.

### Privy Council

The Council appears inside `Court of {SOVEREIGN_TITLE_NAME}` in the Factions tab. Its short territorial name comes from the title hierarchy rather than `Kingdom.Name`.

| Office | Permanent role |
| --- | --- |
| Marshal | Delegated authority to summon the realm host when restricted feudal calls are enabled |
| Chancellor | Competence-based motion discounts for the councillor's faction and mitigation of unresolved feud pressure |
| Seneschal | Improves feudal service income reaching the Crown |
| Spymaster | Acts as the realm's intrigue proxy and modifies offensive/defensive intrigue |
| First Advisor | Additional council support; unlocks above 30 towns and castles |
| Second Advisor | Additional council support for an empire-tier sovereign, unless the seat is used by the Chaplain |
| Chaplain (optional) | Replaces the Second Advisor in every permanent realm with a supported, active Faiths provider |

[Chaplaincy](Chaplaincy.cs) reuses the sixth seat (`SecondAdvisor`, index 5). The First Advisor becomes **Advisor** and keeps its size requirement. When changing modes, the assignment prefix distinguishes the two offices: vacate the mismatched appointment without disgrace and reset its duties. A short provider interruption suspends effects without replacing the office. Do not add an enum entry or renumber seats.

The normal appointment pool is restricted to practising or devout vassal leaders who share the ruler's faith and are not known to be excommunicated. Missing information bars a nomination but is not grounds for dismissal. A confirmed loss of eligibility vacates the office at the daily review. Tradition favors this appointment and its members receive +5 merit, but membership is not required. A Chaplain sharing the faction's faith adds 10 to its mood baseline; a different faith subtracts 10. A vacancy is neutral.

Sustainable core offices are limited by eligible council clans, up to four. Unsustainable vacancies are excused. Occupied seats normally grant daily influence and a competence-scaled salary. Salary enters the clan-finance model and its named breakdown, not an invisible separate daily payment. `PrivyCouncilOfficeRecord` saves `HolderClanId`; runtime calculations resolve the councillor through that clan's current leader.

Tooltips show competence, contributing skills, controversy, support, and assignment effects. Candidate competence appears in appointment voting. A nomination ballot produces three candidates for the kingdom decision. The player's realm receives deliberation and persuasion/bribery dialogue; NPC-only appointments can resolve synchronously at their scheduled session.

Named Crown and court-faction appointment motions reserve one ballot place for their eligible nominee; the other places follow the nobles' nomination ranking. The same shortlist rule is used for AI forecasts and restored decisions. NPC sponsors favor their own nominee unless they have an explicit voting pledge, while ordinary influence costs and reserves still apply. Sponsorship guarantees consideration, not victory. Existing nominee eligibility and NPC vacancy-recovery rules remain in force.

Unfiled council appointments are checked before payment: an expired term motion is cancelled without spending influence; a still-valid delayed motion receives its original captured deliberation interval when its old ballot date has passed. Explicit player Crown business is not expired as a term-bound NPC motion. Already-filed ballots retain their original dates and bounded retry rules. The queue independently rejects past ballot dates.

**Appoint** costs 100 influence before applicable Chancellor discounts. A faction leader needs an active mandate; a player ruler can file directly. **Dismiss** is ruler-only, costs 100 influence, applies grievances/mood effects, and leaves a vacancy. Overrides have their own influence and relation costs.

Selecting the player's own seat replaces Dismiss with Resign. Resignation costs no influence, records a -5 personal grievance with the ruler, and opens a normal vacancy without disgrace or a faction penalty. A filed appointment for that seat or pending dismissal at 100 controversy takes precedence. Resignation cancels unfinished duties and, for the Marshal, releases army orders and refunds undelivered messages.

Captured councillors retain their office, tenure, salary, influence and court representation under both player and NPC rulers. Their duties pause, controversy rises by **0.5 per day**, and normal daily recovery stops. Captivity subtracts **10 points** from the incumbent's appointment support score, or **20 points for a Marshal during war with another kingdom**. These are score penalties, not percentage-point deductions from displayed court support. Release removes the temporary penalty and resumes duties and recovery.

Private war takes precedence over captivity. A councillor on either side keeps the seat but draws no pay or office influence. Suspend duties, ordinary pressure and recovery, preserve the commission's progress and saved roll, and charge **5 controversy per seven days**, prorated daily. Apply the same retention vote penalty as captivity, once. Only the armed phase counts. Settlement resumes the work, never clears controversy or reverses a dismissal. Check `--council-captivity`, `--player-court-affiliation` and `--royal-peace`.

Captive incumbents remain eligible for retention votes; other captive nobles cannot become new appointees. Replacement motions follow normal support, term, cooldown and influence rules, without a capture-triggered emergency queue. At **100 controversy**, any councillor, including an advisor or player, is dismissed through the ordinary disgrace process. A new holder begins with cleared controversy and a default assignment. Existing saves retain old dismissal history and valid pending proceedings; previously dismissed holders are not automatically reinstated.

### Competence, Controversy, and Support

`PrivyCouncilBehavior.CalculateCompetence` combines two skills and one attribute:

| Office | First skill | Second skill | Attribute |
| --- | --- | --- | --- |
| Marshal | Tactics | Leadership | Endurance |
| Chancellor | Charm | Steward | Social |
| Seneschal | Steward | Trade | Intelligence |
| Spymaster | Roguery | Scouting | Cunning |
| Advisors | Charm | Leadership | Social |
| Chaplain | Charm | Steward | Social |

Each skill contributes up to 40 points after clamping to 0-300; the attribute contributes up to 20 after clamping to 0-10. Raw competence therefore ranges from 0 to 100. Advisor bonuses can change effective core-office competence. Assignment benefit and drawback multipliers use that effective value; 50 is their neutral baseline. Do not substitute a candidate's raw competence for the incumbent's effective runtime value when displaying assignment effects.

Core-office controversy attributes failures to the responsible office: military reverses to the Marshal, diplomatic/court failures to the Chancellor, economic distress to the Seneschal, and hostile intrigue to the Spymaster. Successes can reduce it. For each realm and battle, noble captures and battle deaths share **two independent 15-point limits**, one for losses and one for victories. Count actual changes after scaling and clamping, persist both budgets until the encounter ends, and exclude executions. Siege losses and conquests are separate (+15/-15). A peace treaty with daily tribute costs the paying Chancellor 20 and relieves the receiving Chancellor by 20. Read the signed value from `StanceLink.GetDailyTributeToPay` at peace, not a proposed treaty. Ruler controversy derives from core-office controversy and sustainable vacancies and feeds rebellious intent.

`PrivyCouncilOfficeRecord.Controversy` is clamped to **0-100**, not an unbounded accumulator. All occupied offices, including advisors, recover **0.02 + 0.0016 times competence** per campaign day while their holder is free (0.02-0.18 points). Positive event shocks and recurring pressure use multipliers of 1.25, 1.10, 1, 0.90 and 0.75 at competence thresholds 0, 20, 40, 60 and 80; relief is not multiplied. Core-office recovery uses effective competence; advisor recovery uses the advisor's own competence. Support separately measures political security through competence, relations, representation, appointment history, monopolies, and current conditions. Low support is not the same as high controversy.

The UI uses the following bands, with each lower bound inclusive:

| Value | Competence | Controversy | Support |
| --- | --- | --- | --- |
| 0 to below 20 | Inapt | Unblemished | Isolated |
| 20 to below 40 | Mediocre | Questioned | Contested |
| 40 to below 60 | Average | Contentious | Accepted |
| 60 to below 80 | Skillful | Scandalous | Respected |
| 80 to 100 | Masterful | Ruinous | Entrenched |

Compatibility integrations should read these as separate metrics, not label a controversial office as a contested vote. Presentation is in `CouncilCompetencePresentation.cs` and `UI/VanillaTabs/Kingdoms/Factions/PrivyCouncilVM.cs`.

### Assignments and Incidents

The four core offices and the Chaplain use saved commissions. The ruler chooses work, then preparation takes 10-20 campaign days (20 minus rounded effective competence / 10). One saved roll yields full success with probability p = competence / 100, a setback with (1-p)^2, otherwise limited success. Full success removes 8 controversy and gives +2 ruler relation. A setback adds 12 controversy scaled by the saved starting competence and costs 2 relation. Petition scope multiplies both controversy outcomes, not the relation change. A limited result halves the benefit and neither rewards nor penalizes. The consequence period lasts 30 days and is the cooldown. There are no weekly assignment charges. Pre-commission core and Chaplain assignments transition to 30 days of their previous effects without a result roll. Ordinary Advisors retain standing duties and their 30-day change cooldown.

Daily processing advances work independently of staggered weekly NPC selection. Captivity pauses work and effects. A change of officer during preparation cancels the work; a successor cannot claim credit. A free core officer left idle by a player ruler loses one relation per week after a week's grace. The normal office benefits are independent of selection. Funded benefits draw on the existing Crown finance path only during active results. The table gives successful effects at average competence, before petition and other modifiers.

Recurring administrative pressure is capped at 3 per core office per 7 days before competence adjustment. Weekly pressure and mediation are prorated by the calendar week length; event amounts are not. The Seneschal counts each hungry or low-loyalty stronghold once (6 times its share, with at least six holdings in the denominator); a prosperity decline above 2% counts only on comparable holdings. A low-loyalty town uprising costs the Seneschal 10, not ordinary transfers or noble rebellions. Ordinary new rebellions cost the Spymaster 12 at outbreak and 0.5 per 7 days each thereafter (up to 1 combined). A successful hostile plot costs the defending Spymaster 5, while uncovering it removes 5. Use the parent realm when the plot aids rebels. An accepted investigation uses the personal result instead, never both. Aborted or recalled missions do not count. Vacant or captive seats skip ordinary pressure. Event shocks, captivity, vacancy and actual recovery are separate. The tooltip records the last completed week.

| Office | Assignment | Baseline effect and tradeoff |
| --- | --- | --- |
| Marshal | Organize Patrols | About 10% larger patrols, 15% faster formation; protection failures cause 25% more controversy |
| Marshal | Train the Militia | +10% positive militia growth and veteran chance; -10% village production |
| Marshal | Oversee Logistics | -15% army cohesion loss and army-party food consumption |
| Chancellor | Appease the Nobility | About +1 relation weekly with an estranged loyal vassal, up to +25 |
| Chancellor | Improve Foreign Relations | About +1 relation weekly with an estranged neighboring ruler at peace, up to +25 |
| Chancellor | Fabricate Grievances | Ruling-house fabrication 25% faster with +5 percentage points discovery risk |
| Chancellor | Reassure Other Realms | Up to 100% faster threat decay after the realm-size adjustment |
| Seneschal | Audit Vassals | +10% feudal service income to the Crown |
| Seneschal | Subsidize Infrastructure | +10% construction; 50 denars per stronghold daily, only when the full cost is affordable |
| Seneschal | Stockpile Provisions | Up to +2 food per stronghold daily; 30 denars per stronghold, all-or-nothing funding; HAP uses market requisition instead |
| Seneschal | Restore Order | +0.5 daily loyalty where loyalty is below 40 |
| Spymaster | Counter-Espionage | +15 defensive intrigue, +5 percentage points hostile-claim discovery, -5 offensive intrigue |
| Spymaster | Uncover Dissent | 15% slower covert rebel growth, +10 percentage points hostile-claim discovery |
| Spymaster | Sow Rumors | +15 offensive intrigue, -5 defensive intrigue |
| Advisor | Counsel the Crown | +5 effective core-office competence; two advisors cap at +8 |
| Advisor | Mediate the Council | +5 support and about -1 controversy per 7 days at the worst core office; ordinary combined caps +8 and -1.5 |
| Advisor | Represent Court Interests | +5 faction mood baseline and -5 rebellious intent; same-faction representation does not stack |
| Chaplain | Spread the Faith | Faiths settlement pull toward the ruler's faith: 1 to 10 by competence, 5 at average. Covers the realm's towns, castles and bound villages. |
| Chaplain | Strengthen Devotion | Add 1 devotion on days 14 and 28 of a full result to each adult noble sharing the ruler's faith in non-mercenary noble houses. |
| Chaplain | Promote Religious Concord | Offset 25-75% of negative religious opinions between different houses of the same realm, 50% at average. Requires Relationship Memory. |

The staggered AI review uses religious differences between the Crown and vassals, the ruler's devotion and the presence of fiefs, without running a foreign-target search. The settlement callback only reads a cached answer; rebuild on the campaign thread after relevant changes, not once per settlement. Faiths controls conversion. No direct faith changes or new saved provider objects.

Player rulers have a 25% petition check around the midpoint of preparation, including the Chaplain's nine possible petitions. Reuse the incident's narrative, not its independent result roll. Endorsement scales stakes to 125%, a veto to 75% and -2 councillor relation, a limited trial to 50%. Standing duties keep the 14-35 day reviews, 10% per eligible duty, 30-day endorsements and 15-day trials. Only one petition may be pending. All use an 84-day per-incident cooldown. Keep legacy incident IDs and effects readable.

A player Marshal, Chancellor, Seneschal, Spymaster or Chaplain may receive one optional personal errand at a time. [Council tasks](Behaviors/CouncilTasks.cs) roll once when work starts (10% plus half the effective competence in percentage points), queue the letter for the map and use the preparation deadline. Daily review only rolls for unchecked work from an older save. After answering, 14 days must pass before the next invitation.

Foreign campaigns and loyalist civil wars suspend new ordinary invitations, including letters not yet accepted. Private feuds do not. Keep commission preparation, existing errands and NPC work running. Do not put this gate in `MayOffer` or `ValidTask`: the real foreign-spy investigation remains available in war, and accepted errands should only lapse for their usual reasons. The Marshal's per-war campaigns run separately.

The council settles tasks before resolving the commission, not through native hourly quest timeout. Success reduces controversy by 5, raises full success chance by 15 percentage points and prevents a setback. Accepted failure adds 5 controversy and lowers the chance by 15 points. Accepted personal quests, including foreign investigations, grant +2 relations with the ruler on success or -2 on failure. The personal memory includes the quest title. Declined or cancelled quests have no such effect.

[The journal](CouncilQuestJournal.cs) shows the next step, findings and a separate outcome for each duty. [CouncilErrandQuest](CouncilErrandQuest.cs) previews the reward using the commission's saved competence without altering the roll. Select destinations once using a straight-line travel allowance. Completion and excusal masks allow visits in any order. Drop lost, besieged or recovered sites independently. Cancel without penalty if nothing remains and no work was done. A poor decision can require a second hearing after 24 hours at that site only; warn before choices in the last day, when a delay would fail the errand.

- [Marshal](Behaviors/CouncilMarshalTasks.cs): meet the road wardens, then defeat two bandit parties or a hideout within 40 land map units. Use actual player victories, including a successful hideout assault by troops sent in. After 24 accumulated hours outside settlements in the district, a clear road also suffices. Check local threats at selection and after each watch, not on every tick. The Muster requires inspections (+3 militia each) and eight player promotions from tier 1 or 2 to a higher tier, in any order. Logistics confirms three pack animals per depot, cheapest eligible stacks first. Recheck the exact equipment before taking anything.
- [Audiences](Behaviors/CouncilAudiences.cs): three Chancellor cases and the Chaplain's wartime vow start with a local inquiry. Evidence, the listener's traits and personal relations affect native Charm persuasion. Seek two successes in three arguments; allow leaving before committing. Never charge influence. A successful audience also grants +2 between the ruler and the listener. Old Chaplain briefs without a named contact keep their original settlement route.
- [Hearings](Behaviors/CouncilTaskDialogue.cs): use up to two sites for local disputes, charters, preaching and inspections. A Seneschal brings 30 grain each to up to three hungry garrisons below 50 food, or 20 hardwood each to up to two worksites. Older briefs retain 20 grain or 10 hardwood. Settle the builders' dispute before deducting timber. Restoring order offers a choice between 3 loyalty and 1 loyalty plus 2 security.
- Whispers of Treason follows a particular rebel faction that does not include the player. Cancel if the faction disbands or rises. Counter-Espionage inspections are distinct from *A Stranger in Our Midst*. That investigation follows an actual NPC mission, with a 20-point tip bonus for Counter-Espionage. Consume the verdict only after validating the original mission. Defeating the right suspect guarantees exposure; a wrong accusation or defeat subtracts 10 percentage points down to the normal floor. A missed tip or unanswered invitation leaves discovery alone. Only credit the commission if the same Counter-Espionage undertaking is still in preparation when the plot resolves.

For testing, use `civilwars.appoint_council Seneschal` as a vassal, then `civilwars.council_task status` or `civilwars.council_task offer` during preparation. The latter bypasses only the opportunity roll. As ruler use `civilwars.trigger_council_incident` during preparation.

As Spymaster, use `civilwars.council_task investigation` to choose an eligible sponsor automatically, or append a kingdom name or ID, e.g. `civilwars.council_task investigation Vlandia`. Use a test save. This queues **A Stranger in Our Midst** and dispatches a real ten-day Incite Revolt mission, even if the player later declines the invitation. It skips the scheduling and invitation rolls but requires NPC subterfuge, a free errand slot, a reachable town not under siege and a valid foreign sponsor with no mission underway. The sponsor pays 80,000 denars and must retain 100,000. An undetected plot costs the least loyal town up to 40 loyalty. Run `--council-captivity`, `--subterfuge`, and `--army-api` in the succession harness. Question the three Suspicious Travellers in the town scene. The accusation starts a native street fight against the selected agent. On leaving town, showing the watch the royal seal resolves only the matching paid mission. If the player waits in town through the deadline, the ordinary mission timer handles the verdict and logs the watch's report. Test correct and mistaken accusations and defeat, including reloading before leaving town.

Chaplain commissions scale settlement pull and concord by outcome and petition scope. Concord can remove at most the whole penalty. Refresh the settlement and concord caches when effects change or expire. Faiths takes whole devotion points: round twice the benefit, split between days 14 and 28, giving the later day any odd point. Legacy standing work keeps the original 14-day calendar and fractional carry (office field 18) until expiry. For a manual check as ruler, assign Spread the Faith and run `civilwars.trigger_council_incident chaplain_spread_local_tongue`.

### Royal Orders and Marshal Campaigns

`RoyalArmyOrdersBehavior` handles commands from the player as ruler or serving Marshal. Use the existing council record for command authority. Losing authority invalidates standing orders and refunds undelivered orders. `RoyalArmyOrdersMixin` adds the controls to the Armies tab. **Support** spends influence for 10 cohesion; **Orders > Support Army** assigns an escort. These are separate actions. Royal commands defer to BannerlordMilitaryAIOverhaul when it is loaded.

- **Dispatch:** reserve the quoted influence (50 for the Marshal, 75-150 for other commanders according to court mood). Save the messenger separately from the active order. Only the accepted order affects movement and `HasActiveRoyalOrders`. Release recalls a pending message first; a second use releases any standing order.
- **Delivery:** `RoyalMessenger` samples campaign positions once at 120 map units/day. The MCM travel cap defaults to 3 days (0 disables travel; an unknown position uses the cap). A busy commander has up to 3 additional days from arrival. Revalidate the target and the army's ability to comply before replacing the old order. Transfer the reservation to the commander's clan on acceptance; otherwise refund it. Accepted orders are not refunded.
- **Execution:** allow 30 days for a siege or 15 for raids. Reinforcement, patrol and escort allow 15 days to arrive and another 15 on station. Patrols rotate between the stronghold and its villages. Report failures by inquiry and completion in chat. Dispersal can fire after the army loses its leader party; use saved order data for reports. Escort orders have no settlement target.

With the War and Peace revamp enabled, `MarshalCampaignBehavior` tracks one campaign per eligible foreign war or loyalist civil war, including midwar appointments. Exclude private feuds, temporary enemy realms in foreign wars and rebel-side service. Each saved `MarshalCampaignEntry` links one war record to its pending letter or quest. Legacy single-quest and pending-messenger saves are imported on load. `MarshalCampaignPlan` maps the declaration motive to a goal. `MarshalCampaignQuest` tracks realm-wide territorial and regional plunder objectives. Major engagements, retaliatory raids and rescues require personal participation. Every 5-8 days, compare secondary tasks across fronts: royal rescue, relief, recovery, other rescues, battle, then retaliation. Only one may be active across all campaigns. Space letters by 6-12 hours.

Civil war objectives depend on the rebellion, available targets and ruler traits. A loyalist capture counts permanently. Independence requires 1/2/3 rebel strongholds for 1-2/3-4/5+ starting holdings when assigned occupation. Civil battle orders require two personal victories. Snapshot disputed holdings before restoring Crown claim occupations. Resolve military goals before reunification, reduce failure penalties on loyalist victory and withdraw orders when the ruler is deposed or the cause lapses.

In a punitive expedition the overlord's Marshal must personally win a major engagement and the realm must hold at least one enemy stronghold at negotiation. The client defends its original holdings. In a liberation war the client must remain independent; the overlord must restore clientage, absorb the client or conquer its entire original domain. Judge these political outcomes after treaty execution, not at the native peace event, which precedes clientage and vassalization.

Count each qualifying field or siege relief victory once, against at least 200 enemy troops at the outset. Regional plunder requires every bound village raided or the stronghold pillaged or devastated by the realm. Rescue orders prioritize the ruler, then the dynastic heir, then other ruling family members. Otherwise any eligible captive noble of the realm will do. Withdraw the order without penalty if the named target or all eligible captives become unavailable.

Both the commission and verdict use the messenger travel rule. Peace seals the outcome before the verdict arrives; an unfinished campaign lasting less than 3 days is cancelled without penalty. Losing the office during the war cancels the assignment. Do not apply a delayed controversy change to a successor.

For testing, use `civilwars.appoint_council Marshal` as an eligible vassal, then `civilwars.marshal_campaign status` or `civilwars.marshal_campaign advance` during a foreign or loyalist civil war. Run the succession harness with `--army-api`. In game, check save/load in transit, recall during an existing duty, refusal after combat, and dispersal of either army during escort.

### Deliberation and Voting

The default **five-day** deliberation applies in the player's realm to fief grants, policies, expulsion/treason, and council appointments. Clan leaders explain their intentions through dialogue, with eligible persuasion/bribery. NPC-only proceedings use their immediate-resolution paths. Crown succession has a separate standing election/accession lifecycle.

Vote persuasion and bribery remain available while either participant is serving in an army, including royal-election and mandate-reform lobbying. Normal eligibility, negotiation deadlines, and pledge/payment checks still apply.

For native persuasion, use [DeliberationDialogueHelper.AddFinalReaction](Behaviors/DeliberationDialogueHelper.cs) on the last argument. Keep persuasion active through the speaker's reaction so Bannerlord can play the result animation and sound. Apply the outcome and end persuasion on the following verdict line. Withdrawals bypass the reaction. Run `--persuasion-feedback` to check the dialogue paths.

Successful persuasion and bribery in these four deliberations and the two Crown client ballots secure at least the minimum influence-funded vote for the promised choice. `VotePledgeService` lets that minimum cross the NPC's ordinary reserve; larger support tiers still obey the budget. New promises require enough actual influence for all outstanding promises, and barter confirmation rechecks eligibility and funding before payment. The reservation index is rebuilt from saved pledge records. Invalid ballot choices or subsequent loss of the required influence cause abstention with a notice at resolution. Native discounts and losing-vote exemptions remain intact. Crown elections and mandate-reform pledges retain their separate rules.

Fief candidates are weighted by claims, need, title rank, clan tier, relations, and support. A house can reasonably expect one holding per two adults able to serve (rounded up), up to its tier minus one, with at least one seat even for the smallest house. Family and supported retainers count, including those temporarily away on campaign or in captivity. A retainer without a lordship or indenture counts only if a suitable lordship is vacant.

Greed and dishonor each add one holding to a leader's personal ambition; generosity and honor each subtract one, down to a minimum of one. This shapes court alignment, discontent, feuds and claim fabrication. A lord's appetite for more land does not give the house greater priority in other lords' votes or royal rewards. Anti-monopoly pressure limits repeated grants to overlanded houses. Treason confiscation returns fiefs to ordinary distribution. The direct high-treason decree retains its separate dialogue path.

Use `civilwars.fief_vote_eval [settlement name or id]` to compare the household's staffing, practical need, personal target and nominations, including votes for itself.

Unassigned-fief ballots remain open when their proposer abstains, including abstention caused by the influence reserve. Genuine permission, realm, and sponsor failures still cancel them. `FiefAllocationRecovery.cs` retains the original deadline, capture context, exclusions, and nominations through ballot handoff and saving. An interrupted allocation resumes without another full deliberation or announcement. Recovery is bounded; an exhausted record allows native allocation instead of restarting Bellum's delay. Awards, new captures, and invalid ownership clear obsolete records. Removal diagnostics include the ballot deadline and the ruler's siege status. Vanilla's 48-hour participation deadline is separate from Bellum's deliberation: a player ruler still resolves an overdue ballot, while a vassal's participation can expire.

When changing votes, check both deliberation and the final decision. `DelayedVoteReliability.cs` validates pending records, duplicate decisions, retries, and orphaned unassigned fiefs.

## Rebellions and Claim Feuds

### Rebel Movements and Solidarity

Rebellious Intent combines grievances, mood, ruler controversy, demesne hoarding, culture, claims, rank, land need, relations, and personality. The default threshold for an ordinary conspiracy is **100**. Armed movements include **Independence**, **Abdication**, **Install Ruler**, and **Press a Claim Against the Crown**. The last contests a specific subordinate title, not the throne. A victorious claimant rejoins the realm with the disputed title and no rebel tribunal; a victorious Crown can try the rebels. Defying a Crown revocation can launch an existing rebellion's ultimatum or, absent one, an abdication rebellion; resisted treason expulsions also demand abdication rather than independence.

Political membership uses cause-specific legitimacy and relationship rules. An NPC already committed to an abdication plot ranks eligible existing leaders by their own relationship and ties to them. Liking the Crown more is not a reason to found a duplicate movement, but bitter rivalry with a faction leader still prevents joining. Wartime side selection retains its separate comparison with the Crown. Power is checked at escalation and when joining an active war. A succession crisis can accelerate an existing claimant movement.

Before an ultimatum, a player leading an ordinary movement can recruit a house in private. The ruler can instead negotiate a house's withdrawal, or dissolution with the faction leader. [FactionNegotiation.cs](Behaviors/FactionNegotiation.cs) validates both persuasion and barter. Native Charm persuasion uses four arguments and a base goal of two points (three for dissolution). Rebellious Intent relative to the configured threshold, the cause, personal ties, personality and projected strength shape the odds. A failed or abandoned appeal after the first argument bars another attempt for that house and cause for 30 days, not a bargain. Persuasion commits the house for 30 days; paid recruitment for 100 days and paid withdrawal for 60. These use the existing clan pacification timer, which pauses normal reconsideration. Test with `--faction-negotiation`.

Discontent is separate from clan intent. Each daily tick for a warming rebellion uses fresh projected power. At or above the leader's required ratio (80% by default, adjusted by Calculating/Valor with a 40% floor), gain is **2 x actual/required power ratio**, reduced by up to 25% by **Uncover Dissent**. At zero loyalist power the qualifying tick uses the base gain before modifiers. Below threshold, lose one point per day. Foreign wars do not freeze this meter. The player leader can issue an ultimatum at 80%; at 100%, they must issue it or abandon the plot. NPC leaders still attempt it automatically. Pending decisions, active or tracked wars, and protected transitions do not progress through the ordinary meter.

**Realm Pacification** applies both at campaign start and after civil wars (84 days by default). Zero disables both for new grants. An existing grant or settlement keeps its saved duration. Postwar blocking begins during settlement; the countdown starts after the war shell and protected succession/transfer work settle. Formation and escalation of new Crown rebellions are blocked. Once settled, dormant conspiracies disband and affected player leaders or members receive a personal notice with the remaining days. This also reconciles still-active postwar grace when an older save loads, without restarting its clock. Already-issued ultimatums, committed challenges and judgment resistance are preserved. Private feuds and ordinary court affiliation are unaffected. See [CivilWarGrace.cs](Behaviors/CivilWarGrace.cs).

With the War and Peace revamp enabled, **Leave Kingdom > Keep all holdings** starts an immediate, single-house independence war. The player must hold a town or castle. There is no founding fee, build-up of discontent or peaceful ultimatum. The house fights alone, without automatic calls, later defections or recruitment of other houses. Realm pacification, defection penalties, war score and civil-war settlements still apply. Form an independence faction to build a coalition and seek recognition without war.

Direct title-vassals, same-realm marriage allies, and close friends can receive calls to arms. Acceptance weighs duty, relations, personality, cause, ideology, and strength. Side-choice and messenger popups preserve player control. Mercenaries on the Crown's payroll are excluded from private-feud recruitment. Defection persuasion is blocked for active feud/civil-war participants where it would conflict with reintegration.

### Claim Feud Lifecycle

1. A claimant builds political pressure and gathers supporters.
2. The ruler can hear the dispute while it is still political.
3. Parties accept or defy judgment.
4. Defiance can create temporary kingdoms for a contained private war.
5. Victory, concession, white peace, enforcement, or invalidation ends the conflict and reintegrates the houses.

The player initiates their own feuds through the Factions tab; AI ambition checks do not act on the player's inherited claims. NPC claims against the player remain valid. A player claimant can petition at 80% intensity; at 100%, they must petition or set the feud aside, keeping their claim and starting the cooldown. The ruler can hear a petition during foreign war or fief distribution. If either side defies the judgment, private war waits until the realm is at peace abroad and its outstanding fief allocations finish. Queued deliberation, native preliminary and final ballots, and recoverable allocations between ballots all keep the houses in the parent realm. The status and hints explain the current blocker. Private wars settle their recorded title, not an arbitrary occupation. An accepted judgment and a completed private war apply the same **84-day** claim-feud cooldown; the cooldown and Royal Peace also gate relevant claimed revocations. A marriage truce separately blocks new private feuds between the allied houses.

The founding picker lists one row per eligible claim or contested legal title. Title-specific blocks such as a marriage truce or cooldown keep their rows and reasons. With no rows, a disabled **Start feud over a title** entry explains the requirements or the applicable realm-wide restriction. The feud panel explains intensity, the balance, and each side's own power and expected support. Forecasts are not promises; do not turn tooltip reads into recruitment or a state change.

A supporting player can **Leave** before or during war. Wartime withdrawal returns the house and its possessions to the parent realm and creates a ten-year **Oathbreaker** memory: -20 with the former side's leader and -10 with its other participants. Leaders use their dedicated settlement rules.

[FeudingVassals](Behaviors/FeudingVassals.cs) indexes active private wars by house and liege. It is rebuilt from feud records, not saved as clientage. When a ruler targets either house, the attacking council votes on war against the liege. Both houses remain at war with each other and defend against the invader. For foreign targeting, count the liege's strength plus half of each feuding side, with their estates included and only one front per enemy realm. Civil war rebels are not feuding vassals.

Only the principal foreign declaration triggers political consequences. Mirror hostile stances for combat and attribute foreign battles, raids, prisoners and occupations to the principal war. Internal encounters retain the feud ledger. Foreign peace removes the extra hostilities, not the feud. If the feud ends first, including by **Enforce Peace**, reintegrate the houses without evicting foreign occupiers. The foreign treaty settles those holdings. A disputed barony ceded abroad ends the private claim war without awarding it to either house.

### Settlement and Enforcement

Civil wars and feuds share scoring/readiness infrastructure with foreign wars but retain their own terminal handlers. White peace ends the dispute without judgment. Install Ruler, Abdication, and independence must reach the appropriate political resolution before generic cleanup.

Install Ruler, Abdication, and Independence shells can hold normal allocation votes for towns and castles seized from the Crown. A wartime award grants possession; the journal records any qualifying claim for legal ratification only on rebel victory. On loyalist victory or white peace, the former holder, opening holder, or eligible legal holder can recover the fief; otherwise the Crown holds it pending normal allocation. Unawarded holdings can go to distribution after victory, but an award that stands must not be voted on again. Private feuds and subordinate-title claims against the Crown retain their specific objectives. This exception does not open ordinary policies, court blocs, or council offices in the temporary realm. See [RebelFiefAllocation](Behaviors/RebelFiefAllocation.cs).

Accepted independence ultimatums and independence victories share rank-based departure planning: allies of equal or higher de facto title rank form separate realms; lesser houses follow their nearest participating root liege, or the original sponsor if none is found. Peaceful acceptance freezes the sponsor, eligible roster, title profiles and destinations before membership callbacks can replace the faction leader. Each new realm must have a resident ruler. Accepted ultimatums retain their normal notice, pacification and summary, without civil-war rewards, tribunals, war inheritance or destruction of the parent realm. Occupied kingdom IDs are never reused for a fresh peaceful departure.

Older saves receive a one-time, per-save independence-ruler migration after session initialization. Only a registered founding title whose legal and actual ownership agree on the original, living resident founder can authorize replacing a foreign ruler still belonging to the original parent realm. Generated IDs corroborate that identity but never establish ownership alone. Player rulers and ambiguous or conflicting records are skipped and logged. Pending successions, elections and realm transfers defer the captured realm queue across saves; completion is recorded only after that queue is exhausted, using the same save keys on both game branches. New games are exempt. Repair changes only the incorrect ruler reference and affected cached crown/display state, never title ownership, clan membership, fiefs, wars or historical rank partitions. Logs use `[BellumCivile independence ruler migration]` without requiring debug messages.

Royal **Enforce Peace** covers all active private feuds and private wars attached to the realm, not open rebellions or grand coalitions. Both player and NPC rulers announce the decree through Crown business with the configured political deliberation period (five days by default). Execution costs 100 influence for the first conflict, counting an armed conflict first, plus 50 per additional unarmed feud and 75 per additional private war. Peacetime triples that price. A change in wartime status or an increased price cancels an unpaid announcement. After the appointed date, the court checks hourly and waits up to 30 days without charging if no dispute can be settled.

Once any dispute can be settled, the Crown pays once for the eligible realm-wide decree. The saved decree records the participants and outstanding disputes. Each hourly pass skips unsafe wars without delaying other recalls. A dispute that has already ended or left the realm keeps its outcome. Recall stops when Royal Peace expires; an interrupted transfer is never automatically replayed. The Crown menu shows progress, and the log records changes in the reason for each delay.

Enforcement restores pre-feud holdings without extinguishing claims. Houses on the active private-war rosters lose 15 relations with the enforcing house during a foreign war (30 otherwise); recorded participants in an unarmed feud lose half, rounded away from zero (8 or 15). Uninvolved houses and mercenaries are exempt. A house is penalized once at its highest tier, using the rosters saved before settlement. This ten-year memory is separate from the white-peace memory between opposing houses. The enforcing house receives 84 days of Tyrant's Debt, halving positive daily influence gain. A separate saved, realm-level **Royal Peace** lasts 84 days: new private feuds, their reactivation or escalation, and coercive claimed-title revocations are forbidden for NPCs and players alike. The decree cannot be renewed while active and survives ruler changes and foreign peace. Disabled feud choices explain the remaining duration; claims, voluntary grants, inheritance and rebellions against the Crown are unaffected.

NPC rulers review wartime intervention at most once every 30 days, weighing all diverted military strength, foreign pressure and personality. In peacetime, intervention competes with ordinary Crown agendas and requires multiple disputes or a prolonged, costly private war. Old single-feud announcements are cancelled on upgrade rather than silently changing their scope or price; existing Tyrant's Debt does not retroactively impose Royal Peace.

Close war stances before deleting feud records or temporary kingdoms. A legitimate realm destroyed by a third party during civil war uses a separate successor-recovery path.

### King's Fury

[KingsFury.cs](Behaviors/KingsFury.cs) tracks loyalist noble houses during armed rebellions, independently of the War and Peace Revamp. A house shares one saved 15-day review across all concurrent rebellions against its sovereign. Joining mid-war starts a fresh clock. Peace with the last rebel realm discards unfinished reviews. Private feuds do not trigger reviews.

Only the best service in a period earns relations: **+3** for a stronghold capture or major victory (200+ enemies), **+2** for battle participation or siege service, **+1** for serving in an army campaigning against rebels. Service resets inactivity. A severity of 1.5 or more withholds the army-only reward. An active player Marshal civil assignment replaces this assessment; NPC Marshals remain subject to review.

[FuryService.cs](Behaviors/FuryService.cs) counts inactive days separately from the review clock. Foreign duty, active orders, no fit commander and seven days of recovery after a major defeat or failed siege assault pause inactivity. Happy, neutral (including unaffiliated) and unhappy houses receive one warning at **15/15/7** inactive days, face negligence at **30/30/15** days and persistent negligence at **60/45/30** days. The base penalties of **-2/-5** scale with Calculating, Mercy and concurrent rebellions. Active personal loyalty and apathy memories are capped separately at **+30/-50** per pair.

### Post-War Tribunals

Eligible victors receive a tribunal; player judgment is deferred until the correct ruler has authority. Abdication waits for succession. Successful independence does not grant jurisdiction over the former liege: departing houses instead receive a -25 **War of independence** house memory lasting 15 years at the default multiplier.

Outcomes include pardon (+25 for 10 years), confiscation (-15 for 20 years), eligible landless exile (-20 for 25 years), and execution. Confiscation targets the highest eligible subordinate title first, including a vassal kingdom under an empire. It takes the title without taking its subordinate fiefs; only when no eligible higher title exists does confiscation fall back to the most prosperous fief. Execution invokes death consequences and does not automatically confiscate land. NPCs consider execution first (10% base, Mercy-adjusted), then landed confiscation (20% base, Generosity-adjusted), otherwise pardon. Base chances are configurable.

The sentence and reward are separate. An NPC ruler may reward a verified winning house with the confiscated title **or** a lower, wholly Crown-held title in its de jure branch, never both. Compare territorial fit, claim strength and rank; retain the existing loyalist ordering for ties. A player ruler keeps custody for manual distribution. [CourtTribunalOffers](Behaviors/CourtTribunalOffers.cs) saves pending player offers separately from motions, including confiscated fiefs. Recheck the ruler, recipient, rights and eligibility before transfer. Refusal carries the same grievance as a court grant; acceptance has no court motion cost or approval bonus. A fief handoff must not create a dispossession claim for the Crown. Focused checks: `--claim-feud-cooldowns`.

Faction reactions are additional to personal memories. Affected-member reactions use +10 for pardon, -10 for confiscation/exile, and -30 for execution, summed and capped at +/-30 per faction per tribunal; Liberty retains its separate clemency reaction. Check tribunal and shock handlers together when altering penalties.

## Titles, Claims, and Service

### Legal Hierarchy and Possession

Tiers are **Barony, County, Duchy, Kingdom, Empire**. Baronies bind to towns and castles; upper titles organize legal territory and service. Records retain identity, legal/actual parents, legal/actual holders, root status, settlement binding, claims, and custom names.

Displays use **(de facto only)** for possession without legal ownership and **(de jure only)** for legal ownership without possession. Full ownership has no suffix. The highest de facto title supplies displayed rank. A legal Crown can remain as a vacant historical root after its campaign realm disappears.

### Claims and Fabrication

Claims arise from fabrication, marriage, inheritance, dynastic succession, dispossession, and other legal transfers. They retain a carrier: strong claims can pass to the next generation as weak claims; weak claims expire with their carrier. Duplicate clan/title claims are normalized rather than stacked.

Marriage birthrights come from blood ties to the spouse's birth house, not employment as a retainer. A retainer's inherited rights follow the carrier and appear on that hero's encyclopedia page. The employer cannot press, renounce or pass them on, even if it has its own claim to the same title. Use the active claim queries for house rights, not the raw records. Kinship is checked against the current household, so a carrier who marries into the ruling family or heads a new house can bring those rights to it. Current marriage birthrights and future inheritances are separate matchmaking considerations.

The unmodified fabrication baseline is **168 days** (24-500). Active plots keep their progress and completed checks; their rate updates on the next daily tick. Targets include lieges, neighbors, held territory, same-realm opportunities, and immediate child titles below a held title. A child captured into another realm can remain eligible.

| Target tier | Initial gold | Initial influence |
| --- | ---: | ---: |
| Barony | 50,000 | 50 |
| County | 75,000 | 75 |
| Duchy | 100,000 | 100 |
| Kingdom | 125,000 | 125 |
| Empire | 150,000 | 150 |

Checks occur at **33%, 66%, and completion**, using the same risk formula with current skills and council modifiers. Early failure presents a saved scribe inquiry: pay 25% of the original gold investment, repeat the affected stage without rerolling that failed checkpoint, or abandon. Final failure exposes the forgery; success grants a weak claim. NPCs choose using target value and reserves.

Abandoning after a setback prevents another attempt on that title for half the configured baseline (rounded up). Exposure prevents another attempt for the full baseline. Both deadlines are fixed when incurred. Technical invalidation retains refund rules. Tooltips distinguish stage risk from final success, not the chance of passing all checks without a setback.

**Renounce** removes a player's weak/strong claim to a title they do not control. It does not transfer land. Live claimant relation penalties disappear when their qualifying claim is gone.

### Usurpation, Revocation, and Transfers

Usurpation normally requires a claim, payment, and independent control of **more than half** of the active direct de jure child titles. The direct branches can be of different ranks. Authority flowing only through the disputed title does not count. Independently held qualifying lands or vassals can still support a usurpation, including against a foreign title. A vassal cannot directly usurp a title held by their own Crown; use **Press a Claim Against the Crown**. A zero-child title has no artificial denominator. A legal holder may recover actual possession without a redundant claim, subject to control and cost checks.

For a non-sovereign county, duchy, or subordinate kingdom with neither a legal nor an actual holder, **Usurp** needs the same majority but no claim. Without a claim, it grants de facto tenure without transferring fiefs or disturbing claims. A later claim can establish legal tenure at the same majority. The two steps split the regular usurpation cost. NPC political evaluations discover these vacancies from the legal ancestors of their own holdings and those of their de facto vassals.

Claimed revocation requires immediate de facto liege authority, a different same-realm holder, a claim to the target, 100 influence, and no conflicting feud commitment. Defiance can start a revocation war. Legal ownership of a higher title alone does not create political authority over a foreign ruler.

Transfer handlers capture existing rights before synchronization. **Temporary Crown custody pending distribution must not create free claims or legal ownership**, including confiscated land. Dispossession preserves appropriate claims; voluntary grants and barter use their relinquishment rules. Barter can convey the seller's legal rights, not a third party's.

Redistribution within the same realm preserves valid legal parentage and territorial origin, including land whose de jure realm differs from its current allegiance. A self-proposed relinquishment vote gives up the donor's claims to that fief only when it is awarded, without creating a new dispossession claim. Actual vassalage still follows political control and rank. Existing saved proposer/exclusion fields retain this distinction through pending and reopened votes; no new save fields are required.

### Formation, Reorganization, and Drift

Formation normally needs at least two contiguous same-tier children. Detaching children from an existing legal parent requires full legal and actual control. Changes are validated before rebinding; eligible empty non-sovereign parents are then cleaned up.

Overlapping active feuds block holder-driven reorganization/dissolution. Ordinary claims, fabrication, and drift are not blanket vetoes. Disregarded claimants receive a ten-year **Disregarded our ancestral claims** house memory: -15 for weak rights or -30 for strong rights, once per affected house using its strongest claim. Secret fabrication is not exposed by confirmation. Automatic orphan cleanup remains more conservative.

`Rename` requires legal and actual control. `Dissolve` applies to eligible non-sovereign upper titles and reparents surviving children. Sovereign reorganization must preserve a viable original Crown and cannot take independent vassal structures; it can create a coequal Crown for later partition.

Drift defaults to **25 campaign years**. Temporary civil-war/feud membership does not reset permanent-realm progress. Each title has its own clock; a newly eligible parent does not restart children. Surviving titles keep history through reorganization; a newly formed upper title does not inherit a dissolved title's elapsed time.

Drift requires a suitable, fully controlled higher legal receiver. A title cannot drift into itself or an equal/lower rank. This preserves separate coequal Crown trees in a union. Blocked reasons appear in hierarchy tooltips.

### Advanced Campaign Starts

**Default Start** and **Advanced Starting Options > Default scenario** both load the configured hierarchy, even when other starting options differ. Alternate political scenarios normally generate kingdom crowns and settlement baronies from the actual map. **United Empire** adapts the configured hierarchy in memory: the three Imperial kingdom-tier titles are omitted and their branches attach directly to the Calradian Empire; non-Imperial realms keep the configured tree. If the expected native united realm is missing or invalid, use the generated hierarchy instead. The selected policy persists; existing title trees are not reseeded on load. Native landed player starts reconcile their granted baronies and Crown after the native setup phases. See [FeudalTitleAdvancedStart.cs](Behaviors/FeudalTitleAdvancedStart.cs) and `--advanced-start-titles`.

### Service, Grants, and Naming

Immediate de facto links define liege/vassal service. Service Owed redirects subordinate income and affects summons costs/eligibility. `BellumFeudalClanFinanceModel` accounts for transfers without double-taxing village income. With restricted summons enabled, the ruler and Marshal can call the full host; other nobles use their hierarchy and permitted exceptions.

Player vassals can grant eligible baronies to companions through subinfeudation dialogue. The new house joins under the existing title structure, and eligible spouses, children and other close relatives can follow its founder rather than staying behind as the player's retainers. Possession-only grants preserve third-party rights; full legal grants carry the larger formation reward. Ruler companion grants use native dialogue with Bellum ownership handling. AI grants weigh land need and strategic/economic value.

**Living grants.** The hierarchy's Grant action and the rank choices in family dialogue share [FeudalGrantPlan](Behaviors/FeudalGrantPlan.cs) and the [grant window](UI/Grants/HouseGrantWindow.cs). Village lordships keep their own rules. A package includes only the donor's titles under the selected de jure root, not another vassal's holdings. A single promotion requires support below the new title; skipping ranks requires a landed package. A non-ruler must retain a superior title in the actual hierarchy, except when advancing a secondary heir to the donor's own rank. Ordinary single-title grants by a ruler to established vassals still use the royal grant service, including its independence and partial-tenure rules.

Family grants cost 50 influence, established vassals 100. Retainer foundations cost 500/600/750/1,000 influence and 20,000/30,000/50,000/100,000 denars from barony through kingdom. Only family foundations create dynastic branches. The primary heir, primary chain and reserved family holdings are protected in the family path. [HouseGrantDelivery](Behaviors/HouseGrantDelivery.cs) rechecks the preview before payment and saves unfinished work in `BC_PendingHouseGrant`. Do not rerun native house creation or influence payment on resume.

Styles support holder, female holder, consort, landless house-head, mercenary-leader, and optional wanderer honorifics. `spouseRank`/`femaleSpouseRank`, `landlessLeaderRank`/`femaleLandlessLeaderRank`, and `mercenaryLeaderRank`/`femaleMercenaryLeaderRank` fall back to existing forms when omitted. Hero, party, army, and encyclopedia descriptions share styling services.

Realm rank follows the highest de facto title. The **Realm Name Display** selector provides three presentation modes:

- **Native:** original game or conversion-mod names.
- **Realm Identity:** the current sovereign rank combined with the realm's configured or remembered identity.
- **Sovereign Title** (default): the current sovereign rank and territorial title name, including title presets and player title renames.

`DynamicKingdomTitleNameHelper` is the shared realm naming service. It supplies full names to kingdom names, encyclopedia titles, and Bannerlord's formal-name helper, and rank-free roots to `InformalName` for links and dialogue. Unknown identities and temporary rebellion/feud realms keep their native names. Realm renames affect Realm Identity; legal title renames affect Sovereign Title. Neither operation silently renames the other.

The service keeps localized `TextObject` roots and formats intact, caches full/short projections by title display revision, ruler, mode and language, and preserves native names during save collection and serialization. No new campaign save fields are required. The retired MCM boolean migrates to Realm Identity when off and Sovereign Title when on; an existing selector value takes precedence. An optional adapter updates Artem's Better UI Visuals map labels in both naming modes without rebuilding borders or changing its settings. Configuration precedence is documented below.

### Lordships and Indentured Retainers

**Companion Loyalty.** This Relationships setting requires Relationship Memory. When active, `CompanionLoyaltyBehavior` replaces the native grievance rolls, instant low-relation removal and firing dialogue. The score is the personal relation with the current captain, not a second loyalty meter. `RecordService` writes bounded personal memories without Charm rewards. Only the player's own party witnesses orders and shares morale every seven days. The player household alone is reviewed daily; friendship and rivalry checks are staggered by 14-30 days. The hourly listener settles due promises and delivers pending conversations or letters on a safe campaign map. Changing player character cancels unfinished personal negotiations.

With Traits of Calradia active, companions can also react to ordinary offensive victories over lords, building siege engines as the besieger and visiting towns of a different culture. These memories are worth +/-2 each, capped at 6 per source for 42 days. Per-witness cooldowns are 7, 14 and 21 days respectively; repeat visits to the same town do not qualify. Exceptional battles take precedence, and a siege aftermath can replace a queued comment about the works. Personality affects compatibility, friendship thresholds and mediation, not the minimum relation for leaving. Keep saved `CampIssue` values append-only.

At -25 or worse a retainer warns the captain. After warning, seven days at -40 or worse allow a weekly departure roll. Persuasion or payment buys 30 days. Breaking a last promise, ignoring a requested meeting for 14 days or enforcing a bond without repairing relations can lead to departure without another appeal. Only relinquished village grants return; never revoke a life settlement.

Quote the retainer's current hiring price once per conversation offer or letter, with a minimum of 500 denars before adding 1% per relation point below -40. Recheck funds and willingness before paying the quoted amount. Promise durations come from `Patience` and appear in choice hints; the retainer tooltip shows the deadline after the captain gives their word.

Recheck the departing couple and their minor children in the same service before moving anyone. Grown children stay, keep their own contracts and receive the parting memory and greeting. Loading clears the obsolete `FamilyBond` notice, not a personal bond or resignation. Promotion to a noble house uses separate family rules.

On departure Bellum places the household together in a safe town, without requiring an employment mod. Use `RemoveCompanionAction.ApplyAfterQuest`, not `ApplyByFire` (which resets gear). The saved `WanderingHousehold` record keeps adults and dependents separate. Only the leading adult enters vanilla town swaps or triggers removal of the whole household. A real death passes that role to the surviving adult. Orphans stay in town. Vanilla cleanup must wait at least 84 days and at least 30 days beyond the rehire deadline. Clan-born wanderers without their own tavern template also get a low-frequency cleanup roll after another 168 days. Existing households remain managed when loyalty is switched off.

Both adults can negotiate for the household. Recheck both native hiring fees, party space and companion slots at confirmation. The player waits 30 days after a peaceful departure or dismissal, or one campaign year after expulsion or a broken last promise. The other captain's hiring policy is separate. Keep adult release and recruitment coordinated with any external employment provider; the lookup API alone does not make an external hire atomic.

**Nobles and Wanderers in AI Parties** (optional). Bellum keeps the player's loyalty decisions and relationship changes. With Companion Loyalty off, Bellum does not initiate departures. The [v1 employment API](https://github.com/tadastalalas/NoblesAndWanderersInAIParties/blob/v1.5.8.1/Docs/Api.md) handles single hired wanderers without dependents. Bellum handles families on v1 and always handles departures involving a clan-born adult.

With API v2 and `RefusesToServe(Hero, Hero)` (the 1.5.8.2 contract), Bellum can request a single parent's release or send two hired spouses home with one request. The provider owns pending releases across saves. Only the named adult leaves in anger. Bellum checks both adults' waiting periods and willingness to serve the player before offering work and again before taking payment. The rehire delay begins on departure. A refusal without a pending release uses Bellum's normal departure instead.

Bellum reunites families on a completed release, either adult's `Left` notice, or recovery of a saved release. Only minor retainers in the former clan without a living parent still serving there can follow. A delayed arrival or unsafe move is retried during the daily household review, without scanning other clans. Before hiring, check `IsPendingHouseholdDeparture` for each adult, including a single parent. Bellum restores the children to the new clan once all adults have joined.

Wanderer Continuity prevents Bellum's household cleanup, including its monthly checks. If culture-based travel replaces vanilla town swaps, Bellum moves free families together between towns of their culture. Public settings queries take precedence over the 1.5.8.1 settings fallback. Bellum preserves households if the continuity setting is unavailable. Check **MCM > Compatibility** in a campaign for connection status.

While unemployed, minors are clanless dependents (`Special`), never tavern candidates. Only these tracked dependents bypass native coming-of-age relocation and party command. Native education and equipment still run before they become independent wanderers in town. Rehiring beforehand restores their clan-born status without consuming a slot. Children reaching adulthood in service are still retainers, not hired companions or members of the ruling family. The clan-destruction hook shelters dependents before the employer detaches adults; the daily review reunites them after delayed arrivals.

On disposable saves with cheats enabled, use `civilwars.test_companion list`, then `civilwars.test_companion raid|quarrel|warning|leave <ID>` (choose one action). These are real conversations and consequences. Test both a party member and a remote retainer; save and reload during a promise or a messenger's journey. Run the harness with `--companion-loyalty` and `--household-membership`.

**Companion Dialogue Frequency** (Relationships, 25-300%, default 100%) changes how often companions speak up. At 50% they wait twice as long; at 200% they wait half as long, rounding to the nearest day (half days round up, minimum one day). Changes apply without restarting to newly scheduled pauses, not dates already set. At 100%, the party waits three days after a complaint and five after praise. Individual speakers normally wait seven days. Ordinary comments expire after five days; warnings and resignations bypass these pauses. Opinions, morale checks, friendship and rivalry rolls, service requirements, promises and quest deadlines keep their own rules.

**Companion Conversations** requires Companion Loyalty. Optional exchanges use the same safe map delivery window but never occupy the grievance or last-promise slots. At the default frequency they are spaced at least seven days apart across the party. The same slider adjusts the default confidence checks, gaps between local tales (7-14 days) and request intervals below. Hunger, unpaid wages, low morale and pending disputes take precedence. Service time comes from the shared household service register even with strategic marriage disabled.

- After 30 days in service and +40 personal relations, a weekly confidence roll starts at 25% and reaches 55% at +100. Record the hero ID on answering, not the displayed name or template. Only the hero given the full native introduction uses the template's personal history; later recruits, conversions and unrecognized templates use personality-based alternatives. Responses are worth +5, 0 or -5.
- While travelling, query the settlement spatial index near the main party only. Match both the map ID and the original encyclopedia key (name key for castles). Skip custom world profiles. The 60 readings cover 58 places, with three alternatives at Pravend. Remember the place once per campaign, even after changing captain. Most stories are observations. Debatable ones allow a +2, 0 or -2 memory.
- Requests require 30 days and +20 relations. Review every 14-30 days with a 60-84 day cooldown per companion. Keep only one `CompanionRequestQuest` active. A polite refusal is free, scorn costs 2, fulfilment earns 5, and a missed 30-day deadline costs 5. Lost access, separation, a new captain and disabling the feature cancel without blame. Never penalize sparring without an available arena opportunity. Both duel outcomes count; an interrupted mission with no result does not.

Use `civilwars.test_companion confidence|tale|request <ID>` or substitute `spar`, `train`, `meal`, `history`, `tactics`, `relief`, `wager`, `home`, `faith`, `repair` or `bandits` for the action. Resume time outside a settlement. The tale command previews Pravend. Test both duel outcomes in a town arena, a meal in the tavern district, debates in direct conversation, and saving midway through an active request. Faith requires a reachable holy site recognized by the installed faith provider.

The player's Clan > Members roster and the clan encyclopedia use `HouseholdMembership` rather than native occupation to distinguish family and retainers. A hired companion's unrelated spouse and children appear with the retainers. `ClanMemberHouseholdPatch` moves the existing rows only; the separate companion count still reflects native recruitment slots.

New retainer marriages that bring a spouse into the player's service require one free native companion slot. `CompanionMarriageTransferPatch` registers that spouse through `CompanionOf`, not a second lord roster entry. An accepted wedding waits if the slot fills before the couple can marry. Marrying into the ruling family instead grants regular family membership without using a slot. Births, coming of age, existing households and NPC-to-NPC matches are not subject to this recruitment check.

A lordship is a **personal, nonhereditary village grant**, not a native settlement transfer or a barony. The holder receives the village income otherwise payable to the parent holding, including its existing de-facto-only reduction; there is no separate lordship service levy. An ordinary grant ends on the holder's death, loss of the parent barony, or loss of the qualifying clan/realm relationship. An oath of vassalage can award one spare village from the ruler's lower-income candidates, without reserving a grant or making the player a retainer. That grant can survive a change of monarch if its granting house still controls the barony and shares the player's realm. Eligible landless vassals admitted through asylum can also receive a personal grant.

The Hierarchy uses [HouseGrantWindow](UI/Grants/HouseGrantWindow.cs) for village and hereditary grants. A village bypasses the landed-title plan: it costs no gold or influence, never creates a branch or deducts from inheritance, and gives +10 personal relation. The grantor can revoke an ordinary grant for -15; both memories last five years before scaling. Household grants pay the holder, while grants to landed or landless vassal heads credit their house. A ruler may choose a vassal of the realm; other lords need authority over the recipient in the de facto hierarchy.

**Marriage settlements** pay the named spouse personally. `PersonalLordshipRecord.IsMarriageSettlement` prevents revocation and keeps the rent through widowhood, remarriage and domestic transfers of the parent barony. A permanent split of allegiance or the holder's death ends it. Check allegiance after group transfers, resolving private-feud realms to their parent. A pledged village blocks voluntary grants of its barony; an existing lifetime rent follows domestic grants and bars foreign grants and trades.

Under the household appointment rules, family members can use the normal appointment paths; unrelated retainers need a lordship or an active indenture to govern or command. Player indentures cost **5,000 / 8,000 / 13,000 denars** for one, two or three campaign years, paid directly to the retainer. NPC commanders prefer family, then landed retainers, then existing indentures; a funded new indenture is a last resort before losing the slot. Qualified retainers' parties keep their native surplus remittance instead of sending it to the clan. Lost qualifications clear governorships and attempt a valid party-leader replacement before orderly disbandment. Load migration handles existing appointments; affected player retainers have a five-day window to qualify.

The hierarchy exposes village grants under the selected barony. The nominal village banner, greeting and income display follow eligible grants without replacing native ownership. Presets can localize the title and an associated landed retainer honorific (Anglicized Sir/Dame); active indentures use the captain style instead. Generic rank and category labels say **Lordship**, not the cultural title. See `--lordships`, `--lordship-appointments`, `--lordship-api`, and `--retainer-indentures`.

## Succession, Marriage, and Households

### Dynamic Renown

`DynamicRenownBehavior` uses the active clan tier model. Keep positive awards on `Clan.AddRenown` so normal promotions fire. Vanilla ignores negative awards. Use `Lose` for scaled setbacks or `Debit` for exact payments (prestige treaties and the test command). Neither takes more than the clan has. There is no passive decay.

Under **Renown and Clan Progression**, Dynamic Renown and NPC participation default to on. Gain and loss multipliers are independent (0-300%, default 100%). Disabling NPC participation leaves other houses on their usual earnings, cancels their warnings and skips optional Bellum rewards and losses for them. Apply the switch per recipient: an exempt spouse's house still matters when evaluating a marriage. Treaty transfers remain exact for both sides.

[RenownGainPatches](Patches/RenownGainPatches.cs) scales earned awards once, whether paid directly through `Clan.AddRenown` or through `GainRenownAction`. Do not pre-scale amounts at their source. Character setup, founding grants, console awards and prestige transfers are excluded. Direct renown assignments for inheritance and initialization are not awards. Battle and tournament previews must not change the amount stored for payment.

[BellumClanTierModel](BellumClanTierModel.cs) wraps the previous model. Custom requirements are off by default and independent of Dynamic Renown. They apply to all clans for both promotion and maintenance. The six minima (default 50/150/350/900/2,350/6,150) must increase strictly within 1-50,000. Invalid tables and nonstandard tier ranges fall back to the previous model. Starting renown preserves relative progress in the assigned tier; starting influence and tier perks remain with the preceding model.

The grace period defaults to 14 days (0-84). Zero means immediate reassessment. Without custom tiers only a new loss crossing the minimum starts a warning, protecting old mismatched saves. With custom tiers, a higher requirement takes effect on the next actual loss, not when the settings are saved; a lower promotion threshold takes effect on the next positive award. Further losses do not extend a warning. Recovery to the minimum cancels it, as does switching the feature off. The hourly check visits only pending houses, not every clan. At expiry the model recalculates the tier, with a floor of one for nobles. The clan screen shows the minimum and, during a warning, a red tier label, shortfall and deadline.

Demotion does not dismiss companions or remove workshops or parties. Normal limits still govern new hires, purchases, party creation and troop capacity. The saved companion exception prevents the vanilla daily excess-roster dismissal until the household fits again.

Player notifications mirror the native paths. Tier loss uses the same quick-information banner as promotion plus red chat. `RenownScoreboardPatch` waits for Sandbox UI and appends a loss to the native campaign results list on defeat. The screen only previews the scaled, affordable amount. Battle finalization or the actual transfer of a captured stronghold still owns the charge. A matching preview suppresses only the duplicate notice. Other player losses, including off-screen defeats, use a quick notice with the cause, amount and remaining renown. Keep the console debit silent apart from its own result and tier warnings.

- Field defeats cost the leading house 1-10 renown, or 5-25 for a major engagement (300 combined troops). Failed assaults cost 5-15. Fighting against worse odds reduces the loss. Other participating houses lose half, once per house. Losing a castle or town by siege costs 10 or 20 instead of an assault penalty.
- Dynastic weddings compare clan tier and peerage, giving the smaller difference half weight. The lower house gains 5/10/20/30 and the higher loses 2/5/10/15. Betrothals and household-only matches do not count.
- Death of the legal head costs 10% of total renown before loss scaling, with no fixed cap. This can trigger the usual tier warning. Deliberately dissolving a county/duchy/kingdom/empire costs 10/25/50/100. Automatic title cleanup is exempt.
- Winning the throne or independence earns 50. Defeating a rebellion earns 25 and costs the rebel leader 25. Settled private war victories transfer standing (+10/-10). Disgrace at 100 controversy costs 10. The Marshal's main campaign earns 15 or costs 10 on failure (5 for reduced penalties).

#### Quest renown

[RenownEvents](Behaviors/RenownEvents.cs) handles the player's personal contracts on `OnQuestCompletedEvent`. The table covers direct quest awards in Bannerlord 1.5.8 at 100% gain and loss. Vanilla still pays successes. Costs use the ordinary personal reward, not extra renown from perks, alternative solutions delegated to companions, or the most lucrative branch. A partial success is still a success.

| Quest | Native success | Failure or timeout |
| --- | ---: | ---: |
| Family Feud, Needs Grain Seeds, Lady's Knight Out, The Art of the Trade, Inn and Out | +1 | -1 |
| Needs Garrison Troops, Lord Needs Horses/Camels, Needs Help With Brigands, Bandit Base Near a village, The Spy Among Us, Rival Gang Moving In | +1 | -1 |
| Army of Poachers | 0 or +1 for an agreement | -1 |
| Extortion by Deserters | 0, +1 or +2 depending on payment | -1 |
| Lesser Noble Revolt, Prodigal Son | +1 or +3 for a combat victory | -1 |
| Army Needs Supply, Betting Fraud, Gang Leader Needs Weapons, Wants Daughter Found | +2 | -2 |
| Train Troops | +1 partial or +2 full | -2 |
| Caravan Ambush, Scout Enemy Garrisons | +3 | -3 |
| Lord/Lady Needs a Tutor, Raid an Enemy Territory | +5 | -5 |
| The Conquest of a settlement | +5 on the lesser success only | -5 |
| Wants a Rival Captured | +6 captured or +10 killed by the player | -6 |

- Betraying a contract costs 150% of the base loss: Rival Gang Moving In (1.5), Betting Fraud (3) or Wants a Rival Captured (9). Use `FailWithBetrayal` except for the Betting Fraud counteroffer, which reports `Fail` with journal ID `nb0wqaGA`.
- Ignore cancellations, including forced diplomatic endings. Vanilla reports a hideout cleared by others (`4Bub0GY6`) and a pupil inheriting clan leadership (`JiD05yDw`) as failures; check the last journal ID, not the translated text. Process only the first completion per instance because Lesser Noble Revolt can send both failure and timeout.
- Exclude automatically assigned Story Mode objectives: Establish Your Clan (+25) and Destroy Raiders (+5). Also exclude War Sails story steps, which have no deadline and use cancellation for resets or retries: Break Free of Captivity (+5), Speak to the Sailors (+10), Escort the Vlandian Merchants (+5), Capture the Merchant Crusas (+10), Defeat the Sea Hounds (+5 or +10), Hunt Down the Emira (+10), and Free the Sea Hounds' Captives (+30, with a separate +50 on one branch).
- The `--renown` harness compares the contract list to direct calls to `Clan.AddRenown` and `GainRenownAction.Apply` in CampaignSystem and SandBox quest classes. When updating game versions, recheck variable awards, final journal IDs and any new calls in StoryMode or NavalDLC separately. Do not treat Oratory's general issue bonus as a contract reward.

Run the succession harness with `--renown`. In a disposable campaign, enable cheats and use `civilwars.remove_renown 50` or `civilwars.remove_renown 50 dey Meroc`. Cross the tier minimum, check the clan tooltip and reload during the warning. Try both recovering before expiry and letting it lapse.

### Laws and Crown Accession

Realm laws have one saved selection per group: **Gender**, **Succession**, and **Elective Term Duration**.

| Group | Choices |
| --- | --- |
| Gender | Male Preference, Female Preference, Equal, Male Only, Female Only |
| Hereditary Crown succession | Primogeniture, Ultimogeniture, Seniority, Kinship |
| Elective Crown succession | Elective Seniority, Military Acclamation, Tanistry, Shura Council |
| Elective term | 1, 5, or 10 years; lifetime |

A ruler's direct decree costs 1,000 influence and gives each non-mercenary vassal house a ten-year -10 relation memory. For **Gender** or **Succession** only, Tradition members receive -25 **instead**, and the faction takes a -20 mood shock. Its recent dislike lasts 20 days, not ten years. A direct term decree uses only the ordinary cost; voted mandate reform follows its own rules.

Hereditary accession follows the lawful personal line using saved transition records. A temporary transfer problem does not replace a valid heir. Heirless cases retain an emergency election. The Crown, clan and landed estate share succession rankings but have different candidate pools. A relative in another house may inherit a Crown or a domestic estate without leading the deceased's clan.

Primogeniture and Ultimogeniture follow the eldest or youngest branch. Seniority ranks blood relatives by preferred gender, then age, with unrelated household members only a fallback for clan leadership. Kinship ranks blood relatives within four generations on each side by blood proximity (40), Leadership (25), Charm (20), Steward (10) and Tactics (5). Skills reach their full weight at 300.

Kinship and the four elective laws grant five merit points for the preferred gender. Male Only and Female Only always exclude ineligible heirs. In elective realms, household and estate succession use the law's personal merit scores without the Crown ballot or political support. Tanistry still requires blood ties within the house even though unrelated clan heads can stand for the Crown.

**Living household succession.** From age 40, use **Relinquish Leadership** to the right of the clan name on any Clan tab. The action binds to `ClanManagementVM`, not the selected member. Confirm on the campaign map. A non-reigning, non-regent head may step aside for an adult blood relative of the same house and dynasty. With player succession law enforced, the first heir must qualify; a minor is not skipped. A former head cannot be selected for another living handover. This restriction does not rewrite the normal death line.

If such an heir inherits a hereditary Crown on another ruler's death, the current player can step aside without the age requirement. The choice precedes cadet planning. Acceptance keeps the house together; ordinary foreign accession moves that house and its holdings. An eligible heir temporarily unable to take command is rechecked hourly for up to three days from the original offer, including across reloads. Declining, ineligibility or timeout allows normal accession to proceed. Elections, depositions, abdications and existing settlement plans never reopen this choice.

`Behaviors/PlayerHouseholdSuccession.cs` revalidates on the map. `Behaviors/LivingHouseholdHandover.cs` changes control without a death or partition. The outgoing character stays active with personal equipment; the treasury passes once to the new leader. An heir riding with the player takes command of that party outside armies, battles and sieges. In non-Ironman Sandbox an heir commanding a separate clan party can instead take over in the field. Each commander keeps their own company, prisoners, ships and supplies. Never use the shared-party action for two commands. Native player-change listeners still cancel ordinary quests. Only the two Sandbox inheritance callbacks are suppressed for the exact pair. Regression suites: `--living-handover`, `--clan-switch` and `--crown-player-departure`.

**Dynastic continuation after death.** In non-Ironman Sandbox, **Succession > Continue Through Cadet Branches** (default on) controls new offers, not saved commitments. When the original house has a successor or regent, let normal heir selection settle it first. `Behaviors/DynasticContinuation.cs` then offers a choice of perspective, not another inheritance. The local successor remains head of the original house. Changing branches transfers no land, businesses, money, inventory, ships or troops.

Wait for that death's active partition, cross-clan estate or cadet founding before freezing the first list, even if the dynasty previously had no branches. Save this wait separately from waiting for a chosen house. A regency does not suspend ordinary partition. Do not rebuild an existing offer when another house is founded or its leader changes.

Succession challenges delay a change of perspective during a concession, Crown handover, rebellion preparations or postwar restitution. The rebel kingdom itself blocks transfer during fighting. If its claimant lawfully inherits the disputed Crown on death, `Behaviors/CivilWarDemandContinuation.cs` settles that coalition as a satisfied demand before accession. Use ordinary white-peace restitution and reunification, not a realm union, conquest rewards or a tribunal. A pending war outcome retains ownership of settlement.

**No local successor or regent.** `Behaviors/DynasticLastHouse.cs` supplies eligible commanders only while Sandbox is opening an otherwise empty death picker. With no eligible branch, leave game over alone. If any eligible branch is ready, offer only ready branches. Switch control before processing the original marked death once as an NPC. The usual estate, Crown and clan extinction rules still apply. Never pass a foreign head to native same-house heir settlement.

Only when the local line has ended and **every** surviving branch is blocked does the player choose **Wait for this branch** and travel with a temporary landless retinue. A contract or a gap between leaders can justify waiting for living kin, never taking control without a lawful head. Persist the deceased, caretaker and chosen branch. Recheck hourly without a deadline and ask again before transferring control.

`Patches/DynastyCaretakerPatch.cs` restricts the temporary retinue, not ordinary regencies. The caretaker cannot swear service, take a mercenary contract, receive a fief or found a realm. A caretaker's death reopens succession for the original dynasty, not the retinue. Prefer a ready branch, appoint another caretaker only if still necessary, and allow game over if the line is extinct. Release companions before retiring the caretaker after transfer. Verify changes of head, reloads and a second death during the wait on disposable saves.

`BC_CadetDynasties` records roots at founding, including branches of branches. Both the other house and its legal head's birth clan must belong to the recorded dynasty, and the head must be a blood relative of the deceased. Under a regency the child is the legal head. Names, claims, marriage and unrecorded historical links do not suffice. With player succession law enforced, only a branch head who comes first ahead of the local successor is offered. Previous endowments affect estate shares, not this ranking. With free selection, the player can choose among eligible heads. Neither case bypasses the family or regency checks.

Use `civilwars.dynastic_succession` before death to forecast the choice or inspect a pending offer. After normal succession, return to the open map. The list includes eligible but temporarily unavailable houses even when another is ready. **Wait for word** saves the selected house, not permission to switch. Bellum rechecks that house hourly without a deadline and requests fresh confirmation when safe. Use **Review Succession** beside the clan name to reconsider on the map. Declining or closing keeps the local heir. A replacement cannot inherit an offer; other originally eligible branches may still be chosen.

The handover uses `Campaign.OnPlayerCharacterChanged` and, for a captive, `PlayerCaptivity.OnPlayerCharacterChanged`. Do not call the full vanilla death transfer: the outgoing house keeps its party, ships and inventory. An incoming army commander retains command; a subordinate leaves through the native army setter. Wounds remain. A resident leaves at the settlement gate, a governor gives up office, and a partyless hero uses native party creation. Prisoners retain their captor and have an inactive main party until release. Battles, sieges, sea travel, scripted movement and unsettled inheritances can delay handover. No one is released or healed to permit a switch.

**Cross-clan test override.** Use a separate non-Ironman Sandbox save with cheats enabled. Return to the open map and finish Marshal and council quests first. This is a real change of player, not an undoable preview once confirmed. Ordinary quests end. The command uses the same `Behaviors/PlayerClanTransfer.cs` handover as dynastic continuation but can test unrelated houses without creating dynasty ties. It reports a blocker instead of scheduling a wait and cannot bypass a regency or pending succession choice.

1. Use `civilwars.test_clan_switch` for examples and `civilwars.test_clan_switch <clan ID or name>` to inspect both households. Note the original clan ID.
2. Run the exact `civilwars.test_clan_switch confirm <clan ID> <leader ID>` shown. The switch keeps each leader, treasury, party, inventory and holdings with its existing clan. It uses the native campaign player binding without the ordinary ship transfer and reassignment of the old party. The previous party resumes AI control.
3. Check `civilwars.clan_switch_status <original clan ID>` immediately, then save under a new name, reload and check again. Verify camera, movement, clan and kingdom menus, banner, diplomacy and the previous leader's AI after an hourly tick. A mismatch or listener failure calls for reloading the pre-test save, not switching back as a rollback. Both snapshots are logged. Harness: `--clan-switch`.
4. Test an army commander, an attached party, a governor, a defeated lord and prisoners in a dungeon and a moving party. Check army membership and command, the governor's departure location, the captive menu, saving in captivity and recovery of the main party on release. The harness substitutes the native campaign binding and captivity UI; verify those in game.

For a landed or noble starting house, including a vassal, check that `player_faction` reports `minor=False` under AI control and its leader keeps the correct title. The switch suspends Sandbox's player-only minor flag for that house and remembers to restore it on return. It does not promote an unaffiliated, landless non-noble house or change mercenary contracts.

An heir and their recorded incoming household are unavailable for new marriages while Crown settlement is pending. Ordinary future Crown heirs remain eligible. Hourly recovery can refresh an unexecuted household plan if the heir has already changed clan, retaining the original heir, Crown, cause, and laws. Once a cadet, payment, property transfer, or foreign-clan move has been committed, its saved receipts are preserved rather than rebuilding the package. `Behaviors/CrownHouseholdRecovery.cs` owns this guard and recovery path.

Forced same-house abdications do not freeze an endowment until its founding heir can leave and the predecessor leads the source household. In particular, an acting caretaker is not extracted from a minor's house. Older unstarted plans missing their founder can rebuild their household and endowment after that handover, retaining the original heir, cause and cadet identity. Committed deliveries and incoming-house preparations are not rebuilt. Focused native-DLL checks: `--campaign-run-recovery`.

Elective realms maintain standing nominations and support during the ruler's life. Law merit contributes 60% and political preference 40%. Military strength plus influence determines standing voting power, not an expenditure. Weighted nominations produce up to three finalists; finalist-house self-support applies after nomination, subject to promises and player choices. Death, abdication, and term expiry freeze the final ballot. Acceptance and challenges are separate from candidate selection.

Term reform affects the sitting mandate. Fixed-to-fixed keeps its start date; lifetime-to-fixed starts at adoption; fixed-to-lifetime removes expiry. An already elapsed mandate schedules an election after notice/deliberation rather than immediately replacing the ruler. Loading an old save alone does not retrospectively change its mandate.

House inheritance uses the current realm's laws, cultural defaults for independent clans, and generic Male Preference Primogeniture as the final fallback. Clan leadership and landed inheritance are separate: the clan encyclopedia identifies the clan successor and previews estate beneficiaries. Noble pages show expected inheritances, or outstanding assets from recorded pending allocations, including for nobles who do not lead a house. These previews reflect current circumstances rather than guaranteeing a future award. The player can disable legal-heir enforcement for playable succession without changing the world's legal rules.

Hereditary heir loyalty applies a one-year succession shock only after a completed same-house succession on the sovereign's death: 25 points for an adult successor, 50 for a minor. Replacing the ruling house, abdication, an elective result, or changing regents does not apply the shock. It is separate from the current ruler's controversy and ordinary affinity.

**News from the Realms** is an optional report, not a succession trigger. [SuccessionNews](Behaviors/SuccessionNews.cs) captures the death scene before the party is removed, but sends nothing until legal accession and loyalty reactions have settled. Direct surrenders and verified claimant victories bypass the ordinary accession journal. Merge a settled victory's court reaction into the participant's conflict result; an unresolved election can produce later news. Never announce a caretaker, regent change, renewed mandate or temporary kingdom as a new reign. Only the native blood-feud event tied to that execution supports a formal feud report.

The independent MCM scope defaults to the player's realm and land or maritime neighbors. Unaffiliated players use proximity to the realm's strongholds. [SuccessionReception](SuccessionReception.cs) samples up to twelve prominent NPC vassal houses against the configured revolt threshold and up to five adult heirs. Fresh faction mood alone is not a reliable signal. [SuccessionNewsWriter](SuccessionNewsWriter.cs) renders the report once, without changing campaign state or consuming random rolls. Pending dispatches use royal messenger travel time, survive saves, and are superseded by a later accession in that realm. Test with `--succession-news`.

New ordinary landed inheritances stay within the deceased's permanent realm. Eligible blood relatives may belong to another domestic house; foreign houses and separate client kingdoms are excluded. Temporary civil-war and feud allegiance is resolved to the parent realm. Gender and succession laws still order eligible relatives, including minors. When no eligible domestic blood heir remains, the recorded ordinary estate reverts to the realm's Crown; taking leadership of the surviving house does not itself confer blood inheritance rights. Sovereign Crown succession and personal unions retain their separate cross-border rules, with explicit Crown-package boundaries rather than an exemption for every Kingdom-ranked title or every estate owned by royalty.

`EstateInheritancePolicy` builds the on-demand allocation used for new external-house/reversion snapshots and encyclopedia previews. Existing in-house partition keeps its established executor and Crown-first package allocation. `CrossClanEstateRecord.PolicyVersion` is zero for older saved awards, which retain their recorded recipients, including pending foreign awards. Version-one ordinary shares recheck domestic eligibility before delivery; unstarted invalid awards follow an eligible recorded successor or revert to the Crown. Partial deliveries retain their receipts, can finish with an eligible successor in the same receiving house, and defer conflicting house changes. Completed unions provide a verified successor realm for outstanding domestic delivery. Possession delivery preserves legal parentage and origin; a separate inheritance step transfers legal ownership and refreshes drift. These transfers do not immediately integrate land into another de jure realm.

[InheritanceAdvances](Behaviors/InheritanceAdvances.cs) reads settled living endowments, succession disputes and `BC_FamilyGrants`, not current ownership. A secondary heir already provided for at or above the next package's rank skips that package, leaving it for the next sibling. A higher package acquired later can still be due. This never removes a candidate from the succession order or offsets a separate political Crown. Cash advances reduce only the corresponding heir's gold payment. The hero encyclopedia distinguishes delivered titles from expectations. Test with `--inheritance-regression`, `--crown-player-departure` and `Tests/HierarchyActionMenu.Tests.ps1`.

Mixed estates can coordinate ordinary awards to other domestic houses with the separation of an additional Crown. `PendingPartitionSuccessionRecord.MixedEstate` links the existing Crown batch to the original death-estate allocation; the death-estate scheduler owns retries and completion. When the retained Crown's heir is already the ruling house's lawful head, political accession completes first without marking the estate delivered. The batch then prepares the separating Crown, delivers ordinary shares, reconciles their actual hierarchy, and settles gold, claims and announcements once. An heir receiving both a Crown and an ordinary share receives both in the newly founded house, without duplicating their treasury share. Legal parentage and origin remain unchanged for ordinary titles.

This route requires a settled hereditary ruling house, an eligible adult founder from that house for each separating Crown, and compatible territorial and diplomatic conditions. Other existing recipient houses must remain with the retained realm. Captivity, active military duties, minority, regency or conflicting ownership can postpone delivery; incomplete native callbacks retain their receipts rather than being replayed. Before native delivery starts, an invalid ordinary beneficiary can follow the recorded domestic successor rules without reallocating the assets. Earlier partially delivered estates retain their original executor. Ordinary external-house estates, foreign sovereign integration and entirely in-house Crown partitions keep their established paths.

### Regency and Adulthood

An underage lawful heir becomes a ward. An eligible adult relative acts as engine-facing clan leader; a generated cultural noble covers houses without a suitable adult. The ward takes leadership at adulthood. Regents receive appropriate styling and remain ordinary members after handover.

Player regency normally gives control of the regent until a deferred, safe handover to the ward. Accession and partition remain regency-aware, so the acting adult does not become the hereditary beneficiary.

For a newly appointed player regent, dynastic continuation compares the **child**, not the caretaker, against the other branches' legal heads. Under primogeniture a child normally takes precedence over an uncle. With enforcement off, free selection normally uses the native list, but a minor first heir and an eligible recorded branch in a house that can sustain an NPC regency trigger the regent picker first. This requires **Allow New Regencies**. Choose an eligible relative or retainer, or accept a generated caretaker if needed. Only after the appointment and estate settlement can the player remain as regent or follow a branch.

Leaving preserves the original appointment. The ward's adulthood then transfers NPC leadership only; the player stays in the other house. Entering a branch under regency puts the player in control of its existing regent, even an unrelated or generated caretaker, until the normal player handover to that branch's child. The same arrival and waiting rules apply to the caretaker. Bellum does not appoint a new caretaker to make the switch possible.

Both houses may have regencies. The saved offer binds each ward and caretaker; a replacement or a ward coming of age invalidates that choice. Replacing a deceased regent does not open another branch choice. Verify both birthdays, including a save/reload before adulthood, with `civilwars.dynastic_succession` and the `--clan-switch` harness.

Regency handovers wait for vanilla's complete adulthood event before activating the ward, preserving adult skills and cultural battle/civilian equipment. Daily, load-time and death-time catch-up consumes only an outstanding native birthday; saved completion/failure receipts prevent repeating partial development. Hostage custody remains intact. On session launch, an equipment-only recovery handles adult NPC nobles still wearing an exact cultural childhood battle outfit without weapons or a mount; it does not reroll skills or change ordinary player-clan inventory. Unrelated civilian outfits and adult loadouts are preserved. Native-DLL regression checks: `--regency-adulthood`; source contracts: `Tests/RegencyAdulthood.Tests.ps1`.

Custom adulthood defaults to **16**, configurable from 16 to 21. Education milestones default to **2, 5, 8, 10, 13, 15** and normalize into strictly increasing ages below adulthood. Completed stages are preserved. Disabling the option restores native ages; changes require restart. Marriage minimum ages are clamped to adulthood.

**Allow New Regencies** defaults on. Turning it off leaves existing appointments in place but prevents new or replacement regents. A house without an eligible adult may follow native extinction; Crown settlement instead looks for a lawful eligible successor or emergency election. Keep pending estates and crown cases moving when changing this option. Starting hero biographies also follow the configured adulthood age for heroes newly eligible under that setting, without replacing supplied biographies. This avoids leaving blank entries for newly eligible heroes in integrations such as Start As Anyone.

Strict gender-only laws exclude the opposite gender from title succession. If the lawful line is extinct, an engine-valid leader can preserve the house while title escheat follows its own rules. A living underage heir is not extinction.

### Strategic Marriage

With **Enable Strategic Marriage Logic** on, [personal courtship](Behaviors/PersonalCourtship.cs) keeps Bannerlord's two persuasion rounds. [PersonalCourtshipPatches](Patches/PersonalCourtshipPatches.cs) redirects the final talks to Bellum's household terms. Only a direct adult proposal for the player and the courted noble receives the current stage's bonus (+5 or +15 total, regardless of the acceptance threshold). A refusal costs 5 points, or 10 for a critical failure, for one campaign season. The modifier changes the score before the refusal floor and price calculation, never the threshold itself. When testing, distinguish walking away from exhausting the arguments. Turning the setting off restores native final terms.

Both houses use the same rank preference for dynastic marriages and betrothals. Only the higher house subtracts 18 for the first tier and 12 for each additional tier, softened by its need for heirs. Retainer agreements instead value the couple's own relations, the safety of the receiving home and staff availability. They convey no alliance or employer prestige.

Independent players can receive ordinary offers. NPC mercenary companies remain outside matchmaking. For unsworn houses, use the ordinary domestic baseline and the clans' own military strength, not foreign distance, borrowed alliances or royal pacification. Apply only the best standing deduction: unknown 35, experienced between contracts (50 days total) 25, hired elsewhere 20, renowned (50 days apiece in three realms) 15, landed independent, serving locally or previously established here 10, established and currently serving here 5. Establishment takes 100 days across contracts for one realm. Service belongs to the company; an active contract contributes elapsed days without daily updates. Older saves recover current service, not past contracts. The existing long-service relationship memory still concerns a single contract.

[Courtship availability](Behaviors/CourtshipAvailability.cs) separates visibility from permission on the original approach and both persuasion lines. A temporary obstacle disables the current step without changing romantic state. Native discussions resume more than one day after the last argument; a rejected suit can be renewed one campaign season after the last unsuccessful argument. Keep the native blocked response suppressed while Bellum handles these hints: evaluating that response can itself record a refusal. Test with `--marriage-retainers`.

[Household proposals](Behaviors/HouseholdCourtship.cs) are personal, not inter-clan agreements. Adult service is tracked by events and saved for the current house. Existing adults without dates start at 50 days; leaving and rejoining resets service. The dialogue requires 10 personal relation. Before day 50 the answer is a deferral. After that a successful persuasion must also reach 60 points: relation (up to 50), service (10 at 50 days to 30 at 150), and 20 for persuasion or 30 for exceptional success. A refusal delays another suit for 21 days; a critical failure also costs 5 relation. [CompanionStories](Behaviors/CompanionStories.cs) matches original wanderer templates, never translated names. [HouseholdWedding](HouseholdWedding.cs) scopes the standing exception to one pair, uses the native wedding notification and promotes a hired spouse without dismissal. The dynamic renown loss by clan tier is 0/2/5/10/15/20/25 before scaling. No dowry, alliance or village grant is involved.

NPC clans get separate dynastic and household opportunities per review cycle (84 days by default), not guaranteed weddings. Each house has a stable offset, with the second opportunity staggered by half a cycle. Saved keys containing `Year` now store the common cycle index. An old save finishes its active calendar-year cycle; later changes take effect at the next cycle boundary. Reusing this index for queued searches, prospects and court-sponsored matches prevents duplicate rolls. Dynastic health values bloodline continuity; household manpower values retainers who can staff the clan. Ordinary automated matches pair different houses at the same standing: Family-to-Family or Retainer-to-Retainer. Both NPC houses must clear the configurable acceptance threshold (default **95**), evaluating continuity, fertility, status, diplomacy and claims for the actual destination. Routine matchmaking tries patrilineal placement first. It only considers a matrilineal alternative for a female head or protected lawful heir, or where a bride is needed to continue an endangered line with no other realistic successor prospect. Neither side sends away a protected head, heir or last continuation candidate. A saved 30-day prospect retries its recorded pair and destination; it does not rerun the full search.

Incoming routine offers, including those for companions, share a **seven-day player-clan cooldown** and do not replace an open offer. The NPC must still accept and the receiving house must fund the offer. `RoutineMarriageOffers` estimates benefit to the player's house: a match bringing someone in must score at least 75% of the configured threshold, and one sending someone away at least 90%. Passing the score floor is not sufficient. The match needs a useful political tie, an incoming claim or a household benefit as applicable. Sending away a strong claim needs a useful political tie and the full score threshold. Ranking favors the player's score and useful domestic ties, especially shared court affiliation. Cash does not improve the benefit score; the player still decides whether to accept. Court-sponsored and diagnostic offers retain their own eligibility paths.

Direct talks start from one marriage dialogue. Choose whose hand to offer, whom to ask for, and which house their children will belong to. The final terms say whether either spouse moves. Lists separate family from retainers, with available adults, available minors and then blocked candidates with reasons. The pair determines whether the outcome is an adult marriage or a betrothal. A player can ask for an NPC retainer to join the player's family; for a betrothal this exception applies to a minor NPC retainer. An NPC noble will not marry into the player's household as a match for one of the player's retainers, and two retainers must wait until adulthood. The NPC scores the actual proposal using the shared marriage or betrothal evaluation. In person, scores below 75% of the configured threshold are refused. At exactly 75% (71.25 by default), the player pays double or receives half the base quote. The adjustment falls linearly to zero at the full threshold. With strategic marriage off, native dialogue and pricing are restored.

[MarriageEstate](Behaviors/MarriageEstate.cs) handles one optional lifetime rent in family-to-family negotiations. The paying house provides the village to the other spouse. Separate households must share a realm. The other family gains 3/5/8/10 interest for positive net daily rents below 100/200/300 or at least 300 denars, scaled down for thresholds below 95. Direct talks check the 75% refusal floor first, then reprice with the adjusted score. The NPC search prices villages only for near misses, caches the choices per evaluation and never commits a player's estate. A successful wedding settles the rent alongside the payment; failed barter does neither.

The **receiving house pays the sending house**, regardless of gender or which side proposed. `MarriagePayments` quotes both routes. A family match starts at **20,000 + 5,000 per sending clan tier**; upward renown/peerage gaps add a premium, weighting the larger gap fully and the smaller at half weight, with a 3x cap on that base. A departing protected heir adds 20,000, or 45,000 for a Crown heir instead. A departing retainer uses **4,000 + 500 per sending tier**. **Marriage Cost Multiplier (%)** scales new quotes (25-200%, default 100%); accepted terms are not repriced. In direct talks, reluctance can raise the price the player pays toward double or reduce what the NPC offers toward half. When the player pays, low cash alone does not stop the conversation: barter accepts suitable goods at their value to the receiving house. When the NPC pays, the stated cap respects its funds. Auto-offer, reset, and confirmation must use the same quote and stock checks.

`PlayerMarriageAgreementBehavior` saves the original houses and exact destination for accepted offers. Temporary unavailability can postpone the wedding; invalid eligibility cancels rather than redirecting a spouse. Barter and final delivery revalidate the terms, and `NpcMarriageClanContext` preserves the agreed destination through native callbacks. Treaty marriages retain their own terms and eligibility.

When both members of a dynastic match must stay (clan heads, legal heads, first clan or hereditary Crown heirs), the destination determines lineage and payment, not a transfer. `MarriageHouseholdPolicy` subtracts **20** for two heirs, **35** for an heir and a head, or **50** for two heads from each house's assessment, plus **40** for a house giving up its only viable line. These are proposal costs, never a second consent check at the wedding. A separate wedding still creates an alliance and truce, but moves no spouse, assets, claims or titles. Only the scoped native transfer is suppressed.

An accepted betrothal keeps its lineage, timing and financial terms if the spouse due to move becomes a head or immediate heir. A verified succession into a newly founded cadet house carries the pledge with the founder. Unrelated clan changes still invalidate it.

### Betrothals and Marriage Truces

`BetrothalBehavior` supports dynastic promises between two minors or between an adult and a minor. Routine mixed-age matches require a short wait (at most three years) and sufficient interest from the NPC taking on that wait. **Minimum NPC Betrothal Age** defaults to 12 for new NPC-to-NPC pledges; 0 removes the floor and the effective maximum is one year below adulthood. This does not change player pledges or existing agreements. Incoming offers reuse the marriage portrait screen with the expected date and settlement terms. An accepted pledge reserves the pair, not their membership: nobody changes house before the wedding. Player pledges receive a wedding confirmation; temporary delays retry within a bounded window and invalid pledges lapse.

The minimum deposit is **25% of the quoted dowry**, rounded up. Direct barter can credit gold and eligible goods toward the deposit, up to the dowry; goods are removed once and held as denar credit, not saved as items to return. The wedding pays the outstanding balance and releases the escrow. On invalidation, refund the escrow in denars where an eligible wallet still exists. If the receiving house renounces, it forfeits escrow to the sending house. If the sending house renounces, the escrow is returned plus a 50% premium paid out of its own funds. Deliberate renunciation adds a **-30 relation memory for ten calendar years**. The player can renounce in dialogue with the other leader. Declining an unaccepted offer is not renunciation.

A betrothal records the pledged village and its quoted net rent. The village is reserved against other grants by the promising house, not against a conqueror. Income starts at marriage. If the pledge cannot be delivered at the wedding, seek the least expensive available replacement yielding at least as much, otherwise proceed without the rent. Players must agree to the revised terms or release both houses without a breach penalty. The quoted dowry and funded deposit do not change.

New marriage alliances between houses require a **Family-to-Family** marriage; ambiguous legacy alliances retain their normal expiry. A marriage truce blocks new private feuds between the allied houses for **five years from the wedding** by default. Set 0 to disable or 100 to match the alliance's lifetime. Older alliances without a wedding date qualify only in lifetime mode. Existing feuds, valid claims, and crown rebellions are not removed. The clan encyclopedia shows the truce on the relevant alliance banner. See `--marriage-households`, `--marriage-revision`, and `--marriage-dowry-simulation`.

### Cadet Households and Mercenary Companies

Marriage preserves personal Crown rights without immediately creating a cadet house. Later accession can require a separate ruling house; the saved plan handles household and estate delivery. Existing children do not automatically move with an incoming Crown heir. For a separate-house wedding, `MarriageAllianceBehavior` saves the agreed parent's ID by spouse pair. Newborns follow that parent's current clan. Without such terms, separate-household newborns follow their mother as before. Cadets inheriting recognized custom house banners receive independent, exact copies, including all colors, layers and strokes. Vanilla-style houses retain the generated cadet-banner path.

Before Crown household transfer, saved child-move entries are removed unless the child has already joined the recorded cadet house. Completed transfers and estate receipts are preserved. Ordinary estate partitions and inheritance concessions retain their own household rules.

`CadetClanNameBuilder` supplies names for ordinary partitions, Crown households, abdications and succession challenges. Landed cadets use a single localized `House of Place` format across cultures, trying their principal holding or residence and then its villages. The place is recorded separately: a branch of `dey Meroc of Talivel` taking Ostican becomes `dey Meroc of Ostican`. An unlanded branch uses the family name without a place. A Crown accession that separates an heir from their spouse's house keeps the existing dynastic compound rule: royal family components first, then distinct marital-house components, with any new place added last. Unknown legacy names and player renames are treated as intact surnames, not split on punctuation or on "of".

`Behaviors/PartitionCadetNaming.cs` checks names against all clans, including eliminated houses, and pending estate plans. Once place alternatives are exhausted, collisions use Roman numerals (`dey Meroc of Talivel II`, `dey Meroc of Talivel III`). New plans recheck availability immediately before creating the clan. `CadetNameRecord`, saved in the partition behavior's `BC_CadetClanNames` dictionary and new accession plans, preserves the family components and chosen place separately. Existing clans and previously named plans are not migrated. The `--cadet-names` harness covers naming rules, plan reservations, localization and save definitions.

Dynamic mercenary evaluation defaults to once every **420 days per house**. Adventurous adults not due to inherit may join a cultural company or found one. Defaults are **10 companies**, three adult officers, and starting tier two. Zero prevents new departures/formations; lowering the cap does not destroy existing companies. Companies use local troops and configurable cultural names.

Player relatives can depart too. In-party dialogue offers financial support (25,000 denars), blessing, persuasion, or refusal with possible defiance. Away relatives send a letter. Company descriptions preserve known founding history rather than inventing missing ancestry.

## Personal Unions and Realm Partition

### Inheriting a Second Realm

A union can occur when an **already-ruling lawful heir** inherits another Crown through a supported hereditary death accession. Both realms must be permanent, independent, hereditary, and possess distinct, fully held coequal political Crowns. Elective elections, abdications, emergency successions, and arbitrary diplomatic mergers are outside this route.

The heir's existing realm survives. The inherited realm's noble houses join peacefully, mercenary contracts end, and the source kingdom is retired only after delivery is verified. The survivor keeps its government, policies, court, and primary sovereign identity. The inherited Crown retains its legal vassal tree. Equal-rank drift remains prohibited.

An heir who does not yet rule a foreign Crown follows accession/household handling rather than automatically absorbing their current host realm. Eligibility to inherit two Crowns is not itself a union: the accession must actually occur.

### Absorption Sequence and Recovery

[RealmUnionSnapshotService.cs](RealmUnionSnapshotService.cs), [RealmUnionSequence.cs](RealmUnionSequence.cs), and the `CrownRealmUnion` partial files own this path:

1. Validate accession, sovereignty, source membership, title ownership, military availability, and political conflicts.
2. Capture Crowns, title parents/holders, clans, holdings, influence, debt, banners, and diplomatic obligations.
3. Preflight and transfer compatible agreements through their specific adapters.
4. Transfer and verify the inherited Crown.
5. Move noble houses, terminate mercenary contracts, and restore recorded clan state where native moves alter it.
6. Verify source emptiness and obligations before retiring the kingdom shell.
7. Reconcile the outer accession and publish the localized union announcement once.

Compatible alliances, trade agreements, tribute, and client commitments can pass to the survivor. Conflicts defer the union; they are not silently discarded. Foreign war alignment, client subordination, active decisions, armies, sieges, and internal conflicts can block preparation or completion. Any non-ended hostage pact involving a participating realm also defers preparation; the current route does not reassign active pledges to a new sovereign.

`RealmUnionRecord` distinguishes **started**, **returned**, **verified**, **announced**, and **completed** work. An interrupted native transfer must be reconciled against current state. Do not clear its receipt and replay it as if nothing happened. Announcements are chat messages, not an extra mandatory decision popup.

### Later Inheritance Splits

Partition can separate fully held coequal Crown packages among eligible heirs. Secondary Crowns take allocation priority in the journaled Crown batch. A **fully held common higher legal ancestor** binds those Crowns together; an unrelated higher title does not. The legal vassal tree stays with its assigned Crown.

Successor realms inherit applicable laws/policies and recorded ongoing foreign enemies. **Alliances, trade agreements, tribute, and client states stay with the surviving primary realm.** Hostage pledges are not copied: a non-ended pact defers this preparation until its custody lifecycle is resolved. This deliberately differs from absorption, where compatible source commitments can transfer to the survivor.

The Crown batch captures estate shares, residence/allegiance plans, households, titles, holdings, treasury delivery, and government/court work. Completion verifies the batch before finalizing and announcing separation. Holding two Crowns does not guarantee a split: heirs, bindings, residence, legal control, and delivery must all qualify.

### Ordinary Estate Partition

Once the successor or the main house's regent is installed, divide the estate on the next eligible tick. The ward is the legal heir; neither the ward nor the acting regent may leave with another heir's household. With new regencies enabled, landed younger children can found separate cadet houses under their own regents. The normal succession order and the main house's reserved holdings still apply.

When a secondary heir needs a regent, save the allocation in `PendingPartitionSuccessionRecord.EstateShares` before moving anyone. `PartitionWardHouseholds.cs` resumes the same household if appointment is delayed. Wait for the appointments before distributing fiefs, claims and gold, and identify the legal heirs in partition events. Do not reassign a lost holding or substitute an unrelated fief on retry. Disabling new regencies does not end existing ones.

The older landed-estate route remains distinct. It can promote a coequal inherited title below kingdom rank, such as a sovereign duchy, when spare inheritable fiefs remain after the primary heir's reserve and the secondary heir receives a qualifying title and holding. Its guard checks whether the parent holds any higher title fully, rather than using the Crown batch's common-ancestor test.

Do not assume that the journaled Crown batch's recovery guarantees cover this older route. Relevant code is in `FeudalInheritancePlanner.cs`, `PartitionSuccessionBehavior`, the `CrownPartition` partial files, and estate delivery/settlement helpers. Changes to union or partition handling should be checked in native campaigns and across save/load, alongside isolated contract tests.

## War and Peace

### War Will and Enemy Selection

The **War and Peace Revamp** is enabled by default. War Will expresses a clan's enthusiasm; targeting chooses whom it wants to fight. War Score measures leverage; treaty utility evaluates a particular settlement.

Clans without stored War Will start at **85** before any opening-war effects. War Will recovers in peace and responds to ideology, losses, captures, events, and simultaneous fronts. All ideologies can eventually reach 100. AI war proposals require 75 War Will; a second foreign front raises that to 90 and requires 1.2 times the combined enemy strength. The player may propose a second front below that ratio, but the council still weighs the risk. A third offensive front remains blocked. The target sanity floor is 10.

For foreign wars, [ClientWarBlocs](Behaviors/ClientWarBlocs.cs) groups an overlord and its clients into one front for readiness, opening War Will and daily exhaustion. The named target still determines claims and borders. Target ranking and council votes count the defending group's combined strength, plus eligible defensive pact responders and their clients. Only allegiance is cached. A punitive expedition does not count the attacking overlord as a defender; liberation excludes the departing client from the overlord's forces.

**Peacetime War Enthusiasm Recovery** (25-200%, default 100%) scales both the usual +1/day and the reduced rate above each ideological soft cap. It changes neither wartime fatigue nor event effects. **Postwar Reluctance** (0-100 days, default 30) reduces only effective enthusiasm for ordinary offensive proposals and votes, including ruler preferences and player previews. Player proposals remain available. Liberation uses its own resolve. The separate **Minimum Peace Before Renewed War** rule still applies to the former opponent.

On peace or elimination, `WarScoreBehavior` checks its live foreign fronts per side. Only the last qualifying front records a peace date. `WarPeaceRevampBehavior` computes the penalty on demand: `min(30, duration) * remainingDays / duration`, zero when disabled, expired or no date exists. It never stacks, changes stored enthusiasm or backfills dates from old saves. Use `civilwars.war_will` and `civilwars.realm_war_will` to inspect the daily rate, soft cap and projected time to the enthusiasm threshold. That estimate assumes unchanged conditions and does not predict a vote date. The yearly `foreign_peace_intervals` line measures gaps per realm between ordinary foreign campaigns, merging overlapping fronts and counting the gap in the year the next campaign begins.

Motives include claims, cultural territory, frontier/maritime access, relations, treaties, marriage, prosperity, vulnerability, and all existing fronts. Military opportunity/danger can reach +/-35; a formal alliance contributes -50. The strongest aggregated motive supplies declaration/vote argument text. Temporary feud realms are not normal foreign targets.

Tradition compares its own faith with the opposing ruler's and its realm's culture with the opposing realm's. In order of same faith / communion / different / hostile, offensive opening enthusiasm is multiplied by 0.5 / 0.75 / 1 / 1.5 before personality adjustments. Defence and the multiple-front opening rule are unchanged. Daily base losses are 1 / 0.85 / 0.65 / 0.35, plus 0.15 for shared culture or minus 0.10 for different cultures. Average over eligible foreign fronts, then apply the existing additional conflict drain. Temporary and internal wars do not supply religious comparisons. In peace, recovery drops from 1 to 0.6 per day at 60 enthusiasm. Same-faith and communion peace objectives weigh 1.5x and 1.25x, rising to 2x and 1.5x after 24 days of war.

StoryMode's protected conspiracy wars are excluded from passive fatigue, extra-front opening penalties, and positive-shock damping. Combat losses and strategic danger still count. Quest-required total victory remains protected from ordinary settlement.

### War Score Components

`WarScoreBehavior` maintains a signed **-100 to +100** ledger from the attacker's perspective. Civil wars, feuds, and foreign wars share scoring infrastructure and have different terminal handlers.

| Component | Baseline |
| --- | --- |
| Occupied town / castle | 15 / 10 |
| Retaken core fief | +5 objective value |
| Village raid | 1; component capped at 15; each village credited once per side per conflict |
| Battle | Severity-scaled, with major-battle weighting; component capped at 40 |
| Captive noble / heir / ruler | 2 / 8 / 15; component capped at 25 |
| Ordinary ticking leverage | 0.1 per day to the advantaged side, capped at 25 |
| Feud objective | Replaces ordinary ticking: 1 per completed uninterrupted day of verified control, capped at 100 |
| Landless-war pressure | 1 per day against the landless side when only its opponent has a stronghold; capped at 100. In civil wars, applies only to rebel realms that started landless |

Prisoner leverage reflects **current qualifying custody**. Release, escape, rescue, or death removes it. Feud control loss clears the former holder's objective accumulation; the next controller starts at zero. Either side wins the feud after 100 uninterrupted days of verified objective control, even if other score components offset that advantage. A combined score of 100 can still decide the feud sooner. Repeated capture/raid cycles cannot repeatedly award the same objective shock. Collapse and conflict objectives have additional terminal handling.

A live rebel side that started without a town or castle is not eliminated simply for being landless while the revamp tracks that war. Its pressure clears when it gains a stronghold; ordinary ticking does not accumulate alongside that pressure. Other decisive or exhausted outcomes still apply. A rebel side that started landed and later loses everything follows the normal collapse rules. Without the revamp, the special survival rule does not apply.

### Peace Readiness

There is **no fixed minimum war duration**. **Early-War Reluctance (Strength and Days)** defaults to 50: an initial -50 utility penalty fading by one point per day until day 50. The same MCM value controls strength and duration; saved MCM values are retained. [PeaceReadiness.cs](PeaceReadiness.cs) centralizes willingness; [BellumCivileConstants.cs](BellumCivileConstants.cs) supplies thresholds.

With elapsed days `d`, enthusiasm `e` clamped to 0-100, absolute score `s`, reluctance period `P >= 1`, and `clamp01(x)` limiting a value to 0-1:

```text
r = clamp01(e / 10)
Exhaustion           = (20 - e) * 0.5 + 35 * (1 - r)
Early-war reluctance = -max(0, P - d) * r
Inconclusive war     = -30 * clamp01((50 - s) / 50) * r * clamp01((90 - d) / 60)
Prolonged exhaustion = +30 when d >= P and e < 10, otherwise 0
Readiness            = sum of these four components
```

The early penalty fades with age and is softened below 10 enthusiasm. Prolonged exhaustion is a **one-off utility contribution**, not an accumulating daily bonus. Individual evaluation adds terms and politics; readiness alone is not a yes vote.

Automatic mutual white peace requires absolute score **<=10**, both strength-weighted effective enthusiasm values **<=10**, and readiness **>=11** on both sides. In civil wars and private feuds, ordinary exhausted surrender requires winner-relative score **>=80**, loser enthusiasm **<10**, and readiness **>=11**. After the reluctance period, prolonged exhaustion permits surrender at **>=40** if the loser has zero enthusiasm and readiness **>=11**. These are not minimums for voluntary concessions. Decisive 100-score outcomes, enforcement, invalidation, and scripted protections retain their own paths.

### Peace Parley and Ratification

`ForeignTreatyBehavior` owns opening, AI drafting, council assessment, ratification, execution, and cleanup. The Parley shows council votes and enthusiasm, the strongest vote-aligned reason or reason for abstaining, and a combined ratification tooltip over the two support bars and handshake. The skull indicators separately forecast current and post-treaty threat. Ordinary separate peace honors native alliance Call to War restrictions at proposal and resolution, not only on the Diplomacy button.

- Rulers edit **Fiefs, Prisoners, Politics, and Wealth** demands/offerings and choose Accept or Reject.
- Vassals vote Yay, Nay, or Abstain; they cannot edit terms. The full 25/75/150 pledge determines voting strength. Both councils pay full pledges on settlement and half (12.5/37.5/75) on rejection. Abstentions and invalidated votes are free. Filing fees and deliberate ruler overrides are separate, undiscounted costs.
- Mercenaries do not participate in sovereign votes; AI resolves those proposals.
- Only vassals contribute to the tally. Rulers pay nothing to follow the result; overruling it costs the influence gap plus 25 (25 to approve a tie). NPCs must preserve their influence reserve and only veto a majority for peace at a treaty assessment of -20 or lower. Overrides have relation consequences. Rejection reactions follow clans' actual position on the treaty, not an automatic reward for refusal.
- There is no minimum-participation quorum. With no votes, an NPC ruler uses their own assessment and a player ruler decides explicitly. No opposition means no override payment, not exemption from legal/budget checks.
- Internal wars expose restricted white-peace/concession outcomes, not general foreign territorial bargaining.

For testing with the revamp enabled, use `civilwars.force_peace Vlandia | Battania` (kingdom names or IDs). It settles the principal foreign war through the normal white-peace path, returns occupations and cancels pending votes without charging pledges. It skips readiness and ratification, but not quest or call-to-arms restrictions. Use `civilwars.end` for civil wars.

#### Campaign AI testing

These commands require a loaded campaign and cheat mode. Use a test save: they create real orders, agreements and grants. Use names or StringIds, separating arguments with `|`. Both durations accept 1 to 1,000 campaign days.

| Command | Effect |
| --- | --- |
| `civilwars.queue_parley Vlandia \| Battania 3` | Starts talks in an active foreign war between two AI kingdoms. The first realm drafts the terms. On the first daily check after the requested time (default 3 days), the AI may accept or reject them. Does not force peace or replace pending talks. |
| `civilwars.hostage_pact Vlandia \| Battania 7` | Exchanges eligible relatives of both sovereign ruling houses at peace, without a vote. Each needs a safe holding. Omit the duration to use the configured pact minimum. |
| `civilwars.royal_order <army leader> \| besiege \| <settlement>` | Issues an immediate, free order without requiring the player to be ruler or Marshal. Use `besiege`, `reinforce` or `patrol` with a town or castle; `raid` accepts a single village or a town or castle for its surrounding villages. Normal military restrictions still apply. |
| `civilwars.grant_lordship <lord> \| <village>` | The holder of the parent barony grants a vacant village to an eligible NPC noble in their own household or the head of a vassal house. Does not transfer the barony. |

For an active private war, enable cheats and run `civilwars.claim_feud_wars` to see the participating clan IDs. Use `civilwars.end_feud <clan name or ID> claimant`, `holder` or `peace`. The clan identifies the war, even if it is a supporter. The last word selects claimant victory, holder victory or white peace, regardless of the named clan's side. Resume time on the campaign map to process the settlement. An existing outcome cannot be overwritten.

At forced capitulation, a defeated player ruler can review and sign the victorious ruler's terms but cannot edit or reset them. Disabled controls explain this restriction. The same authority check guards backend draft replacement, including saved pending parleys. Ordinary negotiations remain editable, and a victorious player ruler may still grant lenient terms or white peace. If a forced NPC draft becomes over budget while the defeated player is reviewing it, signing requests a within-budget revision by the victor and leaves the new terms open for review before a second signature; an unrecoverable draft closes without spending influence or applying terms.

NPC foreign peace proposals forecast both courts before filing, including when the player is a vassal. The native motion accounts for its sponsor's filing fee and hands the selected draft to the notification without a second roll. Prefer terms both sides accept, then terms the player's largest affordable pledge could carry after ruler overrides. A player ruler decides for themselves. If only one participating council falls short by at most 75 influence (including the 25 needed to break a tie), the final draft has a 10% chance to proceed. A sovereign veto, an unopposed ruler's refusal or two opposed courts cannot use that exception.

Deferred or rejected voluntary foreign treaties have a **seven-day automatic retry window**, with early reconsideration for significant military changes. Expiry does not force a proposal. Explicit player negotiation and forced settlement remain separate. Repeated penalty application is guarded.

### Budgets and Demands

Players can assemble excessive drafts. The opposing council receives **Enemy making unreasonable demands: -1000**, with excess shown in the UI. **Final ratification/execution rejects over-budget settlements**, including capitulation and ruler overrides. Repair may remove invalid terms but must not silently trim valid excessive player demands.

Offering credit equals half the offered value, capped at half the side's base War Score and at an absolute 50 additional points. Excess offerings can improve recipient utility without increasing budget. The side-relative calculation is shared by players and NPCs.

| Term | Baseline cost |
| --- | --- |
| Occupied castle / town | 20 / 30 War Score |
| Unoccupied fief | Occupied cost multiplied by 1.5 |
| Fief prosperity | +1 per 500, capped at 12,000 prosperity; claims can discount cost |
| Noble prisoner | 5 base, with leader/heir/ruler premiums |
| Concede Defeat / Discredit / Humiliate | 10 / 20 / 30; mutually exclusive prestige tiers |
| End Trade Agreement / End Alliance | 10 / 25 |
| Royal Marriage | 30 |
| Reparations | 5,000 denars per War Score by default |
| Tribute | 250 denars daily per War Score for 100 days by default |

Prestige tiers transfer renown/influence: Concede +/-15 and +/-30; Discredit +/-30 and +/-60; Humiliate +/-50 and +/-100. The latter tiers add ruler-relation fallout. Other terms cover vassal release, vassalization, active rebel demands, client release/clientage, and hostage pledges. Size-scaled costs prevent cheap absorption of large realms.

NPC winners target earned leverage and compare compromises through both councils. Affordable reparations/tribute use remaining granular budget. Winners penalize unused actionable leverage beyond `max(5, ceil(10% of budget))` at 1.5 utility per point. Reserves, collective wealth, and the full tribute burden bound affordability. Exhaustion does not validate an impossible financial demand.

### Territory and Ordinary Prisoners

The Fiefs picker supports **Recognize {CLIENT}'s possession of {FIEF}** for eligible client occupations. Linked dungeon prisoners contribute to a fief term's cost. Removing a linked prisoner removes that fief term; prisoners can also be selected independently.

Already distributed occupations are not sent through a second allocation vote. Unoccupied transfers use temporary-Crown custody and normal distribution. Garrison transitions must remove hostile ownership safely.

When a civil war reunifies a realm, [CivilWarRestitution](Behaviors/CivilWarRestitution.cs) captures still-unratified foreign occupations before the rebel war tracker is closed. Holdings already ceded by a signed treaty are excluded. If the occupier returns the holdings, use the recorded recipient where eligible, otherwise the reunited Crown. If the two permanent realms are already at war, carry the occupations into that war; otherwise, an eligible refusal starts a new war without temporarily returning the fiefs. Its opening ledger credits the carried occupations. An alliance or protected clientage can preclude refusal. NPC rulers honor a hostage pact and otherwise weigh relative strength, enthusiasm, and personality. A player ruler can knowingly break the pact if otherwise eligible to refuse; the demand warns about the hostages before the choice. A vetoed declaration must leave the demand pending and the pact intact.

Unexchanged foreign nobles can remain captive after peace under retained-prisoner handling. Dungeon/mobile escape chances default to 1%/3%. The household broker can arrange relative/companion ransom, and clan tooltips explain available routes. Treaty summaries group land, payments, politics, and prisoners; native peace announcements remain.

**Negotiated ransoms.** [NobleRansom](NobleRansom.cs) scales the captor's barter price (90% of the active ransom model, rounded down) once, by 500% by default. The captive's household values freedom 10% more per campaign week, up to 50% more. Courier and household broker quotes add 10% to that valuation. At 100% the ordinary captor price is restored, not the native random time premium. Patch the release barterable, not the global model: prisoner sales, donations, custody transfers, the player's own captivity and treaty costs are separate.

Keep the native daily offer schedule and two-day notice lifetime. Use the actual payer for both gold and barter ownership. If the clan head is captive, prefer a solvent free adult of the house; the captive head may fund their own release. NPCs must retain 1,000 denars; the player can pay the exact price. Recheck custody and funds before payment. Treaty hostages cannot be bought out.

**Gratitude.** A freed noble remembers the payer personally (+10 for eight years), or their own ruler for peace terms (+10) or an exchange (+5), also for eight years. Skip self-rewards. This is separate from the house thanking the releasing ruler. A battlefield rescue grants +15 for eight years in place of the native +10. Voluntary release keeps the native +4 for five years.

**Prison breaks.** [PrisonBreakPatches](Patches/PrisonBreakPatches.cs) keeps the prison break model's reward (normally +15) as a single personal rescue memory for eight years. Both success dialogues calculate it before release; commit it only after the captive is free. Protect treaty hostages in the selection list and check custody again before the bribe and cooldown. These checks belong to the campaign flow, not the mission scene. Engine checks: `--ransom`, `--hostage-pacts`, `--prisoner-exchange`.

**Liberty prisoner exchanges** require three matched pairs at selection. Priority rises at five and eight. `PrisonerExchange` reads foreign war custody or, at peace, retained prisoners. The event-maintained hero index shares war score's reconciliation scan. Never substitute a global hero search per captive. Match rulers and heirs only with their counterparts, then ordinary nobles by time in captivity. Exclude the player and protected hostages.

`CourtPrisonerExchanges` saves the target, pledges and domestic approval, not the roster. Recheck custody at filing, voting and delivery; one pair suffices after selection. Peace talks suspend the motion. A lapsed exchange refunds the filing cost; losing the vote costs 10 mood, foreign refusal is neutral and delivery grants 10 mood. The foreign ruler can refuse at -60 relations unless recovering their own family. Acceptance/refusal gives the rulers +5/-5 relations. Defer terminal war score checks until both sets of releases finish. Engine checks: `--prisoner-exchange`.

### Hostage-Backed Pacts

Treaties can demand or offer a blood relative of the supplying ruler for **50 days by default**. The **Minimum Hostage Pact Duration (Days)** MCM setting supplies both the minimum and starting term for new negotiations, bounded to 10-1,000 days and rounded up to ten-day steps. Children are eligible. Succession standing supplies four base prices: first heir 30 WS, second heir 24, third heir 18, and later heirs or other eligible relatives 12. New clauses save this baseline `B`; their price is `base + (days - B) / 10`. Voluntary pledges use shared half-value offering credit.

Duration is negotiated in the parley's Politics tab, from the clause's saved minimum to 1,000 days in ten-day steps. Shift-click adjusts five steps (50 days); Ctrl-click increases to the longest duration affordable under the full draft's War Score budget, or decreases to the saved minimum. Ctrl takes precedence over Shift. A single control updates both reciprocal pledges and their costs, including shared offering-credit limits for the maximum shortcut. Duration, pricing and baseline are saved before handover and retained through delivery recovery, cloning and AI counteroffers; changing MCM affects only newly created pacts. Existing pacts keep their saved expiry; records without a duration snapshot retain their original 100-day agreement. Pre-baseline negotiated clauses retain their 30-day minimum and 50-day pricing anchor. Older tier-only clauses retain arbitrary previously configured durations until explicitly repriced by the duration control using that historical schedule. Legacy zero-day pacts still resolve on the next daily tick. Appended save fields preserve legacy validation without renumbering existing data. The original public treaty-term constructor remains available for compiled integrations.

Both councils assess the duration once per pact, not per hostage: no penalty at the recorded baseline, then -2 utility per ten extra days for the first 50 extra days, -4 for the next 100, and -6 thereafter. Exhaustion below 10 can add up to +15 recovery utility over the first 50 extra days, with no further growth. For a 100-day baseline, a 150-day pact incurs -10 duration utility and can grant +15 recovery utility at zero enthusiasm. Existing hostage-family reluctance remains separate and unchanged. Legacy tier-only clauses do not acquire duration modifiers until repriced.

NPC drafting normally prefers the saved baseline `B`, or `B + 50` with strength-weighted realm enthusiasm below 10. Complete exhaustion after at least 200 days of war permits `B + 100`; after 400 days it permits `B + 150`. The new-pact shortlist includes the baseline, never exceeds four durations, and is capped at 1,000 days, including capitulation. At a 100-day baseline, these preferences are 100/150/200/250 days. It is independent of surplus war score. Rejected initial drafts can be retried with shorter terms from the same saved baseline without rebuilding dynasty candidates; fallbacks do not recursively generate further alternatives. Player-authored longer pacts face the same council evaluation, while existing forced-capitulation rules still apply. Draft-selection logs include the chosen duration for campaign balance audits.

Hostages remain in their own house but enter protected custody in an eligible captor stronghold. Ordinary escape, ransom, and manual release are blocked. Encyclopedia/clan descriptions identify treaty custody; the broker explains why ordinary ransom is unavailable.

Expiry or replacement of either recorded ruling house ends the arrangement through its return lifecycle. War removes protection. NPC captors choose release, ordinary captivity, or execution using personality, aggression context, and chance; player captors receive a choice. Retained captives resume escape, ransom, rescue, and prisoner-score rules. Pacts discourage attacks rather than absolutely prohibiting them.

Dungeon dialogue permits honorable early return or dishonorable execution with confirmation, relation memories, and honor-trait effects. Reciprocal hostages use the other ruler's response, not guaranteed release. Protected hostages must not reach ordinary release dialogue that awards relations despite failing to release them.

#### Voluntary Peacetime Pledges

With the revamp on, neighboring sovereign realms at peace with each other can propose a **Non-Aggression Pact** for **100 influence**. Existing alliances, pacts and pending bilateral proposals block a new offer. Both ruling houses need an eligible relative and a secure holding; the deal exchanges hostages in both directions. Duration uses the same configurable minimum as Parley pacts. Optional one-way compensation improves the recipient's assessment with diminishing returns; it is not a mandatory fee.

The player chooses a hostage, duration and compensation, previews the other side's likely acceptance, and can return to edit before filing. Both realms must ratify through the saved proposal flow before payment and custody complete. Refusal can impose a 90-day bilateral retry lock. NPC proposals use staggered 30-day reviews, a 5% roll and a daily budget of five realm evaluations. An active voluntary pledge can improve alliance acceptance; a later alliance does not cancel it. Use `--peacetime-pact-rules` for placement, payment and transaction coverage.

### Defensive Pacts and Threat

Defensive pacts are **target-specific**, not general alliances. They require the War & Peace Revamp and the separate **Enable Defensive Pacts** setting (on by default). The threat ledger is bounded to **0-100**. Only qualifying delivered treaty terms, not occupation by itself, change territorial threat: a retained or transferred fief adds a quarter of its War Score cost, doubled without a qualifying claim or de jure right; its previous realm loses a quarter-cost. Some imposed political terms also add threat. White peace and returned occupations do not produce territorial gains. The treaty multiplier (0-200%, default 100%) scales gains before the **+50 per treaty** gain cap, not concessions or other sources such as breaking a hostage pact. Draft previews are read-only and execution records committed terms once.

Decay defaults to **one point per seven campaign days** before realm-size adjustment. Larger realms decay more slowly; **Reassure Other Realms** can speed up the adjusted rate. The ledger stores its value, date and decay rate and evaluates decay on demand; do not replace this with daily writes across all realms. Disable the feature to stop new threat, new pacts and new activations; stored threat and pacts are retained and existing threat can still decay. Pending votes may close.

| Threat | Geographic reach |
| ---: | --- |
| 5 | Direct neighbors with 1-5 towns/castles, or landed direct neighbors sharing the target's culture |
| 25 | Other direct neighbors |
| 50 | Up to two borders away |
| 75 | Up to three borders away |
| 95 | Any distance |

Joining also requires independence, peace with other kingdoms, fewer than 25 towns/castles, strength below 80% of the target's, negative ruler relations, no other pact membership, and no disqualifying tie or cooldown. Each member retains its joining threshold. Falling **below half** that threshold or reaching +60 ruler relations can prompt departure; the player's realm votes rather than silently leaving, except when an alliance or hostage pact with the target makes membership incompatible. Player join/leave actions expose council support and cost 100 influence to propose. NPC checks are staggered.

Clients follow their overlord's diplomacy. Establishing or reconciling clientage removes the client's own pact membership, pending ballots and unanswered calls, including on existing saves. Threat and cooldowns are preserved. Released clients must qualify again.

If the target deliberately attacks a member, the pact automatically calls the other members. The player receives a notice, not an opt-out. Resulting wars remain bilateral, and the fulfilled pact dissolves with a **100-day reform cooldown**. Existing wars between fellow members are not generally forbidden. An old war is not a new trigger for a subsequently formed pact. Keep activation and per-member war receipts distinct from ordinary alliance calls.

### Client Kingdoms

Map and conversion mods can declare historical clientage with top-level `StartingClientage` entries in `bellum_feudal_titles.xml` or active-module `bellum_feudal_titles_patch.xml` files. These require exact client/suzerain kingdom IDs and `submission="Voluntary"` or `"Forced"`; optional `liberationCooldownDays` defaults to 0 and delays liberation rather than expiring clientage. Later patches replace the whole entry by client ID; `remove="true"` cancels an earlier declaration. Both shipped XML files contain commented examples. Terminology presets cannot create clientage.

Only a new-game event arms initialization, which runs after session setup. It validates permanent realms and a flat client/suzerain graph before changing diplomacy. Starting clients follow the suzerains' wars, including across opposing client blocs; their independent wars and incompatible commitments are cleared before protected alliance/trade creation. No title transfers, submission relation rewards/penalties, notifications of a new submission, or court agenda credit are generated. Existing saves are untouched. Interrupted initialization retains the chosen declarations and cooldown dates; completion consumes the pending plan, so subsequent loads cannot recreate a liberated client. Native call-to-war votes are suppressed only during this startup alignment.

Clients maintain a forced alliance/trade agreement, follow their suzerain into wars/peace, and cannot independently pursue conflicting diplomacy or ordinary wars. Liberation requires the clientage's binding period to expire (84 days for clientage created during gameplay), realm and proposing-clan Liberty Desire of at least 60, and at least 100% strength readiness. Readiness uses clan military strength plus influence: client clans contribute 50%, 75%, or 100% at desire below 40, 40-59, or 60+, against the suzerain plus half the power of its other clients and allies, counted once each. The required client-to-bloc ratio starts at 80% and follows the existing ruler-personality adjustments. Suzerain collapse releases clients.

Liberty Desire combines submission type, lawful suzerainty through the title hierarchy, culture, opinion, marriage ties, court faction, personality, and active Crown preparations. The realm average is weighted by clan military strength plus influence. For liberation proposals and council votes, each clan gains 0.75 resolve per personal desire point above 60, capped at +30. Effective willingness is War Will plus resolve, capped at 100; proposals require 75. Resolve is calculated on demand and does not alter stored War Will or peace evaluations. NPC preparation viability uses the same formula with the projected +20 desire bonus. Influence costs, reserves, strategic target requirements, and the declaration vote still apply. `BuildDebugReport` lists actual War Will, resolve, and effective willingness for each clan.

The map widget and Kingdom Diplomacy client entries share `ClientLibertyTooltip`. Its compact layout shows the suzerain, Liberty Desire with a Content (below 40), Restless (40 to below 60), or Defiant (60+) status, and Liberation Readiness against the 100% power requirement. A short explanation identifies the current obstacle or readiness to propose liberation, with any remaining binding period shown separately. Weighted desire causes (including individual 0-100 limits) and the most defiant clan complete the tooltip. Readiness measures military strength plus influence, not the probability of rebellion; proposal eligibility and council approval remain separate requirements. Widget colours use unrounded desire so they change at the actual thresholds. Hovering refreshes the assessment in either view. Proposal previews use `PeekWarWill`, read-only influence assessments, and targeted strategy scoring without publishing AI preferences or recording spending attempts. Strategy/permission checks are deferred until the realm and a candidate clear the cheaper gates.

The Crown can grant an eligible personally held barony to a client, excluding pending distribution. The client ruler initially acts as custodian; the **ordinary client-realm fief allocation vote** decides the recipient. This is direct Crown business for player rulers and rare/situational for NPC agendas. The client ruler receives up to +25 relations for ten years at the default memory multiplier, capped at +50 from active grants. Only the donor's own legal rights accompany the land; higher titles and historical boundaries remain intact.

A player suzerain can release a client in person through dialogue with its ruler. This ends clientage, converts the forced diplomatic ties to ordinary alliance/trade agreements, and gives +40 gratitude for 15 calendar years at the default memory multiplier. NPCs do not use that dialogue path.

An independent player ruler with no clients can [offer fealty in person](Behaviors/ClientVoluntarySubmission.cs) to a stronger independent ruler within land or maritime reach. Both need land, peace at home and abroad, and no conflicting commitments. Recheck before the oath: ordinary clientage aligns wars and must not erase an ongoing war. The pledge costs no influence and needs no vote. [PeacetimeScore](CourtProtectionRules.cs) starts at 50 and requires 60: strength advantage up to +10, land +5 or sea +3, rightful overlord +5, alliance +5, ruler relations up to +/-10 and personality up to +/-5. Only the final oath establishes voluntary clientage.

The rulers gain +5 relations. Dissent is a personal grievance against the submitting ruler for five campaign years at the default memory multiplier, separate from Liberty Desire: Glory -10, Liberty -5 where the house differs in culture from the overlord, Nobility -5 for an unlawful overlord, Tradition -5 if its professed faith differs from the foreign ruler's (unknown faith is neutral). Active memories do not stack or renew. The confirmation preview and the actual oath use the same dissent rules.

During war a weak threatened realm can instead seek protection through Crown actions; acceptance includes joining its defensive war. Liberation preparation encourages the existing path rather than bypassing declaration rules.

#### Crown Motions on Clients

With the revamp on, the overlord cannot use an ordinary war proposal against its own client. That restriction also cancels already-open normal ballots. The two client motions are NPC Crown agenda candidates and on-demand **Crown Actions** for the player ruler. They cost **100 influence** to file and use the regular influence-funded ballot, including the ruler's final choice and override cost. A sponsor favors passage without bypassing the ballot.

| Motion | Eligibility and timing | Effect if approved |
| --- | --- | --- |
| Integrate a client | At least ten campaign years of continuous clientage under the same overlord; client ruler's opinion of the overlord ruler at least +60; valid Crowns and a safe transfer. Votes near the end of the existing term with at least 14 days' notice. | During deliberation, +25 Liberty Desire; a player client ruler is told the vote date and can seek independence through the existing war path, not a separate veto. Once approved, the client houses join the overlord and keep their fiefs. |
| Punitive expedition | Client ruler's opinion of the overlord ruler at most -60, baseline Liberty Desire at least 75, active liberation preparations, and expired liberation cooldown. War readiness, treaty and other declaration restrictions still apply. Uses the normal deliberation interval. | The approved motion authorizes one declaration for this exact pair. Clientage and protected agreements end only once hostility is verified; a vetoed declaration leaves them intact. No land changes hands at the vote. |

Integration favors Liberty and faces Nobility opposition; punitive expeditions favor Glory and face Liberty opposition. Other blocs are neutral for each motion. Kinship through marriage, relations, lawful authority, and practical concerns such as resistance, relative power and open fronts also affect support. Eligible NPC clan leaders in the voting realm can explain their strongest vote-aligned reason, and the player can persuade or bargain with them before the vote. One saved pledge per house and motion reserves influence through `VotePledgeService`; the client ruler has no vote in the overlord's council.

On confirmed hostilities, `WarScoreRecord` retains the former overlord and whether the Crown authorized a punitive expedition. Only that war and that direction qualify for restoration. Use the normal `MakeClientKingdom` term and eligibility, capping projected cost at 80 War Score. AI overlords can demand restoration at 80 or forced peace, with +60 consideration for liberation wars or +40 for punitive expeditions. Ruler/vassal ratification bonuses are +30/+15 and +20/+10 respectively. Former clients receive no extra pressure to submit. Do not infer former ties from the current title hierarchy or carry the discount into subsequent wars.

Activating liberation preparations queues one emergency review for the NPC overlord on the next daily court pass. The saved preparation records whether it was reviewed. The client must be ready and willing to propose a liberation war, and its preparations must last long enough for normal deliberation, the native ballot and execution. Mercy, calculating, valor and existing fronts influence the filing roll, not the vote. A viable, affordable expedition can replace unpaid, uncommitted Crown business, never an active ballot or a higher-priority proceeding. The emergency deadline follows the client's preparations rather than the overlord's term; normal player and NPC motion paths are unchanged.

Integration uses a [realm transfer journal](Behaviors/CourtClientIntegration.cs), not hereditary succession. The client ruler keeps a lower-ranked Crown as a subordinate title. Crowns at equal or higher rank transfer to the overlord, and a higher Crown may replace the active sovereign title. Legal parentage and historical origin are preserved; de jure drift remains separate. Before retiring the client shell, the executor verifies house membership, title delivery, and the handling of outstanding foreign obligations. Do not retire the shell or remove its protections just because the ballot passed.

Client peace propagation and occupation recognition exist. **Full shared-war contribution accounting and independent-allied negotiation/consent are not implemented as one combined war system.**

## Relations and Personal Politics

### Layers and Scope

Relations are calculated for eligible individual hero pairs, including regular nobles, same-house relatives, and notables. Eligibility requires living, enabled, non-child characters and excludes a character's relation with themselves. Additional clan checks filter unsupported minor factions and some pairs of independent non-player houses. `DynamicRelationBehavior.ShouldAffectPair` and `IsEligibleHero` are authoritative; individual support does not mean every possible character pair is eligible.

House-scoped events remain attached to the houses and survive changes of leader. Same-clan and notable pairs use personal event scope rather than applying a house grievance against itself. True Noble Opinion integration preserves individual identity.

Noble relations combine a natural foundation, live political conditions, and memories. Foundation includes personality/culture and family bonds. Conditions include claims, title relationships, court alignment, wars, and captivity. Notable pairs use event memories without the noble foundation/political baseline. The implementation does not generate a global table of every hero pair.

Only one applicable family bond contributes: parent/child **+20**, siblings or spouses **+15**, close extended kin **+5**. Marriage's live bond is separate from the temporary native wedding reward. Charm affects applicable event gains through normal paths rather than a permanent baseline.

Contested claims give one non-stacking pair penalty: **-10 weak** or **-20 strong**. De jure title-desire conditions can accumulate by title. Prisoner possession ends on release; noble-prisoner donations use separate memories lasting **2 years**, capped at +20 in total.

### Lifetime and Migration

Ordinary timed memories retain full value until expiry. Named contexts cover quests, rescues, battles, losses, appointments, promises, and other recognized events. Unrecognized native/third-party changes use a generic timed fallback.

**Killed my enemy** grants a +5 personal memory lasting **10 years**. These duration defaults apply to new memories; existing records retain their saved expiry dates.

Normal expulsion and non-execution treason judgments share the same friendship reaction: other clan leaders serving the realm who have more than +10 relations with the expelled leader receive a **-5 personal memory for 10 years**, labelled **Expelled my friend from the realm** with the expelled leader's name. This includes mercenary leaders with qualifying friendships. Execution reactions and the expelled house's own grievances remain separate.

The duration multiplier is **0.25x-5x**, default 1x. New memories scale centrally. Changes rescale remaining duration, not elapsed history; permanent conditions and expired records are unaffected. The saved last-applied multiplier prevents double scaling. Durations use campaign years (`CampaignTime.DaysInYear`).

New relationships start from their natural opinion, including companions and relatives. Bannerlord stores no entry for zero, so a zero on first contact is not a reason to cancel culture, faith, personality or kinship. Notables still start neutral. A saved personal ledger takes precedence if the last published score is missing.

- **Prior personal history** carries the unexplained part of a nonzero native score or a saved migration adjustment. It lasts `abs(value) / 3` years, bounded to 0.25-10 years before scaling. A passive reset exactly reversing a marked native import retires that import, not a second favor or grievance. Explicit relation changes remain real events.
- Legacy **Prior history** from the drifting model retains migration-only fading so loading does not abruptly change visible relation.

For older saves, `civilwars.relation_breakdown Andronikos | Garios` shows the original amounts and dates. Use `civilwars.repair_relation_history Andronikos | Garios` to preview a suspected conflict, then `civilwars.repair_relation_history confirm Andronikos | Garios` only if it is incorrect. The command targets one pair: either an old household or kinship offset cancelling the natural score, or an old weekly balance and an equal, opposite anonymous change recorded at the same instant. Named events and unrelated memories are kept. Old records lack provenance, so Bellum does not automatically delete them.

`RelationMemoryService` owns contexts/durations. `DynamicRelationBehavior` owns records/integration; `DynamicRelationBaselineHelper` owns natural/political calculations. Foundation and political caches are bounded and separate from durable memories. Expiry uses indexed pairs and lazy checks.

Mod-owned gameplay changes should use an explicit, localized memory source rather than a raw `ChangeRelationAction` call. This includes treaty consequences, feud judgments, forgery scandals, council work, intrigue, cadet founding and political reactions. `ApplyChangeWithDefaultDuration` adds context while retaining the generic fallback lifetime based on the actual applied delta (including native modifiers and clamping); use it for recurring effects unless a distinct lifetime is intended. These labels apply to new events, without rewriting existing generic memories.

Player and AI title usurpation share a **-30 house memory lasting 20 years**. Manual and court title grants use a **10-year personal memory**. Title revocation and cadet founding use house scope; their existing amounts and default lifetimes are preserved. Sovereign-departure penalties apply to former realm clan leaders excluding serving mercenaries. The `--gameplay-relation-memories` harness checks effect contexts, duration preservation and a method-level allowlist of intentional raw relation writes.

### Exile and Asylum

`ExiledClanRecoveryBehavior` preserves eligible landless NPC noble houses and owns their automatic search for a new realm. Ordinary departure and kingdom-destruction events record the origin immediately; legal expulsion records its forced cause. Failed searches retry no sooner than **seven days**, checked daily. Weekly backfill catches otherwise untracked independent houses. Child-only surviving families remain protected from discontinuation but wait for an eligible adult representative before relocation.

Treaty-released realms require actual towns or castles beneath their de facto title cluster, owned by the moving houses and retained after peace. A title alone cannot establish an independent realm. After loading and each campaign day, Bellum checks for stranded landless NPC realms and uses native kingdom-destruction departures to send surviving houses into exile. Mercenary contracts are dismissed first, the ruling house leaves last, and the kingdom is destroyed only after verifying that no surviving clans remain attached. The player's current realm keeps vanilla's exemption. Battles, sieges, pending peace settlements, internal wars and succession transfers defer this recovery, and explicit native vetoes remain respected. Deferred or interrupted retirement is logged without repeating an unchanged reason every day. The `--landless-realms` harness covers release eligibility, retirement and exile tracking. `Tests/LandlessRealmRecovery.Tests.ps1 -GameFolder "..."` preloads the selected installation's DLLs; add `-NativeRetirementOnly` to isolate retirement when checking a different game's native DLLs from the stable build.

Departure history persists separately from a current asylum request. Automatic return to the realm that expelled a house is blocked while the **expelling ruling house** remains in power. Voluntary departures have a **30-day** return cooldown; rebellious departures and direct defections use **90 days**, followed by distrust fading over 84 days. Realm destruction is not betrayal. Temporary civil-war/feud movements and protected inheritance transfers do not create departure penalties. An explicit invitation from the player ruler can pardon that realm's recorded restriction.

`RefugeSelectionHelper` compares eligible permanent, landed realms in one pool. The exile weighs ruler/court relations, culture, family ties, enemies of the origin, return distrust and capped desperation. NPC rulers separately weigh relations, court support, culture, family ties, strategic usefulness, clan tier, room for another house, Mercy and Generosity. **Ruler relation <= -60 always refuses admission**, regardless of other benefits or the exile's lack of alternatives. Automatic petitioners also avoid rulers they hate at that threshold. Desperation affects only the exile's preference, never the receiving ruler's acceptance.

When petitioning the player ruler, a visitor waits **seven days** in the keep of an eligible stronghold, favoring the ruler's prosperous holdings over a vassal's fallback. The letter names the place and deadline; the audience explains the exile and lets the player hear homage, refuse, or accept with a selected vacant lordship when eligible. Acceptance gives +10 relations, plus the normal lordship reward if granted; explicit refusal gives -10. An unanswered audience expires without that relation penalty and the house resumes its search. `AsylumVisitRecord` tracks custody of the visitor and party, the response, and recovery.

Native automatic recruitment delegates eligible exiles to the same scheduler; recruitment dialogue and barter check NPC admission again before transfer or payment. An explicit refusal excludes the realm for the current exile episode. Scripted transfers continue to use native actions directly. Older saves retain current exile exclusions without inventing a historical expelling dynasty. Use `--exile-recovery` and `--asylum-visits`; an in-game save/load remains part of release validation.

### Intrigue and Influence

`ProxyWarBehavior` and `ProxyWarStrategy` share targeting and ten-day missions. Only permanent realms sponsor plots. Rebel aid requires a distinct sponsor, active rebel recipient and parent at war with the rebels, with diplomacy checked against the parent. Feud shells are excluded. A sponsor cannot attack its client; a client needs at least 60 liberty desire to plot against its overlord. Alliances with the victim block interference. Paid defection excludes the player and pacified clans and requires negative ruler relations and 75% of the configured rebellious intent threshold.

NPCs evaluate one due realm every eight hours, initially after 5-20 days and otherwise after 15-30 days. One willingness roll covers all candidates. Weighted selection favors strategic rivals and affordable opportunities, retaining 100,000 denars. NPCs may have one mission per sponsor. Pay and start the action cooldown at dispatch; retry 1-3 days after cooldown. Player agents operate independently. Revalidate before discovery, refund invalid missions, and recall legacy player missions without sponsor records. Spymasters act for NPCs and defenders when available; assignment modifiers apply even in person without counting competence twice. Debug logging records mission parties and outcomes.

`NpcInfluenceBudgetService` centralizes voluntary AI spending. Every NPC clan has a **100-influence base reserve**, with independent **+100** bonuses for being at foreign war, leading an army, and being the ruling clan. Each bonus applies once per clan, regardless of enemy or army count. The role reserve therefore ranges from **100 to 400**; a ruler leading an army during a foreign war retains 400. Temporary civil-war and feud opponents do not count as foreign wars. Discretionary actions retain the larger of the role reserve or action cost; council commitments retain the role reserve; Crown emergencies use a **100** floor. Outstanding voting promises can raise the protected amount above the role reserve. Involuntary losses and player spending do not use this policy.

These are Bellum spending floors, not native vote prices. Native fief support costs 20/60/100 influence before discounts and is scaled by preference and available influence without a fixed leftover reserve. Native random proposals have separate eligibility thresholds (including the general 100-influence gate). Without an army-leadership bonus, an ordinary Bellum minimum fief vote requires 120 influence for a non-ruling clan or 220 for a ruler in peacetime, before discounts and other commitments. Secured minimum voting pledges use the exception described above. Influence telemetry reports both the base-reserve and current role-reserve shortfalls.

## Interfaces and Localization

### Kingdom and Map Screens

| Surface | Implementation and content |
| --- | --- |
| Factions | `UI/VanillaTabs/Kingdoms/Factions/`; court, Council, rebel/feud groups, Crown Actions, and mandates |
| Hierarchy | `UI/VanillaTabs/Kingdoms/Hierarchy/`; legal/actual trees, claims, service, and selected-title action dropdown |
| Succession Laws | `UI/VanillaTabs/Kingdoms/Succession/`; inline Policies panel, laws, heirs, and elective standings |
| Peace Parley | `UI/Parley/`, `GUI/Prefabs/Parley/BellumPeaceParley.xml` |
| Diplomacy Overview | Wars, native alliances, non-aggression pacts, defensive pacts and clients in a bounded scroll area alongside Stats |
| Map widgets | `UI/Map/`, `GUI/Prefabs/Map/`; War Score and Liberty Desire, independently configurable |

Overview hovers reuse score, alliance expiry, custody/duration, and Liberty Desire services. Defensive pact banners show the target, current threat and a roster; the separate skull hovers share the Parley threshold explanation. The revamp replaces the native proposal row with **Diplomatic Action**, a single picker with eligibility, influence cost and forecast hints. With the revamp off, supported native or external action rows remain available. Direct client/suzerain relationships appear only under Client States instead of duplicating forced alliances. War widgets follow the player's actual conflict shell and include only relevant feuds.

Extensions add titles, offices, claims, relations, succession, policy tints, and prisoner guidance around native nodes. Preserve dimensions and hitboxes. Passive location/tooltip overlays must not block member selection. Refresh existing ViewModels where possible instead of recreating widgets every tick.

### Hero Inheritance

The two-column hero Inheritance section displays only each full title or outstanding asset name. Hovering an entry shows its expected/pending source, prefixed by Crown estate or Sovereign succession when applicable. Structured asset kinds retain the existing labels in the separate clan-successor tooltip without parsing localized title text. Rows use compact title-only sizing and grow for wrapped names; native hint widgets cover the title text. This is presentation-only and does not recalculate or modify saved allocations beyond the existing on-demand preview flow. `--encyclopedia-inheritance` covers layout, hover content, ordinary/Crown/sovereign classification, pending delivery, clan-tooltip preservation and custom names.

### Hero Family

The hero encyclopedia places Family after Bellum's titles, claims and inheritance, before Friends and Enemies. Three two-column rows show Parents/Grandparents, Spouse/Children, and Siblings/Grandchildren. Entirely unknown ancestry groups, empty rows and empty families disappear without reserving space; partially known ancestry retains blank, noninteractive slots in the correct positions. Portrait cells keep native 100-unit horizontal spacing: a full row holds seven portraits, Spouse/Children uses one plus six columns, and Siblings/Grandchildren uses three plus four when both exist. A consistent 16-unit gap separates the groups only when both are visible, keeping shared rows inside the native content width without spreading portraits within a group. Larger groups wrap at native portrait size. Current and former spouses are labeled Husband/Wife and Former husband/Former wife, with the current spouse first.

`UI/EncyclopediaHeroFamilyVM.cs` builds display-only groups from native family links, including siblings through either parent, without changing relationships or save data. Birth dates determine oldest-first ordering even for deceased relatives. The mixin uses the startup-safe `RefreshValues` hook and listens for native `IsLoadingOver` completion notifications to follow ordinary page refreshes, respecting encyclopedia visibility restrictions. Do not patch native hero-page `Refresh` at module load: preparing it can initialize `CampaignUIHelper` before game texts exist and break character creation. The family prefab shares the existing Titles insertion point to keep section ordering independent of patch registration order. Native `FamilyGrid`, `FamilyDivider` and navigation anchors are never removed or reparented: only Bellum's standalone layout hides their presentation. The grid's hidden flag is literal because its list data source cannot resolve page-level properties; weakly tracked XML edits can be undone on reprocessing without removing another mod's bindings.

`UI/EncyclopediaFamilyLayoutCompatibility.cs` checks enabled UIExtender registrations when the page is constructed or parsed. Separate family-tree additions can coexist with Bellum's grouped family: literal sibling insertions next to native family anchors and navigation-only replacements are allowed when the native family structure remains intact. Insert kinds are inspected without constructing or executing another mod's patch. Replacing the family section itself, unbounded edits or incompatible bindings still make Bellum yield its layout. Unrelated edits and disabled extensions are ignored; unfamiliar markup or registry versions fail safely to the shared layout. `UI/EncyclopediaFamilyPrefabFinalizationPatch.cs` reapplies visibility after all modules' XML edits, before UIExtender fingerprints or compiles the prefab, so a later navigation replacement cannot undo the final state. The supported Family Tree build reporting version 1.3.3.8 uses additive extensions; its tree remains visible alongside Bellum's family rows.

Compatibility is automatic, with no family-layout MCM toggle. Fallbacks are logged once per reason with `[ENC-FAMILY]`. Titles, Claims and Inheritance stay enabled. This is a presentation-only change and requires no save migration. It does not make conflicting third-party overhauls compatible with each other.

`Patches/FamilyTreeRefreshCompatibility.cs` handles one separate initialization defect in the original `Bannerlord.FamilyTree.1.4.8` assembly, version 1.4.8.0. After module loading, it checks the active `EncyclopediaHeroPageVMPatch3.Prefix` registration, signature and exact boolean-toggle IL. Only that verified prefix is unregistered from the native hero page's `RefreshValues`; tree constructors, relationship patches, postfixes and other owners remain untouched. The working workshop fork has no such prefix and is unaffected. Unknown versions, changed bodies and prefixes already modified by another compatibility patch are left alone. No third-party DLL or save is edited. `--family-tree-refresh --family-tree-dll=<original DLL> --working-family-tree-dll=<working DLL>` reproduces the blocked first refresh using the actual original prefix, then verifies normal refresh dispatch, preservation of other patches, idempotence and negative cases; the engine-dependent native refresh body is a test stand-in, not a rendered campaign page.

The native divider's late update normally unhides itself when its grid has children. `UI/EncyclopediaNativeFamilyDividerPatch.cs` suppresses that behavior only for `FamilyDivider` while Bellum owns the family layout; all headings retain native behavior in compatibility mode. List-bound family grids use literal column counts inside family-bound mode containers: a grid cannot resolve the enclosing family's properties from its list data source. `--encyclopedia-family` covers grouping, visibility, mode selection, native measurements and compatibility composition in both patch orders; `--encyclopedia-family-registry` tests actual UIExtender registrations and finalization without a campaign, and `--campaign-ui-startup` also exercises the actual UIExtender refresh transpiler before game-text initialization. `--encyclopedia-family-addon --family-addon-module=<module directory>` additionally composes the supported Family Tree DLL's six actual extensions and XML resources with Bellum in both orders; it does not construct a live campaign or render the tree.

### Clan Encyclopedia

The clan page splits Family and Retainers when the native member layout can safely be replaced. **Vassals & Alliances** follows Retainers, or uses the separate Settlements anchor if another mod owns the member list. Banners link to each eligible house. Their tooltips give clan details, support ties, relevant marriage and truce information, and the individual forecast where applicable. There is no aggregate power line: the projection is not pledged support and the Crown does not show a rebel-style forecast. The page uses the same direct support rules as faction forecasts.

Apply clan additions to the final XML document. Import element-only subtrees: indentation preserved by `XmlDocumentFragment.InnerXml` can become a child node that Gauntlet tries to load as a widget. `--prefab-finalization` feeds the composed native clan page into Bannerlord's widget parser and covers the alternative Settlements anchor. XML well-formedness or XPath assertions alone do not catch that crash.

### Encyclopedia Concepts

[ModuleData/bellum_concepts.xml](ModuleData/bellum_concepts.xml) contains **35 articles**, including the overview. The manifest registers native `Concepts` XML for `Campaign` and `CampaignStoryMode`. [Patches/EncyclopediaConceptFilterPatch.cs](Patches/EncyclopediaConceptFilterPatch.cs) adds **Bellum Civile** to the existing Types filter rather than a separate intersecting group.

The overview links to all specialist articles and each links back. Titles, bodies, and filter have **63 English localization entries**. Native pages supply scrolling, bookmarks, and navigation. Articles explain gameplay in the native conceptual style; implementation details belong here.

### Localization Contract

Player-facing text uses stable `TextObject` IDs with matching English in [ModuleData/Languages/EN/strings.xml](ModuleData/Languages/EN/strings.xml). Preserve named variables and concept-link tokens in translations. Configurable title/name presets have separate presentation data and patch support.

When changing text, update both fallback and source entry. For concepts, also update shipped article XML and verify links. Runtime articles are self-contained; the private manuscript under `docs/` is not loaded by the game.

When replacing a dialogue branch, check the removed IDs against all runtime uses before pruning the catalog. Include XML/prefabs, attribute strings, dynamically built IDs, and saved or compatibility-only notices. Direct betrothal terms and the general offer/wedding deposit summary have different audiences; keep both localization keys while both paths exist.

Use `BellumCivileNotifications` for optional political chat messages. Its Disabled, Local & Major Events, and Global settings filter ordinary events; explicitly personal messages still appear, and major events also appear worldwide under Local & Major Events. A required inquiry or pending decision is a separate interaction and must not depend on optional chat visibility. Filter before expensive notification-only preparation where possible, but preserve gameplay effects and random draws; captured conflict outcomes retain the eligibility recorded at creation.

## Configuration and Extension Points

### MCM and Defaults

[BellumCivileSettings.cs](BellumCivileSettings.cs) declares MCM. Runtime callers use [BellumCivileOptions.cs](BellumCivileOptions.cs) for safe access/defaults. [BellumCivileConstants.cs](BellumCivileConstants.cs) contains compiled balance values. Do not expose a toggle solely to preserve an obsolete implementation detail.

MCM hints compare Bellum and unmodded defaults where there is a meaningful counterpart; Bellum-only mechanics keep their own defaults. In Bannerlord **1.5.8**, `PrisonerReleaseCampaignBehavior.DailyHeroTick` uses 4% in settlements and `4% * (5 - min(81, healthy members)^0.25)` in travelling parties (8-20%), before the player-captor reduction, perks and applicable Valor modifier. Vanilla normally releases prisoners at peace. `DefaultAgeModel`, `DefaultMarriageModel` and `EducationCampaignBehavior.ChildStateToAge` supply the age comparisons. Bellum's deliberation delay is additional to, not a replacement for, `KingdomDecision`'s 48-hour response window. Recheck these references when updating the target game version, and keep attribute fallbacks and English localization entries synchronized.

| Group | Important defaults |
| --- | --- |
| Presentation | Anglicized titles; Sovereign Title name display; both widgets on |
| War/peace | Revamp on; reluctance 50 strength/days (1-500); new hostage baseline 50 days (10-1,000, rounded up to tens); renewed-war peace interval 20 days (0-500), with client-liberation exemption |
| Defensive pacts | On with the revamp; treaty threat gain 100% (0-200%); base decay 1 point per seven days (0-10) |
| Treaty wealth/captivity | 5,000 gold or 250 daily tribute per point; noble ransom cost 500% (50-1,000%); dungeon/mobile escape 1%/3% |
| Campaign Pacing (days) | Claim fabrication 168 (24-500); marriage reviews, noble political reviews and court terms each 84 (24-365); mercenary reviews 420 (24-1680); realm pacification 84 (0-500) |
| Court and instability | Five-day deliberation; Rebellious Intent threshold 100; automatic treason indictments on. Instability presets change only their nine sliders, not pacification. |
| Titles/armies | Minimum two child titles for formation; restricted summons on; personal-friend exception +60 relation |
| Succession | Partition on; primary heir reserves one fief; player legal-heir enforcement and new regencies on |
| Childhood | Custom adulthood on at 16; education 2/5/8/10/13/15 |
| Marriage | Strategic matching and Bellum-only NPC marriages on; acceptance 95 (50-150); new NPC betrothal minimum age 12 (0 to adulthood minus one); new dowries 100% (25-200%); marriage truces 5 years (0 disables, 100 is alliance lifetime) |
| Mercenaries | Limit 10, three officers, starting tier two |
| Relations | Memory system on; duration 1x (0.25x-5x) |
| Intrigue/notices | NPC subterfuge on; notifications Local & Major Events; debug messages off |

Some saved/internal names retain older terminology, such as `EnableDynamicRelationDrift`. Read current code before interpreting them as the retired weekly-drift system.

### Data and Load Order

| File under `ModuleData/` | Purpose |
| --- | --- |
| `bellum_feudal_titles.xml` | Base hierarchy, records, and default styles |
| `bellum_title_styles_*.xml` | Selectable presentation presets |
| `bellum_feudal_titles_patch.xml` | Title/style and new-campaign clientage overrides from loaded modules |
| `bellum_policy_agendas.xml` / `bellum_policy_agendas_patch.xml` | Crown interests and bloc stances |
| `bellum_laws.xml` | Grouped law definitions |
| `succession_config.xml` | Realm/cultural succession defaults |
| `bellum_realm_names.xml` / `bellum_realm_names_patch.xml` | Localizable roots and native-name guards for Realm Identity mode |
| `dynamic_mercenary_names.xml` / `dynamic_mercenary_names_patch.xml` | Cultural/generic name pools and overrides |
| `bellum_concepts.xml` | Native encyclopedia definitions |
| `Languages/EN/strings.xml` | English localization |

Title configuration loads base hierarchy, selected preset, then active-module title patches. Shipped presets include Anglicized, Immersive, and BannerKings-compatible terminology; the latter is a style preset, not a promise of full BannerKings gameplay compatibility. Additional matching files are discovered for MCM. Restart after changing selection.

For a dedicated total-conversion module, set `overhaul_mod="yes"`, `profileId`, and `targetModule` on the `BellumFeudalTitles` root of its `bellum_feudal_titles_patch.xml`. That one module supplies the hierarchy and styles plus `bellum_realm_names.xml`, `succession_config.xml`, and `bellum_hero_names.xml`. Bellum does not read the Calradian hierarchy, MCM style preset, or other modules' title and realm-name patches in this mode. The profile is for new campaigns; unlisted fiefs get generated baronies. Omit the flag or use `overhaul_mod="no"` for an ordinary additive patch. The `--world-profile` test suite uses its own fixtures and needs no separately distributed compatibility module.

For independence without a source title, an exclusive profile can add an `IndependentRealmNaming` child with a localized `nameFormat` containing `{CLAN_NAME}`, `rulerTitle`, and optional `femaleRulerTitle`. If omitted, the profile gets `Realm of {CLAN_NAME}` and `Ruler`, not a Calradian culture-specific name. Independence based on an existing title keeps that title's name and rank.

A profile may declare an already active native war with `<StartingCivilWar crown="realm_id" rebels="rebel_realm_id" leader="rebel_clan_id" type="InstallRuler"/>`. Bellum adopts it on a new campaign before generating crowns, without moving existing clans or issuing an ultimatum. Use exact IDs and leave the rebel realm without a sovereign title definition. Supported types are `InstallRuler` and `Independence`; each realm may occur in only one opening war. A claimant gets a strong claim to the existing Crown.

Use `<StartingIndependentRealm kingdom="realm_id" title="title_id"/>` when a native realm starts already independent at county or duchy rank. Define the source title under its former legal realm, with the native ruling clan as holder and no separate Crown for the breakaway realm. Bellum binds the realm to that title after seeding the legal tree. Its descendants keep their original legal affiliation and follow normal de jure drift. This does not start a war or move any clans or settlements.

An exclusive profile can also use `<StartingClaim clan="clan_id" title="title_id" strength="Strong"/>` (or `settlement="settlement_id"` for a barony) to seed house claims once on a fresh start. Supported strengths are `Weak` and `Strong`. Set `landedHeroNameFormat` on the profile root to override formatting when a hero's title identifies a territory, and `crownHeirHeroNameFormat` on a rank style to format the actual crown heir separately.

Styles scope to kingdom, ruler culture, or holder culture, in that priority order. Temporary realms inherit the parent's style. Realm-wide court/council terminology uses kingdom, ruler culture, then realm culture. `CourtFactions` and `CouncilOffices` blocks customize institutional names, including finance/UI text. In fief-vote dialogue and court reactions, resolve the configured faction name before applying `BC_CourtFactionReferenceFormat`. The English formatter leaves complete institutional names such as Commons League intact; translators can replace the suffix or use just `{FACTION_NAME}`. This does not rename the faction in menus or saves. Realm-name patches can guard against overwriting unrelated map-mod identities.

Extensions use settlement, title, kingdom, culture, and clan IDs. Use structured XML parsing; display-name matching is not a stable API.

### Translating Names and Titles

Bannerlord text uses `{=KEY}Fallback text`. Keep the key when translating its `<string id="KEY" text="..." />` entry in the target language's registered catalog. The inline fallback is used in English and when a translation is unavailable; changing only the fallback does not override an existing translation in another language. New keys must match between their references and catalog entries.

Shipped title presets localize their labels, territorial roots, ranks, and formats. Unchanged Anglicized roots for Vlandia, Sturgia, Battania, and Khuzait reuse vanilla translation keys. Bellum-specific roots use `BC_TitleRoot_*`; terminology and formats use `BC_TitleStyle_*`. Preset and cultural contexts have separate keys so translating one does not change another. Preserve format variables such as `{TITLE_NOUN}`, `{TITLE_NAME}`, `{DISPLAY_TITLE}`, and `{HERO_NAME}`, while changing their order as the language requires.

Village lordship terminology uses optional `lordshipName` and `lordshipFormat` attributes on the existing
`<Rank tier="Barony">`. They follow the parent barony owner's normal rank-style selection (kingdom,
inherited realm style, ruler culture, then holder culture), not the recipient's culture. This works for
vacant lordships as well as grants, and does not introduce a new landed title tier. For example:

```xml
<TitleStyle culture="Vlandia">
  <Rank tier="Barony"
        lordshipName="{=MyMod_Feodum}Feodum"
        lordshipFormat="{=MyMod_FeodumFormat}{TITLE_NOUN} {VILLAGE}" />
</TitleStyle>
```

`{TITLE_NOUN}` is the localized lordship noun; `{VILLAGE}` and `{TITLE_NAME}` both retain the village's
localized name. Anglicized retains `Lordship of Calioc` and `Sir`/`Dame` for every culture. The other
presets use cultural terminology and follow the parent barony's existing connectors and word order:

| Culture | Immersive Lordship | BannerKings Lordship | Immersive Retainer (Male/Female) | BannerKings Retainer (Male/Female) |
| --- | --- | --- | --- | --- |
| Empire (all variants) | Pronoia tōn Calioc | Pronoia Calioc | Pronoiarios / Pronoiarissa | Pronoiarios / Pronoiarissa |
| Vlandia | Feodum Calioc | Calioc Fief | Miles / Militissa | Chevaler / Chevaleresse |
| Battania | Baile na Calioc | Maenor y Calioc | Ridire / Banridire | Marchog / Marchoges |
| Khuzait | Calioc Nutug | Calioc Nutug | Nökör / Nökör | Nökör / Nökör |
| Aserai | Iqta Calioc | Iqta Calioc | Faris / Farisa | Faris / Farisa |
| Sturgia | Pomestie Calioc | Pomestie Calioc | Druzhinnik / Druzhinnitsa | Druzhinnik / Druzhinnitsa |
| Nord | Lén Calioc | Lén Calioc | Hirðmaðr / Hirðkona | Hirðmaðr / Hirðkona |
| Rhodok | Lehen Calioc | Lehen Calioc | Riter / Riterin | Riter / Riterin |

These are cultural game adaptations, not assertions of uniform historical rank or inheritance rules.
Feminine adaptations follow the preset's existing patterns; the grants remain personal and nonhereditary.
Retainer honorifics are configured by `retainerRank` and `femaleRetainerRank` on sovereign ranks and
apply only to adult retainers holding lordships, never replacing the noble family's own honorifics.
All entries are editable and keyed separately for translation. The same noun labels the hierarchy's Tier field,
and the shared name formatter supplies hierarchy nodes, encyclopedia entries, grant-selection lists,
income labels and title-acquisition notices. Dialogues, grant/revoke confirmations and specific-estate
tooltips also use the full cultural name, including its connectors and word order. General text that
does not identify a particular estate uses neutral terms such as "village grant" or "endowment";
grant/revoke menu headings use the cultural noun with the usual localized Lordship fallback.
Partial patch attributes merge independently without erasing other rank values. When both attributes
are absent, the original localized `Lordship of {VILLAGE}` remains the fallback; supplying only a noun
uses `{TITLE_NOUN} of {VILLAGE}`. No grants, ownership, honorifics, save data or API IDs change.

On a successful vassalage oath, the ruler's joining gift is chosen uniformly from up to three of the
lowest effective-income eligible vacant villages. Income accounts for contested legal ownership;
nonpositive-income estates, existing grants and baronies awaiting allocation are excluded. The choice
is made once when the oath completes, not during dialogue previews or duplicate callbacks. A single
eligible vacancy is granted directly; no vacancy means no gift. Existing grants are not rerolled.

The active **Realm Name Display** mode determines which configuration supplies the name:

- **Native:** the game's or conversion module's kingdom name and translation.
- **Realm Identity:** `bellum_realm_names.xml` and its patches, unless the campaign has a remembered identity or player realm rename. The optional `nativeName` guard compares the translated native name. Keep it unchanged when replacing only `root`; omit it only when an unconditional identity override is intended.
- **Sovereign Title:** the hierarchy title's root, including the selected title preset and `bellum_feudal_titles_patch.xml` overrides. Editing `bellum_realm_names.xml` does not affect this mode. Player title renames remain authoritative.

For a custom localized Crown root in Sovereign Title mode, a title patch can contain:

```xml
<BellumFeudalTitles>
  <TitleName id="bc_title_kingdom_vlandia" name="{=MyMod_Vlandia}My Vlandia" />
</BellumFeudalTitles>
```

Register `<string id="MyMod_Vlandia" text="..." />` in the translation module's language catalog. Use a realm-name patch with `root="{=MyMod_Vlandia}My Vlandia"` instead for Realm Identity mode; its realm ID is `vlandia`, not the title ID or localization key.

Title/style patches apply after the base hierarchy and selected preset, in active module order; later patches win. Bellum's own patch participates at its normal load position. Disabled modules' patches are ignored, and active modules outside the game's `Modules` directory are supported. This patch order is separate from preset discovery in MCM.

Restart after editing configuration XML or translation catalogs. Displayed `TextObject` names and the realm-name cache respond to normal in-game language changes, but configuration files are not live-reloaded. `Tests/LocalizationCatalog.Tests.ps1` checks that all nonempty visible text in shipped presets has a key and that Bellum catalog fallbacks and variables agree; `--realm-names` also exercises real preset loading, translations, override order, and rename protections.

## Persistence and Recovery

[BellumCivileSaveDefiner.cs](BellumCivileSaveDefiner.cs) reserves base ID **8456123**. Behaviors serialize through `SyncData`; records and nested containers need explicit registration.

Saved families include court affiliations/agendas, council state, titles/claims/drift, village grants and indentures, conflict membership and postwar grace, war score/custody, treaties/payments/pacts/clients, threat and activation receipts, delayed decisions, laws/elections/accessions, heirs/regencies, estate/union journals, betrothal escrow and marriage prospects, asylum visits, mercenary history, and relation memories/migrations.

- Keep type, enum, and field identities stable; never reuse retired IDs. Class and enum registrations share one numeric namespace per definer. A collision can stop the game before the main menu. Run `--integration` to exercise all Bellum class and enum registrations together before packaging.
- Register new records and required nested containers. Compilation does not prove serialization.
- Make migration idempotent and tolerant of partially initialized state. Rebuild transient indexes from saved authority.
- Preserve healthy heirs and legal ownership. Cache expiry is not permission to reroll succession or reseed rights.
- Record intent before irreversible native actions and completion after verification. Recover partial results rather than blindly retrying.
- Distinguish invalidation from defeat, neglect, or a broken promise.
- Test fresh and supported upgraded saves. Back up campaigns before migration tests; backward loading into older versions is not guaranteed.

Union and Crown-partition journals are especially sensitive: native clan moves, kingdom creation/destruction, diplomacy, and estate delivery can emit further campaign events. Read the complete sequence and reconciliation helpers before adding a mutation.

## Optional Integrations

### Supported Mod API

`BellumCivile.BellumIntegration` exposes the supported integration surface (`ApiVersion = 1`).
It has no dependency on a particular companion mod. Call it on the **active campaign thread**, including
when applying an asynchronously generated chat result. Calls without a campaign or from another thread
throw `InvalidOperationException`; do not interpret that as permission to run a competing system.
Optional integrations can discover this type and its methods by reflection and remain disabled when absent.
Additive API extensions keep version 1; probe for the particular method/event when supporting older Bellum builds.

| API | Contract |
| --- | --- |
| `HasActiveRoyalOrders(Army army)` | Whether an order from the ruler or Marshal is active, including assembly and resupply. Royal orders currently defer to BannerlordMilitaryAIOverhaul when loaded. |
| `CanSummonArmyParty(MobileParty leaderParty, MobileParty candidateParty)` | Bellum's political permission for two distinct parties with different leaders in the same active realm. Uses the actual caller, including the player-only personal friendship exception. |
| `GetArmySummonsRefusalReason(leaderParty, candidateParty)` | Same check. Returns null if allowed, otherwise a stable code: `InvalidParties`, `DifferentRealms`, `NotLegalVassal`, `SouredRelations`, `RebelliousFaction`, or `Refused` for an unknown refusal. |
| `HasRealmArmyCommand(Clan clan)` | Ruling house or a Marshal able to serve. Does not override individual refusals. |
| `IsRealmMarshal(Clan clan)` | Holds the office, even during captivity. |
| `IsTemporaryWarRealm(Kingdom realm)` | Active rebel or private-war side exempt from ordinary summons restrictions. |
| `ManagesRelationPair(first, second)` | Includes the enabled setting and Bellum's hero-pair eligibility. Temporary relation-patch suppression does not surrender ownership. |
| `GetHostageStatus(hero)` | Returns a copied status, or null when no relevant reservation/captivity remains. Distinguishes reserved, active peace pledge, awaiting disposition and ordinary retained prisoner; also exposes expiry, agreement validity, protection and actual treaty custody. |
| `IsPlayerNominalFief(village)`, `GetPlayerNominalFiefIds()` | Read-only queries for the active player character's valid personal village lordship. Returns a boolean or a copied zero-or-one village StringId list, excluding native holdings and grants to other household members. |
| `Settlement GetLordshipVillage(Hero hero)` | The hero's active personal lordship, including vassal and marriage grants. Returns null for no grant. Owning the parent castle or town does not count. |
| `bool HasMarriageSettlement(Hero hero)` | True only for an active lifetime marriage grant to this hero, not a betrothal promise or an ordinary lordship. |
| `GetCourtAgendas(realm)` | Copies current/retained agendas with persistent IDs, objective kind/target/action, enact/repeal direction, state and dates. Session dates are scheduling data, not record identity. |
| `GetClaimFeuds(realm)`, `ClaimFeudPetitionReady` | Read active private disputes and receive newly queued petitions before normal judgment. |
| `CanJudgeClaimFeud`, `TryJudgeClaimFeud` | Validate a court hearing and deliver the current ruler's verdict through Bellum's ordinary petition rules. |
| `GetPendingVotes(realm)` | Read-only snapshots of open expulsion, fief allocation and council appointment votes, covering deliberation and unresolved ballots. Includes stable IDs, subjects, proposers and current candidate houses. |
| `CouncilAppointmentDecided`, `GetRecentCouncilAppointments()` | Verified council ballot results, delivered on a later campaign tick and retained in saved recent history. Includes incumbent confirmations. |
| `TryPledgePolicyVote`, `TryPledgeExpulsionVote`, `TryPledgeFiefVote`, `TryPledgeCouncilVote` | Validate a pending Bellum ballot, eligible choice and influence reservation before calling the existing setters. Return false with a localized reason when unavailable; existing promises are not overwritten. |
| `CanBeginElectionPersuasion`, `TryBeginElectionPersuasion`, `CompleteElectionPersuasion` | Share native dialogue's relation requirement and once-per-speaker/realm court-term attempt limit. The returned attempt binds completion to the original election and term. |
| `IsIllegitimate`, `MarkIllegitimate`, `Legitimize` | Explicit, saved, idempotent legitimacy support for companion mods. No hero is marked automatically. |
| `PartitionCompleted`, `GetRecentPartitions()` | Committed inheritance notifications and a saved recent history, described below. |

For army planners, filter each leader's roster before estimating strength and check again before
summoning. For example: `if (!BellumIntegration.CanSummonArmyParty(leader, candidate)) continue;`
Do not require realm command: ordinary peers can call their own parties and eligible vassals.
Check native availability, distance, food and affordability separately. Use the active army model
for influence costs. These queries do not initialize a missing council, issue orders or spend influence.
Run the harness with `--army-api`. Load another army model **before** Bellum for automatic wrapping.
A later replacement must delegate to Bellum itself. An AI that bypasses the native army model must still
consult the summons API. Do not use mood as a substitute for permission.

**Campaign AI reads.** All calls below are public static members of `BellumIntegration`. Arguments are
`Kingdom` for realm/enemy/side and `Clan` for clan. Settlement lists are read-only snapshots of game
objects. Read on the campaign thread once per relevant conflict/side or clan, not once per party.

| Call | Result |
| --- | --- |
| `GetWarAimType(realm, enemy)` | `string` from the perspective of the first realm; null if no active Bellum war. See codes below. |
| `GetWarAimTargets(realm, enemy)` | `IReadOnlyList<Settlement>` of strategic objectives. May include already occupied holdings to defend. Empty for nonterritorial aims, missing records or no valid targets. |
| `GetWarScore(realm, enemy)` | `float?`. Positive favors the first realm; zero is tied, null means no active record. |
| `IsPeacePending(realm, enemy)` | `bool`. Parley, pending white peace offer, queued terminal settlement or resolution in progress. Not a prediction of acceptance. |
| `GetRaidedVillages(realm, enemy)` | `IReadOnlyList<Settlement>` already credited to the first side in this war, even if the villages recovered. |
| `GetSuzerain(client)` | Current overlord (`Kingdom`) of a client kingdom. Null for independent realms, missing or eliminated parties, and temporary realms. |
| `GetParentRealm(side)` | `Kingdom` of the Crown opposed by rebels or liege of either feuding house. Null for ordinary realms, including clients. |
| `GetFeudTargets(side)` | `IReadOnlyList<Settlement>` under the disputed de facto title. Pass the temporary kingdom, not its parent. |
| `ControlsFeudTargets(side)` | `bool?`: true if this side controls the objective, false if its opponent does, null for neither or no active private war. Higher titles count immediate de facto child titles, not the number of forts. |
| `GetCourtMood(clan)` | `float?` from -100 to +100 for the house's court faction, including accommodation. Null for unaffiliated houses. Not personal loyalty. |
| `GetWarWill(clan)` | `float` from 0 to 100. Raw war will, not offensive willingness. A new house reads the configured starting value without writing a record. |
| `GetRealmHeir(realm)` | `Hero` recorded for the reigning house or null. Never starts a succession calculation. |
| `GetClaimedSettlements(clan)` | `IReadOnlyList<Settlement>` covered by active claims, expanding higher titles through de jure baronies and removing duplicates. |

War queries use the exact pair supplied. For a client fighting alongside its overlord, resolve
`GetSuzerain(realm) ?? realm` on **both** sides. If the two resulting kingdoms are at war with
each other, use that pair for `GetWarAimType`, `GetWarAimTargets` and `IsPeacePending`.
Otherwise keep the original pair. Recheck before committing to a siege or raid, not for every party.

Foreign aims use the recorded declaration, not a new vote or a randomly selected Marshal quest.
`HolySiteRecovery`, `WarAgainstHeresy` and `ReligiousEnmity` identify the declared religious cause.
They return at most one fort, and no target if the relevant faith no longer has a site there, a third
party controls it or no site was named. The defending side still reads `Defend`.
`Reclaim`, `CulturalUnification`, `Conquest` and `Frontier` designate forts. `Plunder` includes the
regional seat and its bound villages. `Defend` lists original holdings occupied or besieged by this enemy.
`Liberation` and `RestoreClientage` identify the former client's original holdings. `Battle` and
`PunitiveExpedition` do not designate land. Internal aims are `ClaimFeud`, `Independence` (original
rebel holdings), `CrownTitleClaim` (disputed territory), `InstallRuler`, `Abdication` or `CivilWar`
(unclassified). Check current ownership and diplomacy before acting: a target is not authorization to attack.
Territorial snapshots are session-only, shared across planners and invalidated by changes of ownership,
allegiance, peace, the declaration or the relevant title hierarchy. Siege status is checked on each read.

**Retainer households.** Query `BellumIntegration` on the campaign thread after session setup. Pass an adult retainer in a supported player or NPC clan, or either free adult in a household tracked by Bellum. Roster calls return fresh `Hero[]` snapshots, empty for invalid heads. Recheck after changes in age, marriage or employment. These reads neither reserve nor transfer anyone.

| Query | Meaning |
| --- | --- |
| `GetRetainerHousehold(hero)` | The adult, a spouse serving the same clan and their minor dependents. |
| `IsCompanionLoyaltyEnabled()` | Bellum currently manages player companion grievances and departures. Check the setting at runtime. |
| `IsPlayerRehireBlocked(hero)` | This former retainer is still within the player's waiting period. Check both adults. |
| `GetRetainerHouseholdAdults(hero)` | The adult and any qualifying spouse, including the caller's subject first. |
| `GetRetainerDependents(hero)` | Both adults' minor children in the same service, including stepchildren, without duplicates. |
| `HasHouseholdIndenture(hero)` | Either adult has a live indenture. `HasActiveIndenture(hero)` checks only that hero. |
| `CanLeaveService(hero)` | The registry is ready, neither adult is bound and all movers pass the current departure checks. This does not perform any required handover of duties. |
| `IsPendingHouseholdDeparture(hero)` | A player loyalty negotiation or departure is pending, or a released household is waiting to reunite. Defer hiring either adult while true. Check separately from physical availability. |

The lordship queries are available by reflection on `BellumCivile.BellumIntegration, BellumCivile`.
`GetPlayerNominalFiefIds()` is public, static and parameterless, returning `IReadOnlyList<string>`.
Query after campaign setup finishes (a normal campaign tick is safe), not during deserialization or
`OnSessionLaunched`: lordships rebuild their indexes in `OnAfterSessionLaunched`. Until that registry
is ready, or when no valid personal grant exists, results are false/empty. Null inputs and non-village
settlements are not nominal fiefs. As with the rest of the API, calls require the active campaign thread.
Re-query after every load and as campaign state changes; returned lists are snapshots, not live collections.
The queries do not award grants, prune records, rebuild indexes or change ownership. They do not depend
on grant events firing during load, and this extension adds no grant/revoke events or new save data.

A personal grant ceases to qualify when returned/revoked, its recipient dies or leaves their clan, the
granting house loses the parent barony, or the two houses cease to share a realm. Shared transfers into
the same rebellion and changes of monarch alone preserve it; private-feud shells resolve to their parent
realm. During an incomplete protected realm transfer, a currently invalid grant is excluded even if
Bellum retains its record pending completion. The grant can qualify again if both houses arrive together.
These queries never include villages merely attached to a player-owned castle/town or lordships held by
the player's relatives/retainers. Settlement.OwnerClan, Hero.OwnedSettlements and clan holdings remain
native: local greetings and banner image bindings are adapted separately, and village tax revenue is
redirected through clan finance. A village raid alone does not revoke a grant.

**Private claim hearings.** [GetClaimFeuds](BellumIntegrationClaimFeuds.cs) lists active private feuds by
parent kingdom, not unpressed claims or rebellions against the Crown. Each `ClaimFeudSnapshot` includes
the realm and ruler, claimant and holder clans and leaders, title ID and localized name, claim strength,
stage, intensity, judgment and `CanJudge`. The copied supporter lists exclude principals and projected
support. Native object references remain live. Use the snapshot's opaque `Id`, not the title or hero
pair: it survives save/load but changes if the same feud starts again.

Subscribe to `BellumIntegration.ClaimFeudPetitionReady` (`Action<ClaimFeudSnapshot>`) each campaign.
It fires when an NPC claimant queues a petition at 100% intensity. It does not reserve the hearing.
If nobody answers before the next daily evaluation, Bellum proceeds with the normal ruler inquiry
or AI judgment. A queued/open Bellum inquiry blocks late answers. After **Decide Later**, an eligible
petition can be found again via `GetClaimFeuds`. Loading a save does not replay the event. The player's
own choice to petition early or abandon a feud is never delegated.

```csharp
// Check before opening a hearing, then submit the ruler's actual choice on the campaign thread.
if (!BellumIntegration.CanJudgeClaimFeud(petition.Ruler, petition.Id, out var reason)) return;
if (!BellumIntegration.TryJudgeClaimFeud(petition.Ruler, petition.Id, verdict, out reason)) return;
// Only now report that the ruler has ruled. The losing house may still defy the judgment.
```

Use `ClaimFeudVerdict.UpholdClaimant`, `UpholdHolder` or `Abstain`. A successful ruling consumes the
petition without a second judgment popup. Bellum owns compliance, player responses, title changes,
relation memories and any resulting private war. Do not award the same relations again. Royal Peace
is a separate Crown action. Both calls return a localized reason on refusal.

The influence pledge methods record an already negotiated agreement; the caller owns persuasion, payment
and dialogue. Invoke the checked setter **before** taking payment and honor its return value. Policy
`support` means support enforcing the proposed decision, including a proposed repeal; expulsion's
`expel` means support expelling the target. Fief/council promises name a clan. Eligibility or actual
influence can still change before voting; a promise cannot guarantee a future shortlist or funds.
The older public setters remain available, but bypass these additional integration checks.

`GetPendingVotes` returns an empty list for a null or eliminated realm. Each `PendingVoteSnapshot`
has `Id`, `Kind`, `Stage`, `Realm`, `Proposer`, and the relevant `TargetClan`, `Settlement` or nullable
`Office`. `ScheduledDay` is the planned campaign day during deliberation, not a guaranteed deadline;
it is null once the ballot is open. `EligibleCandidates` copies the currently eligible fief/council
houses. `LeadingNominees` copies up to three recorded nomination leaders during deliberation, or
the stored council shortlist at ballot stage, filtered against current eligibility. Expulsions have
empty candidate lists. These lists are provisional: they do not promise the final three candidates.
Polling never opens an election, refreshes nominations, initializes council offices or commits support.
Snapshots copy scalar data and collections; their native hero/clan/realm objects remain live game references.

Vote IDs survive deliberation-to-ballot handoff and save/load; later proposals for the same subject
receive different IDs. Old pending queues and unresolved ballots receive IDs when loaded, durable
after the next save. Canceled/completed votes disappear from this query. Announced agendas without
a queued vote, first-refusal choices, preliminary redistribution votes, policy votes and Crown
elections are outside its scope. A listed pending vote does **not** guarantee that new promises can
still be accepted: always use the corresponding `TryPledge*` method and honor its result.

Subscribe to `CouncilAppointmentDecided` each campaign session. Its `CouncilAppointmentResultSnapshot`
contains `VoteId` (matching the pending snapshot's `Id`), `Realm`, `Office`, `Winner`, `WinnerLeader`
(captured at resolution), `PreviousHolder` (immediately before appointment), `IncumbentRetained`,
and `CompletedDay`. Only successfully applied council ballots produce results; failed appointments,
withdrawals and direct/startup appointments do not. This reports the outcome, not how each lord voted
or whether a particular promise was honored. Delivery is outside ballot execution, on the campaign
thread, and subscriber exceptions are isolated. The latest **100** delivered results are retained;
undelivered results are also saved until dispatch. Read `GetRecentCouncilAppointments()` on session
launch and deduplicate by `VoteId` in your own campaign-scoped history. Dispatched events are not
replayed after loading, and pre-update completed appointments are not reconstructed.

For a crown-election chat appeal, checking availability does not spend an attempt. Call `TryBegin...`
when the player actually makes the appeal, then report its result:

```csharp
if (BellumIntegration.TryBeginElectionPersuasion(realm, lord, candidate, out var attempt, out var reason))
{
    // Return to the campaign thread after any external conversation processing.
    bool pledged = BellumIntegration.CompleteElectionPersuasion(attempt, persuasionSucceeded);
}
```

Unsuccessful or abandoned appeals consume the same saved allowance as Bellum's first dialogue argument.
Attempt objects are session-only: do not serialize them, reuse them, or complete them after reloading.
A changed mandate, expired term, existing promise or closed election prevents completion. This API
does not spend influence or pay a bribe; standing crown elections and influence ballots are separate.

Illegitimacy excludes the marked person from future hereditary Crown/clan succession, partition
inheritance and blood-based claims through either parent. Descendants are assessed independently;
elective Crown candidacy remains separate. Existing rulers, property, wards and recorded estate
allocations are not confiscated or rewritten. Legitimation restores future eligibility and any
otherwise-valid suspended blood claims. Heir/claim displays refresh when the marker changes.
The native parent-child graph is untouched: companion mods must retain biological-parentage records
separately. No additional mercenary-departure bonus is applied.

Subscribe to `PartitionCompleted` each campaign session. Notifications describe completed ordinary,
Crown and cross-clan partitions involving multiple recipient houses, with deceased, origin house/realm
and recipient snapshots. Callbacks run on a subsequent campaign tick, outside inheritance execution;
one failing subscriber does not interrupt settlement or other subscribers. The latest **100** results
are retained after delivery. Read `GetRecentPartitions()` on session launch and deduplicate by `Id`
against the bridge's own campaign-scoped history. Events already dispatched are not replayed after
loading; queued, undispatched events are retained. Pre-update completed estates are not reconstructed.

Agenda snapshots likewise retain the scheduler's existing lifetime, not a permanent archive. Resolved
agendas generally disappear at the next term; reaction entries last until `ResultVisibleUntilDay`,
and ongoing proceedings can last longer. Persist external narrative history independently. New IDs
are backfilled for surviving old-save agendas and become durable when that campaign is saved.

### Personalities and Faith

[PoliticalPersonality.cs](PoliticalPersonality.cs) shares the base tribunal rolls, succession contributions, ordinary rebellion threshold and common lobbying arithmetic. Preserve the separate rules for treason, active rebellion readiness, royal heirs and each motion's rounding. Do not change vanilla trait levels, write XP or roll a second time when adding an optional preference.

[PoliticalContextBehavior](Behaviors/PoliticalContextBehavior.cs) binds loaded public APIs automatically at session launch, independently of the world profile. It refreshes readiness after launch and hourly, and detaches listeners at campaign end. No optional mod is required. MCM **Compatibility** (before Debugging) is informational. [CompatibilityReport](CompatibilityReport.cs) distinguishes loaded modules from live integrations; the [group filter](Patches/CompatibilityGroupPatch.cs) only filters Bellum's compatibility buttons, never settings or presets. If the MCM UI changes, the unfiltered Details buttons can still check status. The first supported religion provider is Faiths of Calradia. Coordinate provider selection before adding another; never mix their faith IDs.

The Lives of Calradia collection (`CalradiaCollection` 0.1.6) supplies the same APIs as the standalone mods below. Detect each loaded provider independently, not the collection ID: its launcher can omit either DLL. For the integration harness, point `BELLUM_TEST_TRAITS_DLL` and/or `BELLUM_TEST_FAITHS_DLL` at the bundled assemblies and run `--player-court-affiliation`.

- **Traits of Calradia** (checked against 1.0.189, API 26): read `View` into a [political profile](PoliticalTraits.cs) on demand, once per hero per game day unless `Changed` invalidates it. Use the real profile for decisions. Only presentation checks `IsKnown`: undiscovered tendencies share a single unnamed contribution in court, rebellion, feud and relationship breakdowns. Never substitute a false public reputation for the AI's actual traits. `RegisterEffects` supplies localized political and companion effects for the trait encyclopedia. In-person negotiations call `Together` with one shared occasion (`bellum:court`); opening a screen, hovering or simulating a vote must not teach the player traits. The provider owns discovery and repeat limits.
- **Faiths of Calradia** (checked against 1.0.166, API 15): Relationship Memory includes one foundation term, shared faith +10, communion +5, other faith -5 or explicit hostility -10. Unknown identities contribute nothing. Conversions invalidate affected foundations. Silent changes are checked in rotation, at most 12 cached hero IDs per campaign hour. Recheck previously hostile faith pairs daily: recognizing a heresy may change relations without changing anyone's faith.

The following preferences use that daily profile. No provider means zero adjustment. Faith comparisons additionally require known identities from a live religion provider.

| Decision | Trait rules |
| --- | --- |
| Lobbying | Stubborn/Fickle change openness by -5/+5 only when asking a lord to switch sides in a fief, policy, expulsion, election, mandate or client vote. For an honorable council voter, the relation floor for a different nominee becomes 35/25 instead of 30. Do not change prices, native persuasion or existing pledges. |
| Succession and claims | Ambitious/Content affect new claims and contribute -10/+10 to hereditary loyalty and acceptance of electoral defeat, inside the shared +/-25 personality limit. The election freezes this term in `ElectiveContestCandidate` field 27. Before war, an ambitious strong claimant can turn down a weaker rival unless kin or a recognized supporter; Content adds 10 to the score for joining an eligible claimant plot. |
| Claim feuds | Vengeful/Forgiving require relations below -30 or an active personal memory of losing close family to the opponent. Apply once: +8/-8 to starting a feud, +10%/-10% to claimant pressure before the existing cap, -0.10/+0.10 to the injured side's defiance threshold. Tribunal confiscation still requires personal bereavement, not just bad relations. |
| Exile | Steadfast/Turncoat affect revolt intent and refuge. Preference changes by -15/+15 for an enemy of the former realm and +10/-5 for returning home. Admission changes by +5/-10. Return bans, cooling periods and the -60 hostility cutoff still apply. |
| Foreign votes | Raider/Peaceable affect eligible Marshal goals and add +5/-5 to war support, reversed for peace. Zealous opposes war with the same faith (-5) or communion (-3) and favors it against hostile faiths (+5). Pilgrim opposes war with either kindred faith (-3). Cap personal and Tradition faith together at +/-8 before culture. Ordinary parley votes use only the personal terms. No new daily enthusiasm adjustment, internal wars, client wars or forced settlements. |
| Matches | Ambitious/Content add +0.20/-0.20 inside the existing 0.75-1.60 incoming claim multiplier. Zealous heads value a prospective spouse's shared faith (+5) or explicit hostility (-10) in family marriages and betrothals. Use existing acceptance scoring, not a separate veto, dowry modifier or betrothal title scan. |
| Council | Diligent/Lazy add +3/-3 to initial selection and appointment merit. Professional Commander favors Marshal, Sociable Chancellor, the highest governor grade Seneschal, Manipulator Spymaster and Scholar the ordinary advisors. A qualified Chaplain uses the best of matching preacher or Zealous (+5) and Pilgrim (+3) instead of Scholar. Preacher status does not override devotion, faith or excommunication checks. Cap the trait adjustment at +/-8; never add it to competence or count it again in voter support. |
| Court and diplomacy | Pacifist favors Liberty (+5), prisoner exchanges and royal peace. Bellicose favors Glory (+5) and punitive expeditions. Civilized/Wild favor Nobility/Liberty (+3). Do not duplicate Traits' own general war vote or war will modifiers. Gentle/Violent shift the balance between mercy and punishment in exchanges, expeditions, royal peace, feud resistance and tribunals. Fixed tribunal outcomes remain fixed. |
| Ambition and patronage | Restless adds 3 to claim interest and 0.05 to the departure factor. A Jealous NPC vassal with relations at or below -40 toward the beneficiary of a royal title grant or council appointment resents the ruler (-3 for 30 days, not cumulative). Requires Relationship Memory. |
| Other decisions | Adventurous/Homebody affect mercenary departure, Paranoid/Trusting discovery, and Manipulator sponsorship. |

The optional [Faiths allegiance patch](Patches/FaithRealmTracking.cs) normalizes Bellum's temporary realm component in `Faiths.HeroFaiths.Where(Hero)`. A rebel or feud transfer should not trigger a conversion roll; genuine independence and changes of house still register. In `Heresies.Recognise`, exclude temporary realms from the capital predicate only, preserving Faiths' town-count route. Skip unknown method shapes.

[Sacred places](SacredPlaces.cs) cache each settlement's faith IDs until a site change or the daily refresh. In the war revamp, score only otherwise eligible foreign targets. Skip liberation and temporary kingdoms. A different religion alone adds nothing. The sponsor's strongest grouped motive supplies the vote and declaration, not a tally of voters. Do not add another religious multiplier to the vote or war will.

- Recovery: take the strongest single sanctuary (+5 personal, +3 if devout, +5 if Zealous, +5 if sacred to the lord's Tradition faction; cap 15). A keeper of any faith sharing the site is not an outsider.
- Direct heresy: the enemy ruler's faith must both descend from the sponsor's and still be at odds with it (+5, plus 5 each for devout, Zealous and matching Tradition). Otherwise explicit hostility gives +3, plus 3, 5 and 4 respectively. Never score both. Cap the combined increase with recovery at 25, preserving individual weights for the public justification.
- Keep the settlement ID and faith ID in `ActiveForeignWarRecord` fields 15 and 16. Never retarget a declared war on conversion or recognition. Resolve ties between eligible sites by settlement ID. A conflict without a suitable enemy sanctuary uses the normal field campaign fallback.

[Marshal sanctuary orders](Behaviors/MarshalSanctuary.cs) require the realm to hold the fort at the pre-treaty snapshot. Recoveries and places already held at appointment never require a past decision. For an enemy sanctuary, the ruler's personality can call for protection, plunder or desecration. Only require a decision when Faiths exposes `HolyTaking.Taken`; never use the vanilla siege aftermath as its substitute. A fellow worshipper leaves the site intact without a prompt. A sack order also accepts desecration, but the reverse is not true. Only personal disobedience fails the order. Allow a day for a deferred player decision. Revise orders if another lord disobeys, or if the target becomes unavailable; withdraw without blame if peace intervenes first. Quest fields 32-34 retain the faith, order and pending deadline. For this goal only, the existing credit field stores `SanctuaryDeed`.

Tradition remembers restoration (+10 for 60 days), respect (+5 for 30), plunder (-10 for 60) and desecration (-20 for 84). Only the strongest active response of each sign counts. Faction fields 52-55 store expiry days; a change of faction faith clears them. Use siege transfers for recoveries and Faiths' own ruler decisions for the other outcomes, not an extra personal relation change.

The Chaplain requires `Devotion`, `AddDevotion` and successful `RegisterPull`/`UnregisterPull` integration; older read-only providers retain the Second Advisor. [A Question of Conscience](Behaviors/CouncilConscience.cs) can replace one in three successful petition rolls during preparation of **Spread the Faith** for a player ruler. Check at most 12 houses from a random starting point, falling back to ordinary petitions if none qualifies. The guest and both faiths persist with the incident. Recheck the commission and guest before acting. Only Faiths can convert the guest, enforce vetoes and set cooldowns. Declining leaves the commission unchanged. Religious dialogue uses the speaker's `Invocation` when available and neutral wording otherwise.

Test with `--political-personality`, `--council-captivity`, `--war-target-performance` and `--player-court-affiliation`. Set `BELLUM_TEST_FAITHS_DLL` and/or `BELLUM_TEST_TRAITS_DLL` to the provider assemblies for optional binding and patch tests. During preparation, `civilwars.trigger_council_incident chaplain_conscience` bypasses the random roll but still requires an eligible guest.

[Tradition](TraditionCourt.cs) is a court faction (type 9), never a reuse of retired Royalists (4). `CourtFactionRoster.Types` is the standard training baseline; `KnownTypes` also accepts Tradition for XML, display and save classification. Optional faction names use the `tradition` attribute alongside `liberty`. FactionObject fields 47 and 48 store the current faith and provider keys, not third-party objects. Fields 39-46 belong to the Crown claim partial class. Without a ready religion provider, Tradition is hidden. Removal or sustained inactivity retires the bloc and its unfiled business, not a filed ballot or an armed coalition. Retiring a favored bloc ends its effects but does not refund the Crown's choice for the term.

The founding house sets the faction's faith. Other eligible houses with a known faith can join regardless of the ruler's or faction's faith. At term opening, before affiliation and leadership review, a different faith needs at least two houses and a strict majority of all eligible member houses. Count each house once by its leader; missing faith data counts toward the denominator only. Conversions and successions do not remove members. NPCs use ordinary term switching thresholds; the player chooses whether to stay. The faction panel shows the current faith. NPC rulers consider favoring Tradition only if they share it.

[TraditionRules](TraditionRules.cs) scores Honor, Mercy, Calculating, devotion and optional observance. Standing adds two points per legal rank up to four, one for local culture and a small faith preference toward the existing faction (or the ruler before founding). Standard social ties apply; no separate training bonus. Tradition backs Crown laws at nonnegative mood and has no flat centralization or land concentration penalty. Paired mood conditions compare the ruler's faith with the faction's, piety within that faith, culture against the realm, and internal peace. Both Nobility and Tradition check the realm's own active civil and private wars, not foreign campaigns against rebel kingdoms. Tradition can pursue laws, appointments and peace, favors legal claims in grants and legitimacy in elections, and weighs faith and culture in ordinary foreign votes and War Enthusiasm.

Run the engine harness with `--political-personality` for formula parity, adapter lifecycle and cache tests. For campaign checks, compare neither mod, each separately and both. Check the same pair before and after conversion, after reloading, and after returning to the main menu and starting another campaign. Verify that the old bonus disappears and the fee in a negotiated interfaith marriage still matches the barter. The external mod can independently patch the main hero's marriage price even when its NPC marriage adjustments are off.

### Diplomacy

Diplomacy is optional and should load above Bellum. In **Civil Wars**, disable **Enable Secret Plots** (Diplomacy 1.5.8+) and set the daily chances to start a rebel faction, join one and start a civil war to **0%**. These checks apply in both modes. Secret Plots uses Diplomacy's own factions, not Bellum's. Its announcement is a separate setting, not a feature switch. The Claim the Throne demand uses the same creation, joining and rebellion actions already guarded by [DiplomacyRuntimeCompatibilityPatches](Patches/DiplomacyRuntimeCompatibilityPatches.cs).

**Revamp off:** supported native and Diplomacy proposal buttons remain available, and non-overlapping Diplomacy systems can operate. **Revamp on:** Bellum owns overlapping war/peace and pact systems and hides the external action rows behind its own **Diplomatic Action** picker. In Diplomacy turn off **Enable War Exhaustion** (restart required), **Enable Fief Repatriation**, **Enable Player Kingdom Diplomacy Control**, and **Delay Fiefless Kingdom Elimination**. Set **Minimum War Duration in Days**, **Declare War Cooldown in Days**, and **Non-Aggression Pact Duration in Days** to 0, and **Non-Aggression Pact Tendency** to -100.

[DiplomacyCompatibilityBehavior](Behaviors/DiplomacyCompatibilityBehavior.cs) reads the settings once per campaign load after any startup inquiry closes. Diplomacy's own introduction can switch Secret Plots off before this check. Skip missing properties on older builds. Bellum reports conflicts without writing to Diplomacy's configuration. Verify the reflected settings and action names against each supported release.

### Mercenary Contracts

Civil-war settlement ends temporary-realm mercenary contracts before completing the war tracker, removing the faction, or applying judgments. Blocked departures retain a saved outcome for daily retry; the affected clans remain mercenaries and occupied rebel shells are not destroyed. Existing saves initialize the new pending-outcome list empty.

For Happy's Improved Mercenaries (`LongerMercenaryContracts`), `ModIntegrationHelper.ExecuteWithMercenarySettlementExit` temporarily enables its deliberate-exit flag around the native departure action, then restores the previous value. Normal departure callbacks retain control of influence payouts and contract cleanup. Bellum does not clear contract data in advance, call the penalized walk-away action, or change ordinary contract enforcement. Unknown departure blockers defer settlement instead of crashing.

`--civil-war-mercenaries` tests blocked departures, initial outcomes, recovery and save-data persistence. Add `--mercenary-mod="path/to/LongerMercenaryContracts.dll"` to check the optional adapter against an installed DLL. `--civil-war-settlement` also runs adjacent peace, war-score and civil-war continuation checks. These harness tests use native-action doubles; campaign save/load and mod-stack retesting remain necessary.

### Relations, Economy, and Banners

True Noble Opinion integration retains hero-pair identity, including regular members/family. Verify displayed values, events, and save/load with and without it.

HAP uses external requisition for Stockpile Provisions instead of direct food creation: up to 2% of eligible market food, subject to HAP capacity/supply. Bellum pays administration; HAP owns the food tooltip. Construction retains Bellum's modifier. See `CouncilAssignmentHapIntegration.cs`, `CouncilAssignmentRuntimePatches.cs`, and `BellumCouncilAssignmentModels.cs`.

`LordshipHapIncome.cs` scopes village accounting to a detected HAP settlement-income patch, retaining HAP's tax handling without crediting the same village twice. Realistic Battle Mod (RBM) can skim party gold inside its campaign prefix, so Bellum's narrow qualifying-retainer exemption runs before that prefix; a postfix could not undo the deduction safely. Routine noncombat caravan removal must not count as a Marshal protection failure; actual attacks still count. Check both finance previews/withdrawals and caravan incident attribution when changing either integration.

`KingdomVisualHelper` keeps two banner paths. Without an active POC policy or applicable Banner Color Persistence protection, native synchronization applies kingdom colors to clan banners, including on load. Multiple layers, mixed color fields and off-kingdom colors also occur in raw vanilla banners; they are not sufficient reasons to preserve artwork unless a custom-banner policy is active. Vanilla cadets receive generated sigils, and breakaway realms use their own uniform palette.

Within the custom-banner path, layered artwork, mixed colors, non-kingdom palettes and explicitly configured POC house banners are preserved. Custom cadet banners copy the parent's artwork exactly; kingdom assignment and native synchronization keep a ruling house's personal banner separate from its kingdom banner. Completed realm unions and partitions refresh destination banner policies only after all transfer-receipt checks finish. Dynamic mercenary banners retain their existing generation rules.

Dell'Arte Della Guerra bundles its own POC implementation. [BundledPocBannerCompatibility](Patches/BundledPocBannerCompatibility.cs) is an optional Bellum-side adapter for that runtime. A temporary or breakaway realm can use a copy of the founder's protected arms, including player-edited arms when the active POC policy preserves them. Explicit realm artwork and rules that request recoloring remain authoritative. `BundledHeraldryBehavior` saves recognized house and realm artwork receipts and only restores legacy generated realms when a unique configured source matches the damaged banner's geometry. Unidentifiable artwork is left alone. Test at startup, after a player or NPC leads a rebellion or feud, after reintegration, and after save/reload.

`Patches/PocBannerCompatibility.cs` optionally adapts POC's internal realm-name reads: an explicitly configured displayed name wins, followed by a matching native realm name. This keeps sovereign-title display names from hiding POC's kingdom-specific uniforms and shield-pattern rules. It does not edit POC configuration files or select shield patterns. Explicit POC banner replacements, palette overrides and kingdom-color-following rules remain authoritative. Unsupported APIs are logged and left in POC's control.

`Patches/BannerPersistenceCompatibility.cs` reads the loaded persistence module's current settings through cached optional accessors. Protection requires `BannerColorPersistenceEnabled` and either NPC protection or the player-led clan. Player-only protection does not opt NPC houses out of native coloring. Disabled or uninitialized settings do not enable Bellum's preservation path; unsupported APIs are logged and left to the persistence mod's own patches. Neither integration adds a required dependency or edits another mod's settings.

`Patches/PocEquipmentOwnerCompatibility.cs` supplies the actual party's clan to POC's equipment fallback when available, with the hero's clan and POC's original cache as fallbacks. This prevents identical parent/cadet artwork from selecting the wrong house's settings; POC still owns pattern selection and equipment rendering.

The engine harness's `--banner-compatibility` checks cover the installed game's raw clan banners, native color synchronization and serialization round trips, exact custom copies, cadet and kingdom creation, completed inheritance refreshes, ownership precedence and name resolution. Set `BellumTestPocModule` and/or `BellumTestBannerPersistenceModule` to the respective installed DLLs to exercise standalone and combined configuration and synchronization code, including NPC versus player-only persistence settings. These checks do not replace campaign save/load and battle-rendering tests; include parent/cadet parties with identical artwork in different realms.

### Naval DLC / War Sails

The `BellumCivile.NavalDLCPatch` project references Naval UI assemblies. Core startup registers its bundled DLL only when DLC is available. Core must remain buildable/loadable without Naval DLC.

The companion also retains a separate module manifest declaring `v1.0.33`. Review that metadata if distributing a separate module. The core manifest does not update it; do not package both activation layouts without verifying registration behavior.

## Build and Packaging

### Prerequisites and Commands

Build on Windows with a .NET SDK capable of SDK-style projects, .NET Framework 4.7.2 targeting support, and target game assemblies. Harmony, UIExtenderEx and MCM are referenced directly from the selected installation, so compile-time APIs match runtime dependencies. The 1.5 migration was checked with Harmony **2.4.2.248**, UIExtenderEx **3.0.3**, MCM **5.12.3**, and runtime ButterLib **2.12.0**; these are historical verification versions, not a minimum-version guarantee. The lightweight Court harness separately targets **.NET 9**.

`Directory.Build.props` supplies a shared `GameFolder` default based on Windows' Program Files (x86) location and the standard Steam library layout. It is independent of where the repository is cloned. An explicit `-p:GameFolder` takes priority over the `GameFolder` environment variable, which in turn overrides the default.

Build this revision against the 1.5.8 installation with its matching dependencies. The archived 1.4.8 code requires a separate build against a 1.4.8 installation; these are not cross-version DLLs. Prefer separate worktrees and output folders when working across versions; after changing installations in the same checkout, rebuild with `--no-incremental`. Nested test `bin/` and `obj/` directories are excluded from reference discovery so stale test DLLs cannot silently override the chosen game's references.

From the repository root, select the installation below. For a custom Steam library or another storefront, replace `$game` with that installation's absolute path. Setting the environment variable also configures the PowerShell tests and engine harness for this session:

```powershell
$game = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Steam\steamapps\common\Mount & Blade II Bannerlord'
$env:GameFolder = $game
dotnet restore BellumCivile.csproj -p:GameFolder="$game"
dotnet build BellumCivile.csproj -c Release --no-restore -p:GameFolder="$game"
```

For the companion, with Naval assemblies installed:

```powershell
dotnet build BellumCivile.NavalDLCPatch/BellumCivile.NavalDLCPatch.csproj -c Release -p:GameFolder="$game"
```

Its build copies the DLL/PDB into the main output. The solution builds both projects; use the core project directly on machines without Naval references.

### Runtime Package

Compilation is not deployment. The core project lists content but does not automatically assemble a full module. Prepare `Modules/BellumCivile/` with:

```text
BellumCivile/
  SubModule.xml                  <- _Module/SubModule.xml
  LICENSE.txt                    <- repository license
  bin/Win64_Shipping_Client/
    BellumCivile.dll              <- bin/Release/net472/
    BellumCivile.NavalDLCPatch.dll <- bundled integration, when shipped
  GUI/                           <- project GUI assets
  ModuleData/                    <- configuration, concepts, and Languages
```

Ship manifest, XML, localization, and prefabs from the DLL's revision. A rebuilt DLL alone does not install Concepts articles. Do not redistribute game/dependency assemblies merely because they appear in test output.

Use a Bannerlord version token such as `v1.5.2` in the core manifest's `Version` element. Keep release notes or branch labels out of that attribute; an invalid token can prevent the launcher from loading the module. The companion has independent metadata.

`main` is the public release branch; `bug-fixes` is the local development branch for fixes and new features. Generated `bin/` and `obj/` outputs, local IDE/tool settings, and private research under `docs/` are excluded from source control. Keep credentials, saves, and logs out of commits as well. Build runtime packages from the tracked source and assets; a source checkout or Git push does not install or publish a packaged release.

### Game Version Boundaries

The 1.5 integration uses `Kingdom.FormalName` and the three-argument rename API while keeping native names at the save boundary. Council incidents use the new string type IDs and hint objects. Relation calculations, execution/rescue hooks, fief-confirmation callbacks, prisoner perks and UIExtenderEx prefab attributes follow the 1.5 APIs. Active treaty hostages are excluded from the new native blood-feud execution queues; ordinary prisoners and Bellum's explicit treaty judgments retain their execution paths.

Native **blood feuds** are distinct from Bellum's title claim feuds. In 1.5.8 a captor can execute an ordinary player-clan prisoner without a prior blood feud at an effective clan relation of -50 or worse; captor Mercy affects the odds. Bellum's relationship model can affect that input but does not change the native aggressor decision. The native AI-started handler identifies the AI clan in its notice but can still apply the broader execution penalties to the player clan. When triaging, distinguish the actual killer, the feud-start notice and the relation fallout; do not infer a Bellum claim war from a native execution notification.

The 1.5.6 update moves `BattleEnvironment` to the optional final argument of `PerkHelper.AddPerkBonusForCharacter`. Retained-prisoner escape uses this signature with the same secondary perk bonus and `Any` environment as native prisoner release. The engine harness's `--game-version-compatibility` suite verifies the installed helper, its native and Bellum callers, and the by-reference escape bonus.

The 1.5.7 update adds an explicit sea-state parameter to `PartySizeLimitModel.GetPartyMemberSizeLimit`. Council patrol sizing and its runtime hook use the new signature, with the party's current navigation state, as native party sizing does. The game-version compatibility suite checks both calls and hook registration.

The 1.5 engine migration preserved existing save identifiers; subsequent features append records and fields as needed. This does not guarantee that the game itself can roundtrip a 1.4.8 save through 1.5.8. Test with copies, keep the 1.4.8 installation and saves separate, and do not overwrite an older campaign when testing the new version. A new campaign, an existing-save load/save/reload, and live UI/event testing are still required before declaring release compatibility.

## Verification and Diagnostics

### Regression Checks

The repository includes focused checks and harnesses for maintaining the released systems. Choose the relevant layers when changing code:

| Layer | What it establishes | Boundary |
| --- | --- | --- |
| Core/companion build | Compilation against installed references | No campaign transitions or serialization |
| `Tests/*.Tests.ps1` | Focused rules, wiring, and compiled helper checks | Many use doubles or source assertions |
| `Tests/CourtRedesignHarness` | Pure-rule checks and simulations | .NET 9, not the running game |
| `Tests/SuccessionEngineHarness` | Contracts against installed game types and Bellum services | Not a native save roundtrip |
| In-game testing | Menus, events, persistence, integrations, long-run balance | Observer runs do not cover every player branch |

Examples from the repository root, using the `$game` path above:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Tests/RealmSovereignty.Tests.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File Tests/GamePath.Tests.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File Tests/ChildhoodEducation.Tests.ps1 -GameFolder "$game"
dotnet run --project Tests/CourtRedesignHarness/CourtRedesignHarness.csproj
dotnet build Tests/SuccessionEngineHarness/SuccessionEngineHarness.csproj -p:GameFolder="$game"
dotnet run --project Tests/SuccessionEngineHarness/SuccessionEngineHarness.csproj --no-build -- "$game" --campaign-ui-startup
powershell -NoProfile -ExecutionPolicy Bypass -File Tests/MonoCampaignUiStartup.ps1 -GameFolder "$game"
dotnet run --project Tests/SuccessionEngineHarness/SuccessionEngineHarness.csproj --no-build -- "$game" --game-version-compatibility
dotnet run --project Tests/SuccessionEngineHarness/SuccessionEngineHarness.csproj --no-build -- "$game"
dotnet run --project Tests/SuccessionEngineHarness/SuccessionEngineHarness.csproj --no-build -- "$game" --title-name-cache
dotnet run --project Tests/SuccessionEngineHarness/SuccessionEngineHarness.csproj --no-build -- "$game" --realm-names
dotnet run --project Tests/SuccessionEngineHarness/SuccessionEngineHarness.csproj --no-build -- "$game" --starting-clientage
dotnet run --project Tests/SuccessionEngineHarness/SuccessionEngineHarness.csproj --no-build -- "$game" --integration
dotnet run --project Tests/SuccessionEngineHarness/SuccessionEngineHarness.csproj --no-build -- "$game" --inheritance-regression
dotnet run --project Tests/SuccessionEngineHarness/SuccessionEngineHarness.csproj --no-build -- "$game" --council-captivity
dotnet run --project Tests/SuccessionEngineHarness/SuccessionEngineHarness.csproj --no-build -- "$game" --royal-peace
dotnet run --project Tests/SuccessionEngineHarness/SuccessionEngineHarness.csproj --no-build -- "$game" --realm-leadership-diagnostic
dotnet run --project Tests/SuccessionEngineHarness/SuccessionEngineHarness.csproj --no-build -- "$game" --campaign-run-recovery
dotnet run --project Tests/SuccessionEngineHarness/SuccessionEngineHarness.csproj --no-build -- "$game" --crown-rebellion-safety
dotnet run --project Tests/SuccessionEngineHarness/SuccessionEngineHarness.csproj --no-build -- "$game" --court-title-grants
```

Use the default Debug configuration for the combined engine harness: its Harmony mocks can otherwise be bypassed by Release JIT inlining. Keep name-cache checks isolated because Harmony/JIT fixtures can affect other checks. Run the startup and version-contract probes against a Release build as well. Record results with the revision/environment rather than maintaining a stale passed-check count here.

For newer systems, pass one focused switch at a time using the same harness invocation:

| Area | Harness switches |
| --- | --- |
| Crown and court | `--civil-war-grace`, `--crown-rebellion-safety`, `--court-term-preparation`, `--client-crown-motions`, `--vote-pledges`, `--integration` |
| Matchmaking, payments and betrothals | `--marriage-revision`, `--marriage-households`, `--marriage-dowry-simulation` |
| Feuds and wartime settlements | `--claim-feud-api`, `--claim-feud-cooldowns`, `--claim-feud-tooltips`, `--landless-civil-war`, `--fief-redistribution`, `--civil-war-settlement`, `--restitution-inquiry` |
| Village grants, appointments and asylum | `--lordships`, `--lordship-appointments`, `--retainer-indentures`, `--asylum-visits` |
| Foreign diplomacy | `--client-voluntary-submission`, `--client-voluntary-release`, `--peacetime-pact-rules`, `--defensive-pact-threat`, `--defensive-pact-votes`, `--diplomacy-overview` |
| New starts and encyclopedia | `--advanced-start-titles`, `--prefab-finalization`, `--encyclopedia-family-registry` |
| Campaign performance | `--feudal-politics`, `--title-maintenance-performance`, `--war-target-performance`, `--war-reconciliation` |

Before release, run the campaign UI startup probe in separate processes under both .NET and Bannerlord's bundled Mono using the commands above. Harmony can trigger static initialization of `CampaignUIHelper` and `EncounterGameMenuBehavior` on Mono before native game texts exist. Install patches for these types once in `OnGameStart`, as with the army support tooltip and dynasty caretaker restrictions. The probe checks early targets for direct calls to `GameTexts` in static initializers and verifies that deferred hooks install only once. This checks runtime timing on Windows, not a full Proton launch.

`--game-version-compatibility` checks reflected members, council model hooks, incident construction, retained-prisoner perk calls, native prefab insertion anchors and view-model refresh hooks. Build the Release War Sails companion first when its game module is installed, and run this probe from the repository root. These checks do not render Gauntlet screens or validate third-party mods in a live campaign. The harness-only `App.config` permits loading locally installed dependencies marked as downloaded by Windows; it does not change game or system-wide loader settings.

The engine harness accepts an installation path as its first positional argument, ahead of the `GameFolder` environment variable and the standard Steam default. `ChildhoodEducation.Tests.ps1` accepts `-GameFolder` with the same precedence. Court prototypes resolve Sandbox data through `GameFolder`; their existing `-ModuleData` parameter overrides that location. Prototypes supporting `-SyntheticOnly` can run without game data.

`--realm-names` checks MCM preference migration and roundtrips, full/short/formal names, translated roots and word order, renames, cache invalidation, native save collector/value identity, and the optional Artem adapter against a minimal label-view double. It does not replace an in-game save/load and map-label check with the installed third-party mod.

`--starting-clientage` checks real XML parsing/overrides, the new-game gate, graph validation, complete bloc diplomacy, scoped native alliance-event suppression, interrupted initialization, save compatibility, and prevention of reapplication after independence. War/peace actions and agreement delivery use test doubles; test a new campaign and save/reload with the intended conversion mod as well.

`Tests/EncyclopediaConcepts.Tests.ps1` checks the shipped article text, localization and links in a clean clone. When the private `docs/encyclopedia-articles-draft.md` is present, it also compares the text with the manuscript through `Tests/ConceptArticleSource.ps1`. The engine harness separately checks native deserialization and the Concepts filter. Runtime has no manuscript dependency.

### Logs and Console Tools

Ruler-change handling reads the incoming clan from the realm; the native event argument is the displaced clan. Unstarted rebel factions exclude the reigning house before escalation, while existing wars and saved startup journals retain their owners. Succession opportunities are saved and processed after accession settles, outside the synchronous ruler event. Startup and recovery cannot transfer the parent's current ruling clan, and court decree processing rechecks leadership after callbacks. These safeguards do not require the ruler to own land and do not reconstruct already-corrupted saves. Focused native-DLL checks: `--crown-rebellion-safety`.

Logs live under the user's Documents folder:

```text
Mount and Blade II Bannerlord/Configs/ModLogs/
  BellumCivileYYYYMMDD.log
  BellumCivileYYYYMMDD_1.log ...
  bellumcivile_yearlyreports.txt
```

`BellumCivileLogger` rotates ordinary logs at about 5 MiB and prunes old dated logs after five days. Capture all numbered segments before expiry. Correlate yearly war/succession summaries with detailed transitions and campaign identity. Accelerated runs can skip telemetry opportunities; missing samples alone do not prove a mechanic failed.

`[BellumCivile realm leadership diagnostic]` is always-on, file-only logging for live realms with a missing/dead ruler, independent of debug notifications. It records previous/current leadership, bounded house and holding lists, pending recovery records, causal call stacks where available, and Harmony patch owners, then flushes immediately. Repeated checks of the same incident are silent; recovery, retirement, and uncompleted destruction requests have separate markers. Observation starts at game-loaded/session-launched readiness, not during partial XML initialization or save hydration. Load/session and hourly audits catch old save state or raw-field changes, explicitly without claiming to know their original call stack. Brief succession/destruction gaps can be legitimate. Nothing is repaired, suppressed or changed by the observer; its session state is not saved.

Restored-realm recovery separately saves the intended successor before allocation and resumes interrupted household transfers and realm retirement. Cleanup verifies actual elimination; a deferred destruction retains its retry. Restored kingdoms publish the native kingdom-created event once membership, leadership, crown delivery and predecessor retirement are ready, with a saved receipt to avoid replaying listeners. Old empty, rulerless restored predecessors can retire only with a valid successor and no pending inheritance/conflict ownership. Unrelated landless realms are handled by the separate landless-realm recovery described above. The legacy native duplicate-ruler load migration cannot leave a Bellum-protected realm rulerless after deferred destruction. Focused engine checks: `--restored-realm-recovery`; source contracts: `Tests/RestoredRealmRecovery.Tests.ps1`.

Continuing hereditary civil-war collapses preserve the original coalition during their own recorded household moves and settle against the saved winning house, not a later coalition leader. Stage-three recovery verifies and records legal Crown ownership before finalizing the estate and retiring empty predecessors. Existing Crown receipts survive later deaths or ruler changes without reinstalling a historical dynasty. Unfinished collapse realms remain visible to diagnostics even after faction tracking ends. Checks: `--collapse-claimant-recovery`.

Kingdom and clan banner refreshes resolve militia, garrison, villager and patrol ownership from guarded settlement data rather than their native hero-owner getters. Incomplete settlement parties are skipped without aborting updates to healthy parties; this does not repair or destroy their underlying campaign objects. Other party ownership fallbacks remain available. Checks: `--party-visual-refresh`; source contracts: `Tests/PartyVisualRefresh.Tests.ps1`.

Treaty openings are counted by creation date; applied, rejected, and cancelled outcomes by their saved resolution date. Pending parleys are a current snapshot, and average war score spent includes applied treaties only. Older resolved proposals without a resolution timestamp are not assigned an invented year. Crown-heir regency creation and replacement contribute to the same succession counters as ordinary regencies.

[CheatCommands.cs](CheatCommands.cs) contains diagnostics. Useful entries include `civilwars.make_me_king`, `civilwars.pending_votes`, `civilwars.repair_pending_votes`, `civilwars.relation_breakdown`, `civilwars.relation_stats [reset]`, and `civilwars.title_name_stats [reset]`, plus title, marriage, succession, treaty, client, and tribunal tools. Prefer commands exercising production services and reporting failed preconditions over direct record mutation.

`civilwars.force_marriage_offer matrilineal` and `civilwars.force_marriage_offer patrilineal` send a normal marriage-offer notification for a random eligible house and player-clan pairing of that arrangement. Both legal household destinations are evaluated, so a matrilineal request can find a husband joining a player-clan sister as well as a player-clan brother leaving. Omit the arguments, or use `any`, to allow either type. Add a player-clan hero's StringId or exact display name after the mode to test a specific member: `civilwars.force_marriage_offer matrilineal <hero_id>`. The command bypasses scheduling/cooldown, not age, availability, reservations, NPC acceptance or household protections, and will not replace an active offer. Bellum strategic marriage must be enabled and the player clan must belong to an active kingdom. Search diagnostics are written to ModLogs even when no offer is found, including household restrictions and the closest refused match's acceptance score. The console identifies the spouses and their household arrangement; open the notification to inspect the popup. Accepting completes a real marriage, so use a disposable test save.

Useful feature-specific commands (use a disposable save for mutations):

| Command | Purpose |
| --- | --- |
| `civilwars.remove_renown <amount> [clan ID or name]` | Remove an exact amount of renown from a house (defaults to yours) and show its tier and any recovery deadline |
| `civilwars.force_betrothal_offer [matrilineal/patrilineal/any] [hero ID or name]` | Open a normal eligible player-clan betrothal offer |
| `civilwars.test_asylum [clan ID]` | As player ruler, run an eligible foreign landless house through real exile and asylum |
| `civilwars.defensive_pact_status <target>` | Inspect target threat, pact membership and cooldown |
| `civilwars.defensive_pact_threat <realm> \| <0..100>` | Set actual threat in the test campaign |
| `civilwars.defensive_pact_join <member> \| <target> [\| force]` | Add a pact member without its council vote; optional force mode bypasses normal entry eligibility checks |
| `civilwars.defensive_pact_attack <target> \| <member>` | Start a real war through the pact activation path |

With in-game debug messages enabled, marriage diagnostics record quoted dowry, payer/payee, funds due or available, and betrothal escrow settlement. For stuck discontent, capture the actual meter, balance threshold, grace status, and faction identity. `Ultimatum delayed at preflight` is an attempted escalation, not proof that the daily tick stopped.

`Patches/KingdomManagementTabDiagnosticsPatch.cs` emits `KTAB-*` only with debug notifications enabled and a settled UI failing to bind. It reports relevant mixin/provider/command and optional Diplomacy state while remaining silent when healthy.

### Performance Boundaries

**Campaign Pacing** uses elapsed campaign days in both standard and Fast Mode. Day settings use new property names so legacy MCM year values cannot become day counts; missing keys take the defaults. Calendar years still govern ages, marriage truces, relation memories, client integration, de jure drift, terms of office and yearly reports. Glory and Liberty react to 24 consecutive days of foreign war or peace, regardless of court term length.

Existing optimizations focus on repeated reads without changing political rules:

- [FeudalPoliticalOptionsBehavior](Behaviors/FeudalPoliticalOptionsBehavior.cs) spreads initial reviews across the interval. Existing due dates stand; the next review uses the new interval. Urgent follow-ups keep their own delays. Five clans per day and one per hour are limits, not a guarantee that every house on a large map will be seen within the interval. Routine service reviews take 420-840 days, with a 420-day change cooldown.

- Hero-name caches retain titled/untitled results with household/rulership context and a separate display revision.
- A reverse hero-to-realm Crown-heir index avoids scanning every realm for non-heirs.
- `TreatyDraftReadScope` reuses heir/prisoner/fief reads within one synchronous search; execution validates fresh state.
- Marriage searches share local health/kinship/claim data. Daily admission creates queued opportunities; the hourly worker is limited to three jobs and 768 work units per tick. A job can span ticks; prospects retry only their recorded pair.
- Feudal ambition keeps a saved due-clan batch and drains it on campaign hours. Fabrication and title maintenance reuse rank/realm candidate indexes and batch index refreshes. Persist scheduling receipts, not transient search indexes.
- Court term preparation runs on a budget separate from daily maintenance. Share mood and objective inputs within a pass; keep eligibility predicates and event invalidation intact. A daily rebellion tick refreshes its forecast and reuses it for a synchronous NPC ultimatum rather than scoring twice.
- Foreign-war recovery uses native enemy lists to build active pairs, retaining exhaustive fallbacks for recovery and unfamiliar diplomacy models. Target scoring shares cheap spatial and strategic inputs within its own evaluation scope; do not promote those snapshots into settlement authority.
- Relation caches are bounded; expiry uses indexed checks and stable compaction.

Do not retain search caches through settlement or serialize derived caches as authority. Invalidate on relevant events and keep campaign work staggered/event-driven. Avoid world scans in application/mission ticks.

Measure performance changes with matched saves, modules, speed, and duration. Distinguish inclusive profiler samples from measured savings. Normal and accelerated runs answer different questions.

`civilwars.notification_stats start` clears counters and enables optional aggregated notification diagnostics; `show` reads the current sample and `stop` freezes it and writes one summary to the Bellum log. Start a fresh sample in each notification mode using the same save, location, speed, modules and duration, ideally after restarting the game to equalize native chat history. Reports count shown and filtered optional notices, classify shown personal/major/other notices, and show the five busiest sources separately for shown and filtered messages using localization IDs or early-preparation method names. Preformatted messages and captured outcomes are grouped separately; personal inquiries and messages outside this helper are not counted. The render and synchronous dispatch timings do not include caller-side preparation or later native UI frame work, and the counters are not an FPS profiler. Sampling is disabled by default, records no message contents, and does not alter notification decisions or save data. `--notification-performance` tests the filtering, diagnostics, random draw and captured-outcome contracts.

## Maintenance

### Change Discipline

- Update authoritative services, then callers, reasoning, persistence, and focused tests.
- Read all partial files before adding a scheduler or recovery path.
- Scale tests to risk: ownership, relations, diplomacy, and succession need cross-system checks.
- Use structured parsers, cache optional reflection, and prefer exact Harmony signatures where stable.
- Keep visible text localized and technical diagnostics actionable.
- Update this guide when rules/ownership change and the changelog for release-facing changes.
- Preserve unrelated work and legitimate campaign history during repairs.

### Extending a System

| Change | Places to review together |
| --- | --- |
| New court motion | Objective source and selector registration, saved target/state, player selection, execution, success/failure/invalidation, payment/refund, and localized descriptions |
| New council assignment | Assignment registry, runtime effects, model hooks, funding and competence scaling, incidents, and tooltips |
| New treaty term | Term identity and persistence, eligibility, score cost and accounting, AI drafting, council utility, player editing, final execution, and rollback/recovery rules |
| New relation memory | Stable source ID, personal/house scope, event context, duration and stacking rules, localization, and migration where needed |
| New title or naming option | XML loader and precedence, ownership versus presentation, caches, tooltips, existing-save refresh, and player renames |
| New transition stage | Saved intent/result fields, container registration, preconditions, native side effects, verification, recovery, and exactly-once outcome reporting |

A court objective must be registered with `CourtAgendaBehavior.CreateObjectiveSelector` and use the shared agenda contracts. Adding only a menu option or a weighted candidate does not implement its lifecycle. Likewise, every treaty draft needs final validation against current state even if its picker previously declared the term valid.

For bug reports, begin with the owning behavior's saved record and the corresponding action log. Establish the last verified stage and its current preconditions before changing state. A deferred journal may be correctly waiting for a siege, decision, hostage lifecycle, or conflicting commitment; it is not automatically a failed scheduler. Reproduce and distinguish that wait from a lost callback before adding recovery code.

## License

Bellum Civile by **Vonbalt** is licensed under the [Creative Commons Attribution-NonCommercial-ShareAlike 4.0 International License (CC BY-NC-SA 4.0)](https://creativecommons.org/licenses/by-nc-sa/4.0/). Unless otherwise noted, this applies to the project's original source code, documentation, and assets in this repository.

You may share and adapt this material under the license's terms:

- **Attribution:** credit Bellum Civile and Vonbalt, retain existing contributor and copyright notices, include the license text or a link to it, and indicate changes when sharing modified material.
- **NonCommercial:** use and redistribution under this license must be for noncommercial purposes.
- **ShareAlike:** shared adaptations must use the same license or another license permitted by its ShareAlike terms.

The full terms are in [LICENSE.txt](LICENSE.txt); the summary above does not replace them. Bellum's release packages should include this file alongside the mod.

Third-party code, libraries, game assets, and other separately licensed material remain subject to their respective licenses and attribution requirements. This license does not grant rights to TaleWorlds' game files or to other mods' material beyond the permissions their owners provide.
