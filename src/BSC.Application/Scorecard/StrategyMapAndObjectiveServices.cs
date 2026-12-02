using BSC.Application.Abstractions;
using BSC.Domain.Governance;
using BSC.Domain.Scorecard;
using BSC.Shared;
using FluentValidation;
using MediatR;

namespace BSC.Application.Scorecard;

public interface IStrategyMapAndObjectiveRepository
{
    Task<PagedResult<StrategyMap>> SearchStrategyMapsAsync(
        ListQueryRequest query,
        long? orgUnitId,
        CancellationToken ct = default,
        IReadOnlyCollection<long>? allowedOrgUnitIds = null);
    Task<StrategyMap?> FindStrategyMapWithDetailsAsync(long id, CancellationToken ct = default);
    Task AddStrategyMapAsync(StrategyMap map, CancellationToken ct = default);
    Task<int> CountMapObjectivesAsync(long strategyMapId, CancellationToken ct = default);
    void RemoveStrategyMap(StrategyMap map);

    Task<PagedResult<StrategicObjective>> SearchObjectivesAsync(
        ListQueryRequest query,
        long? orgUnitId,
        PerspectiveKind? perspective,
        long? strategyMapId,
        CancellationToken ct = default,
        IReadOnlyCollection<long>? allowedOrgUnitIds = null);
    Task<StrategicObjective?> FindObjectiveAsync(long id, CancellationToken ct = default);
    Task AddObjectiveAsync(StrategicObjective objective, CancellationToken ct = default);
    Task<(int Kpis, int Initiatives, int Risks, int CascadeLinks)> CountObjectiveDependentsAsync(long objectiveId, CancellationToken ct = default);
    void RemoveObjective(StrategicObjective objective);
    Task<IReadOnlyList<AuditLogEntry>> GetAuditHistoryAsync(string entityName, long entityId, CancellationToken ct = default);
}

public sealed record StrategyMapSummaryDto(
    long Id,
    string MapCode,
    string Title,
    string PrimaryTheme,
    long OrgUnitId,
    string OrgUnitName,
    OrgHierarchyLevel HierarchyLevel,
    string FiscalYearLabel,
    bool IsActiveBlueprint,
    int ObjectiveCount,
    int CauseLinkCount,
    bool CoversAllFourPerspectives);

public sealed record CauseLinkDto(long Id, long FromObjectiveId, string FromCode, string FromTitle, long ToObjectiveId, string ToCode, string ToTitle, string? HypothesisNote);

public sealed record StrategyMapDesignerDto(
    long Id,
    string MapCode,
    string Title,
    string VisionStatement,
    string MissionStatement,
    string PrimaryTheme,
    IReadOnlyList<ObjectiveSummaryDto> Objectives,
    IReadOnlyList<CauseLinkDto> CauseLinks);

public sealed record StrategyMapEditDto(
    long Id,
    string MapCode,
    string Title,
    string? TitleAm,
    string VisionStatement,
    string? VisionStatementAm,
    string MissionStatement,
    string? MissionStatementAm,
    string PrimaryTheme,
    long OrgUnitId,
    string OrgUnitName,
    string CostCenter,
    OrgHierarchyLevel HierarchyLevel,
    SemiAnnualPeriod Period,
    string? OwnerEmployeeId,
    string? EthiopianYearLabel,
    PlanWorkflowStatus PlanStatus,
    string FiscalYearLabel,
    bool IsActiveBlueprint,
    bool IsArchived,
    int ObjectiveCount,
    int CauseLinkCount,
    bool CoversAllFourPerspectives);

public sealed record ObjectiveSummaryDto(
    long Id,
    long StrategyMapId,
    string Code,
    string Title,
    string? Description,
    PerspectiveKind Perspective,
    long OrgUnitId,
    string OrgUnitName,
    OrgHierarchyLevel HierarchyLevel,
    string? OwnerEmployeeId,
    decimal WeightPercent,
    decimal TargetScore,
    decimal ActualScorePercent,
    string TrafficLightStatus,
    int KpiCount,
    bool IsArchived,
    StrategicPriority Priority = StrategicPriority.Medium,
    DateOnly? StartDate = null,
    DateOnly? EndDate = null,
    ApprovalStatus ApprovalStatus = ApprovalStatus.Draft,
    string? ReviewedBy = null);

public sealed record ObjectiveEditDto(
    long Id,
    long StrategyMapId,
    string StrategyMapTitle,
    string Code,
    string Title,
    string? TitleAm,
    string? Description,
    string? DescriptionAm,
    PerspectiveKind Perspective,
    long OrgUnitId,
    string OrgUnitName,
    OrgHierarchyLevel HierarchyLevel,
    string? OwnerEmployeeId,
    string? ResponsibleOwnerName,
    bool IsSupportingObjective,
    decimal WeightPercent,
    decimal TargetScore,
    decimal ActualScorePercent,
    string TrafficLightStatus,
    int KpiCount,
    bool IsArchived,
    StrategicPriority Priority = StrategicPriority.Medium,
    DateOnly? StartDate = null,
    DateOnly? EndDate = null,
    ApprovalStatus ApprovalStatus = ApprovalStatus.Draft,
    string? ReviewedBy = null,
    DateTime? ReviewedAtUtc = null,
    string? ReviewerComments = null);

public sealed record ObjectiveDetailDto(
    ObjectiveSummaryDto Summary,
    IReadOnlyList<AuditLogEntry> AuditHistory);

// --- Strategy Map CRUD ---
public sealed record CreateStrategyMapCommand(
    string MapCode,
    string Title,
    string VisionStatement,
    string MissionStatement,
    string PrimaryTheme,
    long OrgUnitId,
    string CostCenter,
    OrgHierarchyLevel HierarchyLevel,
    SemiAnnualPeriod Period,
    string? OwnerEmployeeId) : ICommand<long>, IRequirePermission
{
    public string RequiredPermission => BscPermissions.StrategyMapsCreate;
}

public sealed class CreateStrategyMapValidator : AbstractValidator<CreateStrategyMapCommand>
{
    public CreateStrategyMapValidator()
    {
        RuleFor(x => x.MapCode).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.VisionStatement).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.OrgUnitId).GreaterThan(0);
    }
}

public sealed class CreateStrategyMapHandler(
    IStrategyMapAndObjectiveRepository repo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser,
    IOrgScopeAccessService orgScope) : IRequestHandler<CreateStrategyMapCommand, Result<long>>
{
    public async Task<Result<long>> Handle(CreateStrategyMapCommand request, CancellationToken ct)
    {
        if (!await orgScope.CanAccessOrgUnitAsync(request.OrgUnitId, ct))
            return Result<long>.Failure("Access denied: selected organizational unit is outside your assigned scope.");

        var fy = FiscalYearRange.FromDate(DateOnly.FromDateTime(DateTime.UtcNow));
        var map = StrategyMap.Create(
            request.MapCode, request.Title, request.VisionStatement, request.MissionStatement,
            request.PrimaryTheme, request.OrgUnitId, request.CostCenter, request.HierarchyLevel,
            fy, request.Period, request.OwnerEmployeeId, null, currentUser.EmployeeId.Value);

        if (map.IsFailure) return Result<long>.Failure(map.Error!);
        await repo.AddStrategyMapAsync(map.Value!, ct);
        await uow.SaveChangesAsync(ct);
        return Result<long>.Success(map.Value!.Id);
    }
}

public sealed record UpdateStrategyMapCommand(long Id, string Title, string VisionStatement, string MissionStatement, string PrimaryTheme, bool IsActiveBlueprint) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.StrategyMapsUpdate;
}

public sealed class UpdateStrategyMapHandler(
    IStrategyMapAndObjectiveRepository repo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser,
    IOrgScopeAccessService orgScope)
    : IRequestHandler<UpdateStrategyMapCommand, Result>
{
    public async Task<Result> Handle(UpdateStrategyMapCommand request, CancellationToken ct)
    {
        var map = await repo.FindStrategyMapWithDetailsAsync(request.Id, ct);
        if (map is null) return Result.Failure("Strategy map not found.");
        if (!await orgScope.CanAccessOrgUnitAsync(map.OrgUnitId, ct))
            return Result.Failure("Access denied: strategy map belongs to an organizational unit outside your scope.");

        var res = map.UpdateDetails(request.Title, request.VisionStatement, request.MissionStatement, request.PrimaryTheme, request.IsActiveBlueprint, currentUser.EmployeeId.Value);
        if (res.IsFailure) return res;
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed record UpdateStrategyMapFullCommand(
    long Id,
    string Title,
    string? TitleAm,
    string VisionStatement,
    string? VisionStatementAm,
    string MissionStatement,
    string? MissionStatementAm,
    string PrimaryTheme,
    long OrgUnitId,
    string CostCenter,
    OrgHierarchyLevel HierarchyLevel,
    SemiAnnualPeriod Period,
    string? OwnerEmployeeId,
    string? EthiopianYearLabel,
    PlanWorkflowStatus PlanStatus,
    bool IsActiveBlueprint) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.StrategyMapsUpdate;
}

public sealed class UpdateStrategyMapFullValidator : AbstractValidator<UpdateStrategyMapFullCommand>
{
    public UpdateStrategyMapFullValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.VisionStatement).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.MissionStatement).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.PrimaryTheme).NotEmpty().MaximumLength(200);
        RuleFor(x => x.OrgUnitId).GreaterThan(0);
    }
}

public sealed class UpdateStrategyMapFullHandler(
    IStrategyMapAndObjectiveRepository repo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser,
    IOrgScopeAccessService orgScope)
    : IRequestHandler<UpdateStrategyMapFullCommand, Result>
{
    public async Task<Result> Handle(UpdateStrategyMapFullCommand request, CancellationToken ct)
    {
        var map = await repo.FindStrategyMapWithDetailsAsync(request.Id, ct);
        if (map is null) return Result.Failure("Strategy map not found.");
        if (!await orgScope.CanAccessOrgUnitAsync(map.OrgUnitId, ct) || !await orgScope.CanAccessOrgUnitAsync(request.OrgUnitId, ct))
            return Result.Failure("Access denied: organizational unit is outside your assigned scope.");

        var res = map.UpdateFull(
            request.Title, request.TitleAm, request.VisionStatement, request.VisionStatementAm,
            request.MissionStatement, request.MissionStatementAm, request.PrimaryTheme,
            request.OrgUnitId, request.CostCenter, request.HierarchyLevel, request.Period,
            request.OwnerEmployeeId, request.EthiopianYearLabel, request.PlanStatus,
            request.IsActiveBlueprint, currentUser.EmployeeId.Value);
        if (res.IsFailure) return res;
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed record ArchiveStrategyMapCommand(long Id) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.StrategyMapsDelete;
}

public sealed class ArchiveStrategyMapHandler(
    IStrategyMapAndObjectiveRepository repo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser,
    IOrgScopeAccessService orgScope)
    : IRequestHandler<ArchiveStrategyMapCommand, Result>
{
    public async Task<Result> Handle(ArchiveStrategyMapCommand request, CancellationToken ct)
    {
        var map = await repo.FindStrategyMapWithDetailsAsync(request.Id, ct);
        if (map is null) return Result.Failure("Strategy map not found.");
        if (!await orgScope.CanAccessOrgUnitAsync(map.OrgUnitId, ct))
            return Result.Failure("Access denied: strategy map belongs to an organizational unit outside your scope.");
        map.Archive(currentUser.EmployeeId.Value);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed record RestoreStrategyMapCommand(long Id) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.StrategyMapsDelete;
}

public sealed class RestoreStrategyMapHandler(
    IStrategyMapAndObjectiveRepository repo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser,
    IOrgScopeAccessService orgScope)
    : IRequestHandler<RestoreStrategyMapCommand, Result>
{
    public async Task<Result> Handle(RestoreStrategyMapCommand request, CancellationToken ct)
    {
        var map = await repo.FindStrategyMapWithDetailsAsync(request.Id, ct);
        if (map is null) return Result.Failure("Strategy map not found.");
        if (!await orgScope.CanAccessOrgUnitAsync(map.OrgUnitId, ct))
            return Result.Failure("Access denied: strategy map belongs to an organizational unit outside your scope.");
        map.Restore(currentUser.EmployeeId.Value);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed record DeleteStrategyMapCommand(long Id) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.StrategyMapsDelete;
}

public sealed class DeleteStrategyMapHandler(
    IStrategyMapAndObjectiveRepository repo,
    IUnitOfWork uow,
    IOrgScopeAccessService orgScope)
    : IRequestHandler<DeleteStrategyMapCommand, Result>
{
    public async Task<Result> Handle(DeleteStrategyMapCommand request, CancellationToken ct)
    {
        var map = await repo.FindStrategyMapWithDetailsAsync(request.Id, ct);
        if (map is null) return Result.Failure("Strategy map not found.");
        if (!await orgScope.CanAccessOrgUnitAsync(map.OrgUnitId, ct))
            return Result.Failure("Access denied: strategy map belongs to an organizational unit outside your scope.");

        var objCount = await repo.CountMapObjectivesAsync(request.Id, ct);
        if (objCount > 0)
            return Result.Failure($"Cannot delete Strategy Map '{map.MapCode}' while {objCount} objective(s) depend on it. Archive it or remove child objectives first.");

        repo.RemoveStrategyMap(map);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed record AddCauseEffectLinkCommand(long StrategyMapId, long FromObjectiveId, long ToObjectiveId, string? HypothesisNote) : ICommand<long>, IRequirePermission
{
    public string RequiredPermission => BscPermissions.StrategyMapsUpdate;
}

public sealed class AddCauseEffectLinkHandler(
    IStrategyMapAndObjectiveRepository repo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser,
    IOrgScopeAccessService orgScope)
    : IRequestHandler<AddCauseEffectLinkCommand, Result<long>>
{
    public async Task<Result<long>> Handle(AddCauseEffectLinkCommand request, CancellationToken ct)
    {
        var map = await repo.FindStrategyMapWithDetailsAsync(request.StrategyMapId, ct);
        if (map is null) return Result<long>.Failure("Strategy map not found.");
        if (!await orgScope.CanAccessOrgUnitAsync(map.OrgUnitId, ct))
            return Result<long>.Failure("Access denied: strategy map belongs to an organizational unit outside your scope.");

        var res = map.AddCauseLink(request.FromObjectiveId, request.ToObjectiveId, request.HypothesisNote, currentUser.EmployeeId.Value);
        if (res.IsFailure) return Result<long>.Failure(res.Error!);
        await uow.SaveChangesAsync(ct);
        return Result<long>.Success(res.Value!.Id);
    }
}

// --- Strategic Objective CRUD ---
public sealed record CreateObjectiveCommand(
    long StrategyMapId,
    string Code,
    string Title,
    PerspectiveKind Perspective,
    long OrgUnitId,
    OrgHierarchyLevel HierarchyLevel,
    decimal WeightPercent,
    string? OwnerEmployeeId,
    string? Description,
    StrategicPriority Priority = StrategicPriority.Medium,
    DateOnly? StartDate = null,
    DateOnly? EndDate = null) : ICommand<long>, IRequirePermission
{
    public string RequiredPermission => BscPermissions.ObjectivesCreate;
}

public sealed class CreateObjectiveValidator : AbstractValidator<CreateObjectiveCommand>
{
    public CreateObjectiveValidator()
    {
        RuleFor(x => x.StrategyMapId).GreaterThan(0);
        RuleFor(x => x.OrgUnitId).GreaterThan(0);
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Title).NotEmpty().MaximumLength(250);
        RuleFor(x => x.WeightPercent).InclusiveBetween(0, 100);
        RuleFor(x => x.EndDate)
            .GreaterThanOrEqualTo(x => x.StartDate!.Value)
            .When(x => x.StartDate.HasValue && x.EndDate.HasValue)
            .WithMessage("Objective end date cannot precede start date.");
    }
}

public sealed class CreateObjectiveHandler(
    IStrategyMapAndObjectiveRepository repo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser,
    IOrgScopeAccessService orgScope)
    : IRequestHandler<CreateObjectiveCommand, Result<long>>
{
    public async Task<Result<long>> Handle(CreateObjectiveCommand request, CancellationToken ct)
    {
        if (!await orgScope.CanAccessOrgUnitAsync(request.OrgUnitId, ct))
            return Result<long>.Failure("Access denied: selected organizational unit is outside your assigned scope.");

        var created = StrategicObjective.Create(
            request.StrategyMapId, null, request.Code, request.Title, request.Perspective,
            request.OrgUnitId, request.HierarchyLevel, request.WeightPercent,
            request.OwnerEmployeeId, request.Description, currentUser.EmployeeId.Value,
            request.Priority, request.StartDate, request.EndDate);

        if (created.IsFailure) return Result<long>.Failure(created.Error!);
        await repo.AddObjectiveAsync(created.Value!, ct);
        await uow.SaveChangesAsync(ct);
        return Result<long>.Success(created.Value!.Id);
    }
}

public sealed record UpdateObjectiveCommand(long Id, string Title, PerspectiveKind Perspective, decimal WeightPercent, decimal TargetScore, string? OwnerEmployeeId, string? Description) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.ObjectivesUpdate;
}

public sealed class UpdateObjectiveHandler(
    IStrategyMapAndObjectiveRepository repo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser,
    IOrgScopeAccessService orgScope)
    : IRequestHandler<UpdateObjectiveCommand, Result>
{
    public async Task<Result> Handle(UpdateObjectiveCommand request, CancellationToken ct)
    {
        var obj = await repo.FindObjectiveAsync(request.Id, ct);
        if (obj is null) return Result.Failure("Strategic objective not found.");
        if (!await orgScope.CanAccessOrgUnitAsync(obj.OrgUnitId, ct))
            return Result.Failure("Access denied: strategic objective belongs to an organizational unit outside your scope.");

        var res = obj.Update(request.Title, request.Perspective, request.WeightPercent, request.TargetScore, request.OwnerEmployeeId, request.Description, currentUser.EmployeeId.Value);
        if (res.IsFailure) return res;
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed record UpdateObjectiveFullCommand(
    long Id,
    long StrategyMapId,
    string Title,
    string? TitleAm,
    PerspectiveKind Perspective,
    long OrgUnitId,
    OrgHierarchyLevel HierarchyLevel,
    decimal WeightPercent,
    decimal TargetScore,
    string? OwnerEmployeeId,
    string? ResponsibleOwnerName,
    string? Description,
    string? DescriptionAm,
    bool IsSupportingObjective,
    StrategicPriority? Priority = null,
    DateOnly? StartDate = null,
    DateOnly? EndDate = null) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.ObjectivesUpdate;
}

public sealed class UpdateObjectiveFullValidator : AbstractValidator<UpdateObjectiveFullCommand>
{
    public UpdateObjectiveFullValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);
        RuleFor(x => x.StrategyMapId).GreaterThan(0);
        RuleFor(x => x.OrgUnitId).GreaterThan(0);
        RuleFor(x => x.Title).NotEmpty().MaximumLength(250);
        RuleFor(x => x.WeightPercent).InclusiveBetween(0, 100);
        RuleFor(x => x.TargetScore).InclusiveBetween(0, 200);
        RuleFor(x => x.EndDate)
            .GreaterThanOrEqualTo(x => x.StartDate!.Value)
            .When(x => x.StartDate.HasValue && x.EndDate.HasValue)
            .WithMessage("Objective end date cannot precede start date.");
    }
}

public sealed class UpdateObjectiveFullHandler(
    IStrategyMapAndObjectiveRepository repo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser,
    IOrgScopeAccessService orgScope)
    : IRequestHandler<UpdateObjectiveFullCommand, Result>
{
    public async Task<Result> Handle(UpdateObjectiveFullCommand request, CancellationToken ct)
    {
        var obj = await repo.FindObjectiveAsync(request.Id, ct);
        if (obj is null) return Result.Failure("Strategic objective not found.");
        if (!await orgScope.CanAccessOrgUnitAsync(obj.OrgUnitId, ct) || !await orgScope.CanAccessOrgUnitAsync(request.OrgUnitId, ct))
            return Result.Failure("Access denied: organizational unit is outside your assigned scope.");

        var res = obj.UpdateFull(
            request.StrategyMapId, request.Title, request.TitleAm, request.Perspective,
            request.OrgUnitId, request.HierarchyLevel, request.WeightPercent, request.TargetScore,
            request.OwnerEmployeeId, request.ResponsibleOwnerName, request.Description,
            request.DescriptionAm, request.IsSupportingObjective, currentUser.EmployeeId.Value,
            request.Priority, request.StartDate, request.EndDate);
        if (res.IsFailure) return res;
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed record ReviewObjectiveCommand(long Id, bool Approve, string? Comments = null) : ICommand, IRequirePermission
{
    public string RequiredPermission => Approve ? BscPermissions.ObjectivesApprove : BscPermissions.ObjectivesReject;
}

public sealed class ReviewObjectiveHandler(
    IStrategyMapAndObjectiveRepository repo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser,
    IOrgScopeAccessService orgScope)
    : IRequestHandler<ReviewObjectiveCommand, Result>
{
    public async Task<Result> Handle(ReviewObjectiveCommand request, CancellationToken ct)
    {
        var obj = await repo.FindObjectiveAsync(request.Id, ct);
        if (obj is null) return Result.Failure("Strategic objective not found.");
        if (!await orgScope.CanAccessOrgUnitAsync(obj.OrgUnitId, ct))
            return Result.Failure("Access denied: strategic objective belongs to an organizational unit outside your scope.");

        if (request.Approve)
            obj.Approve(currentUser.EmployeeId.Value, request.Comments);
        else
            obj.Reject(currentUser.EmployeeId.Value, request.Comments ?? "Returned for revision.");

        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed record ArchiveObjectiveCommand(long Id) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.ObjectivesDelete;
}

public sealed class ArchiveObjectiveHandler(
    IStrategyMapAndObjectiveRepository repo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser,
    IOrgScopeAccessService orgScope)
    : IRequestHandler<ArchiveObjectiveCommand, Result>
{
    public async Task<Result> Handle(ArchiveObjectiveCommand request, CancellationToken ct)
    {
        var obj = await repo.FindObjectiveAsync(request.Id, ct);
        if (obj is null) return Result.Failure("Strategic objective not found.");
        if (!await orgScope.CanAccessOrgUnitAsync(obj.OrgUnitId, ct))
            return Result.Failure("Access denied: strategic objective belongs to an organizational unit outside your scope.");
        obj.Archive(currentUser.EmployeeId.Value);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed record RestoreObjectiveCommand(long Id) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.ObjectivesDelete;
}

public sealed class RestoreObjectiveHandler(
    IStrategyMapAndObjectiveRepository repo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser,
    IOrgScopeAccessService orgScope)
    : IRequestHandler<RestoreObjectiveCommand, Result>
{
    public async Task<Result> Handle(RestoreObjectiveCommand request, CancellationToken ct)
    {
        var obj = await repo.FindObjectiveAsync(request.Id, ct);
        if (obj is null) return Result.Failure("Strategic objective not found.");
        if (!await orgScope.CanAccessOrgUnitAsync(obj.OrgUnitId, ct))
            return Result.Failure("Access denied: strategic objective belongs to an organizational unit outside your scope.");
        obj.Restore(currentUser.EmployeeId.Value);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed record DeleteObjectiveCommand(long Id) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.ObjectivesDelete;
}

public sealed class DeleteObjectiveHandler(
    IStrategyMapAndObjectiveRepository repo,
    IUnitOfWork uow,
    IOrgScopeAccessService orgScope)
    : IRequestHandler<DeleteObjectiveCommand, Result>
{
    public async Task<Result> Handle(DeleteObjectiveCommand request, CancellationToken ct)
    {
        var obj = await repo.FindObjectiveAsync(request.Id, ct);
        if (obj is null) return Result.Failure("Strategic objective not found.");
        if (!await orgScope.CanAccessOrgUnitAsync(obj.OrgUnitId, ct))
            return Result.Failure("Access denied: strategic objective belongs to an organizational unit outside your scope.");

        var deps = await repo.CountObjectiveDependentsAsync(request.Id, ct);
        if (deps.Kpis > 0 || deps.Initiatives > 0 || deps.Risks > 0 || deps.CascadeLinks > 0)
        {
            return Result.Failure(
                $"Cannot delete objective '{obj.Code}' while linked to {deps.Kpis} KPI(s), {deps.Initiatives} initiative(s), {deps.Risks} risk(s), and {deps.CascadeLinks} cascade link(s). Archive it or remove dependents first.");
        }

        repo.RemoveObjective(obj);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}

// --- Queries ---
public sealed record SearchStrategyMapsQuery(ListQueryRequest Filter, long? OrgUnitId = null) : IQuery<PagedResult<StrategyMapSummaryDto>>, IRequireAnyPermission
{
    public IReadOnlyList<string> RequiredPermissions => [BscPermissions.StrategyMapsRead, BscPermissions.ObjectivesRead, BscPermissions.DashboardView];
}
public sealed record GetStrategyMapEditQuery(long StrategyMapId) : IQuery<StrategyMapEditDto?>, IRequirePermission
{
    public string RequiredPermission => BscPermissions.StrategyMapsRead;
}
public sealed record GetStrategyMapDesignerQuery(long StrategyMapId) : IQuery<StrategyMapDesignerDto?>, IRequirePermission
{
    public string RequiredPermission => BscPermissions.StrategyMapsRead;
}
public sealed record SearchObjectivesQuery(ListQueryRequest Filter, long? OrgUnitId = null, PerspectiveKind? Perspective = null, long? StrategyMapId = null) : IQuery<PagedResult<ObjectiveSummaryDto>>, IRequireAnyPermission
{
    public IReadOnlyList<string> RequiredPermissions => [BscPermissions.ObjectivesRead, BscPermissions.InitiativesRead, BscPermissions.KpisRead, BscPermissions.DashboardView];
}
public sealed record GetObjectiveDetailQuery(long ObjectiveId) : IQuery<ObjectiveDetailDto?>, IRequirePermission
{
    public string RequiredPermission => BscPermissions.ObjectivesRead;
}
public sealed record GetObjectiveEditQuery(long ObjectiveId) : IQuery<ObjectiveEditDto?>, IRequirePermission
{
    public string RequiredPermission => BscPermissions.ObjectivesRead;
}

public sealed class StrategyMapAndObjectiveQueryHandlers(
    IStrategyMapAndObjectiveRepository repo,
    IBscReadRepository readRepo,
    IOrgScopeAccessService orgScope) :
    IRequestHandler<SearchStrategyMapsQuery, PagedResult<StrategyMapSummaryDto>>,
    IRequestHandler<GetStrategyMapEditQuery, StrategyMapEditDto?>,
    IRequestHandler<GetStrategyMapDesignerQuery, StrategyMapDesignerDto?>,
    IRequestHandler<SearchObjectivesQuery, PagedResult<ObjectiveSummaryDto>>,
    IRequestHandler<GetObjectiveDetailQuery, ObjectiveDetailDto?>,
    IRequestHandler<GetObjectiveEditQuery, ObjectiveEditDto?>
{
    public async Task<PagedResult<StrategyMapSummaryDto>> Handle(SearchStrategyMapsQuery request, CancellationToken ct)
    {
        var allowed = await orgScope.GetAccessibleOrgUnitIdsAsync(ct);
        var paged = await repo.SearchStrategyMapsAsync(request.Filter, request.OrgUnitId, ct, allowed);
        var units = (await readRepo.GetOrgUnitsAsync(ct)).ToDictionary(u => u.Id);
        var items = paged.Items.Select(m => new StrategyMapSummaryDto(
            m.Id, m.MapCode, m.Title, m.PrimaryTheme, m.OrgUnitId,
            units.TryGetValue(m.OrgUnitId, out var u) ? u.Name : "Enterprise",
            m.HierarchyLevel,
            new FiscalYearRange(m.FiscalYearFrom, m.FiscalYearTo).Label,
            m.IsActiveBlueprint, m.Objectives.Count, m.CauseEffectLinks.Count, m.CoversAllFourPerspectives)).ToList();

        return new PagedResult<StrategyMapSummaryDto>(items, paged.TotalCount, paged.Page, paged.PageSize);
    }

    public async Task<StrategyMapDesignerDto?> Handle(GetStrategyMapDesignerQuery request, CancellationToken ct)
    {
        var map = await repo.FindStrategyMapWithDetailsAsync(request.StrategyMapId, ct);
        if (map is null) return null;
        if (!await orgScope.CanAccessOrgUnitAsync(map.OrgUnitId, ct))
            return null;

        var units = (await readRepo.GetOrgUnitsAsync(ct)).ToDictionary(u => u.Id);
        var kpis = await readRepo.GetKpisAsync(null, null, ct);
        var records = await readRepo.GetKpiRecordsAsync(null, null, null, ct);

        var objs = map.Objectives.Where(o => o.Status == RecordStatus.Active).Select(o =>
        {
            var oKpis = kpis.Where(k => k.ObjectiveId == o.Id).ToList();
            var scores = oKpis.Select(k => records.Where(r => r.KpiDefinitionId == k.Id).OrderByDescending(r => r.SubmittedAtUtc).Select(r => (decimal?)r.AchievementPercent).FirstOrDefault()).Where(x => x.HasValue).Select(x => x!.Value).ToList();
            var ach = scores.Count == 0 ? 0m : Math.Round(scores.Average(), 1);
            var light = ach >= 80m ? "Green" : ach >= 60m ? "Amber" : "Red";
            return new ObjectiveSummaryDto(
                o.Id, o.StrategyMapId, o.Code, o.Title, o.Description, o.Perspective, o.OrgUnitId,
                units.TryGetValue(o.OrgUnitId, out var u) ? u.Name : "Enterprise",
                o.HierarchyLevel, o.OwnerEmployeeId, o.WeightPercent, o.TargetScore, ach, light, oKpis.Count, o.Status != RecordStatus.Active,
                o.Priority, o.StartDate, o.EndDate, o.ApprovalStatus, o.ReviewedBy);
        }).ToList();

        var objDict = objs.ToDictionary(o => o.Id);
        var links = map.CauseEffectLinks.Where(l => l.Status == RecordStatus.Active).Select(l =>
        {
            objDict.TryGetValue(l.FromObjectiveId, out var from);
            objDict.TryGetValue(l.ToObjectiveId, out var to);
            return new CauseLinkDto(l.Id, l.FromObjectiveId, from?.Code ?? "?", from?.Title ?? "?", l.ToObjectiveId, to?.Code ?? "?", to?.Title ?? "?", l.HypothesisNote);
        }).ToList();

        return new StrategyMapDesignerDto(map.Id, map.MapCode, map.Title, map.VisionStatement, map.MissionStatement, map.PrimaryTheme, objs, links);
    }

    public async Task<PagedResult<ObjectiveSummaryDto>> Handle(SearchObjectivesQuery request, CancellationToken ct)
    {
        var allowed = await orgScope.GetAccessibleOrgUnitIdsAsync(ct);
        var paged = await repo.SearchObjectivesAsync(request.Filter, request.OrgUnitId, request.Perspective, request.StrategyMapId, ct, allowed);
        var units = (await readRepo.GetOrgUnitsAsync(ct)).ToDictionary(u => u.Id);
        var kpis = await readRepo.GetKpisAsync(null, null, ct);
        var records = await readRepo.GetKpiRecordsAsync(null, null, null, ct);

        var items = paged.Items.Select(o =>
        {
            var oKpis = kpis.Where(k => k.ObjectiveId == o.Id).ToList();
            var scores = oKpis.Select(k => records.Where(r => r.KpiDefinitionId == k.Id).OrderByDescending(r => r.SubmittedAtUtc).Select(r => (decimal?)r.AchievementPercent).FirstOrDefault()).Where(x => x.HasValue).Select(x => x!.Value).ToList();
            var ach = scores.Count == 0 ? 0m : Math.Round(scores.Average(), 1);
            var light = ach >= 80m ? "Green" : ach >= 60m ? "Amber" : "Red";
            return new ObjectiveSummaryDto(
                o.Id, o.StrategyMapId, o.Code, o.Title, o.Description, o.Perspective, o.OrgUnitId,
                units.TryGetValue(o.OrgUnitId, out var u) ? u.Name : "Enterprise",
                o.HierarchyLevel, o.OwnerEmployeeId, o.WeightPercent, o.TargetScore, ach, light, oKpis.Count, o.Status != RecordStatus.Active,
                o.Priority, o.StartDate, o.EndDate, o.ApprovalStatus, o.ReviewedBy);
        }).ToList();

        return new PagedResult<ObjectiveSummaryDto>(items, paged.TotalCount, paged.Page, paged.PageSize);
    }

    public async Task<ObjectiveDetailDto?> Handle(GetObjectiveDetailQuery request, CancellationToken ct)
    {
        var o = await repo.FindObjectiveAsync(request.ObjectiveId, ct);
        if (o is null) return null;
        if (!await orgScope.CanAccessOrgUnitAsync(o.OrgUnitId, ct))
            return null;

        var audit = await repo.GetAuditHistoryAsync(nameof(StrategicObjective), o.Id, ct);
        var units = (await readRepo.GetOrgUnitsAsync(ct)).ToDictionary(u => u.Id);
        var kpis = await readRepo.GetKpisAsync(null, o.Id, ct);
        var records = await readRepo.GetKpiRecordsAsync(null, null, null, ct);
        var scores = kpis.Select(k => records.Where(r => r.KpiDefinitionId == k.Id).OrderByDescending(r => r.SubmittedAtUtc).Select(r => (decimal?)r.AchievementPercent).FirstOrDefault()).Where(x => x.HasValue).Select(x => x!.Value).ToList();
        var ach = scores.Count == 0 ? 0m : Math.Round(scores.Average(), 1);
        var light = ach >= 80m ? "Green" : ach >= 60m ? "Amber" : "Red";

        var summary = new ObjectiveSummaryDto(
            o.Id, o.StrategyMapId, o.Code, o.Title, o.Description, o.Perspective, o.OrgUnitId,
            units.TryGetValue(o.OrgUnitId, out var u) ? u.Name : "Enterprise",
            o.HierarchyLevel, o.OwnerEmployeeId, o.WeightPercent, o.TargetScore, ach, light, kpis.Count, o.Status != RecordStatus.Active,
            o.Priority, o.StartDate, o.EndDate, o.ApprovalStatus, o.ReviewedBy);

        return new ObjectiveDetailDto(summary, audit);
    }

    public async Task<StrategyMapEditDto?> Handle(GetStrategyMapEditQuery request, CancellationToken ct)
    {
        var m = await repo.FindStrategyMapWithDetailsAsync(request.StrategyMapId, ct);
        if (m is null) return null;
        if (!await orgScope.CanAccessOrgUnitAsync(m.OrgUnitId, ct))
            return null;

        var units = (await readRepo.GetOrgUnitsAsync(ct)).ToDictionary(u => u.Id);
        return new StrategyMapEditDto(
            m.Id, m.MapCode, m.Title, m.TitleAm, m.VisionStatement, m.VisionStatementAm,
            m.MissionStatement, m.MissionStatementAm, m.PrimaryTheme, m.OrgUnitId,
            units.TryGetValue(m.OrgUnitId, out var u) ? u.Name : "Enterprise",
            m.CostCenter, m.HierarchyLevel, m.Period, m.OwnerEmployeeId, m.EthiopianYearLabel,
            m.PlanStatus, new FiscalYearRange(m.FiscalYearFrom, m.FiscalYearTo).Label,
            m.IsActiveBlueprint, m.Status != RecordStatus.Active,
            m.Objectives.Count, m.CauseEffectLinks.Count, m.CoversAllFourPerspectives);
    }

    public async Task<ObjectiveEditDto?> Handle(GetObjectiveEditQuery request, CancellationToken ct)
    {
        var o = await repo.FindObjectiveAsync(request.ObjectiveId, ct);
        if (o is null) return null;
        if (!await orgScope.CanAccessOrgUnitAsync(o.OrgUnitId, ct))
            return null;

        var units = (await readRepo.GetOrgUnitsAsync(ct)).ToDictionary(u => u.Id);
        var map = await repo.FindStrategyMapWithDetailsAsync(o.StrategyMapId, ct);
        var kpis = await readRepo.GetKpisAsync(null, o.Id, ct);
        var records = await readRepo.GetKpiRecordsAsync(null, null, null, ct);
        var scores = kpis.Select(k => records.Where(r => r.KpiDefinitionId == k.Id).OrderByDescending(r => r.SubmittedAtUtc).Select(r => (decimal?)r.AchievementPercent).FirstOrDefault()).Where(x => x.HasValue).Select(x => x!.Value).ToList();
        var ach = scores.Count == 0 ? 0m : Math.Round(scores.Average(), 1);
        var light = ach >= 80m ? "Green" : ach >= 60m ? "Amber" : "Red";

        return new ObjectiveEditDto(
            o.Id, o.StrategyMapId, map?.Title ?? $"Map #{o.StrategyMapId}", o.Code, o.Title, o.TitleAm,
            o.Description, o.DescriptionAm, o.Perspective, o.OrgUnitId,
            units.TryGetValue(o.OrgUnitId, out var u) ? u.Name : "Enterprise",
            o.HierarchyLevel, o.OwnerEmployeeId, o.ResponsibleOwnerName, o.IsSupportingObjective,
            o.WeightPercent, o.TargetScore, ach, light, kpis.Count, o.Status != RecordStatus.Active,
            o.Priority, o.StartDate, o.EndDate, o.ApprovalStatus, o.ReviewedBy, o.ReviewedAtUtc, o.ReviewerComments);
    }
}
