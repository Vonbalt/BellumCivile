using System;
using C = BellumCivile.BellumCivileConstants;

namespace BellumCivile
{
    // Keep these scores in their native units. A trait level is not a universal percentage.
    internal static class PoliticalPersonality
    {
        private static float Step(int level, float small, float large) =>
            level <= -2 ? -large : level == -1 ? -small : level >= 2 ? large : level == 1 ? small : 0f;

        internal static (float Execution, float Confiscation) Tribunal(int mercy, int generosity,
            float executionBase, float confiscationBase)
        {
            float execution = executionBase - Step(mercy, C.PostWarExecutionMercyStep1, C.PostWarExecutionMercyStep2);
            float confiscation = confiscationBase - Step(generosity, C.PostWarConfiscationGenerosityStep1,
                C.PostWarConfiscationGenerosityStep2);
            return (Math.Max(0f, Math.Min(1f, execution)), Math.Max(0f, Math.Min(1f, confiscation)));
        }

        internal static (double Honor, double Mercy, double Cap) Succession(int honor, int mercy, int ambition = 0)
        {
            double h = Math.Max(-2, Math.Min(2, honor)) * 10;
            double m = Math.Max(-2, Math.Min(2, mercy)) * 5;
            double total = h + m + ambition;
            return (h, m, Math.Max(-25, Math.Min(25, total)) - total);
        }

        internal static float RevoltThreshold(int calculating, int valor) =>
            Math.Max(C.TraitThresholdFloor, C.RebellionPowerThresholdBase
                + Step(calculating, C.TraitThresholdAdjSmall, C.TraitThresholdAdjLarge)
                - Step(valor, C.TraitThresholdAdjSmall, C.TraitThresholdAdjLarge));

        internal static double Lobbying(double initial, int honor, int mercy, int generosity, int calculating) =>
            initial - honor * (honor > 0 ? C.FiefBribeHonorPenalty : C.FiefBribeDishonorBonus)
                - mercy * (mercy > 0 ? C.FiefBribeMercyPenalty : C.FiefBribeCrueltyBonus)
                - generosity * (generosity > 0 ? C.FiefBribeGenerosityPenalty : C.FiefBribeGreedBonus)
                + calculating * (calculating > 0 ? C.FiefBribeCalculatingBonus : C.FiefBribeHotheadPenalty);

        internal static double BribeFactor(double relation, int honor, int generosity) =>
            Math.Max(.25, Math.Min(2, 1 - Math.Max(-100, Math.Min(100, relation)) * .003
                + honor * .25 - generosity * .1));
    }
}
