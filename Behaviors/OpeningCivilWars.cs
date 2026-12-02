using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;

namespace BellumCivile.Behaviors
{
    public partial class FactionManagerBehavior
    {
        private bool _openingCivilWarsPending;
        private readonly List<FactionObject> _adoptedOpeningWars = new List<FactionObject>();
        private List<string> _openingCivilWarShellIds = new List<string>();
        internal bool OpeningCivilWarSetupFailed { get; private set; }

        private void SyncOpeningCivilWars(IDataStore store)
        {
            if (BellumWorldProfile.Current.OpeningCivilWars.Count == 0) return;
            store.SyncData("BC_OpeningCivilWarShellIds", ref _openingCivilWarShellIds);
            _openingCivilWarShellIds = _openingCivilWarShellIds ?? new List<string>();
        }

        internal bool IsAdoptedOpeningCivilWarShell(string id) => _openingCivilWarShellIds.Contains(id);

        internal Kingdom GetOpeningCivilWarParent(Kingdom shell) =>
            shell != null && IsAdoptedOpeningCivilWarShell(shell.StringId)
                ? GetFactionByTrackedRebelKingdomId(shell.StringId)?.ParentKingdom : null;

        private void ArmOpeningCivilWars(CampaignGameStarter starter)
            => _openingCivilWarsPending = BellumWorldProfile.Current.OpeningCivilWars.Count > 0;

        internal bool IsPendingOpeningCivilWarPair(Kingdom first, Kingdom second) =>
            _openingCivilWarsPending && first != null && second != null
                && BellumWorldProfile.Current.OpeningCivilWars.Any(war =>
                    (first.StringId == war.CrownId && second.StringId == war.RebelId)
                    || (first.StringId == war.RebelId && second.StringId == war.CrownId));

        // The first startup consumer owns adoption. Session listeners do not run in registration order.
        internal void EnsureOpeningCivilWarsAdopted()
        {
            if (!_openingCivilWarsPending) return;
            _openingCivilWarsPending = false;

            foreach (BellumWorldProfile.OpeningCivilWar opening in BellumWorldProfile.Current.OpeningCivilWars)
            {
                Kingdom crown = Kingdom.All.FirstOrDefault(realm => realm.StringId == opening.CrownId);
                Kingdom rebels = Kingdom.All.FirstOrDefault(realm => realm.StringId == opening.RebelId);
                Clan leader = rebels?.RulingClan;
                if (!TryRegisterOpeningCivilWar(opening, crown, rebels, leader))
                {
                    OpeningCivilWarSetupFailed = true;
                    BellumCivileLogger.Log($"Opening civil war not adopted: profile={BellumWorldProfile.Current.Id}; crown={opening.CrownId}; rebels={opening.RebelId}; expected leader={opening.LeaderId}; type={opening.Type}. Check realm leadership and the native war stance.");
                }
            }
        }

        private bool TryRegisterOpeningCivilWar(BellumWorldProfile.OpeningCivilWar opening,
            Kingdom crown, Kingdom rebels, Clan leader)
        {
            if (crown == null || rebels == null || crown == rebels || crown.IsEliminated || rebels.IsEliminated
                || crown.StringId != opening.CrownId || rebels.StringId != opening.RebelId
                || !NobleClanEligibilityHelper.IsValidRulingClan(crown.RulingClan, crown)
                || leader?.StringId != opening.LeaderId || rebels.RulingClan != leader
                || !NobleClanEligibilityHelper.IsValidRulingClan(leader, rebels) || !rebels.IsAtWarWith(crown)
                || IsAdoptedOpeningCivilWarShell(rebels.StringId)
                || GetFactionByTrackedRebelKingdomId(rebels.StringId) != null)
                return false;

            var faction = new FactionObject(rebels.Name?.ToString() ?? rebels.StringId, crown, leader, opening.Type);
            faction.InitializeOpeningRebellion(rebels);
            // This is an existing war, not a new faction seeking permission during pacification.
            _activeFactions.Add(faction);
            _adoptedOpeningWars.Add(faction);
            _openingCivilWarShellIds.Add(rebels.StringId);
            InvalidateFactionLookupCache();
            BellumCivileLogger.Log($"Adopted opening civil war: crown={crown.StringId}; rebels={rebels.StringId}; leader={leader.StringId}; type={opening.Type}; houses={faction.Members.Count}.");
            return true;
        }

        internal void CompleteOpeningCivilWarSetup(FeudalTitleBehavior titles)
        {
            foreach (FactionObject faction in _adoptedOpeningWars)
            {
                if (!faction.TryValidateActiveRebellion(out Kingdom rebels, out _))
                    continue;

                var crownTitle = titles.GetKingdomPoliticalTitle(faction.ParentKingdom);
                if (faction.Type == FactionType.InstallRuler && crownTitle?.TitleType >= FeudalTitleType.Kingdom)
                    titles.RegisterClaim(faction.Leader, crownTitle, FeudalClaimStrength.Strong,
                        "opening civil war", sourceHero: faction.Leader.Leader, originClan: faction.Leader);

                var score = Campaign.Current?.GetCampaignBehavior<WarScoreBehavior>()?.RegisterOpeningCivilWar(faction, rebels);
                CivilWarConflictBehavior.Instance?.Observe(faction, rebels, score);
                Campaign.Current?.GetCampaignBehavior<CivilWarInterventionBehavior>()?.ApplyLock(rebels, 30);
                Campaign.Current?.GetCampaignBehavior<RebellionSummaryBehavior>()?.RecordCivilWarStarted(faction, rebels);
            }
            _adoptedOpeningWars.Clear();
        }
    }
}
