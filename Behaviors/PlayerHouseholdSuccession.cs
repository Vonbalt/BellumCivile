using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    public sealed partial class CrownAccessionBehavior
    {
        private const double CrownHandoverDays = 3d;

        private sealed class HouseholdChoice
        {
            public Hero Player;
            public Hero Heir;
            public CrownAccessionRecord Crown;
            public bool Presented;
            public bool WaitingForCommand;
            public MobileParty OfferedParty;
            public bool? Answer;
        }

        private HouseholdChoice _householdChoice;
        private List<Hero> _formerPlayerHeads = new List<Hero>();
        private Clan _houseWithSuspendedMinorFlag;
        private static readonly PropertyInfo MinorFlag = AccessTools.DeclaredProperty(typeof(Clan), nameof(Clan.IsMinorFaction));

        internal static bool CanUpdateHouseStatus => MinorFlag?.GetSetMethod(true) != null;

        private static bool WillSuspendMinorFlag(Clan house) => house.StringId == "player_faction" && house.IsMinorFaction
            && !house.IsClanTypeMercenary && !house.IsUnderMercenaryService && !house.IsRebelClan
            && (house.Kingdom != null || house.IsNoble || house.Fiefs.Count != 0);

        internal bool HasSuspendedMinorFlag(Clan house) => house != null && house == _houseWithSuspendedMinorFlag;

        internal void UpdateHouseStatusAfterSwitch(Clan former, Clan current)
        {
            // Sandbox marks the starting player clan as minor even after it takes a fief.
            // Without the player exemption both native and Bellum treat it as a company.
            if (current == _houseWithSuspendedMinorFlag)
            {
                MinorFlag.SetValue(current, true);
                _houseWithSuspendedMinorFlag = null;
            }
            if (!WillSuspendMinorFlag(former)) return;

            MinorFlag.SetValue(former, false);
            _houseWithSuspendedMinorFlag = former;
        }

        internal bool CanSwitchHouses() => _householdChoice == null && _activeCrownDeparture == null
            && !_accessions.Any(r => r.PlayerDepartureCaptured && !r.PlayerDepartureExplained)
            && CanPresentCrownDeparture();

        private void SyncHouseholdChoices(IDataStore dataStore)
        {
            dataStore.SyncData("BC_FormerPlayerHeads", ref _formerPlayerHeads);
            dataStore.SyncData("BC_HouseWithSuspendedMinorFlag", ref _houseWithSuspendedMinorFlag);
            SyncDynasticChoice(dataStore);
            _formerPlayerHeads = _formerPlayerHeads ?? new List<Hero>();
            if (!dataStore.IsLoading) return;
            // Never resume an unconfirmed menu action. A pending Crown, however,
            // must resume before the heir's separate household is prepared.
            var pending = _accessions.FirstOrDefault(r => !r.Completed && !r.HouseholdChoiceAnswered
                && r.HouseholdChoicePlayer != null && r.HouseholdChoiceHeir != null);
            _householdChoice = pending == null ? null : CrownChoice(pending);
        }

        private static HouseholdChoice CrownChoice(CrownAccessionRecord record) => new HouseholdChoice
        {
            Player = record.HouseholdChoicePlayer, Heir = record.HouseholdChoiceHeir, Crown = record
        };

        internal static bool IsUnsettledHereditaryCrown(CrownAccessionRecord r) =>
            r != null && !r.Completed && !r.HouseholdChoiceAnswered && !r.IsAbdication
            && SuccessionRealmRules.Classify(r.HouseLaw) == RealmSuccessionSystem.Hereditary
            && !r.PlayerContinuation && !r.Emergency && !r.ElectiveElection && !r.MandateExpiry
            && !r.RegentReplacement && !r.ChallengeConcession && !r.DepositionElection
            && !r.IncomingHousePrepared && !r.CreatesCadet && !HasCommittedHouseholdSettlement(r);

        private bool IsPlayerHouseholdCrown(CrownAccessionRecord r, Hero heir)
        {
            Clan house = Clan.PlayerClan;
            return IsUnsettledHereditaryCrown(r) && r.Predecessor?.IsDead == true
                && house != null && r.PreviousHouse != null && r.PreviousHouse != house
                && r.Realm != null && !r.Realm.IsEliminated && r.Realm.RulingClan == r.PreviousHouse
                && heir != null && heir == r.Heir && heir.Clan == house && heir != house.Leader
                && house.Kingdom != null && HereditaryRealmSuccession.CanConsiderClan(house, r.Realm)
                && (house.Kingdom == r.Realm || !ForeignHouseBusy(house));
        }

        internal TextObject RelinquishBlock(Hero player, CrownAccessionRecord crown = null)
        {
            var clan = Clan.PlayerClan;
            if (player == null || player != Hero.MainHero || clan == null || player.Clan != clan
                || clan.Leader != player || !player.IsActive || player.IsPrisoner || clan.IsEliminated
                || player.DeathMark != KillCharacterAction.KillCharacterActionDetail.None)
                return new TextObject("{=BC_Handover_Leader}Only the head of the house may choose a successor.");
            if (RegencyBehavior.Instance?.TryGetRegency(clan, out _) == true)
                return new TextObject("{=BC_Handover_Regent}As regent, you hold this house in trust for its heir.");
            if (HasDynasticChoice && (crown == null || _dynastyCaretaker != null))
                return new TextObject("{=BC_Dynasty_Pending}Decide which house to follow first.");
            if (clan.Kingdom?.RulingClan == clan)
                return new TextObject("{=BC_Handover_Ruler}You must abdicate before you can yield leadership of your house.");
            if (crown == null && player.Age < 40f)
                return new TextObject("{=BC_Handover_Age}You may step aside at 40, or sooner if your heir inherits a crown.");
            if (clan.IsUnderMercenaryService)
                return new TextObject("{=BC_Handover_Contract}Your house must first leave mercenary service.");
            if (clan.Kingdom != null && (clan.Kingdom.IsEliminated
                    || BellumKingdomVisibilityHelper.IsTemporaryBellumKingdom(clan.Kingdom)))
                return new TextObject("{=BC_Handover_Conflict}Wait until your house is free of the present conflict.");
            if (IsRealmUnionProtected(clan.Kingdom)
                || _accessions.Any(r => r != crown && !r.Completed && (r.Heir?.Clan == clan
                    || r.IncomingSourceHouse == clan || r.PreviousHouse == clan || r.Realm == clan.Kingdom))
                || Campaign.Current.GetCampaignBehavior<PartitionSuccessionBehavior>()?.HasPendingUpperTitleSettlement(clan) == true)
                return new TextObject("{=BC_Handover_Busy}A succession involving your house has yet to be settled.");
            if (!LivingHouseholdHandover.Supported())
                return new TextObject("{=BC_Handover_Unavailable}You cannot step aside in this campaign.");
            return null;
        }

        private Hero FirstHeir(Hero player) => BellumCivileOptions.EnforcePlayerSuccessionLaw
            ? SuccessionLawHelper.GetPlayerSuccessionLine(player.Clan, player,
                SuccessionLawHelper.GetLawsForClan(player.Clan), out _).FirstOrDefault() : null;

        private TextObject CandidateRightBlock(Hero player, Hero heir, Hero first)
        {
            var partition = Campaign.Current.GetCampaignBehavior<PartitionSuccessionBehavior>();
            if (heir != null && heir.Age < SuccessionLawHelper.GetAgeOfMajority())
                return new TextObject("{=BC_Handover_Minor}This heir has not yet come of age.");
            if (!SuccessionLawHelper.IsBasicSuccessionCandidate(heir, player, includeUnderage: false)
                || heir.Clan != player.Clan || !heir.IsLord || heir.IsWanderer || heir.IsNotable
                || !HouseholdMembership.IsFamily(heir) || !HouseholdMembership.IsBloodRelative(player, heir))
                return new TextObject("{=BC_Handover_Family}This relative cannot inherit leadership of your house.");
            if (_formerPlayerHeads.Contains(heir))
                return new TextObject("{=BC_Handover_Former}This relative has already stepped aside.");
            if (HasInheritanceAdvance(player, heir))
                return new TextObject("{=BC_Handover_Endowed}This heir has already received a share of the estate.");
            if (partition?.HasCrossClanShare(heir) == true)
                return new TextObject("{=BC_Handover_Inheritance}This heir awaits an inheritance from another house.");
            if (heir.OriginClan != null && heir.OriginClan != player.Clan && partition?.SharesDynasty(heir.OriginClan, player.Clan) != true)
                return new TextObject("{=BC_Handover_Dynasty}This relative was born into another dynasty.");
            if (BellumCivileOptions.EnforcePlayerSuccessionLaw && heir != first)
                return first == null
                    ? new TextObject("{=BC_Handover_Law}The laws of your house do not permit this succession.")
                    : new TextObject("{=BC_Handover_Prior}By law, {NAME} stands first in line.").SetTextVariable("NAME", first.Name);
            return null;
        }

        private static bool CommandAvailable(Hero player, Hero heir) => heir.IsActive
            && (LivingHouseholdHandover.CanShareCommand(MobileParty.MainParty, player, heir)
                || PlayerClanTransfer.CanTakeSeparateCommand(MobileParty.MainParty, player, heir));

        private TextObject CandidateBlock(Hero player, Hero heir, Hero first)
        {
            var right = CandidateRightBlock(player, heir, first);
            if (right != null || CommandAvailable(player, heir)) return right;
            if (heir.IsPrisoner) return new TextObject("{=BC_Handover_Captive}This heir is a prisoner.");
            if (heir.GovernorOf != null) return new TextObject("{=BC_Handover_Governor}Relieve this heir of the governorship first.");
            var party = heir.PartyBelongedTo;
            if (party == null || (party != MobileParty.MainParty && party.LeaderHero != heir))
                return new TextObject("{=BC_Handover_Party}Your heir must ride with you or lead a party of your house.");
            if (party == MobileParty.MainParty && party.Army != null)
                return new TextObject("{=BC_Handover_Army}Leave the army before handing over command.");
            if (party != MobileParty.MainParty && (!PlayerClanTransfer.IsSandbox(Campaign.Current) || CampaignOptions.IsIronmanMode))
                return new TextObject("{=BC_Handover_Together}In this campaign your heir must ride in your party.");
            if (party != MobileParty.MainParty && MobileParty.MainParty?.CurrentSettlement != null)
                return new TextObject("{=BC_Handover_DepartTown}Leave the settlement before changing parties.");
            return new TextObject("{=BC_Handover_Command}Wait until both of you are free to change command.");
        }

        internal void SelectHouseholdHeir(Hero player)
        {
            if (_householdChoice != null || RelinquishBlock(player) != null) return;
            Hero first = FirstHeir(player);
            var options = HouseholdMembership.Members(player.Clan)
                .Where(h => h != player && h.IsAlive && !h.IsDisabled && HouseholdMembership.IsFamily(h)
                    && HouseholdMembership.IsBloodRelative(player, h))
                .OrderByDescending(h => h == first).ThenByDescending(h => h.Age)
                .Select(h =>
                {
                    TextObject block = CandidateBlock(player, h, first);
                    return new InquiryElement(h, h.Name.ToString(), null, block == null, block?.ToString() ?? "");
                }).ToList();
            if (options.Count == 0)
            {
                NotifyHousehold(new TextObject("{=BC_Handover_Alone}No one of your blood remains in your house to succeed you."));
                return;
            }
            MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(
                new TextObject("{=BC_Handover_Title}Relinquish Leadership").ToString(),
                new TextObject("{=BC_Handover_Choose}Who shall succeed you? You will be asked to confirm your choice when you return to the map.").ToString(),
                options, true, 1, 1, new TextObject("{=BC_Handover_Select}Nominate heir").ToString(),
                new TextObject("{=BC_Handover_Cancel}Never mind").ToString(), selected =>
                {
                    if (_householdChoice == null && selected?.FirstOrDefault()?.Identifier is Hero heir)
                        _householdChoice = new HouseholdChoice { Player = player, Heir = heir };
                }, null), true);
        }

        private bool WaitForHouseholdChoice(CrownAccessionRecord record)
        {
            if (record.HouseholdChoiceAnswered || record.Heir?.Clan != Clan.PlayerClan) return false;
            Hero player = Hero.MainHero;
            if (!IsPlayerHouseholdCrown(record, record.Heir) || RelinquishBlock(player, record) != null
                || CandidateRightBlock(player, record.Heir, FirstHeir(player)) != null
                || (record.HouseholdChoicePlayer != null && (record.HouseholdChoicePlayer != player
                    || record.HouseholdChoiceHeir != record.Heir
                    || CampaignTime.Now.ToDays - record.HouseholdChoiceStarted.ToDays >= CrownHandoverDays)))
            {
                if (record.HouseholdChoicePlayer != null) record.HouseholdChoiceAnswered = true;
                if (_householdChoice?.Crown == record) _householdChoice = null;
                return false;
            }
            if (record.HouseholdChoicePlayer == null)
            {
                record.HouseholdChoicePlayer = player;
                record.HouseholdChoiceHeir = record.Heir;
                record.HouseholdChoiceStarted = CampaignTime.Now;
            }
            _householdChoice = _householdChoice?.Crown == record ? _householdChoice : CrownChoice(record);
            // Resolve retries hourly. Do not poll two parties every frame while
            // an otherwise lawful heir is busy, or hold the throne indefinitely.
            _householdChoice.WaitingForCommand = !_householdChoice.Presented && !CommandAvailable(player, record.Heir);
            return true;
        }

        private void ProcessHouseholdChoice(float dt)
        {
            var choice = _householdChoice;
            if (choice == null || choice.WaitingForCommand || !CanPresentCrownDeparture()) return;
            var crown = choice.Crown;
            var player = choice.Player;
            var heir = choice.Heir;
            bool valid = (crown == null || (_accessions.Contains(crown) && IsPlayerHouseholdCrown(crown, heir)
                && CampaignTime.Now.ToDays - crown.HouseholdChoiceStarted.ToDays < CrownHandoverDays))
                && RelinquishBlock(player, crown) == null && CandidateRightBlock(player, heir, FirstHeir(player)) == null;
            if (valid && !CommandAvailable(player, heir))
            {
                if (crown != null && !choice.Presented)
                {
                    choice.WaitingForCommand = true;
                    return;
                }
                valid = false;
            }
            if (valid && choice.Presented && choice.OfferedParty != heir.PartyBelongedTo) valid = false;
            if (valid && !choice.Presented)
            {
                PresentHouseholdChoice(choice);
                return;
            }

            // Run on the map, never within a menu callback. Closing or losing
            // the inquiry without a positive answer must never switch heroes.
            _householdChoice = null;
            if (crown != null && (crown.Completed || crown.HouseholdChoiceAnswered)) return;
            if (crown != null)
            {
                crown.HouseholdChoiceAnswered = true;
                if (valid && choice.Answer == false) crown.PlayerDepartureExplained = true;
            }
            try
            {
                if (valid && choice.Answer == true && LivingHouseholdHandover.TryTransfer(player, heir))
                {
                    _formerPlayerHeads.Add(player);
                    Clan clan = heir.Clan;
                    Campaign.Current.GetCampaignBehavior<PartitionSuccessionBehavior>()?.RememberLivingSuccessor(clan);
                    SuccessionLawBehavior.Instance?.RememberLivingSuccessor(clan);
                    HouseholdMembership.Invalidate(clan);
                    Patches.FeudalTitleHeroNamePatch.InvalidateCache();
                    if (clan.Kingdom != null)
                        Campaign.Current.GetCampaignBehavior<DynasticHeirBehavior>()?.RefreshSuccessionAfterLawChange(clan.Kingdom);
                    NotifyHousehold(new TextObject("{=BC_Handover_Done}{HEIR} now leads {HOUSE}.")
                        .SetTextVariable("HEIR", heir.Name).SetTextVariable("HOUSE", clan.Name));
                }
                else if (!valid || choice.Answer == true)
                    NotifyHousehold(new TextObject("{=BC_Handover_Failed}The handover could not take place. You still lead your house."));
            }
            finally
            {
                if (crown != null) Resolve(crown);
            }
        }

        private static void NotifyHousehold(TextObject text) =>
            InformationManager.DisplayMessage(new InformationMessage(text.ToString()));

        private static void PresentHouseholdChoice(HouseholdChoice choice)
        {
            var realm = choice.Crown?.Realm;
            var title = realm == null ? new TextObject("{=BC_Handover_Title}Relinquish Leadership")
                : new TextObject("{=BC_Handover_Crown}A Crown for Your House");
            var body = realm == null
                ? new TextObject("{=BC_Handover_Confirm}Will you step aside and name {HEIR} head of {HOUSE}?")
                : new TextObject("{=BC_Handover_Offer}{HEIR} is to rule {REALM}. Will you step aside and keep {HOUSE} together, or let your heir depart to found a new house?")
                    .SetTextVariable("REALM", realm.Name);
            body.SetTextVariable("HOUSE", choice.Player.Clan.Name).SetTextVariable("HEIR", choice.Heir.Name);
            string message = body.ToString();
            if (realm != null && realm != choice.Player.Clan.Kingdom)
                message += "\n\n" + new TextObject("{=BC_Handover_Foreign}If you step aside, your house and all its lands will owe allegiance to {REALM}.")
                    .SetTextVariable("REALM", realm.Name);
            choice.OfferedParty = choice.Heir.PartyBelongedTo;
            bool separate = choice.OfferedParty != null && choice.OfferedParty != MobileParty.MainParty;
            var warning = separate
                ? new TextObject("{=BC_Handover_Separate}As {HEIR}, you will lead a different company and hold the household treasury. {PLAYER} will keep command of your present party and its supplies.")
                : new TextObject("{=BC_Handover_Warning}As {HEIR}, you will take command of the party and hold the household treasury. {PLAYER} will ride with you.");
            message += "\n\n" + warning.SetTextVariable("HEIR", choice.Heir.Name).SetTextVariable("PLAYER", choice.Player.Name);
            if (separate && PlayerClanTransfer.ArrivalNote(choice.Heir) is TextObject note)
                message += " " + note;
            message += "\n\n" + new TextObject("{=BC_Handover_Final}Stepping aside ends your current quests and cannot be undone.");
            choice.Presented = true;
            InformationManager.ShowInquiry(new InquiryData(title.ToString(), message, true, true,
                new TextObject("{=BC_Handover_Yes}Step aside").ToString(),
                (realm == null ? new TextObject("{=BC_Handover_Cancel}Never mind")
                    : new TextObject("{=BC_Handover_Depart}Let my heir depart")).ToString(),
                () => choice.Answer = true, () => choice.Answer = false), true);
        }
    }
}
