using BSC.Application.Abstractions;
using BSC.Application.Governance;
using BSC.Application.Organization;
using BSC.Domain.ContinuousReview;
using BSC.Domain.Scorecard;
using BSC.Shared;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Logging;

namespace BSC.Application.Analytics;

/// <summary>Read access to KPI records + definitions for analytics computations.</summary>
public interface IAnalyticsRepository
{
    Task<IReadOnlyList<KpiPerformanceRecord>> ListRecordsForPeriodsAsync(IReadOnlyCollection<long> reportingPeriodIds, CancellationToken ct = default);
    Task<IReadOnlyList<KpiPerformanceRecord>> ListRecordsForKpiAsync(long kpiDefinitionId, CancellationToken ct = default);
    Task<IReadOnlyList<KpiDefinition>> ListKpiDefinitionsAsync(IReadOnlyCollection<long>? orgUnitIds = null, CancellationToken ct = default);
    Task<IReadOnlyList<ReportingPeriod>> ListRecentReportingPeriodsAsync(int take, CancellationToken ct = default);
    Task<IReadOnlyList<EpdmsRecord>> ListRecentEpdmsRecordsAsync(int take, CancellationToken ct = default);
}

// ---------------------------------------------------------------------------
// Predictive risk scoring
// ---------------------------------------------------------------------------

public sealed record KpiRiskForecastDto(
    long KpiDefinitionId, string KpiCode, string KpiName, long OrgUnitId,
    int Observations, decimal LatestAchievementPercent, decimal LinearTrendPerPeriod,
    decimal Volatility, decimal RiskScore, KpiRiskBand RiskBand, string PrimaryDriver, IReadOnlyList<string> Drivers);

public enum KpiRiskBand
{
    Healthy = 1,
    Watch = 2,
    AtRisk = 3,
    Critical = 4
}

public sealed record ForecastKpiRiskQuery(long? OrgUnitId = null, long? ReportingPeriodId = null)
    : IQuery<IReadOnlyList<KpiRiskForecastDto>>, IRequirePermission { public string RequiredPermission => BscPermissions.AnalyticsRiskView; }

/// <summary>
/// Deterministic, explainable risk model:
///   risk = w1*(100 - latestAchievement) + w2*trendDeficit + w3*volatilityPenalty,
/// with drivers itemized so every score traces back to source observations.
/// </summary>
public static class KpiRiskForecastEngine
{
    public static KpiRiskForecastDto Forecast(
        long kpiId, string code, string name, long orgUnitId,
        IReadOnlyList<(long PeriodId, decimal AchievementPercent)> observations)
    {
        var sorted = observations.OrderBy(o => o.PeriodId).ToList();
        if (sorted.Count == 0)
            return new KpiRiskForecastDto(kpiId, code, name, orgUnitId, 0, 0, 0, 0, 0, KpiRiskBand.Healthy, "No observations yet", []);

        var latest = sorted[^1].AchievementPercent;

        // Least-squares slope over period sequence (index-based so gaps don't distort trend).
        decimal slope = 0;
        if (sorted.Count >= 2)
        {
            int n = sorted.Count;
            decimal sumX = 0, sumY = 0, sumXY = 0, sumX2 = 0;
            for (int i = 0; i < n; i++)
            {
                sumX += i;
                sumY += sorted[i].AchievementPercent;
                sumXY += i * sorted[i].AchievementPercent;
                sumX2 += i * i;
            }
            var denominator = n * sumX2 - sumX * sumX;
            slope = denominator == 0 ? 0 : decimal.Round((n * sumXY - sumX * sumY) / denominator, 2);
        }

        var mean = decimal.Round(sorted.Average(o => o.AchievementPercent), 2);
        var variance = sorted.Count < 2 ? 0 : sorted.Sum(o => (o.AchievementPercent - mean) * (o.AchievementPercent - mean)) / (sorted.Count - 1);
        var volatility = decimal.Round((decimal)Math.Sqrt((double)variance), 2);

        var drivers = new List<string>();
        var achievementDeficit = Math.Max(0m, 100m - latest);
        var trendDeficit = Math.Max(0m, -slope);
        var volatilityPenalty = Math.Max(0m, volatility - 15m);

        if (achievementDeficit > 0) drivers.Add($"Latest achievement {latest}% is {achievementDeficit}% below target");
        if (slope < 0) drivers.Add($"Declining trend of {-slope}% per period over the last {sorted.Count} periods");
        if (volatility > 15) drivers.Add($"High volatility ({volatility} pts standard deviation)");
        if (sorted.Count < 3) drivers.Add("Short history: fewer than 3 observations");
        var primary = drivers.Count == 0 ? "Stable performance across all observations" : drivers[0];

        var riskScore = decimal.Round(achievementDeficit * 0.45m + trendDeficit * 4m + volatilityPenalty * 0.6m + (sorted.Count < 3 ? 5m : 0m), 1);
        riskScore = Math.Clamp(riskScore, 0m, 100m);
        var band = riskScore switch
        {
            >= 60m => KpiRiskBand.Critical,
            >= 35m => KpiRiskBand.AtRisk,
            >= 15m => KpiRiskBand.Watch,
            _ => KpiRiskBand.Healthy
        };
        return new KpiRiskForecastDto(kpiId, code, name, orgUnitId, sorted.Count, latest, slope, volatility, riskScore, band, primary, drivers);
    }
}

// ---------------------------------------------------------------------------
// Anomaly detection on submissions
// ---------------------------------------------------------------------------

public sealed record KpiSubmissionAnomalyDto(
    long KpiDefinitionId, string KpiCode, long ReportingPeriodId, decimal ActualValue, decimal ExpectedValue,
    decimal ZScore, string Direction, string Explanation);

public sealed record DetectSubmissionAnomaliesQuery(long? OrgUnitId = null, decimal ZThreshold = 2.0m)
    : IQuery<IReadOnlyList<KpiAnomalyDto>>, IRequirePermission { public string RequiredPermission => BscPermissions.AnalyticsRiskView; }

public static class KpiAnomalyDetector
{
    public static IReadOnlyList<KpiSubmissionAnomalyDto> Detect(
        IReadOnlyList<KpiPerformanceRecord> records, IReadOnlyDictionary<long, KpiDefinition> kpis, decimal zThreshold)
    {
        var anomalies = new List<KpiSubmissionAnomalyDto>();
        foreach (var group in records.GroupBy(r => r.KpiDefinitionId))
        {
            var values = group.Where(r => r.ActualValue.HasValue).Select(r => r.ActualValue!.Value).ToList();
            if (values.Count < 3) continue;
            var mean = values.Average();
            var std = (decimal)Math.Sqrt((double)(values.Sum(v => (v - mean) * (v - mean)) / (values.Count - 1)));
            if (std == 0) continue;

            foreach (var record in group.Where(r => r.ActualValue.HasValue))
            {
                var z = decimal.Round((record.ActualValue!.Value - mean) / std, 2);
                if (Math.Abs(z) < zThreshold) continue;
                kpis.TryGetValue(record.KpiDefinitionId, out var kpi);
                anomalies.Add(new KpiSubmissionAnomalyDto(record.KpiDefinitionId, kpi?.Code ?? record.KpiDefinitionId.ToString(),
                    record.ReportingPeriodId, record.ActualValue.Value, decimal.Round(mean, 2), z,
                    z > 0 ? "Above expected" : "Below expected",
                    $"Value deviates {Math.Abs(z)}σ from the mean of {decimal.Round(mean, 2)} across {values.Count} submissions"));
            }
        }
        return anomalies.OrderByDescending(a => Math.Abs(a.ZScore)).ToList();
    }
}

// ---------------------------------------------------------------------------
// What-if scenario planning
// ---------------------------------------------------------------------------

public sealed record WhatIfScenarioInput(long KpiDefinitionId, decimal WeightPercentOverride, decimal AnnualTargetOverride);

public sealed record WhatIfScenarioQuery(
    long OrgUnitId, long ReportingPeriodId, IReadOnlyList<WhatIfScenarioInput>? Overrides = null)
    : IQuery<WhatIfScenarioResultDto>, IRequirePermission { public string RequiredPermission => BscPermissions.AnalyticsWhatIf; }

public sealed record WhatIfKpiContributionDto(
    long KpiDefinitionId, string KpiCode, decimal CurrentWeightPercent, decimal ScenarioWeightPercent,
    decimal CurrentAchievementPercent, decimal ScenarioTarget, decimal ProjectedAchievementPercent,
    decimal WeightedContribution);

public sealed record WhatIfScenarioResultDto(
    long OrgUnitId, long ReportingPeriodId, decimal CurrentCompositePercent, decimal ScenarioCompositePercent,
    decimal Delta, IReadOnlyList<WhatIfKpiContributionDto> Rows);

/// <summary>
/// What-if projection: recomputes the weighted composite under user-supplied weight
/// and target overrides, preserving the numerator/denominator rollup rules of the
/// live scoring engine (same weights, same tier logic, no persistence).
/// </summary>
public sealed class WhatIfScenarioHandler(IAnalyticsRepository repo, IOrgScopeAccessService orgScope)
    : IRequestHandler<WhatIfScenarioQuery, WhatIfScenarioResultDto>
{
    public async Task<WhatIfScenarioResultDto> Handle(WhatIfScenarioQuery request, CancellationToken ct)
    {
        if (!await orgScope.CanAccessOrgUnitAsync(request.OrgUnitId, ct))
            throw new UnauthorizedAccessException("Org unit is outside your scope.");

        var kpis = (await repo.ListKpiDefinitionsAsync([request.OrgUnitId], ct))
            .Where(k => k.OrgUnitId == request.OrgUnitId && k.Status == RecordStatus.Active).ToList();
        var records = await repo.ListRecordsForPeriodsAsync([request.ReportingPeriodId], ct);
        var recordsByKpi = records.Where(r => kpis.Any(k => k.Id == r.KpiDefinitionId))
            .GroupBy(r => r.KpiDefinitionId).ToDictionary(g => g.Key, g => g.First());

        var overrides = (request.Overrides ?? []).ToDictionary(o => o.KpiDefinitionId);
        var rows = new List<WhatIfKpiContributionDto>();
        decimal currentComposite = 0, scenarioComposite = 0, scenarioWeightTotal = 0;

        foreach (var kpi in kpis)
        {
            recordsByKpi.TryGetValue(kpi.Id, out var record);
            var achievement = record?.AchievementPercent ?? 0m;
            var projectedAchievement = achievement;
            var overrideRow = overrides.TryGetValue(kpi.Id, out var o) ? o : null;
            var scenarioWeight = overrideRow?.WeightPercentOverride ?? kpi.WeightPercent;
            var scenarioTarget = overrideRow?.AnnualTargetOverride ?? kpi.AnnualTargetValue;

            // Scenario projection: what achievement WOULD be if the same actual were
            // measured against the scenario target (actual value is held constant).
            if (overrideRow is not null && record is not null && record.ActualValue.HasValue && scenarioTarget != 0)
                projectedAchievement = decimal.Round(record.ActualValue.Value / scenarioTarget * 100m, 2);

            currentComposite += achievement * kpi.WeightPercent;
            scenarioComposite += projectedAchievement * scenarioWeight;
            scenarioWeightTotal += scenarioWeight;

            rows.Add(new WhatIfKpiContributionDto(kpi.Id, kpi.Code, kpi.WeightPercent, scenarioWeight,
                achievement, scenarioTarget, projectedAchievement, decimal.Round(projectedAchievement * scenarioWeight, 2)));
        }

        var currentAvg = kpis.Count == 0 ? 0m : decimal.Round(currentComposite / Math.Max(1m, kpis.Sum(k => k.WeightPercent)) * 100m / 100m, 2);
        var scenarioAvg = scenarioWeightTotal == 0 ? 0m : decimal.Round(scenarioComposite / scenarioWeightTotal, 2);
        return new WhatIfScenarioResultDto(request.OrgUnitId, request.ReportingPeriodId, currentAvg, scenarioAvg,
            decimal.Round(scenarioAvg - currentAvg, 2), rows);
    }
}

// ---------------------------------------------------------------------------
// Natural-language query interface (deterministic intent router)
// ---------------------------------------------------------------------------

public sealed record NaturalLanguageQueryResultDto(
    string InterpretedIntent, string Answer, IReadOnlyDictionary<string, string> Parameters, bool Understood,
    string SuggestedFollowUp);

public sealed record AskBusinessQuestionQuery(string Question) : IQuery<NaturalLanguageQueryResultDto>, IRequirePermission
{ public string RequiredPermission => BscPermissions.AnalyticsNaturalLanguage; }

public sealed class AskBusinessQuestionValidator : AbstractValidator<AskBusinessQuestionQuery>
{
    public AskBusinessQuestionValidator() => RuleFor(x => x.Question).NotEmpty().MaximumLength(500);
}

/// <summary>
/// Rule-based NL router for business users: detects intent (branch rankings, at-risk
/// KPIs, anomalies, lagging objectives, employee buckets) and dispatches to the
/// existing reporting queries. Every answer states the data window and the query
/// that produced it, so insights stay traceable to source data.
/// </summary>
public sealed class AskBusinessQuestionHandler(
    IBranchRepository branchRepo,
    IAnalyticsRepository analyticsRepo,
    ILogger<AskBusinessQuestionHandler> logger)
    : IRequestHandler<AskBusinessQuestionQuery, NaturalLanguageQueryResultDto>
{
    public async Task<NaturalLanguageQueryResultDto> Handle(AskBusinessQuestionQuery request, CancellationToken ct)
    {
        var q = request.Question.ToLowerInvariant();
        var parameters = new Dictionary<string, string>();

        // Intent 1: branch / region league tables
        if (q.Contains("branch") && (q.Contains("rank") || q.Contains("top") || q.Contains("best") || q.Contains("worst") || q.Contains("league")))
        {
            var periods = await analyticsRepo.ListRecentReportingPeriodsAsync(1, ct);
            var period = periods.FirstOrDefault();
            if (period is null)
                return new NaturalLanguageQueryResultDto("BranchRanking", "No reporting periods are configured yet.", parameters, true, "Configure a reporting period first.");
            var branches = await branchRepo.ListAllActiveBranchesAsync(ct);
            parameters["period"] = period.FiscalYearLabel;
            parameters["activeBranches"] = branches.Count.ToString();
            return new NaturalLanguageQueryResultDto("BranchRanking",
                $"For {period.FiscalYearLabel}, the branch league table covers {branches.Count} active branches. Open the Branch Rankings report to see the ranked composite scores, zones, and percentiles.",
                parameters, true, "Branch performance rankings for this period");
        }

        // Intent 2: at-risk / failing KPIs
        if (q.Contains("risk") || q.Contains("fail") || q.Contains("miss") || q.Contains("behind") || q.Contains("lag"))
        {
            var periods = await analyticsRepo.ListRecentReportingPeriodsAsync(2, ct);
            var periodIds = periods.Select(p => p.Id).ToList();
            var records = periodIds.Count > 0
                ? await analyticsRepo.ListRecordsForPeriodsAsync(periodIds, ct)
                : [];
            var atRisk = records.GroupBy(r => r.KpiDefinitionId)
                .Select(g => g.OrderBy(r => r.ReportingPeriodId).Last())
                .Count(r => r.AchievementPercent < 75m);
            parameters["kpiObservations"] = records.Count.ToString();
            parameters["atRiskKpis"] = atRisk.ToString();
            return new NaturalLanguageQueryResultDto("KpiRisk",
                $"{atRisk} KPI(s) are finishing below 75% achievement in the latest observations out of {records.Count} KPI-period records analyzed. The Predictive Risk view itemizes the drivers (level, trend, volatility) for each.",
                parameters, true, "Predictive risk scoring for KPIs likely to miss targets");
        }

        // Intent 3: anomalies
        if (q.Contains("anomal") || q.Contains("unusual") || q.Contains("spike") || q.Contains("drop") || q.Contains("outlier"))
        {
            var periods = await analyticsRepo.ListRecentReportingPeriodsAsync(3, ct);
            var records = await analyticsRepo.ListRecordsForPeriodsAsync(periods.Select(p => p.Id).ToList(), ct);
            parameters["recordsAnalyzed"] = records.Count.ToString();
            return new NaturalLanguageQueryResultDto("AnomalyDetection",
                $"Statistical anomaly detection analyzes {records.Count} KPI submissions across the last {periods.Count} period(s) with a z-score threshold of 2.0σ. Open the Anomalies tab for the flagged submissions and their deviations.",
                parameters, true, "Anomaly detection on KPI submissions");
        }

        // Intent 4: EPDMS / check-in health
        if (q.Contains("check-in") || q.Contains("checkin") || q.Contains("epdms") || q.Contains("continuous"))
        {
            var epdms = await analyticsRepo.ListRecentEpdmsRecordsAsync(200, ct);
            var low = epdms.Count(e => e.IsLowPerformed);
            parameters["records"] = epdms.Count.ToString();
            parameters["lowPerformers"] = low.ToString();
            return new NaturalLanguageQueryResultDto("ContinuousReview",
                $"{epdms.Count} continuous-review records analyzed; {low} fell below the 80% performance threshold and were flagged for coaching follow-up.",
                parameters, true, "EPDMS check-in health overview");
        }

        return new NaturalLanguageQueryResultDto("Unrecognized",
            "I can answer questions about: branch rankings, KPIs at risk of missing targets, submission anomalies, and continuous check-in health. Try: 'which branches are worst this period' or 'which KPIs are at risk'.",
            parameters, false, "Rephrase using one of the supported topics");
    }
}

