using BSC.Application.Abstractions;
using BSC.Application.Eligibility;
using BSC.Domain.Analytics;
using BSC.Domain.Evaluation;
using BSC.Shared;
using MediatR;

namespace BSC.Application.Analytics;

public sealed record ReportRowDto(
    string Category,
    string Code,
    string Title,
    string OrgUnitName,
    string Owner,
    decimal Target,
    decimal Actual,
    decimal AchievementPercent,
    string Status);

public sealed record GeneratedReportDto(
    ReportType ReportType,
    string Title,
    string ScopeLabel,
    DateTime GeneratedAtUtc,
    IReadOnlyList<ReportRowDto> Rows,
    decimal SummaryAveragePercent);

public interface IEnterpriseReportingRepository
{
    Task<IReadOnlyList<ReportTemplate>> ListTemplatesAsync(string ownerEmployeeId, CancellationToken ct = default);
    Task<ReportTemplate?> FindTemplateAsync(long id, CancellationToken ct = default);
    Task AddTemplateAsync(ReportTemplate template, CancellationToken ct = default);
    Task<IReadOnlyList<ScheduledReportSubscription>> ListSchedulesAsync(CancellationToken ct = default);
    Task AddScheduleAsync(ScheduledReportSubscription sub, CancellationToken ct = default);
}

public interface IReportExportEngine
{
    (byte[] Content, string ContentType, string FileExtension) ExportReport(GeneratedReportDto report, ExportFormat format);
}

public sealed record BuildReportQuery(
    ReportType ReportType,
    long? OrgUnitId = null,
    PerspectiveKind? Perspective = null,
    long? ObjectiveId = null,
    long? KpiId = null,
    long? ReportingPeriodId = null,
    string GroupByField = "Perspective",
    bool IncludeNonEligibleAudit = false) : IQuery<GeneratedReportDto>;

public sealed record SaveReportTemplateCommand(
    string Name,
    ReportType ReportType,
    long? OrgUnitId,
    PerspectiveKind? Perspective,
    long? ObjectiveId,
    long? KpiId,
    long? ReportingPeriodId,
    string GroupByField,
    string AggregationMode,
    bool IsShared) : ICommand<long>;

public sealed record ScheduleReportDistributionCommand(
    long ReportTemplateId,
    string CronExpression,
    ExportFormat ExportFormat,
    string RecipientEmailsCsv) : ICommand<long>;

public sealed class EnterpriseReportingHandlers(
    IBscReadRepository readRepo,
    IEnterpriseReportingRepository rptRepo,
    IBscEligibilityRepository eligibilityRepo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser) :
    IRequestHandler<BuildReportQuery, GeneratedReportDto>,
    IRequestHandler<SaveReportTemplateCommand, Result<long>>,
    IRequestHandler<ScheduleReportDistributionCommand, Result<long>>
{
    public async Task<GeneratedReportDto> Handle(BuildReportQuery request, CancellationToken ct)
    {
        var units = (await readRepo.GetOrgUnitsAsync(ct)).ToDictionary(u => u.Id);
        var objectives = await readRepo.GetObjectivesAsync(request.OrgUnitId, request.Perspective, ct);
        var kpis = await readRepo.GetKpisAsync(request.OrgUnitId, request.ObjectiveId, ct);
        var records = await readRepo.GetKpiRecordsAsync(request.KpiId, request.ReportingPeriodId, request.OrgUnitId, ct);
        var initiatives = await readRepo.GetInitiativesAsync(request.ObjectiveId, ct);
        var eligibilities = await eligibilityRepo.ListAllActiveAsync(ct);

        var nonEligibleByPeriod = eligibilities
            .Where(e => e.EligibilityStatus == BscEligibilityStatus.NonEligible)
            .GroupBy(e => e.EvaluationPeriodId)
            .ToDictionary(g => g.Key, g => g.ToDictionary(x => x.EmployeeId, StringComparer.OrdinalIgnoreCase));

        // Enforce organizational data access scoping
        var allowedUnitIds = units.Values
            .Where(u => currentUser.HasUnrestrictedEnterpriseScope ||
                        u.CostCenter.StartsWith(currentUser.CostCenterPrefix3, StringComparison.OrdinalIgnoreCase))
            .Select(u => u.Id)
            .ToHashSet();

        var objMap = objectives.Where(o => allowedUnitIds.Contains(o.OrgUnitId)).ToDictionary(o => o.Id);
        var rows = new List<ReportRowDto>();

        if (request.ReportType == ReportType.StrategicInitiative)
        {
            foreach (var init in initiatives.Where(i => objMap.ContainsKey(i.ObjectiveId)))
            {
                var o = objMap[init.ObjectiveId];
                rows.Add(new ReportRowDto("Initiative", init.Code, init.Title, units.GetValueOrDefault(o.OrgUnitId)?.Name ?? "",
                    init.OwnerEmployeeId ?? "", 100m, init.ProgressPercent, init.ProgressPercent, init.InitiativeStatus.ToString()));
            }
        }
        else
        {
            foreach (var k in kpis.Where(k => allowedUnitIds.Contains(k.OrgUnitId) && objMap.ContainsKey(k.ObjectiveId) && (!request.KpiId.HasValue || k.Id == request.KpiId.Value)))
            {
                var eligibleRecords = records
                    .Where(r => r.KpiDefinitionId == k.Id)
                    .Where(r => request.IncludeNonEligibleAudit ||
                                string.IsNullOrWhiteSpace(r.OwnerEmployeeId) ||
                                !nonEligibleByPeriod.TryGetValue(r.ReportingPeriodId, out var map) ||
                                !map.ContainsKey(r.OwnerEmployeeId))
                    .OrderByDescending(r => r.SubmittedAtUtc)
                    .ToList();

                var isOwnerNonEligibleInSelectedPeriod = request.ReportingPeriodId.HasValue &&
                    !string.IsNullOrWhiteSpace(k.OwnerEmployeeId) &&
                    nonEligibleByPeriod.TryGetValue(request.ReportingPeriodId.Value, out var periodMap) &&
                    periodMap.TryGetValue(k.OwnerEmployeeId, out var eligRow)
                    ? eligRow
                    : null;

                if (!request.IncludeNonEligibleAudit && isOwnerNonEligibleInSelectedPeriod is not null)
                    continue;

                var latest = eligibleRecords.FirstOrDefault();
                var o = objMap[k.ObjectiveId];
                var cat = request.GroupByField == "OrgUnit"
                    ? (units.GetValueOrDefault(k.OrgUnitId)?.Name ?? "Enterprise")
                    : o.Perspective.ToString();

                var statusLabel = (latest?.PerformanceStatus ?? KpiPerformanceStatus.NotStarted).ToString();
                if (request.IncludeNonEligibleAudit && isOwnerNonEligibleInSelectedPeriod is not null)
                    statusLabel = $"{statusLabel} [NonEligible: {isOwnerNonEligibleInSelectedPeriod.ExclusionReason}]";

                rows.Add(new ReportRowDto(
                    cat, k.Code, k.Name, units.GetValueOrDefault(k.OrgUnitId)?.Name ?? "Enterprise",
                    k.OwnerEmployeeId ?? "—", latest?.TargetValue ?? k.AnnualTargetValue, latest?.ActualValue ?? 0m,
                    latest?.AchievementPercent ?? 0m, statusLabel));
            }
        }

        var avg = rows.Count == 0 ? 0m : Math.Round(rows.Average(r => r.AchievementPercent), 2);
        var scope = currentUser.HasUnrestrictedEnterpriseScope ? "Enterprise Unrestricted" : $"Cost Center {currentUser.CostCenterPrefix3}*";

        return new GeneratedReportDto(request.ReportType, $"{request.ReportType} Report", scope, DateTime.UtcNow, rows, avg);
    }

    public async Task<Result<long>> Handle(SaveReportTemplateCommand request, CancellationToken ct)
    {
        var res = ReportTemplate.Create(
            request.Name, request.ReportType, request.OrgUnitId, request.Perspective,
            request.ObjectiveId, request.KpiId, request.ReportingPeriodId,
            request.GroupByField, request.AggregationMode, currentUser.EmployeeId.Value, request.IsShared);

        if (res.IsFailure) return Result<long>.Failure(res.Error!);
        await rptRepo.AddTemplateAsync(res.Value!, ct);
        await uow.SaveChangesAsync(ct);
        return Result<long>.Success(res.Value!.Id);
    }

    public async Task<Result<long>> Handle(ScheduleReportDistributionCommand request, CancellationToken ct)
    {
        var res = ScheduledReportSubscription.Create(
            request.ReportTemplateId, request.CronExpression, request.ExportFormat,
            request.RecipientEmailsCsv, currentUser.EmployeeId.Value);

        if (res.IsFailure) return Result<long>.Failure(res.Error!);
        await rptRepo.AddScheduleAsync(res.Value!, ct);
        await uow.SaveChangesAsync(ct);
        return Result<long>.Success(res.Value!.Id);
    }
}
