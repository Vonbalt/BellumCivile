using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using C = BellumCivile.BellumCivileConstants;

namespace BellumCivile.Behaviors
{
    public partial class ProxyWarBehavior
    {
        private const int MissionDays = 10;
        private Dictionary<string, string> _playerSponsors = new Dictionary<string, string>();
        private Dictionary<string, string> _playerVictims = new Dictionary<string, string>();
        private Dictionary<string, CampaignTime> _npcReturns = new Dictionary<string, CampaignTime>();
        private Dictionary<string, string> _npcTargets = new Dictionary<string, string>();
        private Dictionary<string, string> _npcVictims = new Dictionary<string, string>();
        private Dictionary<string, string> _npcPayers = new Dictionary<string, string>();
        private Dictionary<string, int> _npcActions = new Dictionary<string, int>();

        private void SyncMissions(IDataStore store)
        {
            store.SyncData("BC_ProxyPlayerSponsors", ref _playerSponsors);
            store.SyncData("BC_ProxyPlayerVictims", ref _playerVictims);
            store.SyncData("BC_ProxyNpcReturns", ref _npcReturns);
            store.SyncData("BC_ProxyNpcTargets", ref _npcTargets);
            store.SyncData("BC_ProxyNpcVictims", ref _npcVictims);
            store.SyncData("BC_ProxyNpcPayers", ref _npcPayers);
            store.SyncData("BC_ProxyNpcActions", ref _npcActions);
            if (_playerSponsors == null) _playerSponsors = new Dictionary<string, string>();
            if (_playerVictims == null) _playerVictims = new Dictionary<string, string>();
            if (_npcReturns == null) _npcReturns = new Dictionary<string, CampaignTime>();
            if (_npcTargets == null) _npcTargets = new Dictionary<string, string>();
            if (_npcVictims == null) _npcVictims = new Dictionary<string, string>();
            if (_npcPayers == null) _npcPayers = new Dictionary<string, string>();
            if (_npcActions == null) _npcActions = new Dictionary<string, int>();
        }

        private static bool LiveRealm(Kingdom realm) => realm != null && !realm.IsEliminated && !realm.IsMinorFaction
            && realm.RulingClan?.IsEliminated == false && realm.RulingClan.Leader?.IsAlive == true;

        private static bool CanSponsor(Kingdom realm) => LiveRealm(realm)
            && !BellumKingdomVisibilityHelper.IsTemporaryBellumKingdom(realm)
            && Campaign.Current.GetCampaignBehavior<FactionManagerBehavior>()?.GetFactionByRebelKingdom(realm) == null;

        internal static bool ForeignParties(string sponsor, string target, string victim, bool intervention)
            => !string.IsNullOrEmpty(sponsor) && !string.IsNullOrEmpty(target) && !string.IsNullOrEmpty(victim)
                && sponsor != target && sponsor != victim && intervention == (target != victim);

        // For intervention the selected realm receives the aid; the parent is the diplomatic victim.
        private static bool TryTarget(Kingdom sponsor, Kingdom target, out FactionObject revolt, out Kingdom victim)
        {
            revolt = null;
            victim = null;
            if (sponsor == null || !LiveRealm(target) || sponsor == target || BellumKingdomVisibilityHelper.IsTemporaryFeudKingdom(target)) return false;
            revolt = Campaign.Current.GetCampaignBehavior<FactionManagerBehavior>()?.GetFactionByRebelKingdom(target);
            victim = revolt == null ? target : revolt.ParentKingdom;
            if (!LiveRealm(victim) || BellumKingdomVisibilityHelper.IsTemporaryBellumKingdom(victim)
                || !ForeignParties(sponsor.StringId, target.StringId, victim.StringId, revolt != null)
                || sponsor.Leader == victim.Leader || sponsor.Leader == target.Leader || sponsor.IsAllyWith(victim)) return false;
            if (revolt != null && (!target.IsAtWarWith(victim) || sponsor.IsAtWarWith(target)
                || revolt.Leader?.Kingdom != target || target.Leader == victim.Leader)) return false;

            var clients = ClientKingdomBehavior.Instance;
            if (clients == null) return true;
            if (clients.IsClientOf(victim, sponsor) || clients.IsClientOf(target, sponsor)) return false;
            return !clients.IsClientOf(sponsor, victim)
                || clients.BuildLibertyAssessment(sponsor)?.RealmLibertyDesire >= C.ClientClanLiberationDesireThreshold;
        }

        internal static bool SameMandate(string original, string current, string originalVictim, string currentVictim,
            int action, bool rebellion) => !string.IsNullOrEmpty(original) && original == current
                && !string.IsNullOrEmpty(originalVictim) && originalVictim == currentVictim
                && (action >= ACTION_FOREIGN_ADVISORS) == rebellion;

        private bool ValidMission(Kingdom sponsor, Kingdom target, int action, string victimId, string authority,
            string currentAuthority, out Kingdom victim)
        {
            victim = null;
            return CanSponsor(sponsor) && TryTarget(sponsor, target, out var revolt, out victim)
                && SameMandate(authority, currentAuthority, victimId, victim.StringId, action, revolt != null)
                && IsActionValid(action, target, revolt, sponsor);
        }

        private static void Trace(Kingdom sponsor, Kingdom target, Kingdom victim, int action, string result)
        {
            if (BellumCivileOptions.ShowDebugMessagesInGame)
                BellumCivileLogger.Log($"Subterfuge {result}; sponsor={sponsor?.StringId}; target={target?.StringId}; victim={victim?.StringId}; action={action}");
        }

        internal static string NpcMissionId(string sponsor, CampaignTime due) =>
            "ai:" + sponsor.Length + ":" + sponsor + ":" + due.ToDays.ToString("R", System.Globalization.CultureInfo.InvariantCulture);

        internal static float InvestigationChance(float ordinary, int verdict) =>
            verdict > 0 ? 1f : verdict < 0 ? Math.Max(DISCOVERY_MIN_CHANCE, ordinary - .10f) : ordinary;

        private void ResolveNpcMissions()
        {
            if (_npcReturns.Count == 0) return;
            var now = CampaignTime.Now;
            foreach (var entry in _npcReturns.Where(p => p.Value <= now).ToList())
                ResolveNpcMission(entry.Key, entry.Value);
        }

        internal bool ResolveInvestigatedPlot(CouncilBrief task)
        {
            if (task?.GuardReport != true || task.Verdict == 0 || task.Realm == null) return false;
            // The watch can bring just this mission forward. Keep its original due time as part of its identity.
            var plot = _npcReturns.FirstOrDefault(p => _npcVictims.TryGetValue(p.Key, out var victim)
                && victim == task.Realm.StringId && NpcMissionId(p.Key, p.Value) == task.PlotId);
            if (plot.Key == null) return false;
            ResolveNpcMission(plot.Key, plot.Value);
            return true;
        }

        private void ResolveNpcMission(string id, CampaignTime due)
        {
            var sponsor = Kingdom.All.FirstOrDefault(k => k.StringId == id);
            string targetId = _npcTargets[id];
            var target = Kingdom.All.FirstOrDefault(k => k.StringId == targetId);
            int action = _npcActions[id];
            string payerId = _npcPayers[id], victimId = _npcVictims[id];
            _npcReturns.Remove(id);
            _npcPayers.Remove(id);
            _npcVictims.Remove(id);
            _npcTargets.Remove(id);
            _npcActions.Remove(id);

            var council = Campaign.Current.GetCampaignBehavior<PrivyCouncilBehavior>();
            string missionId = NpcMissionId(id, due);
            Kingdom victim = null;
            if (!BellumCivileOptions.EnableNpcSubterfugeMissions || sponsor?.RulingClan == Clan.PlayerClan
                || !ValidMission(sponsor, target, action, victimId, payerId, sponsor?.RulingClan?.Leader?.StringId, out victim))
            {
                council?.ResolveInvestigation(missionId, false);
                var payer = Hero.FindFirst(h => h.StringId == payerId)
                    ?? Hero.DeadOrDisabledHeroes.FirstOrDefault(h => h.StringId == payerId);
                RefundNpc(sponsor, target, victim, action, payer);
                return;
            }
            var ruler = sponsor.Leader;
            var agent = council?.GetIntrigueProxy(sponsor) ?? ruler;
            int verdict = council?.InvestigationVerdict(missionId) ?? 0;
            var defender = GetCounterIntrigueRuler(target, action);
            if (verdict > 0 || MBRandom.RandomFloat < InvestigationChance(CalculateDiscoveryChance(agent, defender, action), verdict))
            {
                council?.OnHostilePlotResolved(victim, true, missionId);
                ApplyDiscoveryFallout(sponsor, victim, action, null, missionId);
                Trace(sponsor, target, victim, action, "exposed");
                return;
            }
            var outcome = ApplyEspionageEffects(sponsor, target, action);
            if (outcome.AbortMission)
            {
                council?.ResolveInvestigation(missionId, false);
                RefundNpc(sponsor, target, victim, action, ruler);
                return;
            }
            council?.OnHostilePlotResolved(victim, false, missionId);
            if (action >= ACTION_FOREIGN_ADVISORS && outcome.SpecificTarget?.IsAlive == true && !outcome.SpecificTarget.IsDisabled)
                RelationMemoryService.ApplyChangeWithDefaultDuration(ruler, outcome.SpecificTarget, REBEL_ASSIST_RELATION_BONUS, false,
                    RelationMemorySources.SupportedMyRebellion, RelationMemoryScope.Personal);
            TryShowUndetectedImpactToPlayer(target, action, outcome);
            Trace(sponsor, target, victim, action, "succeeded");
        }

        private void RefundNpc(Kingdom sponsor, Kingdom target, Kingdom victim, int action, Hero payer)
        {
            var recipient = payer?.IsAlive == true ? payer : payer?.Clan?.Leader;
            if (recipient?.IsAlive == true) GiveGoldAction.ApplyBetweenCharacters(null, recipient, GetCostForAction(action), true);
            Trace(sponsor, target, victim, action, "aborted");
        }

        private static bool IsValidAiSubterfugeKingdom(Kingdom kingdom)
            => kingdom?.RulingClan != Clan.PlayerClan && CanSponsor(kingdom);

        internal static int InitialDelay(string id)
        {
            int hash = 17;
            foreach (char ch in id) hash = unchecked(hash * 31 + ch);
            return 5 + Math.Abs(hash % 16);
        }

        private void SeedMissingAiEvaluationSchedules()
        {
            if (!BellumCivileOptions.EnableNpcSubterfugeMissions) return;
            foreach (var realm in Kingdom.All)
                if (!string.IsNullOrEmpty(realm.StringId) && !_nextAiEvaluationDates.ContainsKey(realm.StringId)
                    && IsValidAiSubterfugeKingdom(realm))
                    _nextAiEvaluationDates[realm.StringId] = CampaignTime.Now + CampaignTime.Days(InitialDelay(realm.StringId));
        }

        internal static bool EvaluationHour(int hour) => hour % (24 / C.ProxyWarRulerMaxChecksPerDailyTick) == 0;

        private void RunDueAiEspionageEvaluations()
        {
            if (!EvaluationHour(CampaignTime.Now.GetHourOfDay)) return;
            ResolveNpcMissions();
            if (!BellumCivileOptions.EnableNpcSubterfugeMissions) return;

            foreach (var realm in Kingdom.All)
            {
                string id = realm.StringId;
                if (!_nextAiEvaluationDates.TryGetValue(id, out var due) || !due.IsPast
                    || _npcReturns.ContainsKey(id) || !IsValidAiSubterfugeKingdom(realm)) continue;
                if (!_aiCooldowns.TryGetValue(id, out var cooldown) || cooldown.IsPast)
                    EvaluateEspionageTarget(realm);
                _nextAiEvaluationDates[id] = _aiCooldowns.TryGetValue(id, out cooldown) && !cooldown.IsPast
                    ? cooldown + CampaignTime.Days(1 + MBRandom.RandomInt(3))
                    : CampaignTime.Now + CampaignTime.Days(C.ProxyWarRulerCheckMinDays + MBRandom.RandomInt(C.ProxyWarRulerCheckRandomExtraDays));
                return;
            }
        }

        internal static int TargetWeight(int relation, bool war, bool claims, bool threat, bool civilWar, bool pact, bool married)
            => Math.Max(0, 40 + (war ? 40 : 0) + (claims ? 20 : 0) + (threat ? 20 : 0) + (civilWar ? 20 : 0)
                + (relation < -40 ? 25 : relation < -20 ? 15 : relation >= 60 ? -60 : relation > 30 ? -25 : 0)
                - (pact ? 50 : 0) - (married ? 20 : 0));

        internal static float Willingness(int calculating, int honor, int mercy, bool war, int relation, float sponsorship = 0f)
        {
            float chance = AI_ACT_BASE_CHANCE;
            if (calculating > 0) chance += AI_ACT_CALC_BONUS;
            if (calculating < 0) chance -= AI_ACT_IMPULSIVE_PENALTY;
            if (honor < 0) chance += AI_ACT_DISHONORABLE_BONUS;
            if (honor > 0) chance -= AI_ACT_HONOR_PENALTY;
            if (mercy < 0) chance += AI_ACT_CRUEL_BONUS;
            if (mercy > 0) chance -= AI_ACT_MERCY_PENALTY;
            if (war) chance += AI_ACT_AT_WAR_BONUS;
            if (relation < -40) chance += AI_ACT_VERY_LOW_REL_BONUS;
            else if (relation < -20) chance += AI_ACT_LOW_REL_BONUS;
            return MathF.Clamp(chance + sponsorship, AI_ACT_MIN_CHANCE, AI_ACT_MAX_CHANCE);
        }

        private sealed class Prospect
        {
            internal Kingdom Target, Victim;
            internal FactionObject Revolt;
            internal int Weight;
        }

        private void EvaluateEspionageTarget(Kingdom sponsor)
        {
            Hero ruler = sponsor.Leader;
            int budget = ruler.Gold - AI_MIN_RESERVE_GOLD;
            if (budget < COST_FUND_HIGHWAYMEN) return;
            int calculating = ruler.GetTraitLevel(DefaultTraits.Calculating);
            int honor = ruler.GetTraitLevel(DefaultTraits.Honor);
            int mercy = ruler.GetTraitLevel(DefaultTraits.Mercy);
            float roll = MBRandom.RandomFloat;
            float sponsorship = PoliticalContextBehavior.For(ruler).Sponsorship;
            if (roll > Willingness(calculating, honor, mercy, true, -100, sponsorship)) return;

            var hostages = Campaign.Current.GetCampaignBehavior<HostagePactBehavior>();
            var threats = Campaign.Current.GetCampaignBehavior<DefensivePactThreatBehavior>();
            var manager = Campaign.Current.GetCampaignBehavior<FactionManagerBehavior>();
            var titles = FeudalTitleBehavior.Instance;
            var claims = new HashSet<string>();
            if (titles != null)
                foreach (var claim in titles.GetActiveClaimsByClan(sponsor.RulingClan))
                    claims.Add(titles.GetTitle(claim.TargetTitleId)?.DeFactoHolderClanId);

            var neighbors = new Dictionary<Kingdom, bool>();
            var fiefs = sponsor.Settlements.Where(IsStrategicFief).ToList();
            bool Nearby(Kingdom realm)
            {
                if (!neighbors.TryGetValue(realm, out bool result))
                    neighbors[realm] = result = AreNeighboringKingdoms(fiefs, realm);
                return result;
            }

            var prospects = new List<Prospect>();
            foreach (var target in Kingdom.All)
            {
                if (!TryTarget(sponsor, target, out var revolt, out var victim)) continue;
                bool war = sponsor.IsAtWarWith(victim);
                int relation = ruler.GetRelation(victim.Leader);
                bool pact = hostages?.HasPactBetween(sponsor, victim) == true;
                bool married = MarriageAllianceHelper.HasMarriageAlliance(sponsor.RulingClan, victim.RulingClan);
                // One common roll: more neighbors cannot multiply the chance of plotting.
                float chance = Willingness(calculating, honor, mercy, war, relation, sponsorship);
                if (pact) chance *= 0.25f;
                if (married || relation > 30) chance *= 0.5f;
                if (roll > chance || (!Nearby(victim) && !Nearby(target))) continue;
                bool threat = victim.CurrentTotalStrength > sponsor.CurrentTotalStrength
                    || (BellumCivileOptions.DefensivePactsActive && threats?.GetThreat(victim.StringId, CampaignTime.Now.ToDays) >= 25);
                bool civilWar = revolt != null || manager?.GetFactionsInKingdom(victim).Any(f => !f.IsIdeology && f.IsCivilWarActive()) == true;
                int weight = TargetWeight(relation, war, victim.Clans.Any(c => claims.Contains(c.StringId)), threat, civilWar, pact, married);
                if (weight > 0) prospects.Add(new Prospect { Target = target, Victim = victim, Revolt = revolt, Weight = weight });
            }

            // Only examine expensive mission requirements for the chosen target; retry without replacement.
            while (prospects.Count > 0)
            {
                int choice = MBRandom.RandomInt(prospects.Sum(p => p.Weight));
                var plan = prospects.First(p => (choice -= p.Weight) < 0);
                prospects.Remove(plan);
                var actions = new List<int>();
                var weights = new List<int>();
                int first = plan.Revolt == null ? ACTION_FUND_HIGHWAYMEN : ACTION_FOREIGN_ADVISORS;
                for (int action = first; action < first + 5; action++)
                {
                    if (GetCostForAction(action) > budget || !IsActionValid(action, plan.Target, plan.Revolt, sponsor)) continue;
                    int weight = MissionWeight(action, plan.Target, plan.Victim);
                    if (calculating > 0 && (action == ACTION_COURT_SCANDAL || action == ACTION_SMEAR_CAMPAIGN || action == ACTION_FUND_DISSENT))
                        weight *= 2;
                    if ((mercy < 0 || calculating < 0) && (action == ACTION_EXPEDITIONARY_MERCENARIES || action == ACTION_ORCHESTRATE_DEFECTION))
                        weight *= 2;
                    actions.Add(action);
                    weights.Add(weight);
                }
                if (actions.Count == 0) continue;
                DispatchNpcMission(sponsor, plan.Target, plan.Victim, PickWeightedAction(actions, weights));
                return;
            }
            if (BellumCivileOptions.ShowDebugMessagesInGame)
                BellumCivileLogger.Log($"Subterfuge declined; sponsor={sponsor.StringId}; roll={roll:F2}; budget={budget}; no suitable mission");
        }

        internal string DebugInvestigation(Kingdom requested)
        {
            if (!BellumCivileOptions.EnableNpcSubterfugeMissions)
                return "Enable NPC subterfuge missions first.";
            var realm = Clan.PlayerClan?.Kingdom;
            var council = Campaign.Current.GetCampaignBehavior<PrivyCouncilBehavior>();
            if (realm == null || council?.GetOfficeHolder(realm, PrivyCouncilOffice.Spymaster)?.Leader != Hero.MainHero)
                return "Serve as your realm's Spymaster first.";
            if (!IsActionValid(ACTION_INCITE_REVOLT, realm, null))
                return "Your realm needs a town to investigate.";

            int cost = GetCostForAction(ACTION_INCITE_REVOLT);
            bool Eligible(Kingdom candidate) => candidate != realm && !string.IsNullOrEmpty(candidate?.StringId)
                && IsValidAiSubterfugeKingdom(candidate) && candidate.Leader?.Gold >= cost + AI_MIN_RESERVE_GOLD
                && !_npcReturns.ContainsKey(candidate.StringId)
                && TryTarget(candidate, realm, out var revolt, out var victim) && revolt == null && victim == realm;
            var sponsor = requested ?? Kingdom.All.FirstOrDefault(Eligible);
            if (sponsor == null || (requested != null && !Eligible(requested)))
                return $"No eligible sponsor. Choose a foreign non-allied ruler with no mission underway and at least {cost + AI_MIN_RESERVE_GOLD} denars.";
            if (!DispatchNpcMission(sponsor, realm, realm, ACTION_INCITE_REVOLT, requireInvestigation: true))
                return "No plot started. Finish any pending council task and make sure you can reach a friendly town not under siege.";
            return $"{sponsor.Name} paid {cost} denars to incite revolt. A Stranger in Our Midst is queued for the campaign map. Investigate in the town streets and leave town within {MissionDays} days.";
        }

        private bool DispatchNpcMission(Kingdom sponsor, Kingdom target, Kingdom victim, int action, bool requireInvestigation = false)
        {
            string id = sponsor.StringId;
            var ruler = sponsor.Leader;
            var now = CampaignTime.Now;
            var due = now + CampaignTime.Days(MissionDays);
            // An ordinary plot proceeds without an invitation. A test plot must have a playable case before anyone pays.
            bool offered = victim == Clan.PlayerClan?.Kingdom
                && Campaign.Current.GetCampaignBehavior<PrivyCouncilBehavior>()?.TryOfferInvestigation(
                    victim, NpcMissionId(id, due), action, (float)due.ToDays, requireInvestigation) == true;
            if (requireInvestigation && !offered) return false;

            GiveGoldAction.ApplyBetweenCharacters(ruler, null, GetCostForAction(action), true);
            _npcTargets[id] = target.StringId;
            _npcVictims[id] = victim.StringId;
            _npcPayers[id] = ruler.StringId;
            _npcActions[id] = action;
            _npcReturns[id] = due;
            var cooldown = now + CampaignTime.Days(GetCooldownForAction(action));
            if (!_aiCooldowns.TryGetValue(id, out var existing) || existing < cooldown)
                _aiCooldowns[id] = cooldown;
            Trace(sponsor, target, victim, action, "dispatched");
            return true;
        }

        private static int MissionWeight(int action, Kingdom target, Kingdom victim)
        {
            switch (action)
            {
                case ACTION_FUND_HIGHWAYMEN: return WEIGHT_FUND_HIGHWAYMEN * (target.Fiefs.Any(t => t.IsTown && t.Prosperity >= 5000) ? 2 : 1);
                case ACTION_INCITE_REVOLT: return WEIGHT_INCITE_REVOLT * (target.Fiefs.Any(t => t.IsTown && t.Loyalty <= 40) ? 2 : 1);
                case ACTION_COURT_SCANDAL: return WEIGHT_COURT_SCANDAL * (target.RulingClan.Influence >= 1000 ? 2 : 1);
                case ACTION_SMEAR_CAMPAIGN: return WEIGHT_SMEAR_CAMPAIGN * (Campaign.Current.GetCampaignBehavior<FactionManagerBehavior>()
                    .GetFactionsInKingdom(target).Any(f => f.IsIdeology && f.Mood < 0) ? 2 : 1);
                case ACTION_FUND_DISSENT: return WEIGHT_FUND_DISSENT * (target.Clans.Any(c => PotentialDissident(c, target)
                    && RebellionIntentCalculator.Assess(c).Total >= BellumCivileOptions.RebelliousIntentThreshold * 0.6f) ? 2 : 1);
                case ACTION_FOREIGN_ADVISORS: return WEIGHT_FOREIGN_ADVISORS * (target.Armies.Any(a => a.Cohesion < 60) ? 2 : 1);
                case ACTION_WAR_CHEST: return WEIGHT_WAR_CHEST * (target.Leader.Gold < AI_MIN_RESERVE_GOLD ? 2 : 1);
                case ACTION_BUY_OUT_CONTRACTS: return WEIGHT_BUY_OUT_CONTRACTS;
                case ACTION_EXPEDITIONARY_MERCENARIES: return WEIGHT_EXPEDITIONARY_MERCS * (target.CurrentTotalStrength < victim.CurrentTotalStrength ? 2 : 1);
                default: return WEIGHT_ORCHESTRATE_DEFECTION;
            }
        }

        private static bool PotentialDissident(Clan clan, Kingdom realm) => clan != realm.RulingClan && !clan.IsEliminated
            && !clan.IsUnderMercenaryService && !clan.IsMinorFaction && clan.Leader?.IsAlive == true;

        internal static bool WouldDefect(int relation, float intent, float threshold) => relation < 0 && intent >= threshold * 0.75f;

        private static Clan Defector(Kingdom realm)
        {
            var manager = Campaign.Current.GetCampaignBehavior<FactionManagerBehavior>();
            return realm.Clans.Where(c => c != Clan.PlayerClan && PotentialDissident(c, realm)
                    && c.Leader.GetRelation(realm.Leader) < 0 && manager?.IsClanPacified(c) != true)
                .Select(c => new { Clan = c, Intent = RebellionIntentCalculator.Assess(c).Total })
                .Where(x => WouldDefect(x.Clan.Leader.GetRelation(realm.Leader), x.Intent, BellumCivileOptions.RebelliousIntentThreshold))
                .OrderByDescending(x => x.Intent).FirstOrDefault()?.Clan;
        }
    }
}
