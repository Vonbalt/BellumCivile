using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.BarterSystem;
using TaleWorlds.CampaignSystem.BarterSystem.Barterables;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;

namespace BellumCivile
{
    internal sealed class MarriageValuableBarterable : ItemBarterable
    {
        internal PartyBase ReceivingParty { get; }
        private readonly Clan _receivingHouse;
        private int? _credit;

        internal MarriageValuableBarterable(Hero payer, Hero payee, PartyBase payerParty, PartyBase payeeParty,
            ItemRosterElement element, int value) : base(payer, payee, payerParty, payeeParty, element, value)
        {
            ReceivingParty = payeeParty;
            _receivingHouse = payee.Clan;
        }

        internal int Credit => _credit ?? (_credit = System.Math.Max(0, base.GetUnitValueForFaction(_receivingHouse))).Value;
        public override int GetUnitValueForFaction(IFaction faction) => faction == _receivingHouse ? Credit : 0;
        public override void Apply() { } // The marriage agreement settles these goods.

        internal static List<MarriageValuableBarterable> AddToBarter(BarterData barter, Hero payer, Hero payee, BarterData original = null)
        {
            var added = new List<MarriageValuableBarterable>();
            var roster = barter.OffererParty?.ItemRoster;
            if (roster == null || barter.GetBarterGroup<ItemBarterGroup>() == null) return added;
            var nativeValues = new Dictionary<EquipmentElement, int>();
            if (original != null)
                foreach (var item in original.GetBarterables())
                    if (item is ItemBarterable good && good.OriginalParty == original.OffererParty
                        && good.OriginalOwner == original.OffererHero && good.ItemValue > 0)
                        nativeValues[good.ItemRosterElement.EquipmentElement] = good.ItemValue;
            var receivingParty = barter.OtherParty == barter.OffererParty ? null : barter.OtherParty;
            for (int i = 0; i < roster.Count; i++)
            {
                var element = roster.GetElementCopyAtIndex(i);
                if (element.Amount <= 0 || element.EquipmentElement.Item == null) continue;
                int value = nativeValues.TryGetValue(element.EquipmentElement, out int native)
                    ? native : element.EquipmentElement.GetBaseValue();
                if (value <= 100) continue;
                var good = new MarriageValuableBarterable(payer, payee, barter.OffererParty, receivingParty, element, value);
                barter.AddBarterable<ItemBarterGroup>(good);
                added.Add(good);
            }
            return added;
        }

        internal int AvailableUnits()
        {
            var roster = OriginalParty.ItemRoster;
            int index = roster.FindIndexOfElement(ItemRosterElement.EquipmentElement);
            return index < 0 ? 0 : System.Math.Min(MaxAmount, roster.GetElementNumber(index));
        }

        internal bool HasStock() => CurrentAmount > 0 && CurrentAmount <= AvailableUnits();
    }
}
