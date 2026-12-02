using BSC.Domain.Common;
using BSC.Shared;

namespace BSC.Domain.Organization;

public sealed record BranchRegisteredDomainEvent(long BranchId, string BranchCode, string ActorId) : DomainEventBase;
public sealed record BranchStatusChangedDomainEvent(long BranchId, BranchStatus NewStatus, string ActorId) : DomainEventBase;
public sealed record BranchManagerAssignedDomainEvent(long BranchId, string BranchManagerEmployeeId, string FunctionalManagerEmployeeId, string ActorId) : DomainEventBase;

/// <summary>
/// Geographic hierarchy used for multi-location performance management:
/// Region -> Zone -> Branch. Regions and zones are lightweight geographic
/// nodes that stay decoupled from the 8-tier OrgUnit reporting hierarchy.
/// </summary>
public sealed class BranchRegion : AggregateRoot<long>
{
    private BranchRegion() { }

    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string? NameAm { get; private set; }
    public string? CoordinatorEmployeeId { get; private set; }
    public string? Notes { get; private set; }

    public static Result<BranchRegion> Create(
        string code, string name, string? nameAm, string? coordinatorEmployeeId, string? notes, string actorId)
    {
        if (string.IsNullOrWhiteSpace(code) || code.Trim().Length > 32)
            return Result<BranchRegion>.Failure("Region code is required and must be at most 32 characters.");
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 200)
            return Result<BranchRegion>.Failure("Region name is required and must be at most 200 characters.");

        string? coordinator = null;
        if (!string.IsNullOrWhiteSpace(coordinatorEmployeeId))
        {
            var parsed = EmployeeId.Create(coordinatorEmployeeId);
            if (parsed.IsFailure) return Result<BranchRegion>.Failure(parsed.Error!);
            coordinator = parsed.Value.Value;
        }

        return Result<BranchRegion>.Success(new BranchRegion
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            NameAm = string.IsNullOrWhiteSpace(nameAm) ? null : nameAm.Trim(),
            CoordinatorEmployeeId = coordinator,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            CreatedBy = actorId
        });
    }

    public Result UpdateDetails(string name, string? nameAm, string? coordinatorEmployeeId, string? notes, string actorId)
    {
        if (string.IsNullOrWhiteSpace(name)) return Result.Failure("Region name is required.");

        string? coordinator = null;
        if (!string.IsNullOrWhiteSpace(coordinatorEmployeeId))
        {
            var parsed = EmployeeId.Create(coordinatorEmployeeId);
            if (parsed.IsFailure) return Result.Failure(parsed.Error!);
            coordinator = parsed.Value.Value;
        }

        Name = name.Trim();
        NameAm = string.IsNullOrWhiteSpace(nameAm) ? null : nameAm.Trim();
        CoordinatorEmployeeId = coordinator;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        TouchRevision(actorId);
        return Result.Success();
    }

    public void Archive(string actorId) { Status = RecordStatus.Inactive; TouchRevision(actorId); }
    public void Restore(string actorId) { Status = RecordStatus.Active; TouchRevision(actorId); }
}

public sealed class BranchZone : AggregateRoot<long>
{
    private BranchZone() { }

    public long RegionId { get; private set; }
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string? NameAm { get; private set; }
    public string? ZoneManagerEmployeeId { get; private set; }

    public static Result<BranchZone> Create(
        long regionId, string code, string name, string? nameAm, string? zoneManagerEmployeeId, string actorId)
    {
        if (regionId <= 0) return Result<BranchZone>.Failure("A zone must belong to a region.");
        if (string.IsNullOrWhiteSpace(code) || code.Trim().Length > 32)
            return Result<BranchZone>.Failure("Zone code is required and must be at most 32 characters.");
        if (string.IsNullOrWhiteSpace(name)) return Result<BranchZone>.Failure("Zone name is required.");

        string? manager = null;
        if (!string.IsNullOrWhiteSpace(zoneManagerEmployeeId))
        {
            var parsed = EmployeeId.Create(zoneManagerEmployeeId);
            if (parsed.IsFailure) return Result<BranchZone>.Failure(parsed.Error!);
            manager = parsed.Value.Value;
        }

        return Result<BranchZone>.Success(new BranchZone
        {
            RegionId = regionId,
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            NameAm = string.IsNullOrWhiteSpace(nameAm) ? null : nameAm.Trim(),
            ZoneManagerEmployeeId = manager,
            CreatedBy = actorId
        });
    }

    public Result UpdateDetails(string name, string? nameAm, string? zoneManagerEmployeeId, string actorId)
    {
        if (string.IsNullOrWhiteSpace(name)) return Result.Failure("Zone name is required.");
        string? manager = null;
        if (!string.IsNullOrWhiteSpace(zoneManagerEmployeeId))
        {
            var parsed = EmployeeId.Create(zoneManagerEmployeeId);
            if (parsed.IsFailure) return Result.Failure(parsed.Error!);
            manager = parsed.Value.Value;
        }
        Name = name.Trim();
        NameAm = string.IsNullOrWhiteSpace(nameAm) ? null : nameAm.Trim();
        ZoneManagerEmployeeId = manager;
        TouchRevision(actorId);
        return Result.Success();
    }

    public void Archive(string actorId) { Status = RecordStatus.Inactive; TouchRevision(actorId); }
    public void Restore(string actorId) { Status = RecordStatus.Active; TouchRevision(actorId); }
}

public enum BranchStatus
{
    Planned = 1,
    Active = 2,
    TemporarilyClosed = 3,
    PermanentlyClosed = 4
}

public enum BranchOperationalType
{
    FullService = 1,
    SubOffice = 2,
    MicroBranch = 3,
    MobileUnit = 4,
    DigitalKiosk = 5
}

/// <summary>
/// First-class branch entity for multi-location management. A branch maps to one
/// OrgUnit (HierarchyLevel.Branch) so scorecard consolidation, cascading and
/// KPI aggregation reuse the existing organizational rollup pipeline, while the
/// branch record carries the geographic, operational and management attributes
/// the OrgUnit entity does not own.
/// Branch Manager (operational accountability) is stored separately from the
/// Functional Manager (line-of-business accountability).
/// </summary>
public sealed class Branch : AggregateRoot<long>
{
    private Branch() { }

    public string BranchCode { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string? NameAm { get; private set; }
    public long ZoneId { get; private set; }
    public long? OrgUnitId { get; private set; }
    public long? TenantId { get; private set; }
    public BranchStatus BranchStatus { get; private set; } = BranchStatus.Planned;
    public BranchOperationalType OperationalType { get; private set; } = BranchOperationalType.FullService;
    public string? BranchManagerEmployeeId { get; private set; }
    public string? FunctionalManagerEmployeeId { get; private set; }
    public string City { get; private set; } = string.Empty;
    public string? PhysicalAddress { get; private set; }
    public decimal? Latitude { get; private set; }
    public decimal? Longitude { get; private set; }
    public DateOnly? OpeningDate { get; private set; }
    public string? ContactPhone { get; private set; }
    public string? ContactEmail { get; private set; }
    public string? Notes { get; private set; }

    public static Result<Branch> Create(
        string branchCode,
        string name,
        string? nameAm,
        long zoneId,
        long? orgUnitId,
        BranchOperationalType operationalType,
        string? branchManagerEmployeeId,
        string? functionalManagerEmployeeId,
        string city,
        string? physicalAddress,
        decimal? latitude,
        decimal? longitude,
        DateOnly? openingDate,
        string? contactPhone,
        string? contactEmail,
        string? notes,
        string actorId)
    {
        if (string.IsNullOrWhiteSpace(branchCode) || branchCode.Trim().Length > 24)
            return Result<Branch>.Failure("Branch code is required and must be at most 24 characters.");
        if (string.IsNullOrWhiteSpace(name))
            return Result<Branch>.Failure("Branch name is required.");
        if (zoneId <= 0)
            return Result<Branch>.Failure("A branch must belong to a zone.");
        if (string.IsNullOrWhiteSpace(city))
            return Result<Branch>.Failure("Branch city is required.");

        if (latitude.HasValue && (latitude.Value < -90m || latitude.Value > 90m))
            return Result<Branch>.Failure("Latitude must be between -90 and 90 degrees.");
        if (longitude.HasValue && (longitude.Value < -180m || longitude.Value > 180m))
            return Result<Branch>.Failure("Longitude must be between -180 and 180 degrees.");
        if (latitude.HasValue != longitude.HasValue)
            return Result<Branch>.Failure("GPS coordinates must be provided together (latitude and longitude).");

        var branchManager = NormalizeManager(branchManagerEmployeeId, "branch manager");
        if (branchManager.IsFailure) return Result<Branch>.Failure(branchManager.Error!);
        var functionalManager = NormalizeManager(functionalManagerEmployeeId, "functional manager");
        if (functionalManager.IsFailure) return Result<Branch>.Failure(functionalManager.Error!);

        if (!string.IsNullOrWhiteSpace(contactEmail) && !contactEmail.Contains('@'))
            return Result<Branch>.Failure("Contact email is not valid.");

        var branch = new Branch
        {
            BranchCode = branchCode.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            NameAm = string.IsNullOrWhiteSpace(nameAm) ? null : nameAm.Trim(),
            ZoneId = zoneId,
            OrgUnitId = orgUnitId,
            OperationalType = operationalType,
            BranchManagerEmployeeId = branchManager.Value,
            FunctionalManagerEmployeeId = functionalManager.Value,
            City = city.Trim(),
            PhysicalAddress = string.IsNullOrWhiteSpace(physicalAddress) ? null : physicalAddress.Trim(),
            Latitude = latitude,
            Longitude = longitude,
            OpeningDate = openingDate,
            ContactPhone = string.IsNullOrWhiteSpace(contactPhone) ? null : contactPhone.Trim(),
            ContactEmail = string.IsNullOrWhiteSpace(contactEmail) ? null : contactEmail.Trim().ToLowerInvariant(),
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            CreatedBy = actorId
        };
        branch.RaiseDomainEvent(new BranchRegisteredDomainEvent(branch.Id, branch.BranchCode, actorId));
        return Result<Branch>.Success(branch);
    }

    private static Result<string?> NormalizeManager(string? rawId, string roleLabel)
    {
        if (string.IsNullOrWhiteSpace(rawId)) return Result<string?>.Success(null);
        var parsed = EmployeeId.Create(rawId);
        return parsed.IsFailure
            ? Result<string?>.Failure($"{roleLabel} employee id is not valid: {parsed.Error}")
            : Result<string?>.Success(parsed.Value.Value);
    }

    public Result UpdateDetails(
        string name, string? nameAm, long zoneId, long? orgUnitId, BranchOperationalType operationalType,
        string city, string? physicalAddress, decimal? latitude, decimal? longitude, DateOnly? openingDate,
        string? contactPhone, string? contactEmail, string? notes, string actorId)
    {
        if (string.IsNullOrWhiteSpace(name)) return Result.Failure("Branch name is required.");
        if (zoneId <= 0) return Result.Failure("A branch must belong to a zone.");
        if (string.IsNullOrWhiteSpace(city)) return Result.Failure("Branch city is required.");
        if (latitude.HasValue && (latitude.Value < -90m || latitude.Value > 90m))
            return Result.Failure("Latitude must be between -90 and 90 degrees.");
        if (longitude.HasValue && (longitude.Value < -180m || longitude.Value > 180m))
            return Result.Failure("Longitude must be between -180 and 180 degrees.");
        if (latitude.HasValue != longitude.HasValue)
            return Result.Failure("GPS coordinates must be provided together (latitude and longitude).");

        Name = name.Trim();
        NameAm = string.IsNullOrWhiteSpace(nameAm) ? null : nameAm.Trim();
        ZoneId = zoneId;
        OrgUnitId = orgUnitId;
        OperationalType = operationalType;
        City = city.Trim();
        PhysicalAddress = string.IsNullOrWhiteSpace(physicalAddress) ? null : physicalAddress.Trim();
        Latitude = latitude;
        Longitude = longitude;
        OpeningDate = openingDate;
        ContactPhone = string.IsNullOrWhiteSpace(contactPhone) ? null : contactPhone.Trim();
        ContactEmail = string.IsNullOrWhiteSpace(contactEmail) ? null : contactEmail.Trim().ToLowerInvariant();
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        TouchRevision(actorId);
        return Result.Success();
    }

    /// <summary>Branch Manager (operational) and Functional Manager (line of business) are assigned independently.</summary>
    public Result AssignManagement(string? branchManagerEmployeeId, string? functionalManagerEmployeeId, string actorId)
    {
        var branchManager = NormalizeManager(branchManagerEmployeeId, "branch manager");
        if (branchManager.IsFailure) return Result.Failure(branchManager.Error!);
        var functionalManager = NormalizeManager(functionalManagerEmployeeId, "functional manager");
        if (functionalManager.IsFailure) return Result.Failure(functionalManager.Error!);

        BranchManagerEmployeeId = branchManager.Value;
        FunctionalManagerEmployeeId = functionalManager.Value;
        TouchRevision(actorId);
        RaiseDomainEvent(new BranchManagerAssignedDomainEvent(Id, BranchManagerEmployeeId ?? string.Empty, FunctionalManagerEmployeeId ?? string.Empty, actorId));
        return Result.Success();
    }

    public Result ChangeStatus(BranchStatus newStatus, string actorId)
    {
        if (newStatus == BranchStatus) return Result.Success();
        if (BranchStatus == BranchStatus.PermanentlyClosed && newStatus != BranchStatus.PermanentlyClosed)
            return Result.Failure("A permanently closed branch cannot be reopened; register a successor branch instead.");
        if (newStatus == BranchStatus.Active && !OpeningDate.HasValue)
            return Result.Failure("A branch cannot be activated before its opening date is recorded.");

        BranchStatus = newStatus;
        TouchRevision(actorId);
        RaiseDomainEvent(new BranchStatusChangedDomainEvent(Id, newStatus, actorId));
        return Result.Success();
    }

    public void AssignTenant(long tenantId, string actorId)
    {
        if (tenantId <= 0) return;
        TenantId = tenantId;
        TouchRevision(actorId);
    }

    public bool IsOperational => BranchStatus is BranchStatus.Active or BranchStatus.TemporarilyClosed;

    public void Archive(string actorId) { Status = RecordStatus.Inactive; TouchRevision(actorId); }
    public void Restore(string actorId) { Status = RecordStatus.Active; TouchRevision(actorId); }
}
