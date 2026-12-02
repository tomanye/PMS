using BSC.Application.Abstractions;
using BSC.Application.Eligibility;
using BSC.Domain.Evaluation;
using BSC.Domain.Scorecard;
using BSC.Shared;
using FluentValidation;
using MediatR;

namespace BSC.Application.KPI;

// --- DTOs for Recharts Dashboards & MVC ViewModels ---
public sealed record KpiTrendPointDto(
    string PeriodCode,
    string PeriodName,
    decimal TargetValue,
    decimal? ActualValue,
    decimal AchievementPercent,
    decimal Variance,
    decimal CumulativeActual,
    string Status);

public sealed record KpiPerformanceSummaryDto(
    long KpiId,
    string KpiCode,
    string KpiName,
    string ObjectiveTitle,
    string PerspectiveName,
    string OrgUnitName,
    OrgHierarchyLevel HierarchyLevel,
    string OwnerEmployeeId,
    string UnitOfMeasure,
    decimal BaselineValue,
    decimal TargetValue,
    decimal? ActualValue,
    decimal AchievementPercent,
    int RatingScore,
    decimal WeightPercent,
    decimal WeightedScore,
    string PerformanceStatus,
    string ApprovalStatus,
    string? EvidenceFilePath,
    DateTime? SubmittedAtUtc,
    string? ReviewerComments);

public sealed record KpiTrendDashboardDto(
    KpiPerformanceSummaryDto? SelectedKpi,
    IReadOnlyList<KpiTrendPointDto> TrendSeries);

public sealed record PerspectiveScoreDto(string Perspective, decimal AverageAchievement, int KpiCount, int ObjectiveCount);
public sealed record UnitComparisonDto(long OrgUnitId, string Code, string Name, OrgHierarchyLevel Level, decimal ScorePercent, int KpiCount, int PendingApprovals);

public sealed record OrganizationalDashboardDto(
    decimal OverallOrganizationalScore,
    decimal CascadingCompletenessPercent,
    int TotalObjectives,
    int TotalKpis,
    int AtRiskCount,
    IReadOnlyList<PerspectiveScoreDto> ByPerspective,
    IReadOnlyList<UnitComparisonDto> DirectorateComparisons,
    IReadOnlyList<UnitComparisonDto> DepartmentComparisons,
    IReadOnlyList<UnitComparisonDto> BranchComparisons,
    IReadOnlyList<UnitComparisonDto> TopPerformingUnits,
    IReadOnlyList<UnitComparisonDto> UnderperformingUnits);

public sealed record BranchDashboardDto(
    long BranchOrgUnitId,
    string BranchName,
    decimal BranchOverallScore,
    int PendingSubmissionsCount,
    IReadOnlyList<KpiPerformanceSummaryDto> BranchKpis,
    IReadOnlyList<KpiTrendPointDto> PeriodTrend,
    IReadOnlyList<string> PerformanceGaps);

public sealed record IndividualDashboardDto(
    string EmployeeId,
    string FullName,
    string JobTitle,
    decimal OverallAchievementPercent,
    decimal LatestEvaluationScoreOutOf5,
    IReadOnlyList<KpiPerformanceSummaryDto> AssignedKpis);

// --- Commands ---
public sealed record SubmitKpiActualCommand(
    long KpiDefinitionId,
    long ReportingPeriodId,
    decimal TargetValue,
    decimal? ActualValue,
    string? EvidenceFilePath,
    string? EvidenceNotes) : ICommand<long>, IRequirePermission
{
    public string RequiredPermission => BscPermissions.KpiTrackingCreate;
}

public sealed class SubmitKpiActualValidator : AbstractValidator<SubmitKpiActualCommand>
{
    public SubmitKpiActualValidator()
    {
        RuleFor(x => x.KpiDefinitionId).GreaterThan(0);
        RuleFor(x => x.ReportingPeriodId).GreaterThan(0);
        RuleFor(x => x.EvidenceNotes).MaximumLength(1000);
    }
}

public sealed class SubmitKpiActualHandler(
    IBscWriteRepository writeRepo,
    IBscEligibilityRepository eligibilityRepo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser,
    IOrgScopeAccessService orgScope,
    IRealtimeNotificationPublisher realtime,
    IBackgroundJobScheduler jobs) : IRequestHandler<SubmitKpiActualCommand, Result<long>>
{
    public async Task<Result<long>> Handle(SubmitKpiActualCommand request, CancellationToken ct)
    {
        var kpi = await writeRepo.FindKpiAsync(request.KpiDefinitionId, ct);
        if (kpi is null) return Result<long>.Failure($"KPI {request.KpiDefinitionId} was not found.");
        if (!await orgScope.CanAccessOrgUnitAsync(kpi.OrgUnitId, ct))
            return Result<long>.Failure("Access denied: KPI belongs to an organizational unit outside your assigned scope.");

        if (!string.IsNullOrWhiteSpace(kpi.OwnerEmployeeId))
        {
            var eligibility = await eligibilityRepo.FindByEmployeeAndPeriodAsync(kpi.OwnerEmployeeId, request.ReportingPeriodId, ct);
            if (eligibility is not null)
            {
                var guard = eligibility.EnsureEditableForScoring();
                if (guard.IsFailure) return Result<long>.Failure(guard.Error!);
            }
        }

        var created = KpiPerformanceRecord.SubmitActual(
            kpi,
            request.ReportingPeriodId,
            request.TargetValue,
            request.ActualValue,
            request.EvidenceFilePath,
            request.EvidenceNotes,
            currentUser.EmployeeId.Value);

        if (created.IsFailure) return Result<long>.Failure(created.Error!);

        await writeRepo.AddKpiRecordAsync(created.Value!, ct);
        await uow.SaveChangesAsync(ct);

        jobs.EnqueueScorecardAggregation(kpi.OrgUnitId, request.ReportingPeriodId);
        await realtime.PublishDashboardRefreshAsync($"org-{kpi.OrgUnitId}", new
        {
            eventType = "KpiSubmitted",
            kpiId = kpi.Id,
            orgUnitId = kpi.OrgUnitId,
            achievementPercent = created.Value!.AchievementPercent
        }, ct);

        return Result<long>.Success(created.Value!.Id);
    }
}

public sealed record ApproveKpiRecordCommand(long RecordId, bool Approve, string? Comments) : ICommand, IRequirePermission
{
    public string RequiredPermission => Approve ? BscPermissions.KpiTrackingApprove : BscPermissions.KpiTrackingReject;
}

public sealed class ApproveKpiRecordHandler(
    IBscWriteRepository writeRepo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser,
    IOrgScopeAccessService orgScope,
    IRealtimeNotificationPublisher realtime,
    IBackgroundJobScheduler jobs) : IRequestHandler<ApproveKpiRecordCommand, Result>
{
    public async Task<Result> Handle(ApproveKpiRecordCommand request, CancellationToken ct)
    {
        var record = await writeRepo.FindKpiRecordAsync(request.RecordId, ct);
        if (record is null) return Result.Failure("KPI performance record not found.");
        if (!await orgScope.CanAccessOrgUnitAsync(record.OrgUnitId, ct))
            return Result.Failure("Access denied: KPI record belongs to an organizational unit outside your scope.");

        var res = request.Approve
            ? record.Approve(currentUser.EmployeeId.Value, request.Comments)
            : record.Reject(currentUser.EmployeeId.Value, request.Comments ?? "Returned for revision.");

        if (res.IsFailure) return res;

        await uow.SaveChangesAsync(ct);
        jobs.EnqueueScorecardAggregation(record.OrgUnitId, record.ReportingPeriodId);
        await realtime.PublishDashboardRefreshAsync("enterprise", new
        {
            eventType = request.Approve ? "KpiApproved" : "KpiRejected",
            recordId = record.Id,
            kpiId = record.KpiDefinitionId
        }, ct);

        return Result.Success();
    }
}

// --- Queries powering the 5 Recharts Dashboards ---
public sealed record GetKpiTrendDashboardQuery(long KpiId) : IQuery<KpiTrendDashboardDto>, IRequireAnyPermission
{
    public IReadOnlyList<string> RequiredPermissions => [BscPermissions.DashboardView, BscPermissions.KpisRead];
}
public sealed record GetOrganizationalDashboardQuery(long? ReportingPeriodId, PerspectiveKind? Perspective) : IQuery<OrganizationalDashboardDto>, IRequireAnyPermission
{
    public IReadOnlyList<string> RequiredPermissions => [BscPermissions.DashboardView, BscPermissions.DashboardViewAll, BscPermissions.DashboardAdmin];
}
public sealed record GetBranchDashboardQuery(long BranchOrgUnitId, long? ReportingPeriodId) : IQuery<BranchDashboardDto>, IRequirePermission
{
    public string RequiredPermission => BscPermissions.DashboardView;
}
public sealed record GetIndividualDashboardQuery(string EmployeeId, long? ReportingPeriodId) : IQuery<IndividualDashboardDto>, IRequirePermission
{
    public string RequiredPermission => BscPermissions.DashboardView;
}

public sealed class KpiDashboardQueryHandlers(
    IBscReadRepository readRepo,
    IBscEligibilityRepository eligibilityRepo,
    IOrgScopeAccessService orgScope) :
    IRequestHandler<GetKpiTrendDashboardQuery, KpiTrendDashboardDto>,
    IRequestHandler<GetOrganizationalDashboardQuery, OrganizationalDashboardDto>,
    IRequestHandler<GetBranchDashboardQuery, BranchDashboardDto>,
    IRequestHandler<GetIndividualDashboardQuery, IndividualDashboardDto>
{
    public async Task<KpiTrendDashboardDto> Handle(GetKpiTrendDashboardQuery request, CancellationToken ct)
    {
        var allowed = await orgScope.GetAccessibleOrgUnitIdsAsync(ct);
        var kpis = (await readRepo.GetKpisAsync(null, null, ct))
            .Where(k => allowed is null || allowed.Contains(k.OrgUnitId))
            .ToList();
        var kpi = kpis.FirstOrDefault(k => k.Id == request.KpiId) ?? (request.KpiId <= 0 ? kpis.FirstOrDefault() : null);
        if (kpi is null) return new KpiTrendDashboardDto(null, []);

        var periods = (await readRepo.GetReportingPeriodsAsync(ct)).OrderBy(p => p.StartDate).ToList();
        var records = await readRepo.GetKpiRecordsAsync(kpi.Id, null, null, ct);
        var units = (await readRepo.GetOrgUnitsAsync(ct)).ToDictionary(u => u.Id);
        var objectives = (await readRepo.GetObjectivesAsync(null, null, ct)).ToDictionary(o => o.Id);

        decimal cumulative = 0;
        var trend = new List<KpiTrendPointDto>();
        foreach (var p in periods)
        {
            var rec = records.FirstOrDefault(r => r.ReportingPeriodId == p.Id);
            var actual = rec?.ActualValue;
            if (actual.HasValue) cumulative += actual.Value;
            trend.Add(new KpiTrendPointDto(
                p.Code,
                p.Name,
                rec?.TargetValue ?? kpi.AnnualTargetValue,
                actual,
                rec?.AchievementPercent ?? 0m,
                (actual ?? 0m) - (rec?.TargetValue ?? kpi.AnnualTargetValue),
                cumulative,
                (rec?.PerformanceStatus ?? KpiPerformanceStatus.NotStarted).ToString()));
        }

        var latest = records.OrderByDescending(r => r.SubmittedAtUtc).FirstOrDefault();
        var obj = objectives.GetValueOrDefault(kpi.ObjectiveId);
        var unit = units.GetValueOrDefault(kpi.OrgUnitId);

        var summary = new KpiPerformanceSummaryDto(
            kpi.Id,
            kpi.Code,
            kpi.Name,
            obj?.Title ?? "Unassigned Objective",
            obj?.Perspective.ToString() ?? "Financial",
            unit?.Name ?? "Enterprise",
            kpi.HierarchyLevel,
            kpi.OwnerEmployeeId ?? "00000000",
            kpi.UnitOfMeasure,
            kpi.BaselineValue,
            latest?.TargetValue ?? kpi.AnnualTargetValue,
            latest?.ActualValue,
            latest?.AchievementPercent ?? 0m,
            latest?.RatingScore ?? 1,
            kpi.WeightPercent,
            latest?.WeightedScore ?? 0m,
            (latest?.PerformanceStatus ?? KpiPerformanceStatus.NotStarted).ToString(),
            (latest?.ApprovalStatus ?? ApprovalStatus.Draft).ToString(),
            latest?.EvidenceFilePath,
            latest?.SubmittedAtUtc,
            latest?.ReviewerComments);

        return new KpiTrendDashboardDto(summary, trend);
    }

    public async Task<OrganizationalDashboardDto> Handle(GetOrganizationalDashboardQuery request, CancellationToken ct)
    {
        var allowed = await orgScope.GetAccessibleOrgUnitIdsAsync(ct);
        var units = (await readRepo.GetOrgUnitsAsync(ct))
            .Where(u => allowed is null || allowed.Contains(u.Id))
            .ToList();
        var objectives = (await readRepo.GetObjectivesAsync(null, request.Perspective, ct))
            .Where(o => allowed is null || allowed.Contains(o.OrgUnitId))
            .ToList();
        var links = await readRepo.GetCascadeLinksAsync(ct);
        var kpis = (await readRepo.GetKpisAsync(null, null, ct))
            .Where(k => allowed is null || allowed.Contains(k.OrgUnitId))
            .ToList();
        var rawRecords = (await readRepo.GetKpiRecordsAsync(null, request.ReportingPeriodId, null, ct))
            .Where(r => allowed is null || allowed.Contains(r.OrgUnitId))
            .ToList();
        var nonEligibleByPeriod = (await eligibilityRepo.ListAllActiveAsync(ct))
            .Where(e => e.EligibilityStatus == BscEligibilityStatus.NonEligible)
            .GroupBy(e => e.EvaluationPeriodId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.EmployeeId).ToHashSet(StringComparer.OrdinalIgnoreCase));

        var records = rawRecords
            .Where(r => string.IsNullOrWhiteSpace(r.OwnerEmployeeId) ||
                        !nonEligibleByPeriod.TryGetValue(r.ReportingPeriodId, out var excluded) ||
                        !excluded.Contains(r.OwnerEmployeeId))
            .ToList();

        var objMap = objectives.ToDictionary(o => o.Id);
        var filteredKpis = kpis
            .Where(k => objMap.ContainsKey(k.ObjectiveId))
            .Where(k => !request.ReportingPeriodId.HasValue ||
                        string.IsNullOrWhiteSpace(k.OwnerEmployeeId) ||
                        !nonEligibleByPeriod.TryGetValue(request.ReportingPeriodId.Value, out var excluded) ||
                        !excluded.Contains(k.OwnerEmployeeId))
            .ToList();

        decimal ScoreForKpi(KpiDefinition k) =>
            records.Where(r => r.KpiDefinitionId == k.Id)
                   .OrderByDescending(r => r.SubmittedAtUtc)
                   .Select(r => r.AchievementPercent)
                   .FirstOrDefault();

        var overall = filteredKpis.Count == 0 ? 0m : Math.Round(filteredKpis.Average(ScoreForKpi), 2);
        var linkedChildIds = links.Select(l => l.ChildObjectiveId).ToHashSet();
        var nonTopObjectives = objectives.Where(o => o.HierarchyLevel > OrgHierarchyLevel.CEO).ToList();
        var cascadingCompleteness = nonTopObjectives.Count == 0
            ? 100m
            : Math.Round((decimal)nonTopObjectives.Count(o => linkedChildIds.Contains(o.Id)) / nonTopObjectives.Count * 100m, 1);

        var byPerspective = Enum.GetValues<PerspectiveKind>().Select(p =>
        {
            var pObjs = objectives.Where(o => o.Perspective == p).Select(o => o.Id).ToHashSet();
            var pKpis = filteredKpis.Where(k => pObjs.Contains(k.ObjectiveId)).ToList();
            var avg = pKpis.Count == 0 ? 0m : Math.Round(pKpis.Average(ScoreForKpi), 2);
            return new PerspectiveScoreDto(p.ToString(), avg, pKpis.Count, pObjs.Count);
        }).ToList();

        List<UnitComparisonDto> BuildUnitComparisons(OrgHierarchyLevel level, bool branchesOnly = false) =>
            units.Where(u => branchesOnly ? u.IsBranch : u.HierarchyLevel == level)
                 .Select(u =>
                 {
                     var uKpis = filteredKpis.Where(k => k.OrgUnitId == u.Id).ToList();
                     var uScore = uKpis.Count == 0 ? 0m : Math.Round(uKpis.Average(ScoreForKpi), 2);
                     var pending = records.Count(r => r.OrgUnitId == u.Id && r.ApprovalStatus == ApprovalStatus.Submitted);
                     return new UnitComparisonDto(u.Id, u.Code, u.Name, u.HierarchyLevel, uScore, uKpis.Count, pending);
                 })
                 .OrderByDescending(x => x.ScorePercent)
                 .ToList();

        var allUnits = units.Select(u =>
        {
            var uKpis = filteredKpis.Where(k => k.OrgUnitId == u.Id).ToList();
            var uScore = uKpis.Count == 0 ? 0m : Math.Round(uKpis.Average(ScoreForKpi), 2);
            var pending = records.Count(r => r.OrgUnitId == u.Id && r.ApprovalStatus == ApprovalStatus.Submitted);
            return new UnitComparisonDto(u.Id, u.Code, u.Name, u.HierarchyLevel, uScore, uKpis.Count, pending);
        }).Where(u => u.KpiCount > 0).ToList();

        var atRiskCount = filteredKpis.Count(k => ScoreForKpi(k) < 80m);

        return new OrganizationalDashboardDto(
            overall,
            cascadingCompleteness,
            objectives.Count,
            filteredKpis.Count,
            atRiskCount,
            byPerspective,
            BuildUnitComparisons(OrgHierarchyLevel.Directorate),
            BuildUnitComparisons(OrgHierarchyLevel.Department),
            BuildUnitComparisons(OrgHierarchyLevel.Branch, branchesOnly: true),
            allUnits.OrderByDescending(u => u.ScorePercent).Take(5).ToList(),
            allUnits.OrderBy(u => u.ScorePercent).Take(5).ToList());
    }

    public async Task<BranchDashboardDto> Handle(GetBranchDashboardQuery request, CancellationToken ct)
    {
        var allowed = await orgScope.GetAccessibleOrgUnitIdsAsync(ct);
        var units = (await readRepo.GetOrgUnitsAsync(ct))
            .Where(u => allowed is null || allowed.Contains(u.Id))
            .ToList();
        var branch = units.FirstOrDefault(u => u.Id == request.BranchOrgUnitId)
            ?? (allowed is null ? units.FirstOrDefault(u => u.IsBranch) : units.FirstOrDefault());
        if (branch is null) return new BranchDashboardDto(0, "No Accessible Branch", 0m, 0, [], [], []);

        var kpis = await readRepo.GetKpisAsync(branch.Id, null, ct);
        var rawRecords = await readRepo.GetKpiRecordsAsync(null, request.ReportingPeriodId, branch.Id, ct);
        var nonEligibleByPeriod = (await eligibilityRepo.ListAllActiveAsync(ct))
            .Where(e => e.EligibilityStatus == BscEligibilityStatus.NonEligible)
            .GroupBy(e => e.EvaluationPeriodId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.EmployeeId).ToHashSet(StringComparer.OrdinalIgnoreCase));

        var records = rawRecords
            .Where(r => string.IsNullOrWhiteSpace(r.OwnerEmployeeId) ||
                        !nonEligibleByPeriod.TryGetValue(r.ReportingPeriodId, out var excluded) ||
                        !excluded.Contains(r.OwnerEmployeeId))
            .ToList();
        var periods = (await readRepo.GetReportingPeriodsAsync(ct)).OrderBy(p => p.StartDate).ToList();
        var objectives = (await readRepo.GetObjectivesAsync(null, null, ct)).ToDictionary(o => o.Id);

        var summaries = kpis.Select(k =>
        {
            var rec = records.Where(r => r.KpiDefinitionId == k.Id).OrderByDescending(r => r.SubmittedAtUtc).FirstOrDefault();
            var obj = objectives.GetValueOrDefault(k.ObjectiveId);
            return new KpiPerformanceSummaryDto(
                k.Id, k.Code, k.Name, obj?.Title ?? "", obj?.Perspective.ToString() ?? "",
                branch.Name, k.HierarchyLevel, k.OwnerEmployeeId ?? "", k.UnitOfMeasure,
                k.BaselineValue, rec?.TargetValue ?? k.AnnualTargetValue, rec?.ActualValue,
                rec?.AchievementPercent ?? 0m, rec?.RatingScore ?? 1, k.WeightPercent, rec?.WeightedScore ?? 0m,
                (rec?.PerformanceStatus ?? KpiPerformanceStatus.NotStarted).ToString(),
                (rec?.ApprovalStatus ?? ApprovalStatus.Draft).ToString(),
                rec?.EvidenceFilePath, rec?.SubmittedAtUtc, rec?.ReviewerComments);
        }).ToList();

        var overall = summaries.Count == 0 ? 0m : Math.Round(summaries.Average(s => s.AchievementPercent), 2);
        var pendingCount = records.Count(r => r.ApprovalStatus == ApprovalStatus.Submitted);
        var gaps = summaries.Where(s => s.AchievementPercent < 80m).Select(s => $"{s.KpiCode}: {s.KpiName} ({s.AchievementPercent}%)").ToList();

        var trend = periods.Select(p =>
        {
            var pRecs = records.Where(r => r.ReportingPeriodId == p.Id).ToList();
            var avgAch = pRecs.Count == 0 ? 0m : Math.Round(pRecs.Average(r => r.AchievementPercent), 2);
            return new KpiTrendPointDto(p.Code, p.Name, 100m, avgAch, avgAch, avgAch - 100m, avgAch, avgAch >= 80m ? "OnTrack" : "AtRisk");
        }).ToList();

        return new BranchDashboardDto(branch.Id, branch.Name, overall, pendingCount, summaries, trend, gaps);
    }

    public async Task<IndividualDashboardDto> Handle(GetIndividualDashboardQuery request, CancellationToken ct)
    {
        var employees = await readRepo.GetEmployeesAsync(ct);
        var emp = employees.FirstOrDefault(e => e.EmployeeId == request.EmployeeId);
        var kpis = (await readRepo.GetKpisAsync(null, null, ct)).Where(k => k.OwnerEmployeeId == request.EmployeeId).ToList();
        var records = await readRepo.GetKpiRecordsAsync(null, request.ReportingPeriodId, null, ct);
        var evals = await readRepo.GetEvaluationsAsync(request.EmployeeId, request.ReportingPeriodId, ct);
        var objectives = (await readRepo.GetObjectivesAsync(null, null, ct)).ToDictionary(o => o.Id);
        var units = (await readRepo.GetOrgUnitsAsync(ct)).ToDictionary(u => u.Id);

        var summaries = kpis.Select(k =>
        {
            var rec = records.Where(r => r.KpiDefinitionId == k.Id).OrderByDescending(r => r.SubmittedAtUtc).FirstOrDefault();
            var obj = objectives.GetValueOrDefault(k.ObjectiveId);
            return new KpiPerformanceSummaryDto(
                k.Id, k.Code, k.Name, obj?.Title ?? "", obj?.Perspective.ToString() ?? "",
                units.GetValueOrDefault(k.OrgUnitId)?.Name ?? "", k.HierarchyLevel, k.OwnerEmployeeId ?? "",
                k.UnitOfMeasure, k.BaselineValue, rec?.TargetValue ?? k.AnnualTargetValue, rec?.ActualValue,
                rec?.AchievementPercent ?? 0m, rec?.RatingScore ?? 1, k.WeightPercent, rec?.WeightedScore ?? 0m,
                (rec?.PerformanceStatus ?? KpiPerformanceStatus.NotStarted).ToString(),
                (rec?.ApprovalStatus ?? ApprovalStatus.Draft).ToString(),
                rec?.EvidenceFilePath, rec?.SubmittedAtUtc, rec?.ReviewerComments);
        }).ToList();

        var avgAch = summaries.Count == 0 ? 0m : Math.Round(summaries.Average(s => s.AchievementPercent), 2);
        var evalScore = evals.OrderByDescending(e => e.ApprovedAtUtc).Select(e => e.FinalScoreOutOf5).FirstOrDefault();

        return new IndividualDashboardDto(
            request.EmployeeId,
            emp?.FullName ?? request.EmployeeId,
            emp?.JobTitle ?? "Specialist",
            avgAch,
            evalScore,
            summaries);
    }
}
