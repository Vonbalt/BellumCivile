using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.SaveSystem;

namespace BellumCivile
{
    public sealed class CourtAppealRecord
    {
        [SaveableField(1)] public Kingdom Realm;
        [SaveableField(2)] public Clan House;
        [SaveableField(3)] public Hero Speaker;
        // An unsuccessful hearing uses the house's persuasion attempt, not a success.
        [SaveableField(4)] public FactionObject Favoured;
        [SaveableField(5)] public bool Paid;
    }
}

namespace BellumCivile.Behaviors
{
    public partial class IdeologyBehavior
    {
        private List<CourtAppealRecord> _courtAppeals = new List<CourtAppealRecord>();
        private CourtHearing _hearing;

        private sealed class CourtHearing
        {
            internal Hero Player, Speaker;
            internal Clan House;
            internal Kingdom Realm;
            internal FactionObject Proposed, Current;
            internal float Gap;
            internal bool RefusedGift;
            internal bool RivalLeader => Current?.Leader == House;
            internal int Interest => Gap < 0 ? 4 : Gap <= 4 ? 3 : Gap <= 8 ? 2 : Gap <= 12 ? 1 : 0;

            internal bool AcceptsGifts => Gap <= 12 && Speaker.GetTraitLevel(DefaultTraits.Honor) < 2;

            internal int Price()
            {
                var traits = PoliticalContextBehavior.For(Speaker);
                double factor = PoliticalPersonality.BribeFactor(Speaker.GetRelation(Player),
                    Speaker.GetTraitLevel(DefaultTraits.Honor), Speaker.GetTraitLevel(DefaultTraits.Generosity));
                double reluctance = 1 + Math.Max(0, Gap) * .05 + (RivalLeader ? .5 : 0)
                    + .1 * Math.Sign(traits.Resolve) + .1 * Math.Sign(traits.Suspicion);
                return (int)Math.Round((10000 + 5000 * House.Tier) * factor * reluctance);
            }
        }

        private static bool CanApproach(Hero speaker, out FactionObject proposed, out FactionObject current)
        {
            proposed = current = null;
            var player = Clan.PlayerClan;
            var realm = player?.Kingdom;
            var house = speaker?.Clan;
            if (house == null || house == player || !CanRunCourtPolitics(realm)
                || !CourtMembershipEligibility.CanBelong(player, realm) || player.Leader != Hero.MainHero
                || !CourtMembershipEligibility.CanBelong(house, realm) || house.Leader != speaker
                || !speaker.IsAlive || speaker.IsDisabled || speaker.IsPrisoner) return false;

            var manager = Campaign.Current?.GetCampaignBehavior<FactionManagerBehavior>();
            proposed = manager?.GetIdeologicalFaction(player);
            if (proposed == null || proposed.ParentKingdom != realm || !proposed.Members.Contains(player)
                || proposed.IsAwayAtWar(player) || proposed.Members.Contains(house) || proposed.IsAwayAtWar(house)
                || (proposed.Type == FactionType.Tradition && !TraditionCourt.CanJoin(house, proposed))) return false;
            current = manager.GetIdeologicalFaction(house);
            return current == null || (current != proposed && current.ParentKingdom == realm && !current.IsAwayAtWar(house));
        }

        private bool HearingValid(CourtHearing hearing) =>
            hearing != null && hearing == _hearing && hearing.Player == Hero.MainHero
            && hearing.Speaker == Hero.OneToOneConversationHero && hearing.Speaker.Clan == hearing.House
            && hearing.Realm == hearing.House.Kingdom
            && CanApproach(hearing.Speaker, out var proposed, out var current)
            && proposed == hearing.Proposed && current == hearing.Current;

        private bool AtCourtLimit(Kingdom realm) =>
            _courtAppeals.Count(a => a.Realm == realm && a.Favoured != null) >= BellumCivileConstants.CourtAppealLimit;

        private CourtAppealRecord PreviousHearing(CourtHearing hearing) =>
            _courtAppeals.Find(a => a.Realm == hearing.Realm && a.House == hearing.House);

        private bool CanNegotiate(CourtHearing hearing) => HearingValid(hearing)
            && !AtCourtLimit(hearing.Realm) && PreviousHearing(hearing)?.Favoured == null;

        private bool RecordHearing(CourtHearing hearing, bool agreed, bool paid)
        {
            if (!CanNegotiate(hearing) || (paid && !hearing.AcceptsGifts)) return false;
            var record = PreviousHearing(hearing);
            if (record != null && !agreed) return false;
            if (record == null)
            {
                record = new CourtAppealRecord { Realm = hearing.Realm, House = hearing.House };
                _courtAppeals.Add(record);
            }
            record.Speaker = hearing.Speaker;
            record.Favoured = agreed ? hearing.Proposed : null;
            record.Paid = paid;
            return true;
        }

        // Only the forecast and the opening review get this weight. Ordinary maintenance
        // and the current faction's social score must remain unaffected.
        private CourtAppealRecord ApplyCourtAppeal(Clan house, FactionObject current, List<FactionObject> factions,
            Dictionary<FactionType, float> scores)
        {
            foreach (var appeal in _courtAppeals)
            {
                var proposed = appeal.Favoured;
                if (appeal.House != house || proposed == null || proposed == current || appeal.Realm != house.Kingdom
                    || appeal.Speaker != house.Leader || !factions.Contains(proposed) || proposed.DormantCourt
                    || !scores.ContainsKey(proposed.Type)) continue;
                scores[proposed.Type] += BellumCivileConstants.CourtAppealBonus;
                return appeal;
            }
            return null;
        }

        private void FinishCourtAppeals(Kingdom realm)
        {
            // Expire even when there were no candidates or the speaker was absent.
            if (_hearing?.Realm == realm) CloseCourtHearing();
            if (_courtAppeals.Count != 0)
                _courtAppeals.RemoveAll(a => a.Realm == realm || a.Realm == null || a.Realm.IsEliminated);
        }
    }
}
