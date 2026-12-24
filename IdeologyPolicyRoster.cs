using System.Collections.Generic;
using TaleWorlds.CampaignSystem;

namespace BellumCivile
{
    public static class IdeologyPolicyRoster
    {
        public static List<string> GetSupportedPolicies(FactionType type) => IdeologyPolicyAgendaConfig.Instance.GetSupportedPolicies(type);
        internal static List<string> GetDefaultSupportedPolicies(FactionType type) => GetSupportedPolicies(type);
        public static CourtPolicyStance GetStance(FactionType type, PolicyObject policy) =>
            IdeologyPolicyAgendaConfig.Instance.GetStance(type, policy?.StringId);
        // Stable interests above feed mood; current political consent must never feed it back.
        public static CourtPolicyStance GetEffectiveStance(FactionObject faction, PolicyObject policy) =>
            faction == null ? CourtPolicyStance.Neutral : GetEffectiveStance(faction.Type, policy, faction.Mood);
        public static CourtPolicyStance GetEffectiveStance(FactionType type, PolicyObject policy, float mood) =>
            CourtPolicyStanceRules.Resolve(type, policy?.StringId, mood);
        public static bool DoesFactionSupportPolicy(FactionType type, PolicyObject policy) => GetStance(type, policy) == CourtPolicyStance.Support;
        public static bool DoesFactionOpposePolicy(FactionType type, PolicyObject policy) => GetStance(type, policy) == CourtPolicyStance.Oppose;
        public static bool IsCrownPolicy(PolicyObject policy) => IdeologyPolicyAgendaConfig.Instance.IsCrownPolicy(policy?.StringId);

        internal const int TraditionRoyalLawGain = 5;
        internal const int TraditionRoyalLawCap = 20;

        internal static (int Support, int Opposition, int Crown) GetMoodEffects(FactionType type, IList<PolicyObject> policies)
        {
            var config = IdeologyPolicyAgendaConfig.Instance;
            int support = 0, opposition = 0, crown = 0;
            for (int i = 0; i < policies.Count; i++)
            {
                var id = policies[i]?.StringId;
                var interest = config.GetStance(type, id);
                bool royal = config.IsCrownPolicy(id);
                if (royal && type != FactionType.Tradition) crown -= 5;
                if (interest == CourtPolicyStance.Oppose) opposition -= 10;
                if (interest != CourtPolicyStance.Support) continue;

                // Tradition's royal laws share a single capped bonus instead of also earning +10 each.
                if (royal && type == FactionType.Tradition)
                    crown = System.Math.Min(TraditionRoyalLawCap, crown + TraditionRoyalLawGain);
                else
                    support += 10;
            }
            return (support, opposition, crown);
        }
    }
}
