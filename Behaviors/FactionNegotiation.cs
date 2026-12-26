using TaleWorlds.CampaignSystem;
using TaleWorlds.Localization;
using C = BellumCivile.BellumCivileConstants;

namespace BellumCivile.Behaviors
{
    // A promise is made by two particular heads of house, for one particular cause.
    // Never look up a replacement faction or a new leader when a conversation ends.
    internal sealed class FactionNegotiation
    {
        internal readonly FactionObject Faction;
        internal readonly Hero Speaker;
        internal readonly Hero Player;
        internal readonly bool Recruiting;
        internal readonly bool Disbanding;
        internal readonly string RetryKey;
        private readonly Clan _house;
        private readonly Clan _playerHouse;
        private readonly Hero _leader;
        private readonly Hero _ruler;
        private readonly FactionType _cause;

        internal FactionNegotiation(FactionObject faction, Hero speaker, Hero player, bool recruiting)
        {
            Faction = faction;
            Speaker = speaker;
            Player = player;
            Recruiting = recruiting;
            _house = speaker.Clan;
            _playerHouse = player.Clan;
            _leader = faction.Leader.Leader;
            _ruler = faction.ParentKingdom.RulingClan.Leader;
            _cause = faction.Type;
            Disbanding = !recruiting && faction.Leader == _house;
            RetryKey = $"{faction.ParentKingdom.StringId}|{_cause}|{faction.Leader.StringId}|{faction.CrownClaimTitleId}|{_house.StringId}|{recruiting}";
        }

        internal static FactionNegotiation Find(Hero speaker)
        {
            Clan player = Clan.PlayerClan;
            Clan house = speaker?.Clan;
            Kingdom realm = player?.Kingdom;
            if (realm?.RulingClan?.Leader == null || house?.Kingdom != realm || house == player
                || house == realm.RulingClan || house.Leader == null || player.Leader != Hero.MainHero) return null;
            bool recruit = player != realm.RulingClan;
            var manager = Campaign.Current?.GetCampaignBehavior<FactionManagerBehavior>();
            var faction = manager?.GetRebelFaction(recruit ? player : house);
            if (faction?.Leader?.Leader == null || faction.ParentKingdom != realm) return null;
            var meeting = new FactionNegotiation(faction, speaker, Hero.MainHero, recruit);
            return meeting.CanDiscuss(manager) ? meeting : null;
        }

        private bool CanDiscuss(FactionManagerBehavior manager)
        {
            Kingdom realm = Faction.ParentKingdom;
            if (manager == null || realm == null || realm.IsEliminated || realm.RulingClan?.Leader != _ruler
                || Player.Clan != _playerHouse
                || _playerHouse != Clan.PlayerClan || _playerHouse.Leader != Player || Player != Hero.MainHero
                || _house == _playerHouse || _house == realm.RulingClan || Speaker.Clan != _house
                || !NobleClanEligibilityHelper.IsValidRulingClan(_playerHouse, realm)
                || !NobleClanEligibilityHelper.IsValidRulingClan(_house, realm)
                || !NobleClanEligibilityHelper.IsValidRulingClan(Faction.Leader, realm)
                || Faction.Leader.Leader != _leader || Faction.Leader == realm.RulingClan
                || Faction.Type != _cause || !Faction.Members.Contains(Faction.Leader)
                || !IdeologyBehavior.IsAvailableConspiracyForRecruitment(Faction, realm)
                || CrownAccessionBehavior.Instance?.IsPending(realm) == true
                || Faction.IsJudgmentResistance || Faction.IsCommittedCrownChallenge || Faction.AwaitingPlayerEscalation
                || CivilWarConflictBehavior.IsFactionTransferPending(Faction) || manager.HasCivilWarGrace(realm))
                return false;

            if (Recruiting)
            {
                if (Faction.Leader != _playerHouse || manager.GetRebelFaction(_playerHouse) != Faction
                    || manager.GetRebelFaction(_house) != null || manager.IsClanPacified(_house)
                    || Campaign.Current?.GetCampaignBehavior<IdeologyBehavior>()?.IsRebelFactionRejoinOnCooldown(_house, Faction) == true)
                    return false;
            }
            else if (realm.RulingClan != _playerHouse || manager.GetRebelFaction(_house) != Faction
                || Disbanding != (Faction.Leader == _house)) return false;

            switch (_cause)
            {
                case FactionType.Independence:
                case FactionType.Abdication:
                    return true;
                case FactionType.InstallRuler:
                    return RoyalistClaimHelper.HasRestorationClaim(Faction.Leader, realm, manager);
                case FactionType.CrownTitleClaim:
                    return Faction.CrownClaimState() == CrownTitleClaimState.Valid
                        && (!Recruiting || FactionManagerBehavior.GetCrownClaimStrength(
                            FeudalTitleBehavior.Instance, _house, Faction.CrownClaimTitle) == null);
                default:
                    return false;
            }
        }

        internal bool CanAgree() => Speaker == _house.Leader && !DeliberationDialogueHelper.IsConversationInArmy(Speaker)
            && CanDiscuss(Campaign.Current?.GetCampaignBehavior<FactionManagerBehavior>());

        internal bool TryAgree(bool paid)
        {
            if (!CanAgree()) return false;
            var manager = Campaign.Current.GetCampaignBehavior<FactionManagerBehavior>();
            var summary = Campaign.Current.GetCampaignBehavior<RebellionSummaryBehavior>();
            string reason = paid ? "bargain_with_crown" : "persuaded_by_crown";
            if (Recruiting)
            {
                Faction.AddMember(_house);
                if (!Faction.Members.Contains(_house)) return false;
                summary?.RecordFactionJoined(_house, Faction);
                NotificationHelper.ShowClanJoinedFaction(_house, Faction);
            }
            else if (Disbanding)
            {
                manager.RemoveFaction(Faction);
                if (manager.GetRebelFaction(_house) == Faction) return false;
                summary?.RecordFactionDisbanded(Faction, reason);
                NotificationHelper.ShowFactionDisbanded(Faction, new TextObject(paid
                    ? "{=BC_Disband_BoughtLeader}its leader reached an agreement with the Crown"
                    : "{=BC_Disband_PersuadedLeader}the Crown persuaded its leader to lay aside the matter").ToString());
            }
            else
            {
                Faction.RemoveMember(_house);
                summary?.RecordFactionLeft(_house, Faction, reason);
                NotificationHelper.ShowClanLeftFaction(_house, Faction, new TextObject(paid
                    ? "{=BC_Left_BoughtMember}the Crown settled their grievances"
                    : "{=BC_Left_PersuadedMember}the Crown persuaded them to withdraw their support").ToString());
            }

            manager.ApplyPacifiedCooldown(_house, !paid ? C.RebelFactionPersuadedCommitmentDays
                : Recruiting ? C.RebelFactionBribedJoinCommitmentDays : C.RebelFactionBribedWithdrawalDays);
            return true;
        }
    }
}
