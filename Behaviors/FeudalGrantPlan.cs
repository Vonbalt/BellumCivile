using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    internal enum GrantAudience { Vassals, Family, Retainers }

    internal sealed class FeudalGrantPlan
    {
        internal readonly FeudalTitleRecord Root;
        internal readonly Hero Recipient;
        internal readonly Clan Source, Destination;
        internal readonly Hero Donor;
        internal readonly GrantAudience Audience;
        internal readonly bool IncludeHoldings;
        internal readonly List<FeudalTitleRecord> Titles = new List<FeudalTitleRecord>();
        internal readonly List<Settlement> Fiefs = new List<Settlement>();
        internal readonly List<Hero> Household = new List<Hero>();
        internal int Influence, Gold, Relation;
        internal bool Peer, Independent, RoyalGrant, IsHeir;
        internal TextObject Block;
        private readonly FeudalTitleBehavior _titles;
        private readonly PartitionSuccessionBehavior _partition;

        private static T Service<T>() where T : CampaignBehaviorBase => Campaign.Current.GetCampaignBehavior<T>();
        private static Hero Head(Clan house) => RegencyBehavior.Instance?.GetLegalClanHead(house) ?? house?.Leader;
        internal static string Name(FeudalTitleRecord title) => FeudalTitleDisplayHelper.FormatTitleName(title, Clan.PlayerClan);

        internal static TextObject OpenBlock(FeudalTitleRecord title)
        {
            var source = Clan.PlayerClan;
            if (source?.Kingdom == null || source.IsUnderMercenaryService || source.Kingdom.IsEliminated
                || BellumKingdomVisibilityHelper.IsTemporaryBellumKingdom(source.Kingdom)
                || source.Leader != Hero.MainHero || Head(source) != Hero.MainHero)
                return new TextObject("{=BC_Grant_Lawful}Only the head of a settled noble house may grant land.");
            if (title?.IsActive != true || title.IsDeliberatelyDissolved
                || (title.DeFactoHolderClanId != source.StringId && title.DeJureHolderClanId != source.StringId))
                return new TextObject("{=BC_Grant_NotOurs}Your house does not hold this title.");
            if (Service<FeudalTitleBehavior>().IsRealmSovereignTitle(source.Kingdom, title))
                return new TextObject("{=BC_Grant_Crown}You cannot give away the ruling title of your realm.");
            return null;
        }

        private static bool IsKin(Hero hero, PartitionSuccessionBehavior partition)
        {
            var source = Clan.PlayerClan;
            return hero != null && hero != Hero.MainHero && hero.IsAlive && !hero.IsDisabled && !hero.IsNotable
                && (hero.Clan == source ? HouseholdMembership.IsFamily(hero)
                    : hero == Head(hero.Clan) && partition.SharesDynasty(source, hero.Clan))
                && (hero.OriginClan == null || partition.SharesDynasty(source, hero.OriginClan))
                && HouseholdMembership.IsBloodRelative(Hero.MainHero, hero);
        }

        internal static IEnumerable<Hero> Candidates(GrantAudience audience)
        {
            var source = Clan.PlayerClan;
            if (source?.Kingdom == null) yield break;
            var partition = Service<PartitionSuccessionBehavior>();
            if (audience != GrantAudience.Vassals)
                foreach (var h in HouseholdMembership.Members(source))
                    if (audience == GrantAudience.Family ? IsKin(h, partition)
                        : h.IsAlive && !h.IsDisabled && !h.IsChild && h != Hero.MainHero && HouseholdMembership.IsRetainer(h))
                        yield return h;
            if (audience == GrantAudience.Retainers) yield break;
            var titles = Service<FeudalTitleBehavior>();
            foreach (var house in source.Kingdom.Clans)
            {
                if (house == null || house == source || house.IsEliminated || house.IsUnderMercenaryService
                    || house.Leader?.IsAlive != true || NobleClanEligibilityHelper.IsNonPlayerMinorClan(house)) continue;
                Hero h = Head(house);
                if (h == null || !h.IsAlive) continue;
                if (IsKin(h, partition))
                {
                    if (audience == GrantAudience.Family) yield return h;
                }
                else if (audience == GrantAudience.Vassals && (source.Kingdom.RulingClan == source
                    || titles.IsClanWithinDeFactoAuthority(house, source))) yield return h;
            }
        }

        internal FeudalGrantPlan(FeudalTitleRecord title, Hero recipient, GrantAudience audience, bool include,
            bool checkPrice = true)
        {
            Source = Clan.PlayerClan;
            Donor = Hero.MainHero;
            Root = title;
            Recipient = recipient;
            Audience = audience;
            IncludeHoldings = include && title?.TitleType > FeudalTitleType.Barony;
            Destination = recipient?.Clan == Source ? null : recipient?.Clan;
            _titles = Service<FeudalTitleBehavior>();
            _partition = Service<PartitionSuccessionBehavior>();
            Block = OpenBlock(title);
            if (Block != null) return;
            Influence = Cost(audience, title.TitleType, out Gold);
            Titles.Add(title);
            if (IncludeHoldings)
                Titles.AddRange(_titles.GetTitleAndDescendants(title)
                    .Where(t => t.TitleId != title.TitleId && t.IsActive && !t.IsDeliberatelyDissolved
                        && (t.DeJureHolderClanId == Source.StringId || t.DeFactoHolderClanId == Source.StringId))
                    .OrderByDescending(t => t.TitleType).ThenBy(t => t.TitleId, StringComparer.Ordinal));
            Block = Validate(checkPrice);
            // A blocked choice still previews the benefit. Prefer the royal service's
            // exact quote when it has supplied one.
            if (Relation == 0 && Recipient != null)
                Relation = audience == GrantAudience.Retainers
                    ? (Root.DeJureHolderClanId == Source.StringId
                        ? BellumCivileConstants.SubinfeudationFullRightsRelationGain : BellumCivileConstants.SubinfeudationPossessionRelationGain)
                    : FeudalTitlePlayerActionService.CalculateGrantRelationGain(Root.TitleType,
                        Destination != null && _titles.HasActiveClaim(Destination, Root),
                        Root.DeJureHolderClanId == Source.StringId && Root.DeFactoHolderClanId == Source.StringId, Independent);
        }

        internal static int Cost(GrantAudience audience, FeudalTitleType rank, out int gold)
        {
            gold = 0;
            if (audience == GrantAudience.Family) return 50;
            if (audience == GrantAudience.Vassals) return (int)FeudalTitlePlayerActionService.GrantInfluenceCost;
            switch (rank)
            {
                case FeudalTitleType.Barony: gold = BellumCivileConstants.SubinfeudationGoldCost; return (int)BellumCivileConstants.SubinfeudationInfluenceCost;
                case FeudalTitleType.County: gold = 30000; return 600;
                case FeudalTitleType.Duchy: gold = 50000; return 750;
                default: gold = 100000; return 1000;
            }
        }

        internal static bool CanElevate(int current, int target, bool package, bool supported) =>
            (target <= current + 1 || package) && (target == (int)FeudalTitleType.Barony || supported);

        internal static bool MayGrantRank(FeudalTitleType target, FeudalTitleType highest,
            FeudalTitleType? crown, bool ruler, bool inheritance) =>
            (!crown.HasValue || target < crown.Value) &&
            (target < highest || target == highest && inheritance && !ruler);

        private TextObject Validate(bool checkPrice)
        {
            var realm = Source.Kingdom;
            bool ruler = realm.RulingClan == Source;
            bool kin = Audience == GrantAudience.Family;
            bool retainer = Audience == GrantAudience.Retainers;
            if (Recipient == null || !Candidates(Audience).Contains(Recipient))
                return new TextObject("{=BC_Grant_Select}Choose who shall receive these lands.");
            if (_partition.HasActivePartition(Source) || _partition.HasActivePartition(Destination)
                || _partition.HasCrossClanShare(Recipient) || CrownAccessionBehavior.Instance?.IsPending(realm) == true
                || CrownAccessionBehavior.Instance?.IsPendingCrownHeir(Recipient) == true || _partition.GrantPending)
                return new TextObject("{=BC_Grant_Unsettled}Wait until the outstanding succession or grant has been settled.");
            var highest = _titles.GetHighestDeFactoTitleHeldByClan(Source);
            var crown = _titles.GetRealmSovereignTitle(realm) ?? _titles.GetKingdomPoliticalTitle(realm);
            RoyalGrant = ruler && Audience == GrantAudience.Vassals && !IncludeHoldings;
            Independent = RoyalGrant && crown != null && Root.TitleType == crown.TitleType;
            var held = new HashSet<string>(Titles.Select(t => t.TitleId));
            var footing = new HashSet<string>();
            foreach (var t in Titles)
            {
                if (_titles.IsRealmSovereignTitle(realm, t) || t.IsDeliberatelyDissolved
                    || _titles.IsCrownProtectedForGrant(t)
                    || Service<ClaimFeudBehavior>()?.HasActiveDisputeForTitle(t.TitleId) == true)
                    return new TextObject("{=BC_Grant_Disputed}The grant includes a disputed or reserved title.");
                bool possession = t.DeFactoHolderClanId == Source.StringId;
                bool legal = t.DeJureHolderClanId == Source.StringId;
                if ((!possession || !legal) && !RoyalGrant && !(retainer && possession && Root.TitleType == FeudalTitleType.Barony))
                    return new TextObject("{=BC_Grant_Tenure}Your house must hold these lands both by right and in fact.");
                if (t.TitleType != FeudalTitleType.Barony || !possession) continue;
                var s = Settlement.Find(t.CapitalSettlementId);
                if (s?.Town == null || s.OwnerClan != Source || s.Town.IsOwnerUnassigned || s.SiegeEvent != null
                    || s.Party?.MapEvent != null || FiefDeliberationBehavior.IsAwaitingAllocation(s)
                    || CompanionSubinfeudationService.HasPendingOwnershipDecision(realm, s)
                    || Service<FiefDeliberationBehavior>()?.HasPendingFiefVoteForSettlement(realm, s) == true
                    || !_titles.TryGetBarony(s, out var actual) || actual.TitleId != t.TitleId || Fiefs.Contains(s))
                    return new TextObject("{=BC_Grant_Occupied}One of these holdings is under siege, occupied or awaiting a ruling.");
                Fiefs.Add(s);
            }
            if (Fiefs.Any(MarriageEstate.Pledged))
                return new TextObject("{=BC_Estate_PledgedLand}Your house has pledged a village on these lands as part of a marriage settlement.");
            if ((Independent || Destination != null && Destination.Kingdom != realm) && Fiefs.Any(MarriageEstate.Burdened))
                return new TextObject("{=BC_Estate_Foreign}These lands are bound by a marriage settlement and cannot be given away outside the realm.");
            if (kin)
            {
                var estate = FeudalInheritancePlanner.BuildPlan(Source, Hero.MainHero, BellumCivileOptions.PartitionSuccessionMainHeirReservedFiefs);
                if (Recipient == SuccessionLawHelper.GetLegalSuccessionLine(Source).FirstOrDefault()
                    || Recipient == SuccessionLawHelper.GetVisibleSuccessionLine(Source).FirstOrDefault())
                    return new TextObject("{=BC_Grant_Primary}The heir to your house must remain with the main line.");
                if (!estate.IsValid || estate.PrimaryTitleChain.Any(t => held.Contains(t.TitleId))
                    || estate.ReservedPersonalFiefs.Any(f => Fiefs.Contains(f.Settlement)))
                    return new TextObject("{=BC_Grant_Seat}These lands are reserved for the heir to your house.");
                var projection = EstateInheritancePolicy.BuildProjection(Source);
                IsHeir = projection != null && projection.DomesticHeirs.Contains(Recipient)
                    && projection.Shares.Any(s => s.Heir == Recipient && !s.IsEscheat && (s.Fiefs.Count > 0 || s.Titles.Count > 0));
            }
            Peer = highest?.TitleType == Root.TitleType;
            if (!RoyalGrant)
            {
                if (highest == null || !MayGrantRank(Root.TitleType, highest.TitleType, crown?.TitleType, ruler, kin && IsHeir))
                    return new TextObject("{=BC_Grant_Peer}Only an heir receiving a share of your estate may be raised to your own rank.");
                if (!ruler && !Peer && !_titles.IsGrantBelowRetainedTitle(Root, Source, held))
                    return new TextObject("{=BC_Grant_Authority}You would hold no superior title under which this house could owe you fealty.");
            }

            foreach (var t in Titles.OrderBy(t => t.TitleType))
            {
                bool supported = t.TitleType == FeudalTitleType.Barony ||
                    _titles.GetChildTitles(t).Concat(_titles.GetChildTitles(t, FeudalHierarchyMode.DeFacto))
                    .Any(child => child.IsActive && (footing.Contains(child.TitleId)
                        || Destination != null && (child.DeFactoHolderClanId == Destination.StringId
                            || child.DeJureHolderClanId == Destination.StringId)));
                if (supported) footing.Add(t.TitleId);
                else if (t != Root)
                    return new TextObject("{=BC_Grant_Unsupported}One of the lesser titles would have no lands to support it.");
            }
            int rank = Destination == null ? -1 : (int?)_titles.GetHighestDeFactoTitleHeldByClan(Destination)?.TitleType ?? -1;
            if (!CanElevate(rank, (int)Root.TitleType, IncludeHoldings && Fiefs.Count > 0, footing.Contains(Root.TitleId))
                || Destination == null && Fiefs.Count == 0)
                return new TextObject("{=BC_Grant_Include}Include the lands beneath this title. The recipient needs holdings to support the new rank.");
            if (Fiefs.Count > 0 && Source.Fiefs.Count <= Fiefs.Count || _titles.WouldLoseGrantFooting(Source, Titles))
                return new TextObject("{=BC_Grant_Last}Your house would lose its last holding or be left without land to support a title it keeps.");
            if (Destination == null)
            {
                if (kin && Recipient.Age < SuccessionLawHelper.GetAgeOfMajority() && !BellumCivileOptions.AllowNewRegencies)
                    return new TextObject("{=BC_Grant_Regency}A minor cannot found a house while new regencies are forbidden.");
                if (retainer && Recipient.PartyBelongedTo != null && !Recipient.PartyBelongedTo.IsMainParty
                    && Recipient.PartyBelongedTo.LeaderHero != Recipient)
                    return new TextObject("{=BC_Grant_Recall}Recall this retainer from the other party first.");
                if (retainer && (Recipient.IsChild || Recipient.Age < SuccessionLawHelper.GetAgeOfMajority()
                    || CompanionSubinfeudationService.IsLeadingCaravan(Recipient)
                    || _titles.GetParentTitle(Titles.First(t => t.TitleType == FeudalTitleType.Barony), FeudalHierarchyMode.DeFacto) == null))
                    return new TextObject("{=BC_Grant_Retainer}This retainer cannot establish a vassal house here.");
                Household.Add(Recipient);
                if (kin)
                {
                    var primary = SuccessionLawHelper.GetLegalSuccessionLine(Source).FirstOrDefault();
                    Household.AddRange(new[] { Recipient.Spouse }.Concat(Recipient.Children)
                        .Where(h => h != null && h.IsAlive && h.Clan == Source && h != Hero.MainHero
                            && h != primary && h != Hero.MainHero.Spouse && h != Recipient && !h.IsPlayerCompanion
                            && !_partition.HasCrossClanShare(h) && CrownAccessionBehavior.Instance?.IsPendingCrownHeir(h) != true)
                        .Distinct());
                }
                if (Household.Any(h => h.IsDisabled || h.IsPrisoner || h.IsTraveling || h.PartyBelongedTo?.MapEvent != null
                    || h.PartyBelongedTo?.SiegeEvent != null || h.PartyBelongedTo?.IsCurrentlyAtSea == true
                    || h.PartyBelongedTo?.IsCaravan == true || RegencyBehavior.Instance?.IsActingRegent(h) == true))
                    return new TextObject("{=BC_Grant_Busy}The new household must be free of captivity, voyages and battle.");
            }
            if (RoyalGrant)
            {
                var royal = FeudalTitlePlayerActionService.GetGrantPreview(Source, Root);
                var target = royal.Recipients.FirstOrDefault(p => p.Clan == Destination);
                if (target?.CanReceive != true) return new TextObject("{=BC_Grant_NotEligible}This house cannot receive the title.");
                Relation = target.RelationGain;
            }
            if (checkPrice && (Source.Influence < Influence || Hero.MainHero.Gold < Gold))
                return new TextObject("{=BC_Grant_Price}You lack the gold or influence to make this grant.");
            return null;
        }
    }
}
