using System;
using TaleWorlds.SaveSystem;

namespace BellumCivile
{
    // Zero is also how a pre-commission save represents an existing standing duty.
    internal enum CommissionStage { Standing, Preparing, Success, Limited, Setback, Legacy }
    internal enum CouncilAdvice { Ordinary, Endorse, Decline, Trial }

    public sealed partial class PrivyCouncilOfficeRecord
    {
        [SaveableField(26)] private int _commissionStage;
        [SaveableField(27)] private float _dueDay;
        [SaveableField(28)] private float _skill;
        [SaveableField(29)] private float _roll;
        [SaveableField(30)] private string _officer;
        [SaveableField(31)] private int _advice;
        [SaveableField(32)] private int _effort;
        [SaveableField(33)] private bool _petitionChecked;
        [SaveableField(34)] private float _pausedSince;
        [SaveableField(35)] private int _serial;
        [SaveableField(36)] private bool _taskChecked;

        internal CommissionStage Stage => (CommissionStage)_commissionStage;
        internal bool Preparing => Stage == CommissionStage.Preparing;
        internal static bool UsesCommissions(PrivyCouncilOffice office) =>
            office <= PrivyCouncilOffice.Spymaster || Chaplaincy.IsChaplain(office);
        internal bool Timed => UsesCommissions(_office) && !string.IsNullOrEmpty(_assignmentId)
            && !_assignmentId.EndsWith("_none", StringComparison.Ordinal);
        internal float DueDay => _dueDay;
        internal string Officer => _officer;
        internal int Serial => _serial;
        internal float Skill => _skill;
        internal int Effort => _effort;
        internal CouncilAdvice Advice => (CouncilAdvice)_advice;
        internal bool TaskChecked => _taskChecked;
        internal bool CheckPetition(float day) => Preparing && !_petitionChecked && day < _dueDay
            && day >= _dueDay - DaysToPrepare(_skill) / 2f;
        internal void MarkPetitionChecked() => _petitionChecked = true;
        internal void MarkTaskChecked() => _taskChecked = true;
        internal void Advise(CouncilAdvice advice) => _advice = (int)advice;
        internal void ReportTask(bool success) => _effort = success ? 1 : -1;
        internal static int DaysToPrepare(float skill) => 20 - (int)Math.Round(skill / 10f);
        internal static float TaskChance(float skill) => 0.10f + 0.005f * skill;

        internal float Remaining(float day) => Math.Max(0f, _dueDay - (_pausedSince > 0 ? _pausedSince : day));
        internal void PauseWork(float day, bool captive)
        {
            if (captive && _pausedSince <= 0f) _pausedSince = day;
            if (!captive && _pausedSince > 0f)
            {
                _dueDay += Math.Max(0f, day - _pausedSince);
                _pausedSince = 0f;
            }
        }

        private void ClearCommission()
        {
            _commissionStage = _advice = _effort = 0;
            _officer = null;
            _dueDay = _pausedSince = 0f;
            _petitionChecked = _taskChecked = false;
        }

        internal void BeginWork(string officer, float day, float competence, float roll, bool legacy = false)
        {
            ClearCommission();
            _serial++;
            _officer = officer;
            _skill = Clamp(competence, 0f, 100f);
            _roll = roll;
            _commissionStage = (int)(legacy ? CommissionStage.Legacy : CommissionStage.Preparing);
            _dueDay = day + (legacy ? 30 : DaysToPrepare(_skill));
        }

        // A single saved draw drives the whole undertaking, including any petition or intervention.
        internal float FullChance => FullChanceWithEffort(_effort);
        internal float FullChanceWithEffort(int effort) => Clamp((_skill + 15f * effort) / 100f, 0f, 1f);
        internal float FailureChance => _effort > 0 ? 0f : (1f - FullChance) * (1f - FullChance);
        internal void ResolveWork(float day)
        {
            if (!Preparing) return;
            _commissionStage = (int)(_roll < FullChance ? CommissionStage.Success
                : _roll < 1f - FailureChance ? CommissionStage.Limited : CommissionStage.Setback);
            _dueDay = day + 30f;
        }

        internal float Scope => Advice == CouncilAdvice.Endorse ? 1.25f :
            Advice == CouncilAdvice.Trial ? 0.5f : Advice == CouncilAdvice.Decline ? 0.75f : 1f;
        internal float Benefit => Preparing || Stage == CommissionStage.Setback ? 0f
            : Scope * (Stage == CommissionStage.Limited ? 0.5f : 1f);
        internal float Setback => Stage == CommissionStage.Setback ? Scope : 0f;
    }
}
