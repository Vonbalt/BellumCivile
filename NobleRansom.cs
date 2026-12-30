using System;
using BellumCivile.Behaviors;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.BarterSystem;
using TaleWorlds.CampaignSystem.BarterSystem.Barterables;

namespace BellumCivile
{
    internal static class NobleRansom
    {
        private const int Reserve = 1000;

        internal static bool Applies(Hero captive) => captive?.Clan != null
            && captive != Hero.MainHero && !captive.Clan.IsBanditFaction;

        // Only releases use this price. The base model also prices donations, prison breaks and sales.
        internal static int CaptorPrice(int modelValue, int percent)
        {
            int ordinary = Math.Max(1, (int)(modelValue * 0.9f));
            return (int)Math.Min(int.MaxValue / 2, Math.Max(1L, (long)ordinary * percent / 100));
        }

        internal static int HouseholdValue(int price, float weeks) =>
            (int)(price * (1d + 0.1d * Math.Min(5f, Math.Max(0f, weeks))));

        internal static int Quote(int householdValue) => Math.Max(1, (int)(householdValue * 1.1f));

        internal static bool CanPay(Hero payer, int price) => price > 0 && payer?.IsAlive == true
            && !payer.IsDisabled && payer.Gold - (payer == Hero.MainHero ? 0 : Reserve) >= price;

        internal static Hero FindPayer(Hero captive, int price)
        {
            Clan house = captive.Clan;
            if (house == Clan.PlayerClan)
                return !Hero.MainHero.IsPrisoner && CanPay(Hero.MainHero, price) ? Hero.MainHero : null;

            Hero head = house.Leader;
            if (head?.IsPrisoner == true)
            {
                Hero sponsor = null;
                foreach (var lord in house.AliveLords)
                    if (lord != captive && !lord.IsChild && !lord.IsPrisoner && CanPay(lord, price)
                        && (sponsor == null || lord.Gold > sponsor.Gold))
                        sponsor = lord;
                if (sponsor != null) return sponsor;
            }
            return CanPay(head, price) && (!head.IsPrisoner || head == captive) ? head : null;
        }

        internal static bool MayRelease(Hero captive)
        {
            if (captive?.IsPrisoner != true || !captive.IsAlive || captive.PartyBelongedToAsPrisoner == null
                || HostageCustodyGuard.IsProtected(captive)) return false;
            bool allowed = true;
            CampaignEventDispatcher.Instance.CanHeroBeReleased(captive, ref allowed);
            return allowed;
        }

        internal static bool TryPay(Hero captive, Hero payer, Hero payee, int price)
        {
            if (payee?.IsAlive != true || payer == payee || !CanPay(payer, price) || !MayRelease(captive)) return false;
            // Release callbacks can clear the courier's fields, or another mod can veto release.
            EndCaptivityAction.ApplyByRansom(captive, payer);
            if (captive.IsPrisoner) return false;
            GiveGoldAction.ApplyBetweenCharacters(payer, payee, price);
            Thank(captive, payer);
            return true;
        }

        internal static void Negotiate(Clan captor, Hero captive, Hero payer)
        {
            // ExecuteAiBarter constructs gold entries for the two clan leaders, even when
            // a different relative is paying. Let the native balancer use the actual parties.
            var data = new BarterData(captor.Leader, payer, null, null, isAiBarter: true);
            data.AddBarterGroup(new DefaultsBarterGroup());
            var release = new SetPrisonerFreeBarterable(captive, captor.Leader, captive.PartyBelongedToAsPrisoner, payer);
            release.SetIsOffered(true);
            data.AddBarterable<DefaultsBarterGroup>(release, isContextDependent: true);
            CampaignEventDispatcher.Instance.OnBarterablesRequested(data);
            Campaign.Current.BarterManager.ExecuteAIBarter(data, captor, captive.Clan, captor.Leader, payer);
        }

        internal static void Thank(Hero freed, Hero benefactor, string source = RelationMemorySources.PaidRansom)
        {
            if (freed?.IsAlive != true || freed.IsPrisoner || benefactor?.IsAlive != true || freed == benefactor) return;
            int amount = source == RelationMemorySources.ExchangeRelease ? 5 : 10;
            RelationMemoryService.ApplyChange(freed, benefactor, amount, freed == Hero.MainHero || benefactor == Hero.MainHero,
                source, 8f, RelationMemoryScope.Personal);
        }
    }
}
