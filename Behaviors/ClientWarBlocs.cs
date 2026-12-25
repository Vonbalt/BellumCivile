using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;

namespace BellumCivile.Behaviors
{
    public sealed partial class ClientKingdomBehavior
    {
        private ClientWarBlocs _warBlocs;

        // Cache only allegiance. Military strength and active wars can change between votes.
        internal ClientWarBlocs WarBlocs => _clients == null || _clients.Count == 0
            ? ClientWarBlocs.Empty
            : _warBlocs ?? (_warBlocs = new ClientWarBlocs(_clients, Kingdom.All));
    }

    internal sealed class ClientWarBlocs
    {
        internal static readonly ClientWarBlocs Empty = new ClientWarBlocs();
        internal static ClientWarBlocs Current => ClientKingdomBehavior.Instance?.WarBlocs ?? Empty;

        private readonly Dictionary<Kingdom, Kingdom> _overlords = new Dictionary<Kingdom, Kingdom>();
        private readonly Dictionary<Kingdom, List<Kingdom>> _clients = new Dictionary<Kingdom, List<Kingdom>>();

        private ClientWarBlocs() { }

        internal ClientWarBlocs(IEnumerable<ClientKingdomRecord> records, IEnumerable<Kingdom> realms)
        {
            var byId = new Dictionary<string, Kingdom>(StringComparer.Ordinal);
            foreach (var realm in realms)
                if (realm != null && !realm.IsEliminated && !string.IsNullOrEmpty(realm.StringId))
                    byId[realm.StringId] = realm;
            foreach (var record in records)
            {
                if (record?.ClientKingdomId == null || record.SuzerainKingdomId == null
                    || !byId.TryGetValue(record.ClientKingdomId, out var client)
                    || !byId.TryGetValue(record.SuzerainKingdomId, out var overlord)
                    || client == overlord || _overlords.ContainsKey(client)
                    || BellumKingdomVisibilityHelper.IsTemporaryBellumKingdom(client)
                    || BellumKingdomVisibilityHelper.IsTemporaryBellumKingdom(overlord)) continue;
                _overlords.Add(client, overlord);
                if (!_clients.TryGetValue(overlord, out var subjects))
                    _clients[overlord] = subjects = new List<Kingdom>();
                subjects.Add(client);
            }
        }

        internal Kingdom Principal(Kingdom realm) =>
            realm != null && _overlords.TryGetValue(realm, out var overlord) && !overlord.IsEliminated
                ? overlord : realm;

        // Only skip the side that already has a stance against the principal.
        // The client still gets its own opening shock when it enters the war.
        internal bool IsAuxiliaryOpponent(Kingdom realm, Kingdom opponent)
        {
            var principal = Principal(opponent);
            return principal != opponent && principal != realm && realm.IsAtWarWith(principal);
        }

        // A punitive expedition is against the disloyal client alone. In a liberation
        // war the other clients still answer the overlord, but the attacker does not.
        internal float Reinforcements(Kingdom attacker, Kingdom target)
        {
            var principal = Principal(target);
            if (principal == null || principal == attacker || !_clients.TryGetValue(principal, out var subjects))
                return 0f;
            float strength = principal == target ? 0f : FeudingVassals.DefensiveStrength(principal);
            foreach (var subject in subjects)
                if (subject != attacker && subject != target && !subject.IsEliminated)
                    strength += FeudingVassals.DefensiveStrength(subject);
            return strength;
        }
    }
}
