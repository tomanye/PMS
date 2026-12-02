using BSC.Application.Abstractions;
using BSC.Domain.Common;
using BSC.Domain.Organization;
using BSC.Domain.Scorecard;
using Microsoft.Extensions.Logging;
using BSC.Shared;
using FluentValidation;
using MediatR;

namespace BSC.Application.Organization;

// ---------------------------------------------------------------------------
// Repository contract
// ---------------------------------------------------------------------------

public interface IBranchRepository
{
    Task<IReadOnlyList<BranchRegion>> ListRegionsAsync(CancellationToken ct = default);
    Task<BranchRegion?> FindRegionAsync(long id, CancellationToken ct = default);
    Task<bool> RegionCodeExistsAsync(string code, CancellationToken ct = default);
    Task AddRegionAsync(BranchRegion region, CancellationToken ct = default);
    void RemoveRegion(BranchRegion region);

    Task<IReadOnlyList<BranchZone>> ListZonesAsync(long? regionId = null, CancellationToken ct = default);
    Task<BranchZone?> FindZoneAsync(long id, CancellationToken ct = default);
    Task<bool> ZoneCodeExistsAsync(long regionId, string code, CancellationToken ct = default);
    Task AddZoneAsync(BranchZone zone, CancellationToken ct = default);
    void RemoveZone(BranchZone zone);

    Task<PagedResult<Branch>> SearchBranchesAsync(ListQueryRequest query, long? regionId, long? zoneId,
        BranchStatus? status, IReadOnlySet<long>? allowedOrgUnitIds, CancellationToken ct = default);
    Task<Branch?> FindBranchAsync(long id, CancellationToken ct = default);
    Task<Branch?> FindBranchByCodeAsync(string code, CancellationToken ct = default);
    Task<IReadOnlyList<Branch>> ListBranchesForZoneAsync(long zoneId, CancellationToken ct = default);
    Task<IReadOnlyList<Branch>> ListAllActiveBranchesAsync(CancellationToken ct = default);
    Task AddBranchAsync(Branch branch, CancellationToken ct = default);
    void RemoveBranch(Branch branch);

    /// <summary>KPI definitions (with quarterly targets) owned directly by the given org units.</summary>
    Task<IReadOnlyList<KpiDefinition>> ListKpiDefinitionsForOrgUnitsAsync(IReadOnlyCollection<long> orgUnitIds, CancellationToken ct = default);
    Task<KpiQuarterlyTarget?> FindQuarterlyTargetAsync(long kpiDefinitionId, string planYearLabel, CancellationToken ct = default);
    Task AddQuarterlyTargetAsync(KpiQuarterlyTarget target, CancellationToken ct = default);
    Task<IReadOnlyList<KpiPerformanceRecord>> ListKpiRecordsForPeriodAsync(long reportingPeriodId, CancellationToken ct = default);
    Task<IReadOnlyList<KpiDefinition>> ListKpiDefinitionsByIdsAsync(IReadOnlyCollection<long> ids, CancellationToken ct = default);
    Task<ReportingPeriod?> FindReportingPeriodAsync(long id, CancellationToken ct = default);
    Task AddKpiDefinitionAsync(KpiDefinition kpi, CancellationToken ct = default);
}

// ---------------------------------------------------------------------------
// Regions / Zones
// ---------------------------------------------------------------------------

public sealed record CreateRegionCommand(string Code, string Name, string? NameAm, string? CoordinatorEmployeeId, string? Notes)
    : ICommand<long>, IRequirePermission { public string RequiredPermission => BscPermissions.BranchesCreate; }

public sealed class CreateRegionValidator : AbstractValidator<CreateRegionCommand>
{
    public CreateRegionValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
    }
}

public sealed record UpdateRegionCommand(long Id, string Name, string? NameAm, string? CoordinatorEmployeeId, string? Notes)
    : ICommand, IRequirePermission { public string RequiredPermission => BscPermissions.BranchesUpdate; }

public sealed record ArchiveRegionCommand(long Id) : ICommand, IRequirePermission { public string RequiredPermission => BscPermissions.BranchesDelete; }
public sealed record RestoreRegionCommand(long Id) : ICommand, IRequirePermission { public string RequiredPermission => BscPermissions.BranchesUpdate; }

public sealed record CreateZoneCommand(long RegionId, string Code, string Name, string? NameAm, string? ZoneManagerEmployeeId)
    : ICommand<long>, IRequirePermission { public string RequiredPermission => BscPermissions.BranchesCreate; }

public sealed class CreateZoneValidator : AbstractValidator<CreateZoneCommand>
{
    public CreateZoneValidator()
    {
        RuleFor(x => x.RegionId).GreaterThan(0);
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
    }
}

public sealed record UpdateZoneCommand(long Id, string Name, string? NameAm, string? ZoneManagerEmployeeId)
    : ICommand, IRequirePermission { public string RequiredPermission => BscPermissions.BranchesUpdate; }

// ---------------------------------------------------------------------------
// Branches
// ---------------------------------------------------------------------------

public sealed record CreateBranchCommand(
    string BranchCode, string Name, string? NameAm, long ZoneId, long? OrgUnitId,
    BranchOperationalType OperationalType, string? BranchManagerEmployeeId, string? FunctionalManagerEmployeeId,
    string City, string? PhysicalAddress, decimal? Latitude, decimal? Longitude, DateOnly? OpeningDate,
    string? ContactPhone, string? ContactEmail, string? Notes)
    : ICommand<long>, IRequirePermission { public string RequiredPermission => BscPermissions.BranchesCreate; }

public sealed class CreateBranchValidator : AbstractValidator<CreateBranchCommand>
{
    public CreateBranchValidator()
    {
        RuleFor(x => x.BranchCode).NotEmpty().MaximumLength(24);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ZoneId).GreaterThan(0);
        RuleFor(x => x.City).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Latitude).InclusiveBetween(-90m, 90m).When(x => x.Latitude.HasValue);
        RuleFor(x => x.Longitude).InclusiveBetween(-180m, 180m).When(x => x.Longitude.HasValue);
        RuleFor(x => x.ContactEmail).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.ContactEmail));
    }
}

public sealed record UpdateBranchCommand(
    long Id, string Name, string? NameAm, long ZoneId, long? OrgUnitId, BranchOperationalType OperationalType,
    string City, string? PhysicalAddress, decimal? Latitude, decimal? Longitude, DateOnly? OpeningDate,
    string? ContactPhone, string? ContactEmail, string? Notes)
    : ICommand, IRequirePermission { public string RequiredPermission => BscPermissions.BranchesUpdate; }

public sealed record AssignBranchManagementCommand(long Id, string? BranchManagerEmployeeId, string? FunctionalManagerEmployeeId)
    : ICommand, IRequirePermission { public string RequiredPermission => BscPermissions.BranchesUpdate; }

public sealed record ChangeBranchStatusCommand(long Id, BranchStatus NewStatus)
    : ICommand, IRequirePermission { public string RequiredPermission => BscPermissions.BranchesUpdate; }

public sealed record ArchiveBranchCommand(long Id) : ICommand, IRequirePermission { public string RequiredPermission => BscPermissions.BranchesDelete; }
public sealed record RestoreBranchCommand(long Id) : ICommand, IRequirePermission { public string RequiredPermission => BscPermissions.BranchesUpdate; }

public sealed record BranchListItemDto(
    long Id, string BranchCode, string Name, string? NameAm, long ZoneId, string ZoneName, long RegionId, string RegionName,
    BranchStatus Status, BranchOperationalType OperationalType, string City, string? BranchManagerEmployeeId,
    string? FunctionalManagerEmployeeId, long? OrgUnitId, DateOnly? OpeningDate);

public sealed record GetBranchListQuery(ListQueryRequest Filter, long? RegionId = null, long? ZoneId = null, BranchStatus? Status = null)
    : IQuery<PagedResult<BranchListItemDto>>, IRequirePermission { public string RequiredPermission => BscPermissions.BranchesRead; }

public sealed record GetBranchDetailQuery(long BranchId) : IQuery<Branch?>, IRequirePermission { public string RequiredPermission => BscPermissions.BranchesRead; }

public sealed record ListRegionsQuery() : IQuery<IReadOnlyList<BranchRegion>>, IRequirePermission { public string RequiredPermission => BscPermissions.BranchesRead; }
public sealed record ListZonesQuery(long? RegionId) : IQuery<IReadOnlyList<BranchZone>>, IRequirePermission { public string RequiredPermission => BscPermissions.BranchesRead; }

// ---------------------------------------------------------------------------
// Bulk operations across hundreds of branches
// ---------------------------------------------------------------------------

/// <summary>
/// Bulk target assignment: applies one quarterly target set to every KPI definition
/// owned by the selected branches' org units (filtered by zone or explicit branch ids).
/// </summary>
public sealed record BulkAssignBranchTargetsCommand(
    long? ZoneId, IReadOnlyList<long>? BranchIds, string PlanYearLabel,
    decimal? Baseline, decimal Q1, decimal Q2, decimal Q3, decimal Q4, decimal? AnnualOverride,
    string? ResponsibleOwnerName)
    : ICommand<BulkAssignResult>, IRequirePermission { public string RequiredPermission => BscPermissions.BranchesBulkTargets; }

public sealed record BulkAssignResult(int BranchesMatched, int KpiDefinitionsMatched, int TargetsCreated, int TargetsUpdated);

public sealed class BulkAssignBranchTargetsValidator : AbstractValidator<BulkAssignBranchTargetsCommand>
{
    public BulkAssignBranchTargetsValidator()
    {
        RuleFor(x => x.PlanYearLabel).NotEmpty().MaximumLength(80);
        RuleFor(x => x.Q1).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Q2).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Q3).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Q4).GreaterThanOrEqualTo(0);
        RuleFor(x => x.BranchIds).NotEmpty().When(x => !x.ZoneId.HasValue);
        RuleFor(x => x.ZoneId).NotNull().When(x => x.BranchIds is null || x.BranchIds.Count == 0);
    }
}

public sealed record CreateBranchKpiFromTemplateCommand(
    long TemplateKpiDefinitionId, IReadOnlyList<long> BranchIds, string PlanYearLabel,
    decimal Baseline, decimal Q1, decimal Q2, decimal Q3, decimal Q4, decimal? AnnualOverride)
    : ICommand<BulkAssignResult>, IRequirePermission { public string RequiredPermission => BscPermissions.BranchesBulkTargets; }

public sealed class CreateBranchKpiFromTemplateValidator : AbstractValidator<CreateBranchKpiFromTemplateCommand>
{
    public CreateBranchKpiFromTemplateValidator()
    {
        RuleFor(x => x.TemplateKpiDefinitionId).GreaterThan(0);
        RuleFor(x => x.PlanYearLabel).NotEmpty().MaximumLength(80);
        RuleFor(x => x.BranchIds).NotEmpty();
    }
}

// ---------------------------------------------------------------------------
// Branch performance rankings (league tables)
// ---------------------------------------------------------------------------

public sealed record BranchRankingRowDto(
    int Rank, long BranchId, string BranchCode, string BranchName, long ZoneId, string ZoneName,
    long RegionId, string RegionName, int KpiCount, decimal CompositePercent, PerformanceTier Tier,
    decimal Percentile, int? PreviousRank);

public sealed record BranchRankingReportDto(
    long ReportingPeriodId, string PlanYearLabel, string ScopeLabel, int BranchCount,
    IReadOnlyList<BranchRankingRowDto> Rows, decimal EnterpriseAverage, DateTimeOffset GeneratedAtUtc);

public sealed record GetBranchRankingQuery(long ReportingPeriodId, long? RegionId = null, long? ZoneId = null)
    : IQuery<BranchRankingReportDto>, IRequirePermission { public string RequiredPermission => BscPermissions.BranchesRead; }

// ---------------------------------------------------------------------------
// Handlers
// ---------------------------------------------------------------------------

public sealed class BranchCommandHandlers(
    IBranchRepository repo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser,
    ILogger<BranchCommandHandlers> logger)
    : IRequestHandler<CreateRegionCommand, Result<long>>,
      IRequestHandler<UpdateRegionCommand, Result>,
      IRequestHandler<ArchiveRegionCommand, Result>,
      IRequestHandler<RestoreRegionCommand, Result>,
      IRequestHandler<CreateZoneCommand, Result<long>>,
      IRequestHandler<UpdateZoneCommand, Result>,
      IRequestHandler<CreateBranchCommand, Result<long>>,
      IRequestHandler<UpdateBranchCommand, Result>,
      IRequestHandler<AssignBranchManagementCommand, Result>,
      IRequestHandler<ChangeBranchStatusCommand, Result>,
      IRequestHandler<ArchiveBranchCommand, Result>,
      IRequestHandler<RestoreBranchCommand, Result>
{
    private string Actor => currentUser.IsAuthenticated ? currentUser.EmployeeId.Value : "SYSTEM";

    public async Task<Result<long>> Handle(CreateRegionCommand request, CancellationToken ct)
    {
        if (await repo.RegionCodeExistsAsync(request.Code.Trim(), ct))
            return Result<long>.Failure($"A region with code '{request.Code.Trim().ToUpperInvariant()}' already exists.");

        var res = BranchRegion.Create(request.Code, request.Name, request.NameAm, request.CoordinatorEmployeeId, request.Notes, Actor);
        if (res.IsFailure) return Result<long>.Failure(res.Error!);
        await repo.AddRegionAsync(res.Value!, ct);
        await uow.SaveChangesAsync(ct);
        logger.LogInformation("Region {Code} created by {Actor}", res.Value!.Code, Actor);
        return Result<long>.Success(res.Value!.Id);
    }

    public async Task<Result> Handle(UpdateRegionCommand request, CancellationToken ct)
    {
        var region = await repo.FindRegionAsync(request.Id, ct);
        if (region is null) return Result.Failure("Region not found.");
        var res = region.UpdateDetails(request.Name, request.NameAm, request.CoordinatorEmployeeId, request.Notes, Actor);
        if (res.IsFailure) return res;
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> Handle(ArchiveRegionCommand request, CancellationToken ct)
    {
        var region = await repo.FindRegionAsync(request.Id, ct);
        if (region is null) return Result.Failure("Region not found.");
        region.Archive(Actor);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> Handle(RestoreRegionCommand request, CancellationToken ct)
    {
        var region = await repo.FindRegionAsync(request.Id, ct);
        if (region is null) return Result.Failure("Region not found.");
        region.Restore(Actor);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result<long>> Handle(CreateZoneCommand request, CancellationToken ct)
    {
        if (await repo.FindRegionAsync(request.RegionId, ct) is null)
            return Result<long>.Failure("The parent region does not exist.");
        if (await repo.ZoneCodeExistsAsync(request.RegionId, request.Code.Trim(), ct))
            return Result<long>.Failure($"Zone code '{request.Code.Trim().ToUpperInvariant()}' already exists in this region.");

        var res = BranchZone.Create(request.RegionId, request.Code, request.Name, request.NameAm, request.ZoneManagerEmployeeId, Actor);
        if (res.IsFailure) return Result<long>.Failure(res.Error!);
        await repo.AddZoneAsync(res.Value!, ct);
        await uow.SaveChangesAsync(ct);
        return Result<long>.Success(res.Value!.Id);
    }

    public async Task<Result> Handle(UpdateZoneCommand request, CancellationToken ct)
    {
        var zone = await repo.FindZoneAsync(request.Id, ct);
        if (zone is null) return Result.Failure("Zone not found.");
        var res = zone.UpdateDetails(request.Name, request.NameAm, request.ZoneManagerEmployeeId, Actor);
        if (res.IsFailure) return res;
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result<long>> Handle(CreateBranchCommand request, CancellationToken ct)
    {
        var normalizedCode = request.BranchCode.Trim().ToUpperInvariant();
        if (await repo.FindBranchByCodeAsync(normalizedCode, ct) is not null)
            return Result<long>.Failure($"A branch with code '{normalizedCode}' already exists.");
        if (await repo.FindZoneAsync(request.ZoneId, ct) is null)
            return Result<long>.Failure("The parent zone does not exist.");

        var res = Branch.Create(
            request.BranchCode, request.Name, request.NameAm, request.ZoneId, request.OrgUnitId,
            request.OperationalType, request.BranchManagerEmployeeId, request.FunctionalManagerEmployeeId,
            request.City, request.PhysicalAddress, request.Latitude, request.Longitude, request.OpeningDate,
            request.ContactPhone, request.ContactEmail, request.Notes, Actor);
        if (res.IsFailure) return Result<long>.Failure(res.Error!);
        await repo.AddBranchAsync(res.Value!, ct);
        await uow.SaveChangesAsync(ct);
        logger.LogInformation("Branch {Code} registered by {Actor}", normalizedCode, Actor);
        return Result<long>.Success(res.Value!.Id);
    }

    public async Task<Result> Handle(UpdateBranchCommand request, CancellationToken ct)
    {
        var branch = await repo.FindBranchAsync(request.Id, ct);
        if (branch is null) return Result.Failure("Branch not found.");
        var res = branch.UpdateDetails(
            request.Name, request.NameAm, request.ZoneId, request.OrgUnitId, request.OperationalType,
            request.City, request.PhysicalAddress, request.Latitude, request.Longitude, request.OpeningDate,
            request.ContactPhone, request.ContactEmail, request.Notes, Actor);
        if (res.IsFailure) return res;
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> Handle(AssignBranchManagementCommand request, CancellationToken ct)
    {
        var branch = await repo.FindBranchAsync(request.Id, ct);
        if (branch is null) return Result.Failure("Branch not found.");
        var res = branch.AssignManagement(request.BranchManagerEmployeeId, request.FunctionalManagerEmployeeId, Actor);
        if (res.IsFailure) return res;
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> Handle(ChangeBranchStatusCommand request, CancellationToken ct)
    {
        var branch = await repo.FindBranchAsync(request.Id, ct);
        if (branch is null) return Result.Failure("Branch not found.");
        var res = branch.ChangeStatus(request.NewStatus, Actor);
        if (res.IsFailure) return res;
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> Handle(ArchiveBranchCommand request, CancellationToken ct)
    {
        var branch = await repo.FindBranchAsync(request.Id, ct);
        if (branch is null) return Result.Failure("Branch not found.");
        branch.Archive(Actor);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> Handle(RestoreBranchCommand request, CancellationToken ct)
    {
        var branch = await repo.FindBranchAsync(request.Id, ct);
        if (branch is null) return Result.Failure("Branch not found.");
        branch.Restore(Actor);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed class BranchQueryHandlers(IBranchRepository repo, IOrgScopeAccessService orgScope)
    : IRequestHandler<GetBranchListQuery, PagedResult<BranchListItemDto>>,
      IRequestHandler<GetBranchDetailQuery, Branch?>,
      IRequestHandler<GetBranchRankingQuery, BranchRankingReportDto>,
      IRequestHandler<ListRegionsQuery, IReadOnlyList<BranchRegion>>,
      IRequestHandler<ListZonesQuery, IReadOnlyList<BranchZone>>
{
    public Task<IReadOnlyList<BranchRegion>> Handle(ListRegionsQuery request, CancellationToken ct) =>
        repo.ListRegionsAsync(ct);

    public Task<IReadOnlyList<BranchZone>> Handle(ListZonesQuery request, CancellationToken ct) =>
        repo.ListZonesAsync(request.RegionId, ct);

    public async Task<PagedResult<BranchListItemDto>> Handle(GetBranchListQuery request, CancellationToken ct)
    {
        var allowed = await orgScope.GetAccessibleOrgUnitIdsAsync(ct);
        var page = await repo.SearchBranchesAsync(request.Filter, request.RegionId, request.ZoneId, request.Status, allowed, ct);
        var zones = await repo.ListZonesAsync(ct: ct);
        var regions = await repo.ListRegionsAsync(ct);
        var zoneById = zones.ToDictionary(z => z.Id);
        var regionById = regions.ToDictionary(r => r.Id);
        var items = page.Items.Select(b => new BranchListItemDto(
            b.Id, b.BranchCode, b.Name, b.NameAm, b.ZoneId,
            zoneById.TryGetValue(b.ZoneId, out var z) ? z.Name : $"Zone {b.ZoneId}",
            z is not null ? z.RegionId : 0,
            z is not null && regionById.TryGetValue(z.RegionId, out var r) ? r.Name : $"Region {z?.RegionId}",
            b.BranchStatus, b.OperationalType, b.City, b.BranchManagerEmployeeId, b.FunctionalManagerEmployeeId,
            b.OrgUnitId, b.OpeningDate)).ToList();
        return new PagedResult<BranchListItemDto>(items, page.TotalCount, page.Page, page.PageSize);
    }

    public Task<Branch?> Handle(GetBranchDetailQuery request, CancellationToken ct) =>
        repo.FindBranchAsync(request.BranchId, ct);

    public async Task<BranchRankingReportDto> Handle(GetBranchRankingQuery request, CancellationToken ct)
    {
        var period = await repo.FindReportingPeriodAsync(request.ReportingPeriodId, ct)
                     ?? throw new InvalidOperationException("Reporting period not found.");
        var records = await repo.ListKpiRecordsForPeriodAsync(request.ReportingPeriodId, ct);
        var kpiIds = records.Select(r => r.KpiDefinitionId).Distinct().ToList();
        var kpis = (await repo.ListKpiDefinitionsByIdsAsync(kpiIds, ct)).ToDictionary(k => k.Id);

        // Composite = weight-percent-weighted mean of KPI achievements per branch org unit.
        var byOrg = new Dictionary<long, (decimal WeightedSum, decimal WeightTotal, int Count)>();
        foreach (var rec in records)
        {
            if (!kpis.TryGetValue(rec.KpiDefinitionId, out var kpi)) continue;
            if (rec.ApprovalStatus == ApprovalStatus.Rejected) continue;
            byOrg.TryGetValue(rec.OrgUnitId, out var bucket);
            var weight = kpi.WeightPercent <= 0 ? 1m : kpi.WeightPercent;
            var weightedAchievement = rec.AchievementPercent * weight;
            byOrg[rec.OrgUnitId] = (bucket.WeightedSum + weightedAchievement, bucket.WeightTotal + weight, bucket.Count + 1);
        }

        var branches = await repo.ListAllActiveBranchesAsync(ct);
        var zones = (await repo.ListZonesAsync(ct: ct)).ToDictionary(z => z.Id);
        var regions = (await repo.ListRegionsAsync(ct)).ToDictionary(r => r.Id);
        var regionFilter = request.RegionId;
        var zoneIds = request.ZoneId.HasValue
            ? [request.ZoneId.Value]
            : zones.Values.Where(z => !regionFilter.HasValue || z.RegionId == regionFilter.Value).Select(z => z.Id).ToHashSet();

        var rows = new List<(Branch Branch, decimal Composite, int KpiCount)>();
        foreach (var branch in branches)
        {
            if (!zoneIds.Contains(branch.ZoneId)) continue;
            if (!branch.OrgUnitId.HasValue || !byOrg.TryGetValue(branch.OrgUnitId.Value, out var agg)) continue;
            if (agg.WeightTotal <= 0) continue;
            rows.Add((branch, decimal.Round(agg.WeightedSum / agg.WeightTotal, 2), agg.Count));
        }

        var ordered = rows.OrderByDescending(r => r.Composite).ToList();
        var enterpriseAverage = ordered.Count == 0 ? 0m : decimal.Round(ordered.Average(r => r.Composite), 2);
        var result = new List<BranchRankingRowDto>();
        for (int i = 0; i < ordered.Count; i++)
        {
            var (branch, composite, kpiCount) = ordered[i];
            zones.TryGetValue(branch.ZoneId, out var zone);
            var regionName = zone is not null && regions.TryGetValue(zone.RegionId, out var rg) ? rg.Name : $"Region {zone?.RegionId}";
            var percentile = ordered.Count <= 1 ? 100m : decimal.Round((ordered.Count - 1 - i) * 100m / (ordered.Count - 1), 1);
            result.Add(new BranchRankingRowDto(
                i + 1, branch.Id, branch.BranchCode, branch.Name, branch.ZoneId,
                zone?.Name ?? $"Zone {branch.ZoneId}", zone?.RegionId ?? 0, regionName,
                kpiCount, composite, EnterpriseKpiScoringEngine.ClassifyTier(composite), percentile, null));
        }

        var scopeLabel = request.ZoneId.HasValue
            ? $"Zone: {zones.GetValueOrDefault(request.ZoneId.Value)?.Name ?? request.ZoneId.Value.ToString()}"
            : regionFilter.HasValue
                ? $"Region: {regions.GetValueOrDefault(regionFilter.Value)?.Name ?? regionFilter.Value.ToString()}"
                : "Enterprise";
        return new BranchRankingReportDto(request.ReportingPeriodId, period.FiscalYearLabel, scopeLabel,
            result.Count, result, enterpriseAverage, DateTimeOffset.UtcNow);
    }
}

// ---------------------------------------------------------------------------
// Bulk target assignment handler
// ---------------------------------------------------------------------------

public sealed class BranchBulkAssignmentHandlers(
    IBranchRepository repo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser,
    IMetricsCollector metrics,
    ILogger<BranchBulkAssignmentHandlers> logger)
    : IRequestHandler<BulkAssignBranchTargetsCommand, Result<BulkAssignResult>>,
      IRequestHandler<CreateBranchKpiFromTemplateCommand, Result<BulkAssignResult>>
{
    private string Actor => currentUser.IsAuthenticated ? currentUser.EmployeeId.Value : "SYSTEM";

    public async Task<Result<BulkAssignResult>> Handle(BulkAssignBranchTargetsCommand request, CancellationToken ct)
    {
        var branches = await ResolveBranchesAsync(request.ZoneId, request.BranchIds, ct);
        if (branches.Count == 0)
            return Result<BulkAssignResult>.Failure("No active branches matched the selected zone/branch filter.");

        var orgUnitIds = branches.Where(b => b.OrgUnitId.HasValue).Select(b => b.OrgUnitId!.Value).ToList();
        if (orgUnitIds.Count == 0)
            return Result<BulkAssignResult>.Failure("None of the selected branches are linked to an organizational unit.");

        var kpis = await repo.ListKpiDefinitionsForOrgUnitsAsync(orgUnitIds, ct);
        int created = 0, updated = 0;
        foreach (var kpi in kpis)
        {
            var existing = await repo.FindQuarterlyTargetAsync(kpi.Id, request.PlanYearLabel, ct);
            var annual = request.AnnualOverride ?? request.Q1 + request.Q2 + request.Q3 + request.Q4;
            if (existing is null)
            {
                var target = KpiQuarterlyTarget.Create(kpi.Id, request.PlanYearLabel, request.Baseline ?? kpi.BaselineValue,
                    request.Q1, request.Q2, request.Q3, request.Q4,
                    request.Q1 + request.Q2, annual, request.ResponsibleOwnerName, Actor);
                if (target.IsFailure) continue;
                await repo.AddQuarterlyTargetAsync(target.Value!, ct);
                created++;
            }
            else
            {
                existing.UpdateTargets(request.Baseline ?? existing.BaselineValue, request.Q1, request.Q2, request.Q3, request.Q4,
                    request.Q1 + request.Q2, annual, request.ResponsibleOwnerName, Actor);
                updated++;
            }
        }

        metrics.BulkTargetsAssigned(kpis.Count);
        await uow.SaveChangesAsync(ct);
        logger.LogInformation("Bulk branch targets: {Branches} branches, {Kpis} KPIs, {Created} created / {Updated} updated by {Actor}",
            branches.Count, kpis.Count, created, updated, Actor);
        return Result<BulkAssignResult>.Success(new BulkAssignResult(branches.Count, kpis.Count, created, updated));
    }

    public async Task<Result<BulkAssignResult>> Handle(CreateBranchKpiFromTemplateCommand request, CancellationToken ct)
    {
        var template = (await repo.ListKpiDefinitionsByIdsAsync([request.TemplateKpiDefinitionId], ct)).FirstOrDefault();
        if (template is null) return Result<BulkAssignResult>.Failure("The template KPI definition does not exist.");

        int createdTargets = 0, branchesMatched = 0;
        var branches = new List<Branch>();
        foreach (var id in request.BranchIds.Distinct())
        {
            var branch = await repo.FindBranchAsync(id, ct);
            if (branch is not null && branch.IsOperational) branches.Add(branch);
        }
        branchesMatched = branches.Count;

        foreach (var branch in branches)
        {
            if (!branch.OrgUnitId.HasValue) continue;
            var code = $"{template.Code}-{branch.BranchCode}";
            var kpiRes = KpiDefinition.Create(
                code.Length > 32 ? code[..32] : code,
                $"{template.Name} - {branch.Name}",
                template.ObjectiveId, branch.OrgUnitId.Value, template.HierarchyLevel,
                template.UnitOfMeasure, template.Polarity, template.InverseCalcMode,
                template.ReportingFrequency, template.WeightPercent, request.Baseline,
                request.AnnualOverride ?? request.Q1 + request.Q2 + request.Q3 + request.Q4,
                template.OwnerEmployeeId, null, null, template.FormulaDescription, null, null);
            if (kpiRes.IsFailure) continue;
            var kpi = kpiRes.Value!;
            await repo.AddKpiDefinitionAsync(kpi, ct);
            var target = KpiQuarterlyTarget.Create(kpi.Id, request.PlanYearLabel, request.Baseline,
                request.Q1, request.Q2, request.Q3, request.Q4, request.Q1 + request.Q2,
                request.AnnualOverride ?? request.Q1 + request.Q2 + request.Q3 + request.Q4, null, Actor);
            if (target.IsFailure) continue;
            await repo.AddQuarterlyTargetAsync(target.Value!, ct);
            createdTargets++;
        }

        await uow.SaveChangesAsync(ct);
        logger.LogInformation("Branch KPI template rollout: {Branches} branches matched, {Created} KPI+target rows created by {Actor}",
            branchesMatched, createdTargets, Actor);
        return Result<BulkAssignResult>.Success(new BulkAssignResult(branchesMatched, createdTargets, createdTargets, 0));
    }

    private async Task<IReadOnlyList<Branch>> ResolveBranchesAsync(long? zoneId, IReadOnlyList<long>? branchIds, CancellationToken ct)
    {
        if (branchIds is { Count: > 0 })
        {
            var picked = new List<Branch>();
            foreach (var id in branchIds.Distinct())
            {
                var b = await repo.FindBranchAsync(id, ct);
                if (b is not null && b.Status == RecordStatus.Active) picked.Add(b);
            }
            return picked;
        }
        if (zoneId.HasValue)
            return (await repo.ListBranchesForZoneAsync(zoneId.Value, ct)).Where(b => b.Status == RecordStatus.Active).ToList();
        return (await repo.ListAllActiveBranchesAsync(ct)).Where(b => b.Status == RecordStatus.Active).ToList();
    }
}
