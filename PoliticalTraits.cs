using System;
using System.Collections.Generic;

namespace BellumCivile
{
    // Independent tendencies, not changes to vanilla trait levels. Unmapped traits are neutral.
    internal struct PoliticalTraits
    {
        internal int Fidelity, Ambition, Enterprise, Suspicion, Retribution, Resolve, Intrigue, Plunder;
        internal int Observance, Diligence, Governance;
        internal bool Commander, Sociable, Shy, Scholar;
        internal bool Excommunicated;
        internal bool Jealous, Restless;
        internal int WarLean, Severity, Custom;
        private HashSet<string> _ministries;

        private static string Ministry(string trait)
        {
            switch (trait)
            {
                case "crusader": return "four";
                case "vindicator": return "three";
                case "justiciar": return "heavens";
                case "mist_weaver": return "old_ways";
                case "alp_eren": return "eternal_sky";
                case "water_dervish": return "wells_stars";
                case "vodarsworn": return "thunder_root";
                case "galdr_singer": return "north";
                default: return null;
            }
        }

        internal static string Effects(string id)
        {
            string politics = PoliticalEffect(id);
            if (!BellumCivileOptions.EnableCompanionLoyalty) return politics;
            string service;
            switch (id)
            {
                case "gentle": service = "{=BC_Service_gentle}As a companion, values mercy toward captives and common folk."; break;
                case "pacifist": service = "{=BC_Service_pacifist}As a companion, objects to seeking battle with enemy lords."; break;
                case "bellicose": service = "{=BC_Service_bellicose}As a companion, delights in taking the fight to enemy lords."; break;
                case "diligent": service = "{=BC_Service_diligent}Takes pride in building siege engines."; break;
                case "lazy": service = "{=BC_Service_lazy}Resents the toil of building siege engines."; break;
                case "adventurous": service = "{=BC_Service_adventurous}Enjoys visiting towns with unfamiliar customs."; break;
                case "homebody": service = "{=BC_Service_homebody}Misses home in towns with unfamiliar customs."; break;
                case "sociable": service = "{=BC_Service_sociable}Makes friends readily and values a captain who settles quarrels."; break;
                case "shy": service = "{=BC_Service_shy}Slow to make friends, but takes particular comfort in their company."; break;
                default: return politics;
            }
            var description = new TaleWorlds.Localization.TextObject(service).ToString();
            return politics.Length == 0 ? description : politics + " " + description;
        }

        private static string PoliticalEffect(string id)
        {
            if (Ministry(id) != null)
                return new TaleWorlds.Localization.TextObject("{=BC_Effect_preacher}Experience preaching the faith favors appointment as Chaplain among its faithful.").ToString();
            switch (id)
            {
                case "loyal": return new TaleWorlds.Localization.TextObject("{=BC_Effect_loyal}Less inclined to take up arms against a liege.").ToString();
                case "disloyal": return new TaleWorlds.Localization.TextObject("{=BC_Effect_disloyal}More inclined to take up arms against a liege.").ToString();
                case "ambitious": return new TaleWorlds.Localization.TextObject("{=BC_Effect_ambitious}Pursues claims and is more likely to challenge a succession.").ToString();
                case "content": return new TaleWorlds.Localization.TextObject("{=BC_Effect_content}Less likely to pursue claims or contest a succession.").ToString();
                case "adventurous": return new TaleWorlds.Localization.TextObject("{=BC_Effect_adventurous}More willing to leave home in search of fortune.").ToString();
                case "homebody": return new TaleWorlds.Localization.TextObject("{=BC_Effect_homebody}Less willing to leave home in search of fortune.").ToString();
                case "paranoid": return new TaleWorlds.Localization.TextObject("{=BC_Effect_paranoid}More likely to uncover foreign plots.").ToString();
                case "trusting": return new TaleWorlds.Localization.TextObject("{=BC_Effect_trusting}Less likely to uncover foreign plots.").ToString();
                case "vengeful": return new TaleWorlds.Localization.TextObject("{=BC_Effect_vengeful}Personal grievances hasten feuds and make confiscation more likely.").ToString();
                case "forgiving": return new TaleWorlds.Localization.TextObject("{=BC_Effect_forgiving}Personal grievances weigh less in feuds and judgments.").ToString();
                case "stubborn": return new TaleWorlds.Localization.TextObject("{=BC_Effect_stubborn}Harder to sway once committed to a vote.").ToString();
                case "fickle": return new TaleWorlds.Localization.TextObject("{=BC_Effect_fickle}Easier to sway after taking a side in a vote.").ToString();
                case "manipulator": return new TaleWorlds.Localization.TextObject("{=BC_Effect_manipulator}Favors intrigue abroad and is a strong candidate for Spymaster.").ToString();
                case "raider": return new TaleWorlds.Localization.TextObject("{=BC_Effect_raider}Favors wars of plunder and orders to raid.").ToString();
                case "peaceable": return new TaleWorlds.Localization.TextObject("{=BC_Effect_peaceable}Opposes plunder and favors peace.").ToString();
                case "pilgrim": return new TaleWorlds.Localization.TextObject("{=BC_Effect_pilgrim}Favors Tradition and the Chaplain's office. Reluctant to fight fellow believers.").ToString();
                case "zealous": return new TaleWorlds.Localization.TextObject("{=BC_Effect_zealous}Favors Tradition, marriage within the faith and war against its enemies.").ToString();
                case "excommunicated": return new TaleWorlds.Localization.TextObject("{=BC_Effect_excommunicated}Cannot serve as Chaplain. As ruler, angers fellow believers at court.").ToString();
                case "diligent": return new TaleWorlds.Localization.TextObject("{=BC_Effect_diligent}More likely to receive a council office.").ToString();
                case "lazy": return new TaleWorlds.Localization.TextObject("{=BC_Effect_lazy}Less likely to receive a council office.").ToString();
                case "professional_commander": return new TaleWorlds.Localization.TextObject("{=BC_Effect_professional_commander}A strong candidate for Marshal.").ToString();
                case "able_governor": return new TaleWorlds.Localization.TextObject("{=BC_Effect_able_governor}A promising candidate for Seneschal.").ToString();
                case "wise_governor": return new TaleWorlds.Localization.TextObject("{=BC_Effect_wise_governor}A strong candidate for Seneschal.").ToString();
                case "beloved_governor": return new TaleWorlds.Localization.TextObject("{=BC_Effect_beloved_governor}An outstanding candidate for Seneschal.").ToString();
                case "sociable": return new TaleWorlds.Localization.TextObject("{=BC_Effect_sociable}A strong candidate for Chancellor.").ToString();
                case "scholar": return new TaleWorlds.Localization.TextObject("{=BC_Effect_scholar}Well suited to advise the Crown.").ToString();
                case "pacifist": return new TaleWorlds.Localization.TextObject("{=BC_Effect_pacifist}Drawn to Liberty. Favors exchanging prisoners and imposing peace at home.").ToString();
                case "bellicose": return new TaleWorlds.Localization.TextObject("{=BC_Effect_bellicose}Drawn to Glory. Favors punitive expeditions.").ToString();
                case "gentle": return new TaleWorlds.Localization.TextObject("{=BC_Effect_gentle}Favors pardons, reconciliation and prisoner exchanges.").ToString();
                case "violent": return new TaleWorlds.Localization.TextObject("{=BC_Effect_violent}Favors harsh judgments and punitive expeditions.").ToString();
                case "restless": return new TaleWorlds.Localization.TextObject("{=BC_Effect_restless}More inclined to pursue claims and seek fortune abroad.").ToString();
                case "jealous": return new TaleWorlds.Localization.TextObject("{=BC_Effect_jealous}Resents honors bestowed on a rival house.").ToString();
                case "civilized": return new TaleWorlds.Localization.TextObject("{=BC_Effect_civilized}Drawn to the established order of the nobility.").ToString();
                case "wild": return new TaleWorlds.Localization.TextObject("{=BC_Effect_wild}Values the liberties of the great houses.").ToString();
                default: return "";
            }
        }

        internal static PoliticalTraits Read(IReadOnlyList<string> ids)
        {
            var result = new PoliticalTraits();
            if (ids == null) return result;
            for (int i = 0; i < ids.Count; i++)
            {
                string id = ids[i];
                if (id == null) continue;
                id = id.ToLowerInvariant();
                switch (id)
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
                    case "shy": result.Shy = true; break;
                    case "scholar": result.Scholar = true; break;
                    case "pacifist": result.WarLean--; break;
                    case "bellicose": result.WarLean++; break;
                    case "gentle": result.Severity--; break;
                    case "violent": result.Severity++; break;
                    case "civilized": result.Custom++; break;
                    case "wild": result.Custom--; break;
                    case "jealous": result.Jealous = true; break;
                    case "restless": result.Restless = true; break;
                    default:
                        if (Ministry(id) is string faith)
                        {
                            if (result._ministries == null) result._ministries = new HashSet<string>();
                            result._ministries.Add(faith);
                        }
                        break;
                }
            }
            return result;
        }

        internal int RevoltIntent => -8 * Math.Sign(Fidelity);
        internal int NewClaim => 6 * Math.Sign(Ambition) + (Restless ? 3 : 0);
        internal int WarAlignment(FactionType type) => type == FactionType.Glory && WarLean > 0
            || type == FactionType.Liberty && WarLean < 0 ? 5 : 0;
        internal int CustomAlignment(FactionType type) => type == FactionType.Nobility && Custom > 0
            || type == FactionType.Liberty && Custom < 0 ? 3 : 0;
        internal int PunitiveSupport => Math.Sign(WarLean) * 5 + Math.Sign(Severity) * 4;
        internal int ExchangeSupport => (WarLean < 0 ? 5 : 0) - Math.Sign(Severity) * 4;
        internal int RoyalPeace => (WarLean < 0 ? 5 : 0) - Math.Sign(Severity) * 3;
        internal float DefianceThreshold => -.05f * Math.Sign(Severity);
        internal float Judgment(float chance) => chance <= 0 || chance >= 1 ? chance
            : Math.Max(0, Math.Min(1, chance + .04f * Math.Sign(Severity)));
        internal int SuccessionLoyalty => -10 * Math.Sign(Ambition);
        internal bool WouldContestRival(bool weakRival, bool kin, bool recognized) =>
            Ambition > 0 && weakRival && !kin && !recognized;
        internal const int FeudGrievanceThreshold = -30;
        internal int FeudDisposition(int relation, bool lostFamily) =>
            relation < FeudGrievanceThreshold || lostFamily ? Math.Sign(Retribution) : 0;
        internal float DepartureFactor => 1f + .10f * Math.Sign(Enterprise) + (Restless ? .05f : 0);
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

        internal int AppointmentMerit(PrivyCouncilOffice office, bool chaplain, string faith = null)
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
                    if (chaplain) merit += Observance == 3 || _ministries?.Contains(faith) == true ? 5 : Observance == 1 ? 3 : 0;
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
