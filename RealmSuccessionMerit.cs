using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;

namespace BellumCivile
{
    // Personal merit is shared by Crown, household and estate rankings. Only elections add political support.
    internal static class RealmSuccessionMerit
    {
        internal const double GenderPreferenceBonus = 5;
        internal static double Normalize(double value) => Math.Max(0, Math.Min(1, value));
        internal static double Skill(double value) => Normalize(value / 300);
        internal static double Experience(double age, double majority) =>
            age <= majority ? 0 : Normalize((age - majority) / Math.Max(1, 65 - majority));

        internal static double Score(HouseSuccessionLaw law, double kinship, double leadership,
            double charm, double steward, double tactics, double trade, double melee,
            double ranged, double athletics, double riding, double experience,
            bool leadsParty, bool leadsArmy, bool governor)
        {
            double kin = Normalize(kinship), l = Skill(leadership), c = Skill(charm),
                s = Skill(steward), t = Skill(tactics), exp = Normalize(experience);
            double martial = .6 * Skill(melee) + .3 * Skill(ranged) + .1 * Skill(athletics);
            switch (law)
            {
                case HouseSuccessionLaw.Kinship:
                    return 40 * kin + 25 * l + 20 * c + 10 * s + 5 * t;
                case HouseSuccessionLaw.Tanistry:
                    return 45 * kin + 20 * l + 15 * t + 10 * martial + 10 * c;
                case HouseSuccessionLaw.MilitaryAcclamation:
                    return 35 * l + 30 * t + 20 * martial + 5 * Skill(riding)
                        + (leadsParty ? 3 + (leadsArmy ? 7 : 0) : 0);
                case HouseSuccessionLaw.ElectiveSeniority:
                    return 60 * exp + 15 * l + 10 * s + 10 * c + 5 * kin;
                case HouseSuccessionLaw.ShuraCouncil:
                    return 30 * s + 25 * c + 20 * l + 10 * Skill(trade) + 10 * exp + (governor ? 5 : 0);
                default:
                    throw new ArgumentOutOfRangeException(nameof(law), "This realm law uses precedence, not merit.");
            }
        }

        internal static Func<Hero, double> CreateRanker(SuccessionLawSet laws, Hero predecessor)
        {
            var kinship = laws.SuccessionLaw == HouseSuccessionLaw.MilitaryAcclamation
                || laws.SuccessionLaw == HouseSuccessionLaw.ShuraCouncil ? null : new RealmSuccessionKinship();
            return hero => Rank(hero, laws, kinship?.Get(hero, predecessor) ?? 0);
        }

        internal static double Rank(Hero candidate, SuccessionLawSet laws, double kinship)
        {
            var law = laws.SuccessionLaw;
            bool military = law == HouseSuccessionLaw.MilitaryAcclamation;
            bool martial = military || law == HouseSuccessionLaw.Tanistry;
            bool shura = law == HouseSuccessionLaw.ShuraCouncil;
            bool experience = shura || law == HouseSuccessionLaw.ElectiveSeniority;
            var party = military ? candidate.PartyBelongedTo : null;
            bool leadsParty = party != null && party.LeaderHero == candidate;
            double score = Score(law, kinship,
                candidate.GetSkillValue(DefaultSkills.Leadership),
                military ? 0 : candidate.GetSkillValue(DefaultSkills.Charm),
                martial ? 0 : candidate.GetSkillValue(DefaultSkills.Steward),
                experience ? 0 : candidate.GetSkillValue(DefaultSkills.Tactics),
                shura ? candidate.GetSkillValue(DefaultSkills.Trade) : 0,
                martial ? Math.Max(candidate.GetSkillValue(DefaultSkills.OneHanded), Math.Max(candidate.GetSkillValue(DefaultSkills.TwoHanded), candidate.GetSkillValue(DefaultSkills.Polearm))) : 0,
                martial ? Math.Max(candidate.GetSkillValue(DefaultSkills.Bow), Math.Max(candidate.GetSkillValue(DefaultSkills.Crossbow), candidate.GetSkillValue(DefaultSkills.Throwing))) : 0,
                martial ? candidate.GetSkillValue(DefaultSkills.Athletics) : 0,
                military ? candidate.GetSkillValue(DefaultSkills.Riding) : 0,
                experience ? Experience(candidate.Age, SuccessionLawHelper.GetAgeOfMajority()) : 0, leadsParty,
                leadsParty && party.Army != null && party.Army.LeaderParty == party, shura && candidate.GovernorOf != null);
            return score + GenderPreferenceBonus * SuccessionLawHelper.GetGenderPreferenceRank(candidate, laws.GenderLaw);
        }
    }

    // Refresh-scoped cache: at most four parent links per person, no permanent campaign cache.
    internal sealed class RealmSuccessionKinship
    {
        internal const int MaxDepth = 4;
        private readonly Dictionary<Hero, Dictionary<Hero, int>> _depths = new Dictionary<Hero, Dictionary<Hero, int>>();

        internal double Get(Hero candidate, Hero sovereign)
        {
            if (candidate == null || sovereign == null) return 0;
            if (candidate == sovereign) return 1;
            var candidateAncestors = Ancestors(candidate);
            var sovereignAncestors = Ancestors(sovereign);
            double best = 0;
            foreach (var ancestor in candidateAncestors)
            {
                if (!sovereignAncestors.TryGetValue(ancestor.Key, out int otherDepth)) continue;
                int depth = ancestor.Value;
                double value;
                if (depth == 1 && otherDepth == 0) value = 1;
                else if (depth == 0 && otherDepth == 1 || depth == 2 && otherDepth == 0) value = .85;
                else if (depth == 1 && otherDepth == 1) value = .80;
                else if (depth == 1 && otherDepth == 2 || depth == 2 && otherDepth == 1) value = .60;
                else if (depth == 2 && otherDepth == 2) value = .45;
                else value = Math.Max(.20, .45 - .0625 * Math.Max(1, depth + otherDepth - 4));
                best = Math.Max(best, value);
            }
            return best;
        }

        private Dictionary<Hero, int> Ancestors(Hero hero)
        {
            if (_depths.TryGetValue(hero, out var result)) return result;
            result = new Dictionary<Hero, int> { [hero] = 0 };
            var pending = new Queue<Hero>();
            pending.Enqueue(hero);
            while (pending.Count > 0)
            {
                Hero current = pending.Dequeue();
                int depth = result[current];
                if (depth == MaxDepth) continue;
                foreach (Hero parent in new[] { current.Father, current.Mother })
                {
                    if (parent == null || result.ContainsKey(parent)) continue;
                    result.Add(parent, depth + 1);
                    pending.Enqueue(parent);
                }
            }
            _depths.Add(hero, result);
            return result;
        }
    }
}
