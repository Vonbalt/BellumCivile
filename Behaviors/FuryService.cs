using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.SaveSystem;
using C = BellumCivile.BellumCivileConstants;

namespace BellumCivile.Behaviors
{
    internal sealed class FuryService
    {
        internal const int Period = 15;
        [SaveableField(1)] internal Clan House;
        [SaveableField(2)] internal Kingdom Realm;
        [SaveableField(3)] internal int ReviewDay;
        [SaveableField(4)] internal int IdleDays;
        [SaveableField(5)] internal int Best;
        [SaveableField(6)] internal bool Warned;
        [SaveableField(7)] internal int RecoverUntil;
        [SaveableField(8)] internal bool ForeignBattle;
        [SaveableField(9)] internal int LastDay;
        [SaveableField(10)] internal int ServiceDay;

        internal static int BattleCredit(bool won, bool captured, int enemies) =>
            won && (captured || MarshalCampaignBehavior.MajorEngagement(enemies)) ? 3 : 2;

        internal static float Severity(int calculating, int mercy, bool multiple)
        {
            float value = 1f;
            if (calculating < 0) value += C.KingsFuryHotheadAdd;
            if (calculating > 0) value -= C.KingsFuryCalcReduce;
            if (mercy < 0) value += C.KingsFuryCruelAdd;
            if (mercy > 0) value -= C.KingsFuryMercifulReduce;
            if (multiple) value += C.KingsFuryMultiRebellionAdd;
            return Math.Max(C.KingsFuryParanoiaMin, Math.Min(C.KingsFuryParanoiaMax, value));
        }

        internal static int Limit(int change, int existing) => change > 0
            ? Math.Min(change, Math.Max(0, 30 - existing))
            : Math.Max(change, Math.Min(0, -50 - existing));

        internal void Credit(int points, int day)
        {
            ServiceDay = day;
            Best = Math.Max(Best, points);
            IdleDays = 0;
            Warned = false;
        }

        internal bool Persistent(float mood) => IdleDays >=
            (mood > C.MoodThresholdHappy ? 4 : mood < C.MoodThresholdUnhappy ? 2 : 3) * Period;

        internal int Review(int day, float mood, float severity, bool paused, bool assigned,
            out bool warning)
        {
            warning = false;
            if (day <= LastDay) return 0;
            LastDay = day;
            bool unhappy = mood < C.MoodThresholdUnhappy;
            bool idle = !paused && !assigned && day > RecoverUntil && !ForeignBattle && day > ServiceDay;
            ForeignBattle = false;
            if (assigned) Best = 0;
            if (idle)
            {
                IdleDays++;
                if (!Warned && Best == 0 && IdleDays >= (unhappy ? 7 : Period))
                    warning = Warned = true;
            }

            if (day < ReviewDay) return 0;
            ReviewDay = day + Period;
            int points = Best;
            Best = 0;
            if (points > 0) return points == 1 && severity >= 1.5f ? 0 : points;
            if (!idle || warning || IdleDays < (unhappy ? Period : 2 * Period)) return 0;
            float penalty = Persistent(mood) ? C.KingsFuryTraitorBase : C.KingsFuryNeutralBase;
            return (int)Math.Round(-penalty * severity, MidpointRounding.AwayFromZero);
        }
    }
}
