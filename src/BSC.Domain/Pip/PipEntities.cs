using BSC.Domain.Common;
using BSC.Shared;

namespace BSC.Domain.Pip;

public enum PipWorkflowStatus
{
    PendingEmployeeApproval = 1,
    EmployeeApproved = 2,
    SecondLineApproved = 3,
    InProgress = 4,
    ClosedImproved = 5,
    ClosedNotImproved = 6,
    EscalatedOverdue = 7
}

public sealed record PipCreatedDomainEvent(long PipId, string EmployeeId, DateTime AcknowledgementDeadlineUtc) : DomainEventBase;

/// <summary>
/// Migrated from PMS.Modules.Pip.Domain.PipPlan & PipProgressReview.
/// Preserves 4-day acknowledgement SLA, employee approval, second-line approval, and progress checkpoints.
/// </summary>
public sealed class PipPlan : AggregateRoot<long>
{
    private readonly List<PipProgressReview> _reviews = [];
    private PipPlan() { }

    public long? SourceEvaluationId { get; private set; }
    public string EmployeeId { get; private set; } = string.Empty;
    public long OrgUnitId { get; private set; }
    public string CostCenter { get; private set; } = string.Empty;
    public DateOnly FiscalYearFrom { get; private set; }
    public DateOnly FiscalYearTo { get; private set; }
    public SemiAnnualPeriod Period { get; private set; }
    public string SupervisorId { get; private set; } = string.Empty;
    public string DeficiencySummary { get; private set; } = string.Empty;
    public string CoachingObjective { get; private set; } = string.Empty;
    public decimal TargetAchievementThresholdPercent { get; private set; } = 80.00m;
    public DateTime AcknowledgementDeadlineUtc { get; private set; }
    public bool EmployeeApproved { get; private set; }
    public DateTime? EmployeeApprovedAtUtc { get; private set; }
    public string? SecondLineApprovedBy { get; private set; }
    public DateTime? SecondLineApprovedAtUtc { get; private set; }
    public PipWorkflowStatus WorkflowStatus { get; private set; } = PipWorkflowStatus.PendingEmployeeApproval;

    public IReadOnlyCollection<PipProgressReview> Reviews => _reviews.AsReadOnly();

    public static Result<PipPlan> Create(
        string rawEmployeeId,
        long orgUnitId,
        string costCenter,
        FiscalYearRange fy,
        SemiAnnualPeriod period,
        string supervisorRawId,
        string deficiencySummary,
        string coachingObjective,
        long? sourceEvaluationId = null)
    {
        var emp = Shared.EmployeeId.Create(rawEmployeeId);
        if (emp.IsFailure) return Result<PipPlan>.Failure(emp.Error!);

        var sup = Shared.EmployeeId.Create(supervisorRawId);
        if (sup.IsFailure) return Result<PipPlan>.Failure(sup.Error!);

        if (string.IsNullOrWhiteSpace(deficiencySummary) || string.IsNullOrWhiteSpace(coachingObjective))
            return Result<PipPlan>.Failure("Deficiency summary and coaching objective are required.");

        var deadline = DateTime.UtcNow.AddDays(4); // Preserved OnePMS 4-Day SLA
        var pip = new PipPlan
        {
            SourceEvaluationId = sourceEvaluationId,
            EmployeeId = emp.Value.Value,
            OrgUnitId = orgUnitId,
            CostCenter = costCenter.Trim().ToUpperInvariant(),
            FiscalYearFrom = fy.From,
            FiscalYearTo = fy.To,
            Period = period,
            SupervisorId = sup.Value.Value,
            DeficiencySummary = deficiencySummary.Trim(),
            CoachingObjective = coachingObjective.Trim(),
            AcknowledgementDeadlineUtc = deadline
        };
        pip.RaiseDomainEvent(new PipCreatedDomainEvent(pip.Id, pip.EmployeeId, deadline));
        return Result<PipPlan>.Success(pip);
    }

    public Result ApproveByEmployee(string actorId)
    {
        if (actorId != EmployeeId) return Result.Failure("Only the assigned employee can approve their PIP.");
        EmployeeApproved = true;
        EmployeeApprovedAtUtc = DateTime.UtcNow;
        WorkflowStatus = PipWorkflowStatus.EmployeeApproved;
        TouchRevision(actorId);
        return Result.Success();
    }

    public Result ApproveSecondLine(string secondLineApproverId)
    {
        if (!EmployeeApproved) return Result.Failure("Employee must acknowledge the PIP before second-line approval.");
        SecondLineApprovedBy = secondLineApproverId;
        SecondLineApprovedAtUtc = DateTime.UtcNow;
        WorkflowStatus = PipWorkflowStatus.SecondLineApproved;
        TouchRevision(secondLineApproverId);
        return Result.Success();
    }

    public void RecordProgress(decimal currentAchievementPercent, string notes, bool closeIfImproved)
    {
        _reviews.Add(new PipProgressReview(Id, currentAchievementPercent, notes));
        WorkflowStatus = closeIfImproved && currentAchievementPercent >= TargetAchievementThresholdPercent
            ? PipWorkflowStatus.ClosedImproved
            : PipWorkflowStatus.InProgress;
    }

    public bool IsSlaBreached(DateTime utcNow) => !EmployeeApproved && utcNow > AcknowledgementDeadlineUtc;
}

public sealed class PipProgressReview : Entity<long>
{
    private PipProgressReview() { }
    internal PipProgressReview(long pipPlanId, decimal achievedPercent, string notes)
    {
        PipPlanId = pipPlanId;
        AchievedPercent = achievedPercent;
        Notes = notes.Trim();
        ReviewedAtUtc = DateTime.UtcNow;
    }

    public long PipPlanId { get; private set; }
    public decimal AchievedPercent { get; private set; }
    public string Notes { get; private set; } = string.Empty;
    public DateTime ReviewedAtUtc { get; private set; }
}
