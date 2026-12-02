using BSC.Application.Abstractions;
using BSC.Domain.Organization;
using BSC.Shared;
using FluentValidation;
using MediatR;

namespace BSC.Application.Organization;

public interface IOrganizationRepository
{
    Task<IReadOnlyList<OrgUnit>> ListOrgUnitsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<Employee>> ListEmployeesAsync(CancellationToken ct = default);
    Task<OrgUnit?> FindOrgUnitAsync(long orgUnitId, CancellationToken ct = default);
    Task<Employee?> FindEmployeeByIdAsync(string employeeId, CancellationToken ct = default);
    Task AddOrgUnitAsync(OrgUnit unit, CancellationToken ct = default);
    Task<(int ChildUnits, int Employees, int Objectives, int Kpis)> CountOrgUnitDependentsAsync(long orgUnitId, CancellationToken ct = default);
    void RemoveOrgUnit(OrgUnit unit);
    Task AddEmployeeAsync(Employee employee, CancellationToken ct = default);
    void RemoveEmployee(Employee employee);
}

public sealed record OrgUnitEditDto(
    long Id,
    string Code,
    string Name,
    OrgHierarchyLevel HierarchyLevel,
    long? ParentId,
    string? ParentName,
    string CostCenter,
    string? HeadEmployeeId,
    string? HeadEmployeeName,
    string Location,
    bool IsBranch,
    bool IsActive,
    int ChildCount,
    int EmployeeCount,
    int ObjectiveCount,
    string OrgUnitType = "");

public sealed record GetOrgUnitEditQuery(long OrgUnitId) : IQuery<OrgUnitEditDto?>, IRequireAnyPermission
{
    public IReadOnlyList<string> RequiredPermissions => [BscPermissions.OrganizationRead, BscPermissions.SettingsRead];
}

public sealed class GetOrgUnitEditHandler(IOrganizationRepository repo) : IRequestHandler<GetOrgUnitEditQuery, OrgUnitEditDto?>
{
    public async Task<OrgUnitEditDto?> Handle(GetOrgUnitEditQuery request, CancellationToken ct)
    {
        var units = await repo.ListOrgUnitsAsync(ct);
        var u = units.FirstOrDefault(x => x.Id == request.OrgUnitId);
        if (u is null) return null;
        var employees = await repo.ListEmployeesAsync(ct);
        var deps = await repo.CountOrgUnitDependentsAsync(u.Id, ct);
        var parent = u.ParentId.HasValue ? units.FirstOrDefault(p => p.Id == u.ParentId.Value) : null;
        var head = !string.IsNullOrWhiteSpace(u.HeadEmployeeId)
            ? employees.FirstOrDefault(e => e.EmployeeId == u.HeadEmployeeId)
            : null;
        return new OrgUnitEditDto(
            u.Id, u.Code, u.Name, u.HierarchyLevel, u.ParentId, parent?.Name,
            u.CostCenter, u.HeadEmployeeId, head?.FullName, u.Location, u.IsBranch,
            u.Status == RecordStatus.Active, deps.ChildUnits, deps.Employees, deps.Objectives,
            string.IsNullOrWhiteSpace(u.OrgUnitType) ? OrgUnitTypes.FromLevel(u.HierarchyLevel) : u.OrgUnitType);
    }
}

public sealed record CreateOrgUnitCommand(
    string Code,
    string Name,
    OrgHierarchyLevel Level,
    long? ParentId,
    string CostCenter,
    string? HeadEmployeeId,
    string? Location,
    bool IsBranch,
    string? OrgUnitType = null) : ICommand<long>, IRequirePermission
{
    public string RequiredPermission => BscPermissions.OrganizationCreate;
}

public sealed class CreateOrgUnitValidator : AbstractValidator<CreateOrgUnitCommand>
{
    public CreateOrgUnitValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.CostCenter).NotEmpty().MaximumLength(32);
        RuleFor(x => x.OrgUnitType).MaximumLength(64);
    }
}

public sealed class CreateOrgUnitHandler(
    IOrganizationRepository repo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser,
    IOrgScopeAccessService orgScope) : IRequestHandler<CreateOrgUnitCommand, Result<long>>
{
    public async Task<Result<long>> Handle(CreateOrgUnitCommand request, CancellationToken ct)
    {
        if (request.ParentId.HasValue && !await orgScope.CanAccessOrgUnitAsync(request.ParentId.Value, ct))
            return Result<long>.Failure("Access denied: selected parent unit is outside your organizational scope.");

        var existingUnits = await repo.ListOrgUnitsAsync(ct);
        var normalizedCode = request.Code.Trim().ToUpperInvariant();
        if (existingUnits.Any(u => string.Equals(u.Code, normalizedCode, StringComparison.OrdinalIgnoreCase)))
            return Result<long>.Failure($"Organizational unit code '{normalizedCode}' already exists.");

        var normalizedName = request.Name.Trim();
        if (existingUnits.Any(u => u.ParentId == request.ParentId && string.Equals(u.Name, normalizedName, StringComparison.OrdinalIgnoreCase)))
            return Result<long>.Failure($"An organizational unit named '{normalizedName}' already exists under this parent.");

        if (request.ParentId.HasValue)
        {
            var parent = existingUnits.FirstOrDefault(u => u.Id == request.ParentId.Value);
            if (parent is null)
                return Result<long>.Failure("Selected parent organizational unit does not exist.");

            if (!request.IsBranch && request.Level != OrgHierarchyLevel.Branch && request.Level < parent.HierarchyLevel)
                return Result<long>.Failure($"Invalid hierarchy tier: '{request.Level}' cannot report under subordinate tier '{parent.HierarchyLevel}'.");
        }

        if (!string.IsNullOrWhiteSpace(request.HeadEmployeeId))
        {
            var normalizedHead = EmployeeId.Create(request.HeadEmployeeId);
            if (normalizedHead.IsFailure) return Result<long>.Failure(normalizedHead.Error!);
            if (await repo.FindEmployeeByIdAsync(normalizedHead.Value.Value, ct) is null)
                return Result<long>.Failure($"Head Employee ID '{normalizedHead.Value.Value}' was not found in the employee directory.");
        }

        var created = OrgUnit.Create(
            request.Code, request.Name, request.Level, request.ParentId,
            request.CostCenter, request.HeadEmployeeId, request.Location, request.IsBranch,
            currentUser.EmployeeId.Value, request.OrgUnitType);

        if (created.IsFailure) return Result<long>.Failure(created.Error!);
        await repo.AddOrgUnitAsync(created.Value!, ct);
        await uow.SaveChangesAsync(ct);
        return Result<long>.Success(created.Value!.Id);
    }
}

public sealed record UpdateOrgUnitHierarchyCommand(
    long OrgUnitId,
    long? ParentId,
    OrgHierarchyLevel NewLevel,
    string? HeadEmployeeId,
    string CostCenter) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.OrganizationUpdate;
}

internal static class OrgUnitHierarchyGuard
{
    public static Result ValidateParentAssignment(long unitId, long? parentId, OrgHierarchyLevel level, bool isBranch, IReadOnlyList<OrgUnit> allUnits)
    {
        if (!parentId.HasValue) return Result.Success();
        if (parentId.Value == unitId)
            return Result.Failure("An organizational unit cannot report to itself.");

        var byId = allUnits.ToDictionary(u => u.Id);
        if (!byId.TryGetValue(parentId.Value, out var parentUnit))
            return Result.Failure("Selected parent organizational unit does not exist.");

        if (!isBranch && level != OrgHierarchyLevel.Branch && level < parentUnit.HierarchyLevel)
            return Result.Failure($"Invalid hierarchy tier: '{level}' cannot report under subordinate tier '{parentUnit.HierarchyLevel}'.");

        var visited = new HashSet<long> { unitId };
        long? cursor = parentId.Value;
        while (cursor.HasValue && byId.TryGetValue(cursor.Value, out var ancestor))
        {
            if (!visited.Add(ancestor.Id))
                return Result.Failure("Circular parent-child hierarchy detected: a unit cannot report to one of its own descendants.");
            cursor = ancestor.ParentId;
        }
        return Result.Success();
    }
}

public sealed class UpdateOrgUnitHierarchyHandler(
    IOrganizationRepository repo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser,
    IOrgScopeAccessService orgScope) : IRequestHandler<UpdateOrgUnitHierarchyCommand, Result>
{
    public async Task<Result> Handle(UpdateOrgUnitHierarchyCommand request, CancellationToken ct)
    {
        if (!await orgScope.CanAccessOrgUnitAsync(request.OrgUnitId, ct))
            return Result.Failure("Access denied: organizational unit is outside your assigned scope.");

        var allUnits = await repo.ListOrgUnitsAsync(ct);
        var unit = await repo.FindOrgUnitAsync(request.OrgUnitId, ct);
        if (unit is null) return Result.Failure($"OrgUnit {request.OrgUnitId} not found.");

        var cycleCheck = OrgUnitHierarchyGuard.ValidateParentAssignment(request.OrgUnitId, request.ParentId, request.NewLevel, unit.IsBranch, allUnits);
        if (cycleCheck.IsFailure) return cycleCheck;

        var res = unit.ReconfigureHierarchy(request.ParentId, request.NewLevel, request.HeadEmployeeId, request.CostCenter, currentUser.EmployeeId.Value);
        if (res.IsFailure) return res;

        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed record UpdateOrgUnitCommand(
    long Id,
    string Name,
    OrgHierarchyLevel Level,
    long? ParentId,
    string CostCenter,
    string? HeadEmployeeId,
    string? Location,
    bool IsBranch,
    bool? IsActive = null,
    string? OrgUnitType = null) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.OrganizationUpdate;
}

public sealed class UpdateOrgUnitValidator : AbstractValidator<UpdateOrgUnitCommand>
{
    public UpdateOrgUnitValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.CostCenter).NotEmpty().MaximumLength(32);
        RuleFor(x => x.OrgUnitType).MaximumLength(64);
    }
}

public sealed class UpdateOrgUnitHandler(
    IOrganizationRepository repo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser,
    IOrgScopeAccessService orgScope) : IRequestHandler<UpdateOrgUnitCommand, Result>
{
    public async Task<Result> Handle(UpdateOrgUnitCommand request, CancellationToken ct)
    {
        if (!await orgScope.CanAccessOrgUnitAsync(request.Id, ct))
            return Result.Failure("Access denied: organizational unit is outside your assigned scope.");

        var allUnits = await repo.ListOrgUnitsAsync(ct);
        var unit = await repo.FindOrgUnitAsync(request.Id, ct);
        if (unit is null) return Result.Failure("Organizational unit not found.");

        var normalizedName = request.Name.Trim();
        if (allUnits.Any(u => u.Id != request.Id && u.ParentId == request.ParentId && string.Equals(u.Name, normalizedName, StringComparison.OrdinalIgnoreCase)))
            return Result.Failure($"An organizational unit named '{normalizedName}' already exists under this parent.");

        var cycleCheck = OrgUnitHierarchyGuard.ValidateParentAssignment(request.Id, request.ParentId, request.Level, request.IsBranch, allUnits);
        if (cycleCheck.IsFailure) return cycleCheck;

        if (!string.IsNullOrWhiteSpace(request.HeadEmployeeId))
        {
            var normalizedHead = EmployeeId.Create(request.HeadEmployeeId);
            if (normalizedHead.IsFailure) return Result.Failure(normalizedHead.Error!);
            if (await repo.FindEmployeeByIdAsync(normalizedHead.Value.Value, ct) is null)
                return Result.Failure($"Head Employee ID '{normalizedHead.Value.Value}' was not found in the employee directory.");
        }

        var res = unit.UpdateDetails(
            request.Name, request.Level, request.ParentId, request.CostCenter,
            request.HeadEmployeeId, request.Location, request.IsBranch, currentUser.EmployeeId.Value,
            request.OrgUnitType);
        if (res.IsFailure) return res;

        if (request.IsActive.HasValue)
        {
            if (request.IsActive.Value) unit.Restore(currentUser.EmployeeId.Value);
            else unit.Archive(currentUser.EmployeeId.Value);
        }

        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed record DeleteOrgUnitCommand(long Id) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.OrganizationDelete;
}

public sealed class DeleteOrgUnitHandler(
    IOrganizationRepository repo,
    IUnitOfWork uow,
    IOrgScopeAccessService orgScope) : IRequestHandler<DeleteOrgUnitCommand, Result>
{
    public async Task<Result> Handle(DeleteOrgUnitCommand request, CancellationToken ct)
    {
        if (!await orgScope.CanAccessOrgUnitAsync(request.Id, ct))
            return Result.Failure("Access denied: organizational unit is outside your assigned scope.");

        var unit = await repo.FindOrgUnitAsync(request.Id, ct);
        if (unit is null) return Result.Failure("Organizational unit not found.");

        var deps = await repo.CountOrgUnitDependentsAsync(request.Id, ct);
        if (deps.ChildUnits > 0 || deps.Employees > 0 || deps.Objectives > 0 || deps.Kpis > 0)
        {
            return Result.Failure(
                $"Cannot delete unit '{unit.Code}' while linked to {deps.ChildUnits} child unit(s), {deps.Employees} employee(s), {deps.Objectives} objective(s), and {deps.Kpis} KPI(s).");
        }

        repo.RemoveOrgUnit(unit);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed record CreateEmployeeCommand(
    string EmployeeId,
    string FullName,
    string Email,
    string JobTitle,
    long OrgUnitId,
    string CostCenter,
    string? SupervisorId,
    OrgHierarchyLevel HierarchyLevel,
    EmployeeLifecycleStatus LifecycleStatus = EmployeeLifecycleStatus.Active,
    DateOnly? HireDate = null) : ICommand<string>, IRequirePermission
{
    public string RequiredPermission => BscPermissions.OrganizationCreate;
}

public sealed class CreateEmployeeValidator : AbstractValidator<CreateEmployeeCommand>
{
    public CreateEmployeeValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty().MaximumLength(8);
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(200);
        RuleFor(x => x.JobTitle).NotEmpty().MaximumLength(150);
        RuleFor(x => x.OrgUnitId).GreaterThan(0);
        RuleFor(x => x.CostCenter).NotEmpty().MaximumLength(32);
    }
}

public sealed class CreateEmployeeHandler(
    IOrganizationRepository repo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser) : IRequestHandler<CreateEmployeeCommand, Result<string>>
{
    public async Task<Result<string>> Handle(CreateEmployeeCommand request, CancellationToken ct)
    {
        var normalized = EmployeeId.Create(request.EmployeeId);
        if (normalized.IsFailure) return Result<string>.Failure(normalized.Error!);
        if (await repo.FindEmployeeByIdAsync(normalized.Value.Value, ct) is not null)
            return Result<string>.Failure($"Employee ID '{normalized.Value.Value}' already exists.");

        var emp = Employee.Create(
            request.EmployeeId, request.FullName, request.Email, request.JobTitle,
            request.OrgUnitId, request.CostCenter, request.SupervisorId, request.HierarchyLevel,
            currentUser.EmployeeId.Value, request.HireDate, request.LifecycleStatus);
        if (emp.IsFailure) return Result<string>.Failure(emp.Error!);

        await repo.AddEmployeeAsync(emp.Value!, ct);
        await uow.SaveChangesAsync(ct);
        return Result<string>.Success(emp.Value!.EmployeeId);
    }
}

public sealed record UpdateEmployeeCommand(
    string EmployeeId,
    string FullName,
    string Email,
    string JobTitle,
    long OrgUnitId,
    string CostCenter,
    string? SupervisorId,
    OrgHierarchyLevel HierarchyLevel,
    EmployeeLifecycleStatus LifecycleStatus = EmployeeLifecycleStatus.Active,
    DateOnly? HireDate = null,
    DateOnly? SeparationDate = null,
    DateOnly? LeaveStartDate = null,
    DateOnly? LeaveEndDate = null) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.OrganizationUpdate;
}

public sealed class UpdateEmployeeValidator : AbstractValidator<UpdateEmployeeCommand>
{
    public UpdateEmployeeValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty().MaximumLength(8);
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(200);
        RuleFor(x => x.JobTitle).NotEmpty().MaximumLength(150);
        RuleFor(x => x.OrgUnitId).GreaterThan(0);
        RuleFor(x => x.CostCenter).NotEmpty().MaximumLength(32);
    }
}

public sealed class UpdateEmployeeHandler(
    IOrganizationRepository repo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser) : IRequestHandler<UpdateEmployeeCommand, Result>
{
    public async Task<Result> Handle(UpdateEmployeeCommand request, CancellationToken ct)
    {
        var normalized = EmployeeId.Create(request.EmployeeId);
        if (normalized.IsFailure) return Result.Failure(normalized.Error!);
        var emp = await repo.FindEmployeeByIdAsync(normalized.Value.Value, ct);
        if (emp is null) return Result.Failure("Employee not found.");

        var res = emp.UpdateDetails(
            request.FullName, request.Email, request.JobTitle, request.OrgUnitId,
            request.CostCenter, request.SupervisorId, request.HierarchyLevel, request.LifecycleStatus,
            request.HireDate, request.SeparationDate, request.LeaveStartDate, request.LeaveEndDate,
            currentUser.EmployeeId.Value);
        if (res.IsFailure) return res;

        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed record DeleteEmployeeCommand(string EmployeeId) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.OrganizationDelete;
}

public sealed class DeleteEmployeeHandler(
    IOrganizationRepository repo,
    IUnitOfWork uow) : IRequestHandler<DeleteEmployeeCommand, Result>
{
    public async Task<Result> Handle(DeleteEmployeeCommand request, CancellationToken ct)
    {
        var normalized = EmployeeId.Create(request.EmployeeId);
        if (normalized.IsFailure) return Result.Failure(normalized.Error!);
        var emp = await repo.FindEmployeeByIdAsync(normalized.Value.Value, ct);
        if (emp is null) return Result.Failure("Employee not found.");

        repo.RemoveEmployee(emp);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed record CsvEmployeeRow(
    string EmployeeId,
    string FullName,
    string Email,
    string JobTitle,
    long OrgUnitId,
    string CostCenter,
    string? SupervisorId,
    OrgHierarchyLevel HierarchyLevel);

public sealed record CsvImportSummaryDto(int ImportedCount, int SkippedDuplicateCount, IReadOnlyList<string> Errors);
public sealed record ImportEmployeesCsvCommand(IReadOnlyList<CsvEmployeeRow> Rows) : ICommand<CsvImportSummaryDto>, IRequirePermission
{
    public string RequiredPermission => BscPermissions.OrganizationCreate;
}

public sealed class ImportEmployeesCsvHandler(
    IOrganizationRepository repo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser) : IRequestHandler<ImportEmployeesCsvCommand, Result<CsvImportSummaryDto>>
{
    public async Task<Result<CsvImportSummaryDto>> Handle(ImportEmployeesCsvCommand request, CancellationToken ct)
    {
        int imported = 0, skipped = 0;
        var errors = new List<string>();

        foreach (var row in request.Rows)
        {
            var idRes = EmployeeId.Create(row.EmployeeId);
            if (idRes.IsFailure)
            {
                errors.Add($"{row.EmployeeId}: {idRes.Error}");
                continue;
            }

            if (await repo.FindEmployeeByIdAsync(idRes.Value.Value, ct) is not null)
            {
                skipped++;
                continue;
            }

            var emp = Employee.Create(row.EmployeeId, row.FullName, row.Email, row.JobTitle,
                row.OrgUnitId, row.CostCenter, row.SupervisorId, row.HierarchyLevel, currentUser.EmployeeId.Value);

            if (emp.IsFailure)
            {
                errors.Add($"{row.EmployeeId}: {emp.Error}");
                continue;
            }

            await repo.AddEmployeeAsync(emp.Value!, ct);
            imported++;
        }

        if (imported > 0) await uow.SaveChangesAsync(ct);
        return Result<CsvImportSummaryDto>.Success(new CsvImportSummaryDto(imported, skipped, errors));
    }
}
