using System;

namespace BellumCivile
{
    internal enum ClientMotionMotive
    {
        None, Allegiance, OpenDefiance, LawfulAuthority, DoubtfulAuthority, SharedCustoms,
        RulerTrust, Resistance, NewRivals, MilitaryThreat, OtherFronts, CourtFaction, Friendship, Enmity, Marriage,
        ExchangeFamily, ExchangeFriend, ExchangeCaptor, ExchangePeace, ExchangeFront, ExchangeMercy, Punishment
    }

    internal struct CourtClientMotionOpinion
    {
        private float _total, _strongestFor, _strongestAgainst;
        private ClientMotionMotive _reasonFor, _reasonAgainst;
        internal float Support => Math.Max(0f, Math.Min(100f, _total));
        internal int Stance => Math.Abs(_total - 50f) < .01f ? 0 : _total > 50f ? 1 : -1;
        internal ClientMotionMotive Reason => Stance > 0 ? _reasonFor : Stance < 0 ? _reasonAgainst : ClientMotionMotive.None;

        internal CourtClientMotionOpinion(float total) : this() { _total = total; }

        internal void Add(float weight, ClientMotionMotive reason)
        {
            _total += weight;
            if (weight > _strongestFor) { _strongestFor = weight; _reasonFor = reason; }
            if (weight < _strongestAgainst) { _strongestAgainst = weight; _reasonAgainst = reason; }
        }

        internal void AddVoterWeights(bool integration, FactionType? faction, int relation, bool marriage)
        {
            Add(CourtClientMotionRules.FactionLean(integration, faction), ClientMotionMotive.CourtFaction);
            float tie = Math.Max(-15f, Math.Min(15f, relation * .15f));
            Add(integration ? tie : -tie, relation < 0 ? ClientMotionMotive.Enmity : ClientMotionMotive.Friendship);
            if (marriage) Add(integration ? 6f : -12f, ClientMotionMotive.Marriage);
        }

        internal static CourtClientMotionOpinion Shared(bool integration, bool lawful, bool sameCulture, int trust,
            float desire, float fiefRatio, float strengthRatio, int fronts)
        {
            var score = new CourtClientMotionOpinion(50f);
            if (integration)
            {
                score.Add(16f, ClientMotionMotive.Allegiance);
                score.Add(lawful ? 8f : 0f, ClientMotionMotive.LawfulAuthority);
                score.Add(sameCulture ? 5f : 0f, ClientMotionMotive.SharedCustoms);
                score.Add((trust - 60) * .2f, ClientMotionMotive.RulerTrust);
                score.Add(-desire * .24f, ClientMotionMotive.Resistance);
                score.Add(-Math.Min(16f, 16f * fiefRatio), ClientMotionMotive.NewRivals);
            }
            else
            {
                score.Add(2f + (desire - 75) * .35f, ClientMotionMotive.OpenDefiance);
                score.Add(lawful ? 6f : -6f, lawful ? ClientMotionMotive.LawfulAuthority : ClientMotionMotive.DoubtfulAuthority);
                score.Add(Math.Min(12f, 16f * strengthRatio), ClientMotionMotive.MilitaryThreat);
                score.Add(-14f * fronts, ClientMotionMotive.OtherFronts);
            }
            return score;
        }

        // The shared score is frozen on the ballot before per-voter adjustments and final clamping.
        internal float SharedSupport => _total;
    }
}
