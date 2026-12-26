using System;
using System.Collections.Generic;
using System.Linq;
using BellumCivile;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.Library;

internal static partial class ClanSwitchTests
{
    private static bool ChallengeHouses(Kingdom __instance, ref MBReadOnlyList<Clan> __result)
    {
        __result = new MBReadOnlyList<Clan>(Houses.Where(c => c.Kingdom == __instance).ToList());
        return false;
    }

    private static bool ReturnHouse(Clan __0, Kingdom __2, ref bool __result)
    {
        Field(__0, "_kingdom", __2);
        __result = true;
        return false;
    }

    private static bool ReturnRemainingHouses(Kingdom __0, Kingdom __1, ref bool __result)
    {
        foreach (var house in __0.Clans.ToList()) ReturnHouse(house, __1, ref __result);
        __result = true;
        return false;
    }

    private static bool InstallHouse(Kingdom __0, Clan __1)
    {
        Field(__0, "_rulingClan", __1);
        return false;
    }

    private static void RunInheritingClaimant(Action<bool, string> check, CrownPlayerDepartureTests.Manager behaviors,
        Clan source, Clan branch, Clan unrelated, Hero deceased)
    {
        var hooks = new Harmony("bellum.tests.dynastic_challenge");
        void Patch(Type type, string method, string prefix) => hooks.Patch(AccessTools.Method(type, method),
            prefix: new HarmonyMethod(typeof(ClanSwitchTests), prefix));
        var original = branch.Kingdom;
        var home = source.Kingdom;
        var oldRuler = home.RulingClan;
        var challenges = new SuccessionChallengeBehavior();
        var resolver = new CivilWarResolutionBehavior();
        var manager = new FactionManagerBehavior();
        behaviors.AddBehavior(challenges);
        behaviors.AddBehavior(resolver);
        behaviors.AddBehavior(manager);
        try
        {
            var heir = branch.Leader;
            var estate = new CrownAccessionRecord { Cadet = branch, PreviousHouse = source };
            var challenge = new SuccessionChallengeRecord
            {
                Id = "inherit", Realm = home, Sovereign = source.Leader, OriginalHouse = source, Challenger = heir,
                Estate = estate, CrownEstate = estate, WarEstate = estate
            };
            Field(challenges, "_records", new List<SuccessionChallengeRecord> { challenge });
            foreach (SuccessionChallengePhase phase in Enum.GetValues(typeof(SuccessionChallengePhase)))
            {
                challenge.Phase = phase;
                bool blocked = phase == SuccessionChallengePhase.LandSettlement || phase == SuccessionChallengePhase.CrownSettlement
                    || phase == SuccessionChallengePhase.WarRequired || phase == SuccessionChallengePhase.ResolvingWar;
                check(challenges.BlocksHouseTransfer(source) == blocked && challenges.BlocksHouseTransfer(branch) == blocked
                    && !challenges.BlocksHouseTransfer(unrelated), "Challenge transfer scope: " + phase);
            }
            challenge.Phase = SuccessionChallengePhase.LandSettlement;
            challenge.Sovereign = deceased;
            check(!challenges.BlocksHouseTransfer(source), "A lapsed promise from a dead ruler does not lock his successor");
            challenge.Phase = SuccessionChallengePhase.WarRequired;
            challenge.WarDispatchStarted = true;
            check(PlayerClanTransfer.HouseBlock(branch)?.Contains("succession challenge") == true
                && PlayerClanTransfer.WaitReason(heir).ToString().Contains("succession"),
                "The claimant is protected before the temporary realm exists");

            var shell = Blank<Kingdom>();
            shell.StringId = "vlandia_rebels_inherit";
            Field(shell, "_rulingClan", branch);
            Field(home, "_rulingClan", source);
            Field(branch, "_kingdom", shell);
            var faction = Blank<FactionObject>();
            Field(faction, "_type", FactionType.InstallRuler);
            Field(faction, "_leader", branch);
            Field(faction, "_members", new List<Clan> { branch });
            Field(faction, "_parentKingdom", home);
            faction.SetRebelKingdom(shell);
            faction.BindSuccessionChallenge(challenge.Id);
            var factions = new List<FactionObject> { faction };
            Field(manager, "_activeFactions", factions);
            challenge.WarFaction = faction;
            challenge.WarShell = shell;
            challenge.Phase = SuccessionChallengePhase.ActiveWar;
            var accession = new CrownAccessionRecord
            {
                Realm = home, Heir = heir, PreviousHouse = source, Predecessor = deceased,
                HouseLaw = HouseSuccessionLaw.Primogeniture, PlayerContinuation = true, Announced = true
            };
            check(HereditaryRealmSuccession.CanConsiderClan(branch, home)
                && CrownAccessionBehavior.RequiresRealmUnion(branch, home) && PlayerClanTransfer.HouseBlock(branch) != null
                && PlayerClanTransfer.WaitReason(heir).ToString().Contains("rebellion"),
                "A rebel leader is eligible to inherit but cannot be played inside the temporary kingdom");
            check(!resolver.TryReuniteInheritingClaimant(accession), "Wait for a rebellion still being assembled");
            Field(faction, "_rebellionCreationCompleted", true);
            challenge.WarOutcome = SuccessionChallengeOutcome.Defeat;
            check(!resolver.TryReuniteInheritingClaimant(accession), "Inheritance cannot overwrite a committed defeat");
            challenge.WarOutcome = SuccessionChallengeOutcome.None;
            challenge.Challenger = unrelated.Leader;
            check(!resolver.TryReuniteInheritingClaimant(accession), "A replacement claimant cannot settle the original demand");
            challenge.Challenger = heir;
            accession.ElectiveElection = true;
            check(resolver.TryReuniteInheritingClaimant(accession) && branch.Kingdom == shell,
                "An election does not settle a hereditary demand");
            accession.ElectiveElection = false;
            Field(faction, "_type", FactionType.Independence);
            check(resolver.TryReuniteInheritingClaimant(accession) && branch.Kingdom == shell,
                "An independence war is not satisfied by inheritance");
            Field(faction, "_type", FactionType.InstallRuler);

            // Run Resolve and the real white-peace journal. Only simulate campaign
            // map effects, title publication and the native ruling-clan change.
            Patch(typeof(Kingdom), "get_Clans", nameof(ChallengeHouses));
            Patch(typeof(Kingdom), "IsAtWarWith", nameof(Yes));
            Patch(typeof(ChangeRulingClanAction), "Apply", nameof(InstallHouse));
            Patch(typeof(CivilWarResolutionBehavior), "TransferCivilWarClan", nameof(ReturnHouse));
            Patch(typeof(CivilWarResolutionBehavior), "DrainAndDestroyRebelKingdom", nameof(ReturnRemainingHouses));
            foreach (var method in new[] { "CompleteCivilWarTracker", "ApplyCivilWarPeaceIfNeeded", "PacifyIdeologies",
                "CaptureReunificationRestitution", "ActivateCompatibilityRepairWindow", "ApplyPacifiedCooldowns" })
                Patch(typeof(CivilWarResolutionBehavior), method, nameof(Skip));
            Patch(typeof(FactionManagerBehavior), "RemoveFaction", nameof(Skip));
            Patch(typeof(FactionObject), "RestoreCivilWarInfluenceSnapshots", nameof(Skip));
            Patch(typeof(FeudalTitleBehavior), "TrySetKingdomTitleRuler", nameof(Yes));
            Patch(typeof(IdeologyEventShockBehavior), "CompleteCrownAccession", nameof(Yes));
            void Resolve() => AccessTools.Method(typeof(CrownAccessionBehavior), "Resolve")
                .Invoke(CrownAccessionBehavior.Instance, new object[] { accession });
            Resolve();
            check(challenge.WarOutcome == SuccessionChallengeOutcome.WhitePeace && !challenge.ResolutionReturned
                && challenges.IsReturningClaimant(home, heir) && home.RulingClan == source && accession.Union == null,
                "Missing title service delays restitution without bypassing the war or merging kingdoms");
            Resolve();
            check(!accession.Emergency && !challenge.ResolutionReturned && home.RulingClan == source,
                "Pending restitution does not restart the peace or elect another ruler");
            var titles = Blank<FeudalTitleBehavior>();
            var shocks = Blank<IdeologyEventShockBehavior>();
            behaviors.AddBehavior(titles);
            behaviors.AddBehavior(shocks);
            try
            {
                resolver.ResumeChallengeOutcome(challenge);
                Resolve();
                check(challenge.ResolutionReturned && challenge.EstateResolved && !challenge.TribunalQueued
                    && !challenge.OutcomeRewardsApplied && !challenges.BlocksHouseTransfer(branch)
                    && home.RulingClan == branch && branch.Kingdom == home && accession.Union == null
                    && accession.Completed && accession.TitleTransferred,
                    "Restitution returns the claimant before lawful accession, without a tribunal or victory rewards: "
                    + $"{challenge.Phase}, returned={challenge.ResolutionReturned}, heir installed={home.RulingClan == branch}, {challenge.Failure}");

                Field(home, "_rulingClan", source);
                Field(branch, "_kingdom", shell);
                challenge = new SuccessionChallengeRecord
                {
                    Realm = home, Challenger = heir, Sovereign = deceased, OriginalHouse = source,
                    WarShell = shell, WarFaction = faction, Phase = SuccessionChallengePhase.ActiveWar
                };
                Field(challenges, "_records", new List<SuccessionChallengeRecord> { challenge });
                accession = new CrownAccessionRecord
                {
                    Realm = home, Heir = heir, PreviousHouse = source, Predecessor = deceased,
                    HouseLaw = HouseSuccessionLaw.Primogeniture, Announced = true
                };
                Resolve();
                check(accession.Completed && accession.TitleTransferred && accession.Union == null
                    && challenge.WarOutcome == SuccessionChallengeOutcome.WhitePeace && challenge.ResolutionReturned
                    && !challenge.TribunalQueued && home.RulingClan == branch && branch.Kingdom == home,
                    "A landed claimant inherits in one pass without a separate estate, union or tribunal");
            }
            finally { behaviors.Items.Remove(titles); behaviors.Items.Remove(shocks); }
        }
        finally
        {
            hooks.UnpatchAll(hooks.Id);
            behaviors.Items.Remove(challenges);
            behaviors.Items.Remove(resolver);
            behaviors.Items.Remove(manager);
            Field(branch, "_kingdom", original);
            Field(home, "_rulingClan", oldRuler);
        }
    }
}
