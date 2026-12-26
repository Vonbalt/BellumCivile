using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;

namespace BellumCivile.Patches
{
    [HarmonyPatch(typeof(MarriageAction), "HandleClanChangeAfterMarriageForHero")]
    internal static class CompanionMarriageTransferPatch
    {
        [ThreadStatic] private static OutgoingWedding _outgoingWedding;

        private sealed class OutgoingWedding
        {
            internal Hero Hero;
            internal Clan Source;
            internal Clan Destination;
            internal bool Reported;
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            int matched = 0;
            var setter = AccessTools.PropertySetter(typeof(Hero), nameof(Hero.Clan));
            foreach (var instruction in instructions)
            {
                if (instruction.Calls(setter))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = AccessTools.Method(typeof(CompanionMarriageTransferPatch), nameof(SetWeddingClan));
                    matched++;
                }
                yield return instruction;
            }
            if (matched != 1) throw new InvalidOperationException("Companion wedding clan-transfer contract changed.");
        }

        private static void SetWeddingClan(Hero hero, Clan destination)
        {
            Clan employer = hero.CompanionOf;
            if (employer != null && employer == destination) return;
            if (employer != null && employer == Clan.PlayerClan && destination != null)
            {
                SetRegularWeddingClan(hero, employer, destination);
                return;
            }
            Hero partner = hero.Spouse;
            if (destination != null && destination == Clan.PlayerClan && partner?.Clan == destination
                && NpcMarriageClanContext.TryResolve(partner, hero, out Clan agreed) && agreed == destination)
            {
                if (MarriageParticipantPolicy.BringsRetainerIntoService(partner, hero, destination))
                {
                    // CompanionOf takes precedence over the lord clan. Clear the old
                    // lord roster only after the new household is visible to listeners.
                    hero.CompanionOf = destination;
                    if (employer == null) hero.Clan = null;
                    else CampaignEventDispatcher.Instance.OnHeroChangedClan(hero, employer);
                    CampaignEventDispatcher.Instance.OnNewCompanionAdded(hero);
                    return;
                }
                if (employer != null && HouseholdMembership.IsFamily(partner))
                {
                    SetRegularWeddingClan(hero, employer, destination);
                    return;
                }
            }
            if (!hero.IsWanderer || employer == null) { hero.Clan = destination; return; }
            // Keep native companion rosters in sync without also inserting a wanderer into the lord roster.
            hero.CompanionOf = destination;
            CampaignEventDispatcher.Instance.OnHeroChangedClan(hero, employer);
        }

        private static void SetRegularWeddingClan(Hero hero, Clan source, Clan destination)
        {
            // Use the native promotion departure, not dismissal (which resets gear).
            RemoveCompanionAction.ApplyByByTurningToLord(source, hero);
            if (!hero.IsLord)
                hero.SetNewOccupation(Occupation.Lord);
            var previous = _outgoingWedding;
            var wedding = new OutgoingWedding { Hero = hero, Source = source, Destination = destination };
            _outgoingWedding = wedding;
            try
            {
                if (hero.Clan == destination)
                    CampaignEventDispatcher.Instance.OnHeroChangedClan(hero, source);
                else
                    hero.Clan = destination;
            }
            finally { _outgoingWedding = previous; }
        }

        internal static void PreserveOutgoingWeddingSource(Hero hero, ref Clan oldClan)
        {
            var wedding = _outgoingWedding;
            if (wedding == null || wedding.Reported || hero != wedding.Hero || hero.Clan != wedding.Destination)
                return;
            // Hero.Clan's setter reports the backing lord clan, not the effective companion clan.
            wedding.Reported = true;
            oldClan = wedding.Source;
        }
    }

    [HarmonyPatch(typeof(CampaignEventDispatcher), nameof(CampaignEventDispatcher.OnHeroChangedClan))]
    internal static class CompanionWeddingClanChangedPatch
    {
        [HarmonyPrefix, HarmonyPriority(Priority.First)]
        private static void Prefix(Hero hero, ref Clan oldClan)
            => CompanionMarriageTransferPatch.PreserveOutgoingWeddingSource(hero, ref oldClan);
    }
}
