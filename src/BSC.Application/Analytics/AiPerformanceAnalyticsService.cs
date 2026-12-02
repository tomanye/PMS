using BSC.Application.Abstractions;
using MediatR;

namespace BSC.Application.Analytics;

public sealed record KpiAnomalyDto(long KpiId, string KpiCode, string KpiName, decimal LatestAchievement, decimal HistoricalMean, decimal ZScore, string Severity);
public sealed record KpiForecastDto(long KpiId, string KpiCode, string KpiName, decimal CurrentAchievement, decimal ProjectedNextPeriodAchievement, string TrendDirection);

public sealed record AiPerformanceInsightsDto(
    string AnalysisProvider,
    string ExecutiveSummary,
    IReadOnlyList<KpiAnomalyDto> Anomalies,
    IReadOnlyList<KpiForecastDto> Forecasts,
    IReadOnlyList<string> RecommendedActions);

public interface IAiPerformanceAdvisor
{
    Task<AiPerformanceInsightsDto> AnalyzeAsync(
        string? executiveContext,
        IReadOnlyList<KpiAnomalyDto> detectedAnomalies,
        IReadOnlyList<KpiForecastDto> forecasts,
        CancellationToken ct = default);
}

public sealed record GetAiPerformanceInsightsQuery(long? OrgUnitId = null) : IQuery<AiPerformanceInsightsDto>;

public sealed class GetAiPerformanceInsightsHandler(
    IBscReadRepository readRepo,
    IAiPerformanceAdvisor advisor) : IRequestHandler<GetAiPerformanceInsightsQuery, AiPerformanceInsightsDto>
{
    public async Task<AiPerformanceInsightsDto> Handle(GetAiPerformanceInsightsQuery request, CancellationToken ct)
    {
        var kpis = await readRepo.GetKpisAsync(request.OrgUnitId, null, ct);
        var records = await readRepo.GetKpiRecordsAsync(null, null, request.OrgUnitId, ct);
        var periods = (await readRepo.GetReportingPeriodsAsync(ct)).OrderBy(p => p.StartDate).ToDictionary(p => p.Id);

        var anomalies = new List<KpiAnomalyDto>();
        var forecasts = new List<KpiForecastDto>();

        foreach (var kpi in kpis)
        {
            var series = records
                .Where(r => r.KpiDefinitionId == kpi.Id)
                .OrderBy(r => periods.TryGetValue(r.ReportingPeriodId, out var p) ? p.StartDate : DateOnly.MinValue)
                .Select(r => (double)r.AchievementPercent)
                .ToList();

            if (series.Count == 0) continue;

            var latest = series[^1];
            var mean = series.Average();
            var variance = series.Sum(v => Math.Pow(v - mean, 2)) / series.Count;
            var stdDev = Math.Sqrt(variance);
            var zScore = stdDev > 0.001 ? (latest - mean) / stdDev : 0;

            if (Math.Abs(zScore) >= 1.5 || latest < 60)
            {
                var sev = latest < 60 || zScore <= -2.0 ? "High" : "Medium";
                anomalies.Add(new KpiAnomalyDto(kpi.Id, kpi.Code, kpi.Name, (decimal)Math.Round(latest, 2), (decimal)Math.Round(mean, 2), (decimal)Math.Round(zScore, 2), sev));
            }

            // Simple least-squares linear projection for next reporting period
            double slope = 0;
            if (series.Count >= 2)
            {
                var n = series.Count;
                var xMean = (n - 1) / 2.0;
                double num = 0, den = 0;
                for (int i = 0; i < n; i++)
                {
                    num += (i - xMean) * (series[i] - mean);
                    den += Math.Pow(i - xMean, 2);
                }
                slope = den > 0 ? num / den : 0;
            }
            var nextProj = Math.Clamp(latest + slope, 0, 150);
            var dir = slope > 1.5 ? "Improving" : slope < -1.5 ? "Declining" : "Stable";
            forecasts.Add(new KpiForecastDto(kpi.Id, kpi.Code, kpi.Name, (decimal)Math.Round(latest, 2), (decimal)Math.Round(nextProj, 2), dir));
        }

        return await advisor.AnalyzeAsync($"OrgUnit={request.OrgUnitId?.ToString() ?? "Enterprise"}, KPIs={kpis.Count}", anomalies, forecasts, ct);
    }
}
