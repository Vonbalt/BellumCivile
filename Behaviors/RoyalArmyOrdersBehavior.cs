using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Map;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.SaveSystem;

namespace BellumCivile
{
    internal enum RoyalCommand { Besiege, Raid, Reinforce, Patrol, Support }

    internal static class RoyalMessenger
    {
        internal static double Duration(float distance, int cap) =>
            float.IsNaN(distance) || distance < 0 ? cap : Math.Min(cap, distance / 120d);

        internal static double TravelDays(Hero other)
        {
            int cap = BellumCivileOptions.MessengerTravelDays;
            if (cap <= 0) return 0;
            var from = Hero.MainHero.GetCampaignPosition();
            var to = other?.GetCampaignPosition() ?? CampaignVec2.Invalid;
            return Duration(from == CampaignVec2.Invalid || to == CampaignVec2.Invalid ? -1 : from.Distance(to), cap);
        }
    }

    internal sealed class RoyalArmyOrder
    {
        [SaveableField(1)] internal Army Army;
        [SaveableField(2)] internal Hero Commander;
        [SaveableField(3)] internal Kingdom Realm;
        [SaveableField(4)] internal Kingdom Enemy;
        [SaveableField(5)] internal Settlement Target;
        [SaveableField(6)] internal double Deadline;
        [SaveableField(7)] internal double WeakSince = -1;
        [SaveableField(8)] internal Hero Issuer;
        // Null on siege orders, including those saved before raid orders existed.
        [SaveableField(9)] internal List<string> RemainingVillages;
        [SaveableField(10)] internal Settlement RaidTarget;
        [SaveableField(11)] internal Kingdom FriendlyRealm;
        [SaveableField(12)] internal bool Patrol;
        [SaveableField(13)] internal bool OnStation;
        [SaveableField(14)] internal Settlement PatrolStop;
        [SaveableField(15)] internal List<string> VisitedVillages;
        [SaveableField(16)] internal double PatrolDeparture;
        [SaveableField(17)] internal bool Relieving;
        [SaveableField(18)] internal Army SupportedArmy;
        [SaveableField(19)] internal double DeliveryDay;
        [SaveableField(20)] internal int ReservedInfluence;
        [SaveableField(21)] internal Clan PayingClan;
        [SaveableField(22)] internal bool IsTestOrder;
        internal bool IsSupport => SupportedArmy != null;
        internal bool IsDefensive => FriendlyRealm != null;
        internal RoyalCommand Command => IsSupport ? RoyalCommand.Support : IsDefensive ? (Patrol ? RoyalCommand.Patrol : RoyalCommand.Reinforce)
            : IsRaid ? RoyalCommand.Raid : RoyalCommand.Besiege;
        internal bool IsRaid => RemainingVillages != null;
        internal Settlement Destination => IsRaid ? RaidTarget : Patrol && !Relieving && PatrolStop != null ? PatrolStop : Target;
        // Native strategic selection disbands an army leader choosing EscortParty, even with DoNotChangeBehavior.
        internal const AiBehavior SupportMovement = AiBehavior.GoAroundParty;
        internal AiBehavior Movement => IsSupport ? SupportMovement : Relieving ? AiBehavior.DefendSettlement
            : IsDefensive ? (Patrol ? AiBehavior.PatrolAroundPoint : AiBehavior.GoToSettlement)
            : IsRaid ? AiBehavior.RaidSettlement : AiBehavior.BesiegeSettlement;
        internal string LastStatus;
    }
}

namespace BellumCivile.Behaviors
{
    internal sealed class RoyalArmyOrdersBehavior : CampaignBehaviorBase
    {
        internal const int SiegeDays = 30;
        internal const int RaidDays = 15;
        internal const int TransitDays = 15;
        internal const int DutyDays = 15;
        private const double PatrolWatchDays = 1d;
        private readonly Dictionary<Army, RoyalArmyOrder> _orders = new Dictionary<Army, RoyalArmyOrder>();
        private readonly Dictionary<Army, RoyalArmyOrder> _pending = new Dictionary<Army, RoyalArmyOrder>();
        // The current external commander suppresses native strategic selection entirely.
        private readonly bool _externalCommander = AppDomain.CurrentDomain.GetAssemblies()
            .Any(a => a.GetName().Name == "BannerlordMilitaryAIOverhaul");

        public override void RegisterEvents()
        {
            CampaignEvents.AiHourlyTickEvent.AddNonSerializedListener(this, PrioritizeOrder);
            CampaignEvents.HourlyTickEvent.AddNonSerializedListener(this, Review);
            CampaignEvents.ArmyDispersed.AddNonSerializedListener(this, OnDispersed);
            CampaignEvents.MakePeace.AddNonSerializedListener(this, OnPeace);
            CampaignEvents.VillageLooted.AddNonSerializedListener(this, OnLooted);
            CampaignEvents.OnSettlementOwnerChangedEvent.AddNonSerializedListener(this, OnOwnerChanged);
        }

        public override void SyncData(IDataStore store)
        {
            var saved = store.IsSaving ? _orders.Values.ToList() : null;
            store.SyncData("BC_RoyalArmyOrders", ref saved);
            var messages = store.IsSaving ? _pending.Values.ToList() : null;
            store.SyncData("BC_RoyalMessengers", ref messages);
            if (!store.IsLoading) return;
            _orders.Clear();
            _pending.Clear();
            if (messages != null)
                foreach (var message in messages)
                    if (message?.Army != null) _pending[message.Army] = message;
            if (saved == null) return;
            foreach (var order in saved)
                if (order?.Army != null && (order.Target != null || order.IsSupport) && order.Commander != null
                    && order.Realm != null && (order.Enemy != null || order.IsDefensive) && order.Issuer != null)
                    _orders[order.Army] = order;
        }

        internal static int Price(bool marshal, float? mood)
        {
            if (marshal) return 50;
            if (mood >= BellumCivileConstants.ArmyMoodContent) return 75;
            if (mood >= BellumCivileConstants.MoodThresholdHappy) return 90;
            if (mood <= BellumCivileConstants.ArmyMoodFurious) return 150;
            return mood < BellumCivileConstants.MoodThresholdUnhappy ? 125 : 100;
        }

        internal int Cost(Army army)
        {
            Clan clan = army.LeaderParty.LeaderHero.Clan;
            bool marshal = Campaign.Current.GetCampaignBehavior<PrivyCouncilBehavior>()
                ?.HoldsExistingOffice(clan, PrivyCouncilOffice.Marshal) == true
                && PrivyCouncilBehavior.CanPerformCouncilDuties(clan);
            return Price(marshal, marshal ? (float?)null : Campaign.Current.GetCampaignBehavior<FactionManagerBehavior>()
                ?.GetIdeologicalFaction(clan)?.Mood);
        }

        internal const int CohesionBoost = 10;

        internal static bool CanBoost(float cohesion) => cohesion >= 0 && (int)cohesion + CohesionBoost <= 100;

        internal static int BoostPrice(Army army) => army?.LeaderParty?.LeaderHero?.Clan == null ? 0
            : Math.Max(0, Campaign.Current.Models.ArmyManagementCalculationModel.GetCohesionBoostInfluenceCost(army, CohesionBoost));

        internal static TextObject BoostBlock(Army army, int price)
        {
            if (!BellumCivileOptions.EnableRoyalArmyCommands || army?.Kingdom == null || army.Kingdom != Clan.PlayerClan.Kingdom
                || Clan.PlayerClan.IsUnderMercenaryService || !ActiveArmy(army))
                return new TextObject("{=BC_Orders_BoostRealm}Only the ruler and sworn vassals may support another army of the realm.");
            if (army.LeaderParty.MapEvent != null)
                return new TextObject("{=BC_Orders_BoostBattle}You cannot bolster an army while it is in battle.");
            if (!CanBoost(army.Cohesion))
                return new TextObject("{=BC_Orders_BoostFull}This army already has more than 90 cohesion.");
            if (Clan.PlayerClan.Influence < price)
                return new TextObject("{=BC_Orders_BoostFunds}You need {COST} influence to bolster this army.").SetTextVariable("COST", price);
            return null;
        }

        internal static bool Boost(Army army, int quoted)
        {
            if (BoostBlock(army, quoted) != null || quoted != BoostPrice(army)) return false;
            float before = army.Cohesion;
            // Native boosts charge the commander. Keep the boost counter, but bill the sponsor separately.
            float gain = Math.Min(CohesionBoost, 100f - before);
            if (army.LeaderParty.LeaderHero.Clan.Influence < 0)
                army.Cohesion += gain; // Even a zero-cost native boost fails for a commander in debt.
            else
                army.BoostCohesionWithInfluence(gain, 0);
            if (army.Cohesion <= before) return false;
            ChangeClanInfluenceAction.Apply(Clan.PlayerClan, -quoted);
            return true;
        }

        private static bool CanDirect(Kingdom realm)
        {
            Hero issuer = Hero.MainHero;
            Clan clan = issuer?.Clan;
            return realm != null && clan?.Kingdom == realm && clan.Leader == issuer
                && ArmySummonsEligibilityHelper.HasRoyalArmyCommand(clan, existingCouncilOnly: true);
        }

        private static bool IsRulerLed(Kingdom realm, Hero commander) => commander != null && commander == realm.Leader;

        private static bool InCommand(Army army) => ActiveArmy(army) && CanDirect(army.Kingdom)
            && !IsRulerLed(army.Kingdom, army.LeaderParty.LeaderHero);

        private static bool ActiveArmy(Army army) => army?.Kingdom != null
            && army.Kingdom.Armies.Contains(army) && !army.IsDispersing
            && army.LeaderParty != null && army.LeaderParty != MobileParty.MainParty
            && army.LeaderParty.IsActive && army.LeaderParty.Army == army
            && army.LeaderParty.LeaderHero?.Clan?.Kingdom == army.Kingdom;

        private bool Current(RoyalArmyOrder order) => CampaignTime.Now.ToDays < order.Deadline && Valid(order);

        private bool Valid(RoyalArmyOrder order) => BellumCivileOptions.EnableRoyalArmyCommands && !_externalCommander
            && (order.IsTestOrder ? !order.IsSupport && ActiveArmy(order.Army) : InCommand(order.Army))
            && order.Issuer == Hero.MainHero && order.Army.Kingdom == order.Realm
            && order.Commander == order.Army.LeaderParty.LeaderHero && (order.IsSupport || order.Target != null)
            && (order.IsSupport ? order.SupportedArmy.Kingdom == order.FriendlyRealm && ValidSupport(order.Army, order.SupportedArmy)
                : order.IsDefensive
                ? order.Target.MapFaction == order.FriendlyRealm && CanProtect(order.Realm, order.FriendlyRealm, order.Patrol)
                : order.Enemy != null && order.Realm.IsAtWarWith(order.Enemy) && order.Target.MapFaction == order.Enemy);

        internal static bool CanProtect(Kingdom realm, Kingdom host, bool patrol)
        {
            if (realm == null || host == null || host.IsEliminated) return false;
            if (host != realm && (patrol || !realm.AlliedKingdoms.Contains(host) || realm.IsAtWarWith(host))) return false;
            foreach (var faction in realm.FactionsAtWarWith)
                if (faction is Kingdom enemy && !enemy.IsEliminated && (realm == host || host.IsAtWarWith(enemy)))
                    return true;
            return false;
        }

        internal static bool CanRelieve(Kingdom realm, IFaction besieger) =>
            besieger != null && realm.IsAtWarWith(besieger);

        internal static TextObject SiegeBlock(Kingdom realm, Settlement target, bool newPatrol)
        {
            if (!target.IsUnderSiege) return null;
            if (newPatrol)
                return new TextObject("{=BC_Orders_Besieged}This stronghold is under siege. Send reinforcements to relieve it before ordering a patrol.");
            var enemy = target.SiegeEvent?.BesiegerCamp?.MapFaction;
            return CanRelieve(realm, enemy) ? null
                : new TextObject("{=BC_Orders_NeutralSiege}We cannot relieve {TARGET} unless we are at war with the besiegers.").SetTextVariable("TARGET", target.Name);
        }

        internal bool HasOrder(Army army) => army != null && _orders.TryGetValue(army, out var order) && Current(order);
        internal RoyalArmyOrder Find(Army army) => HasOrder(army) ? _orders[army] : null;

        internal static bool Locked(MobileParty party) => party.MapEvent != null || party.SiegeEvent != null
            || party.CurrentSettlement?.IsUnderSiege == true || party.IsTransitionInProgress
            || party.Ai.IsDisabled || party.Ai.DoNotMakeNewDecisions;

        internal TextObject Block(Army army, bool withdraw = false, bool defensive = false)
        {
            if (!CanDirect(Hero.MainHero?.Clan?.Kingdom))
                return new TextObject("{=BC_Orders_Ruler}Only the ruler or the serving Marshal may issue orders to the armies of the realm.");
            if (!BellumCivileOptions.EnableRoyalArmyCommands || !ActiveArmy(army) || army.Kingdom != Hero.MainHero.Clan.Kingdom)
                return new TextObject("{=BC_Orders_Invalid}Select another commander serving your realm.");
            if (IsRulerLed(army.Kingdom, army.LeaderParty.LeaderHero))
                return new TextObject("{=BC_Orders_RulerLed}The Marshal cannot issue orders to an army led by the ruler.");
            if (_externalCommander)
                return new TextObject("{=BC_Orders_External}Military AI Overhaul is directing these armies. Marching orders require a compatible commander.");
            if (withdraw) return null;
            if (Pending(army) != null)
                return new TextObject("{=BC_Rider_Pending}A reply is still expected. Recall the messenger before sending another order.");
            if (defensive && !CanProtect(army.Kingdom, army.Kingdom, false))
                return new TextObject("{=BC_Orders_NoWar}The realm is not at war with another kingdom.");
            if (!defensive && !army.Kingdom.FactionsAtWarWith.OfType<Kingdom>().Any(k => !k.IsEliminated && k.Fiefs.Count > 0))
                return new TextObject("{=BC_Orders_Peace}There are no enemy strongholds to besiege.");
            int price = Cost(army);
            return Clan.PlayerClan.Influence < price
                ? new TextObject("{=BC_Orders_Funds}You need {COST} influence to issue these orders.").SetTextVariable("COST", price)
                : null;
        }

        private static bool Supplied(MobileParty party, bool accepting, bool raid = false)
        {
            // Native siege scoring averages the provisions of parties actually marching together.
            long days = party.GetNumDaysForFoodToLast();
            foreach (var attached in party.AttachedParties) days += attached.GetNumDaysForFoodToLast();
            var model = Campaign.Current.Models.MobilePartyAIModel;
            float minimum = !accepting ? 1f : raid ? model.NeededFoodsInDaysThresholdForRaid : model.NeededFoodsInDaysThresholdForSiege;
            return !party.Party.IsStarving && days >= minimum * (party.AttachedParties.Count + 1);
        }

        private static bool StrongEnough(Army army, Settlement target)
        {
            float power = army.IsWaitingForArmyMembers()
                ? army.Parties.Sum(p => p.Party.EstimatedStrength) : army.EstimatedStrength;
            float score = Campaign.Current.Models.TargetScoreCalculatingModel.GetTargetScoreForFaction(
                target, target.IsVillage ? Army.ArmyTypes.Raider : Army.ArmyTypes.Besieger, army.LeaderParty, power);
            return score > 0 && !float.IsInfinity(score);
        }

        internal static bool RaidAvailable(Village village, Kingdom enemy) =>
            village.VillageState == Village.VillageStates.Normal && village.Settlement.MapFaction == enemy
            && village.Settlement.Party.MapEvent == null;

        private static bool Reachable(MobileParty party, Settlement target) =>
            !party.IsCurrentlyAtSea && party.HasLandNavigationCapability &&
            TownPartyPositionHelper.CanReachLandPoint(party.CurrentSettlement?.GatePosition ?? party.Position,
                target.IsVillage ? target.Position : target.GatePosition, TownPartyPositionHelper.LongRangePathDistance);

        private static bool SelectVillage(RoyalArmyOrder order)
        {
            var party = order.Army.LeaderParty;
            order.RaidTarget = order.Target.BoundVillages
                .Where(v => order.RemainingVillages.Contains(v.Settlement.StringId) && RaidAvailable(v, order.Enemy))
                .Select(v => v.Settlement).OrderBy(v => v.Position.DistanceSquared(party.Position))
                .FirstOrDefault(v => Reachable(party, v) && StrongEnough(order.Army, v));
            return order.RaidTarget != null;
        }

        private static bool ValidSupport(Army army, Army target) => target != null && army != target
            && !target.IsDispersing && target.LeaderParty?.IsActive == true && target.LeaderParty.Army == target
            && target.LeaderParty.LeaderHero != null && CanProtect(army.Kingdom, target.Kingdom, false)
            && target.Kingdom.Armies.Contains(target);

        internal bool WouldLoop(Army army, Army target)
        {
            for (int remaining = _orders.Count; target != null; remaining--)
            {
                if (target == army || remaining < 0) return true;
                if (!_orders.TryGetValue(target, out var next)) break;
                target = next.SupportedArmy;
            }
            return false;
        }

        internal IEnumerable<Army> SupportTargets(Army army) =>
            new[] { army.Kingdom }.Concat(army.Kingdom.AlliedKingdoms)
                .SelectMany(k => k.Armies).Where(a => ValidSupport(army, a) && !WouldLoop(army, a));

        internal RoyalArmyOrder Pending(Army army) =>
            army != null && _pending.TryGetValue(army, out var message) ? message : null;

        private TextObject Dispatch(RoyalArmyOrder order, int cost)
        {
            double days = RoyalMessenger.TravelDays(order.Commander);
            order.DeliveryDay = CampaignTime.Now.ToDays + days;
            order.PayingClan = Clan.PlayerClan;
            order.ReservedInfluence = cost;
            _pending.Add(order.Army, order);
            ChangeClanInfluenceAction.Apply(order.PayingClan, -cost);
            if (days <= 0 && !Locked(order.Army.LeaderParty)) Deliver(order);
            else Chat(new TextObject("{=BC_Rider_Sent}A messenger rides to {COMMANDER} with your orders.")
                .SetTextVariable("COMMANDER", order.Commander.Name));
            return null;
        }

        internal static bool Waiting(double now, double arrival, bool busy) =>
            now < arrival || (busy && now < arrival + 3d);

        private void Deliver(RoyalArmyOrder order)
        {
            if (Pending(order.Army) != order) return;
            if (!Valid(order) || order.PayingClan != Clan.PlayerClan ||
                (order.IsSupport && WouldLoop(order.Army, order.SupportedArmy)))
            {
                CancelMessage(order, true);
                return;
            }
            bool busy = Locked(order.Army.LeaderParty);
            if (Waiting(CampaignTime.Now.ToDays, order.DeliveryDay, busy)) return;
            var failure = busy
                ? new TextObject("{=BC_Rider_Unable}{COMMANDER} sends word that the army is still engaged and cannot carry out your orders.").SetTextVariable("COMMANDER", order.Commander.Name)
                : order.IsSupport ? AcceptSupport(order) : AcceptSettlement(order);
            if (failure == null) return;
            CancelMessage(order, false);
            Fail(failure);
        }

        private void Activate(RoyalArmyOrder order)
        {
            _pending.Remove(order.Army);
            _orders[order.Army] = order;
            if (order.ReservedInfluence != 0)
                ChangeClanInfluenceAction.Apply(order.Commander.Clan, order.ReservedInfluence);
            order.ReservedInfluence = 0;
            order.PayingClan = null;
        }

        private void CancelMessage(RoyalArmyOrder order, bool notify)
        {
            if (!_pending.Remove(order.Army)) return;
            if (order.PayingClan != null && !order.PayingClan.IsEliminated)
                ChangeClanInfluenceAction.Apply(order.PayingClan, order.ReservedInfluence);
            if (notify && order.Issuer == Hero.MainHero)
                Chat(new TextObject("{=BC_Rider_Cancelled}Your messenger returns. Circumstances have overtaken your orders to {COMMANDER}.")
                    .SetTextVariable("COMMANDER", order.Commander.Name));
        }

        internal TextObject IssueSupport(Army army, Hero commander, Army target, int quotedCost)
        {
            var block = Block(army, defensive: true);
            if (block != null) return block;
            var party = army.LeaderParty;
            if (party.LeaderHero != commander || Cost(army) != quotedCost || !ValidSupport(army, target)
                || WouldLoop(army, target) || Find(army)?.SupportedArmy == target)
                return new TextObject("{=BC_Orders_Changed}The circumstances have changed. Review your orders before sending a messenger.");
            return Dispatch(new RoyalArmyOrder { Army = army, Commander = commander, Realm = army.Kingdom,
                Issuer = Hero.MainHero, SupportedArmy = target, FriendlyRealm = target.Kingdom }, quotedCost);
        }

        private TextObject AcceptSupport(RoyalArmyOrder order)
        {
            var army = order.Army;
            var party = army.LeaderParty;
            var commander = order.Commander;
            var target = order.SupportedArmy;
            if (!Supplied(party, false))
                return new TextObject("{=BC_Orders_NoFood}{COMMANDER} sends word that the army must lay in fresh supplies before it can march.").SetTextVariable("COMMANDER", commander.Name);
            var other = target.LeaderParty;
            if (other.IsCurrentlyAtSea || party.IsCurrentlyAtSea || !party.HasLandNavigationCapability ||
                !TownPartyPositionHelper.CanReachLandPoint(party.CurrentSettlement?.GatePosition ?? party.Position,
                    other.CurrentSettlement?.GatePosition ?? other.Position, TownPartyPositionHelper.LongRangePathDistance))
                return new TextObject("{=BC_Orders_SupportRoute}{COMMANDER} reports that no road is open to {ARMY}.").SetTextVariable("COMMANDER", commander.Name).SetTextVariable("ARMY", target.Name);

            order.Deadline = CampaignTime.Now.ToDays + TransitDays;
            Activate(order);
            party.Ai.RethinkAtNextHourlyTick = true;
            Chat(new TextObject("{=BC_Orders_SupportAccepted}{COMMANDER} will ride to join {ARMY} and lend aid in battle for {DAYS} days from the rendezvous.")
                .SetTextVariable("COMMANDER", commander.Name).SetTextVariable("ARMY", target.Name).SetTextVariable("DAYS", DutyDays));
            ReviewSupport(order, CampaignTime.Now.ToDays);
            return null;
        }

        internal TextObject Issue(Army army, Hero commander, Kingdom targetRealm, Settlement target, int quotedCost, RoyalCommand command)
        {
            bool defensive = command == RoyalCommand.Reinforce || command == RoyalCommand.Patrol;
            bool patrol = command == RoyalCommand.Patrol;
            var block = Block(army, defensive: defensive);
            if (block != null) return block;
            var party = army.LeaderParty;
            if (party.LeaderHero != commander || Cost(army) != quotedCost || targetRealm == null
                || (defensive ? !CanProtect(army.Kingdom, targetRealm, patrol) : !army.Kingdom.IsAtWarWith(targetRealm))
                || target == null || !target.IsFortification || target.MapFaction != targetRealm
                || (Find(army) is RoyalArmyOrder current && current.Target == target && current.Command == command))
                return new TextObject("{=BC_Orders_Changed}The circumstances have changed. Review your orders before sending a messenger.");
            return Dispatch(SettlementOrder(army, commander, targetRealm, target, command), quotedCost);
        }

        private static RoyalArmyOrder SettlementOrder(Army army, Hero commander, Kingdom targetRealm, Settlement target, RoyalCommand command)
        {
            bool defensive = command == RoyalCommand.Reinforce || command == RoyalCommand.Patrol;
            return new RoyalArmyOrder { Army = army, Commander = commander, Realm = army.Kingdom,
                Issuer = Hero.MainHero, Enemy = defensive ? null : targetRealm, FriendlyRealm = defensive ? targetRealm : null,
                Patrol = command == RoyalCommand.Patrol, Target = target, RemainingVillages = command == RoyalCommand.Raid ? new List<string>() : null };
        }

        internal string IssueTestOrder(Hero commander, RoyalCommand command, Settlement destination)
        {
            if (!BellumCivileOptions.EnableRoyalArmyCommands) return "Error: Enable royal army commands first.";
            if (_externalCommander) return "Error: Military AI Overhaul is directing these armies.";
            var army = commander?.PartyBelongedTo?.Army;
            if (!ActiveArmy(army) || army.LeaderParty.LeaderHero != commander)
                return "Error: Choose the leader of an active AI army, not an attached party.";
            if (Pending(army) != null || _orders.ContainsKey(army))
                return "Error: This army already has orders or a messenger on the way.";
            if (army.LeaderParty.Ai == null || Locked(army.LeaderParty))
                return "Error: This army is engaged or cannot change its orders right now.";
            bool singleVillage = command == RoyalCommand.Raid && destination?.IsVillage == true;
            var target = singleVillage ? destination.Village?.Bound : destination;
            if (target?.IsFortification != true || !(target.MapFaction is Kingdom realm) || realm.IsEliminated)
                return "Error: Choose a town or castle held by a kingdom, or a bound village for a raid.";

            var order = SettlementOrder(army, commander, realm, target, command);
            order.IsTestOrder = true;
            if (!Valid(order))
                return order.Patrol ? "Error: Patrol your army's own kingdom during a war."
                    : order.IsDefensive ? "Error: Reinforce your army's kingdom or an ally fighting a common enemy."
                    : "Error: The target must belong to a kingdom at war with this army.";
            if (singleVillage) order.RemainingVillages.Add(destination.StringId);
            var reason = AcceptSettlement(order);
            return reason != null ? $"Error: {reason}"
                : $"{commander.Name}: {command} {destination.Name} (first destination: {order.Destination.Name}). No influence spent.";
        }

        private TextObject AcceptSettlement(RoyalArmyOrder order)
        {
            var army = order.Army;
            var party = army.LeaderParty;
            var commander = order.Commander;
            var target = order.Target;
            var targetRealm = order.FriendlyRealm ?? order.Enemy;
            bool defensive = order.IsDefensive, patrol = order.Patrol, raid = order.IsRaid;
            if (raid && !commander.CanRaid)
                return new TextObject("{=BC_Orders_NoRaid}{COMMANDER} refuses to put villages to the torch.").SetTextVariable("COMMANDER", commander.Name);
            if (defensive && SiegeBlock(army.Kingdom, target, patrol) is TextObject siegeBlock)
                return siegeBlock;
            if (!raid && party.CurrentSettlement != target && !Reachable(party, target))
                return new TextObject("{=BC_Orders_Route}{COMMANDER} reports that no road lies open to {TARGET}.").SetTextVariable("COMMANDER", commander.Name).SetTextVariable("TARGET", target.Name);
            if (defensive && !Supplied(party, false))
                return new TextObject("{=BC_Orders_NoFood}{COMMANDER} sends word that the army must lay in fresh supplies before it can march.").SetTextVariable("COMMANDER", commander.Name);
            if (!defensive && !Supplied(party, true, raid))
                return raid ? new TextObject("{=BC_Orders_RaidFood}{COMMANDER} reports that provisions are too scarce for a raid on the villages of {TARGET}.").SetTextVariable("COMMANDER", commander.Name).SetTextVariable("TARGET", target.Name)
                    : new TextObject("{=BC_Orders_Food}{COMMANDER} sends word that provisions will not last through a siege of {TARGET}.").SetTextVariable("COMMANDER", commander.Name).SetTextVariable("TARGET", target.Name);
            if (!defensive && !raid && !StrongEnough(army, target))
                return new TextObject("{=BC_Orders_Weak}{COMMANDER} regrets to inform you that the troops at hand are too few to besiege {TARGET}.").SetTextVariable("COMMANDER", commander.Name).SetTextVariable("TARGET", target.Name);

            int days = defensive ? TransitDays : raid ? RaidDays : SiegeDays;
            order.Relieving = defensive && target.IsUnderSiege;
            order.Deadline = CampaignTime.Now.ToDays + days;
            if (raid)
            {
                if (order.RemainingVillages.Count == 0)
                    order.RemainingVillages = target.BoundVillages.Where(v => RaidAvailable(v, targetRealm))
                        .Select(v => v.Settlement.StringId).Distinct().ToList();
                if (!SelectVillage(order))
                    return new TextObject("{=BC_Orders_NoVillage}{COMMANDER} reports that none of the villages around {TARGET} are within reach of the raiders.").SetTextVariable("COMMANDER", commander.Name).SetTextVariable("TARGET", target.Name);
            }
            Activate(order);
            party.Ai.RethinkAtNextHourlyTick = true;
            DirectMarch(order);
            if (order.IsTestOrder) return null;
            Chat((patrol ? new TextObject("{=BC_Orders_PatrolAccepted}{COMMANDER} will see to it that the roads around {TARGET} are patrolled for {DAYS} days upon arrival.")
                : order.Relieving ? new TextObject("{=BC_Orders_ReliefAccepted}{COMMANDER} has received your orders to relieve {TARGET} and hold it for {DAYS} days once the siege is lifted.")
                : defensive ? new TextObject("{=BC_Orders_ReinforceAccepted}{COMMANDER} will reinforce the garrison at {TARGET} and stand watch there for {DAYS} days upon arrival.")
                : raid ? new TextObject("{=BC_Orders_RaidAccepted}{COMMANDER} pledges to raid the villages of {TARGET} within {DAYS} days.")
                : new TextObject("{=BC_Orders_Accepted}{COMMANDER} pledges to take {TARGET} within {DAYS} days."))
                .SetTextVariable("COMMANDER", commander.Name).SetTextVariable("TARGET", target.Name).SetTextVariable("DAYS", defensive ? DutyDays : days));
            return null;
        }

        private static void Trace(RoyalArmyOrder order, string status)
        {
            if (order.LastStatus == status) return;
            order.LastStatus = status;
            var party = order.Army.LeaderParty;
            BellumCivileLogger.Log($"Royal {order.Movement}: commander={order.Commander.StringId}; target={order.Target?.StringId ?? order.SupportedArmy?.LeaderParty?.StringId}; status={status}; behavior={party?.DefaultBehavior}; destination={party?.TargetSettlement?.StringId ?? party?.TargetParty?.StringId}");
        }

        private static bool ReadyToMarch(RoyalArmyOrder order)
        {
            var party = order.Army.LeaderParty;
            string pause = Locked(party) ? "engaged or unavailable"
                : order.Army.IsWaitingForArmyMembers() ? "gathering"
                : party.IsCurrentlyAtSea || !party.HasLandNavigationCapability ? "off land"
                : !Supplied(party, false) ? "resupplying" : null;
            if (pause != null) Trace(order, pause);
            return pause == null;
        }

        // The army's gathering point must remain intact until the native muster finishes.
        private static void DirectMarch(RoyalArmyOrder order)
        {
            if (ReadyToMarch(order)) March(order);
        }

        private static void March(RoyalArmyOrder order)
        {
            var leader = order.Army.LeaderParty;
            var destination = order.Destination;
            if (order.IsDefensive && !order.Patrol && leader.CurrentSettlement == destination)
            {
                if (leader.DefaultBehavior != AiBehavior.Hold) leader.SetMoveModeHold();
                Trace(order, "holding");
                return;
            }
            if (leader.DefaultBehavior != order.Movement || leader.TargetSettlement != destination)
            {
                Trace(order, "redirecting");
                if (order.Relieving)
                    SetPartyAiAction.GetActionForDefendingSettlement(leader, destination, MobileParty.NavigationType.Default, false, false);
                else if (order.Patrol)
                    SetPartyAiAction.GetActionForPatrollingAroundSettlement(leader, destination, MobileParty.NavigationType.Default, false, false);
                else if (order.IsDefensive)
                    SetPartyAiAction.GetActionForVisitingSettlement(leader, destination, MobileParty.NavigationType.Default, false, false);
                else if (order.IsRaid)
                    SetPartyAiAction.GetActionForRaidingSettlement(leader, destination, MobileParty.NavigationType.Default, false, false);
                else
                    SetPartyAiAction.GetActionForBesiegingSettlement(leader, destination, MobileParty.NavigationType.Default, false);
            }
            Trace(order, leader.DefaultBehavior == order.Movement && leader.TargetSettlement == destination
                ? "marching" : "redirect deferred");
        }

        private static bool ValidVillage(RoyalArmyOrder order) => order.RaidTarget?.Village != null
            && order.RaidTarget.Village.Bound == order.Target && order.Commander.CanRaid
            && order.RemainingVillages.Contains(order.RaidTarget.StringId)
            && RaidAvailable(order.RaidTarget.Village, order.Enemy);

        private void OnLooted(Village village)
        {
            // Do not redirect an army from inside its map event. Review advances it once free.
            foreach (var order in _orders.Values)
                if (order.IsRaid && order.Target == village.Bound)
                    order.RemainingVillages.Remove(village.Settlement.StringId);
        }

        private static bool AtObjective(MobileParty party, RoyalArmyOrder order)
        {
            if (order.IsDefensive) return false;
            var battle = party.MapEvent;
            if (battle != null)
                return !battle.IsFinalized && battle.AttackerSide?.LeaderParty == party.Party
                    && (order.IsRaid ? battle.IsRaid : battle.IsSiegeAssault)
                    && battle.MapEventSettlement == order.Destination;

            return !order.IsRaid && party.BesiegerCamp != null
                && party.SiegeEvent?.BesiegedSettlement == order.Target;
        }

        // Native armies can join their own kingdom's siege camp. With allied armies
        // keep escorting instead of trying to start a second siege at their camp.
        private static Settlement SupportSiege(RoyalArmyOrder order)
        {
            var other = order.SupportedArmy.LeaderParty;
            var site = other.BesiegedSettlement;
            return site != null && other.BesiegerCamp?.MapFaction == order.Realm
                && order.Realm.IsAtWarWith(site.MapFaction) ? site : null;
        }

        private static void Escort(MobileParty party, MobileParty other, PartyThinkParams think)
        {
            if (party.DefaultBehavior != RoyalArmyOrder.SupportMovement || party.TargetParty != other)
                SetPartyAiAction.GetActionForGoingAroundParty(party, other, MobileParty.NavigationType.Default, false);
            if (think != null) PreferOrder(think, other, RoyalArmyOrder.SupportMovement);
        }

        internal void IncludeReliefSupport(MapEvent battle, MobileParty player, List<MobileParty> friends, List<MobileParty> enemies)
        {
            foreach (var order in _orders.Values)
            {
                if (!order.IsSupport || order.SupportedArmy != player.Army || !Current(order)) continue;
                var leader = order.Army.LeaderParty;
                float radius = Campaign.Current.Models.EncounterModel.GetEncounterJoiningRadius;
                float distance = leader.Position.Distance(player.Position);
                string result;
                if (friends.Contains(leader)) result = "already included";
                else if (leader.MapEvent != null || leader.SiegeEvent != null || leader.CurrentSettlement != null
                    || leader.AttachedTo != null || leader.IsCurrentlyAtSea || leader.IsInRaftState || leader.IsTransitionInProgress
                    || !leader.IsLordParty || order.Army.IsWaitingForArmyMembers()) result = "unavailable";
                else if (leader.ShouldBeIgnored || enemies.Contains(leader) || enemies.Any(p => p.ShouldBeIgnored)
                    || !battle.CanPartyJoinBattle(leader.Party, battle.PlayerSide)) result = "ineligible";
                else if (!WithinReliefRange(distance, radius)) result = "too distant";
                else if (!TownPartyPositionHelper.CanReachLandPoint(leader.Position, player.Position, 2f * radius))
                    result = "no short land route";
                else
                {
                    friends.Add(leader);
                    result = "added";
                }
                BellumCivileLogger.Log($"Royal siege relief: commander={order.Commander.StringId}; settlement={battle.MapEventSettlement?.StringId}; distance={distance:F2}; radius={radius:F2}; result={result}");
            }
        }

        internal static bool WithinReliefRange(float distance, float radius) => distance <= 2f * radius;

        private static void ReviewSupport(RoyalArmyOrder order, double now, PartyThinkParams think = null)
        {
            var party = order.Army.LeaderParty;
            var other = order.SupportedArmy.LeaderParty;
            if (other.IsCurrentlyAtSea || other.IsTransitionInProgress) return;
            var site = SupportSiege(order);
            bool joined = site != null && party.BesiegerCamp == other.BesiegerCamp;
            if (!order.OnStation && !order.Army.IsWaitingForArmyMembers() && !party.IsCurrentlyAtSea
                && (joined || party.Position.Distance(other.Position) <= Campaign.Current.Models.EncounterModel.GetEncounterJoiningRadius))
            {
                BeginDuty(order, now);
                Chat(new TextObject("{=BC_Orders_SupportArrived}{COMMANDER} sends word that the army has joined forces with {ARMY}.")
                    .SetTextVariable("COMMANDER", order.Commander.Name).SetTextVariable("ARMY", order.SupportedArmy.Name));
            }
            if (joined)
            {
                if (think != null && Supplied(party, false))
                {
                    PreferOrder(think, site, AiBehavior.BesiegeSettlement);
                    think.DoNotChangeBehavior = true;
                }
                return;
            }
            if (think?.DoNotChangeBehavior == true || !ReadyToMarch(order)) return;
            if (site != null)
            {
                if (party.DefaultBehavior != AiBehavior.BesiegeSettlement || party.TargetSettlement != site)
                    SetPartyAiAction.GetActionForBesiegingSettlement(party, site, MobileParty.NavigationType.Default, false);
                if (think != null) PreferOrder(think, site, AiBehavior.BesiegeSettlement);
                Trace(order, "supporting siege");
            }
            else
            {
                Escort(party, other, think);
                Trace(order, "escorting");
            }
            if (think != null) think.DoNotChangeBehavior = true;
        }

        private static void ProtectObjective(PartyThinkParams think, RoyalArmyOrder order)
        {
            PreferOrder(think, order.Destination, order.Movement);
            // This applies only to this strategic choice, not to native combat or siege progression.
            think.DoNotChangeBehavior = true;
        }

        private void PrioritizeOrder(MobileParty party, PartyThinkParams think)
        {
            if (_orders.Count == 0 || party.Army == null || party.Army.LeaderParty != party
                || !_orders.TryGetValue(party.Army, out var order) || !Current(order)
                || order.WeakSince >= 0) return;
            if (order.IsSupport)
            {
                ReviewSupport(order, CampaignTime.Now.ToDays, think);
                return;
            }
            if (order.Destination == null) return;

            // Locked forbids movement during an operation, but dropping the order here lets
            // vanilla select another target and finalize the raid or siege we just started.
            if (AtObjective(party, order))
            {
                if (order.IsRaid && (!order.RemainingVillages.Contains(order.RaidTarget.StringId)
                    || order.RaidTarget.MapFaction != order.Enemy)) return;
                if (Supplied(party, false)) ProtectObjective(think, order);
                return;
            }
            if (order.IsDefensive && !UpdateDefense(order, out _)) return;
            if (order.Patrol && !order.Relieving && !PatrolStopValid(order)) return;
            if (think.DoNotChangeBehavior || !ReadyToMarch(order)) return;
            if (order.IsRaid && !ValidVillage(order)) return;
            March(order);
            ProtectObjective(think, order);
        }

        internal static void PreferOrder(PartyThinkParams think, IMapPoint target, AiBehavior movement)
        {
            var choice = new AIBehaviorData(target, movement,
                MobileParty.NavigationType.Default, false, false, false);
            float best = 0;
            foreach (var option in think.AIBehaviorScores)
                if (option.Item2 > best && !float.IsInfinity(option.Item2)) best = option.Item2;
            if (think.TryGetBehaviorScore(choice, out _)) think.SetBehaviorScore(choice, best + 1);
            else think.AddBehaviorScore((choice, best + 1));
        }

        internal static void BeginDuty(RoyalArmyOrder order, double now)
        {
            if (order.OnStation || order.Relieving || !order.IsDefensive || now >= order.Deadline) return;
            order.OnStation = true;
            order.Deadline = now + DutyDays;
        }

        private static bool PatrolStopValid(RoyalArmyOrder order) => order.PatrolStop == null ||
            (order.PatrolStop.Village?.Bound == order.Target && order.PatrolStop.MapFaction == order.FriendlyRealm);

        // Keep the stronghold as the diplomatic objective. Only the native patrol center moves.
        internal static void AdvanceCircuit(RoyalArmyOrder order, IEnumerable<Settlement> nearestFirst, Func<Settlement, bool> reachable)
        {
            if (order.VisitedVillages == null) order.VisitedVillages = new List<string>();
            if (order.PatrolStop == null) order.VisitedVillages.Clear();
            else order.VisitedVillages.Add(order.PatrolStop.StringId);
            order.PatrolStop = nearestFirst.FirstOrDefault(v => !order.VisitedVillages.Contains(v.StringId) && reachable(v));
            order.PatrolDeparture = 0;
        }

        internal static bool WatchComplete(RoyalArmyOrder order, double now, bool arrived)
        {
            if (order.PatrolDeparture == 0)
            {
                if (!arrived) return false;
                order.PatrolDeparture = now + PatrolWatchDays;
            }
            return now >= order.PatrolDeparture;
        }

        private static void ReviewPatrol(RoyalArmyOrder order, double now)
        {
            var leader = order.Army.LeaderParty;
            if (PatrolStopValid(order))
            {
                // Native patrols roam outside the arrival radius; don't restart the watch on each pass.
                bool arrived = leader.CurrentSettlement == order.Destination ||
                    leader.Position.Distance(order.Destination.GatePosition) <= order.Army.GatheringPositionMaxDistanceToTheSettlement;
                if (!WatchComplete(order, now, arrived)) return;
            }

            // Only check paths at a stop, never on every party think. An empty route patrols the keep.
            var candidates = order.Target.BoundVillages.Select(v => v.Settlement)
                .Where(s => s.MapFaction == order.FriendlyRealm)
                .OrderBy(s => s.GatePosition.DistanceSquared(leader.Position));
            AdvanceCircuit(order, candidates, s => TownPartyPositionHelper.CanReachLandPoint(
                leader.CurrentSettlement?.GatePosition ?? leader.Position, s.GatePosition, TownPartyPositionHelper.LongRangePathDistance));
        }

        // Both AI and campaign ticks can be first to observe a change of siege.
        private static bool UpdateDefense(RoyalArmyOrder order, out TextObject failure)
        {
            failure = null;
            bool siege = order.Target.IsUnderSiege;
            if (siege && order.Army.LeaderParty.CurrentSettlement == order.Target) return false;
            failure = SiegeBlock(order.Realm, order.Target, false);
            if (failure != null) return false;
            if (siege != order.Relieving)
            {
                order.Relieving = siege;
                order.PatrolDeparture = 0;
                if (siege)
                    Chat(new TextObject("{=BC_Orders_ReliefMarch}{TARGET} is under siege. {COMMANDER} sends word that the army is marching to its relief.")
                        .SetTextVariable("TARGET", order.Target.Name).SetTextVariable("COMMANDER", order.Commander.Name));
            }
            return true;
        }

        private void ReviewDuty(RoyalArmyOrder order, double now)
        {
            var leader = order.Army.LeaderParty;
            bool inside = leader.CurrentSettlement == order.Target;
            if (!UpdateDefense(order, out var failure))
            {
                if (failure != null) End(order, failure);
                return;
            }
            if (order.Relieving)
            {
                DirectMarch(order);
                return;
            }
            if (!order.OnStation && !order.Army.IsWaitingForArmyMembers() && (inside || (order.Patrol
                && !leader.IsCurrentlyAtSea && leader.Position.Distance(order.Target.GatePosition) <= order.Army.GatheringPositionMaxDistanceToTheSettlement)))
            {
                BeginDuty(order, now);
                Chat((order.Patrol ? new TextObject("{=BC_Orders_Patrolling}{COMMANDER} reports that patrols are now riding the roads around {TARGET}.")
                    : new TextObject("{=BC_Orders_Holding}{COMMANDER} sends word that the army is now quartered at {TARGET}."))
                    .SetTextVariable("COMMANDER", order.Commander.Name).SetTextVariable("TARGET", order.Target.Name));
            }
            if (!ReadyToMarch(order)) return;
            if (order.Patrol && order.OnStation) ReviewPatrol(order, now);
            March(order);
        }

        // The native dispersal event can arrive after the army has lost its leader party.
        private bool CanReport(RoyalArmyOrder order) =>
            BellumCivileOptions.EnableRoyalArmyCommands && !_externalCommander &&
            order.Issuer == Hero.MainHero && CanDirect(order.Realm) && !IsRulerLed(order.Realm, order.Commander) &&
            (order.IsDefensive ? CanProtect(order.Realm, order.FriendlyRealm, order.Patrol)
                : order.Realm.IsAtWarWith(order.Enemy));

        internal static TextObject DispersalNotice(RoyalCommand command, bool lostTarget)
        {
            if (command == RoyalCommand.Support)
                return lostTarget
                    ? new TextObject("{=BC_Orders_EscortLost}{COMMANDER} sends word that the army you ordered them to support has dispersed.")
                    : new TextObject("{=BC_Orders_EscortDispersed}A messenger brings word that the army under {COMMANDER} has dispersed before its escort duty was over.");
            if (command == RoyalCommand.Reinforce || command == RoyalCommand.Patrol)
                return new TextObject("{=BC_Orders_DutyDispersed}A messenger brings word that the army under {COMMANDER} has dispersed before its watch at {TARGET} was over.");
            return command == RoyalCommand.Raid
                ? new TextObject("{=BC_Orders_RaidDispersed}A messenger brings word that the army under {COMMANDER} has dispersed before the raids around {TARGET} were complete.")
                : new TextObject("{=BC_Orders_Dispersed}A messenger brings word that the army under {COMMANDER} has dispersed without taking {TARGET}.");
        }

        private void Review()
        {
            if (_pending.Count != 0)
                foreach (var message in _pending.Values.ToArray())
                    Deliver(message);
            if (_orders.Count == 0) return;
            double now = CampaignTime.Now.ToDays;
            foreach (var order in _orders.Values.ToArray())
            {
                if (order.IsSupport)
                {
                    if (Current(order)) ReviewSupport(order, now);
                    else
                    {
                        TextObject failure = null;
                        if (CanReport(order))
                        {
                            if (now < order.Deadline)
                                failure = new TextObject("{=BC_Orders_SupportCancelled}{COMMANDER} sends word that the two armies can no longer march together. {?FEMALE}Her{?}His{\\?} army will continue the campaign independently until further orders.").SetTextVariable("FEMALE", order.Commander.IsFemale ? 1 : 0);
                            else if (!order.OnStation)
                                failure = new TextObject("{=BC_Orders_SupportLate}{COMMANDER} regrets to report that the two armies could not meet in the time allowed.");
                            else
                                Chat(new TextObject("{=BC_Orders_SupportEnded}{COMMANDER} reports that the escort is complete. {?FEMALE}Her{?}His{\\?} army will continue the campaign independently until further orders.")
                                    .SetTextVariable("COMMANDER", order.Commander.Name)
                                    .SetTextVariable("FEMALE", order.Commander.IsFemale ? 1 : 0));
                        }
                        End(order, failure);
                    }
                    continue;
                }
                if (!Current(order))
                {
                    if (order.IsDefensive)
                    {
                        bool expired = now >= order.Deadline && order.Issuer == Hero.MainHero && InCommand(order.Army);
                        if (expired && order.OnStation)
                            Chat(new TextObject("{=BC_Orders_DutyEnded}{COMMANDER} reports that the watch at {TARGET} is over. {?FEMALE}Her{?}His{\\?} army will continue the campaign independently until further orders.")
                                .SetTextVariable("COMMANDER", order.Commander.Name).SetTextVariable("TARGET", order.Target.Name)
                                .SetTextVariable("FEMALE", order.Commander.IsFemale ? 1 : 0));
                        End(order, expired && !order.OnStation
                            ? new TextObject("{=BC_Orders_TooLate}{COMMANDER} regrets to inform you that the army could not reach {TARGET} in time.") : null);
                        continue;
                    }
                    End(order, now >= order.Deadline && InCommand(order.Army)
                        ? order.IsRaid ? new TextObject("{=BC_Orders_RaidExpired}{COMMANDER} reports that the time allotted for the raids around {TARGET} has passed. Some villages remain unscathed.")
                            : new TextObject("{=BC_Orders_Expired}{COMMANDER} regrets to report that {TARGET} still stands against us. The time you allowed for its capture has passed.") : null);
                    continue;
                }
                if (order.IsDefensive)
                {
                    ReviewDuty(order, now);
                    continue;
                }
                if (order.IsRaid && order.RemainingVillages.Count == 0)
                {
                    Chat(new TextObject("{=BC_Orders_Raided}{COMMANDER} reports that the villages of {TARGET} have been plundered. {?FEMALE}Her{?}His{\\?} army will continue the campaign independently until further orders.")
                        .SetTextVariable("TARGET", order.Target.Name).SetTextVariable("COMMANDER", order.Commander.Name)
                        .SetTextVariable("FEMALE", order.Commander.IsFemale ? 1 : 0));
                    End(order, null);
                    continue;
                }
                if (AtObjective(order.Army.LeaderParty, order))
                {
                    order.WeakSince = -1;
                    Trace(order, order.IsRaid ? "raiding" : "besieging");
                    continue;
                }
                if (!ReadyToMarch(order))
                {
                    order.WeakSince = -1;
                    continue;
                }
                bool viable = order.IsRaid
                    ? order.Commander.CanRaid && ((ValidVillage(order) && StrongEnough(order.Army, order.RaidTarget)) || SelectVillage(order))
                    : StrongEnough(order.Army, order.Target);
                if (viable)
                {
                    order.WeakSince = -1;
                    March(order);
                }
                else if (order.WeakSince < 0)
                {
                    order.WeakSince = now;
                    Trace(order, "insufficient strength");
                }
                else if (now - order.WeakSince >= 1)
                    End(order, order.IsRaid ? new TextObject("{=BC_Orders_RaidFailed}{COMMANDER} sends word that the army can no longer raid the remaining villages around {TARGET}.")
                        : new TextObject("{=BC_Orders_Losses}{COMMANDER} regrets to report that too few troops remain to take {TARGET}."));
            }
        }

        private void OnDispersed(Army army, Army.ArmyDispersionReason reason, bool involved)
        {
            if (_pending.Count != 0)
                foreach (var message in _pending.Values.Where(m => m.Army == army || m.SupportedArmy == army).ToArray())
                {
                    CancelMessage(message, false);
                    if (CanReport(message))
                        Fail(new TextObject("{=BC_Rider_Dispersed}The army has dispersed before {COMMANDER} could carry out your orders. The influence set aside has been returned.")
                            .SetTextVariable("COMMANDER", message.Commander.Name));
                }
            if (_orders.Count == 0) return;
            foreach (var order in _orders.Values.Where(o => o.Army == army || o.SupportedArmy == army).ToArray())
            {
                Trace(order, $"dispersed: {reason}");
                End(order, CanReport(order) && CampaignTime.Now.ToDays < order.Deadline
                    ? DispersalNotice(order.Command, order.SupportedArmy == army) : null);
            }
        }

        private void OnPeace(IFaction a, IFaction b, MakePeaceAction.MakePeaceDetail detail)
        {
            if (_orders.Count == 0) return;
            foreach (var order in _orders.Values.ToArray())
                if ((order.Realm == a && order.Enemy == b) || (order.Realm == b && order.Enemy == a))
                    End(order, null);
        }

        private void OnOwnerChanged(Settlement target, bool open, Hero owner, Hero old, Hero capturer,
            ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail detail)
        {
            if (_orders.Count == 0) return;
            foreach (var order in _orders.Values.ToArray())
            {
                if (order.Target != target || target.MapFaction == (order.FriendlyRealm ?? order.Enemy)) continue;
                if (order.IsDefensive)
                {
                    End(order, detail == ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.BySiege
                        ? new TextObject("{=BC_Orders_Fallen}A messenger brings grave news. {TARGET} has fallen to the enemy, and {COMMANDER} can no longer carry out your orders to defend it.") : null);
                    continue;
                }
                if (!order.IsRaid && target.MapFaction == order.Realm && order.Issuer == Hero.MainHero && InCommand(order.Army)
                    && detail == ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.BySiege)
                    Chat(new TextObject("{=BC_Orders_Taken}{COMMANDER} reports that {TARGET} has fallen to our forces. {?FEMALE}Her{?}His{\\?} army will continue the campaign independently until further orders.")
                        .SetTextVariable("TARGET", target.Name).SetTextVariable("COMMANDER", order.Commander.Name)
                        .SetTextVariable("FEMALE", order.Commander.IsFemale ? 1 : 0));
                End(order, null);
            }
        }

        internal void ReleaseMarshalOrders(Kingdom realm)
        {
            foreach (var message in _pending.Values.Where(o => o.Realm == realm && o.Issuer == Hero.MainHero).ToArray())
                CancelMessage(message, false);
            foreach (var order in _orders.Values.Where(o => o.Realm == realm && o.Issuer == Hero.MainHero).ToArray())
                End(order, null);
        }

        internal void Release(Army army)
        {
            if (Block(army, true) != null) return;
            if (Pending(army) is RoyalArmyOrder message) CancelMessage(message, false);
            else if (Find(army) is RoyalArmyOrder order) End(order, null);
        }

        private void End(RoyalArmyOrder order, TextObject failure)
        {
            if (!_orders.Remove(order.Army)) return;
            Trace(order, "ended");
            var leader = order.Army.LeaderParty;
            if (leader?.Army == order.Army && leader != MobileParty.MainParty && leader.Ai != null)
                leader.Ai.RethinkAtNextHourlyTick = true;
            if (failure == null) return;
            failure.SetTextVariable("COMMANDER", order.Commander.Name);
            if (order.Target != null) failure.SetTextVariable("TARGET", order.Target.Name);
            Fail(failure);
        }

        internal static void Fail(TextObject reason) => InformationManager.ShowInquiry(new InquiryData(
            new TextObject("{=BC_Orders_Failure}A Command Unfulfilled").ToString(), reason.ToString(), true, false,
            new TextObject("{=BC_Orders_Ok}Understood").ToString(), null, null, null), true);

        private static void Chat(TextObject text) => InformationManager.DisplayMessage(new InformationMessage(text.ToString()));
    }
}
