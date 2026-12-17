using System;
using System.Collections.Generic;

namespace BellumCivile
{
    // Independent tendencies, not changes to vanilla trait levels. Unmapped traits are neutral.
    internal struct PoliticalTraits
    {
        internal int Fidelity, Ambition, Enterprise, Suspicion, Retribution, Resolve, Intrigue, Plunder;
        internal int Observance;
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
                }
            }
            return result;
        }

        internal int RevoltIntent => -8 * Math.Sign(Fidelity);
        internal int NewClaim => 6 * Math.Sign(Ambition);
        internal float DepartureFactor => 1f + .10f * Math.Sign(Enterprise);
        internal float Detection => .04f * Math.Sign(Suspicion);
        internal float Sponsorship => .025f * Intrigue;
        internal int ChangeVote => -5 * Math.Sign(Resolve);
        internal int PlunderWeight(int original) => Plunder < 0 ? 0 : Plunder > 0 ? original * 5 / 4 : original;

        internal float Confiscation(float original, bool personallyWronged) =>
            !personallyWronged || original <= 0 || original >= 1 ? original
                : Math.Min(1f, Math.Max(0f, original + .04f * Math.Sign(Retribution)));
    }
}
