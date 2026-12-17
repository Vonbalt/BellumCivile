using System;
using System.Collections.Generic;

namespace BellumCivile
{
    // Independent tendencies, not changes to vanilla trait levels. Unmapped traits are neutral.
    internal struct PoliticalTraits
    {
        internal int Fidelity, Ambition, Enterprise, Suspicion, Retribution, Resolve, Intrigue, Plunder;
        internal int Observance, Diligence, Governance;
        internal bool Commander, Sociable, Scholar;
        internal bool Excommunicated;

        internal static PoliticalTraits Read(IReadOnlyList<string> ids)
        {
            var result = new PoliticalTraits();
            if (ids == null) return result;
            for (int i = 0; i < ids.Count; i++)
            {
                string id = ids[i];
                if (id == null) continue;
                switch (id.ToLowerInvariant())
                {
                    case "loyal": result.Fidelity += 2; break;
                    case "disloyal": result.Fidelity -= 2; break;
                    case "ambitious": result.Ambition += 2; break;
                    case "content": result.Ambition -= 2; break;
                    case "adventurous": result.Enterprise += 2; break;
                    case "homebody": result.Enterprise -= 2; break;
                    case "paranoid": result.Suspicion += 2; break;
                    case "trusting": result.Suspicion -= 2; break;
                    case "vengeful": result.Retribution += 2; break;
                    case "forgiving": result.Retribution -= 2; break;
                    case "stubborn": result.Resolve += 2; break;
                    case "fickle": result.Resolve -= 2; break;
                    case "manipulator": result.Intrigue = 2; break;
                    case "raider": result.Plunder += 2; break;
                    case "peaceable": result.Plunder -= 2; break;
                    case "pilgrim": result.Observance = Math.Max(1, result.Observance); break;
                    case "zealous": result.Observance = 3; break;
                    case "excommunicated": result.Excommunicated = true; break;
                    case "diligent": result.Diligence++; break;
                    case "lazy": result.Diligence--; break;
                    case "professional_commander": result.Commander = true; break;
                    case "able_governor": result.Governance = Math.Max(result.Governance, 3); break;
                    case "wise_governor": result.Governance = Math.Max(result.Governance, 5); break;
                    case "beloved_governor": result.Governance = 7; break;
                    case "sociable": result.Sociable = true; break;
                    case "scholar": result.Scholar = true; break;
                }
            }
            return result;
        }

        internal int RevoltIntent => -8 * Math.Sign(Fidelity);
        internal int NewClaim => 6 * Math.Sign(Ambition);
        internal int SuccessionLoyalty => -10 * Math.Sign(Ambition);
        internal bool WouldContestRival(bool weakRival, bool kin, bool recognized) =>
            Ambition > 0 && weakRival && !kin && !recognized;
        internal const int FeudGrievanceThreshold = -30;
        internal int FeudDisposition(int relation, bool lostFamily) =>
            relation < FeudGrievanceThreshold || lostFamily ? Math.Sign(Retribution) : 0;
        internal float DepartureFactor => 1f + .10f * Math.Sign(Enterprise);
        internal float Detection => .04f * Math.Sign(Suspicion);
        internal float Sponsorship => .025f * Intrigue;
        internal int ChangeVote => -5 * Math.Sign(Resolve);
        internal int RaidPreference => 5 * Math.Sign(Plunder);
        internal int ReligiousWarPreference(FaithAffinity affinity)
        {
            if (Observance == 0) return 0;
            if (affinity == FaithAffinity.Same) return Observance == 3 ? -5 : -3;
            if (affinity == FaithAffinity.Communion) return -3;
            return Observance == 3 && affinity == FaithAffinity.Hostile ? 5 : 0;
        }

        internal float MarriageClaimInterest => .20f * Math.Sign(Ambition);
        internal int MarriageFaith(FaithAffinity affinity) => Observance != 3 ? 0
            : affinity == FaithAffinity.Same ? 5 : affinity == FaithAffinity.Hostile ? -10 : 0;

        internal int AppointmentMerit(PrivyCouncilOffice office, bool chaplain)
        {
            int merit = 3 * Math.Sign(Diligence);
            switch (office)
            {
                case PrivyCouncilOffice.Marshal: if (Commander) merit += 5; break;
                case PrivyCouncilOffice.Chancellor: if (Sociable) merit += 3; break;
                case PrivyCouncilOffice.Seneschal: merit += Governance; break;
                case PrivyCouncilOffice.Spymaster: if (Intrigue > 0) merit += 5; break;
                case PrivyCouncilOffice.FirstAdvisor:
                case PrivyCouncilOffice.SecondAdvisor:
                    if (chaplain) merit += Observance == 3 ? 5 : Observance == 1 ? 3 : 0;
                    else if (Scholar) merit += 5;
                    break;
            }
            return Math.Max(-8, Math.Min(8, merit));
        }

        internal int PlunderWeight(int original) => Plunder < 0 ? 0 : Plunder > 0 ? original * 5 / 4 : original;

        internal float Confiscation(float original, bool personallyWronged) =>
            !personallyWronged || original <= 0 || original >= 1 ? original
                : Math.Min(1f, Math.Max(0f, original + .04f * Math.Sign(Retribution)));
    }
}
