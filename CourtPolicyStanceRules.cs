namespace BellumCivile
{
    internal static class CourtPolicyStanceRules
    {
        internal static int OpposeThrough(FactionType type) => type == FactionType.Tradition ? -20 : 20;
        internal static int SupportFrom(FactionType type) => type == FactionType.Tradition ? 0 : 60;

        internal static CourtPolicyStance Resolve(FactionType type, string policyId, float mood)
        {
            var config = IdeologyPolicyAgendaConfig.Instance;
            return config.IsCrownPolicy(policyId) ? ResolveCrown(type, mood) : config.GetStance(type, policyId);
        }

        internal static CourtPolicyStance ResolveCrown(FactionType type, float mood)
        {
            if (mood >= SupportFrom(type)) return CourtPolicyStance.Support;
            if (mood > OpposeThrough(type)) return CourtPolicyStance.Neutral;
            return CourtPolicyStance.Oppose;
        }

        internal static bool LostMandate(bool captured, CourtPolicyStance initial, CourtPolicyStance current, bool repeal)
        {
            var required = repeal ? CourtPolicyStance.Oppose : CourtPolicyStance.Support;
            return captured && initial == required && current != required;
        }
    }
}
