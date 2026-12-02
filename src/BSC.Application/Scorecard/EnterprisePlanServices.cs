using System.Text.Json;
using BSC.Application.Abstractions;
using BSC.Domain.Scorecard;
using BSC.Shared;
using FluentValidation;
using MediatR;

namespace BSC.Application.Scorecard;

public sealed record ParsedBscPlanRowDto(
    int RowNumber,
    PerspectiveKind Perspective,
    string PerspectiveLabelAm,
    string ObjectiveTitleAm,
    string? ObjectiveTitleEn,
    string? InitiativeTitleAm,
    string KpiTitleAm,
    string? KpiTitleEn,
    string UnitOfMeasure,
    KpiMeasurementType MeasurementType,
    KpiPolarity Polarity,
    decimal WeightPercent,
    decimal BaselineValue,
    decimal Q1Target, // ሐ/ነ/መ
    decimal Q2Target, // ጥ/ሕ/ታ
    decimal Q3Target, // ጥ/የ/መ
    decimal Q4Target, // ሚ/ግ/ሰ
    decimal HalfYearCumulativeTarget,
    decimal AnnualTarget,
    string ResponsibleOwnerName,
    bool HasWarning,
    string? WarningMessage);

public sealed record ParsedBscPlanPreviewDto(
    string FileName,
    string DetectedSheetName,
    int TotalRows,
    int ValidRows,
    int WarningRows,
    IReadOnlyDictionary<PerspectiveKind, int> CountsByPerspective,
    IReadOnlyList<ParsedBscPlanRowDto> Rows);

public interface IBscExcelPlanParser
{
    Task<Result<ParsedBscPlanPreviewDto>> ParseAsync(Stream fileStream, string fileName, string? preferredSheetName = "2019 plan", CancellationToken ct = default);
}

public interface IEnterprisePlanRepository
{
    Task<IReadOnlyList<PerspectiveWeightConfig>> GetPerspectiveWeightsAsync(long strategyMapId, long? orgUnitId = null, CancellationToken ct = default);
    Task UpsertPerspectiveWeightsAsync(IEnumerable<PerspectiveWeightConfig> configs, CancellationToken ct = default);

    Task<IReadOnlyList<PlanningCycle>> GetPlanningCyclesAsync(CancellationToken ct = default);
    Task<PlanningCycle?> FindPlanningCycleAsync(long id, CancellationToken ct = default);
    Task AddPlanningCycleAsync(PlanningCycle cycle, CancellationToken ct = default);

    Task<KpiQuarterlyTarget?> FindQuarterlyTargetAsync(long kpiId, string planYearLabel, CancellationToken ct = default);
    Task<IReadOnlyList<KpiQuarterlyTarget>> ListQuarterlyTargetsAsync(long? kpiId = null, string? planYearLabel = null, CancellationToken ct = default);
    Task AddQuarterlyTargetAsync(KpiQuarterlyTarget target, CancellationToken ct = default);

    Task AddKpiVersionAsync(KpiDefinitionVersion version, CancellationToken ct = default);
    Task<IReadOnlyList<KpiDefinitionVersion>> ListKpiVersionsAsync(long kpiId, CancellationToken ct = default);

    Task AddImportBatchAsync(PlanImportBatch batch, CancellationToken ct = default);
    Task<IReadOnlyList<PlanImportBatch>> ListImportBatchesAsync(CancellationToken ct = default);
    Task AddInitiativeAsync(KpiInitiative initiative, CancellationToken ct = default);
}

// --- DTOs ---
public sealed record PerspectiveWeightDto(
    long Id,
    long StrategyMapId,
    PerspectiveKind Perspective,
    string AmharicName,
    string EnglishName,
    decimal WeightPercent,
    bool AllowLocalOverride);

public sealed record PlanningCycleDto(
    long Id,
    string CycleCode,
    string TitleAm,
    string TitleEn,
    string EthiopianYearLabel,
    DateOnly StartDate,
    DateOnly EndDate,
    bool IsMultiYear,
    int CurrentVersionNumber,
    PlanWorkflowStatus WorkflowStatus,
    DateTime? PublishedAtUtc,
    int VersionCount);

public sealed record KpiQuarterlyScheduleDto(
    long KpiId,
    string KpiCode,
    string KpiName,
    string? KpiNameAm,
    string PerspectiveLabel,
    KpiMeasurementType MeasurementType,
    KpiAggregationMethod AggregationMethod,
    KpiPolarity Polarity,
    decimal WeightPercent,
    string? FormulaExpression,
    string PlanYearLabel,
    decimal BaselineValue,
    decimal Q1Target,
    decimal Q2Target,
    decimal Q3Target,
    decimal Q4Target,
    decimal HalfYearCumulativeTarget,
    decimal AnnualTarget,
    decimal? Q1Actual,
    decimal? Q2Actual,
    decimal? Q3Actual,
    decimal? Q4Actual,
    decimal LatestAchievementPercent,
    PerformanceTier PerformanceTier,
    string ResponsibleOwnerName);

// --- Commands & Validators ---
public sealed record UpdatePerspectiveWeightsCommand(
    long StrategyMapId,
    long? OrgUnitId,
    decimal CustomerWeight,
    decimal FinancialWeight,
    decimal InternalProcessWeight,
    decimal LearningAndGrowthWeight) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.SettingsManageSettings;
}

public sealed class UpdatePerspectiveWeightsValidator : AbstractValidator<UpdatePerspectiveWeightsCommand>
{
    public UpdatePerspectiveWeightsValidator()
    {
        RuleFor(x => x.StrategyMapId).GreaterThan(0);
        RuleFor(x => x.CustomerWeight + x.FinancialWeight + x.InternalProcessWeight + x.LearningAndGrowthWeight)
            .Equal(100.00m)
            .WithMessage("Total BSC perspective weights (Customer + Financial + Internal Process + Learning & Growth) must equal 100%.");
    }
}

public sealed class UpdatePerspectiveWeightsHandler(
    IEnterprisePlanRepository repo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser) : IRequestHandler<UpdatePerspectiveWeightsCommand, Result>
{
    public async Task<Result> Handle(UpdatePerspectiveWeightsCommand request, CancellationToken ct)
    {
        var existing = await repo.GetPerspectiveWeightsAsync(request.StrategyMapId, request.OrgUnitId, ct);
        var map = new Dictionary<PerspectiveKind, decimal>
        {
            [PerspectiveKind.Customer] = request.CustomerWeight,
            [PerspectiveKind.Financial] = request.FinancialWeight,
            [PerspectiveKind.InternalProcess] = request.InternalProcessWeight,
            [PerspectiveKind.LearningAndGrowth] = request.LearningAndGrowthWeight
        };

        var updated = new List<PerspectiveWeightConfig>();
        foreach (var (kind, weight) in map)
        {
            var found = existing.FirstOrDefault(x => x.Perspective == kind && x.OrgUnitId == request.OrgUnitId);
            if (found is null)
            {
                var created = PerspectiveWeightConfig.Create(request.StrategyMapId, request.OrgUnitId, kind, weight, true, currentUser.EmployeeId.Value);
                if (created.IsFailure) return Result.Failure(created.Error!);
                updated.Add(created.Value!);
            }
            else
            {
                var res = found.UpdateWeight(weight, currentUser.EmployeeId.Value);
                if (res.IsFailure) return res;
                updated.Add(found);
            }
        }

        var check = PerspectiveWeightConfig.ValidateTotalWeights(updated);
        if (check.IsFailure) return check;

        await repo.UpsertPerspectiveWeightsAsync(updated, ct);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed record CreatePlanningCycleCommand(
    string CycleCode,
    string TitleAm,
    string TitleEn,
    string EthiopianYearLabel,
    DateOnly StartDate,
    DateOnly EndDate,
    bool IsMultiYear) : ICommand<long>, IRequirePermission
{
    public string RequiredPermission => BscPermissions.PlanImportCreate;
}

public sealed class CreatePlanningCycleValidator : AbstractValidator<CreatePlanningCycleCommand>
{
    public CreatePlanningCycleValidator()
    {
        RuleFor(x => x.CycleCode).NotEmpty().MaximumLength(32);
        RuleFor(x => x.TitleEn).NotEmpty().MaximumLength(200);
        RuleFor(x => x.EndDate).GreaterThanOrEqualTo(x => x.StartDate);
    }
}

public sealed class CreatePlanningCycleHandler(
    IEnterprisePlanRepository repo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser) : IRequestHandler<CreatePlanningCycleCommand, Result<long>>
{
    public async Task<Result<long>> Handle(CreatePlanningCycleCommand request, CancellationToken ct)
    {
        var res = PlanningCycle.Create(
            request.CycleCode, request.TitleAm, request.TitleEn,
            request.EthiopianYearLabel, request.StartDate, request.EndDate,
            request.IsMultiYear, currentUser.EmployeeId.Value);

        if (res.IsFailure) return Result<long>.Failure(res.Error!);
        await repo.AddPlanningCycleAsync(res.Value!, ct);
        await uow.SaveChangesAsync(ct);
        return Result<long>.Success(res.Value!.Id);
    }
}

public sealed record TransitionPlanWorkflowCommand(long PlanningCycleId, PlanWorkflowStatus TargetStatus, string? ChangeNote) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.PlanImportApprove;
}

public sealed class TransitionPlanWorkflowHandler(
    IEnterprisePlanRepository repo,
    IBscReadRepository readRepo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser) : IRequestHandler<TransitionPlanWorkflowCommand, Result>
{
    public async Task<Result> Handle(TransitionPlanWorkflowCommand request, CancellationToken ct)
    {
        var cycle = await repo.FindPlanningCycleAsync(request.PlanningCycleId, ct);
        if (cycle is null) return Result.Failure("Planning cycle not found.");

        string? snapshotJson = null;
        if (request.TargetStatus is PlanWorkflowStatus.Published or PlanWorkflowStatus.Preparation)
        {
            var objs = await readRepo.GetObjectivesAsync(null, null, ct);
            var kpis = await readRepo.GetKpisAsync(null, null, ct);
            snapshotJson = JsonSerializer.Serialize(new
            {
                capturedAtUtc = DateTime.UtcNow,
                objectiveCount = objs.Count,
                kpiCount = kpis.Count,
                objectives = objs.Select(o => new { o.Id, o.Code, o.Perspective, o.WeightPercent }),
                kpis = kpis.Select(k => new { k.Id, k.Code, k.WeightPercent, k.AnnualTargetValue, k.MeasurementType })
            });
        }

        var res = cycle.TransitionTo(request.TargetStatus, currentUser.EmployeeId.Value, snapshotJson, request.ChangeNote);
        if (res.IsFailure) return res;

        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed record UpdateKpiAdvancedConfigCommand(
    long KpiId,
    string? NameAm,
    KpiMeasurementType MeasurementType,
    KpiAggregationMethod AggregationMethod,
    int DecimalPrecision,
    decimal? MinAllowableValue,
    decimal? MaxAllowableValue,
    string? FormulaExpression,
    string? NumeratorLabel,
    string? DenominatorLabel,
    string? ResponsibleOwnerName,
    bool InheritRulesFromParent,
    string? ChangeReason) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.KpisUpdate;
}

public sealed class UpdateKpiAdvancedConfigHandler(
    IBscWriteRepository writeRepo,
    IEnterprisePlanRepository planRepo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser) : IRequestHandler<UpdateKpiAdvancedConfigCommand, Result>
{
    public async Task<Result> Handle(UpdateKpiAdvancedConfigCommand request, CancellationToken ct)
    {
        var kpi = await writeRepo.FindKpiAsync(request.KpiId, ct);
        if (kpi is null) return Result.Failure("KPI definition not found.");

        if (!string.IsNullOrWhiteSpace(request.FormulaExpression))
        {
            var test = FormulaExpressionEvaluator.Evaluate(request.FormulaExpression, 90m, 100m, 90m, 100m, 80m);
            if (test.IsFailure) return Result.Failure(test.Error!);
        }

        var res = kpi.ConfigureAdvancedMeasurement(
            request.NameAm,
            request.MeasurementType,
            request.AggregationMethod,
            request.DecimalPrecision,
            request.MinAllowableValue,
            request.MaxAllowableValue,
            request.FormulaExpression,
            request.NumeratorLabel,
            request.DenominatorLabel,
            request.ResponsibleOwnerName,
            request.InheritRulesFromParent,
            currentUser.EmployeeId.Value);

        if (res.IsFailure) return res;

        await planRepo.AddKpiVersionAsync(
            KpiDefinitionVersion.Capture(kpi, request.ChangeReason ?? "Advanced KPI engine config updated", currentUser.EmployeeId.Value),
            ct);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed record UpsertKpiQuarterlyTargetCommand(
    long KpiDefinitionId,
    string PlanYearLabel,
    decimal BaselineValue,
    decimal Q1Target,
    decimal Q2Target,
    decimal Q3Target,
    decimal Q4Target,
    decimal HalfYearCumulativeTarget,
    decimal AnnualTarget,
    string? ResponsibleOwnerName) : ICommand<long>, IRequirePermission
{
    public string RequiredPermission => BscPermissions.KpisUpdate;
}

public sealed class UpsertKpiQuarterlyTargetHandler(
    IEnterprisePlanRepository repo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser) : IRequestHandler<UpsertKpiQuarterlyTargetCommand, Result<long>>
{
    public async Task<Result<long>> Handle(UpsertKpiQuarterlyTargetCommand request, CancellationToken ct)
    {
        var existing = await repo.FindQuarterlyTargetAsync(request.KpiDefinitionId, request.PlanYearLabel, ct);
        if (existing is null)
        {
            var created = KpiQuarterlyTarget.Create(
                request.KpiDefinitionId, request.PlanYearLabel, request.BaselineValue,
                request.Q1Target, request.Q2Target, request.Q3Target, request.Q4Target,
                request.HalfYearCumulativeTarget, request.AnnualTarget, request.ResponsibleOwnerName,
                currentUser.EmployeeId.Value);
            if (created.IsFailure) return Result<long>.Failure(created.Error!);
            await repo.AddQuarterlyTargetAsync(created.Value!, ct);
            await uow.SaveChangesAsync(ct);
            return Result<long>.Success(created.Value!.Id);
        }

        existing.UpdateTargets(
            request.BaselineValue, request.Q1Target, request.Q2Target, request.Q3Target, request.Q4Target,
            request.HalfYearCumulativeTarget, request.AnnualTarget, request.ResponsibleOwnerName,
            currentUser.EmployeeId.Value);
        await uow.SaveChangesAsync(ct);
        return Result<long>.Success(existing.Id);
    }
}

public sealed record RecordQuarterlyActualCommand(
    long KpiDefinitionId,
    string PlanYearLabel,
    int Quarter,
    decimal? ActualValue,
    decimal? NumeratorValue,
    decimal? DenominatorValue) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.KpiTrackingCreate;
}

public sealed class RecordQuarterlyActualHandler(
    IEnterprisePlanRepository repo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser) : IRequestHandler<RecordQuarterlyActualCommand, Result>
{
    public async Task<Result> Handle(RecordQuarterlyActualCommand request, CancellationToken ct)
    {
        var qt = await repo.FindQuarterlyTargetAsync(request.KpiDefinitionId, request.PlanYearLabel, ct);
        if (qt is null) return Result.Failure("Quarterly target record not found for KPI.");

        var effectiveActual = request.ActualValue;
        if (!effectiveActual.HasValue && request.NumeratorValue.HasValue && request.DenominatorValue is > 0m)
            effectiveActual = Math.Round((request.NumeratorValue.Value / request.DenominatorValue.Value) * 100m, 4);

        var res = qt.RecordQuarterActual(request.Quarter, effectiveActual, request.NumeratorValue, request.DenominatorValue, currentUser.EmployeeId.Value);
        if (res.IsFailure) return res;

        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed record ImportBscExcelPlanCommand(
    byte[] FileContent,
    string FileName,
    string? SheetName,
    long StrategyMapId,
    long TargetOrgUnitId,
    string PlanYearLabel) : ICommand<long>, IRequirePermission
{
    public string RequiredPermission => BscPermissions.PlanImportCreate;
}

public sealed class ImportBscExcelPlanHandler(
    IBscExcelPlanParser parser,
    IStrategyMapAndObjectiveRepository mapRepo,
    BSC.Application.KPI.IKpiCrudRepository kpiCrudRepo,
    IEnterprisePlanRepository planRepo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser) : IRequestHandler<ImportBscExcelPlanCommand, Result<long>>
{
    public async Task<Result<long>> Handle(ImportBscExcelPlanCommand request, CancellationToken ct)
    {
        if (request.FileContent.Length == 0)
            return Result<long>.Failure("Uploaded Excel file is empty.");

        using var ms = new MemoryStream(request.FileContent);
        var parsedRes = await parser.ParseAsync(ms, request.FileName, request.SheetName ?? "2019 plan", ct);
        if (parsedRes.IsFailure) return Result<long>.Failure(parsedRes.Error!);

        var preview = parsedRes.Value!;
        var objCache = new Dictionary<(PerspectiveKind, string), StrategicObjective>();
        int createdObjs = 0, createdKpis = 0, createdInits = 0;

        foreach (var row in preview.Rows)
        {
            var key = (row.Perspective, row.ObjectiveTitleAm);
            if (!objCache.TryGetValue(key, out var objective))
            {
                var objCode = $"P19-{(int)row.Perspective}-{createdObjs + 1:D2}";
                var objTitle = string.IsNullOrWhiteSpace(row.ObjectiveTitleEn) ? row.ObjectiveTitleAm : row.ObjectiveTitleEn;
                var objRes = StrategicObjective.Create(
                    request.StrategyMapId, null, objCode, objTitle, row.Perspective,
                    request.TargetOrgUnitId, OrgHierarchyLevel.CEO, Math.Clamp(row.WeightPercent > 0 ? row.WeightPercent : 10m, 1m, 100m),
                    null, row.ObjectiveTitleAm, currentUser.EmployeeId.Value);

                if (objRes.IsFailure) continue;
                objective = objRes.Value!;
                objective.SetBilingualMetadata(row.ObjectiveTitleAm, null, row.ResponsibleOwnerName);
                await mapRepo.AddObjectiveAsync(objective, ct);
                await uow.SaveChangesAsync(ct);

                objCache[key] = objective;
                createdObjs++;
            }

            if (!string.IsNullOrWhiteSpace(row.InitiativeTitleAm))
            {
                var initCode = $"P19-INIT-{createdInits + 1:D3}";
                var initRes = KpiInitiative.Create(
                    objective.Id, initCode, row.InitiativeTitleAm,
                    new DateOnly(2025, 7, 8), new DateOnly(2026, 7, 7), 0m, null, row.InitiativeTitleAm);
                if (initRes.IsSuccess)
                {
                    initRes.Value!.SetBilingualOwner(row.InitiativeTitleAm, row.ResponsibleOwnerName);
                    await planRepo.AddInitiativeAsync(initRes.Value, ct);
                    createdInits++;
                }
            }

            var kpiCode = $"P19-KPI-{DateTime.UtcNow:HHmmss}-{createdKpis + 1:D3}";
            var kpiTitle = string.IsNullOrWhiteSpace(row.KpiTitleEn) ? row.KpiTitleAm : row.KpiTitleEn;
            var kpiRes = KpiDefinition.Create(
                kpiCode, kpiTitle, objective.Id, request.TargetOrgUnitId, OrgHierarchyLevel.CEO,
                row.UnitOfMeasure, row.Polarity, InverseCalculationMode.RatioInverse,
                CycleFrequency.Quarterly, Math.Clamp(row.WeightPercent > 0 ? row.WeightPercent : 10m, 1m, 100m),
                row.BaselineValue, row.AnnualTarget);

            if (kpiRes.IsSuccess)
            {
                var kpi = kpiRes.Value!;
                kpi.ConfigureAdvancedMeasurement(
                    row.KpiTitleAm, row.MeasurementType,
                    row.MeasurementType is KpiMeasurementType.CurrencyEtb or KpiMeasurementType.NumberCount or KpiMeasurementType.QuantityVolume
                        ? KpiAggregationMethod.Sum
                        : KpiAggregationMethod.WeightedAverage,
                    2, null, null, null, null, null, row.ResponsibleOwnerName, true, currentUser.EmployeeId.Value);

                await kpiCrudRepo.AddAsync(kpi, ct);
                await uow.SaveChangesAsync(ct);

                var qtRes = KpiQuarterlyTarget.Create(
                    kpi.Id, request.PlanYearLabel, row.BaselineValue,
                    row.Q1Target, row.Q2Target, row.Q3Target, row.Q4Target,
                    row.HalfYearCumulativeTarget, row.AnnualTarget, row.ResponsibleOwnerName, currentUser.EmployeeId.Value);
                if (qtRes.IsSuccess)
                    await planRepo.AddQuarterlyTargetAsync(qtRes.Value!, ct);

                createdKpis++;
            }
        }

        var batch = PlanImportBatch.Create(
            preview.FileName, preview.DetectedSheetName, request.StrategyMapId,
            preview.TotalRows, createdObjs, createdKpis, createdInits, preview.WarningRows,
            currentUser.EmployeeId.Value);

        foreach (var r in preview.Rows)
            batch.AddRowLog(r.RowNumber, r.PerspectiveLabelAm, r.ObjectiveTitleAm, r.KpiTitleAm, r.ResponsibleOwnerName,
                r.HasWarning ? "Warning" : "Imported", r.WarningMessage);

        await planRepo.AddImportBatchAsync(batch, ct);
        await uow.SaveChangesAsync(ct);
        return Result<long>.Success(batch.Id);
    }
}

// --- Queries ---
public sealed record GetPerspectiveWeightsQuery(long StrategyMapId, long? OrgUnitId = null) : IQuery<IReadOnlyList<PerspectiveWeightDto>>;
public sealed record GetPlanningCyclesQuery() : IQuery<IReadOnlyList<PlanningCycleDto>>;
public sealed record GetKpiQuarterlyScheduleQuery(string? PlanYearLabel = null, long? OrgUnitId = null) : IQuery<IReadOnlyList<KpiQuarterlyScheduleDto>>;
public sealed record GetKpiVersionsQuery(long KpiId) : IQuery<IReadOnlyList<KpiDefinitionVersion>>;
public sealed record GetPlanImportBatchesQuery() : IQuery<IReadOnlyList<PlanImportBatch>>;

public sealed class EnterprisePlanQueryHandlers(
    IEnterprisePlanRepository planRepo,
    IBscReadRepository readRepo) :
    IRequestHandler<GetPerspectiveWeightsQuery, IReadOnlyList<PerspectiveWeightDto>>,
    IRequestHandler<GetPlanningCyclesQuery, IReadOnlyList<PlanningCycleDto>>,
    IRequestHandler<GetKpiQuarterlyScheduleQuery, IReadOnlyList<KpiQuarterlyScheduleDto>>,
    IRequestHandler<GetKpiVersionsQuery, IReadOnlyList<KpiDefinitionVersion>>,
    IRequestHandler<GetPlanImportBatchesQuery, IReadOnlyList<PlanImportBatch>>
{
    public async Task<IReadOnlyList<PerspectiveWeightDto>> Handle(GetPerspectiveWeightsQuery request, CancellationToken ct)
    {
        var configured = await planRepo.GetPerspectiveWeightsAsync(request.StrategyMapId, request.OrgUnitId, ct);
        if (configured.Count == 4)
        {
            return configured
                .OrderBy(c => c.Perspective)
                .Select(c => new PerspectiveWeightDto(c.Id, c.StrategyMapId, c.Perspective, c.AmharicName, c.EnglishName, c.WeightPercent, c.AllowLocalOverride))
                .ToList();
        }

        return BscBilingualCatalog.Perspectives.Values
            .OrderBy(p => p.Kind)
            .Select(p => new PerspectiveWeightDto(0, request.StrategyMapId, p.Kind, p.AmharicName, p.EnglishName, p.DefaultWeightPercent, true))
            .ToList();
    }

    public async Task<IReadOnlyList<PlanningCycleDto>> Handle(GetPlanningCyclesQuery request, CancellationToken ct)
    {
        var cycles = await planRepo.GetPlanningCyclesAsync(ct);
        return cycles.Select(c => new PlanningCycleDto(
            c.Id, c.CycleCode, c.TitleAm, c.TitleEn, c.EthiopianYearLabel,
            c.StartDate, c.EndDate, c.IsMultiYear, c.CurrentVersionNumber,
            c.WorkflowStatus, c.PublishedAtUtc, c.VersionSnapshots.Count)).ToList();
    }

    public async Task<IReadOnlyList<KpiQuarterlyScheduleDto>> Handle(GetKpiQuarterlyScheduleQuery request, CancellationToken ct)
    {
        var kpis = await readRepo.GetKpisAsync(request.OrgUnitId, null, ct);
        var objs = (await readRepo.GetObjectivesAsync(null, null, ct)).ToDictionary(o => o.Id);
        var qTargets = (await planRepo.ListQuarterlyTargetsAsync(null, request.PlanYearLabel, ct))
            .GroupBy(q => q.KpiDefinitionId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.Id).First());
        var records = await readRepo.GetKpiRecordsAsync(null, null, null, ct);

        return kpis.Select(k =>
        {
            qTargets.TryGetValue(k.Id, out var qt);
            objs.TryGetValue(k.ObjectiveId, out var obj);
            var latestRec = records.Where(r => r.KpiDefinitionId == k.Id).OrderByDescending(r => r.SubmittedAtUtc).FirstOrDefault();
            var ach = latestRec?.AchievementPercent ?? 0m;
            var tier = EnterpriseKpiScoringEngine.ClassifyTier(ach);
            var pLabel = obj is not null
                ? BscBilingualCatalog.GetPerspectiveLabel(obj.Perspective, BscLanguage.Amharic)
                : "General";

            return new KpiQuarterlyScheduleDto(
                k.Id, k.Code, k.Name, k.NameAm, pLabel, k.MeasurementType, k.AggregationMethod, k.Polarity,
                k.WeightPercent, k.FormulaExpression, qt?.PlanYearLabel ?? "2019 EC",
                qt?.BaselineValue ?? k.BaselineValue,
                qt?.Q1Target ?? 0m, qt?.Q2Target ?? 0m, qt?.Q3Target ?? 0m, qt?.Q4Target ?? 0m,
                qt?.HalfYearCumulativeTarget ?? 0m, qt?.AnnualTarget ?? k.AnnualTargetValue,
                qt?.Q1Actual, qt?.Q2Actual, qt?.Q3Actual, qt?.Q4Actual,
                ach, tier, qt?.ResponsibleOwnerName ?? k.ResponsibleOwnerName ?? k.OwnerEmployeeId ?? "ሁሉም");
        }).ToList();
    }

    public Task<IReadOnlyList<KpiDefinitionVersion>> Handle(GetKpiVersionsQuery request, CancellationToken ct) =>
        planRepo.ListKpiVersionsAsync(request.KpiId, ct);

    public Task<IReadOnlyList<PlanImportBatch>> Handle(GetPlanImportBatchesQuery request, CancellationToken ct) =>
        planRepo.ListImportBatchesAsync(ct);
}
