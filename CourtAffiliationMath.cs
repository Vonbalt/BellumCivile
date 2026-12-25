using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;

namespace BellumCivile
{
    internal struct CourtDisposition
    {
        internal int Honor, Generosity, Mercy, Valor, Calculating, Devotion, Observance;
        internal int Total => Honor + Generosity + Mercy + Valor + Calculating + Devotion + Observance;
    }

    internal static class CourtAffiliationMath
    {
        internal static Dictionary<FactionType, float> Personality(int honor, int generosity, int mercy, int valor, int calculating,
            Action<FactionType, CourtDisposition> explain = null)
        {
            var scores = new Dictionary<FactionType, float>();
            void Add(FactionType type, CourtDisposition traits)
            {
                scores[type] = traits.Total;
                explain?.Invoke(type, traits);
            }
            Add(FactionType.Nobility, new CourtDisposition
            {
                Honor = 8 * honor, Generosity = -4 * generosity, Mercy = 2 * mercy, Calculating = 4 * calculating
            });
            Add(FactionType.Glory, new CourtDisposition
            {
                Honor = 2 * honor, Generosity = 2 * generosity, Mercy = -4 * mercy, Valor = 8 * valor, Calculating = -4 * calculating
            });
            Add(FactionType.Liberty, new CourtDisposition
            {
                Honor = 4 * honor, Generosity = 8 * generosity, Mercy = 4 * mercy, Calculating = 2 * calculating
            });
            return scores;
        }
        internal static int Rank(FeudalTitleType type)
        {
            switch (type)
            {
                case FeudalTitleType.Barony: return 1;
                case FeudalTitleType.County: return 2;
                case FeudalTitleType.Duchy: return 3;
                case FeudalTitleType.Kingdom:
                case FeudalTitleType.Empire: return 4;
                default: return 0;
            }
        }
        internal static float Competence(int skill) => skill <= 60 ? 0f
            : skill < 100 ? (skill - 60) / 40f : Math.Min(4f, 1f + (skill - 100) / 50f);
        internal static Dictionary<FactionType, float> Training(Hero hero)
        {
            float Skill(SkillObject skill) => Competence(hero?.GetSkillValue(skill) ?? 0);
            float weapon = new[] { DefaultSkills.OneHanded, DefaultSkills.TwoHanded, DefaultSkills.Polearm,
                DefaultSkills.Bow, DefaultSkills.Crossbow, DefaultSkills.Throwing }.Max(Skill);
            var values = new Dictionary<FactionType, float>
            {
                [FactionType.Nobility] = (Skill(DefaultSkills.Steward) + Skill(DefaultSkills.Leadership)) / 2f,
                [FactionType.Glory] = (Skill(DefaultSkills.Tactics) + weapon) / 2f,
                [FactionType.Liberty] = (Skill(DefaultSkills.Charm) + Skill(DefaultSkills.Trade)) / 2f
            };
            float minimum = values.Values.Min();
            foreach (var type in CourtFactionRoster.Types) values[type] -= minimum;
            return values;
        }
    }
}
