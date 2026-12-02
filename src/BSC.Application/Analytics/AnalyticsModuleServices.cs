using BSC.Application.Abstractions;
using BSC.Application.Eligibility;
using BSC.Domain.Evaluation;
using BSC.Shared;
using MediatR;

namespace BSC.Application.Analytics;

public sealed record Distribution207010Dto(
    decimal EnterpriseAverageScoreOutOf5,
    int TotalEvaluated,
    int Top20Count,
    int Middle70Count,
    int Bottom10Count);

public sealed record Dashboard207010SnapshotDto(
    string ScopeLabel,
    int ScopedEmployeeCount,
    Distribution207010Dto Distribution207010);

public interface IAnalyticsExcelExporter
{
    byte[] Export207010Workbook(Dashboard207010SnapshotDto snapshot);
    byte[] Export207010Csv(Dashboard207010SnapshotDto snapshot);
}

public sealed record Get207010DashboardQuery(
    OrgHierarchyLevel? Level = null,
    string? CostCenter = null,
    long? ReportingPeriodId = null,
    bool IncludeNonEligibleAudit = false)
    : IQuery<Dashboard207010SnapshotDto>;

public sealed class Get207010DashboardHandler(
    IBscReadRepository readRepo,
    IBscEligibilityRepository eligibilityRepo,
    ICurrentUserContext currentUser) : IRequestHandler<Get207010DashboardQuery, Dashboard207010SnapshotDto>
{
    public async Task<Dashboard207010SnapshotDto> Handle(Get207010DashboardQuery request, CancellationToken ct)
    {
        var employees = await readRepo.GetEmployeesAsync(ct);
        var evals = await readRepo.GetEvaluationsAsync(null, request.ReportingPeriodId, ct);
        var eligibilities = await eligibilityRepo.ListAllActiveAsync(ct);

        var nonEligibleSet = eligibilities
            .Where(e => e.EligibilityStatus == BscEligibilityStatus.NonEligible)
            .Select(e => (e.EmployeeId, e.EvaluationPeriodId))
            .ToHashSet();

        var scopedEmps = employees.Where(e =>
            (currentUser.HasUnrestrictedEnterpriseScope || e.CostCenter.StartsWith(currentUser.CostCenterPrefix3, StringComparison.OrdinalIgnoreCase)) &&
            (!request.Level.HasValue || e.HierarchyLevel == request.Level.Value) &&
            (string.IsNullOrWhiteSpace(request.CostCenter) || e.CostCenter.Equals(request.CostCenter, StringComparison.OrdinalIgnoreCase)) &&
            (request.IncludeNonEligibleAudit || !request.ReportingPeriodId.HasValue || !nonEligibleSet.Contains((e.EmployeeId, request.ReportingPeriodId.Value))))
            .ToList();

        var empSet = scopedEmps.Select(e => e.EmployeeId).ToHashSet();
        var scopedEvals = evals
            .Where(ev => empSet.Contains(ev.EmployeeId))
            .Where(ev => request.IncludeNonEligibleAudit || !nonEligibleSet.Contains((ev.EmployeeId, ev.ReportingPeriodId)))
            .ToList();

        decimal avg = 0m;
        if (scopedEvals.Count > 0)
        {
            var totalWeight = scopedEvals.Sum(x => x.ProratedWeightFactor > 0m ? x.ProratedWeightFactor : 1.0000m);
            avg = totalWeight <= 0m
                ? Math.Round(scopedEvals.Average(x => x.FinalScoreOutOf5), 2)
                : Math.Round(scopedEvals.Sum(x => x.FinalScoreOutOf5 * (x.ProratedWeightFactor > 0m ? x.ProratedWeightFactor : 1.0000m)) / totalWeight, 2);
        }

        var dist = new Distribution207010Dto(
            avg,
            scopedEvals.Count,
            scopedEvals.Count(x => x.Bucket207010 == PerformanceBucket207010.Top20),
            scopedEvals.Count(x => x.Bucket207010 == PerformanceBucket207010.Middle70),
            scopedEvals.Count(x => x.Bucket207010 == PerformanceBucket207010.Bottom10));

        var label = currentUser.HasUnrestrictedEnterpriseScope
            ? "Enterprise Unrestricted"
            : $"Divisional Scope: {currentUser.CostCenterPrefix3}*";

        return new Dashboard207010SnapshotDto(label, scopedEmps.Count, dist);
    }
}
