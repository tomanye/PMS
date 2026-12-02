using BSC.Application.Abstractions;
using BSC.Domain.Scorecard;
using BSC.Shared;
using FluentValidation;
using MediatR;

namespace BSC.Application.Scorecard;

public interface IInitiativeAndRiskRepository
{
    Task<PagedResult<KpiInitiative>> SearchInitiativesAsync(
        ListQueryRequest query,
        long? objectiveId,
        CancellationToken ct = default,
        IReadOnlyCollection<long>? allowedOrgUnitIds = null);
    Task<KpiInitiative?> FindInitiativeAsync(long id, CancellationToken ct = default);
    Task AddInitiativeAsync(KpiInitiative initiative, CancellationToken ct = default);
    void RemoveInitiative(KpiInitiative initiative);
    Task AddActionPlanAsync(ActionPlanItem item, CancellationToken ct = default);
    Task<ActionPlanItem?> FindActionPlanAsync(long id, CancellationToken ct = default);
    void RemoveActionPlan(ActionPlanItem item);

    Task<PagedResult<RiskIssue>> SearchRisksAsync(
        ListQueryRequest query,
        long? objectiveId,
        CancellationToken ct = default,
        IReadOnlyCollection<long>? allowedOrgUnitIds = null);
    Task<RiskIssue?> FindRiskAsync(long id, CancellationToken ct = default);
    Task AddRiskAsync(RiskIssue risk, CancellationToken ct = default);
    void RemoveRisk(RiskIssue risk);
}

public sealed record CreateInitiativeCommand(
    long ObjectiveId,
    string Code,
    string Title,
    DateOnly StartDate,
    DateOnly DueDate,
    decimal BudgetAmount,
    string? OwnerEmployeeId,
    string? Description,
    long? ResponsibleOrgUnitId = null,
    StrategicPriority Priority = StrategicPriority.Medium,
    InitiativeStatus Status = InitiativeStatus.Planned) : ICommand<long>, IRequirePermission
{
    public string RequiredPermission => BscPermissions.InitiativesCreate;
}
public sealed record UpdateInitiativeCommand(long Id, string Title, decimal ProgressPercent, InitiativeStatus Status, decimal BudgetAmount) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.InitiativesUpdate;
}
public sealed record UpdateInitiativeFullCommand(
    long Id,
    long ObjectiveId,
    string Title,
    string? TitleAm,
    DateOnly StartDate,
    DateOnly DueDate,
    decimal BudgetAmount,
    decimal ProgressPercent,
    InitiativeStatus Status,
    string? OwnerEmployeeId,
    string? ResponsibleOwnerName,
    string? Description,
    long? ResponsibleOrgUnitId = null,
    StrategicPriority? Priority = null) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.InitiativesUpdate;
}
public sealed record ReviewInitiativeCommand(long Id, bool Approve, string? Comments = null) : ICommand, IRequirePermission
{
    public string RequiredPermission => Approve ? BscPermissions.InitiativesApprove : BscPermissions.InitiativesReject;
}
public sealed record ArchiveInitiativeCommand(long Id) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.InitiativesDelete;
}
public sealed record DeleteInitiativeCommand(long Id) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.InitiativesDelete;
}

public sealed record AddActionPlanCommand(long InitiativeId, string Title, string? AssigneeEmployeeId, DateOnly DueDate, string? DeliverableNotes) : ICommand<long>, IRequirePermission
{
    public string RequiredPermission => BscPermissions.InitiativesUpdate;
}
public sealed record UpdateActionPlanCommand(long Id, string Title, string? AssigneeEmployeeId, DateOnly DueDate, ActionPlanStatus ActionStatus, string? DeliverableNotes) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.InitiativesUpdate;
}
public sealed record DeleteActionPlanCommand(long Id) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.InitiativesUpdate;
}

public sealed record CreateRiskCommand(long ObjectiveId, string Title, RiskSeverity Severity, string? MitigationPlan, string? CorrectiveAction, string? OwnerEmployeeId) : ICommand<long>, IRequirePermission
{
    public string RequiredPermission => BscPermissions.RisksCreate;
}
public sealed record UpdateRiskCommand(long Id, RiskSeverity Severity, RiskStatus Status, string? MitigationPlan, string? CorrectiveAction) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.RisksUpdate;
}
public sealed record UpdateRiskFullCommand(long Id, long ObjectiveId, string Title, RiskSeverity Severity, RiskStatus Status, string? MitigationPlan, string? CorrectiveAction, string? OwnerEmployeeId) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.RisksUpdate;
}
public sealed record ArchiveRiskCommand(long Id) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.RisksDelete;
}
public sealed record DeleteRiskCommand(long Id) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.RisksDelete;
}

public sealed class CreateInitiativeValidator : AbstractValidator<CreateInitiativeCommand>
{
    public CreateInitiativeValidator()
    {
        RuleFor(x => x.ObjectiveId).GreaterThan(0);
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Title).NotEmpty().MaximumLength(250);
        RuleFor(x => x.DueDate).GreaterThanOrEqualTo(x => x.StartDate);
    }
}

public sealed class UpdateInitiativeFullValidator : AbstractValidator<UpdateInitiativeFullCommand>
{
    public UpdateInitiativeFullValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);
        RuleFor(x => x.ObjectiveId).GreaterThan(0);
        RuleFor(x => x.Title).NotEmpty().MaximumLength(250);
        RuleFor(x => x.ProgressPercent).InclusiveBetween(0, 100);
        RuleFor(x => x.DueDate).GreaterThanOrEqualTo(x => x.StartDate);
    }
}

public sealed class CreateRiskValidator : AbstractValidator<CreateRiskCommand>
{
    public CreateRiskValidator()
    {
        RuleFor(x => x.ObjectiveId).GreaterThan(0);
        RuleFor(x => x.Title).NotEmpty().MaximumLength(250);
    }
}

public sealed class InitiativeAndRiskHandlers(
    IInitiativeAndRiskRepository repo,
    IStrategyMapAndObjectiveRepository objectiveRepo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser,
    IOrgScopeAccessService orgScope) :
    IRequestHandler<CreateInitiativeCommand, Result<long>>,
    IRequestHandler<UpdateInitiativeCommand, Result>,
    IRequestHandler<UpdateInitiativeFullCommand, Result>,
    IRequestHandler<ReviewInitiativeCommand, Result>,
    IRequestHandler<ArchiveInitiativeCommand, Result>,
    IRequestHandler<DeleteInitiativeCommand, Result>,
    IRequestHandler<AddActionPlanCommand, Result<long>>,
    IRequestHandler<UpdateActionPlanCommand, Result>,
    IRequestHandler<DeleteActionPlanCommand, Result>,
    IRequestHandler<CreateRiskCommand, Result<long>>,
    IRequestHandler<UpdateRiskCommand, Result>,
    IRequestHandler<UpdateRiskFullCommand, Result>,
    IRequestHandler<ArchiveRiskCommand, Result>,
    IRequestHandler<DeleteRiskCommand, Result>
{
    private async Task<bool> CanAccessObjectiveAsync(long objectiveId, CancellationToken ct)
    {
        var obj = await objectiveRepo.FindObjectiveAsync(objectiveId, ct);
        return obj is not null && await orgScope.CanAccessOrgUnitAsync(obj.OrgUnitId, ct);
    }

    private async Task<bool> CanAccessInitiativeAsync(KpiInitiative item, CancellationToken ct)
    {
        if (item.ResponsibleOrgUnitId.HasValue && await orgScope.CanAccessOrgUnitAsync(item.ResponsibleOrgUnitId.Value, ct))
            return true;
        return await CanAccessObjectiveAsync(item.ObjectiveId, ct);
    }

    public async Task<Result<long>> Handle(CreateInitiativeCommand request, CancellationToken ct)
    {
        if (!await CanAccessObjectiveAsync(request.ObjectiveId, ct))
            return Result<long>.Failure("Access denied: parent objective is outside your organizational scope.");
        if (request.ResponsibleOrgUnitId.HasValue && !await orgScope.CanAccessOrgUnitAsync(request.ResponsibleOrgUnitId.Value, ct))
            return Result<long>.Failure("Access denied: responsible department/team is outside your organizational scope.");

        var res = KpiInitiative.Create(
            request.ObjectiveId, request.Code, request.Title, request.StartDate, request.DueDate,
            request.BudgetAmount, request.OwnerEmployeeId, request.Description,
            request.ResponsibleOrgUnitId, request.Priority, request.Status);
        if (res.IsFailure) return Result<long>.Failure(res.Error!);
        await repo.AddInitiativeAsync(res.Value!, ct);
        await uow.SaveChangesAsync(ct);
        return Result<long>.Success(res.Value!.Id);
    }

    public async Task<Result> Handle(UpdateInitiativeCommand request, CancellationToken ct)
    {
        var item = await repo.FindInitiativeAsync(request.Id, ct);
        if (item is null) return Result.Failure("Initiative not found.");
        if (!await CanAccessInitiativeAsync(item, ct))
            return Result.Failure("Access denied: initiative belongs to an organizational unit outside your scope.");

        var res = item.UpdateProgress(request.Title, request.ProgressPercent, request.Status, request.BudgetAmount, currentUser.EmployeeId.Value);
        if (res.IsFailure) return res;
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> Handle(UpdateInitiativeFullCommand request, CancellationToken ct)
    {
        var item = await repo.FindInitiativeAsync(request.Id, ct);
        if (item is null) return Result.Failure("Initiative not found.");
        if (!await CanAccessInitiativeAsync(item, ct) || !await CanAccessObjectiveAsync(request.ObjectiveId, ct))
            return Result.Failure("Access denied: initiative or objective belongs to an organizational unit outside your scope.");
        if (request.ResponsibleOrgUnitId.HasValue && !await orgScope.CanAccessOrgUnitAsync(request.ResponsibleOrgUnitId.Value, ct))
            return Result.Failure("Access denied: responsible department/team is outside your organizational scope.");

        var res = item.UpdateFull(
            request.ObjectiveId, request.Title, request.TitleAm, request.StartDate, request.DueDate,
            request.BudgetAmount, request.ProgressPercent, request.Status,
            request.OwnerEmployeeId, request.ResponsibleOwnerName, request.Description, currentUser.EmployeeId.Value,
            request.ResponsibleOrgUnitId, request.Priority);
        if (res.IsFailure) return res;
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> Handle(ReviewInitiativeCommand request, CancellationToken ct)
    {
        var item = await repo.FindInitiativeAsync(request.Id, ct);
        if (item is null) return Result.Failure("Initiative not found.");
        if (!await CanAccessInitiativeAsync(item, ct))
            return Result.Failure("Access denied: initiative belongs to an organizational unit outside your scope.");

        if (request.Approve)
            item.Approve(currentUser.EmployeeId.Value, request.Comments);
        else
            item.Reject(currentUser.EmployeeId.Value, request.Comments ?? "Returned for revision.");

        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> Handle(ArchiveInitiativeCommand request, CancellationToken ct)
    {
        var item = await repo.FindInitiativeAsync(request.Id, ct);
        if (item is null) return Result.Failure("Initiative not found.");
        if (!await CanAccessInitiativeAsync(item, ct))
            return Result.Failure("Access denied: initiative belongs to an organizational unit outside your scope.");
        item.Archive(currentUser.EmployeeId.Value);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> Handle(DeleteInitiativeCommand request, CancellationToken ct)
    {
        var item = await repo.FindInitiativeAsync(request.Id, ct);
        if (item is null) return Result.Failure("Initiative not found.");
        if (!await CanAccessInitiativeAsync(item, ct))
            return Result.Failure("Access denied: initiative belongs to an organizational unit outside your scope.");
        repo.RemoveInitiative(item);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result<long>> Handle(AddActionPlanCommand request, CancellationToken ct)
    {
        var item = await repo.FindInitiativeAsync(request.InitiativeId, ct);
        if (item is null) return Result<long>.Failure("Initiative not found.");
        if (!await CanAccessInitiativeAsync(item, ct))
            return Result<long>.Failure("Access denied: initiative belongs to an organizational unit outside your scope.");

        var res = ActionPlanItem.Create(request.InitiativeId, request.Title, request.AssigneeEmployeeId, request.DueDate, request.DeliverableNotes);
        if (res.IsFailure) return Result<long>.Failure(res.Error!);
        await repo.AddActionPlanAsync(res.Value!, ct);
        await uow.SaveChangesAsync(ct);
        return Result<long>.Success(res.Value!.Id);
    }

    public async Task<Result> Handle(UpdateActionPlanCommand request, CancellationToken ct)
    {
        var ap = await repo.FindActionPlanAsync(request.Id, ct);
        if (ap is null) return Result.Failure("Action plan deliverable not found.");
        var item = await repo.FindInitiativeAsync(ap.InitiativeId, ct);
        if (item is null || !await CanAccessInitiativeAsync(item, ct))
            return Result.Failure("Access denied: initiative belongs to an organizational unit outside your scope.");

        var res = ap.UpdateDetails(request.Title, request.AssigneeEmployeeId, request.DueDate, request.ActionStatus, request.DeliverableNotes, currentUser.EmployeeId.Value);
        if (res.IsFailure) return res;
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> Handle(DeleteActionPlanCommand request, CancellationToken ct)
    {
        var ap = await repo.FindActionPlanAsync(request.Id, ct);
        if (ap is null) return Result.Failure("Action plan deliverable not found.");
        var item = await repo.FindInitiativeAsync(ap.InitiativeId, ct);
        if (item is null || !await CanAccessInitiativeAsync(item, ct))
            return Result.Failure("Access denied: initiative belongs to an organizational unit outside your scope.");

        repo.RemoveActionPlan(ap);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result<long>> Handle(CreateRiskCommand request, CancellationToken ct)
    {
        if (!await CanAccessObjectiveAsync(request.ObjectiveId, ct))
            return Result<long>.Failure("Access denied: parent objective is outside your organizational scope.");

        var risk = RiskIssue.Create(request.ObjectiveId, request.Title, request.Severity, request.MitigationPlan, request.CorrectiveAction, request.OwnerEmployeeId);
        await repo.AddRiskAsync(risk, ct);
        await uow.SaveChangesAsync(ct);
        return Result<long>.Success(risk.Id);
    }

    public async Task<Result> Handle(UpdateRiskCommand request, CancellationToken ct)
    {
        var risk = await repo.FindRiskAsync(request.Id, ct);
        if (risk is null) return Result.Failure("Risk issue not found.");
        if (!await CanAccessObjectiveAsync(risk.ObjectiveId, ct))
            return Result.Failure("Access denied: risk belongs to an organizational unit outside your scope.");

        risk.UpdateMitigation(request.Severity, request.Status, request.MitigationPlan, request.CorrectiveAction, currentUser.EmployeeId.Value);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> Handle(UpdateRiskFullCommand request, CancellationToken ct)
    {
        var risk = await repo.FindRiskAsync(request.Id, ct);
        if (risk is null) return Result.Failure("Risk issue not found.");
        if (!await CanAccessObjectiveAsync(risk.ObjectiveId, ct) || !await CanAccessObjectiveAsync(request.ObjectiveId, ct))
            return Result.Failure("Access denied: risk or objective belongs to an organizational unit outside your scope.");

        var res = risk.UpdateFull(request.ObjectiveId, request.Title, request.Severity, request.Status, request.MitigationPlan, request.CorrectiveAction, request.OwnerEmployeeId, currentUser.EmployeeId.Value);
        if (res.IsFailure) return res;
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> Handle(ArchiveRiskCommand request, CancellationToken ct)
    {
        var risk = await repo.FindRiskAsync(request.Id, ct);
        if (risk is null) return Result.Failure("Risk issue not found.");
        if (!await CanAccessObjectiveAsync(risk.ObjectiveId, ct))
            return Result.Failure("Access denied: risk belongs to an organizational unit outside your scope.");

        risk.Archive(currentUser.EmployeeId.Value);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> Handle(DeleteRiskCommand request, CancellationToken ct)
    {
        var risk = await repo.FindRiskAsync(request.Id, ct);
        if (risk is null) return Result.Failure("Risk issue not found.");
        if (!await CanAccessObjectiveAsync(risk.ObjectiveId, ct))
            return Result.Failure("Access denied: risk belongs to an organizational unit outside your scope.");

        repo.RemoveRisk(risk);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed record InitiativeEditDto(
    long Id,
    long ObjectiveId,
    string ObjectiveTitle,
    string OrgUnitName,
    string Code,
    string Title,
    string? TitleAm,
    DateOnly StartDate,
    DateOnly DueDate,
    decimal BudgetAmount,
    decimal ProgressPercent,
    InitiativeStatus InitiativeStatus,
    string? OwnerEmployeeId,
    string? ResponsibleOwnerName,
    string? Description,
    bool IsArchived,
    long? ResponsibleOrgUnitId = null,
    StrategicPriority Priority = StrategicPriority.Medium,
    ApprovalStatus ApprovalStatus = ApprovalStatus.Draft,
    string? ReviewedBy = null,
    DateTime? ReviewedAtUtc = null,
    string? ReviewerComments = null);

public sealed record SearchInitiativesQuery(ListQueryRequest Filter, long? ObjectiveId = null) : IQuery<PagedResult<KpiInitiative>>, IRequirePermission
{
    public string RequiredPermission => BscPermissions.InitiativesRead;
}
public sealed record GetInitiativeEditQuery(long InitiativeId) : IQuery<InitiativeEditDto?>, IRequirePermission
{
    public string RequiredPermission => BscPermissions.InitiativesRead;
}
public sealed record SearchRisksQuery(ListQueryRequest Filter, long? ObjectiveId = null) : IQuery<PagedResult<RiskIssue>>, IRequirePermission
{
    public string RequiredPermission => BscPermissions.RisksRead;
}

public sealed class InitiativeAndRiskQueryHandlers(
    IInitiativeAndRiskRepository repo,
    IBscReadRepository readRepo,
    IOrgScopeAccessService orgScope) :
    IRequestHandler<SearchInitiativesQuery, PagedResult<KpiInitiative>>,
    IRequestHandler<GetInitiativeEditQuery, InitiativeEditDto?>,
    IRequestHandler<SearchRisksQuery, PagedResult<RiskIssue>>
{
    public async Task<PagedResult<KpiInitiative>> Handle(SearchInitiativesQuery request, CancellationToken ct)
    {
        var allowed = await orgScope.GetAccessibleOrgUnitIdsAsync(ct);
        return await repo.SearchInitiativesAsync(request.Filter, request.ObjectiveId, ct, allowed);
    }

    public async Task<InitiativeEditDto?> Handle(GetInitiativeEditQuery request, CancellationToken ct)
    {
        var item = await repo.FindInitiativeAsync(request.InitiativeId, ct);
        if (item is null) return null;
        var objectives = (await readRepo.GetObjectivesAsync(null, null, ct)).ToDictionary(o => o.Id);
        var units = (await readRepo.GetOrgUnitsAsync(ct)).ToDictionary(u => u.Id);
        objectives.TryGetValue(item.ObjectiveId, out var obj);

        var targetOrgUnitId = item.ResponsibleOrgUnitId ?? obj?.OrgUnitId;
        if (targetOrgUnitId.HasValue && !await orgScope.CanAccessOrgUnitAsync(targetOrgUnitId.Value, ct))
            return null;

        var effectiveOrgUnitId = item.ResponsibleOrgUnitId ?? obj?.OrgUnitId;
        var orgName = effectiveOrgUnitId.HasValue && units.TryGetValue(effectiveOrgUnitId.Value, out var u) ? u.Name : "Enterprise";
        return new InitiativeEditDto(
            item.Id, item.ObjectiveId, obj?.Title ?? $"Objective #{item.ObjectiveId}", orgName,
            item.Code, item.Title, item.TitleAm, item.StartDate, item.DueDate,
            item.BudgetAmount, item.ProgressPercent, item.InitiativeStatus,
            item.OwnerEmployeeId, item.ResponsibleOwnerName, item.Description,
            item.Status != RecordStatus.Active,
            item.ResponsibleOrgUnitId ?? obj?.OrgUnitId,
            item.Priority,
            item.ApprovalStatus,
            item.ReviewedBy,
            item.ReviewedAtUtc,
            item.ReviewerComments);
    }

    public async Task<PagedResult<RiskIssue>> Handle(SearchRisksQuery request, CancellationToken ct)
    {
        var allowed = await orgScope.GetAccessibleOrgUnitIdsAsync(ct);
        return await repo.SearchRisksAsync(request.Filter, request.ObjectiveId, ct, allowed);
    }
}
