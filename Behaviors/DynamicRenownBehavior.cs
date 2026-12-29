using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    public sealed partial class DynamicRenownBehavior : CampaignBehaviorBase
    {
        private static readonly MethodInfo SetTier = typeof(Clan).GetProperty(nameof(Clan.Tier))?.GetSetMethod(true);
        private Dictionary<Clan, CampaignTime> _deadlines = new Dictionary<Clan, CampaignTime>();
        private List<Clan> _protectedHouseholds = new List<Clan>();
        private List<Clan> _newHouses = new List<Clan>();

        internal static DynamicRenownBehavior Current => Campaign.Current?.CampaignBehaviorManager?.GetBehavior<DynamicRenownBehavior>();

        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, _ => RefreshSettings());
            CampaignEvents.OnPlayerCharacterChangedEvent.AddNonSerializedListener(this, (_, next, party, changed) => RefreshSettings());
            CampaignEvents.HourlyTickEvent.AddNonSerializedListener(this, Hourly);
            CampaignEvents.OnClanCreatedEvent.AddNonSerializedListener(this, OnCreated);
            CampaignEvents.CompanionRemoved.AddNonSerializedListener(this, (_, __) => ProtectCompanions(Clan.PlayerClan));
            CampaignEvents.ClanTierIncrease.AddNonSerializedListener(this, (house, _) =>
            {
                CheckRecovery(house);
                ProtectCompanions(house);
            });
            RegisterReputationEvents();
        }

        public override void SyncData(IDataStore store)
        {
            store.SyncData("bc_renown_deadlines", ref _deadlines);
            store.SyncData("bc_renown_companions", ref _protectedHouseholds);
            store.SyncData("bc_renown_founded", ref _newHouses);
            if (_deadlines == null) _deadlines = new Dictionary<Clan, CampaignTime>();
            if (_protectedHouseholds == null) _protectedHouseholds = new List<Clan>();
            if (_newHouses == null) _newHouses = new List<Clan>();
        }

        internal static bool Eligible(Clan house) => house != null && !house.IsEliminated && !house.IsBanditFaction
            && (!house.IsMinorFaction || house == Clan.PlayerClan);

        internal static bool AppliesTo(Clan house) => BellumCivileOptions.DynamicRenown && Eligible(house)
            && (BellumCivileOptions.DynamicRenownForNpcs || house == Clan.PlayerClan);

        internal static float Earned(Clan house, float amount)
        {
            int percent = BellumCivileOptions.RenownGainPercent;
            return percent == 100 || !(amount > 0f) || !AppliesTo(house) ? amount : amount * percent / 100f;
        }

        internal static int Threshold(Clan house) =>
            Campaign.Current.Models.ClanTierModel.GetRequiredRenownForTier(house.Tier);

        internal static int LowestTier(Clan house) => Math.Max(Campaign.Current.Models.ClanTierModel.MinClanTier,
            house.IsNoble ? 1 : 0);

        private void OnCreated(Clan house, bool companion)
        {
            // Settlement rebels receive their initial award AFTER OnClanCreated.
            if ((companion || house.IsRebelClan) && NeedsFoundingFloor(house))
                _newHouses.Add(house);
        }

        private static bool NeedsFoundingFloor(Clan house) => AppliesTo(house)
            || Eligible(house) && Campaign.Current.Models.ClanTierModel is BellumClanTierModel model && model.Custom;

        private void FinishFounding(Clan house)
        {
            if (_newHouses.Remove(house) && NeedsFoundingFloor(house))
                house.Renown = Math.Max(house.Renown, Threshold(house));
        }

        internal static float Scaled(float amount) => BellumCivileOptions.DynamicRenown
            ? amount * BellumCivileOptions.RenownLossPercent / 100f : 0f;

        internal static void Lose(Clan house, float amount, RenownLoss reason = RenownLoss.Other)
        {
            if (AppliesTo(house)) Debit(house, Scaled(amount), reason);
        }

        internal static void Reward(Clan house, float amount)
        {
            if (amount > 0 && AppliesTo(house) && Current != null)
                house.AddRenown(amount);
        }

        // Treaties and the test command specify an exact amount. Vanilla ignores negative awards.
        internal static float Debit(Clan house, float amount, RenownLoss reason = RenownLoss.Silent)
        {
            if (house == null || !(amount > 0f) || float.IsInfinity(amount)) return 0f;
            if (reason != RenownLoss.Treaty && !AppliesTo(house)) return 0f;
            var behavior = Current;
            if (behavior == null && reason != RenownLoss.Silent && reason != RenownLoss.Treaty) return 0f;
            behavior?.FinishFounding(house);
            float before = house.Renown;
            if (!(before > 0f)) return 0f;
            behavior?.CheckRecovery(house);
            house.Renown = Math.Max(0f, before - amount);
            float lost = before - house.Renown;
            if (reason != RenownLoss.Silent && lost > 0f && house == Clan.PlayerClan)
                ReportLoss(reason, lost, house.Renown);
            if (lost > 0f && behavior != null && AppliesTo(house)
                && house.Tier > LowestTier(house) && !behavior._deadlines.ContainsKey(house))
            {
                int threshold = Threshold(house);
                // A deliberately raised requirement takes effect on the next real loss.
                // Without custom tiers, keep the legacy protection for mismatched saves.
                if (house.Renown < threshold && (before >= threshold
                    || Campaign.Current.Models.ClanTierModel is BellumClanTierModel model && model.Custom))
                    behavior.StartDecline(house, BellumCivileOptions.RenownGraceDays);
            }
            return lost;
        }

        private void StartDecline(Clan house, int days)
        {
            if (days == 0)
            {
                Demote(house);
                return;
            }
            _deadlines[house] = CampaignTime.Now + CampaignTime.Days(days);
            if (house == Clan.PlayerClan)
                Notify(new TextObject("{=BC_Renown_Falling}Your house is losing standing. Restore your renown to {MINIMUM} within {DAYS} days or your clan will fall in tier.")
                    .SetTextVariable("MINIMUM", Threshold(house)).SetTextVariable("DAYS", days), Colors.Red);
        }

        internal bool IsDeclining(Clan house, out CampaignTime deadline)
        {
            deadline = CampaignTime.Zero;
            return house != null && _deadlines.TryGetValue(house, out deadline)
                && AppliesTo(house) && house.Renown < Threshold(house);
        }

        internal void CheckRecovery(Clan house)
        {
            if (house == null || !_deadlines.ContainsKey(house)) return;
            if (!AppliesTo(house))
                _deadlines.Remove(house);
            else if (house.Renown >= Threshold(house))
            {
                _deadlines.Remove(house);
                if (house == Clan.PlayerClan)
                    Notify(new TextObject("{=BC_Renown_Recovered}Your house has recovered its standing at court."), Colors.Green);
            }
        }

        internal void RefreshSettings()
        {
            foreach (var house in _deadlines.Keys.ToArray()) CheckRecovery(house);
            _newHouses.RemoveAll(house => !NeedsFoundingFloor(house));
            var settings = BellumCivileOptions.TierSettings;
            if (settings == null) return;
            if (!BellumClanTierModel.Valid(settings))
                Notify(new TextObject("{=BC_Renown_InvalidTiers}Each clan tier must require more renown than the last. The usual requirements apply until you correct them."), Colors.Red);
            else if (!(Campaign.Current.Models.ClanTierModel is BellumClanTierModel model && model.Custom))
                Notify(new TextObject("{=BC_Renown_OtherTiers}This campaign uses a different clan tier system. Bellum's custom requirements do not apply."), Colors.Red);
        }

        private void Hourly()
        {
            _reportedBattle = null;
            _reportedFief = null;
            if (_deadlines.Count == 0 && _newHouses.Count == 0) return;
            while (_newHouses.Count != 0) FinishFounding(_newHouses[_newHouses.Count - 1]);
            foreach (var pair in _deadlines.ToArray())
            {
                CheckRecovery(pair.Key);
                if (pair.Value <= CampaignTime.Now && _deadlines.Remove(pair.Key))
                    Demote(pair.Key);
            }
        }

        private void Demote(Clan house)
        {
            int tier = Math.Max(LowestTier(house), Campaign.Current.Models.ClanTierModel.CalculateTier(house));
            if (tier >= house.Tier) return;
            if (SetTier == null)
            {
                BellumCivileLogger.Log("Cannot lower clan tier: the game no longer exposes the Tier setter.");
                return;
            }
            SetTier.Invoke(house, new object[] { tier });
            if (house.Leader != null && house.Companions.Count > house.CompanionLimit && !_protectedHouseholds.Contains(house))
                _protectedHouseholds.Add(house);
            // The native announcement always says "increased", even for a reset.
            CampaignEventDispatcher.Instance.OnClanTierChanged(house, false);
            if (house == Clan.PlayerClan)
            {
                var message = new TextObject("{=BC_Renown_TierReduced}{CLAN} has fallen to Clan Tier {TIER} as its renown has waned.")
                    .SetTextVariable("CLAN", house.Name).SetTextVariable("TIER", house.Tier);
                MBInformationManager.AddQuickInformation(message);
                Notify(message, Colors.Red);
            }
        }

        internal bool ProtectCompanions(Clan house)
        {
            if (house == null || !_protectedHouseholds.Contains(house)) return false;
            if (!house.IsEliminated && house.Leader != null && house.Companions.Count > house.CompanionLimit) return true;
            _protectedHouseholds.Remove(house);
            return false;
        }

        private static void Notify(TextObject message, Color color) =>
            InformationManager.DisplayMessage(new InformationMessage(message.ToString(), color));
    }
}
