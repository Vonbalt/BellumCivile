using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    public sealed partial class CrownAccessionBehavior
    {
        // The native death picker pauses simulation. These are its original
        // candidates, not a list of people entitled to the predecessor's estate.
        private Hero _lastHead;
        private bool _needsCaretaker;
        private Hero _dynastyCaretaker;
        private readonly Dictionary<Hero, (Clan House, Hero Head)> _lastHouseChoices =
            new Dictionary<Hero, (Clan, Hero)>();

        internal bool ChoosingLastHouse => _lastHead != null && _lastHead == Hero.MainHero && _lastHouseChoices.Count != 0;
        internal TextObject LastHouseAction => _needsCaretaker
            ? new TextObject("{=BC_Dynasty_Await}Wait for this branch")
            : new TextObject("{=BC_Dynasty_Follow}Follow this branch");
        internal bool IsCaretakerHouse(Clan house) => _dynastyCaretaker != null && house != null
            && _dynastyHouse == house && _dynastyCaretaker.Clan == house;
        private Hero LastHouseRoot => _lastHead == _dynastyCaretaker ? _dynastyPredecessor : _lastHead;

        // A contract or an unfinished change of leadership is not extinction.
        // Only use this fallback if no branch has an eligible commander.
        private Hero UnsettledRelative(Hero root, Clan house)
        {
            var partition = Campaign.Current.GetCampaignBehavior<PartitionSuccessionBehavior>();
            if (!IsBranch(partition, root, house)) return null;
            var leader = house.Leader;
            var regencies = RegencyBehavior.Instance;
            if (regencies?.TryGetRegency(house, out _) == true)
            {
                var ward = regencies.GetWard(house);
                if (ward?.Clan == house && IsDynasticKin(partition, root, ward, true))
                    return house.IsUnderMercenaryService || !regencies.MatchesMinorRegency(house, ward, leader) ? ward : null;
            }
            else if (leader != null && leader.Clan == house && leader.IsAlive && !leader.IsDisabled
                && leader.DeathMark == KillCharacterAction.KillCharacterActionDetail.None
                && leader.Age >= SuccessionLawHelper.GetAgeOfMajority())
                return house.IsUnderMercenaryService && IsDynasticKin(partition, root, leader, false) ? leader : null;

            var relatives = house.Heroes?.Where(h => h?.Clan == house
                && IsDynasticKin(partition, root, h, h.Age < SuccessionLawHelper.GetAgeOfMajority()))
                .ToList();
            return relatives == null ? null : RankDynasticAlternatives(root, null, relatives).FirstOrDefault();
        }

        private List<Hero> UnsettledBranches(Hero root) => RankDynasticAlternatives(root, null,
            Clan.All.Select(house => UnsettledRelative(root, house)).Where(h => h != null).ToList());

        internal bool BlocksHouseTransfer(Kingdom realm, Hero leader, Hero ward, Hero dyingPlayer)
        {
            // The player's own death may already have opened the very succession
            // that needs this choice. It cannot settle until the player has changed.
            return _accessions.Any(r => !r.Completed
                && !(dyingPlayer != null && r.PlayerContinuation && r.Predecessor == dyingPlayer)
                && ((realm != null && r.Realm == realm) || (!r.Emergency && r.Heir != null
                    && (r.Heir == leader || r.Heir == ward))));
        }

        internal void OfferSurvivingHouses(Clan clan, Dictionary<Hero, int> heirs)
        {
            var player = Hero.MainHero;
            if (heirs == null || heirs.Count != 0) return;
            if (ChoosingLastHouse && clan == Clan.PlayerClan)
            {
                foreach (Hero commander in _lastHouseChoices.Keys) heirs.Add(commander, 1000000 - heirs.Count);
                return;
            }
            bool replacing = IsCaretakerHouse(clan) && player == _dynastyCaretaker;
            var root = replacing ? _dynastyPredecessor : player;
            if ((!replacing && !BellumCivileOptions.DynasticContinuation)
                || player == null || player.Clan != clan || clan != Clan.PlayerClan || clan?.Leader != player
                || !PlayerClanTransfer.IsSandbox(Campaign.Current) || CampaignOptions.IsIronmanMode
                || RegencyBehavior.Instance?.TryGetRegency(clan, out _) == true
                || (!replacing && RegencyBehavior.Instance?.IsGeneratedRegent(player) == true)
                || Campaign.Current.GetCampaignBehavior<PartitionSuccessionBehavior>()?.HasRecordedBranches(root?.Clan) != true
                || !LivingHouseholdHandover.Supported() || !CanUpdateHouseStatus) return;

            _lastHouseChoices.Clear();
            var branches = DynasticAlternatives(root, null);
            foreach (var head in branches)
            {
                var commander = head.Clan.Leader;
                if (PlayerClanTransfer.HouseBlock(head.Clan, commander == head ? null : head, player) == null)
                    _lastHouseChoices.Add(commander, (head.Clan, head));
            }
            _needsCaretaker = _lastHouseChoices.Count == 0;
            if (_needsCaretaker)
                foreach (var head in branches) _lastHouseChoices.Add(head.Clan.Leader, (head.Clan, head));
            if (_lastHouseChoices.Count == 0)
                foreach (var kin in UnsettledBranches(root)) _lastHouseChoices.Add(kin, (kin.Clan, null));
            if (_lastHouseChoices.Count == 0) return;
            _lastHead = player;
            foreach (Hero commander in _lastHouseChoices.Keys) heirs.Add(commander, 1000000 - heirs.Count);
        }

        internal bool CanContinueLastHouse(Hero commander)
        {
            if (!ChoosingLastHouse || commander == null || !_lastHouseChoices.TryGetValue(commander, out var choice)
                || commander.Clan != choice.House) return false;
            if (choice.Head == null) return _needsCaretaker && UnsettledRelative(LastHouseRoot, choice.House) == commander;
            if (commander.Clan?.Leader != commander) return false;
            Hero head = choice.Head;
            var partition = Campaign.Current.GetCampaignBehavior<PartitionSuccessionBehavior>();
            return DynasticHead(partition, LastHouseRoot, commander.Clan) == head
                && (_needsCaretaker || PlayerClanTransfer.HouseBlock(commander.Clan, commander == head ? null : head, _lastHead) == null);
        }

        internal TextObject LastHouseConfirmation(Hero commander)
        {
            var head = _lastHouseChoices[commander].Head;
            var question = head == null
                ? new TextObject("{=BC_Dynasty_Unsettled}Will you wait for your kin in {HOUSE}?")
                : commander == head
                ? new TextObject("{=BC_Dynasty_LastHead}Will you continue as {HEAD} of {HOUSE}?")
                : new TextObject("{=BC_Dynasty_LastWard}Will you govern {HOUSE} as {REGENT} until {HEAD} comes of age, then continue as {HEAD}?")
                    .SetTextVariable("REGENT", commander.Name);
            var text = (_lastHead == _dynastyCaretaker
                ? new TextObject("{=BC_Dynasty_KeeperDeath}{DECEASED} has died while serving as caretaker. {QUESTION}\n\nYour current quests will end.")
                : new TextObject("{=BC_Dynasty_LastOffer}{DECEASED} leaves no heir in {OLD}. {QUESTION}\n\nThe estate passes according to law. Your current quests will end."))
                .SetTextVariable("OLD", LastHouseRoot.Clan.Name).SetTextVariable("DECEASED", _lastHead.Name)
                .SetTextVariable("QUESTION", question.SetTextVariable("HEAD", (head ?? commander).Name)
                    .SetTextVariable("HOUSE", commander.Clan.Name));
            var note = _needsCaretaker
                ? new TextObject("{=BC_Dynasty_Interim}You will serve as caretaker until you can join {HOUSE}. The caretaker may neither swear allegiance nor hold land, and will retire when you leave.")
                    .SetTextVariable("HOUSE", commander.Clan.Name)
                : PlayerClanTransfer.ArrivalNote(commander);
            return note == null ? text : new TextObject("{=BC_Dynasty_WithNote}{BODY}\n\n{NOTE}")
                .SetTextVariable("BODY", text).SetTextVariable("NOTE", note);
        }

        internal void ContinueLastHouse(Hero commander)
        {
            Hero previous = _lastHead;
            Hero root = LastHouseRoot;
            bool replacing = previous == _dynastyCaretaker;
            try
            {
                if (!CanContinueLastHouse(commander))
                    throw new InvalidOperationException("The chosen cadet is no longer available.");
                var head = _lastHouseChoices[commander].Head;
                var ward = head == commander ? null : head;
                bool wait = head == null || (_needsCaretaker && PlayerClanTransfer.HouseBlock(commander.Clan, ward, previous) != null);
                var next = wait ? CreateDynastyCaretaker(root) : commander;
                if (next == null) throw new InvalidOperationException("No caretaker could be appointed.");
                // Never call ApplyHeirSelectionAction on a foreign lord. Switch
                // perspectives first, then process the marked death as an NPC.
                var result = PlayerClanTransfer.ContinueAtDeath(previous, next, wait ? null : ward);
                if (Hero.MainHero != next)
                {
                    if (wait) RetireDynastyCaretaker(next);
                    throw new InvalidOperationException("Dynastic death transfer failed: " + result);
                }
                if (replacing || wait) ClearDynasticChoice();
                if (wait)
                {
                    _dynastyPredecessor = root;
                    _dynastyCaretaker = _dynastySuccessor = next;
                    _dynastyHouse = next.Clan;
                    RememberDynasticBranches(_lastHouseChoices.Values.Select(c => c.Head).Where(h => h != null));
                }
                if (replacing) ReleaseEscortCompanions(previous.Clan);
                if (previous.IsAlive) KillCharacterAction.ApplyByDeathMarkForced(previous, showNotification: true);
                if (wait) WaitForBranch(commander.Clan);
                if (result != PlayerClanTransfer.Outcome.Completed || previous.IsAlive)
                    throw new InvalidOperationException("Dynastic death transfer failed: " + result);
            }
            catch (Exception ex)
            {
                BellumCivileLogger.Log($"Last-house succession interrupted; player={previous?.StringId}; target={commander?.StringId}: {ex}");
                NotifyHousehold(new TextObject("{=BC_Dynasty_Error}The succession was interrupted. Do not save. Reload your last save."));
            }
            finally
            {
                _lastHead = null;
                _needsCaretaker = false;
                _lastHouseChoices.Clear();
            }
        }

        // A placeholder in the old house would inherit its gold, stand in a
        // royal election and prevent extinction. Keep the escort independent.
        private static Hero CreateDynastyCaretaker(Hero previous)
        {
            var home = Settlement.All.FirstOrDefault(s => s.IsTown && !s.IsUnderSiege && s.Culture == previous.Culture)
                ?? Settlement.All.FirstOrDefault(s => s.IsTown && !s.IsUnderSiege)
                ?? Settlement.All.FirstOrDefault(s => s.IsTown || s.IsCastle);
            if (home == null || !(previous.Culture?.LordTemplates?.Count > 0)) return null;
            var escort = Clan.CreateClan("bc_dynasty_escort");
            var name = new TextObject("{=BC_Dynasty_Escort}Retinue of {NAME}").SetTextVariable("NAME", previous.Name);
            escort.ChangeClanName(name, name);
            escort.Culture = previous.Culture;
            escort.Banner = Banner.CreateRandomClanBanner();
            escort.BasicTroop = previous.Clan.BasicTroop;
            escort.SetInitialHomeSettlement(home);
            Hero keeper = RegencyBehavior.CreateHouseholdCaretaker(escort);
            if (keeper == null)
            {
                if (escort.Heroes.Count == 0)
                    HarmonyLib.AccessTools.Method(typeof(CampaignObjectManager), "RemoveClan")
                        ?.Invoke(Campaign.Current.CampaignObjectManager, new object[] { escort });
                return null;
            }
            escort.SetLeader(keeper);
            escort.ConsiderAndUpdateHomeSettlement();
            CampaignEventDispatcher.Instance.OnClanCreated(escort, isCompanion: false);
            return keeper;
        }

        private static void RetireDynastyCaretaker(Hero keeper)
        {
            if (keeper == null || keeper == Hero.MainHero || keeper.Clan == Clan.PlayerClan) return;
            var escort = keeper.Clan;
            if (escort?.Leader != keeper || escort.IsEliminated
                || !escort.StringId.StartsWith("bc_dynasty_escort", StringComparison.Ordinal)) return;
            ReleaseEscortCompanions(escort);
            // Never let the destroy-clan action remove people the player
            // recruited while travelling. A survivor takes over the retinue.
            if (escort.Heroes.Any(h => h != keeper && h.IsAlive))
            {
                ChangeClanLeaderAction.ApplyWithoutSelectedNewLeader(escort);
                if (escort.Leader == keeper) return;
            }
            DisableHeroAction.Apply(keeper);
            if (escort.Leader == keeper) DestroyClanAction.ApplyByClanLeaderDeath(escort);
        }

        private static void ReleaseEscortCompanions(Clan escort)
        {
            foreach (var companion in escort.Heroes.Where(h => h.CompanionOf == escort).ToList())
                RemoveCompanionAction.ApplyByFire(escort, companion);
        }

        private List<Hero> ReopenLastSuccession()
        {
            // A birthday or another death may have replaced the last commander.
            // Re-evaluate kinship and law, never transfer an earlier approval.
            var heads = DynasticAlternatives(_dynastyPredecessor, null);
            if (heads.Count == 0)
            {
                Hero kin = UnsettledBranches(_dynastyPredecessor).FirstOrDefault();
                if (kin != null)
                {
                    RememberDynasticBranches(heads);
                    WaitForBranch(kin.Clan);
                    return heads;
                }
                var keeper = _dynastyCaretaker;
                // Native death handling queries the clan's heirs synchronously.
                // Keep the escort marked so it cannot supply unrelated heirs.
                CampaignEventDispatcher.Instance.OnBeforeMainCharacterDied(keeper, null,
                    KillCharacterAction.KillCharacterActionDetail.Lost, true);
                if (_dynastyCaretaker == keeper && !ChoosingLastHouse) ClearDynasticChoice();
                return heads;
            }
            RememberDynasticBranches(heads);
            return heads;
        }
    }
}
