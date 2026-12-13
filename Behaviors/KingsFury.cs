using System.Collections.Generic;
using System.Linq;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    public partial class FactionManagerBehavior
    {
        private Dictionary<Clan, FuryService> _furyService = new Dictionary<Clan, FuryService>();
        private static int FuryDay => (int)CampaignTime.Now.ToDays;

        private static bool OwesService(Clan house, Kingdom realm) =>
            NobleClanEligibilityHelper.IsLiveNobleClan(house) && house.Kingdom == realm && house != realm.RulingClan;

        private FuryService ServiceFor(Clan house, Kingdom realm, int day)
        {
            if (_furyService.TryGetValue(house, out var record) && record?.Realm == realm) return record;
            record = new FuryService { House = house, Realm = realm, LastDay = day, ReviewDay = day + FuryService.Period };
            _furyService[house] = record;
            return record;
        }

        private void StartFuryReview(IFaction first, IFaction second, DeclareWarAction.DeclareWarDetail detail)
        {
            if (!(first is Kingdom a) || !(second is Kingdom b)) return;
            var crown = GetFactionByRebelKingdom(a)?.ParentKingdom == b ? b
                : GetFactionByRebelKingdom(b)?.ParentKingdom == a ? a : null;
            if (crown == null) return;
            foreach (var clan in crown.Clans)
                if (OwesService(clan, crown)) ServiceFor(clan, crown, FuryDay);
        }

        private void EndFuryReview(Kingdom a, Kingdom b)
        {
            if (a == null || b == null || _furyService.Count == 0) return;
            foreach (var crown in new[] { a, b })
            {
                if (!_furyService.Values.Any(r => r?.Realm == crown)) continue;
                var opponent = crown == a ? b : a;
                if (!_activeFactions.Any(f => f.ParentKingdom == crown && TryGetLiveRebelKingdom(f, out var rebels)
                    && rebels != opponent && rebels.IsAtWarWith(crown)))
                    foreach (var clan in _furyService.Where(p => p.Value?.Realm == crown).Select(p => p.Key).ToList())
                        _furyService.Remove(clan);
            }
        }

        private void ReviewFuryService()
        {
            var fronts = new Dictionary<Kingdom, HashSet<Kingdom>>();
            foreach (var f in _activeFactions)
            {
                if (f.IsIdeology || !TryGetLiveRebelKingdom(f, out var rebels)
                    || f.ParentKingdom.IsEliminated || !rebels.IsAtWarWith(f.ParentKingdom)) continue;
                if (!fronts.TryGetValue(f.ParentKingdom, out var enemies))
                    fronts[f.ParentKingdom] = enemies = new HashSet<Kingdom>();
                enemies.Add(rebels);
            }

            if (fronts.Count == 0) { _furyService.Clear(); return; }
            foreach (var pair in _furyService.ToList())
                if (pair.Value?.Realm == null || !fronts.ContainsKey(pair.Value.Realm) || !OwesService(pair.Key, pair.Value.Realm))
                    _furyService.Remove(pair.Key);
            int day = FuryDay;
            var orders = Campaign.Current.GetCampaignBehavior<RoyalArmyOrdersBehavior>();
            foreach (var front in fronts)
            {
                Kingdom realm = front.Key;
                Hero ruler = realm.RulingClan?.Leader;
                if (ruler == null) continue;
                float severity = FuryService.Severity(ruler.GetTraitLevel(DefaultTraits.Calculating),
                    ruler.GetTraitLevel(DefaultTraits.Mercy), front.Value.Count > 1);
                foreach (var house in realm.Clans)
                {
                    if (!OwesService(house, realm)) continue;
                    var record = ServiceFor(house, realm, day);
                    bool assigned = house == Clan.PlayerClan &&
                        Campaign.Current.GetCampaignBehavior<MarshalCampaignBehavior>()?.HasCivilAssignment(realm) == true;
                    bool paused = !assigned && InspectDuty(record, front.Value, orders, day);
                    float mood = GetIdeologicalFaction(house)?.Mood ?? 0;
                    int points = record.Review(day, mood, severity, paused, assigned, out bool warning);
                    if (warning && house == Clan.PlayerClan)
                    {
                        var text = new TextObject("{=BC_FuryWarning}A messenger from {RULER} brings word that your house's absence from the campaign against the rebels has not gone unnoticed.");
                        text.SetTextVariable("RULER", ruler.Name);
                        BellumCivileNotifications.ShowPersonal(text.ToString(), BellumNotificationColors.Warning);
                    }
                    if (points != 0) ApplyFuryVerdict(house, ruler, points, record.Persistent(mood));
                }
            }
        }

        private static bool InspectDuty(FuryService record, HashSet<Kingdom> rebels, RoyalArmyOrdersBehavior orders, int day)
        {
            bool paused = false;
            bool fit = false;
            foreach (var component in record.House.WarPartyComponents)
            {
                var party = component?.MobileParty;
                if (party?.IsActive != true || party.LeaderHero == null) continue;
                if (!party.LeaderHero.IsWounded && !party.LeaderHero.IsPrisoner) fit = true;
                var army = party.Army;
                var leader = army?.LeaderParty ?? party;
                var order = orders?.Find(army);
                if (order != null) paused = true;
                var siege = party.SiegeEvent ?? party.CurrentSettlement?.SiegeEvent;
                if (siege?.BesiegedSettlement != null)
                {
                    var foe = siege.BesiegedSettlement.MapFaction == record.Realm
                        ? siege.BesiegerCamp?.MapFaction : siege.BesiegedSettlement.MapFaction;
                    if (foe is Kingdom enemy && rebels.Contains(enemy)) record.Credit(2, day);
                    else if (foe != null && record.Realm.IsAtWarWith(foe)) paused = true;
                }
                var target = army?.AiBehaviorObject as Settlement ?? leader.TargetSettlement;
                var targetParty = army?.AiBehaviorObject as MobileParty ?? leader.TargetParty;
                if (targetParty != null && !targetParty.IsLordParty) targetParty = null;
                var opponent = order?.Enemy ?? target?.SiegeEvent?.BesiegerCamp?.MapFaction as Kingdom;
                if (opponent == null || opponent == record.Realm)
                    opponent = targetParty?.MapFaction as Kingdom ?? target?.MapFaction as Kingdom;
                if (opponent == null || !record.Realm.IsAtWarWith(opponent)) continue;
                if (!rebels.Contains(opponent)) paused = true;
                else if (army != null) record.Credit(1, day);
            }
            return paused || (!fit && !record.House.Heroes.Any(h =>
                h.IsAlive && h.IsActive && !h.IsChild && !h.IsWounded && !h.IsPrisoner && !h.IsNoncombatant
                && h.GovernorOf == null && h.CanLeadParty()));
        }

        private void RecordFuryBattle(MapEvent battle)
        {
            if (battle?.Winner == null || (!battle.IsFieldBattle && !battle.IsSiegeAssault && !battle.IsSiegeOutside)) return;
            if (_furyService.Count == 0) return;
            RecordFurySide(battle, battle.AttackerSide, battle.DefenderSide);
            RecordFurySide(battle, battle.DefenderSide, battle.AttackerSide);
        }

        private void RecordFurySide(MapEvent battle, MapEventSide side, MapEventSide opposition)
        {
            if (!(side.MapFaction is Kingdom realm) || !(opposition.MapFaction is Kingdom enemy)
                || !_furyService.Values.Any(r => r?.Realm == realm)) return;
            bool rebel = GetFactionByRebelKingdom(enemy)?.ParentKingdom == realm;
            if (!rebel && !realm.IsAtWarWith(enemy)) return;
            if (battle.IsFieldBattle && !opposition.Parties.Any(p => p.Party?.MobileParty?.IsLordParty == true)) return;
            int strength = opposition.Parties.Where(p => p.Party?.MapFaction == enemy).Sum(p => p.HealthyManCountAtStart);
            bool major = MarshalCampaignBehavior.MajorEngagement(strength);
            bool victory = battle.Winner == side;
            bool capture = battle.IsSiegeAssault && side == battle.AttackerSide;
            int day = FuryDay;
            foreach (var participant in side.Parties)
            {
                var party = participant.Party?.MobileParty;
                if (party?.IsLordParty != true || !OwesService(party.ActualClan, realm)) continue;
                var record = ServiceFor(party.ActualClan, realm, day);
                if (rebel) record.Credit(FuryService.BattleCredit(victory, capture, strength), day);
                else record.ForeignBattle = true;
                if (!victory && (major || battle.IsSiegeAssault)) record.RecoverUntil = day + 7;
            }
        }

        private static void ApplyFuryVerdict(Clan house, Hero ruler, int points, bool persistent)
        {
            int change = DynamicRelationBehavior.Instance?.LimitFuryChange(house.Leader, ruler, points) ?? points;
            if (change == 0) return;
            RelationMemoryService.ApplyChangeWithDefaultDuration(house.Leader, ruler, change, false,
                change > 0 ? RelationMemorySources.CivilWarLoyalty : RelationMemorySources.CivilWarApathy,
                RelationMemoryScope.Personal);
            if (house != Clan.PlayerClan) return;
            var text = points == 3
                ? new TextObject("{=BC_FuryVictory}{RULER} has praised your house for its part in the victory over the rebels. (+{VALUE} Relation)")
                : points > 0
                    ? new TextObject("{=BC_FuryService}{RULER} recognizes the service of your house in the struggle against the rebels. (+{VALUE} Relation)")
                    : persistent
                        ? new TextObject("{=BC_FuryDisloyal}{RULER} has begun to question your loyalty. While others shed blood in defence of the realm, your house stands idle. ({VALUE} Relation)")
                        : new TextObject("{=BC_FuryNeglect}{RULER} grows impatient with your house's failure to take up arms against the rebellion. ({VALUE} Relation)");
            text.SetTextVariable("RULER", ruler.Name);
            text.SetTextVariable("VALUE", change);
            BellumCivileNotifications.ShowPersonal(text.ToString(), change > 0 ? BellumNotificationColors.Success : BellumNotificationColors.Warning);
        }
    }
}
