using BSC.Domain.Common;
using BSC.Shared;

namespace BSC.Domain.ContinuousReview;

public sealed record EmployeeCheckInSubmittedDomainEvent(long CheckInId, string EmployeeId, long OrgUnitId, string Mood) : DomainEventBase;
public sealed record CalibrationAdjustmentRecordedDomainEvent(long SessionId, long EvaluationId, decimal OriginalScore, decimal AdjustedScore) : DomainEventBase;

public enum CheckInMood
{
    OnTrack = 1,
    NeedsSupport = 2,
    Blocked = 3,
    Excellent = 4
}

public enum CheckInStatus
{
    Submitted = 1,
    Responded = 2,
    Closed = 3
}

/// <summary>Lightweight continuous check-in between an employee and their manager.</summary>
public sealed class EmployeeCheckIn : AggregateRoot<long>
{
    private readonly List<CheckInFollowUp> _followUps = [];
    private EmployeeCheckIn() { }

    public string EmployeeId { get; private set; } = string.Empty;
    public string? ManagerEmployeeId { get; private set; }
    public long OrgUnitId { get; private set; }
    public DateOnly CheckInDate { get; private set; }
    public string PeriodLabel { get; private set; } = string.Empty;
    public CheckInMood Mood { get; private set; }
    public string WinsSummary { get; private set; } = string.Empty;
    public string ChallengesSummary { get; private set; } = string.Empty;
    public string? SupportNeeded { get; private set; }
    public string? ManagerResponse { get; private set; }
    public CheckInStatus CheckInStatus { get; private set; } = CheckInStatus.Submitted;
    public DateTime? RespondedAtUtc { get; private set; }
    public DateTime? ClosedAtUtc { get; private set; }

    public IReadOnlyCollection<CheckInFollowUp> FollowUps => _followUps.AsReadOnly();

    public static Result<EmployeeCheckIn> Create(
        string employeeRawId, string? managerRawId, long orgUnitId, DateOnly checkInDate, string periodLabel,
        CheckInMood mood, string winsSummary, string challengesSummary, string? supportNeeded, string actorId)
    {
        var employee = BSC.Shared.EmployeeId.Create(employeeRawId);
        if (employee.IsFailure) return Result<EmployeeCheckIn>.Failure(employee.Error!);
        if (orgUnitId <= 0) return Result<EmployeeCheckIn>.Failure("An organizational unit is required.");
        if (string.IsNullOrWhiteSpace(winsSummary) || string.IsNullOrWhiteSpace(challengesSummary))
            return Result<EmployeeCheckIn>.Failure("Wins and challenges summaries are required.");

        string? manager = null;
        if (!string.IsNullOrWhiteSpace(managerRawId))
        {
            var parsed = BSC.Shared.EmployeeId.Create(managerRawId);
            if (parsed.IsFailure) return Result<EmployeeCheckIn>.Failure(parsed.Error!);
            manager = parsed.Value.Value;
            if (manager == employee.Value.Value)
                return Result<EmployeeCheckIn>.Failure("An employee cannot check in with themselves as manager.");
        }

        var checkIn = new EmployeeCheckIn
        {
            EmployeeId = employee.Value.Value,
            ManagerEmployeeId = manager,
            OrgUnitId = orgUnitId,
            CheckInDate = checkInDate,
            PeriodLabel = string.IsNullOrWhiteSpace(periodLabel) ? checkInDate.ToString("yyyy-MM") : periodLabel.Trim(),
            Mood = mood,
            WinsSummary = winsSummary.Trim(),
            ChallengesSummary = challengesSummary.Trim(),
            SupportNeeded = string.IsNullOrWhiteSpace(supportNeeded) ? null : supportNeeded.Trim(),
            CreatedBy = actorId
        };
        checkIn.RaiseDomainEvent(new EmployeeCheckInSubmittedDomainEvent(checkIn.Id, checkIn.EmployeeId, orgUnitId, mood.ToString()));
        return Result<EmployeeCheckIn>.Success(checkIn);
    }

    public Result Respond(string managerRawId, string response, string actorId)
    {
        if (CheckInStatus != CheckInStatus.Submitted)
            return Result.Failure("Only submitted check-ins can receive a manager response.");
        if (ManagerEmployeeId is not null && !ManagerEmployeeId.Equals(managerRawId, StringComparison.OrdinalIgnoreCase))
            return Result.Failure("Only the assigned manager may respond to this check-in.");
        if (string.IsNullOrWhiteSpace(response)) return Result.Failure("A response is required.");

        ManagerResponse = response.Trim();
        CheckInStatus = CheckInStatus.Responded;
        RespondedAtUtc = DateTime.UtcNow;
        TouchRevision(actorId);
        return Result.Success();
    }

    public Result Close(string actorId)
    {
        if (CheckInStatus == CheckInStatus.Closed) return Result.Failure("This check-in is already closed.");
        CheckInStatus = CheckInStatus.Closed;
        ClosedAtUtc = DateTime.UtcNow;
        TouchRevision(actorId);
        return Result.Success();
    }

    public Result AddFollowUp(string ownerEmployeeId, string action, DateOnly? dueDate, string actorId)
    {
        if (CheckInStatus == CheckInStatus.Closed) return Result.Failure("Follow-ups cannot be added to a closed check-in.");
        if (string.IsNullOrWhiteSpace(action)) return Result.Failure("Follow-up action is required.");
        _followUps.Add(CheckInFollowUp.Compose(Id, ownerEmployeeId, action, dueDate, actorId));
        TouchRevision(actorId);
        return Result.Success();
    }

    public void AttachFollowUp(CheckInFollowUp followUp)
    {
        if (followUp.CheckInId == Id) _followUps.Add(followUp);
    }
}

public sealed class CheckInFollowUp : Entity<long>
{
    private CheckInFollowUp() { }

    public long CheckInId { get; private set; }
    public string OwnerEmployeeId { get; private set; } = string.Empty;
    public string Action { get; private set; } = string.Empty;
    public DateOnly? DueDate { get; private set; }
    public bool IsCompleted { get; private set; }
    public DateTime? CompletedAtUtc { get; private set; }

    internal static CheckInFollowUp Compose(long checkInId, string ownerEmployeeId, string action, DateOnly? dueDate, string actorId) =>
        new()
        {
            CheckInId = checkInId,
            OwnerEmployeeId = ownerEmployeeId.Trim(),
            Action = action.Trim(),
            DueDate = dueDate,
            CreatedBy = actorId
        };

    public void MarkCompleted(string actorId)
    {
        IsCompleted = true;
        CompletedAtUtc = DateTime.UtcNow;
        TouchRevision(actorId);
    }
}

/// <summary>Competency catalog item anchored to the Learning & Growth perspective.</summary>
public sealed class CompetencyCatalogItem : Entity<long>
{
    private CompetencyCatalogItem() { }

    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string? NameAm { get; private set; }
    public string Cluster { get; private set; } = "Learning & Growth";
    public string Description { get; private set; } = string.Empty;
    public string ProficiencyScale { get; private set; } = "1-5";
    public bool IsActive { get; private set; } = true;

    public static Result<CompetencyCatalogItem> Create(
        string code, string name, string? nameAm, string cluster, string description, string actorId)
    {
        if (string.IsNullOrWhiteSpace(code) || code.Trim().Length > 24)
            return Result<CompetencyCatalogItem>.Failure("Competency code is required (max 24 characters).");
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(description))
            return Result<CompetencyCatalogItem>.Failure("Competency name and description are required.");

        return Result<CompetencyCatalogItem>.Success(new CompetencyCatalogItem
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            NameAm = string.IsNullOrWhiteSpace(nameAm) ? null : nameAm.Trim(),
            Cluster = string.IsNullOrWhiteSpace(cluster) ? "Learning & Growth" : cluster.Trim(),
            Description = description.Trim(),
            CreatedBy = actorId
        });
    }

    public void SetActive(bool isActive, string actorId) { IsActive = isActive; TouchRevision(actorId); }
}

/// <summary>A manager's competency rating for one employee and reporting period.</summary>
public sealed class CompetencyRating : Entity<long>
{
    private CompetencyRating() { }

    public string EmployeeId { get; private set; } = string.Empty;
    public long ReportingPeriodId { get; private set; }
    public long CompetencyCatalogItemId { get; private set; }
    public decimal RatingOutOf5 { get; private set; }
    public string RatedByEmployeeId { get; private set; } = string.Empty;
    public string? Comments { get; private set; }
    public DateTime RatedAtUtc { get; private set; }

    public static Result<CompetencyRating> Create(
        string employeeRawId, long reportingPeriodId, long competencyCatalogItemId,
        decimal ratingOutOf5, string ratedByRawId, string? comments)
    {
        var employee = BSC.Shared.EmployeeId.Create(employeeRawId);
        if (employee.IsFailure) return Result<CompetencyRating>.Failure(employee.Error!);
        if (reportingPeriodId <= 0) return Result<CompetencyRating>.Failure("A reporting period is required.");
        if (competencyCatalogItemId <= 0) return Result<CompetencyRating>.Failure("A competency from the catalog is required.");
        if (ratingOutOf5 is < 1m or > 5m) return Result<CompetencyRating>.Failure("Competency ratings must be between 1 and 5.");

        var rater = BSC.Shared.EmployeeId.Create(ratedByRawId);
        if (rater.IsFailure) return Result<CompetencyRating>.Failure(rater.Error!);

        return Result<CompetencyRating>.Success(new CompetencyRating
        {
            EmployeeId = employee.Value.Value,
            ReportingPeriodId = reportingPeriodId,
            CompetencyCatalogItemId = competencyCatalogItemId,
            RatingOutOf5 = ratingOutOf5,
            RatedByEmployeeId = rater.Value.Value,
            Comments = string.IsNullOrWhiteSpace(comments) ? null : comments.Trim(),
            RatedAtUtc = DateTime.UtcNow,
            CreatedBy = ratedByRawId
        });
    }
}

public enum IndividualDevelopmentPlanStatus
{
    Draft = 1,
    Active = 2,
    Completed = 3,
    Cancelled = 4
}

/// <summary>Individual Development Plan (IDP) linked to a competency and a mentor.</summary>
public sealed class IndividualDevelopmentPlan : AggregateRoot<long>
{
    private IndividualDevelopmentPlan() { }

    public string EmployeeId { get; private set; } = string.Empty;
    public string? ManagerEmployeeId { get; private set; }
    public string? MentorEmployeeId { get; private set; }
    public long? CompetencyCatalogItemId { get; private set; }
    public string FiscalYearLabel { get; private set; } = string.Empty;
    public string DevelopmentGoal { get; private set; } = string.Empty;
    public string PlannedActions { get; private set; } = string.Empty;
    public DateOnly? TargetDate { get; private set; }
    public IndividualDevelopmentPlanStatus PlanStatus { get; private set; } = IndividualDevelopmentPlanStatus.Draft;
    public decimal ProgressPercent { get; private set; }
    public string? ProgressNotes { get; private set; }
    public DateTime? CompletedAtUtc { get; private set; }

    public static Result<IndividualDevelopmentPlan> Create(
        string employeeRawId, string? managerRawId, string? mentorRawId, long? competencyCatalogItemId,
        string fiscalYearLabel, string developmentGoal, string plannedActions, DateOnly? targetDate, string actorId)
    {
        var employee = BSC.Shared.EmployeeId.Create(employeeRawId);
        if (employee.IsFailure) return Result<IndividualDevelopmentPlan>.Failure(employee.Error!);
        if (string.IsNullOrWhiteSpace(fiscalYearLabel)) return Result<IndividualDevelopmentPlan>.Failure("Fiscal year is required.");
        if (string.IsNullOrWhiteSpace(developmentGoal)) return Result<IndividualDevelopmentPlan>.Failure("A development goal is required.");
        if (string.IsNullOrWhiteSpace(plannedActions)) return Result<IndividualDevelopmentPlan>.Failure("Planned development actions are required.");
        if (competencyCatalogItemId.HasValue && competencyCatalogItemId.Value <= 0)
            return Result<IndividualDevelopmentPlan>.Failure("Competency reference must be a valid catalog item.");

        string? manager = null, mentor = null;
        if (!string.IsNullOrWhiteSpace(managerRawId))
        {
            var parsed = BSC.Shared.EmployeeId.Create(managerRawId);
            if (parsed.IsFailure) return Result<IndividualDevelopmentPlan>.Failure(parsed.Error!);
            manager = parsed.Value.Value;
        }
        if (!string.IsNullOrWhiteSpace(mentorRawId))
        {
            var parsed = BSC.Shared.EmployeeId.Create(mentorRawId);
            if (parsed.IsFailure) return Result<IndividualDevelopmentPlan>.Failure(parsed.Error!);
            mentor = parsed.Value.Value;
        }

        return Result<IndividualDevelopmentPlan>.Success(new IndividualDevelopmentPlan
        {
            EmployeeId = employee.Value.Value,
            ManagerEmployeeId = manager,
            MentorEmployeeId = mentor,
            CompetencyCatalogItemId = competencyCatalogItemId,
            FiscalYearLabel = fiscalYearLabel.Trim(),
            DevelopmentGoal = developmentGoal.Trim(),
            PlannedActions = plannedActions.Trim(),
            TargetDate = targetDate,
            CreatedBy = actorId
        });
    }

    public Result Activate(string actorId)
    {
        if (PlanStatus != IndividualDevelopmentPlanStatus.Draft)
            return Result.Failure("Only draft development plans can be activated.");
        PlanStatus = IndividualDevelopmentPlanStatus.Active;
        TouchRevision(actorId);
        return Result.Success();
    }

    public Result UpdateProgress(decimal progressPercent, string? notes, string actorId)
    {
        if (PlanStatus is not (IndividualDevelopmentPlanStatus.Active or IndividualDevelopmentPlanStatus.Draft))
            return Result.Failure("Progress can only be updated on an active development plan.");
        if (progressPercent is < 0m or > 100m) return Result.Failure("Progress must be between 0 and 100 percent.");

        ProgressPercent = progressPercent;
        ProgressNotes = string.IsNullOrWhiteSpace(notes) ? ProgressNotes : notes.Trim();
        if (progressPercent >= 100m)
        {
            PlanStatus = IndividualDevelopmentPlanStatus.Completed;
            CompletedAtUtc = DateTime.UtcNow;
        }
        TouchRevision(actorId);
        return Result.Success();
    }

    public Result Cancel(string actorId, string? reason)
    {
        if (PlanStatus == IndividualDevelopmentPlanStatus.Completed)
            return Result.Failure("A completed development plan cannot be cancelled.");
        PlanStatus = IndividualDevelopmentPlanStatus.Cancelled;
        ProgressNotes = reason;
        TouchRevision(actorId);
        return Result.Success();
    }
}

public enum RecognitionAwardType
{
    SpotAward = 1,
    Teamwork = 2,
    Innovation = 3,
    CustomerChampion = 4,
    ServiceExcellence = 5
}

public sealed class RecognitionAward : Entity<long>
{
    private RecognitionAward() { }

    public string EmployeeId { get; private set; } = string.Empty;
    public string AwardedByEmployeeId { get; private set; } = string.Empty;
    public RecognitionAwardType AwardType { get; private set; }
    public int Points { get; private set; }
    public string Citation { get; private set; } = string.Empty;
    public DateTime AwardedAtUtc { get; private set; }

    public static Result<RecognitionAward> Create(
        string employeeRawId, string awardedByRawId, RecognitionAwardType awardType, int points, string citation)
    {
        var employee = BSC.Shared.EmployeeId.Create(employeeRawId);
        if (employee.IsFailure) return Result<RecognitionAward>.Failure(employee.Error!);
        var awarder = BSC.Shared.EmployeeId.Create(awardedByRawId);
        if (awarder.IsFailure) return Result<RecognitionAward>.Failure(awarder.Error!);
        if (employee.Value.Value == awarder.Value.Value)
            return Result<RecognitionAward>.Failure("Employees cannot award recognition to themselves.");
        if (points is < 0 or > 1000) return Result<RecognitionAward>.Failure("Recognition points must be between 0 and 1000.");
        if (string.IsNullOrWhiteSpace(citation)) return Result<RecognitionAward>.Failure("A citation is required.");

        return Result<RecognitionAward>.Success(new RecognitionAward
        {
            EmployeeId = employee.Value.Value,
            AwardedByEmployeeId = awarder.Value.Value,
            AwardType = awardType,
            Points = points,
            Citation = citation.Trim(),
            AwardedAtUtc = DateTime.UtcNow,
            CreatedBy = awarder.Value.Value
        });
    }
}

public enum CalibrationSessionStatus
{
    Scheduled = 1,
    InProgress = 2,
    Completed = 3
}

/// <summary>Performance calibration session with bounded score adjustments per evaluated employee.</summary>
public sealed class CalibrationSession : AggregateRoot<long>
{
    private readonly List<CalibrationAdjustment> _adjustments = [];
    private CalibrationSession() { }

    public string SessionName { get; private set; } = string.Empty;
    public long ReportingPeriodId { get; private set; }
    public long OrgUnitId { get; private set; }
    public string FacilitatorEmployeeId { get; private set; } = string.Empty;
    public DateTime ScheduledAtUtc { get; private set; }
    public CalibrationSessionStatus SessionStatus { get; private set; } = CalibrationSessionStatus.Scheduled;
    public string? Notes { get; private set; }
    public DateTime? CompletedAtUtc { get; private set; }
    /// <summary>Maximum absolute score change one calibration decision may apply (out of 5).</summary>
    public const decimal MaxAdjustmentDelta = 1.0m;

    public IReadOnlyCollection<CalibrationAdjustment> Adjustments => _adjustments.AsReadOnly();

    public static Result<CalibrationSession> Create(
        string sessionName, long reportingPeriodId, long orgUnitId, string facilitatorRawId, DateTime scheduledAtUtc, string actorId)
    {
        if (string.IsNullOrWhiteSpace(sessionName)) return Result<CalibrationSession>.Failure("A session name is required.");
        if (reportingPeriodId <= 0) return Result<CalibrationSession>.Failure("A reporting period is required.");
        if (orgUnitId <= 0) return Result<CalibrationSession>.Failure("A calibration scope organizational unit is required.");
        var facilitator = EmployeeId.Create(facilitatorRawId);
        if (facilitator.IsFailure) return Result<CalibrationSession>.Failure(facilitator.Error!);

        return Result<CalibrationSession>.Success(new CalibrationSession
        {
            SessionName = sessionName.Trim(),
            ReportingPeriodId = reportingPeriodId,
            OrgUnitId = orgUnitId,
            FacilitatorEmployeeId = facilitator.Value.Value,
            ScheduledAtUtc = scheduledAtUtc,
            CreatedBy = actorId
        });
    }

    public Result Start(string actorId)
    {
        if (SessionStatus != CalibrationSessionStatus.Scheduled)
            return Result.Failure("Only scheduled sessions can be started.");
        SessionStatus = CalibrationSessionStatus.InProgress;
        TouchRevision(actorId);
        return Result.Success();
    }

    public Result AddAdjustment(long evaluationId, decimal originalScoreOutOf5, decimal adjustedScoreOutOf5, string justification, string actorId)
    {
        if (SessionStatus == CalibrationSessionStatus.Completed)
            return Result.Failure("Adjustments cannot be added to a completed calibration session.");
        if (evaluationId <= 0) return Result.Failure("An evaluation is required.");
        if (originalScoreOutOf5 is < 1m or > 5m || adjustedScoreOutOf5 is < 1m or > 5m)
            return Result.Failure("Calibrated scores must stay within the 1-5 rating scale.");
        if (Math.Abs(adjustedScoreOutOf5 - originalScoreOutOf5) > MaxAdjustmentDelta)
            return Result.Failure($"A single calibration adjustment may not move a score by more than {MaxAdjustmentDelta} points.");
        if (string.IsNullOrWhiteSpace(justification))
            return Result.Failure("A written justification is required for every calibration adjustment.");

        _adjustments.Add(CalibrationAdjustment.Compose(Id, evaluationId, originalScoreOutOf5, adjustedScoreOutOf5, justification, actorId));
        RaiseDomainEvent(new CalibrationAdjustmentRecordedDomainEvent(Id, evaluationId, originalScoreOutOf5, adjustedScoreOutOf5));
        TouchRevision(actorId);
        return Result.Success();
    }

    public void AttachAdjustment(CalibrationAdjustment adjustment)
    {
        if (adjustment.CalibrationSessionId == Id) _adjustments.Add(adjustment);
    }

    public Result Complete(string actorId, string? notes)
    {
        if (SessionStatus != CalibrationSessionStatus.InProgress)
            return Result.Failure("Only in-progress sessions can be completed.");
        SessionStatus = CalibrationSessionStatus.Completed;
        CompletedAtUtc = DateTime.UtcNow;
        Notes = string.IsNullOrWhiteSpace(notes) ? Notes : notes.Trim();
        TouchRevision(actorId);
        return Result.Success();
    }
}

public sealed class CalibrationAdjustment : Entity<long>
{
    private CalibrationAdjustment() { }

    public long CalibrationSessionId { get; private set; }
    public long EvaluationId { get; private set; }
    public decimal OriginalFinalScoreOutOf5 { get; private set; }
    public decimal AdjustedFinalScoreOutOf5 { get; private set; }
    public string Justification { get; private set; } = string.Empty;
    public DateTime RecordedAtUtc { get; private set; }

    internal static CalibrationAdjustment Compose(
        long sessionId, long evaluationId, decimal original, decimal adjusted, string justification, string actorId) =>
        new()
        {
            CalibrationSessionId = sessionId,
            EvaluationId = evaluationId,
            OriginalFinalScoreOutOf5 = original,
            AdjustedFinalScoreOutOf5 = adjusted,
            Justification = justification.Trim(),
            RecordedAtUtc = DateTime.UtcNow,
            CreatedBy = actorId
        };
}
