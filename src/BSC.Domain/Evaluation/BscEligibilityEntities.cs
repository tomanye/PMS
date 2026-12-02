using BSC.Domain.Common;
using BSC.Domain.Organization;
using BSC.Domain.Scorecard;
using BSC.Shared;

namespace BSC.Domain.Evaluation;

public enum BscEligibilityStatus
{
    Eligible = 1,
    PartiallyEligible = 2,
    NonEligible = 3
}

public enum BscExclusionReason
{
    None = 0,
    MaternityLeave = 1,
    SickLeave = 2,
    ExtendedLeave = 3,
    Separated = 4,
    NewHireProbation = 5,
    Other = 6
}

public sealed record EmployeeBscEligibilityEvaluatedDomainEvent(
    long EligibilityId,
    string EmployeeId,
    long EvaluationPeriodId,
    BscEligibilityStatus EligibilityStatus,
    bool IsSystemDerived) : DomainEventBase;

public sealed record EmployeeBscEligibilityOverriddenDomainEvent(
    long EligibilityId,
    string EmployeeId,
    long EvaluationPeriodId,
    BscEligibilityStatus PreviousStatus,
    BscEligibilityStatus NewStatus,
    BscExclusionReason ExclusionReason,
    string ApprovedByUserId) : DomainEventBase;

public sealed class EmployeeBscEligibility : AggregateRoot<long>
{
    private EmployeeBscEligibility() { }

    public string EmployeeId { get; private set; } = string.Empty;
    public long EvaluationPeriodId { get; private set; }
    public long OrgUnitId { get; private set; }
    public string CostCenter { get; private set; } = string.Empty;
    public BscEligibilityStatus EligibilityStatus { get; private set; }
    public BscExclusionReason ExclusionReason { get; private set; }
    public DateOnly EffectiveFrom { get; private set; }
    public DateOnly EffectiveTo { get; private set; }
    public int ActiveDaysInPeriod { get; private set; }
    public int TotalPeriodDays { get; private set; }
    public decimal ProratedWeightFactor { get; private set; }
    public string Justification { get; private set; } = string.Empty;
    public string? ApprovedByUserId { get; private set; }
    public bool IsSystemDerived { get; private set; }

    public bool IsScoreLocked => EligibilityStatus == BscEligibilityStatus.NonEligible;

    public static Result<EmployeeBscEligibility> Create(
        string rawEmployeeId,
        long evaluationPeriodId,
        long orgUnitId,
        string costCenter,
        BscEligibilityStatus eligibilityStatus,
        BscExclusionReason exclusionReason,
        DateOnly effectiveFrom,
        DateOnly effectiveTo,
        int activeDaysInPeriod,
        int totalPeriodDays,
        string? justification,
        string? approvedByUserId,
        bool isSystemDerived,
        string actorId = "SYSTEM")
    {
        var emp = Shared.EmployeeId.Create(rawEmployeeId);
        if (emp.IsFailure) return Result<EmployeeBscEligibility>.Failure(emp.Error!);

        var invariant = ValidateInvariants(
            eligibilityStatus, exclusionReason, effectiveFrom, effectiveTo,
            activeDaysInPeriod, totalPeriodDays, justification, approvedByUserId, isSystemDerived);
        if (invariant.IsFailure) return Result<EmployeeBscEligibility>.Failure(invariant.Error!);

        var normalizedFactor = CalculateProratedWeightFactor(eligibilityStatus, activeDaysInPeriod, totalPeriodDays);
        var entity = new EmployeeBscEligibility
        {
            EmployeeId = emp.Value.Value,
            EvaluationPeriodId = evaluationPeriodId,
            OrgUnitId = orgUnitId,
            CostCenter = string.IsNullOrWhiteSpace(costCenter) ? "CORP01" : costCenter.Trim().ToUpperInvariant(),
            EligibilityStatus = eligibilityStatus,
            ExclusionReason = eligibilityStatus == BscEligibilityStatus.Eligible ? BscExclusionReason.None : exclusionReason,
            EffectiveFrom = effectiveFrom,
            EffectiveTo = effectiveTo,
            ActiveDaysInPeriod = eligibilityStatus == BscEligibilityStatus.NonEligible ? 0 : activeDaysInPeriod,
            TotalPeriodDays = totalPeriodDays,
            ProratedWeightFactor = normalizedFactor,
            Justification = justification!.Trim(),
            ApprovedByUserId = NormalizeActorId(approvedByUserId),
            IsSystemDerived = isSystemDerived,
            CreatedBy = NormalizeActorId(actorId) ?? "SYSTEM"
        };

        entity.RaiseDomainEvent(new EmployeeBscEligibilityEvaluatedDomainEvent(
            entity.Id, entity.EmployeeId, entity.EvaluationPeriodId, entity.EligibilityStatus, entity.IsSystemDerived));

        return Result<EmployeeBscEligibility>.Success(entity);
    }

    public Result ApplySystemEvaluation(
        BscEligibilityStatus eligibilityStatus,
        BscExclusionReason exclusionReason,
        DateOnly effectiveFrom,
        DateOnly effectiveTo,
        int activeDaysInPeriod,
        int totalPeriodDays,
        string? justification,
        string actorId = "SYSTEM")
    {
        var invariant = ValidateInvariants(
            eligibilityStatus, exclusionReason, effectiveFrom, effectiveTo,
            activeDaysInPeriod, totalPeriodDays, justification, actorId, isSystemDerived: true);
        if (invariant.IsFailure) return invariant;

        EligibilityStatus = eligibilityStatus;
        ExclusionReason = eligibilityStatus == BscEligibilityStatus.Eligible ? BscExclusionReason.None : exclusionReason;
        EffectiveFrom = effectiveFrom;
        EffectiveTo = effectiveTo;
        ActiveDaysInPeriod = eligibilityStatus == BscEligibilityStatus.NonEligible ? 0 : activeDaysInPeriod;
        TotalPeriodDays = totalPeriodDays;
        ProratedWeightFactor = CalculateProratedWeightFactor(eligibilityStatus, activeDaysInPeriod, totalPeriodDays);
        Justification = justification!.Trim();
        IsSystemDerived = true;
        TouchRevision(NormalizeActorId(actorId) ?? "SYSTEM");

        RaiseDomainEvent(new EmployeeBscEligibilityEvaluatedDomainEvent(
            Id, EmployeeId, EvaluationPeriodId, EligibilityStatus, true));

        return Result.Success();
    }

    public Result OverrideEligibility(
        BscEligibilityStatus newStatus,
        BscExclusionReason reason,
        DateOnly effectiveFrom,
        DateOnly effectiveTo,
        int activeDaysInPeriod,
        int totalPeriodDays,
        string justification,
        string approvedByUserId)
    {
        var invariant = ValidateInvariants(
            newStatus, reason, effectiveFrom, effectiveTo,
            activeDaysInPeriod, totalPeriodDays, justification, approvedByUserId, isSystemDerived: false);
        if (invariant.IsFailure) return invariant;

        var previous = EligibilityStatus;
        var approver = NormalizeActorId(approvedByUserId)!;

        EligibilityStatus = newStatus;
        ExclusionReason = newStatus == BscEligibilityStatus.Eligible ? BscExclusionReason.None : reason;
        EffectiveFrom = effectiveFrom;
        EffectiveTo = effectiveTo;
        ActiveDaysInPeriod = newStatus == BscEligibilityStatus.NonEligible ? 0 : activeDaysInPeriod;
        TotalPeriodDays = totalPeriodDays;
        ProratedWeightFactor = CalculateProratedWeightFactor(newStatus, activeDaysInPeriod, totalPeriodDays);
        Justification = justification.Trim();
        ApprovedByUserId = approver;
        IsSystemDerived = false;
        TouchRevision(approver);

        RaiseDomainEvent(new EmployeeBscEligibilityOverriddenDomainEvent(
            Id, EmployeeId, EvaluationPeriodId, previous, EligibilityStatus, ExclusionReason, approver));

        return Result.Success();
    }

    public Result EnsureEditableForScoring() =>
        EligibilityStatus == BscEligibilityStatus.NonEligible
            ? Result.Failure($"Employee {EmployeeId} is Non-Eligible ({ExclusionReason}) for evaluation period #{EvaluationPeriodId}. Execute an explicit eligibility status change workflow before submitting or modifying scores.")
            : Result.Success();

    public decimal ProrateValue(decimal fullPeriodValue) =>
        Math.Round(fullPeriodValue * ProratedWeightFactor, 2, MidpointRounding.AwayFromZero);

    public decimal ProrateTarget(decimal fullPeriodTarget) => ProrateValue(fullPeriodTarget);

    public decimal ProrateWeightedScore(decimal achievementPercent, decimal kpiWeightPercent) =>
        Math.Round(achievementPercent * (kpiWeightPercent / 100.00m) * ProratedWeightFactor, 2, MidpointRounding.AwayFromZero);

    public static decimal CalculateProratedWeightFactor(BscEligibilityStatus status, int activeDaysInPeriod, int totalPeriodDays) =>
        status switch
        {
            BscEligibilityStatus.NonEligible => 0.0000m,
            BscEligibilityStatus.Eligible when activeDaysInPeriod >= totalPeriodDays => 1.0000m,
            _ => totalPeriodDays <= 0 ? 0.0000m : Math.Clamp(Math.Round((decimal)activeDaysInPeriod / totalPeriodDays, 4), 0.0000m, 1.0000m)
        };

    private static Result ValidateInvariants(
        BscEligibilityStatus status,
        BscExclusionReason reason,
        DateOnly effectiveFrom,
        DateOnly effectiveTo,
        int activeDaysInPeriod,
        int totalPeriodDays,
        string? justification,
        string? approvedByUserId,
        bool isSystemDerived)
    {
        if (effectiveTo < effectiveFrom)
            return Result.Failure("EffectiveTo date must be on or after EffectiveFrom date.");

        if (totalPeriodDays <= 0)
            return Result.Failure("TotalPeriodDays must be greater than zero.");

        if (activeDaysInPeriod < 0 || activeDaysInPeriod > totalPeriodDays)
            return Result.Failure($"ActiveDaysInPeriod ({activeDaysInPeriod}) must be between 0 and TotalPeriodDays ({totalPeriodDays}).");

        if (string.IsNullOrWhiteSpace(justification))
            return Result.Failure("Justification is mandatory for all BSC eligibility assignments and overrides.");

        if (justification.Trim().Length > 1000)
            return Result.Failure("Justification cannot exceed 1000 characters.");

        if (status == BscEligibilityStatus.NonEligible && reason == BscExclusionReason.None)
            return Result.Failure("Non-Eligible status requires a specific ExclusionReason (e.g., MaternityLeave, SickLeave, ExtendedLeave, Separated, NewHireProbation, Other).");

        if (status == BscEligibilityStatus.PartiallyEligible)
        {
            if (reason == BscExclusionReason.None)
                return Result.Failure("PartiallyEligible status requires a proration reason (e.g., NewHireProbation, MaternityLeave, SickLeave, ExtendedLeave, Separated, Other).");

            if (activeDaysInPeriod <= 0 || activeDaysInPeriod >= totalPeriodDays)
                return Result.Failure($"PartiallyEligible status requires ActiveDaysInPeriod between 1 and {totalPeriodDays - 1} for prorated calculation.");
        }

        if (status == BscEligibilityStatus.Eligible)
        {
            if (reason != BscExclusionReason.None)
                return Result.Failure("Eligible status must use ExclusionReason.None.");

            if (activeDaysInPeriod <= 0)
                return Result.Failure("Eligible status requires ActiveDaysInPeriod greater than zero.");
        }

        if (!isSystemDerived && string.IsNullOrWhiteSpace(approvedByUserId))
            return Result.Failure("Manual eligibility override requires ApprovedByUserId.");

        return Result.Success();
    }

    private static string? NormalizeActorId(string? actorId)
    {
        if (string.IsNullOrWhiteSpace(actorId)) return null;
        var res = Shared.EmployeeId.Create(actorId);
        return res.IsSuccess ? res.Value.Value : actorId.Trim()[..Math.Min(8, actorId.Trim().Length)];
    }
}

public sealed record EligibilityEvaluationOutcome(
    BscEligibilityStatus Status,
    BscExclusionReason Reason,
    DateOnly EffectiveFrom,
    DateOnly EffectiveTo,
    int ActiveDaysInPeriod,
    int TotalPeriodDays,
    decimal ProratedWeightFactor,
    string Justification);

/// <summary>
/// Pure domain policy evaluating BSC eligibility & proration factor from Employee lifecycle dates
/// and ReportingPeriod boundaries without infrastructure dependencies.
/// </summary>
public static class BscEligibilityPolicy
{
    public const int DefaultMinimumActiveDaysThreshold = 30;

    public static EligibilityEvaluationOutcome Evaluate(
        Employee employee,
        ReportingPeriod period,
        int minimumActiveDaysThreshold = DefaultMinimumActiveDaysThreshold)
    {
        var pStart = period.StartDate;
        var pEnd = period.EndDate;
        var totalDays = pEnd.DayNumber - pStart.DayNumber + 1;
        var minDays = Math.Clamp(minimumActiveDaysThreshold, 1, totalDays);

        // 1. Check separation prior to cutoff or before period start
        if (employee.LifecycleStatus == EmployeeLifecycleStatus.Separated && !employee.SeparationDate.HasValue)
        {
            return new EligibilityEvaluationOutcome(
                BscEligibilityStatus.NonEligible,
                BscExclusionReason.Separated,
                pStart, pEnd, 0, totalDays, 0.0000m,
                "Employee lifecycle status is Separated for the evaluation period.");
        }

        var employmentStart = employee.HireDate.HasValue && employee.HireDate.Value > pStart
            ? employee.HireDate.Value
            : pStart;

        var employmentEnd = employee.SeparationDate.HasValue && employee.SeparationDate.Value < pEnd
            ? employee.SeparationDate.Value
            : pEnd;

        if (employmentEnd < employmentStart)
        {
            var reason = employee.SeparationDate.HasValue && employee.SeparationDate.Value < pStart
                ? BscExclusionReason.Separated
                : BscExclusionReason.NewHireProbation;

            var note = reason == BscExclusionReason.Separated
                ? $"Separated on {employee.SeparationDate:yyyy-MM-dd} before period start ({pStart:yyyy-MM-dd})."
                : $"Hired on {employee.HireDate:yyyy-MM-dd} after period end ({pEnd:yyyy-MM-dd}).";

            return new EligibilityEvaluationOutcome(
                BscEligibilityStatus.NonEligible,
                reason,
                pStart, pEnd, 0, totalDays, 0.0000m,
                note);
        }

        var employedDaysInPeriod = employmentEnd.DayNumber - employmentStart.DayNumber + 1;

        // 2. Compute leave overlap inside [employmentStart, employmentEnd]
        var leaveDaysInPeriod = 0;
        if (employee.LifecycleStatus is EmployeeLifecycleStatus.MaternityLeave
            or EmployeeLifecycleStatus.SickLeave
            or EmployeeLifecycleStatus.ExtendedLeave)
        {
            if (employee.LeaveStartDate.HasValue || employee.LeaveEndDate.HasValue)
            {
                var lStart = employee.LeaveStartDate ?? employmentStart;
                var lEnd = employee.LeaveEndDate ?? employmentEnd;
                var overlapStart = lStart > employmentStart ? lStart : employmentStart;
                var overlapEnd = lEnd < employmentEnd ? lEnd : employmentEnd;
                if (overlapEnd >= overlapStart)
                    leaveDaysInPeriod = overlapEnd.DayNumber - overlapStart.DayNumber + 1;
            }
            else
            {
                // Entire active employment window in period is covered by leave status
                leaveDaysInPeriod = employedDaysInPeriod;
            }
        }

        var activeDays = Math.Max(0, employedDaysInPeriod - leaveDaysInPeriod);
        var leaveReason = employee.LifecycleStatus switch
        {
            EmployeeLifecycleStatus.MaternityLeave => BscExclusionReason.MaternityLeave,
            EmployeeLifecycleStatus.SickLeave => BscExclusionReason.SickLeave,
            EmployeeLifecycleStatus.ExtendedLeave => BscExclusionReason.ExtendedLeave,
            _ => BscExclusionReason.Other
        };

        // 3. Below minimum active-days threshold -> NonEligible
        if (activeDays == 0 || activeDays < minDays)
        {
            BscExclusionReason reason;
            string note;
            if (leaveDaysInPeriod > 0 && employee.LifecycleStatus is EmployeeLifecycleStatus.MaternityLeave or EmployeeLifecycleStatus.SickLeave or EmployeeLifecycleStatus.ExtendedLeave)
            {
                reason = leaveReason;
                note = $"System rule: {leaveReason} excluded {leaveDaysInPeriod} of {totalDays} days (active {activeDays}d < {minDays}d minimum).";
            }
            else if (employee.SeparationDate.HasValue && employee.SeparationDate.Value <= pEnd)
            {
                reason = BscExclusionReason.Separated;
                note = $"System rule: Separated on {employee.SeparationDate:yyyy-MM-dd} with {activeDays} active days (< {minDays}d threshold).";
            }
            else
            {
                reason = BscExclusionReason.NewHireProbation;
                note = $"System rule: Hired on {employee.HireDate:yyyy-MM-dd} with {activeDays} active days (< {minDays}d probation threshold).";
            }

            return new EligibilityEvaluationOutcome(
                BscEligibilityStatus.NonEligible,
                reason,
                employmentStart, employmentEnd, 0, totalDays, 0.0000m,
                note);
        }

        // 4. Full coverage -> Eligible
        if (activeDays >= totalDays)
        {
            return new EligibilityEvaluationOutcome(
                BscEligibilityStatus.Eligible,
                BscExclusionReason.None,
                pStart, pEnd, totalDays, totalDays, 1.0000m,
                "System rule: Active for full evaluation period.");
        }

        // 5. Partial coverage above minimum threshold -> PartiallyEligible (Prorated)
        var partialReason = leaveDaysInPeriod > 0
            ? leaveReason
            : employee.SeparationDate.HasValue && employee.SeparationDate.Value < pEnd
                ? BscExclusionReason.Separated
                : employee.HireDate.HasValue && employee.HireDate.Value > pStart
                    ? BscExclusionReason.NewHireProbation
                    : BscExclusionReason.Other;

        var proratedFactor = Math.Clamp(Math.Round((decimal)activeDays / totalDays, 4), 0.0000m, 1.0000m);
        var partialNote = $"System rule: Partially eligible ({activeDays}/{totalDays} active days, factor {proratedFactor:P1}, reason: {partialReason}).";

        return new EligibilityEvaluationOutcome(
            BscEligibilityStatus.PartiallyEligible,
            partialReason,
            employmentStart, employmentEnd, activeDays, totalDays, proratedFactor,
            partialNote);
    }
}
