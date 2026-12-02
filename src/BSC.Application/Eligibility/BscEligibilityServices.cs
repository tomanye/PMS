using AutoMapper;
using BSC.Application.Abstractions;
using BSC.Domain.Evaluation;
using BSC.Shared;
using FluentValidation;
using MediatR;

namespace BSC.Application.Eligibility;

public interface IBscEligibilityRepository
{
    Task<EmployeeBscEligibility?> FindAsync(long id, CancellationToken ct = default);
    Task<EmployeeBscEligibility?> FindByEmployeeAndPeriodAsync(string employeeId, long evaluationPeriodId, CancellationToken ct = default);
    Task<IReadOnlyList<EmployeeBscEligibility>> ListByPeriodAsync(
        long evaluationPeriodId,
        long? orgUnitId = null,
        BscEligibilityStatus? status = null,
        BscExclusionReason? reason = null,
        CancellationToken ct = default);
    Task<IReadOnlyList<EmployeeBscEligibility>> ListAllActiveAsync(CancellationToken ct = default);
    Task<HashSet<string>> GetNonEligibleEmployeeIdsAsync(long evaluationPeriodId, CancellationToken ct = default);
    Task AddAsync(EmployeeBscEligibility eligibility, CancellationToken ct = default);
    Task AddRangeAsync(IEnumerable<EmployeeBscEligibility> eligibilities, CancellationToken ct = default);
}

public sealed record EmployeeBscEligibilityDto(
    long Id,
    string EmployeeId,
    string EmployeeName,
    string JobTitle,
    long OrgUnitId,
    string OrgUnitName,
    string CostCenter,
    long EvaluationPeriodId,
    string PeriodCode,
    string PeriodName,
    BscEligibilityStatus EligibilityStatus,
    BscExclusionReason ExclusionReason,
    DateOnly EffectiveFrom,
    DateOnly EffectiveTo,
    int ActiveDaysInPeriod,
    int TotalPeriodDays,
    decimal ProratedWeightFactor,
    string? Justification,
    string? ApprovedByUserId,
    bool IsSystemDerived,
    bool IsScoreLocked,
    string? CreatedBy,
    DateTime CreationDateUtc,
    string? RevisedBy,
    DateTime? RevisionDateUtc);

public sealed record EligibilityReasonBreakdownDto(
    BscExclusionReason Reason,
    string ReasonLabel,
    int Count);

public sealed record DepartmentEligibilityBreakdownDto(
    long OrgUnitId,
    string OrgUnitCode,
    string OrgUnitName,
    int TotalEmployees,
    int EligibleCount,
    int PartiallyEligibleCount,
    int NonEligibleCount);

public sealed record PeriodEligibilitySummaryDto(
    long EvaluationPeriodId,
    string PeriodCode,
    string PeriodName,
    int TotalEvaluatedEmployees,
    int EligibleCount,
    int PartiallyEligibleCount,
    int NonEligibleCount,
    IReadOnlyList<EligibilityReasonBreakdownDto> ByReason,
    IReadOnlyList<DepartmentEligibilityBreakdownDto> ByDepartment);

public sealed class BscEligibilityMappingProfile : Profile
{
    public BscEligibilityMappingProfile()
    {
        CreateMap<EmployeeBscEligibility, EmployeeBscEligibilityDto>()
            .ForCtorParam(nameof(EmployeeBscEligibilityDto.EmployeeName), opt => opt.MapFrom(s => s.EmployeeId))
            .ForCtorParam(nameof(EmployeeBscEligibilityDto.JobTitle), opt => opt.MapFrom(_ => string.Empty))
            .ForCtorParam(nameof(EmployeeBscEligibilityDto.OrgUnitName), opt => opt.MapFrom(s => $"Unit #{s.OrgUnitId}"))
            .ForCtorParam(nameof(EmployeeBscEligibilityDto.PeriodCode), opt => opt.MapFrom(s => $"P-{s.EvaluationPeriodId}"))
            .ForCtorParam(nameof(EmployeeBscEligibilityDto.PeriodName), opt => opt.MapFrom(s => string.Empty))
            .ForCtorParam(nameof(EmployeeBscEligibilityDto.IsScoreLocked), opt => opt.MapFrom(s => s.IsScoreLocked));
    }
}

// --- Commands ---
public sealed record EvaluatePeriodEligibilityCommand(
    long EvaluationPeriodId,
    long? OrgUnitId = null,
    bool OverwriteManualOverrides = false,
    int MinimumActiveDays = BscEligibilityPolicy.DefaultMinimumActiveDaysThreshold) : ICommand<int>, IRequirePermission
{
    public string RequiredPermission => BscPermissions.EligibilityCreate;
}

public sealed record SetEmployeeBscEligibilityCommand(
    string EmployeeId,
    long EvaluationPeriodId,
    BscEligibilityStatus EligibilityStatus,
    BscExclusionReason ExclusionReason,
    DateOnly EffectiveFrom,
    DateOnly EffectiveTo,
    int ActiveDaysInPeriod,
    string Justification) : ICommand<long>, IRequirePermission
{
    public string RequiredPermission => BscPermissions.EligibilityUpdate;
}

public sealed record BulkUpdateBscEligibilityCommand(
    long EvaluationPeriodId,
    IReadOnlyList<string> EmployeeIds,
    BscEligibilityStatus EligibilityStatus,
    BscExclusionReason ExclusionReason,
    DateOnly EffectiveFrom,
    DateOnly EffectiveTo,
    int? ActiveDaysOverride,
    string Justification) : ICommand<int>, IRequirePermission
{
    public string RequiredPermission => BscPermissions.EligibilityApprove;
}

// --- Queries ---
public sealed record GetEmployeeBscEligibilityQuery(
    long EvaluationPeriodId,
    long? OrgUnitId = null,
    BscEligibilityStatus? Status = null,
    BscExclusionReason? Reason = null,
    string? Search = null) : IQuery<IReadOnlyList<EmployeeBscEligibilityDto>>;

public sealed record GetPeriodEligibilitySummaryQuery(
    long EvaluationPeriodId,
    long? OrgUnitId = null) : IQuery<PeriodEligibilitySummaryDto>;

// --- FluentValidation Validators ---
public sealed class EvaluatePeriodEligibilityValidator : AbstractValidator<EvaluatePeriodEligibilityCommand>
{
    public EvaluatePeriodEligibilityValidator()
    {
        RuleFor(x => x.EvaluationPeriodId).GreaterThan(0);
        RuleFor(x => x.MinimumActiveDays).InclusiveBetween(1, 366);
    }
}

public sealed class SetEmployeeBscEligibilityValidator : AbstractValidator<SetEmployeeBscEligibilityCommand>
{
    public SetEmployeeBscEligibilityValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty().MaximumLength(8);
        RuleFor(x => x.EvaluationPeriodId).GreaterThan(0);
        RuleFor(x => x.EligibilityStatus).IsInEnum();
        RuleFor(x => x.ExclusionReason).IsInEnum();
        RuleFor(x => x.EffectiveTo).GreaterThanOrEqualTo(x => x.EffectiveFrom)
            .WithMessage("EffectiveTo must be on or after EffectiveFrom.");
        RuleFor(x => x.ActiveDaysInPeriod).GreaterThanOrEqualTo(0);
        RuleFor(x => x.ActiveDaysInPeriod)
            .GreaterThan(0)
            .When(x => x.EligibilityStatus == BscEligibilityStatus.PartiallyEligible)
            .WithMessage("PartiallyEligible status requires ActiveDaysInPeriod greater than 0 for prorated calculation.");
        RuleFor(x => x.Justification)
            .Must(j => !string.IsNullOrWhiteSpace(j))
            .WithMessage("Manual eligibility assignment or override requires a documented justification.")
            .MaximumLength(1000);
        RuleFor(x => x.ExclusionReason)
            .NotEqual(BscExclusionReason.None)
            .When(x => x.EligibilityStatus is BscEligibilityStatus.NonEligible or BscEligibilityStatus.PartiallyEligible)
            .WithMessage("Non-Eligible and PartiallyEligible statuses require a valid ExclusionReason.");
        RuleFor(x => x.ExclusionReason)
            .Equal(BscExclusionReason.None)
            .When(x => x.EligibilityStatus == BscEligibilityStatus.Eligible)
            .WithMessage("Eligible status must have ExclusionReason = None.");
    }
}

public sealed class BulkUpdateBscEligibilityValidator : AbstractValidator<BulkUpdateBscEligibilityCommand>
{
    public BulkUpdateBscEligibilityValidator()
    {
        RuleFor(x => x.EvaluationPeriodId).GreaterThan(0);
        RuleFor(x => x.EmployeeIds).NotEmpty().WithMessage("Select at least one employee for bulk eligibility update.");
        RuleForEach(x => x.EmployeeIds).NotEmpty().MaximumLength(8);
        RuleFor(x => x.EligibilityStatus).IsInEnum();
        RuleFor(x => x.ExclusionReason).IsInEnum();
        RuleFor(x => x.EffectiveTo).GreaterThanOrEqualTo(x => x.EffectiveFrom)
            .WithMessage("EffectiveTo must be on or after EffectiveFrom.");
        RuleFor(x => x.ActiveDaysOverride)
            .GreaterThanOrEqualTo(0)
            .When(x => x.ActiveDaysOverride.HasValue);
        RuleFor(x => x.ActiveDaysOverride)
            .GreaterThan(0)
            .When(x => x.EligibilityStatus == BscEligibilityStatus.PartiallyEligible && x.ActiveDaysOverride.HasValue)
            .WithMessage("PartiallyEligible status requires ActiveDaysOverride greater than 0.");
        RuleFor(x => x.Justification)
            .Must(j => !string.IsNullOrWhiteSpace(j))
            .WithMessage("Bulk eligibility update requires a documented justification.")
            .MaximumLength(1000);
        RuleFor(x => x.ExclusionReason)
            .NotEqual(BscExclusionReason.None)
            .When(x => x.EligibilityStatus is BscEligibilityStatus.NonEligible or BscEligibilityStatus.PartiallyEligible)
            .WithMessage("Non-Eligible and PartiallyEligible statuses require a specific ExclusionReason.");
        RuleFor(x => x.ExclusionReason)
            .Equal(BscExclusionReason.None)
            .When(x => x.EligibilityStatus == BscEligibilityStatus.Eligible)
            .WithMessage("Eligible status must have ExclusionReason = None.");
    }
}

// --- Command Handlers ---
public sealed class BscEligibilityCommandHandlers(
    IBscEligibilityRepository eligibilityRepo,
    IBscReadRepository readRepo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser) :
    IRequestHandler<EvaluatePeriodEligibilityCommand, Result<int>>,
    IRequestHandler<SetEmployeeBscEligibilityCommand, Result<long>>,
    IRequestHandler<BulkUpdateBscEligibilityCommand, Result<int>>
{
    public async Task<Result<int>> Handle(EvaluatePeriodEligibilityCommand request, CancellationToken ct)
    {
        var periods = await readRepo.GetReportingPeriodsAsync(ct);
        var period = periods.FirstOrDefault(p => p.Id == request.EvaluationPeriodId);
        if (period is null)
            return Result<int>.Failure($"Evaluation period #{request.EvaluationPeriodId} was not found.");

        var employees = await readRepo.GetEmployeesAsync(ct);
        var scopedEmployees = employees
            .Where(e => !request.OrgUnitId.HasValue || e.OrgUnitId == request.OrgUnitId.Value)
            .Where(e => currentUser.HasUnrestrictedEnterpriseScope ||
                        e.CostCenter.StartsWith(currentUser.CostCenterPrefix3, StringComparison.OrdinalIgnoreCase))
            .ToList();

        var existingMap = (await eligibilityRepo.ListByPeriodAsync(request.EvaluationPeriodId, request.OrgUnitId, null, null, ct))
            .ToDictionary(x => x.EmployeeId, StringComparer.OrdinalIgnoreCase);

        var actor = currentUser.IsAuthenticated ? currentUser.EmployeeId.Value : "SYSTEM";
        var toAdd = new List<EmployeeBscEligibility>();
        var processed = 0;

        foreach (var emp in scopedEmployees)
        {
            var outcome = BscEligibilityPolicy.Evaluate(emp, period, request.MinimumActiveDays);

            if (existingMap.TryGetValue(emp.EmployeeId, out var existing))
            {
                if (!existing.IsSystemDerived && !request.OverwriteManualOverrides)
                    continue;

                var tracked = await eligibilityRepo.FindAsync(existing.Id, ct);
                if (tracked is null) continue;

                var upd = tracked.ApplySystemEvaluation(
                    outcome.Status, outcome.Reason, outcome.EffectiveFrom, outcome.EffectiveTo,
                    outcome.ActiveDaysInPeriod, outcome.TotalPeriodDays, outcome.Justification, actor);
                if (upd.IsSuccess) processed++;
            }
            else
            {
                var created = EmployeeBscEligibility.Create(
                    emp.EmployeeId, period.Id, emp.OrgUnitId, emp.CostCenter,
                    outcome.Status, outcome.Reason, outcome.EffectiveFrom, outcome.EffectiveTo,
                    outcome.ActiveDaysInPeriod, outcome.TotalPeriodDays, outcome.Justification,
                    actor, isSystemDerived: true, actorId: actor);
                if (created.IsSuccess)
                {
                    toAdd.Add(created.Value!);
                    processed++;
                }
            }
        }

        if (toAdd.Count > 0)
            await eligibilityRepo.AddRangeAsync(toAdd, ct);

        await uow.SaveChangesAsync(ct);
        return Result<int>.Success(processed);
    }

    public async Task<Result<long>> Handle(SetEmployeeBscEligibilityCommand request, CancellationToken ct)
    {
        var empIdRes = EmployeeId.Create(request.EmployeeId);
        if (empIdRes.IsFailure) return Result<long>.Failure(empIdRes.Error!);

        var periods = await readRepo.GetReportingPeriodsAsync(ct);
        var period = periods.FirstOrDefault(p => p.Id == request.EvaluationPeriodId);
        if (period is null)
            return Result<long>.Failure($"Evaluation period #{request.EvaluationPeriodId} was not found.");

        if (request.EffectiveFrom > period.EndDate || request.EffectiveTo < period.StartDate)
            return Result<long>.Failure($"Effective window ({request.EffectiveFrom:yyyy-MM-dd} to {request.EffectiveTo:yyyy-MM-dd}) must overlap evaluation period {period.Code} ({period.StartDate:yyyy-MM-dd} to {period.EndDate:yyyy-MM-dd}).");

        var employees = await readRepo.GetEmployeesAsync(ct);
        var employee = employees.FirstOrDefault(e => e.EmployeeId == empIdRes.Value.Value);
        if (employee is null)
            return Result<long>.Failure($"Employee {empIdRes.Value.Value} was not found.");

        if (!currentUser.HasUnrestrictedEnterpriseScope &&
            !employee.CostCenter.StartsWith(currentUser.CostCenterPrefix3, StringComparison.OrdinalIgnoreCase))
        {
            return Result<long>.Failure($"Access denied: Employee {employee.EmployeeId} ({employee.CostCenter}) is outside your authorized cost-center scope.");
        }

        var totalPeriodDays = period.EndDate.DayNumber - period.StartDate.DayNumber + 1;
        var activeDays = request.EligibilityStatus switch
        {
            BscEligibilityStatus.NonEligible => 0,
            BscEligibilityStatus.Eligible => request.ActiveDaysInPeriod == 0 ? totalPeriodDays : Math.Min(request.ActiveDaysInPeriod, totalPeriodDays),
            _ => Math.Min(request.ActiveDaysInPeriod, totalPeriodDays)
        };

        var actor = currentUser.IsAuthenticated ? currentUser.EmployeeId.Value : "SYSTEM";
        var existing = await eligibilityRepo.FindByEmployeeAndPeriodAsync(employee.EmployeeId, period.Id, ct);

        if (existing is not null)
        {
            var ovr = existing.OverrideEligibility(
                request.EligibilityStatus, request.ExclusionReason,
                request.EffectiveFrom, request.EffectiveTo,
                activeDays, totalPeriodDays,
                request.Justification, actor);
            if (ovr.IsFailure) return Result<long>.Failure(ovr.Error!);

            await uow.SaveChangesAsync(ct);
            return Result<long>.Success(existing.Id);
        }

        var created = EmployeeBscEligibility.Create(
            employee.EmployeeId, period.Id, employee.OrgUnitId, employee.CostCenter,
            request.EligibilityStatus, request.ExclusionReason,
            request.EffectiveFrom, request.EffectiveTo,
            activeDays, totalPeriodDays,
            request.Justification, actor, isSystemDerived: false, actorId: actor);

        if (created.IsFailure) return Result<long>.Failure(created.Error!);

        await eligibilityRepo.AddAsync(created.Value!, ct);
        await uow.SaveChangesAsync(ct);
        return Result<long>.Success(created.Value!.Id);
    }

    public async Task<Result<int>> Handle(BulkUpdateBscEligibilityCommand request, CancellationToken ct)
    {
        var periods = await readRepo.GetReportingPeriodsAsync(ct);
        var period = periods.FirstOrDefault(p => p.Id == request.EvaluationPeriodId);
        if (period is null)
            return Result<int>.Failure($"Evaluation period #{request.EvaluationPeriodId} was not found.");

        if (request.EffectiveFrom > period.EndDate || request.EffectiveTo < period.StartDate)
            return Result<int>.Failure($"Effective window ({request.EffectiveFrom:yyyy-MM-dd} to {request.EffectiveTo:yyyy-MM-dd}) must overlap evaluation period {period.Code} ({period.StartDate:yyyy-MM-dd} to {period.EndDate:yyyy-MM-dd}).");

        var totalPeriodDays = period.EndDate.DayNumber - period.StartDate.DayNumber + 1;
        var overlapStart = request.EffectiveFrom > period.StartDate ? request.EffectiveFrom : period.StartDate;
        var overlapEnd = request.EffectiveTo < period.EndDate ? request.EffectiveTo : period.EndDate;
        var spanDays = overlapEnd.DayNumber - overlapStart.DayNumber + 1;

        var activeDays = request.EligibilityStatus switch
        {
            BscEligibilityStatus.NonEligible => 0,
            BscEligibilityStatus.Eligible => totalPeriodDays,
            _ => Math.Clamp(request.ActiveDaysOverride ?? spanDays, 0, totalPeriodDays)
        };

        var employees = (await readRepo.GetEmployeesAsync(ct)).ToDictionary(e => e.EmployeeId, StringComparer.OrdinalIgnoreCase);
        var targetEmployees = new List<Domain.Organization.Employee>();

        foreach (var rawId in request.EmployeeIds.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var idRes = EmployeeId.Create(rawId);
            if (idRes.IsFailure) return Result<int>.Failure(idRes.Error!);
            if (!employees.TryGetValue(idRes.Value.Value, out var employee))
                return Result<int>.Failure($"Employee {idRes.Value.Value} was not found.");

            if (!currentUser.HasUnrestrictedEnterpriseScope &&
                !employee.CostCenter.StartsWith(currentUser.CostCenterPrefix3, StringComparison.OrdinalIgnoreCase))
            {
                return Result<int>.Failure($"Access denied: Employee {employee.EmployeeId} ({employee.CostCenter}) is outside your authorized cost-center scope.");
            }

            targetEmployees.Add(employee);
        }

        var actor = currentUser.IsAuthenticated ? currentUser.EmployeeId.Value : "SYSTEM";
        var updatedCount = 0;

        foreach (var employee in targetEmployees)
        {
            var existing = await eligibilityRepo.FindByEmployeeAndPeriodAsync(employee.EmployeeId, period.Id, ct);
            if (existing is not null)
            {
                var ovr = existing.OverrideEligibility(
                    request.EligibilityStatus, request.ExclusionReason,
                    request.EffectiveFrom, request.EffectiveTo,
                    activeDays, totalPeriodDays,
                    request.Justification, actor);
                if (ovr.IsFailure) return Result<int>.Failure(ovr.Error!);
                updatedCount++;
            }
            else
            {
                var created = EmployeeBscEligibility.Create(
                    employee.EmployeeId, period.Id, employee.OrgUnitId, employee.CostCenter,
                    request.EligibilityStatus, request.ExclusionReason,
                    request.EffectiveFrom, request.EffectiveTo,
                    activeDays, totalPeriodDays,
                    request.Justification, actor, isSystemDerived: false, actorId: actor);
                if (created.IsFailure) return Result<int>.Failure(created.Error!);
                await eligibilityRepo.AddAsync(created.Value!, ct);
                updatedCount++;
            }
        }

        await uow.SaveChangesAsync(ct);
        return Result<int>.Success(updatedCount);
    }
}

// --- Query Handlers ---
public sealed class BscEligibilityQueryHandlers(
    IBscEligibilityRepository eligibilityRepo,
    IBscReadRepository readRepo,
    IMapper mapper,
    ICurrentUserContext currentUser) :
    IRequestHandler<GetEmployeeBscEligibilityQuery, IReadOnlyList<EmployeeBscEligibilityDto>>,
    IRequestHandler<GetPeriodEligibilitySummaryQuery, PeriodEligibilitySummaryDto>
{
    public async Task<IReadOnlyList<EmployeeBscEligibilityDto>> Handle(GetEmployeeBscEligibilityQuery request, CancellationToken ct)
    {
        var items = await eligibilityRepo.ListByPeriodAsync(
            request.EvaluationPeriodId, request.OrgUnitId, request.Status, request.Reason, ct);

        var employees = (await readRepo.GetEmployeesAsync(ct)).ToDictionary(e => e.EmployeeId, StringComparer.OrdinalIgnoreCase);
        var units = (await readRepo.GetOrgUnitsAsync(ct)).ToDictionary(u => u.Id);
        var periods = (await readRepo.GetReportingPeriodsAsync(ct)).ToDictionary(p => p.Id);

        var dtos = new List<EmployeeBscEligibilityDto>(items.Count);
        foreach (var item in items)
        {
            if (!currentUser.HasUnrestrictedEnterpriseScope &&
                !item.CostCenter.StartsWith(currentUser.CostCenterPrefix3, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            employees.TryGetValue(item.EmployeeId, out var emp);
            units.TryGetValue(item.OrgUnitId, out var unit);
            periods.TryGetValue(item.EvaluationPeriodId, out var period);

            var baseDto = mapper.Map<EmployeeBscEligibilityDto>(item);
            var enriched = baseDto with
            {
                EmployeeName = emp?.FullName ?? item.EmployeeId,
                JobTitle = emp?.JobTitle ?? "Employee",
                OrgUnitName = unit?.Name ?? $"Unit #{item.OrgUnitId}",
                PeriodCode = period?.Code ?? $"P-{item.EvaluationPeriodId}",
                PeriodName = period?.Name ?? "Evaluation Period"
            };

            if (!string.IsNullOrWhiteSpace(request.Search))
            {
                var term = request.Search.Trim();
                if (!enriched.EmployeeId.Contains(term, StringComparison.OrdinalIgnoreCase) &&
                    !enriched.EmployeeName.Contains(term, StringComparison.OrdinalIgnoreCase) &&
                    !enriched.OrgUnitName.Contains(term, StringComparison.OrdinalIgnoreCase) &&
                    !enriched.CostCenter.Contains(term, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
            }

            dtos.Add(enriched);
        }

        return dtos;
    }

    public async Task<PeriodEligibilitySummaryDto> Handle(GetPeriodEligibilitySummaryQuery request, CancellationToken ct)
    {
        var periods = (await readRepo.GetReportingPeriodsAsync(ct)).ToDictionary(p => p.Id);
        periods.TryGetValue(request.EvaluationPeriodId, out var period);

        var units = (await readRepo.GetOrgUnitsAsync(ct)).ToDictionary(u => u.Id);
        var items = (await eligibilityRepo.ListByPeriodAsync(request.EvaluationPeriodId, request.OrgUnitId, null, null, ct))
            .Where(x => currentUser.HasUnrestrictedEnterpriseScope ||
                        x.CostCenter.StartsWith(currentUser.CostCenterPrefix3, StringComparison.OrdinalIgnoreCase))
            .ToList();

        var reasonBreakdown = Enum.GetValues<BscExclusionReason>()
            .Where(r => r != BscExclusionReason.None)
            .Select(r => new EligibilityReasonBreakdownDto(
                r,
                r.ToString(),
                items.Count(x => x.ExclusionReason == r)))
            .ToList();

        var deptBreakdown = items
            .GroupBy(x => x.OrgUnitId)
            .Select(g =>
            {
                units.TryGetValue(g.Key, out var unit);
                return new DepartmentEligibilityBreakdownDto(
                    g.Key,
                    unit?.Code ?? $"ORG-{g.Key}",
                    unit?.Name ?? $"Unit #{g.Key}",
                    g.Count(),
                    g.Count(x => x.EligibilityStatus == BscEligibilityStatus.Eligible),
                    g.Count(x => x.EligibilityStatus == BscEligibilityStatus.PartiallyEligible),
                    g.Count(x => x.EligibilityStatus == BscEligibilityStatus.NonEligible));
            })
            .OrderByDescending(d => d.TotalEmployees)
            .ToList();

        return new PeriodEligibilitySummaryDto(
            request.EvaluationPeriodId,
            period?.Code ?? $"P-{request.EvaluationPeriodId}",
            period?.Name ?? "Evaluation Period",
            items.Count,
            items.Count(x => x.EligibilityStatus == BscEligibilityStatus.Eligible),
            items.Count(x => x.EligibilityStatus == BscEligibilityStatus.PartiallyEligible),
            items.Count(x => x.EligibilityStatus == BscEligibilityStatus.NonEligible),
            reasonBreakdown,
            deptBreakdown);
    }
}
