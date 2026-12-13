using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;

namespace BellumCivile.Behaviors
{
    public sealed partial class ClientKingdomBehavior
    {
        private CourtClientMotionRecord _punitiveAuthorization;
        private bool _punitiveAuthorizationUsed;

        internal bool IsPunitiveDeclaration(Kingdom attacker, Kingdom defender) =>
            _punitiveAuthorizationUsed && _punitiveAuthorization?.Client == defender
            && _punitiveAuthorization.OverlordRuler == attacker.Leader;

        // Only the approved ballot's exact declaration gets past the own-client guard.
        internal bool TryAuthorizePunitiveDeclaration(Kingdom overlord, Kingdom client, DeclareWarAction.DeclareWarDetail detail)
        {
            var motion = _punitiveAuthorization;
            if (motion == null || _punitiveAuthorizationUsed || detail != DeclareWarAction.DeclareWarDetail.CausedByKingdomDecision
                || motion.Client != client || motion.OverlordRuler != overlord?.Leader || motion.ClientRuler != client?.Leader
                || motion.Clientage != GetClientRecord(client) || !BlocksWarAgainstClient(overlord, client)) return false;
            _punitiveAuthorizationUsed = true;
            return true;
        }

        internal bool TryDeclarePunitiveWar(Kingdom overlord, CourtClientMotionRecord motion)
        {
            if (motion?.Approved != true || overlord == null || !BlocksWarAgainstClient(overlord, motion.Client)
                || overlord.IsAtWarWith(motion.Client) || _punitiveAuthorization != null) return false;
            _punitiveAuthorization = motion;
            _punitiveAuthorizationUsed = false;
            try
            {
                try { DeclareWarAction.ApplyByKingdomDecision(overlord, motion.Client); }
                catch (Exception ex) { BellumCivileLogger.Log("Punitive declaration interrupted: " + ex); }
                // Neither clientage nor protected agreements are released before hostility is verified.
                if (!overlord.IsAtWarWith(motion.Client)) return false;
                try { ConfirmLiberationWar(motion.Client, overlord); }
                catch (Exception ex) { BellumCivileLogger.Log("Punitive war aftermath will be reconciled: " + ex); }
                return true;
            }
            finally
            {
                _punitiveAuthorization = null;
                _punitiveAuthorizationUsed = false;
            }
        }
    }
}
