$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$strategy = Get-Content -Raw (Join-Path $root 'Behaviors/StrategicMarriageBehavior.cs')
$scheduler = Get-Content -Raw (Join-Path $root 'Behaviors/StrategicMarriageScheduler.cs')
$helper = Get-Content -Raw (Join-Path $root 'Behaviors/BellumMarriageStrategyHelper.cs')
$evaluation = Get-Content -Raw (Join-Path $root 'Behaviors/BellumMarriageEvaluation.cs')
$outcome = Get-Content -Raw (Join-Path $root 'Behaviors/MarriageOutcome.cs')
$model = Get-Content -Raw (Join-Path $root 'BellumMarriageModel.cs')
$titles = Get-Content -Raw (Join-Path $root 'Behaviors/FeudalTitleBehavior.cs')
function Check([bool] $condition, [string] $label) {
    if (!$condition) { throw $label }
    Write-Output "PASS: $label"
}
Check ($strategy.Contains('DailyTickClanEvent') -and !$strategy.Contains('DailyTickHeroEvent')) 'One scheduled house search replaces per-man scheduling.'
Check ($strategy.Contains('BellumCivile_LastMarriageHouseEvaluationYear') -and $outcome.Contains('2166136261') -and !$strategy.Contains('GetHashCode()')) 'Year receipts persist and calendar offsets use a stable hash.'
Check (!$helper.Contains('(!hero.IsFemale || clan.Leader == hero)')) 'Women are eligible household participants without needing leadership.'
$health = Get-Content -Raw (Join-Path $root 'Behaviors/MarriageHouseHealth.cs')
Check ($health.Contains('spouse?.IsAlive != true') -and $health.Contains('MarriageAllianceBehavior.ChildrenHouse(mother, hero.IsFemale ? spouse : hero) != clan') -and $health.Contains('!blood && !HouseholdMembership.IsBloodRelative(hero.Spouse, head)')) 'Dynasty coverage requires a living couple with a blood parent whose children will belong to this house.'
Check (!$helper.Contains('_titleClaimCache') -and $scheduler.Contains('private BellumMarriageStrategyHelper.ScheduledMarriageMarket _marriageMarket;')) 'The scheduled market belongs to the campaign, not a static cache.'
Check ($evaluation.Contains('BothAccept') -and $evaluation.Contains('EvaluateHouse(first, second') -and $evaluation.Contains('EvaluateHouse(second, first')) 'Both sides independently evaluate the same outcome.'
Check (!$helper.Contains('MarriageScoreDynasticHeirPenalty') -and !$helper.Contains('MarriageScoreLowerTierRoyalMatchPenalty')) 'Blanket heir penalty and duplicate royal status penalty are absent.'
Check ($helper.Contains('if (!personalCarrier) continue;')) 'Unrelated clan members cannot convey someone else''s claim value.'
Check ($scheduler.Contains('CanSendPlayerOffer(), factions, _marriageMarket') -and $evaluation.Contains('!includePlayer && entry.Key == Clan.PlayerClan')) 'Unavailable player offers are excluded before searching for executable alternatives.'
$payments = Get-Content -Raw (Join-Path $root 'MarriagePayments.cs')
Check ($strategy.Contains('MarriageAction.Apply') -and $strategy.IndexOf('MarriageAction.Apply') -lt $strategy.IndexOf('if (!payment.Settled)') -and $strategy.IndexOf('if (!payment.Settled)') -lt $strategy.IndexOf('_yearlySummary.RecordCompletedMarriage(match)') -and $payments.Contains('Settled = IsWedding(_first, _second, _destination)') -and $payments.Contains('first.Spouse == second && second.Spouse == first')) 'Success follows execution and reciprocal marriage verification.'
Check (!$titles.Contains('IsRoyalHeiressMarriage') -and !$model.Contains('TryResolveDynasticMarriageClanOverride')) 'Retired heiress exceptions no longer alter birthrights or household placement.'
Check ($evaluation.Contains('PartitionSuccessionBehavior.OrderEstateHeirs') -and !$evaluation.Contains('BuildPlan(') -and !$evaluation.Contains('MarriageAction.Apply')) 'Read-only parental prospects reuse succession rules without allocating or transferring estates.'
Check ($evaluation.Contains('Dictionary<Hero, List<Hero>> _parentHeirs') -and $evaluation.Contains('Dictionary<Clan, HouseHealth> _health')) 'House health and parent forecasts are cached within each evaluation.'
Check (!$helper.Contains('FactionType.Royalists') -and $helper.Contains('GetFavoredBloc') -and $helper.Contains('RebellionIntentCalculator.Assess')) 'Court scoring follows current sponsorship and rebellious intent.'
Write-Output 'Source contracts only; campaign frequency, accepted offers and claim persistence require in-game tests.'
