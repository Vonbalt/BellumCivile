using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    // Transfer control between distinct commands without moving either party's assets.
    internal static class PlayerClanTransfer
    {
        internal enum Outcome { Completed, Blocked, Interrupted, ListenerFailed }
        private static readonly PropertyInfo PlayerHouse = AccessTools.DeclaredProperty(typeof(Campaign), "PlayerDefaultFaction");
        private static readonly PropertyInfo MainParty = AccessTools.DeclaredProperty(typeof(Campaign), nameof(Campaign.MainParty));

        internal static string TestBlock()
        {
            if (Campaign.Current == null || Game.Current == null) return "Load a campaign first.";
            if (!Game.Current.CheatMode) return "Enable cheat mode to test changing households.";
            if (CrownAccessionBehavior.Instance?.HasDynasticChoice == true)
                return "Finish the pending dynastic succession before testing another clan.";
            return CampaignBlock();
        }

        internal static bool IsSandbox(Campaign campaign)
        {
            for (Type type = campaign.GetType(); type != null; type = type.BaseType)
                if (type.FullName == "StoryMode.CampaignStoryMode") return false;
            return true;
        }

        internal static string CampaignBlock()
        {
            Campaign campaign = Campaign.Current;
            if (campaign == null || !(Game.Current?.PlayerTroop is CharacterObject) || Hero.MainHero == null || Clan.PlayerClan == null)
                return "Load a campaign first.";
            if (CampaignOptions.IsIronmanMode) return "Use a separate, non-Ironman test save.";
            if (!IsSandbox(campaign)) return "Use Sandbox for this test. Story campaign quests are not supported.";
            if (LivingHouseholdHandover.InProgress || campaign.SaveHandler?.IsSaving == true
                || CrownAccessionBehavior.Instance?.CanSwitchHouses() != true)
                return "Return to the campaign map and finish any encounters, inquiries or pending household choices.";
            if (PlayerHouse?.GetSetMethod(true) == null || MainParty?.GetSetMethod(true) == null
                || !CrownAccessionBehavior.CanUpdateHouseStatus || !LivingHouseholdHandover.Supported())
                return "This build lacks the required player or inheritance hooks.";
            if (campaign.PlayerDataForNavalAutoTravel != null) return "Finish naval travel first.";
            if (HasCouncilDuties())
                return "Finish your active Marshal or council quests before testing another clan.";
            if (Hero.MainHero != Clan.PlayerClan.Leader || Hero.MainHero.PartyBelongedTo != MobileParty.MainParty)
                return "The player must lead both the current house and main party.";
            return HouseBlock(Clan.PlayerClan);
        }

        internal static string HouseBlock(Clan clan, Hero incomingWard = null, Hero dyingPlayer = null)
        {
            if (clan == null || clan.IsEliminated || clan.IsBanditFaction)
                return "Choose a surviving noble house.";
            if (clan.IsUnderMercenaryService)
                return clan == Clan.PlayerClan
                    ? "Your clan is in mercenary service. End the contract before switching houses."
                    : "The selected clan is in mercenary service.";
            // Unlanded starting houses and earlier test saves can still carry the native player flag.
            if (NobleClanEligibilityHelper.IsNonPlayerMinorClan(clan) && clan.StringId != "player_faction")
                return "The selected clan is a minor faction. Choose a noble house instead.";
            Kingdom realm = clan.Kingdom;
            var crowns = CrownAccessionBehavior.Instance;
            if (realm != null && (realm.IsEliminated || BellumKingdomVisibilityHelper.IsTemporaryBellumKingdom(realm)
                || CivilWarConflictBehavior.IsRealmTransferPending(realm)
                || crowns.IsRealmUnionProtected(realm)))
                return "This realm is temporary or undergoing a transfer of power.";
            if (SuccessionChallengeBehavior.Instance?.BlocksHouseTransfer(clan) == true)
                return "Wait for the succession challenge involving this house to be settled.";
            Hero leader = clan.Leader;
            // Ordinary console switches supply no ward and cannot enter a regency.
            if (incomingWard != null && (clan == Clan.PlayerClan
                || RegencyBehavior.Instance?.MatchesMinorRegency(clan, incomingWard, leader) != true))
                return "The selected regency has changed.";
            Hero ward = clan == Clan.PlayerClan ? crowns.DepartingPlayersWard(clan) : incomingWard;
            if (leader == null || leader.Clan != clan || !leader.IsAlive || leader.CharacterObject == null
                || (!leader.IsLord && ward == null) || leader.IsDisabled
                || leader.Age < SuccessionLawHelper.GetAgeOfMajority()
                || leader.DeathMark != KillCharacterAction.KillCharacterActionDetail.None)
                return "The clan needs a living adult leader.";
            var partition = Campaign.Current.GetCampaignBehavior<PartitionSuccessionBehavior>();
            if ((ward == null && RegencyBehavior.Instance?.TryGetRegency(clan, out _) == true)
                || crowns.BlocksHouseTransfer(realm, leader, ward, dyingPlayer)
                || partition?.HasActivePartition(clan, ward != null) == true || partition?.HasCrossClanShare(leader) == true)
                return "Wait for the regency or pending inheritance to end.";
            if (ward != null && partition?.HasCrossClanShare(ward) == true)
                return "Wait for the ward's inheritance to settle.";
            bool outgoing = clan == Clan.PlayerClan;
            if (leader.IsPrisoner && !outgoing) return CaptivityBlock(leader);
            if (!leader.IsActive && (outgoing || !leader.IsFugitive))
                return "Wait for the leader to finish travelling or return to active service.";
            if (leader.PartyBelongedToAsPrisoner != null || leader.CurrentSettlement?.IsUnderSiege == true)
                return "Wait for the siege or prisoner transfer to end.";
            if (leader.GovernorOf != null && (outgoing || leader.GovernorOf.Governor != leader
                || leader.GovernorOf.Settlement != leader.CurrentSettlement))
                return "Wait for the governor to arrive at the settlement.";
            // Campaign.OnPlayerCharacterChanged creates the main party for a
            // fugitive or resident. Never create a second one for the outgoing hero.
            if (!outgoing && leader.PartyBelongedTo == null)
                return leader.CurrentSettlement?.Party?.MapEvent != null ? "Wait for the fighting to end." : null;
            return PartyBlock(leader.PartyBelongedTo, leader, outgoing);
        }

        private static string CaptivityBlock(Hero leader)
        {
            var captor = leader.PartyBelongedToAsPrisoner;
            if (leader.PartyBelongedTo != null || leader.GovernorOf != null || captor == null
                || (!captor.IsMobile && !captor.IsSettlement) || !captor.IsActive
                || Campaign.Current.PlayerCaptivity == null || PlayerCaptivity.IsCaptive
                || !captor.PrisonRoster.Contains(leader.CharacterObject))
                return "Wait for the prisoner transfer to finish.";
            if (captor.MapEvent != null || captor.SiegeEvent != null || leader.CurrentSettlement?.IsUnderSiege == true)
                return "Wait for the captors to finish their battle or siege.";
            return captor.IsMobile ? MovementBlock(captor.MobileParty) : null;
        }

        private static string MovementBlock(MobileParty party)
        {
            if (party.MapEvent != null || party.SiegeEvent != null || party.IsEngaging || party.IsFleeing())
                return "Wait for battles, pursuits and sieges to end.";
            if (party.IsTransitionInProgress || party.IsCurrentlyAtSea || party.IsInNavalAutoTravel)
                return "Both parties must be on land and outside naval travel.";
            return null;
        }

        private static string PartyBlock(MobileParty party, Hero leader, bool outgoing)
        {
            if (party == null || !party.IsActive || party.IsDisbanding || party.LordPartyComponent == null
                || party.LeaderHero != leader || party.Owner != leader || party.ActualClan != leader.Clan
                || party.Ai == null || !party.MemberRoster.Contains(leader.CharacterObject))
                return "The leader must command an active party belonging to their own house.";
            if (outgoing && party.CurrentSettlement != null)
                return "Return to the open map before leaving your house.";
            string movement = MovementBlock(party);
            if (movement != null) return movement;
            var army = party.Army;
            if ((party.AttachedTo != null && party.AttachedTo != army?.LeaderParty)
                || (army != null && (army.IsDispersing || army.LeaderParty?.IsActive != true
                    || !army.Parties.Contains(party) || (party != army.LeaderParty && MovementBlock(army.LeaderParty) != null))))
                return "Wait for the army to finish its current action.";
            if (!party.IsMainParty && (party.Ai.IsDisabled || party.Ai.DoNotMakeNewDecisions))
                return "The target party is under scripted control.";
            return null;
        }

        private static bool HasCouncilDuties() => Campaign.Current.QuestManager.Quests.Any(q =>
            q.IsOngoing && (q is MarshalCampaignQuest || q is CouncilErrandQuest));

        internal static TextObject WaitReason(Hero leader)
        {
            if (HasCouncilDuties())
                return new TextObject("{=BC_Dynasty_WaitDuty}First see to the duties the Crown has entrusted to you.");
            var challenges = SuccessionChallengeBehavior.Instance;
            if (challenges != null && (challenges.BlocksHouseTransfer(leader.Clan) || challenges.BlocksHouseTransfer(Clan.PlayerClan)))
                return new TextObject("{=BC_Dynasty_WaitChallenge}The dispute over the succession must first be settled.");
            if (BellumKingdomVisibilityHelper.IsCivilWarShell(leader.Clan?.Kingdom))
                return new TextObject("{=BC_Dynasty_WaitRebellion}You cannot take command of this house while it is in rebellion.");
            var party = leader.PartyBelongedTo ?? leader.PartyBelongedToAsPrisoner?.MobileParty;
            if (party?.IsCurrentlyAtSea == true || party?.IsTransitionInProgress == true || party?.IsInNavalAutoTravel == true
                || MobileParty.MainParty.IsCurrentlyAtSea || MobileParty.MainParty.IsTransitionInProgress)
                return new TextObject("{=BC_Dynasty_WaitLand}The voyage must end before you can take command ashore.");
            if (party?.SiegeEvent != null || leader.CurrentSettlement?.IsUnderSiege == true)
                return new TextObject("{=BC_Dynasty_WaitSiege}The siege must end before you can take command.");
            if (leader.IsPrisoner)
                return new TextObject("{=BC_Dynasty_WaitPrison}You must wait until the prisoner's fate is known.");
            if (party?.MapEvent != null || party?.IsEngaging == true || party?.IsFleeing() == true)
                return new TextObject("{=BC_Dynasty_WaitBattle}The fighting is not yet over.");
            return new TextObject("{=BC_Dynasty_WaitAffairs}The house is not yet ready to receive you.");
        }

        internal static TextObject ArrivalNote(Hero leader)
        {
            if (leader.IsPrisoner)
                return new TextObject("{=BC_Dynasty_Captive}{NAME} is a prisoner. You will begin in captivity.")
                    .SetTextVariable("NAME", leader.Name);
            if (leader.GovernorOf != null)
                return new TextObject("{=BC_Dynasty_Governor}{NAME} will leave the governorship of {TOWN} to take the field.")
                    .SetTextVariable("NAME", leader.Name).SetTextVariable("TOWN", leader.GovernorOf.Name);
            var party = leader.PartyBelongedTo;
            if (party == null)
                return new TextObject("{=BC_Dynasty_Alone}{NAME} has no company. You will have to raise one.")
                    .SetTextVariable("NAME", leader.Name);
            if (party.Army != null)
                return (party.Army.LeaderParty == party
                    ? new TextObject("{=BC_Dynasty_Command}You will also command the army that {NAME} leads.")
                    : new TextObject("{=BC_Dynasty_Detach}{NAME} will leave the army with their company."))
                    .SetTextVariable("NAME", leader.Name);
            return null;
        }

        internal static string TestSwitch(Clan target, Hero expected)
        {
            string block = TestBlock();
            if (block != null) return block;
            if (target == null || target == Clan.PlayerClan || expected == null || target.Leader != expected)
                return "The target is no longer a different house led by the selected lord. Preview again.";
            block = HouseBlock(target);
            if (block != null) return block;
            Hero previous = Hero.MainHero;
            if (previous == expected || expected.PartyBelongedTo == MobileParty.MainParty)
                return "The two leaders must command separate parties.";
            switch (Transfer(target, expected))
            {
                case Outcome.Completed:
                    return $"Now playing {expected.Name} of {target.Name}. Check the old house with civilwars.clan_switch_status {previous.Clan.StringId}";
                case Outcome.Interrupted:
                    return "Switch interrupted. Reload the test save without saving; see the Bellum log.";
                case Outcome.ListenerFailed:
                    return "Control changed but a follow-up check failed. Reload without saving; see the Bellum log.";
                default:
                    return "The party or household changed. Preview again.";
            }
        }

        internal static Outcome Transfer(Clan target, Hero expected, Hero incomingWard = null)
        {
            if (target == null || expected == null || target == Clan.PlayerClan || target.Leader != expected
                || CampaignBlock() != null || HouseBlock(target, incomingWard) != null
                || expected.PartyBelongedTo == MobileParty.MainParty) return Outcome.Blocked;
            Hero previous = Hero.MainHero;
            return LivingHouseholdHandover.WithoutInheritance(previous, expected, () => SwitchControl(previous, expected, incomingWard));
        }

        internal static bool CanTakeSeparateCommand(MobileParty original, Hero previous, Hero next)
        {
            MobileParty incoming = next?.PartyBelongedTo;
            var campaign = Campaign.Current;
            return original != null && incoming != null && incoming != original && previous != null
                && previous.Clan != null && previous.Clan == next.Clan && previous.PartyBelongedTo == original
                && previous.IsActive && next.IsActive && !previous.IsPrisoner && !next.IsPrisoner
                && !previous.IsTraveling && !next.IsTraveling && next.GovernorOf == null
                && next.DeathMark == KillCharacterAction.KillCharacterActionDetail.None
                && campaign != null && IsSandbox(campaign) && !CampaignOptions.IsIronmanMode
                && campaign.PlayerDataForNavalAutoTravel == null && campaign.SaveHandler?.IsSaving != true
                && MainParty?.GetSetMethod(true) != null && PlayerHouse?.GetSetMethod(true) != null
                && PartyBlock(original, previous, true) == null && PartyBlock(incoming, next, false) == null;
        }

        // The living succession has already appointed the new head. Both
        // companies remain with the same clan, under their original commanders.
        internal static Outcome TakeSeparateCommand(Hero previous, Hero next)
        {
            if (!LivingHouseholdHandover.InProgress || previous != Hero.MainHero || next != Clan.PlayerClan?.Leader
                || !CanTakeSeparateCommand(MobileParty.MainParty, previous, next)) return Outcome.Blocked;
            return SwitchControl(previous, next, null);
        }

        // Sandbox has already released a captive predecessor and marked the
        // death. The heir screen, not a normal map inquiry, owns this transfer.
        internal static Outcome ContinueAtDeath(Hero previous, Hero next, Hero incomingWard)
        {
            var campaign = Campaign.Current;
            if (previous == null || previous != Hero.MainHero || previous != Clan.PlayerClan?.Leader
                || previous.DeathMark == KillCharacterAction.KillCharacterActionDetail.None
                || previous.PartyBelongedTo == null || previous.PartyBelongedTo != MobileParty.MainParty
                || next?.Clan == null || next.Clan == previous.Clan || next.Clan.Leader != next
                || next.PartyBelongedTo == MobileParty.MainParty || !IsSandbox(campaign) || CampaignOptions.IsIronmanMode
                || HouseBlock(next.Clan, incomingWard, previous) != null)
                return Outcome.Blocked;
            return LivingHouseholdHandover.WithoutInheritance(previous, next,
                () => SwitchControl(previous, next, incomingWard, atDeath: true));
        }

        private static Outcome SwitchControl(Hero previous, Hero next, Hero incomingWard, bool atDeath = false)
        {
            var campaign = Campaign.Current;
            var game = Game.Current;
            Clan source = previous.Clan, destination = next.Clan;
            bool sameHouse = source == destination;
            Hero outgoingWard = CrownAccessionBehavior.Instance.DepartingPlayersWard(source);
            bool AppointmentsMatch() =>
                (outgoingWard == null || RegencyBehavior.Instance?.MatchesMinorRegency(source, outgoingWard, previous) == true)
                && (incomingWard == null || RegencyBehavior.Instance?.MatchesMinorRegency(destination, incomingWard, next) == true);
            MobileParty original = previous.PartyBelongedTo, oldParty = next.PartyBelongedTo;
            bool OriginalIntact() => source.Leader == (sameHouse ? next : previous)
                && Commands(previous, source, original);
            MobileParty incoming;
            var captor = next.PartyBelongedToAsPrisoner;
            var residence = next.CurrentSettlement;
            var command = oldParty?.Army?.LeaderParty == oldParty ? oldParty?.Army : null;
            int? wageLimit = oldParty?.PaymentLimit;
            var events = CampaignEventDispatcher.Instance;
            campaign.TimeControlMode = CampaignTimeControlMode.Stop;
            BellumCivileLogger.Log($"Clan switch starting: {Describe(source)} -> {Describe(destination)}");
            try
            {
                // Removing a leader disbands the army. Only a subordinate leaves
                // through the native setter, which also clears AttachedTo.
                if (oldParty?.Army != null && command == null)
                    oldParty.Army = null;
                if (next.GovernorOf != null) ChangeGovernorAction.RemoveGovernorOf(next);
                if (next.PartyBelongedTo != oldParty || next.PartyBelongedToAsPrisoner != captor
                    || next.GovernorOf != null || oldParty?.Army != command || oldParty?.AttachedTo != null
                    || destination.Leader != next || next.Clan != destination || !OriginalIntact()
                    || !AppointmentsMatch() || (sameHouse ? !CanTakeSeparateCommand(original, previous, next)
                        : HouseBlock(destination, incomingWard, atDeath ? previous : null) != null))
                    throw new InvalidOperationException("The incoming household changed while preparing command.");

                // ChangePlayerCharacterAction.Apply also reassigns the previous party's owner
                // and moves ships. Use only its player binding and campaign event sequence.
                game.PlayerTroop = next.CharacterObject;
                PlayerHouse.SetValue(campaign, destination);
                events.OnBeforePlayerCharacterChanged(previous, next);
                if (next.PartyBelongedTo != oldParty || previous.PartyBelongedTo != original
                    || next.PartyBelongedToAsPrisoner != captor || next.IsPrisoner != (captor != null))
                    throw new InvalidOperationException("A party changed during player selection.");
                campaign.OnPlayerCharacterChanged(out bool changed);
                incoming = MobileParty.MainParty;
                if (!changed || incoming == null || incoming == original || (oldParty != null && oldParty != incoming)
                    || incoming.Army != command || !OriginalIntact() || !AppointmentsMatch())
                    throw new InvalidOperationException("Player or party bindings changed unexpectedly.");
                if (wageLimit.HasValue) incoming.SetWagePaymentLimit(wageLimit.Value);
                // Native removes a resident from the settlement before looking up
                // the spawn point. Preserve the gate instead of a distant fallback.
                if (oldParty == null && captor == null && residence != null)
                    incoming.Position = residence.GatePosition;
                if (!Controls(next, destination, incoming, captor))
                    throw new InvalidOperationException("The player did not assume the expected command.");
            }
            catch (Exception ex)
            {
                // Restore the three native references before notifying any post-change listeners.
                game.PlayerTroop = previous.CharacterObject;
                PlayerHouse.SetValue(campaign, source);
                MainParty.SetValue(campaign, original);
                if (wageLimit.HasValue) oldParty.SetWagePaymentLimit(wageLimit.Value);
                original.Party.SetAsCameraFollowParty();
                BellumCivileLogger.Log($"Clan switch interrupted before commitment: {ex}");
                return Outcome.Interrupted;
            }

            // Captivity opens the prisoner menu and listeners may cancel quests.
            // Never rebind the outgoing hero to the new hero's captivity or replay events.
            try
            {
                if (!sameHouse) CrownAccessionBehavior.Instance.UpdateHouseStatusAfterSwitch(source, destination);
                Patches.FeudalTitleHeroNamePatch.InvalidateCache();
                if (original.Army == null || original.Army.LeaderParty == original) original.SetMoveModeHold();
                original.Ai.EnableAi();
                original.Ai.SetDoNotMakeNewDecisions(false);
                original.Ai.RethinkAtNextHourlyTick = true;
                if (captor != null) PlayerCaptivity.OnPlayerCharacterChanged();
                else incoming.SetMoveModeHold();
                campaign.MainHeroIllDays = -1;
                events.OnPlayerCharacterChanged(previous, next, incoming, true);
                original.Party.SetVisualAsDirty();
                incoming.Party.SetVisualAsDirty();
                Patches.FeudalTitleHeroNamePatch.InvalidateCache();
                var map = game.GameStateManager?.ActiveState as MapState;
                if (command != null) map?.OnArmyCreated(incoming);
                else if (original.Army != null) map?.OnLeaveArmy();
                if (captor == null) map?.Handler?.TeleportCameraToMainParty();
                if (!Controls(next, destination, incoming, captor) || (captor != null && PlayerCaptivity.CaptorParty != captor)
                    || incoming.Army != command
                    || !OriginalIntact() || !AppointmentsMatch())
                    throw new InvalidOperationException("A listener changed a clan, party or regency binding.");
                BellumCivileLogger.Log($"Clan switch completed: {Describe(source)} -> {Describe(destination)}");
                return Outcome.Completed;
            }
            catch (Exception ex)
            {
                BellumCivileLogger.Log($"Clan switch interrupted after commitment: {ex}");
                return Outcome.ListenerFailed;
            }
        }

        private static bool LedBy(Hero leader, Clan house, MobileParty party) =>
            house.Leader == leader && Commands(leader, house, party);

        private static bool Commands(Hero leader, Clan house, MobileParty party) =>
            leader.Clan == house && leader.PartyBelongedTo == party && party.LeaderHero == leader
            && party.Owner == leader && party.ActualClan == house;

        private static bool Controls(Hero leader, Clan house, MobileParty party, PartyBase captor = null)
        {
            if (Hero.MainHero != leader || Clan.PlayerClan != house || MobileParty.MainParty != party) return false;
            if (captor == null) return party.IsActive && !leader.IsPrisoner && LedBy(leader, house, party);
            // A captive has an inactive main party without a leader until release.
            return !party.IsActive && leader.IsPrisoner && house.Leader == leader && leader.Clan == house
                && leader.PartyBelongedToAsPrisoner == captor
                && captor.PrisonRoster.Contains(leader.CharacterObject) && party.Owner == leader && party.ActualClan == house;
        }

        internal static string Describe(Clan house)
        {
            var head = house.Leader;
            var party = head?.PartyBelongedTo;
            var realm = house.Kingdom;
            string wars = realm == null ? "" : string.Join(",", Kingdom.All
                .Where(k => k != realm && !k.IsEliminated && realm.IsAtWarWith(k)).Select(k => k.StringId));
            string description = $"{house.Name} [{house.StringId}], leader={head?.Name} [{head?.StringId}], "
                + $"realm={realm?.StringId ?? "independent"}, realm wars=[{wars}], gold={head?.Gold}, influence={house.Influence:0.##}, "
                + $"fiefs={house.Fiefs.Count}, minor={house.IsMinorFaction}, mercenary service={house.IsUnderMercenaryService}";
            if (head?.IsPrisoner == true) return description + (head == Hero.MainHero && PlayerCaptivity.IsCaptive
                ? ", control=player (captive)" : ", prisoner");
            if (party == null) return description + ", no party";
            string control = Controls(head, house, party) ? "player"
                : party.IsMainParty || house == Clan.PlayerClan || !LedBy(head, house, party) ? "MISMATCH"
                : party.Ai == null || party.Ai.IsDisabled || party.Ai.DoNotMakeNewDecisions ? "NPC (AI restricted)" : "NPC";
            return description + $", party={party.StringId}, owner={party.Owner?.StringId}, troops={party.MemberRoster.TotalManCount}, "
                + $"prisoners={party.PrisonRoster.TotalManCount}, items={party.ItemRoster.Sum(i => i.Amount)}, ships={party.Ships.Count}, "
                + $"wage cap={party.PaymentLimit}, control={control}";
        }
    }
}
