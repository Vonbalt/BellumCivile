using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    public sealed partial class CrownAccessionBehavior
    {
        // A surviving local heir settles the estate first. The no-heir case
        // instead has to run before Sandbox starts its game-over cleanup.
        private Hero _dynastyPredecessor;
        private Hero _dynastySuccessor;
        // The playable successor may only hold office on behalf of this child.
        private Hero _dynastyWard;
        private Clan _dynastyHouse;
        private Clan _waitingBranch;
        private bool _awaitingDynasticSettlement;
        // The party commander and legal head can be different people. Bind both
        // identities so a replacement on either side cannot inherit the offer.
        private Dictionary<string, string> _branchHeads = new Dictionary<string, string>();
        private Dictionary<string, string> _branchWards = new Dictionary<string, string>();
        private List<Clan> _branchHouses;
        private bool _retryDynasticChoice;
        private BranchInquiry _branchInquiry;

        private sealed class BranchInquiry
        {
            internal Clan House;
            internal bool Confirmed;
            internal bool Wait;
        }

        internal bool HasDynasticChoice => _dynastyPredecessor != null;
        internal Clan WaitingBranch => _waitingBranch;

        internal void ReviewDynasticChoice()
        {
            if (_waitingBranch == null || _branchInquiry != null || !HasDynasticChoice) return;
            _waitingBranch = null;
            _retryDynasticChoice = true;
        }

        private void SyncDynasticChoice(IDataStore store)
        {
            store.SyncData("BC_DynastyPredecessor", ref _dynastyPredecessor);
            store.SyncData("BC_DynastySuccessor", ref _dynastySuccessor);
            store.SyncData("BC_DynastyWard", ref _dynastyWard);
            store.SyncData("BC_DynastyHouse", ref _dynastyHouse);
            store.SyncData("BC_DynastyCaretaker", ref _dynastyCaretaker);
            store.SyncData("BC_DynastyWaitingBranch", ref _waitingBranch);
            store.SyncData("BC_DynastyAwaitingSettlement", ref _awaitingDynasticSettlement);
            store.SyncData("BC_DynastyBranchHeads", ref _branchHeads);
            store.SyncData("BC_DynastyBranchWards", ref _branchWards);
            if (!store.IsLoading) return;
            _branchHeads = _branchHeads ?? new Dictionary<string, string>();
            _branchWards = _branchWards ?? new Dictionary<string, string>();
            // Persist whom we are waiting for, never consent to a transfer.
            _branchInquiry = null;
            _branchHouses = null;
            if (_waitingBranch != null || _dynastyCaretaker != null) _awaitingDynasticSettlement = false;
            _retryDynasticChoice = true;
            if (_dynastyHouse == null || _dynastySuccessor == null || !HasDynasticChoice
                || (_branchHeads.Count == 0 && _dynastyCaretaker == null && !_awaitingDynasticSettlement))
                ClearDynasticChoice();
        }

        private void ClearDynasticChoice()
        {
            _dynastyPredecessor = _dynastySuccessor = _dynastyWard = _dynastyCaretaker = null;
            _dynastyHouse = _waitingBranch = null;
            _awaitingDynasticSettlement = false;
            _branchHeads.Clear();
            _branchWards.Clear();
            _branchHouses = null;
            _branchInquiry = null;
            _retryDynasticChoice = false;
        }

        private static bool IsBranch(PartitionSuccessionBehavior partition, Hero deceased, Clan house) =>
            partition != null && deceased?.Clan != null && house != null && house != deceased.Clan
            && !house.IsEliminated && !house.IsBanditFaction && !house.IsRebelClan && !house.IsClanTypeMercenary
            && (!house.IsMinorFaction || house.StringId == "player_faction")
            && partition.SharesDynasty(deceased.Clan, house);

        private bool IsDynasticKin(PartitionSuccessionBehavior partition, Hero deceased, Hero head, bool minorAllowed) =>
            !string.IsNullOrEmpty(head?.StringId)
            && partition.SharesDynasty(deceased.Clan, head.OriginClan)
            && SuccessionLawHelper.IsBasicSuccessionCandidate(head, deceased, includeUnderage: minorAllowed)
            && (minorAllowed || head.IsLord) && !head.IsWanderer && !head.IsNotable && !_formerPlayerHeads.Contains(head)
            && HouseholdMembership.IsBloodRelative(deceased, head);

        private Hero DynasticHead(PartitionSuccessionBehavior partition, Hero deceased, Clan house)
        {
            if (!IsBranch(partition, deceased, house) || house.IsUnderMercenaryService) return null;
            var leader = house.Leader;
            if (leader == null || leader.Clan != house || string.IsNullOrEmpty(leader.StringId)) return null;
            var regencies = RegencyBehavior.Instance;
            bool underRegency = regencies?.TryGetRegency(house, out _) == true;
            // Never fall back to evaluating the caretaker as an heir if the ward is missing.
            Hero head = underRegency ? regencies.GetWard(house) : leader;
            if (underRegency && !regencies.MatchesMinorRegency(house, head, leader)) return null;
            return IsDynasticKin(partition, deceased, head, underRegency) ? head : null;
        }

        private static bool CanLeaveRegency(Clan house) => house != null && !house.IsEliminated
            && !house.IsBanditFaction && !house.IsRebelClan && !house.IsClanTypeMercenary
            && !house.IsUnderMercenaryService
            && ((house.IsNoble && !house.IsMinorFaction) || WillSuspendMinorFlag(house));

        // Free selection normally skips the regent picker. Preserve the child's
        // inheritance when there is another playable branch to follow instead.
        internal bool CanArrangeDynasticRegency(Hero player)
        {
            var campaign = Campaign.Current;
            var partition = campaign?.GetCampaignBehavior<PartitionSuccessionBehavior>();
            return BellumCivileOptions.DynasticContinuation && BellumCivileOptions.AllowNewRegencies
                && partition?.HasRecordedBranches(player.Clan) == true
                && CanLeaveRegency(player.Clan) && PlayerClanTransfer.IsSandbox(campaign) && !CampaignOptions.IsIronmanMode
                && Clan.All.Any(c => DynasticHead(partition, player, c) != null);
        }

        private static bool MatchesAppointment(Hero deceased, Hero regent, Hero ward)
        {
            Clan house = deceased.Clan;
            return house == Clan.PlayerClan && CanLeaveRegency(house)
                && regent == Hero.MainHero && RegencyBehavior.Instance?.MatchesMinorRegency(house, ward, regent) == true
                && RegencyBehavior.Instance.TryGetRegency(house, out var record) && record.PredecessorHeroId == deceased.StringId;
        }

        internal Hero DepartingPlayersWard(Clan house) => HasDynasticChoice && _dynastyWard != null
            && house == _dynastyHouse && MatchesAppointment(_dynastyPredecessor, _dynastySuccessor, _dynastyWard)
            ? _dynastyWard : null;

        private List<Hero> DynasticAlternatives(Hero predecessor, Hero successor)
        {
            var partition = Campaign.Current.GetCampaignBehavior<PartitionSuccessionBehavior>();
            if (partition?.HasRecordedBranches(predecessor.Clan) != true) return new List<Hero>();
            var heads = Clan.All.Select(c => DynasticHead(partition, predecessor, c)).Where(h => h != null).ToList();
            return RankDynasticAlternatives(predecessor, successor, heads);
        }

        private static List<Hero> RankDynasticAlternatives(Hero predecessor, Hero successor, List<Hero> heads)
        {
            if (heads.Count == 0 || !BellumCivileOptions.EnforcePlayerSuccessionLaw) return heads;

            // A cadet's prior endowment excludes another estate share, not
            // playing as that relative. Never skip a better placed local heir.
            if (successor != null) heads.Add(successor);
            var first = SuccessionLawHelper.OrderSuccessionCandidates(heads, predecessor,
                SuccessionLawHelper.GetLawsForClan(predecessor.Clan), includeUnderage: true,
                applyInheritanceAdvances: false).FirstOrDefault();
            return first == null || first == successor ? new List<Hero>() : new List<Hero> { first };
        }

        internal string PreviewDynasticChoice()
        {
            var player = Hero.MainHero;
            var house = Clan.PlayerClan;
            if (player == null || house == null || player != house.Leader || player.Clan != house)
                return "The player must lead the current house.";
            if (!PlayerClanTransfer.IsSandbox(Campaign.Current) || CampaignOptions.IsIronmanMode)
                return "Dynastic continuation requires a non-Ironman Sandbox campaign.";
            if (!HasDynasticChoice && !BellumCivileOptions.DynasticContinuation)
                return "Continue Through Cadet Branches is disabled in Succession settings.";
            if (!HasDynasticChoice && RegencyBehavior.Instance?.TryGetRegency(house, out _) == true)
                return "An existing regency does not open a new dynastic choice.";
            if (_awaitingDynasticSettlement)
                return "Waiting for the estate to be divided before offering a choice of households.";
            List<Hero> candidates;
            string summary;
            if (HasDynasticChoice)
            {
                summary = _dynastyWard == null ? "Pending dynastic choice:"
                    : $"Pending dynastic choice: {player.Name} serves as regent for {_dynastyWard.Name}.";
                if (_waitingBranch != null) summary += $" Waiting for {_waitingBranch.Name} [{_waitingBranch.StringId}].";
                string waiting = PlayerClanTransfer.CampaignBlock();
                if (waiting != null) summary += " " + waiting;
                candidates = Clan.All.Select(RecordedBranchHead).Where(h => h != null).ToList();
            }
            else
            {
                bool enforced = BellumCivileOptions.EnforcePlayerSuccessionLaw;
                var local = SuccessionLawHelper.GetPlayerSuccessionLine(house, player,
                    SuccessionLawHelper.GetLawsForClan(house), out _).FirstOrDefault();
                candidates = DynasticAlternatives(player, local);
                summary = !enforced ? "Free choice among eligible relatives."
                    : local == null ? "No local successor. Eligible branches can continue the dynasty."
                    : $"Household successor: {local.Name} [{local.StringId}].";
                if (local != null && local.Age < SuccessionLawHelper.GetAgeOfMajority() && (enforced || candidates.Count > 0))
                {
                    if (!CanLeaveRegency(house)) return "This house cannot keep an NPC regency after a switch.";
                    summary = $"Minor heir: {local.Name} [{local.StringId}]. Appoint a regent first.";
                }
            }
            if (candidates.Count == 0) return summary + " No eligible alternative branch.";
            return summary + "\n" + string.Join("\n", candidates.Select(h =>
            {
                Hero ward = h == h.Clan.Leader ? null : h;
                string regent = ward == null ? "" : $", play as regent {h.Clan.Leader.Name} until adulthood";
                string state = PlayerClanTransfer.HouseBlock(h.Clan, ward) ?? ("ready " + PlayerClanTransfer.ArrivalNote(h.Clan.Leader)).TrimEnd();
                return $"{h.Name} of {h.Clan.Name} [{h.Clan.StringId}]{regent}: {state}";
            }));
        }

        private void PrepareDynasticChoice(Hero deceased, Hero successor)
        {
            if (deceased?.IsDead != true || successor == null || successor != Hero.MainHero
                || deceased.Clan == null || deceased.Clan != Clan.PlayerClan || successor.Clan != deceased.Clan
                || successor != deceased.Clan.Leader || LivingHouseholdHandover.InProgress) return;
            ClearDynasticChoice();
            try
            {
                var campaign = Campaign.Current;
                if (!BellumCivileOptions.DynasticContinuation || !PlayerClanTransfer.IsSandbox(campaign) || CampaignOptions.IsIronmanMode
                    || RegencyBehavior.Instance?.IsRegentDeathInProgress(deceased) == true
                    || RegencyBehavior.Instance?.IsGeneratedRegent(deceased) == true) return;

                Hero ward = null;
                if (RegencyBehavior.Instance?.TryGetRegency(deceased.Clan, out _) == true)
                {
                    ward = RegencyBehavior.Instance.GetWard(deceased.Clan);
                    if (!MatchesAppointment(deceased, successor, ward)) return;
                }
                _dynastyPredecessor = deceased;
                _dynastySuccessor = successor;
                _dynastyWard = ward;
                _dynastyHouse = deceased.Clan;
                _awaitingDynasticSettlement = DynasticEstatePending();
                if (!_awaitingDynasticSettlement && !CaptureDynasticBranches()) return;
                _retryDynasticChoice = true;
            }
            catch (Exception ex)
            {
                ClearDynasticChoice();
                BellumCivileLogger.Log($"Could not prepare dynastic continuation for {deceased.StringId}: {ex}");
            }
        }

        private bool DynasticEstatePending() =>
            Campaign.Current.GetCampaignBehavior<PartitionSuccessionBehavior>()
                ?.IsDividingDynasticEstate(_dynastyHouse, _dynastyPredecessor, _dynastyWard != null) == true
            || _accessions.Any(r => !r.Completed && r.Predecessor == _dynastyPredecessor && !r.Emergency
                && (r.CreatesCadet || (r.Heir?.Clan == _dynastyHouse && r.Heir != _dynastySuccessor && r.Heir != _dynastyWard)));

        private bool CaptureDynasticBranches()
        {
            var heads = DynasticAlternatives(_dynastyPredecessor, _dynastyWard ?? _dynastySuccessor);
            if (heads.Count == 0)
            {
                ClearDynasticChoice();
                return false;
            }
            RememberDynasticBranches(heads);
            return true;
        }

        private void RememberDynasticBranches(IEnumerable<Hero> heads)
        {
            _branchHeads.Clear();
            _branchWards.Clear();
            _branchHouses = new List<Clan>();
            foreach (Hero head in heads)
            {
                Clan house = head.Clan;
                _branchHeads.Add(house.StringId, house.Leader.StringId);
                if (head != house.Leader) _branchWards.Add(house.StringId, head.StringId);
                _branchHouses.Add(house);
            }
        }

        private Hero RecordedBranchHead(Clan house)
        {
            if (house?.Leader == null || !_branchHeads.TryGetValue(house.StringId, out string expected)
                || house.Leader.StringId != expected) return null;
            var partition = Campaign.Current.GetCampaignBehavior<PartitionSuccessionBehavior>();
            Hero head = DynasticHead(partition, _dynastyPredecessor, house);
            if (head == null) return null;
            _branchWards.TryGetValue(house.StringId, out string expectedWard);
            return expectedWard == (head == house.Leader ? null : head.StringId) ? head : null;
        }

        private static bool MustWait(Hero head) => PlayerClanTransfer.CampaignBlock() != null
            || PlayerClanTransfer.HouseBlock(head.Clan, head == head.Clan.Leader ? null : head) != null;

        private void BranchLost(Clan house)
        {
            _branchHeads.Remove(house.StringId);
            _branchWards.Remove(house.StringId);
            _waitingBranch = null;
            _branchInquiry = null;
            _branchHouses = null;
            _retryDynasticChoice = true;
            if (_branchHeads.Count == 0 && _dynastyCaretaker == null) ClearDynasticChoice();
            NotifyHousehold(new TextObject("{=BC_Dynasty_Lost}The succession in {HOUSE} has changed. Your earlier choice no longer stands.")
                .SetTextVariable("HOUSE", house.Name));
        }

        private void ProcessDynasticChoice(float dt)
        {
            if (!HasDynasticChoice || (!_retryDynasticChoice && _branchInquiry == null)) return;
            try
            {
                if (_dynastySuccessor != Hero.MainHero || _dynastyHouse != Clan.PlayerClan
                    || _dynastyHouse.Leader != _dynastySuccessor
                    || (_dynastyCaretaker == null ? _dynastyPredecessor.Clan != _dynastyHouse : _dynastyCaretaker != _dynastySuccessor)
                    || (_dynastyWard != null && DepartingPlayersWard(_dynastyHouse) == null)
                    || !_dynastyPredecessor.IsDead)
                {
                    ClearDynasticChoice();
                    return;
                }
                // A partition can found the very first branch. Freeze the candidates
                // once after delivery, never when resuming an already presented offer.
                if (_awaitingDynasticSettlement)
                {
                    if (DynasticEstatePending())
                    {
                        _retryDynasticChoice = false;
                        return;
                    }
                    _awaitingDynasticSettlement = false;
                    if (!CaptureDynasticBranches()) return;
                }
                if (!CanSwitchHouses()) return;
                if (_branchInquiry != null)
                {
                    FinishBranchInquiry();
                    return;
                }

                // A wait only rechecks the chosen household on the hourly tick.
                // A safe handover always needs a fresh confirmation on the map.
                _retryDynasticChoice = false;
                if (_waitingBranch != null)
                {
                    if (_dynastyCaretaker != null)
                    {
                        // No lawful commander yet. A living relative is evidence
                        // of a surviving line, never permission to take control.
                        if (UnsettledRelative(_dynastyPredecessor, _waitingBranch) != null) return;
                        if (_branchHeads.Count == 0)
                        {
                            _waitingBranch = null;
                            _retryDynasticChoice = true;
                            return;
                        }
                    }
                    Hero waiting = RecordedBranchHead(_waitingBranch);
                    if (waiting == null) BranchLost(_waitingBranch);
                    else if (!MustWait(waiting))
                    {
                        _branchInquiry = new BranchInquiry();
                        ConfirmBranch(_branchInquiry, waiting);
                    }
                    return;
                }
                if (_branchHouses == null)
                    _branchHouses = Clan.All.Where(c => c != null && _branchHeads.ContainsKey(c.StringId)).ToList();
                var eligible = _branchHouses.Select(RecordedBranchHead).Where(h => h != null).ToList();
                if (eligible.Count == 0)
                {
                    if (_dynastyCaretaker == null)
                    {
                        ClearDynasticChoice();
                        return;
                    }
                    eligible = ReopenLastSuccession();
                    if (eligible.Count == 0) return;
                }
                _branchInquiry = new BranchInquiry();
                if (eligible.Count == 1) ConfirmBranch(_branchInquiry, eligible[0]);
                else ChooseBranch(_branchInquiry, eligible);
            }
            catch (Exception ex)
            {
                if (_dynastyCaretaker == null || _dynastyCaretaker != Hero.MainHero) ClearDynasticChoice();
                else
                {
                    _branchInquiry = null;
                    _retryDynasticChoice = false;
                }
                BellumCivileLogger.Log($"Dynastic continuation stopped: {ex}");
            }
        }

        private void FinishBranchInquiry()
        {
            var inquiry = _branchInquiry;
            if (inquiry.House == null)
            {
                if (_dynastyCaretaker == null) ClearDynasticChoice();
                else
                {
                    _branchInquiry = null;
                    _retryDynasticChoice = true;
                }
                return;
            }
            var house = inquiry.House;
            Hero head = RecordedBranchHead(house);
            if (head == null)
            {
                BranchLost(house);
                return;
            }
            if (!inquiry.Confirmed)
            {
                ConfirmBranch(inquiry, head);
                return;
            }
            if (inquiry.Wait || MustWait(head))
            {
                WaitForBranch(house);
                return;
            }
            Hero commander = house.Leader;
            Hero ward = commander == head ? null : head;
            var result = PlayerClanTransfer.Transfer(house, commander, ward);
            if (result == PlayerClanTransfer.Outcome.Blocked
                || (_dynastyCaretaker != null && Hero.MainHero == _dynastyCaretaker))
            {
                WaitForBranch(house);
                return;
            }
            Hero caretaker = _dynastyCaretaker;
            ClearDynasticChoice();
            if (caretaker != null && Hero.MainHero == commander) RetireDynastyCaretaker(caretaker);
            if (result == PlayerClanTransfer.Outcome.Completed)
                NotifyHousehold(ward == null
                    ? new TextObject("{=BC_Dynasty_Done}You have taken command of {HOUSE} as {HEAD}.")
                        .SetTextVariable("HEAD", head.Name).SetTextVariable("HOUSE", house.Name)
                    : new TextObject("{=BC_Dynasty_RegentDone}As {REGENT}, you now govern {HOUSE} in the name of {WARD}.")
                        .SetTextVariable("HOUSE", house.Name).SetTextVariable("REGENT", commander.Name).SetTextVariable("WARD", ward.Name));
            else
                NotifyHousehold(new TextObject("{=BC_Dynasty_Error}The succession was interrupted. Do not save. Reload your last save."));
        }

        private void WaitForBranch(Clan house)
        {
            _waitingBranch = house;
            _branchInquiry = null;
            _retryDynasticChoice = false;
            NotifyHousehold(new TextObject("{=BC_Dynasty_Waiting}You await word from {HOUSE}. You may review the succession in the Clan menu.")
                .SetTextVariable("HOUSE", house.Name));
        }

        private TextObject StayLabel() => _dynastyWard == null
            ? new TextObject("{=BC_Dynasty_Stay}Stay with my house")
            : new TextObject("{=BC_Dynasty_StayRegent}Remain as regent");

        private void ChooseBranch(BranchInquiry inquiry, List<Hero> heads)
        {
            var choices = heads.Select(head =>
            {
                Clan house = head.Clan;
                var label = head == house.Leader
                    ? new TextObject("{=BC_Dynasty_Branch}{HEAD} of {HOUSE}")
                    : new TextObject("{=BC_Dynasty_MinorBranch}{HEAD} of {HOUSE} (Regent: {REGENT})")
                        .SetTextVariable("REGENT", house.Leader.Name);
                label.SetTextVariable("HEAD", head.Name).SetTextVariable("HOUSE", house.Name);
                if (MustWait(head))
                    label = new TextObject("{=BC_Dynasty_Later}{BRANCH} (Wait)").SetTextVariable("BRANCH", label);
                return new InquiryElement(house, label.ToString(), null);
            }).ToList();
            MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(
                new TextObject("{=BC_Dynasty_Title}The Future of Your Dynasty").ToString(),
                new TextObject("{=BC_Dynasty_Choose}Which branch of your family will you follow?").ToString(),
                choices, _dynastyCaretaker == null, 1, 1, new TextObject("{=BC_Dynasty_Review}Consider this house").ToString(),
                StayLabel().ToString(),
                answers => inquiry.House = answers?.FirstOrDefault()?.Identifier as Clan, null), true);
        }

        private void ConfirmBranch(BranchInquiry inquiry, Hero head)
        {
            Clan house = head.Clan;
            bool enteringRegency = head != house.Leader;
            inquiry.Wait = MustWait(head);
            TextObject body;
            if (_dynastyCaretaker != null)
            {
                var next = enteringRegency
                    ? new TextObject("{=BC_Dynasty_LastWard}Will you govern {HOUSE} as {REGENT} until {HEAD} comes of age, then continue as {HEAD}?")
                        .SetTextVariable("REGENT", house.Leader.Name)
                    : new TextObject("{=BC_Dynasty_LastHead}Will you continue as {HEAD} of {HOUSE}?");
                body = inquiry.Wait
                    ? new TextObject("{=BC_Dynasty_CaretakerWait}{REASON} You will serve as caretaker until you can join {BRANCH}.")
                        .SetTextVariable("REASON", PlayerClanTransfer.WaitReason(house.Leader))
                    : new TextObject("{=BC_Dynasty_CaretakerDone}{QUESTION}\n\nYour caretaker, {SUCCESSOR}, will retire. Your current quests will end.")
                        .SetTextVariable("QUESTION", next.SetTextVariable("HOUSE", house.Name).SetTextVariable("HEAD", head.Name));
            }
            else if (inquiry.Wait)
            {
                var opening = enteringRegency
                    ? new TextObject("{=BC_Dynasty_WaitRegent}{REGENT} governs {BRANCH} for {HEAD}.")
                        .SetTextVariable("REGENT", house.Leader.Name)
                    : new TextObject("{=BC_Dynasty_WaitHead}{HEAD} leads {BRANCH}.");
                body = new TextObject("{=BC_Dynasty_WaitOffer}{OPENING} {REASON}\n\nWill you wait for word from this house? You can decide whether to leave when the time comes.")
                    .SetTextVariable("OPENING", opening.SetTextVariable("BRANCH", house.Name).SetTextVariable("HEAD", head.Name))
                    .SetTextVariable("REASON", PlayerClanTransfer.WaitReason(house.Leader));
            }
            else if (enteringRegency)
            {
                var opening = _dynastyWard == null
                    ? new TextObject("{=BC_Dynasty_LocalSuccession}{SUCCESSOR} now leads {HOUSE}.")
                    : new TextObject("{=BC_Dynasty_LocalRegency}{SUCCESSOR} will stay in {HOUSE} as regent for {WARD}.")
                        .SetTextVariable("WARD", _dynastyWard.Name);
                body = new TextObject("{=BC_Dynasty_EnterRegency}{LOCAL}\n\nWill you govern {BRANCH} as {REGENT} until {HEAD} comes of age, then continue as {HEAD}?")
                    .SetTextVariable("LOCAL", opening.SetTextVariable("SUCCESSOR", _dynastySuccessor.Name)
                        .SetTextVariable("HOUSE", _dynastyHouse.Name))
                    .SetTextVariable("REGENT", house.Leader.Name);
            }
            else
            {
                body = _dynastyWard == null
                    ? new TextObject("{=BC_Dynasty_Offer}{DECEASED} has died, and {SUCCESSOR} now leads {HOUSE}.\n\nWill you stay with your house or follow the fortunes of {HEAD} of {BRANCH}?")
                    : new TextObject("{=BC_Dynasty_RegencyOffer}{SUCCESSOR} governs {HOUSE} for {WARD}. Will you remain as regent or continue as {HEAD} of {BRANCH}?\n\nIf you leave, {SUCCESSOR} will see the regency through.")
                        .SetTextVariable("WARD", _dynastyWard.Name);
            }
            body.SetTextVariable("DECEASED", _dynastyPredecessor.Name).SetTextVariable("SUCCESSOR", _dynastySuccessor.Name)
                .SetTextVariable("HOUSE", _dynastyHouse.Name).SetTextVariable("HEAD", head.Name)
                .SetTextVariable("BRANCH", house.Name);
            string message = body.ToString();
            if (!inquiry.Wait && _dynastyCaretaker == null)
                message += "\n\n" + new TextObject("{=BC_Dynasty_Estates}If you leave, each house keeps its lands and wealth. Your current quests will end.");
            if (!inquiry.Wait && PlayerClanTransfer.ArrivalNote(house.Leader) is TextObject note)
                message += " " + note;
            inquiry.House = null;
            InformationManager.ShowInquiry(new InquiryData(new TextObject("{=BC_Dynasty_Title}The Future of Your Dynasty").ToString(),
                message, true, _dynastyCaretaker == null, (inquiry.Wait
                    ? new TextObject("{=BC_Dynasty_Wait}Wait for word")
                    : enteringRegency
                    ? new TextObject("{=BC_Dynasty_AssumeRegency}Assume regency")
                    : new TextObject("{=BC_Dynasty_Follow}Follow this branch")).ToString(),
                StayLabel().ToString(),
                () => { inquiry.House = house; inquiry.Confirmed = true; }, null), true);
        }
    }
}
