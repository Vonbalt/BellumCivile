using System.Collections.Generic;
using System.Linq;
using BellumCivile.Behaviors;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Localization;

namespace BellumCivile
{
    // Short-lived snapshot: one heir/household lookup per realm/clan, never one per candidate pair.
    internal sealed class MarriageHouseholdPolicy
    {
        private HashSet<Hero> _crownHeirs;
        private readonly Dictionary<Clan, Hero> _clanHeirs = new Dictionary<Clan, Hero>();
        private readonly Dictionary<Clan, HashSet<Hero>> _continuation = new Dictionary<Clan, HashSet<Hero>>();
        private readonly Dictionary<Clan, FeudalTitleType?> _dowryPeerage = new Dictionary<Clan, FeudalTitleType?>();
        private readonly Dictionary<Hero, bool> _displayedCrownHeirs = new Dictionary<Hero, bool>();

        internal void UseCrownHeirs(HashSet<Hero> heirs) => _crownHeirs = heirs;

        internal FeudalTitleType? DowryPeerage(Clan clan)
        {
            if (!_dowryPeerage.TryGetValue(clan, out var rank))
                _dowryPeerage[clan] = rank = FeudalPoliticalWeightHelper.GetHighestHeldTitleRank(clan);
            return rank;
        }

        internal bool IsCrownHeirForDowry(Hero hero)
        {
            if (CrownHeirs.Contains(hero)) return true;
            // Display can recognize a reigning house's dynastic heir outside a legal hereditary line.
            // Price that status without changing the rules about who may leave their house.
            var dynastic = DynasticHeirBehavior.Instance;
            if (dynastic == null) return false;
            if (!_displayedCrownHeirs.TryGetValue(hero, out bool recognized))
                _displayedCrownHeirs[hero] = recognized = dynastic.GetReigningHeirRealmsForDisplay(hero)
                    .Any(realm => dynastic.TryGetCachedReigningDynasticHeir(realm, out Hero heir) && heir == hero);
            return recognized;
        }

        internal HashSet<Hero> CrownHeirs
        {
            get
            {
                if (_crownHeirs == null)
                {
                    _crownHeirs = new HashSet<Hero>();
                    foreach (Kingdom realm in Kingdom.All)
                    {
                        if (realm == null || realm.IsEliminated || !CrownAccessionBehavior.IsHereditaryRealm(realm)
                            || BellumMarriageStrategyHelper.MarriagePoliticalRealm(realm.RulingClan) != realm) continue;
                        Hero heir = HereditaryRealmSuccession.GetLine(realm).FirstOrDefault();
                        if (heir != null) _crownHeirs.Add(heir);
                    }
                }
                return _crownHeirs;
            }
        }

        internal bool MustRemain(Hero hero)
        {
            Clan clan = hero?.Clan;
            if (clan == null) return false;
            if (hero == clan.Leader || hero == LegalHead(clan) || CrownHeirs.Contains(hero)) return true;
            if (!_clanHeirs.TryGetValue(clan, out Hero heir))
                _clanHeirs[clan] = heir = SuccessionLawHelper.GetLegalSuccessionLine(clan).FirstOrDefault();
            return hero == heir;
        }

        internal static Hero LegalHead(Clan clan) => RegencyBehavior.Instance?.GetLegalClanHead(clan) ?? clan?.Leader;

        internal static bool IsHead(Hero hero) => hero?.Clan != null
            && (hero == hero.Clan.Leader || hero == LegalHead(hero.Clan) || hero == Hero.MainHero);

        // A protected spouse stays home. Prefer one shared household whenever the
        // other spouse can join it; only two competing obligations require a split.
        internal bool Separate(Hero first, Hero second) =>
            MarriageParticipantPolicy.IsDynasticPair(first, second)
            && (MustRemain(first) || first == Hero.MainHero) && (MustRemain(second) || second == Hero.MainHero);

        internal float AuthorityCost(Hero member, Hero spouse, Clan lineage)
        {
            int heads = (IsHead(member) ? 1 : 0) + (IsHead(spouse) ? 1 : 0);
            return 20 + heads * 15 + (lineage != member.Clan && IsLastContinuation(member) ? 40 : 0);
        }

        internal bool IsContinuation(Hero hero)
        {
            if (hero?.Clan == null) return false;
            IsLastContinuation(hero);
            return _continuation[hero.Clan].Contains(hero);
        }

        internal bool TryChoosePlayerOffer(Hero player, Hero other, Clan ordinary, out Clan destination)
        {
            destination = MustRemain(other) || IsLastContinuation(other) ? other.Clan : ordinary;
            return PlayerMarriageAgreement.CanChoose(player, other, destination, false, this, out _);
        }

        internal bool CanOfferToPlayer(Hero first, Hero second, Clan destination, out TextObject reason)
        {
            bool firstPlayer = first?.Clan == Clan.PlayerClan;
            return PlayerMarriageAgreement.CanChoose(firstPlayer ? first : second, firstPlayer ? second : first,
                destination, false, this, out reason);
        }

        internal bool IsLastContinuation(Hero departing)
        {
            Clan clan = departing?.Clan;
            if (clan == null) return false;
            if (!_continuation.TryGetValue(clan, out var remaining))
            {
                remaining = new HashSet<Hero>();
                Hero head = LegalHead(clan);
                foreach (Hero hero in clan.Heroes)
                {
                    if (hero == null || !hero.IsAlive || hero.IsDisabled || !hero.IsLord
                        || RegencyBehavior.Instance?.IsGeneratedRegent(hero) == true
                        || hero != head && !SuccessionLawHelper.IsBloodRelative(hero, head)) continue;
                    bool young = hero.IsChild;
                    bool unmarried = hero.Spouse == null && (!hero.IsFemale
                        || hero.Age <= BellumCivileConstants.MarriageFemaleMaximumAge);
                    Hero spouse = hero.Spouse;
                    Hero mother = hero.IsFemale ? hero : spouse;
                    bool couple = spouse?.IsAlive == true && mother?.IsFemale == true
                        && MarriageAllianceBehavior.ChildrenHouse(mother, hero.IsFemale ? spouse : hero) == clan
                        && mother.Age >= SuccessionLawHelper.GetAgeOfMajority() && mother.Age <= 45f;
                    // Captivity, armies and temporary recovery do not erase a family's future.
                    if (young || unmarried || couple || hero.IsPregnant && MarriageAllianceBehavior.ChildrenHouse(hero, spouse) == clan)
                        remaining.Add(hero);
                }
                _continuation[clan] = remaining;
            }
            return remaining.Contains(departing) && remaining.Count == 1;
        }

        internal bool TryChoose(Hero first, Hero second, Clan ordinary, out Clan destination)
        {
            destination = ordinary;
            if (first?.Clan == null || second?.Clan == null || ordinary == null || ordinary.IsEliminated) return false;
            if (TreatyMarriageClanContext.TryResolve(first, second, out Clan treaty))
            { destination = treaty; return true; }
            if (!BellumCivileOptions.EnableBellumStrategicMarriageLogic) return true;
            if (first.Clan == Clan.PlayerClan || second.Clan == Clan.PlayerClan)
                return TryChoosePlayerOffer(first.Clan == Clan.PlayerClan ? first : second,
                    first.Clan == Clan.PlayerClan ? second : first, ordinary, out destination);
            if (first.IsFemale == second.IsFemale || first.Clan == second.Clan) return false;
            if (ordinary != first.Clan && ordinary != second.Clan) return false;
            Hero bride = first.IsFemale ? first : second;
            if (MustRemain(bride)) destination = bride.Clan;
            Hero departing = destination == first.Clan ? second : first;
            // Protect either sex: changing the receiving house must not sacrifice another heir.
            if (MustRemain(departing))
            {
                if (!Separate(first, second)) return false;
                destination = bride == first ? second.Clan : first.Clan;
                return true;
            }
            return !IsLastContinuation(departing);
        }

        internal static Clan Resolve(Hero first, Hero second)
        {
            if (first?.Clan == null || second?.Clan == null) return null;
            Clan ordinary = Campaign.Current?.Models?.MarriageModel?.GetClanAfterMarriage(first, second);
            return new MarriageHouseholdPolicy().TryChoose(first, second, ordinary, out Clan destination) ? destination : null;
        }

        internal static bool Matches(Hero first, Hero second, Clan destination)
        {
            if (destination == null || first?.Clan == null || second?.Clan == null
                || first.Spouse != null || second.Spouse != null) return false;
            if (first.Clan == Clan.PlayerClan || second.Clan == Clan.PlayerClan)
            {
                if (!new MarriageHouseholdPolicy().CanOfferToPlayer(first, second, destination, out _)) return false;
            }
            else if (Resolve(first, second) != destination && !(BellumCivileOptions.EnableBellumStrategicMarriageLogic
                && (destination == first.Clan || destination == second.Clan)
                && new MarriageHouseholdPolicy().Separate(first, second))) return false;
            return MatchesNativeDestination(first, second, destination);
        }

        internal static bool MatchesNativeDestination(Hero first, Hero second, Clan destination)
        {
            // Another mod's replacement model must honor the outcome before we mutate spouses/clans.
            using (new NpcMarriageClanContext(first, second, destination))
                return Campaign.Current.Models.MarriageModel.GetClanAfterMarriage(first, second) == destination;
        }
    }
}
