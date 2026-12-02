using BSC.Application.Abstractions;
using BSC.Domain.Governance;
using BSC.Domain.Scorecard;
using BSC.Shared;
using FluentValidation;
using MediatR;

namespace BSC.Application.KPI;

public interface IKpiCrudRepository
{
    Task<PagedResult<KpiDefinition>> SearchAsync(
        ListQueryRequest query,
        long? orgUnitId,
        long? objectiveId,
        CancellationToken ct = default,
        IReadOnlyCollection<long>? allowedOrgUnitIds = null);
    Task<KpiDefinition?> FindAsync(long kpiId, CancellationToken ct = default);
    Task AddAsync(KpiDefinition kpi, CancellationToken ct = default);
    Task<(int ChildKpis, int Records)> CountKpiDependentsAsync(long kpiId, CancellationToken ct = default);
    Task RemoveKpiAsync(KpiDefinition kpi, CancellationToken ct = default);
    Task<KpiPerformanceRecord?> FindRecordAsync(long recordId, CancellationToken ct = default);
    void RemoveRecord(KpiPerformanceRecord record);
    Task AddEvidenceAsync(EvidenceDocument doc, CancellationToken ct = default);
    Task<IReadOnlyList<EvidenceDocument>> ListEvidenceForRecordAsync(long recordId, CancellationToken ct = default);
    Task<IReadOnlyList<AuditLogEntry>> GetAuditHistoryAsync(long kpiId, CancellationToken ct = default);
}

public sealed record CreateKpiCommand(
    string Code,
    string Name,
    long ObjectiveId,
    long OrgUnitId,
    OrgHierarchyLevel HierarchyLevel,
    string UnitOfMeasure,
    KpiPolarity Polarity,
    InverseCalculationMode InverseMode,
    CycleFrequency ReportingFrequency,
    decimal WeightPercent,
    decimal BaselineValue,
    decimal AnnualTargetValue,
    string? OwnerEmployeeId,
    string? FormulaDescription,
    decimal? RangeMinValue,
    decimal? RangeMaxValue) : ICommand<long>, IRequirePermission
{
    public string RequiredPermission => BscPermissions.KpisCreate;
}

public sealed class CreateKpiValidator : AbstractValidator<CreateKpiCommand>
{
    public CreateKpiValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(250);
        RuleFor(x => x.ObjectiveId).GreaterThan(0);
        RuleFor(x => x.OrgUnitId).GreaterThan(0);
        RuleFor(x => x.WeightPercent).GreaterThan(0).LessThanOrEqualTo(100);
    }
}

public sealed class CreateKpiHandler(
    IKpiCrudRepository repo,
    IUnitOfWork uow,
    IOrgScopeAccessService orgScope)
    : IRequestHandler<CreateKpiCommand, Result<long>>
{
    public async Task<Result<long>> Handle(CreateKpiCommand request, CancellationToken ct)
    {
        if (!await orgScope.CanAccessOrgUnitAsync(request.OrgUnitId, ct))
            return Result<long>.Failure("Access denied: target organizational unit is outside your assigned scope.");

        var res = KpiDefinition.Create(
            request.Code, request.Name, request.ObjectiveId, request.OrgUnitId, request.HierarchyLevel,
            request.UnitOfMeasure, request.Polarity, request.InverseMode, request.ReportingFrequency,
            request.WeightPercent, request.BaselineValue, request.AnnualTargetValue,
            request.OwnerEmployeeId, null, null, request.FormulaDescription, request.RangeMinValue, request.RangeMaxValue);

        if (res.IsFailure) return Result<long>.Failure(res.Error!);
        await repo.AddAsync(res.Value!, ct);
        await uow.SaveChangesAsync(ct);
        return Result<long>.Success(res.Value!.Id);
    }
}

public sealed record UpdateKpiCommand(
    long Id,
    string Name,
    string UnitOfMeasure,
    KpiPolarity Polarity,
    InverseCalculationMode InverseMode,
    CycleFrequency ReportingFrequency,
    decimal WeightPercent,
    decimal BaselineValue,
    decimal AnnualTargetValue,
    string? OwnerEmployeeId,
    string? FormulaDescription,
    decimal? RangeMinValue,
    decimal? RangeMaxValue) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.KpisUpdate;
}

public sealed class UpdateKpiHandler(
    IKpiCrudRepository repo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser,
    IOrgScopeAccessService orgScope)
    : IRequestHandler<UpdateKpiCommand, Result>
{
    public async Task<Result> Handle(UpdateKpiCommand request, CancellationToken ct)
    {
        var kpi = await repo.FindAsync(request.Id, ct);
        if (kpi is null) return Result.Failure("KPI definition not found.");
        if (!await orgScope.CanAccessOrgUnitAsync(kpi.OrgUnitId, ct))
            return Result.Failure("Access denied: KPI belongs to an organizational unit outside your scope.");

        var res = kpi.Update(request.Name, request.UnitOfMeasure, request.Polarity, request.InverseMode,
            request.ReportingFrequency, request.WeightPercent, request.BaselineValue, request.AnnualTargetValue,
            request.OwnerEmployeeId, request.FormulaDescription, request.RangeMinValue, request.RangeMaxValue,
            currentUser.EmployeeId.Value);

        if (res.IsFailure) return res;
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed record UpdateKpiFullCommand(
    long Id,
    string Name,
    string? NameAm,
    long ObjectiveId,
    long OrgUnitId,
    OrgHierarchyLevel HierarchyLevel,
    string UnitOfMeasure,
    KpiMeasurementType MeasurementType,
    KpiAggregationMethod AggregationMethod,
    int DecimalPrecision,
    KpiPolarity Polarity,
    InverseCalculationMode InverseMode,
    CycleFrequency ReportingFrequency,
    decimal WeightPercent,
    decimal BaselineValue,
    decimal AnnualTargetValue,
    decimal? RangeMinValue,
    decimal? RangeMaxValue,
    string? OwnerEmployeeId,
    string? ResponsibleOwnerName,
    string? FormulaDescription,
    string? FormulaExpression) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.KpisUpdate;
}

public sealed class UpdateKpiFullValidator : AbstractValidator<UpdateKpiFullCommand>
{
    public UpdateKpiFullValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);
        RuleFor(x => x.ObjectiveId).GreaterThan(0);
        RuleFor(x => x.OrgUnitId).GreaterThan(0);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(250);
        RuleFor(x => x.UnitOfMeasure).NotEmpty().MaximumLength(40);
        RuleFor(x => x.WeightPercent).GreaterThan(0).LessThanOrEqualTo(100);
        RuleFor(x => x.DecimalPrecision).InclusiveBetween(0, 4);
    }
}

public sealed class UpdateKpiFullHandler(
    IKpiCrudRepository repo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser,
    IOrgScopeAccessService orgScope)
    : IRequestHandler<UpdateKpiFullCommand, Result>
{
    public async Task<Result> Handle(UpdateKpiFullCommand request, CancellationToken ct)
    {
        var kpi = await repo.FindAsync(request.Id, ct);
        if (kpi is null) return Result.Failure("KPI definition not found.");
        if (!await orgScope.CanAccessOrgUnitAsync(kpi.OrgUnitId, ct) || !await orgScope.CanAccessOrgUnitAsync(request.OrgUnitId, ct))
            return Result.Failure("Access denied: target organizational unit is outside your assigned scope.");

        if (!string.IsNullOrWhiteSpace(request.FormulaExpression))
        {
            var test = FormulaExpressionEvaluator.Evaluate(request.FormulaExpression, 90m, 100m, 90m, 100m, 80m);
            if (test.IsFailure) return Result.Failure(test.Error!);
        }

        var ctxRes = kpi.UpdateContext(request.ObjectiveId, request.OrgUnitId, request.HierarchyLevel, currentUser.EmployeeId.Value);
        if (ctxRes.IsFailure) return ctxRes;

        var res = kpi.Update(
            request.Name, request.UnitOfMeasure, request.Polarity, request.InverseMode,
            request.ReportingFrequency, request.WeightPercent, request.BaselineValue, request.AnnualTargetValue,
            request.OwnerEmployeeId, request.FormulaDescription, request.RangeMinValue, request.RangeMaxValue,
            currentUser.EmployeeId.Value);
        if (res.IsFailure) return res;

        var advRes = kpi.ConfigureAdvancedMeasurement(
            request.NameAm, request.MeasurementType, request.AggregationMethod, request.DecimalPrecision,
            kpi.MinAllowableValue, kpi.MaxAllowableValue, request.FormulaExpression,
            kpi.NumeratorLabel, kpi.DenominatorLabel, request.ResponsibleOwnerName,
            kpi.InheritRulesFromParent, currentUser.EmployeeId.Value);
        if (advRes.IsFailure) return advRes;

        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed record ArchiveKpiCommand(long Id) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.KpisDelete;
}

public sealed class ArchiveKpiHandler(
    IKpiCrudRepository repo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser,
    IOrgScopeAccessService orgScope)
    : IRequestHandler<ArchiveKpiCommand, Result>
{
    public async Task<Result> Handle(ArchiveKpiCommand request, CancellationToken ct)
    {
        var kpi = await repo.FindAsync(request.Id, ct);
        if (kpi is null) return Result.Failure("KPI definition not found.");
        if (!await orgScope.CanAccessOrgUnitAsync(kpi.OrgUnitId, ct))
            return Result.Failure("Access denied: KPI belongs to an organizational unit outside your scope.");
        kpi.Archive(currentUser.EmployeeId.Value);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed record RestoreKpiCommand(long Id) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.KpisDelete;
}

public sealed class RestoreKpiHandler(
    IKpiCrudRepository repo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser,
    IOrgScopeAccessService orgScope)
    : IRequestHandler<RestoreKpiCommand, Result>
{
    public async Task<Result> Handle(RestoreKpiCommand request, CancellationToken ct)
    {
        var kpi = await repo.FindAsync(request.Id, ct);
        if (kpi is null) return Result.Failure("KPI definition not found.");
        if (!await orgScope.CanAccessOrgUnitAsync(kpi.OrgUnitId, ct))
            return Result.Failure("Access denied: KPI belongs to an organizational unit outside your scope.");
        kpi.Restore(currentUser.EmployeeId.Value);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed record DeleteKpiCommand(long Id) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.KpisDelete;
}

public sealed class DeleteKpiHandler(
    IKpiCrudRepository repo,
    IUnitOfWork uow,
    IOrgScopeAccessService orgScope)
    : IRequestHandler<DeleteKpiCommand, Result>
{
    public async Task<Result> Handle(DeleteKpiCommand request, CancellationToken ct)
    {
        var kpi = await repo.FindAsync(request.Id, ct);
        if (kpi is null) return Result.Failure("KPI definition not found.");
        if (!await orgScope.CanAccessOrgUnitAsync(kpi.OrgUnitId, ct))
            return Result.Failure("Access denied: KPI belongs to an organizational unit outside your scope.");

        var deps = await repo.CountKpiDependentsAsync(request.Id, ct);
        if (deps.ChildKpis > 0 || deps.Records > 0)
        {
            return Result.Failure(
                $"Cannot delete KPI '{kpi.Code}' while linked to {deps.ChildKpis} cascaded child KPI(s) and {deps.Records} performance record(s). Archive it instead.");
        }

        await repo.RemoveKpiAsync(kpi, ct);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed record UpdateKpiPerformanceRecordCommand(
    long RecordId,
    decimal TargetValue,
    decimal? ActualValue,
    string? EvidenceFilePath,
    string? EvidenceNotes) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.KpiTrackingUpdate;
}

public sealed class UpdateKpiPerformanceRecordHandler(
    IKpiCrudRepository repo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser,
    IOrgScopeAccessService orgScope) : IRequestHandler<UpdateKpiPerformanceRecordCommand, Result>
{
    public async Task<Result> Handle(UpdateKpiPerformanceRecordCommand request, CancellationToken ct)
    {
        var rec = await repo.FindRecordAsync(request.RecordId, ct);
        if (rec is null) return Result.Failure("KPI performance record not found.");
        var kpi = await repo.FindAsync(rec.KpiDefinitionId, ct);
        if (kpi is null) return Result.Failure("KPI definition not found.");
        if (!await orgScope.CanAccessOrgUnitAsync(kpi.OrgUnitId, ct))
            return Result.Failure("Access denied: KPI record belongs to an organizational unit outside your scope.");

        var res = rec.UpdateActual(kpi, request.TargetValue, request.ActualValue, request.EvidenceFilePath, request.EvidenceNotes, currentUser.EmployeeId.Value);
        if (res.IsFailure) return res;

        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed record DeleteKpiPerformanceRecordCommand(long RecordId) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.KpiTrackingDelete;
}

public sealed class DeleteKpiPerformanceRecordHandler(
    IKpiCrudRepository repo,
    IUnitOfWork uow,
    IOrgScopeAccessService orgScope)
    : IRequestHandler<DeleteKpiPerformanceRecordCommand, Result>
{
    public async Task<Result> Handle(DeleteKpiPerformanceRecordCommand request, CancellationToken ct)
    {
        var rec = await repo.FindRecordAsync(request.RecordId, ct);
        if (rec is null) return Result.Failure("KPI performance record not found.");
        if (!await orgScope.CanAccessOrgUnitAsync(rec.OrgUnitId, ct))
            return Result.Failure("Access denied: KPI record belongs to an organizational unit outside your scope.");
        if (rec.ApprovalStatus == ApprovalStatus.Approved)
            return Result.Failure("Approved KPI records are locked and cannot be deleted.");

        repo.RemoveRecord(rec);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed record AttachKpiEvidenceCommand(long RecordId, string FileName, string ContentType, string StoragePath, long FileSizeBytes) : ICommand<long>, IRequireAnyPermission
{
    public IReadOnlyList<string> RequiredPermissions => [BscPermissions.KpiTrackingCreate, BscPermissions.KpiTrackingUpdate];
}

public sealed class AttachKpiEvidenceHandler(
    IKpiCrudRepository repo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser,
    IOrgScopeAccessService orgScope)
    : IRequestHandler<AttachKpiEvidenceCommand, Result<long>>
{
    public async Task<Result<long>> Handle(AttachKpiEvidenceCommand request, CancellationToken ct)
    {
        var rec = await repo.FindRecordAsync(request.RecordId, ct);
        if (rec is null) return Result<long>.Failure("KPI performance record not found.");
        if (!await orgScope.CanAccessOrgUnitAsync(rec.OrgUnitId, ct))
            return Result<long>.Failure("Access denied: KPI record belongs to an organizational unit outside your scope.");

        var res = EvidenceDocument.Attach(request.RecordId, request.FileName, request.ContentType, request.StoragePath, request.FileSizeBytes, currentUser.EmployeeId.Value);
        if (res.IsFailure) return Result<long>.Failure(res.Error!);
        await repo.AddEvidenceAsync(res.Value!, ct);
        await uow.SaveChangesAsync(ct);
        return Result<long>.Success(res.Value!.Id);
    }
}

public sealed record KpiEditDto(
    long Id,
    string Code,
    string Name,
    string? NameAm,
    long ObjectiveId,
    string ObjectiveTitle,
    string PerspectiveName,
    long OrgUnitId,
    string OrgUnitName,
    OrgHierarchyLevel HierarchyLevel,
    string UnitOfMeasure,
    KpiMeasurementType MeasurementType,
    KpiAggregationMethod AggregationMethod,
    int DecimalPrecision,
    KpiPolarity Polarity,
    InverseCalculationMode InverseMode,
    CycleFrequency ReportingFrequency,
    decimal WeightPercent,
    decimal BaselineValue,
    decimal AnnualTargetValue,
    decimal? RangeMinValue,
    decimal? RangeMaxValue,
    string? OwnerEmployeeId,
    string? ResponsibleOwnerName,
    string? FormulaDescription,
    string? FormulaExpression,
    bool IsArchived,
    decimal? LatestActualValue,
    decimal LatestAchievementPercent,
    string LatestPerformanceStatus);

public sealed record SearchKpisQuery(ListQueryRequest Filter, long? OrgUnitId = null, long? ObjectiveId = null) : IQuery<PagedResult<KpiPerformanceSummaryDto>>, IRequireAnyPermission
{
    public IReadOnlyList<string> RequiredPermissions => [BscPermissions.KpisRead, BscPermissions.KpiTrackingRead, BscPermissions.DashboardView];
}
public sealed record KpiDetailDto(KpiPerformanceSummaryDto Summary, IReadOnlyList<KpiTrendPointDto> History, IReadOnlyList<AuditLogEntry> AuditHistory);
public sealed record GetKpiDetailQuery(long KpiId) : IQuery<KpiDetailDto?>, IRequirePermission
{
    public string RequiredPermission => BscPermissions.KpisRead;
}
public sealed record GetKpiForEditQuery(long KpiId) : IQuery<KpiEditDto?>, IRequirePermission
{
    public string RequiredPermission => BscPermissions.KpisRead;
}

public sealed class KpiCrudQueryHandlers(
    IKpiCrudRepository repo,
    IBscReadRepository readRepo,
    IMediator mediator,
    IOrgScopeAccessService orgScope) :
    IRequestHandler<SearchKpisQuery, PagedResult<KpiPerformanceSummaryDto>>,
    IRequestHandler<GetKpiDetailQuery, KpiDetailDto?>,
    IRequestHandler<GetKpiForEditQuery, KpiEditDto?>
{
    public async Task<PagedResult<KpiPerformanceSummaryDto>> Handle(SearchKpisQuery request, CancellationToken ct)
    {
        var allowed = await orgScope.GetAccessibleOrgUnitIdsAsync(ct);
        var paged = await repo.SearchAsync(request.Filter, request.OrgUnitId, request.ObjectiveId, ct, allowed);
        var units = (await readRepo.GetOrgUnitsAsync(ct)).ToDictionary(u => u.Id);
        var objectives = (await readRepo.GetObjectivesAsync(null, null, ct)).ToDictionary(o => o.Id);
        var records = await readRepo.GetKpiRecordsAsync(null, null, null, ct);

        var items = paged.Items.Select(k =>
        {
            var latest = records.Where(r => r.KpiDefinitionId == k.Id).OrderByDescending(r => r.SubmittedAtUtc).FirstOrDefault();
            var obj = objectives.GetValueOrDefault(k.ObjectiveId);
            return new KpiPerformanceSummaryDto(
                k.Id, k.Code, k.Name, obj?.Title ?? "", obj?.Perspective.ToString() ?? "",
                units.GetValueOrDefault(k.OrgUnitId)?.Name ?? "Enterprise", k.HierarchyLevel, k.OwnerEmployeeId ?? "",
                k.UnitOfMeasure, k.BaselineValue, latest?.TargetValue ?? k.AnnualTargetValue, latest?.ActualValue,
                latest?.AchievementPercent ?? 0m, latest?.RatingScore ?? 1, k.WeightPercent, latest?.WeightedScore ?? 0m,
                (latest?.PerformanceStatus ?? KpiPerformanceStatus.NotStarted).ToString(),
                (latest?.ApprovalStatus ?? ApprovalStatus.Draft).ToString(),
                latest?.EvidenceFilePath, latest?.SubmittedAtUtc, latest?.ReviewerComments);
        }).ToList();

        return new PagedResult<KpiPerformanceSummaryDto>(items, paged.TotalCount, paged.Page, paged.PageSize);
    }

    public async Task<KpiDetailDto?> Handle(GetKpiDetailQuery request, CancellationToken ct)
    {
        var kpi = await repo.FindAsync(request.KpiId, ct);
        if (kpi is null || !await orgScope.CanAccessOrgUnitAsync(kpi.OrgUnitId, ct))
            return null;

        var trend = await mediator.Send(new GetKpiTrendDashboardQuery(request.KpiId), ct);
        if (trend.SelectedKpi is null) return null;
        var audit = await repo.GetAuditHistoryAsync(request.KpiId, ct);
        return new KpiDetailDto(trend.SelectedKpi, trend.TrendSeries, audit);
    }

    public async Task<KpiEditDto?> Handle(GetKpiForEditQuery request, CancellationToken ct)
    {
        var k = await repo.FindAsync(request.KpiId, ct);
        if (k is null || !await orgScope.CanAccessOrgUnitAsync(k.OrgUnitId, ct)) return null;
        var units = (await readRepo.GetOrgUnitsAsync(ct)).ToDictionary(u => u.Id);
        var objectives = (await readRepo.GetObjectivesAsync(null, null, ct)).ToDictionary(o => o.Id);
        var records = await readRepo.GetKpiRecordsAsync(k.Id, null, null, ct);
        var latest = records.OrderByDescending(r => r.SubmittedAtUtc).FirstOrDefault();
        var obj = objectives.GetValueOrDefault(k.ObjectiveId);

        return new KpiEditDto(
            k.Id, k.Code, k.Name, k.NameAm, k.ObjectiveId, obj?.Title ?? "", obj?.Perspective.ToString() ?? "",
            k.OrgUnitId, units.GetValueOrDefault(k.OrgUnitId)?.Name ?? "Enterprise", k.HierarchyLevel,
            k.UnitOfMeasure, k.MeasurementType, k.AggregationMethod, k.DecimalPrecision,
            k.Polarity, k.InverseCalcMode, k.ReportingFrequency,
            k.WeightPercent, k.BaselineValue, k.AnnualTargetValue, k.RangeMinValue, k.RangeMaxValue,
            k.OwnerEmployeeId, k.ResponsibleOwnerName, k.FormulaDescription, k.FormulaExpression,
            k.Status != RecordStatus.Active,
            latest?.ActualValue, latest?.AchievementPercent ?? 0m,
            (latest?.PerformanceStatus ?? KpiPerformanceStatus.NotStarted).ToString());
    }
}
