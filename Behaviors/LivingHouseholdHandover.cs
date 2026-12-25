using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;

namespace BellumCivile.Behaviors
{
    // Native heir selection assumes that the predecessor dies or leaves the game.
    // A living transfer changes the leader, not the household, party or personal property.
    [HarmonyPatch]
    internal static class LivingHouseholdHandover
    {
        [ThreadStatic] private static Hero _outgoing;
        [ThreadStatic] private static Hero _incoming;

        private static IEnumerable<MethodBase> TargetMethods()
        {
            const string behavior = "SandBox.CampaignBehaviors.HeirSelectionCampaignBehavior:";
            yield return AccessTools.Method(behavior + "OnBeforePlayerCharacterChanged");
            yield return AccessTools.Method(behavior + "OnPlayerCharacterChanged");
        }

        // Bypass only Sandbox's inventory/equipment inheritance and alley transfer
        // for this particular pair. All other player-change listeners still run.
        private static bool Prefix(Hero __0, Hero __1) =>
            _outgoing == null || __0 != _outgoing || __1 != _incoming;

        internal static bool InProgress => _outgoing != null;

        internal static T WithoutInheritance<T>(Hero oldHead, Hero heir, Func<T> change)
        {
            if (InProgress || oldHead == null || heir == null || oldHead == heir || !Supported())
                throw new InvalidOperationException("Cannot start a living player change.");
            _outgoing = oldHead;
            _incoming = heir;
            try { return change(); }
            finally
            {
                _outgoing = null;
                _incoming = null;
            }
        }

        internal static bool Supported()
        {
            var guard = AccessTools.DeclaredMethod(typeof(LivingHouseholdHandover), nameof(Prefix));
            return TargetMethods().All(method => method != null &&
                Harmony.GetPatchInfo(method)?.Prefixes.Any(p => p.PatchMethod == guard) == true);
        }

        internal static bool CanShareCommand(MobileParty party, Hero oldHead, Hero heir)
        {
            return oldHead != null && heir != null && party != null && party.IsActive && party.LordPartyComponent != null
                && party.LeaderHero == oldHead && oldHead.PartyBelongedTo == party
                && heir.PartyBelongedTo == party && party.MemberRoster.Contains(oldHead.CharacterObject)
                && party.MemberRoster.Contains(heir.CharacterObject) && party.Army == null
                && party.MapEvent == null && party.SiegeEvent == null && !party.IsTransitionInProgress
                && !oldHead.IsPrisoner && !heir.IsPrisoner && !oldHead.IsTraveling && !heir.IsTraveling
                && heir.GovernorOf == null;
        }

        internal static bool TryTransfer(Hero oldHead, Hero heir)
        {
            Clan clan = Clan.PlayerClan;
            MobileParty party = MobileParty.MainParty;
            if (_outgoing != null || clan == null || oldHead == null || heir == null || oldHead == heir
                || Hero.MainHero != oldHead || clan.Leader != oldHead || oldHead.Clan != clan || heir.Clan != clan
                || !oldHead.IsActive || !heir.IsActive || !Supported()) return false;

            bool shared = CanShareCommand(party, oldHead, heir);
            if (!shared && !PlayerClanTransfer.CanTakeSeparateCommand(party, oldHead, heir)) return false;
            return WithoutInheritance(oldHead, heir, () => ChangeHead(clan, party, oldHead, heir, shared));
        }

        private static bool ChangeHead(Clan clan, MobileParty party, Hero oldHead, Hero heir, bool shared)
        {
            var expectedParty = shared ? party : heir.PartyBelongedTo;
            try
            {
                // ChangeClanLeaderAction also applies the dead leader's relationship changes.
                // Keep the same roster and transfer the treasury only after control changes.
                clan.SetLeader(heir);
                if (shared)
                {
                    party.ChangePartyLeader(heir);
                    if (party.LeaderHero != heir || clan.Leader != heir)
                        throw new InvalidOperationException("The household did not accept its new leader.");
                    try { ChangePlayerCharacterAction.Apply(heir); }
                    catch (Exception ex)
                    {
                        if (Hero.MainHero != heir) throw;
                        // Complete bookkeeping without replaying a committed change.
                        BellumCivileLogger.Log($"Living handover listener failed; heir={heir.StringId}; error={ex}");
                    }
                }
                else
                {
                    var result = PlayerClanTransfer.TakeSeparateCommand(oldHead, heir);
                    if (result != PlayerClanTransfer.Outcome.Completed && result != PlayerClanTransfer.Outcome.ListenerFailed)
                        throw new InvalidOperationException("The separate command could not be assumed: " + result);
                }
                if (Hero.MainHero != heir || Clan.PlayerClan != clan || MobileParty.MainParty != expectedParty)
                    throw new InvalidOperationException("The player did not take the expected command.");
                if (oldHead.Gold > 0)
                    GiveGoldAction.ApplyBetweenCharacters(oldHead, heir, oldHead.Gold, disableNotification: true);
                CampaignEventDispatcher.Instance.OnClanLeaderChanged(oldHead, heir);
                return true;
            }
            catch (Exception ex)
            {
                // A listener can throw after the native switch. Never repeat a committed handover.
                BellumCivileLogger.Log($"Living handover failed; from={oldHead.StringId}; to={heir.StringId}; error={ex}");
                if (Hero.MainHero == oldHead)
                {
                    if (clan.Leader == heir) clan.SetLeader(oldHead);
                    if (party.LeaderHero == heir) party.ChangePartyLeader(oldHead);
                }
                return Hero.MainHero == heir && clan.Leader == heir && expectedParty.LeaderHero == heir;
            }
        }
    }
}
