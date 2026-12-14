using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.Prefabs;
using Bannerlord.UIExtenderEx.ViewModels;
using BellumCivile.Behaviors;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.ViewModelCollection;
using TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement.Armies;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace BellumCivile.ViewModelMixin
{
    [PrefabExtension("ArmiesPanel", null)]
    internal sealed class RoyalArmyOrdersPatch : CustomPatch<XmlDocument>
    {
        public override string Id => "BellumArmyOrders";

        public override void Apply(XmlDocument document)
        {
            if (document.SelectSingleNode("//*[@Id='BellumArmyOrders']") != null) return;
            var source = document.SelectSingleNode("//Widget[@Id='KingdomArmyDisbandButton']");
            var panel = source?.SelectSingleNode("parent::Children/parent::ListPanel[@DataSource='{CurrentSelectedArmy}']");
            if (panel?.ParentNode?.Name != "Children") return;
            var caption = panel.SelectSingleNode("Children/TextWidget[@Text='@DisbandActionExplanationText']") as XmlElement;
            if (caption == null
                || panel.SelectSingleNode("Children/ListPanel/Children/TextWidget[@IntText='@DisbandCost']") == null
                || source.SelectSingleNode("Children/ButtonWidget/Children/TextWidget") == null
                || source.SelectSingleNode("Children/HintWidget") == null) return;

            // Reserve two lines before cloning so wrapped captions never shift individual buttons.
            caption.SetAttribute("HeightSizePolicy", "Fixed");
            caption.SetAttribute("SuggestedHeight", "48");
            caption.SetAttribute("Brush.TextVerticalAlignment", "Bottom");

            XmlElement Column(string action)
            {
                var column = (XmlElement)panel.CloneNode(true);
                string key = "Bellum" + action;
                string id = "BellumArmy" + action;
                column.RemoveAttribute("DataSource");
                column.RemoveAttribute("IsHidden");
                column.SetAttribute("IsVisible", "@BellumOrdersVisible");
                column.SetAttribute(action == "Support" ? "MarginRight" : "MarginLeft", "8");
                foreach (XmlElement element in column.SelectNodes(".//*[@DataSource='{..}']"))
                    element.RemoveAttribute("DataSource");
                foreach (XmlElement element in column.SelectNodes(".//*[@IsEnabled='@CanDisbandCurrentArmy']"))
                    element.SetAttribute("IsEnabled", "@" + key + "Enabled");
                var widget = (XmlElement)column.SelectSingleNode("Children/Widget[@Id='KingdomArmyDisbandButton']");
                widget.SetAttribute("Id", id);
                var scope = column.SelectSingleNode("Children/NavigationScopeTargeter") as XmlElement;
                scope?.SetAttribute("ScopeID", id + "Scope");
                scope?.SetAttribute("ScopeParent", @"..\" + id);
                ((XmlElement)column.SelectSingleNode("Children/TextWidget")).SetAttribute("Text", "@" + key + "Caption");
                var button = (XmlElement)widget.SelectSingleNode("Children/ButtonWidget");
                button.SetAttribute("Command.Click", "Execute" + key);
                ((XmlElement)button.SelectSingleNode("Children/TextWidget")).SetAttribute("Text", "@" + key + "Text");
                ((XmlElement)widget.SelectSingleNode("Children/HintWidget")).SetAttribute("DataSource", "{" + key + "Hint}");
                var cost = (XmlElement)column.SelectSingleNode("Children/ListPanel");
                if (action == "Release")
                {
                    cost.ParentNode.RemoveChild(cost);
                    column.SetAttribute("MarginBottom", "27");
                }
                else
                {
                    cost.RemoveAttribute("IsHidden");
                    ((XmlElement)cost.SelectSingleNode("Children/TextWidget")).SetAttribute("IntText", "@" + key + "Cost");
                }
                return column;
            }
            panel.ParentNode.InsertBefore(Column("Support"), panel);
            var orders = panel.ParentNode.InsertAfter(Column("Orders"), panel);
            panel.ParentNode.InsertAfter(Column("Release"), orders);

            // Native visibility follows the map button, which has no destination during some duties.
            var status = document.SelectSingleNode("//ListPanel[@IsVisible='@CanShowLocationOfCurrentArmy' and Children/RichTextWidget[@Text='@Behavior' and @DataSource='{CurrentSelectedArmy}']]") as XmlElement;
            if (status != null)
                status.SetAttribute("IsVisible", "@BellumArmyStatusVisible");
        }
    }

    [ViewModelMixin("RefreshValues", true)]
    internal sealed class RoyalArmyOrdersMixin : BaseViewModelMixin<KingdomArmyVM>
    {
        private static RoyalArmyOrdersBehavior Orders => Campaign.Current?.GetCampaignBehavior<RoyalArmyOrdersBehavior>();
        private Army Selected => ViewModel.CurrentSelectedArmy?.Army;
        private KingdomArmyItemVM _orderedItem;

        [DataSourceProperty] public bool BellumArmyStatusVisible => ViewModel.CanShowLocationOfCurrentArmy
            || Orders?.HasOrder(Selected) == true;

        [DataSourceProperty] public bool BellumOrdersVisible => BellumCivileOptions.EnableRoyalArmyCommands
            && ViewModel.CurrentSelectedArmy?.IsMainArmy == false && Selected != null && Orders != null;
        private RoyalArmyOrder Message => Orders?.Pending(Selected);
        [DataSourceProperty] public bool BellumOrdersEnabled => BellumOrdersVisible && Orders.Block(Selected, true) == null && Message == null;
        [DataSourceProperty] public int BellumOrdersCost => BellumOrdersVisible && Selected.LeaderParty?.LeaderHero?.Clan != null ? Orders.Cost(Selected) : 0;
        [DataSourceProperty] public string BellumOrdersCaption => new TextObject("{=BC_Orders_Caption}Give marching orders").ToString();
        [DataSourceProperty] public string BellumOrdersText => new TextObject("{=BC_Orders_Title}Orders").ToString();
        [DataSourceProperty] public HintViewModel BellumOrdersHint => new HintViewModel(
            Orders?.Block(Selected, true) ?? OrderBrief());

        [DataSourceProperty] public string BellumSupportText => new TextObject("{=BC_Orders_Boost}Support").ToString();
        [DataSourceProperty] public string BellumSupportCaption => new TextObject("{=BC_Orders_BoostCaption}Increase cohesion by 10").ToString();
        [DataSourceProperty] public int BellumSupportCost { get; private set; }
        private TextObject SupportBlock => RoyalArmyOrdersBehavior.BoostBlock(Selected, BellumSupportCost)
            ?? (!CampaignUIHelper.GetMapScreenActionIsEnabledWithReason(out var reason) ? reason : null);
        [DataSourceProperty] public bool BellumSupportEnabled => BellumOrdersVisible && SupportBlock == null;
        [DataSourceProperty] public HintViewModel BellumSupportHint => new HintViewModel(SupportBlock ??
            new TextObject("{=BC_Orders_BoostHint}Spend your clan's influence to increase this army's cohesion by 10."));

        [DataSourceProperty] public string BellumReleaseText => new TextObject("{=BC_Orders_Release}Release").ToString();
        [DataSourceProperty] public string BellumReleaseCaption => new TextObject("{=BC_Orders_ReleaseCaption}Withdraw standing orders").ToString();
        private TextObject ReleaseBlock => Orders?.Block(Selected, true) ?? (Message != null || Orders?.HasOrder(Selected) == true
            ? null : new TextObject("{=BC_Orders_NoOrder}This army has no standing orders."));
        [DataSourceProperty] public bool BellumReleaseEnabled => BellumOrdersVisible && ReleaseBlock == null;
        [DataSourceProperty] public HintViewModel BellumReleaseHint => new HintViewModel(ReleaseBlock ?? (Message != null
            ? new TextObject("{=BC_Rider_Recall}Recall the latest orders and recover the influence set aside. Earlier orders remain in force.")
            : new TextObject("{=BC_Orders_ReleaseHint}Let the commander march at will. The army remains assembled. Influence spent on orders is not refunded.")));

        [DataSourceMethod]
        public void ExecuteBellumRelease()
        {
            if (!BellumReleaseEnabled) return;
            Orders.Release(Selected);
            OnRefresh();
        }

        [DataSourceMethod]
        public void ExecuteBellumSupport()
        {
            if (!BellumSupportEnabled) return;
            var item = ViewModel.CurrentSelectedArmy;
            if (RoyalArmyOrdersBehavior.Boost(item.Army, BellumSupportCost))
            {
                item.Cohesion = (int)item.Army.Cohesion;
                item.RefreshValues();
            }
            OnRefresh();
        }

        public RoyalArmyOrdersMixin(KingdomArmyVM vm) : base(vm)
        {
            vm.PropertyChangedWithValue += SelectionChanged;
        }

        private void SelectionChanged(object sender, PropertyChangedWithValueEventArgs args)
        {
            if (args.PropertyName == nameof(KingdomArmyVM.CurrentSelectedArmy)) OnRefresh();
            if (args.PropertyName == nameof(KingdomArmyVM.CanShowLocationOfCurrentArmy))
                ViewModel.OnPropertyChangedWithValue(BellumArmyStatusVisible, nameof(BellumArmyStatusVisible));
        }

        public override void OnRefresh()
        {
            // The game caches Behavior at item construction, even after orders change in this panel.
            var item = ViewModel.CurrentSelectedArmy;
            var order = Orders?.Find(item?.Army);
            if (order != null)
            {
                item.Behavior = new TextObject("{=BC_Orders_Status}{ACTION}\nOn the orders of {RULER}.")
                    .SetTextVariable("ACTION", ArmyActivity(order)).SetTextVariable("RULER", order.Issuer.Name).ToString();
                _orderedItem = item;
            }
            else if (item != null && item == _orderedItem)
            {
                item.Behavior = item.Army.GetLongTermBehaviorText(true).ToString();
                _orderedItem = null;
            }
            ViewModel.OnPropertyChangedWithValue(BellumArmyStatusVisible, nameof(BellumArmyStatusVisible));
            ViewModel.OnPropertyChangedWithValue(BellumOrdersVisible, nameof(BellumOrdersVisible));
            ViewModel.OnPropertyChangedWithValue(BellumOrdersEnabled, nameof(BellumOrdersEnabled));
            ViewModel.OnPropertyChangedWithValue(BellumOrdersHint, nameof(BellumOrdersHint));
            ViewModel.OnPropertyChangedWithValue(BellumOrdersText, nameof(BellumOrdersText));
            BellumSupportCost = BellumOrdersVisible ? RoyalArmyOrdersBehavior.BoostPrice(Selected) : 0;
            ViewModel.OnPropertyChangedWithValue(BellumOrdersCost, nameof(BellumOrdersCost));
            ViewModel.OnPropertyChangedWithValue(BellumSupportCost, nameof(BellumSupportCost));
            ViewModel.OnPropertyChangedWithValue(BellumSupportEnabled, nameof(BellumSupportEnabled));
            ViewModel.OnPropertyChangedWithValue(BellumSupportHint, nameof(BellumSupportHint));
            ViewModel.OnPropertyChangedWithValue(BellumReleaseEnabled, nameof(BellumReleaseEnabled));
            ViewModel.OnPropertyChangedWithValue(BellumReleaseHint, nameof(BellumReleaseHint));
            if (BellumOrdersVisible && ViewModel.CanDisbandCurrentArmy && Clan.PlayerClan.Influence < ViewModel.DisbandCost)
            {
                ViewModel.CanDisbandCurrentArmy = false;
                ViewModel.DisbandHint.HintText = GameTexts.FindText("str_warning_you_dont_have_enough_influence");
            }
        }

        private static TextObject ArmyActivity(RoyalArmyOrder order)
        {
            var army = order.Army;
            var leader = army.LeaderParty;
            if (army.IsWaitingForArmyMembers())
                return army.AiBehaviorObject is Settlement muster
                    ? new TextObject("{=BC_Orders_MusteringAt}Gathering at {TARGET}.").SetTextVariable("TARGET", muster.EncyclopediaLinkWithName)
                    : new TextObject("{=BC_Orders_Mustering}Gathering the army.");
            if (order.IsSupport)
                return new TextObject("{=BC_Orders_Supporting}Supporting {ARMY}.").SetTextVariable("ARMY", order.SupportedArmy.Name);

            var site = order.Destination ?? order.Target;
            TextObject action;
            if (order.IsRaid)
                action = leader.MapEvent?.IsRaid == true && leader.MapEvent.MapEventSettlement == site
                    ? new TextObject("{=BC_Orders_Raiding}Raiding {TARGET}.")
                    : new TextObject("{=BC_Orders_ToRaid}Travelling to raid {TARGET}.");
            else if (!order.IsDefensive)
                action = leader.BesiegedSettlement == site
                    ? new TextObject("{=BC_Orders_Besieging}Besieging {TARGET}.")
                    : new TextObject("{=BC_Orders_ToBesiege}Travelling to besiege {TARGET}.");
            else if (leader.CurrentSettlement == order.Target && order.Target.IsUnderSiege)
                return new TextObject("{=BC_Orders_Defending}Defending {TARGET}.").SetTextVariable("TARGET", order.Target.EncyclopediaLinkWithName);
            else if (order.Relieving)
                action = new TextObject("{=BC_Orders_Relieving}Marching to relieve {TARGET}.");
            else if (order.Patrol)
                action = order.PatrolDeparture > 0
                    ? new TextObject("{=BC_Orders_Watching}Patrolling around {TARGET}.")
                    : new TextObject("{=BC_Orders_ToPatrol}Travelling to patrol {TARGET}.");
            else
                action = leader.CurrentSettlement == site
                    ? new TextObject("{=BC_Orders_HoldingSite}Holding {TARGET}.")
                    : new TextObject("{=BC_Orders_ToReinforce}Marching to reinforce {TARGET}.");
            return action.SetTextVariable("TARGET", site.EncyclopediaLinkWithName);
        }

        public override void OnFinalize()
        {
            ViewModel.PropertyChangedWithValue -= SelectionChanged;
            base.OnFinalize();
        }

        internal static TextObject PendingObjective(RoyalCommand command, TextObject target)
        {
            TextObject objective;
            switch (command)
            {
                case RoyalCommand.Besiege: objective = new TextObject("{=BC_Rider_Siege}Besiege {TARGET}"); break;
                case RoyalCommand.Raid: objective = new TextObject("{=BC_Rider_Raid}Raid the villages of {TARGET}"); break;
                case RoyalCommand.Reinforce: objective = new TextObject("{=BC_Rider_Reinforce}Reinforce {TARGET}"); break;
                case RoyalCommand.Patrol: objective = new TextObject("{=BC_Rider_Patrol}Patrol the lands around {TARGET}"); break;
                case RoyalCommand.Support: objective = new TextObject("{=BC_Rider_Support}Support {TARGET}"); break;
                default: throw new ArgumentOutOfRangeException(nameof(command));
            }
            return objective.SetTextVariable("TARGET", target);
        }

        private TextObject OrderBrief()
        {
            var message = Message;
            if (message != null)
            {
                int hours = (int)Math.Ceiling((message.DeliveryDay - CampaignTime.Now.ToDays) * 24);
                var status = (hours > 0
                    ? new TextObject("{=BC_Rider_Travel}Your orders should reach {COMMANDER} in about {HOURS} hours.").SetTextVariable("HOURS", hours)
                    : new TextObject("{=BC_Rider_Wait}Your orders have reached {COMMANDER}. You await a reply."))
                    .SetTextVariable("COMMANDER", message.Commander.Name);
                var target = message.IsSupport ? message.SupportedArmy.Name : message.Target?.Name;
                if (target == null) return status;
                return new TextObject("{=BC_Rider_Brief}{OBJECTIVE}\n{STATUS}")
                    .SetTextVariable("OBJECTIVE", PendingObjective(message.Command, target))
                    .SetTextVariable("STATUS", status);
            }
            var duty = Describe(Orders?.Find(Selected));
            var party = Selected?.LeaderParty;
            if (party?.LeaderHero == null || !RoyalArmyOrdersBehavior.Locked(party)) return duty;
            var battle = party.MapEvent;
            var opponent = battle?.IsFieldBattle == true
                ? (party.MapEventSide == battle.AttackerSide ? battle.DefenderSide : battle.AttackerSide)?.LeaderParty?.LeaderHero
                : null;
            return (opponent != null
                ? new TextObject("{=BC_Rider_Battle}Scouts report that {COMMANDER} is fighting {ENEMY}. A reply may be delayed by up to three days.\n{DUTY}").SetTextVariable("ENEMY", opponent.Name)
                : new TextObject("{=BC_Rider_Busy}{COMMANDER} is otherwise engaged. A reply may be delayed by up to three days.\n{DUTY}"))
                .SetTextVariable("COMMANDER", party.LeaderHero.Name).SetTextVariable("DUTY", duty);
        }

        private static TextObject Describe(RoyalArmyOrder order) => order == null
            ? new TextObject("{=BC_Orders_Choose}Give this army its marching orders.")
            : (order.IsDefensive ? new TextObject("{=BC_Orders_DutyCurrent}{ORDER}: {TARGET}. {PHASE}: {DAYS} days remaining. New orders replace the old without refund.")
                .SetTextVariable("ORDER", order.IsSupport ? new TextObject("{=BC_Orders_Support}Support Army")
                    : order.Patrol ? new TextObject("{=BC_Orders_Patrol}Patrol") : new TextObject("{=BC_Orders_Reinforce}Reinforce"))
                .SetTextVariable("PHASE", order.Relieving ? new TextObject("{=BC_Orders_ReliefPhase}Siege relief")
                    : order.OnStation ? new TextObject("{=BC_Orders_Watch}On duty") : new TextObject("{=BC_Orders_Travel}Time to arrive"))
                : order.IsRaid ? new TextObject("{=BC_Orders_RaidCurrent}Orders: Raid the villages of {TARGET}. Villages remaining: {COUNT}. Days remaining: {DAYS}. New orders replace the old without refund.")
                .SetTextVariable("COUNT", order.RemainingVillages.Count)
                : new TextObject("{=BC_Orders_Current}Orders: Take {TARGET}. Days remaining: {DAYS}. New orders replace the old without refund."))
                .SetTextVariable("TARGET", order.IsSupport ? order.SupportedArmy.Name : order.Target.Name)
                .SetTextVariable("DAYS", (int)Math.Ceiling(order.Deadline - CampaignTime.Now.ToDays));

        [DataSourceMethod]
        public void ExecuteBellumOrders()
        {
            if (!BellumOrdersEnabled) return;
            var orders = Orders;
            var army = Selected;
            var commander = army.LeaderParty.LeaderHero;
            var current = orders.Find(army);
            var price = orders.Cost(army);
            var block = orders.Block(army);
            string siege = new TextObject("{=BC_Orders_Siege}Besiege").ToString();
            string raid = new TextObject("{=BC_Orders_Raid}Raid").ToString();
            string reinforce = new TextObject("{=BC_Orders_Reinforce}Reinforce").ToString();
            string patrol = new TextObject("{=BC_Orders_Patrol}Patrol").ToString();
            var dutyBlock = orders.Block(army, defensive: true);
            var supportBlock = dutyBlock;
            if (supportBlock == null && !orders.SupportTargets(army).Any())
                supportBlock = new TextObject("{=BC_Orders_NoArmies}There are no other armies to support in our realm or among allies fighting a common enemy.");
            var raidBlock = block ?? (!commander.CanRaid ? new TextObject("{=BC_Orders_NoRaid}{COMMANDER} refuses to put villages to the torch.").SetTextVariable("COMMANDER", commander.Name) : null);
            var choices = new List<InquiryElement>
            {
                new InquiryElement(RoyalCommand.Besiege, siege, null, block == null, (block ??
                    new TextObject("{=BC_Orders_SiegeHint}Give the commander {DAYS} days to take an enemy town or castle.")
                        .SetTextVariable("DAYS", RoyalArmyOrdersBehavior.SiegeDays)).ToString()),
                new InquiryElement(RoyalCommand.Raid, raid, null, raidBlock == null, (raidBlock ??
                    new TextObject("{=BC_Orders_RaidHint}Give the commander {DAYS} days to raid the villages bound to an enemy town or castle.")
                        .SetTextVariable("DAYS", RoyalArmyOrdersBehavior.RaidDays)).ToString()),
                new InquiryElement(RoyalCommand.Reinforce, reinforce, null, dutyBlock == null, (dutyBlock ??
                    new TextObject("{=BC_Orders_ReinforceHint}Hold a town or castle for {DAYS} days after entering it. Lift any siege first. You may aid allies against a common enemy.")
                        .SetTextVariable("DAYS", RoyalArmyOrdersBehavior.DutyDays)).ToString()),
                new InquiryElement(RoyalCommand.Patrol, patrol, null, dutyBlock == null, (dutyBlock ??
                    new TextObject("{=BC_Orders_PatrolHint}Patrol a town or castle and its villages for {DAYS} days upon arrival. If the stronghold comes under siege, march to its relief.")
                        .SetTextVariable("DAYS", RoyalArmyOrdersBehavior.DutyDays)).ToString())
            };
            choices.Add(new InquiryElement(RoyalCommand.Support, new TextObject("{=BC_Orders_Support}Support Army").ToString(),
                null, supportBlock == null, (supportBlock ??
                    new TextObject("{=BC_Orders_SupportHint}Follow another army and lend aid in battle for {DAYS} days once the armies meet. You may support allies against a common enemy.")
                        .SetTextVariable("DAYS", RoyalArmyOrdersBehavior.DutyDays)).ToString()));
            Choose(BellumOrdersText, OrderBrief(), choices, choice =>
            {
                var command = (RoyalCommand)choice;
                bool defensive = command == RoyalCommand.Reinforce || command == RoyalCommand.Patrol || command == RoyalCommand.Support;
                var reason = orders.Block(army, defensive: defensive);
                if (reason != null) { RoyalArmyOrdersBehavior.Fail(reason); return; }
                bool raiding = command == RoyalCommand.Raid;
                string label = choices.First(c => Equals(c.Identifier, choice)).Title;
                if (command == RoyalCommand.Support)
                {
                    var armies = orders.SupportTargets(army).OrderBy(a => a.Kingdom != army.Kingdom).ThenBy(a => a.Name.ToString())
                        .Select(a => new InquiryElement(a, a.Name.ToString(), null, current?.SupportedArmy != a,
                            current?.SupportedArmy == a ? Describe(current).ToString() : a.Kingdom.Name.ToString())).ToList();
                    if (armies.Count == 0)
                    {
                        RoyalArmyOrdersBehavior.Fail(new TextObject("{=BC_Orders_NoArmies}There are no other armies to support in our realm or among allies fighting a common enemy."));
                        return;
                    }
                    Choose(label, new TextObject("{=BC_Orders_SupportTarget}Which army shall {COMMANDER} accompany?")
                        .SetTextVariable("COMMANDER", commander.Name), armies, selected =>
                    {
                        var error = orders.IssueSupport(army, commander, (Army)selected, price);
                        if (error != null) RoyalArmyOrdersBehavior.Fail(error);
                        OnRefresh();
                    });
                    return;
                }
                var realms = (defensive ? new[] { army.Kingdom }.Concat(army.Kingdom.AlliedKingdoms)
                    .Where(k => RoyalArmyOrdersBehavior.CanProtect(army.Kingdom, k, command == RoyalCommand.Patrol))
                    : army.Kingdom.FactionsAtWarWith.OfType<Kingdom>()).Where(k => !k.IsEliminated && k.Fiefs.Count > 0)
                    .OrderBy(k => k.Name.ToString()).ToList();
                void PickTarget(Kingdom targetRealm)
                {
                    var targets = targetRealm.Fiefs.OrderBy(t => t.Name.ToString()).Select(t =>
                    {
                        var target = t.Settlement;
                        bool duplicate = current?.Target == target && current.Command == command;
                        var villages = raiding ? target.BoundVillages.Where(v => RoyalArmyOrdersBehavior.RaidAvailable(v, targetRealm))
                            .Select(v => v.Settlement.Name.ToString()).ToList() : null;
                        bool empty = raiding && villages.Count == 0;
                        bool besieged = defensive && target.IsUnderSiege;
                        var siegeBlock = besieged ? RoyalArmyOrdersBehavior.SiegeBlock(army.Kingdom, target, command == RoyalCommand.Patrol) : null;
                        string name = besieged ? new TextObject("{=BC_Orders_UnderSiege}{TARGET} (Under siege)")
                            .SetTextVariable("TARGET", target.Name).ToString() : target.Name.ToString();
                        string hint = duplicate ? Describe(current).ToString() : siegeBlock != null ? siegeBlock.ToString()
                            : besieged ? new TextObject("{=BC_Orders_ReliefHint}March to the relief of this stronghold, then hold it once the siege is lifted.").ToString() : empty
                            ? new TextObject("{=BC_Orders_Empty}No villages here are available to raid.").ToString()
                            : raiding ? string.Join(", ", villages) : targetRealm.Name.ToString();
                        return new InquiryElement(target, name, null, !duplicate && !empty && siegeBlock == null, hint);
                    }).ToList();
                    var prompt = defensive ? new TextObject("{=BC_Orders_DutyTarget}Where shall {COMMANDER} stand watch?")
                        : raiding ? new TextObject("{=BC_Orders_RaidTarget}Whose lands shall {COMMANDER} raid?")
                        : new TextObject("{=BC_Orders_Target}Which stronghold shall {COMMANDER} besiege?");
                    Choose(label, prompt.SetTextVariable("COMMANDER", commander.Name), targets, selected =>
                    {
                        var error = orders.Issue(army, commander, targetRealm, (Settlement)selected, price, command);
                        if (error != null) RoyalArmyOrdersBehavior.Fail(error);
                        OnRefresh();
                    });
                }
                if (realms.Count == 1) PickTarget(realms[0]);
                else if (realms.Count > 1)
                    Choose(label, defensive ? new TextObject("{=BC_Orders_Host}Which realm shall we defend?")
                        : new TextObject("{=BC_Orders_Enemy}Against which realm shall we march?"),
                        realms.Select(k => new InquiryElement(k, k.Name.ToString(), null)).ToList(), k => PickTarget((Kingdom)k));
                else RoyalArmyOrdersBehavior.Fail(new TextObject("{=BC_Orders_NoTargets}There are no suitable towns or castles for this order."));
            });
        }

        private static void Choose(string title, TextObject prompt, List<InquiryElement> options, Action<object> accept)
        {
            MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(title, prompt.ToString(),
                options, true, 1, 1, new TextObject("{=BC_Orders_Confirm}Confirm").ToString(),
                new TextObject("{=BC_Diplomacy_ActionCancel}Cancel").ToString(), selected =>
                {
                    if (selected?.Count == 1 && selected[0].IsEnabled) accept(selected[0].Identifier);
                }, null), true);
        }
    }
}
