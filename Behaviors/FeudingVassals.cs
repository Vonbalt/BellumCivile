using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    // The private war is the only source of this allegiance. Never register a
    // client, treaty or alliance for a house that is already a vassal.
    internal sealed class FeudingVassals
    {
        private readonly Dictionary<Kingdom, Kingdom> _parents = new Dictionary<Kingdom, Kingdom>();
        private readonly Dictionary<Kingdom, List<Kingdom>> _houses = new Dictionary<Kingdom, List<Kingdom>>();
        private readonly Dictionary<Kingdom, ClaimFeudWarRecord> _wars = new Dictionary<Kingdom, ClaimFeudWarRecord>();
        private static readonly FeudingVassals Empty = new FeudingVassals();
        internal static FeudingVassals Current =>
            Campaign.Current?.CampaignBehaviorManager?.GetBehavior<ClaimFeudWarBehavior>()?.Vassals ?? Empty;

        internal FeudingVassals(IEnumerable<ClaimFeudWarRecord> wars = null)
        {
            if (wars == null) return;
            Dictionary<string, Kingdom> realms = null;
            foreach (var war in wars)
            {
                if (war?.IsActive != true) continue;
                if (realms == null)
                {
                    realms = new Dictionary<string, Kingdom>();
                    foreach (var realm in Kingdom.All)
                        if (!string.IsNullOrEmpty(realm?.StringId) && !realm.IsEliminated) realms[realm.StringId] = realm;
                }
                if (!realms.TryGetValue(war.ParentKingdomId, out var parent)
                    || BellumKingdomVisibilityHelper.IsTemporaryBellumKingdom(parent)) continue;
                foreach (var id in new[] { war.ClaimantKingdomId, war.HolderKingdomId })
                {
                    if (!realms.TryGetValue(id, out var house) || !IsShell(house) || _parents.ContainsKey(house)) continue;
                    _parents.Add(house, parent);
                    _wars.Add(house, war);
                    if (!_houses.TryGetValue(parent, out var members)) _houses[parent] = members = new List<Kingdom>();
                    members.Add(house);
                }
            }
        }

        internal static bool IsShell(Kingdom realm) => BellumKingdomVisibilityHelper.IsTemporaryFeudKingdom(realm);
        internal Kingdom Parent(Kingdom house) =>
            house != null && _parents.TryGetValue(house, out var parent) ? parent : null;
        internal static Kingdom Realm(Kingdom realm) => IsShell(realm) ? Current.Parent(realm) ?? realm : realm;
        internal ClaimFeudWarRecord War(Kingdom house) =>
            house != null && _wars.TryGetValue(house, out var war) ? war : null;
        internal static TextObject Dispute(Clan clan)
        {
            var war = Current.War(clan?.Kingdom);
            var title = war == null ? null : Campaign.Current?.GetCampaignBehavior<FeudalTitleBehavior>()?.GetTitle(war.TargetTitleId);
            return title == null ? TextObject.GetEmpty()
                : new TextObject("{=BC_PrivateWar_Dispute} over {TITLE}").SetTextVariable("TITLE", FeudalTitleDisplayHelper.FormatTitleName(title));
        }
        internal IReadOnlyList<Kingdom> Houses(Kingdom realm)
        {
            if (realm != null && _houses.TryGetValue(realm, out var houses)) return houses;
            return Array.Empty<Kingdom>();
        }

        internal static float DefensiveStrength(Kingdom realm)
        {
            realm = Realm(realm);
            if (realm == null) return 0f;
            float strength = realm.CurrentTotalStrength;
            var houses = Current.Houses(realm);
            for (int i = 0; i < houses.Count; i++) strength += houses[i].CurrentTotalStrength * 0.5f;
            return strength;
        }

        internal static IEnumerable<Settlement> Estates(Kingdom realm)
        {
            if (realm == null) return Array.Empty<Settlement>();
            var houses = Current.Houses(realm);
            if (houses.Count == 0) return realm.Settlements;
            return realm.Settlements.Concat(houses.SelectMany(h => h.Settlements)).Distinct();
        }

        internal static bool ExternalPair(Kingdom first, Kingdom second) =>
            (IsShell(first) || IsShell(second)) && Realm(first) != Realm(second);

        // Never fold a private battle into a Crown war. Only an external pair
        // changes identity; ordinary civil wars and client wars keep their keys.
        internal static (Kingdom First, Kingdom Second) ScorePair(Kingdom first, Kingdom second)
        {
            if (first == null || second == null || !ExternalPair(first, second)) return (first, second);
            var a = Realm(first);
            var b = Realm(second);
            var clients = ClientKingdomBehavior.Instance;
            var left = clients?.GetSuzerain(a) ?? a;
            var right = clients?.GetSuzerain(b) ?? b;
            return (left != a || right != b) && left != right && left.IsAtWarWith(right)
                ? (left, right) : (a, b);
        }

        // Only the principal declaration runs the political listeners. Auxiliary
        // stances let native parties fight without generating another campaign.
        internal void Mirror(Kingdom first, Kingdom second, bool war)
        {
            if (_parents.Count == 0 || first == null || second == null || first == second
                || IsShell(first) || IsShell(second) || first.IsEliminated || second.IsEliminated
                || first.IsAtWarWith(second) != war) return;
            if (BellumKingdomVisibilityHelper.IsCivilWarShell(first) || BellumKingdomVisibilityHelper.IsCivilWarShell(second))
                return;
            foreach (var a in Houses(first))
            {
                Match(a, second, war);
                foreach (var b in Houses(second)) Match(a, b, war);
            }
            foreach (var b in Houses(second)) Match(first, b, war);
        }

        private static void Match(Kingdom first, Kingdom second, bool war)
        {
            if (first == second || first.IsEliminated || second.IsEliminated || first.IsAtWarWith(second) == war) return;
            if (war) FactionManager.DeclareWar(first, second);
            else MakePeaceAction.Apply(first, second);
        }

        // After reintegration, remove only the empty shell's stances. A peace
        // action here would release prisoners while the invasion is still live.
        internal static void Retire(Kingdom house)
        {
            if (!IsShell(house) || house.IsEliminated) return;
            foreach (var enemy in house.FactionsAtWarWith.OfType<Kingdom>().ToList())
                if (house.IsAtWarWith(enemy)) FactionManager.SetNeutral(house, enemy);
        }

        internal void Reconcile(bool loading)
        {
            foreach (var pair in _parents)
            {
                var house = pair.Key;
                var parent = pair.Value;
                foreach (var enemy in house.FactionsAtWarWith.OfType<Kingdom>().ToList())
                {
                    if (enemy.IsEliminated || War(house) == War(enemy)) continue;
                    var other = Parent(enemy) ?? enemy;
                    if (other == parent || BellumKingdomVisibilityHelper.IsTemporaryBellumKingdom(other))
                    {
                        Match(house, enemy, false);
                        continue;
                    }
                    // An older save may have an invasion against just one house.
                    // Never restart a concluded war during ordinary daily repair.
                    if (loading && !parent.IsAtWarWith(other) && !IsShell(enemy)
                        && other.AlliedKingdoms?.Contains(parent) != true
                        && ClientKingdomBehavior.Instance?.IsClientOf(other, parent) != true)
                    {
                        DeclareWarAction.ApplyByDefault(other, parent);
                        if (parent.IsAtWarWith(other)) RecoverEstates(parent, other, true);
                    }
                    Match(house, enemy, parent.IsAtWarWith(other));
                }
            }
            foreach (var parent in _houses.Keys)
                foreach (var enemy in parent.FactionsAtWarWith.OfType<Kingdom>().ToList())
                {
                    Mirror(parent, enemy, true);
                    if (loading && !IsShell(enemy)) RecoverEstates(parent, enemy, false);
                }
        }

        private void RecoverEstates(Kingdom parent, Kingdom invader, bool opening)
        {
            var scores = Campaign.Current?.GetCampaignBehavior<WarScoreBehavior>();
            var invasion = scores?.GetActiveWar(parent, invader);
            if (invasion?.ConflictType != WarScoreConflictType.ForeignWar || invasion.ResolutionPending) return;
            foreach (var war in Houses(parent).Select(War).Distinct())
            {
                var sides = Houses(parent).Where(h => War(h) == war).ToArray();
                if (sides.Length != 2) continue;
                var feud = scores.GetActiveWar(sides[0], sides[1]);
                if (feud?.ConflictType != WarScoreConflictType.ClaimFeud) continue;
                foreach (var fief in feud.FiefSnapshots)
                {
                    if (fief == null || (!opening && invasion.GetSnapshot(fief.SettlementId) != null)) continue;
                    var owner = Settlement.Find(fief.SettlementId)?.OwnerClan?.Kingdom;
                    if (owner != invader && Realm(owner) != parent) continue;
                    RecoverEstate(invasion, fief, parent, invader, opening && owner == invader);
                }
            }
        }

        // A fresh ledger may have recorded an existing occupier as owner.
        // Never replace the recorded terms of an already established war.
        internal static void RecoverEstate(WarScoreRecord invasion, WarScoreFiefSnapshotRecord fief,
            Kingdom parent, Kingdom invader, bool occupiedAtOpening)
        {
            var original = new WarScoreFiefSnapshotRecord(fief.SettlementId, parent.StringId,
                fief.OwnerClanId, fief.IsTown, fief.IsCastle);
            invasion.CarryRestitutionBaseline(original, invader.StringId, null, occupiedAtOpening);
        }
    }

    public partial class ClaimFeudWarBehavior
    {
        private FeudingVassals _vassals;
        internal FeudingVassals Vassals => _vassals ?? (_vassals = new FeudingVassals(_wars));
        private void ForeignWar(IFaction first, IFaction second, DeclareWarAction.DeclareWarDetail detail)
            => Vassals.Mirror(first as Kingdom, second as Kingdom, true);
        private void ForeignPeace(IFaction first, IFaction second, MakePeaceAction.MakePeaceDetail detail)
            => Vassals.Mirror(first as Kingdom, second as Kingdom, false);
    }
}
