using BSC.Domain.Common;
using BSC.Shared;

namespace BSC.Domain.Organization;

public sealed record OrgUnitReconfiguredDomainEvent(long OrgUnitId, long? NewParentId, string ActorId) : DomainEventBase;
public sealed record ActingDelegationGrantedDomainEvent(long DelegationId, string PrincipalId, string DelegateId, string RoleName) : DomainEventBase;

/// <summary>
/// Configurable 8-tier Organizational Unit:
/// CEO -> DeputyCEO -> Executive -> Directorate -> Department -> Team -> Branch -> Individual
/// </summary>
public sealed class OrgUnit : AggregateRoot<long>
{
    private OrgUnit() { }

    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public OrgHierarchyLevel HierarchyLevel { get; private set; }
    public string OrgUnitType { get; private set; } = string.Empty;
    public long? ParentId { get; private set; }
    public string CostCenter { get; private set; } = string.Empty;
    public string? HeadEmployeeId { get; private set; }
    public string Location { get; private set; } = "Headquarters";
    public bool IsBranch { get; private set; }
    public long? TenantId { get; private set; }

    public static Result<OrgUnit> Create(
        string code,
        string name,
        OrgHierarchyLevel level,
        long? parentId,
        string costCenter,
        string? headEmployeeId,
        string? location,
        bool isBranch,
        string createdBy = "SYSTEM",
        string? orgUnitType = null)
    {
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(costCenter))
            return Result<OrgUnit>.Failure("Unit code, name, and cost center are required.");

        string? normalizedHead = null;
        if (!string.IsNullOrWhiteSpace(headEmployeeId))
        {
            var head = EmployeeId.Create(headEmployeeId);
            if (head.IsFailure) return Result<OrgUnit>.Failure(head.Error!);
            normalizedHead = head.Value.Value;
        }

        return Result<OrgUnit>.Success(new OrgUnit
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            HierarchyLevel = level,
            OrgUnitType = string.IsNullOrWhiteSpace(orgUnitType) ? OrgUnitTypes.FromLevel(level) : orgUnitType.Trim(),
            ParentId = parentId,
            CostCenter = costCenter.Trim().ToUpperInvariant(),
            HeadEmployeeId = normalizedHead,
            Location = string.IsNullOrWhiteSpace(location) ? "Headquarters" : location.Trim(),
            IsBranch = isBranch || level == OrgHierarchyLevel.Branch,
            CreatedBy = createdBy
        });
    }

    public void AssignTenant(long tenantId, string actorId)
    {
        if (tenantId <= 0) return;
        TenantId = tenantId;
        TouchRevision(actorId);
    }

    public Result ReconfigureHierarchy(long? parentId, OrgHierarchyLevel newLevel, string? headEmployeeId, string costCenter, string actorId)
    {
        if (parentId == Id)
            return Result.Failure("An organizational unit cannot report to itself.");

        if (string.IsNullOrWhiteSpace(costCenter))
            return Result.Failure("Cost center cannot be empty.");

        if (!string.IsNullOrWhiteSpace(headEmployeeId))
        {
            var head = EmployeeId.Create(headEmployeeId);
            if (head.IsFailure) return Result.Failure(head.Error!);
            HeadEmployeeId = head.Value.Value;
        }
        else
        {
            HeadEmployeeId = null;
        }

        ParentId = parentId;
        HierarchyLevel = newLevel;
        if (string.IsNullOrWhiteSpace(OrgUnitType))
            OrgUnitType = OrgUnitTypes.FromLevel(newLevel);
        CostCenter = costCenter.Trim().ToUpperInvariant();
        IsBranch = IsBranch || newLevel == OrgHierarchyLevel.Branch;
        TouchRevision(actorId);
        RaiseDomainEvent(new OrgUnitReconfiguredDomainEvent(Id, parentId, actorId));
        return Result.Success();
    }

    public Result UpdateDetails(
        string name,
        OrgHierarchyLevel level,
        long? parentId,
        string costCenter,
        string? headEmployeeId,
        string? location,
        bool isBranch,
        string actorId,
        string? orgUnitType = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            return Result.Failure("Organizational unit name is required.");
        if (parentId == Id)
            return Result.Failure("An organizational unit cannot report to itself.");
        if (string.IsNullOrWhiteSpace(costCenter))
            return Result.Failure("Cost center cannot be empty.");

        if (!string.IsNullOrWhiteSpace(headEmployeeId))
        {
            var head = EmployeeId.Create(headEmployeeId);
            if (head.IsFailure) return Result.Failure(head.Error!);
            HeadEmployeeId = head.Value.Value;
        }
        else
        {
            HeadEmployeeId = null;
        }

        Name = name.Trim();
        HierarchyLevel = level;
        OrgUnitType = string.IsNullOrWhiteSpace(orgUnitType) ? OrgUnitTypes.FromLevel(level) : orgUnitType.Trim();
        ParentId = parentId;
        CostCenter = costCenter.Trim().ToUpperInvariant();
        Location = string.IsNullOrWhiteSpace(location) ? "Headquarters" : location.Trim();
        IsBranch = isBranch || level == OrgHierarchyLevel.Branch;
        TouchRevision(actorId);
        RaiseDomainEvent(new OrgUnitReconfiguredDomainEvent(Id, parentId, actorId));
        return Result.Success();
    }

    public void Archive(string actorId)
    {
        Status = RecordStatus.Inactive;
        TouchRevision(actorId);
    }

    public void Restore(string actorId)
    {
        Status = RecordStatus.Active;
        TouchRevision(actorId);
    }
}

public enum EmployeeLifecycleStatus
{
    Active = 1,
    MaternityLeave = 2,
    SickLeave = 3,
    ExtendedLeave = 4,
    Separated = 5
}

public sealed class Employee : AggregateRoot<long>
{
    private Employee() { }

    public string EmployeeId { get; private set; } = string.Empty; // BR-001 8-digit zero-padded
    public string FullName { get; private set; } = string.Empty;
    public string Email { get; private set; } = string.Empty;
    public string JobTitle { get; private set; } = string.Empty;
    public long OrgUnitId { get; private set; }
    public long? TenantId { get; private set; }
    public string CostCenter { get; private set; } = string.Empty;
    public string? SupervisorId { get; private set; }
    public OrgHierarchyLevel HierarchyLevel { get; private set; } = OrgHierarchyLevel.Individual;
    public EmployeeLifecycleStatus LifecycleStatus { get; private set; } = EmployeeLifecycleStatus.Active;
    public DateOnly? HireDate { get; private set; }
    public DateOnly? SeparationDate { get; private set; }
    public DateOnly? LeaveStartDate { get; private set; }
    public DateOnly? LeaveEndDate { get; private set; }

    public static Result<Employee> Create(
        string rawEmployeeId,
        string fullName,
        string email,
        string jobTitle,
        long orgUnitId,
        string costCenter,
        string? supervisorRawId,
        OrgHierarchyLevel level = OrgHierarchyLevel.Individual,
        string createdBy = "SYSTEM",
        DateOnly? hireDate = null,
        EmployeeLifecycleStatus lifecycleStatus = EmployeeLifecycleStatus.Active,
        DateOnly? separationDate = null,
        DateOnly? leaveStartDate = null,
        DateOnly? leaveEndDate = null)
    {
        var idResult = BSC.Shared.EmployeeId.Create(rawEmployeeId);
        if (idResult.IsFailure) return Result<Employee>.Failure(idResult.Error!);

        if (string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(email))
            return Result<Employee>.Failure("Employee full name and email are required.");

        if (leaveStartDate.HasValue && leaveEndDate.HasValue && leaveEndDate.Value < leaveStartDate.Value)
            return Result<Employee>.Failure("LeaveEndDate cannot be earlier than LeaveStartDate.");

        if (hireDate.HasValue && separationDate.HasValue && separationDate.Value < hireDate.Value)
            return Result<Employee>.Failure("SeparationDate cannot be earlier than HireDate.");

        string? normalizedSupervisor = null;
        if (!string.IsNullOrWhiteSpace(supervisorRawId))
        {
            var sup = BSC.Shared.EmployeeId.Create(supervisorRawId);
            if (sup.IsFailure) return Result<Employee>.Failure(sup.Error!);
            normalizedSupervisor = sup.Value.Value;
        }

        return Result<Employee>.Success(new Employee
        {
            EmployeeId = idResult.Value.Value,
            FullName = fullName.Trim(),
            Email = email.Trim().ToLowerInvariant(),
            JobTitle = jobTitle.Trim(),
            OrgUnitId = orgUnitId,
            CostCenter = costCenter.Trim().ToUpperInvariant(),
            SupervisorId = normalizedSupervisor,
            HierarchyLevel = level,
            LifecycleStatus = lifecycleStatus,
            HireDate = hireDate,
            SeparationDate = separationDate,
            LeaveStartDate = leaveStartDate,
            LeaveEndDate = leaveEndDate,
            CreatedBy = createdBy
        });
    }

    public Result UpdateLifecycle(
        EmployeeLifecycleStatus lifecycleStatus,
        DateOnly? hireDate,
        DateOnly? separationDate,
        DateOnly? leaveStartDate,
        DateOnly? leaveEndDate,
        string actorId)
    {
        if (leaveStartDate.HasValue && leaveEndDate.HasValue && leaveEndDate.Value < leaveStartDate.Value)
            return Result.Failure("LeaveEndDate cannot be earlier than LeaveStartDate.");

        if (hireDate.HasValue && separationDate.HasValue && separationDate.Value < hireDate.Value)
            return Result.Failure("SeparationDate cannot be earlier than HireDate.");

        LifecycleStatus = lifecycleStatus;
        HireDate = hireDate;
        SeparationDate = separationDate;
        LeaveStartDate = leaveStartDate;
        LeaveEndDate = leaveEndDate;
        TouchRevision(actorId);
        return Result.Success();
    }

    public void AssignTenant(long tenantId, string actorId)
    {
        if (tenantId <= 0) return;
        TenantId = tenantId;
        TouchRevision(actorId);
    }

    public Result UpdateDetails(
        string fullName,
        string email,
        string jobTitle,
        long orgUnitId,
        string costCenter,
        string? supervisorRawId,
        OrgHierarchyLevel level,
        EmployeeLifecycleStatus lifecycleStatus,
        DateOnly? hireDate,
        DateOnly? separationDate,
        DateOnly? leaveStartDate,
        DateOnly? leaveEndDate,
        string actorId)
    {
        if (string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(email))
            return Result.Failure("Employee full name and email are required.");
        if (orgUnitId <= 0)
            return Result.Failure("OrgUnitId must be positive.");
        if (string.IsNullOrWhiteSpace(costCenter))
            return Result.Failure("Cost center is required.");
        if (leaveStartDate.HasValue && leaveEndDate.HasValue && leaveEndDate.Value < leaveStartDate.Value)
            return Result.Failure("LeaveEndDate cannot be earlier than LeaveStartDate.");
        if (hireDate.HasValue && separationDate.HasValue && separationDate.Value < hireDate.Value)
            return Result.Failure("SeparationDate cannot be earlier than HireDate.");

        string? normalizedSupervisor = null;
        if (!string.IsNullOrWhiteSpace(supervisorRawId))
        {
            var sup = BSC.Shared.EmployeeId.Create(supervisorRawId);
            if (sup.IsFailure) return Result.Failure(sup.Error!);
            if (sup.Value.Value == EmployeeId)
                return Result.Failure("Employee cannot be their own supervisor.");
            normalizedSupervisor = sup.Value.Value;
        }

        FullName = fullName.Trim();
        Email = email.Trim().ToLowerInvariant();
        JobTitle = jobTitle.Trim();
        OrgUnitId = orgUnitId;
        CostCenter = costCenter.Trim().ToUpperInvariant();
        SupervisorId = normalizedSupervisor;
        HierarchyLevel = level;
        LifecycleStatus = lifecycleStatus;
        HireDate = hireDate;
        SeparationDate = separationDate;
        LeaveStartDate = leaveStartDate;
        LeaveEndDate = leaveEndDate;
        TouchRevision(actorId);
        return Result.Success();
    }

    public void Archive(string actorId)
    {
        Status = RecordStatus.Inactive;
        TouchRevision(actorId);
    }
}

public sealed class ActingDelegationWindow : AggregateRoot<long>
{
    private ActingDelegationWindow() { }

    public string PrincipalEmployeeId { get; private set; } = string.Empty;
    public string DelegateEmployeeId { get; private set; } = string.Empty;
    public string RoleName { get; private set; } = string.Empty;
    public string CostCenter { get; private set; } = string.Empty;
    public DateTime StartUtc { get; private set; }
    public DateTime EndUtc { get; private set; }
    public string? Reason { get; private set; }
    public bool IsRevoked { get; private set; }

    public static Result<ActingDelegationWindow> Grant(
        string principalRawId,
        string delegateRawId,
        string roleName,
        string costCenter,
        DateTime startUtc,
        DateTime endUtc,
        string? reason,
        string actorId)
    {
        var principal = EmployeeId.Create(principalRawId);
        if (principal.IsFailure) return Result<ActingDelegationWindow>.Failure(principal.Error!);

        var del = EmployeeId.Create(delegateRawId);
        if (del.IsFailure) return Result<ActingDelegationWindow>.Failure(del.Error!);

        if (principal.Value.Value == del.Value.Value)
            return Result<ActingDelegationWindow>.Failure("Principal and delegate cannot be the same employee.");

        if (endUtc <= startUtc)
            return Result<ActingDelegationWindow>.Failure("Delegation EndUtc must be after StartUtc.");

        var window = new ActingDelegationWindow
        {
            PrincipalEmployeeId = principal.Value.Value,
            DelegateEmployeeId = del.Value.Value,
            RoleName = roleName.Trim(),
            CostCenter = costCenter.Trim().ToUpperInvariant(),
            StartUtc = startUtc,
            EndUtc = endUtc,
            Reason = reason?.Trim(),
            CreatedBy = actorId
        };
        window.RaiseDomainEvent(new ActingDelegationGrantedDomainEvent(window.Id, window.PrincipalEmployeeId, window.DelegateEmployeeId, window.RoleName));
        return Result<ActingDelegationWindow>.Success(window);
    }

    public bool IsActiveAt(DateTime utcNow) => !IsRevoked && Status == RecordStatus.Active && utcNow >= StartUtc && utcNow <= EndUtc;

    public void Revoke(string actorId)
    {
        IsRevoked = true;
        TouchRevision(actorId);
    }
}
