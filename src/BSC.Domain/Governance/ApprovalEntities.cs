using System.Security.Cryptography;
using System.Text;
using BSC.Domain.Common;
using BSC.Domain.Scorecard;
using BSC.Shared;

namespace BSC.Domain.Governance;

public sealed record ApprovalRequestSubmittedDomainEvent(long ApprovalRequestId, ApprovalSubjectType SubjectType, long SubjectEntityId, string SubmittedBy) : DomainEventBase;
public sealed record ApprovalRequestCompletedDomainEvent(long ApprovalRequestId, ApprovalSubjectType SubjectType, long SubjectEntityId, ApprovalRequestStatus FinalStatus, string FinalApproverId, string? Comments) : DomainEventBase;
public sealed record ApprovalTaskEscalatedDomainEvent(long ApprovalTaskId, long ApprovalRequestId, string FromAssigneeId, string EscalatedToId, string Reason) : DomainEventBase;

public enum ApprovalSubjectType
{
    StrategicObjective = 1,
    KpiPerformanceRecord = 2,
    KpiInitiative = 3,
    ObjectiveCascadeLink = 4,
    PerformanceEvaluation = 5,
    PipPlan = 6,
    StrategyMap = 7,
    PlanImportBatch = 8,
    EvidenceDocument = 9,
    IndividualDevelopmentPlan = 10,
    CalibrationAdjustment = 11,
    Generic = 99
}

public enum ApprovalRequestStatus
{
    Pending = 1,
    Approved = 2,
    Rejected = 3,
    Cancelled = 4,
    Escalated = 5
}

public enum ApprovalTaskStatus
{
    Pending = 1,
    Approved = 2,
    Rejected = 3,
    Skipped = 4,
    Escalated = 5,
    Delegated = 6
}

public enum ApprovalRoutingMode
{
    /// <summary>Levels execute strictly in order; each level unlocks the next.</summary>
    Sequential = 1,
    /// <summary>All levels are created pending up front; the request completes when every level has approved.</summary>
    Parallel = 2,
    /// <summary>The rule's business condition decides at run time whether lower levels are skipped.</summary>
    Conditional = 3
}

/// <summary>
/// One configurable row of the multi-level approval matrix. Conditions are all
/// optional; a null condition matches any subject of that dimension. Rules are
/// evaluated in ascending Priority order and the first matching active rule wins.
/// </summary>
public sealed class ApprovalMatrixRule : AggregateRoot<long>
{
    private ApprovalMatrixRule() { }

    public string RuleName { get; private set; } = string.Empty;
    public int Priority { get; private set; }
    public ApprovalSubjectType? SubjectType { get; private set; }
    public OrgHierarchyLevel? HierarchyLevel { get; private set; }
    public PerspectiveKind? Perspective { get; private set; }
    public RiskSeverity? MinRiskSeverity { get; private set; }
    public decimal? MinWeightPercent { get; private set; }
    public int ApprovalLevels { get; private set; }
    public ApprovalRoutingMode RoutingMode { get; private set; } = ApprovalRoutingMode.Sequential;
    /// <summary>Comma-separated role names, one per level (sequential) or shared (parallel).</summary>
    public string ApproverRoleCsv { get; private set; } = string.Empty;
    /// <summary>Optional employee-id CSV overriding role resolution per level.</summary>
    public string? ApproverEmployeeCsv { get; private set; }
    public int SlaHoursPerLevel { get; private set; }
    /// <summary>Escalation target when a level breaches its SLA.</summary>
    public string? EscalationRoleName { get; private set; }
    public bool RequireSignatureOnFinalLevel { get; private set; }
    public bool IsActive { get; private set; } = true;

    public static Result<ApprovalMatrixRule> Create(
        string ruleName, int priority, ApprovalSubjectType? subjectType, OrgHierarchyLevel? hierarchyLevel,
        PerspectiveKind? perspective, RiskSeverity? minRiskSeverity, decimal? minWeightPercent,
        int approvalLevels, ApprovalRoutingMode routingMode, string approverRoleCsv, string? approverEmployeeCsv,
        int slaHoursPerLevel, string? escalationRoleName, bool requireSignatureOnFinalLevel, string actorId)
    {
        if (string.IsNullOrWhiteSpace(ruleName)) return Result<ApprovalMatrixRule>.Failure("Rule name is required.");
        if (approvalLevels is < 1 or > 6) return Result<ApprovalMatrixRule>.Failure("Approval levels must be between 1 and 6.");
        if (string.IsNullOrWhiteSpace(approverRoleCsv)) return Result<ApprovalMatrixRule>.Failure("Approver roles are required.");
        if (slaHoursPerLevel is < 1 or > 24 * 60) return Result<ApprovalMatrixRule>.Failure("SLA hours per level must be between 1 and 1440.");

        var roles = approverRoleCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (roles.Length == 0) return Result<ApprovalMatrixRule>.Failure("At least one approver role is required.");
        if (routingMode == ApprovalRoutingMode.Sequential && roles.Length < approvalLevels)
            return Result<ApprovalMatrixRule>.Failure($"Sequential routing needs one approver role per level ({approvalLevels} expected, {roles.Length} provided).");

        return Result<ApprovalMatrixRule>.Success(new ApprovalMatrixRule
        {
            RuleName = ruleName.Trim(),
            Priority = priority,
            SubjectType = subjectType,
            HierarchyLevel = hierarchyLevel,
            Perspective = perspective,
            MinRiskSeverity = minRiskSeverity,
            MinWeightPercent = minWeightPercent,
            ApprovalLevels = approvalLevels,
            RoutingMode = routingMode,
            ApproverRoleCsv = string.Join(',', roles),
            ApproverEmployeeCsv = string.IsNullOrWhiteSpace(approverEmployeeCsv) ? null : approverEmployeeCsv,
            SlaHoursPerLevel = slaHoursPerLevel,
            EscalationRoleName = string.IsNullOrWhiteSpace(escalationRoleName) ? null : escalationRoleName.Trim(),
            RequireSignatureOnFinalLevel = requireSignatureOnFinalLevel,
            CreatedBy = actorId
        });
    }

    public bool Matches(ApprovalSubjectType subjectType, OrgHierarchyLevel? hierarchyLevel,
        PerspectiveKind? perspective, RiskSeverity? risk, decimal? weightPercent)
    {
        if (!IsActive) return false;
        if (SubjectType.HasValue && SubjectType.Value != subjectType) return false;
        if (HierarchyLevel.HasValue && hierarchyLevel.HasValue && HierarchyLevel.Value != hierarchyLevel.Value) return false;
        if (Perspective.HasValue && perspective.HasValue && Perspective.Value != perspective.Value) return false;
        if (MinRiskSeverity.HasValue)
        {
            if (!risk.HasValue) return false;
            if (risk.Value < MinRiskSeverity.Value) return false;
        }
        if (MinWeightPercent.HasValue)
        {
            if (!weightPercent.HasValue) return false;
            if (weightPercent.Value < MinWeightPercent.Value) return false;
        }
        return true;
    }

    public Result Update(
        string ruleName, int priority, int approvalLevels, ApprovalRoutingMode routingMode,
        string approverRoleCsv, string? approverEmployeeCsv, int slaHoursPerLevel,
        string? escalationRoleName, bool requireSignatureOnFinalLevel, bool isActive, string actorId)
    {
        if (string.IsNullOrWhiteSpace(ruleName)) return Result.Failure("Rule name is required.");
        if (approvalLevels is < 1 or > 6) return Result.Failure("Approval levels must be between 1 and 6.");
        var roles = approverRoleCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (roles.Length == 0) return Result.Failure("At least one approver role is required.");
        if (routingMode == ApprovalRoutingMode.Sequential && roles.Length < approvalLevels)
            return Result.Failure($"Sequential routing needs one approver role per level ({approvalLevels} expected, {roles.Length} provided).");

        RuleName = ruleName.Trim();
        Priority = priority;
        ApprovalLevels = approvalLevels;
        RoutingMode = routingMode;
        ApproverRoleCsv = string.Join(',', roles);
        ApproverEmployeeCsv = string.IsNullOrWhiteSpace(approverEmployeeCsv) ? null : approverEmployeeCsv;
        SlaHoursPerLevel = slaHoursPerLevel;
        EscalationRoleName = string.IsNullOrWhiteSpace(escalationRoleName) ? null : escalationRoleName.Trim();
        RequireSignatureOnFinalLevel = requireSignatureOnFinalLevel;
        IsActive = isActive;
        TouchRevision(actorId);
        return Result.Success();
    }

    public IReadOnlyList<string> RoleLevels() =>
        ApproverRoleCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public void Deactivate(string actorId) { IsActive = false; TouchRevision(actorId); }
}

/// <summary>An in-flight multi-level approval for one business subject.</summary>
public sealed class ApprovalRequest : AggregateRoot<long>
{
    private readonly List<ApprovalTask> _tasks = [];
    private ApprovalRequest() { }

    public ApprovalSubjectType SubjectType { get; private set; }
    public long SubjectEntityId { get; private set; }
    public string SubjectLabel { get; private set; } = string.Empty;
    public long? OrgUnitId { get; private set; }
    public string SubmittedBy { get; private set; } = string.Empty;
    public DateTime SubmittedAtUtc { get; private set; }
    public ApprovalRequestStatus Status { get; private set; } = ApprovalRequestStatus.Pending;
    public int CurrentLevel { get; private set; } = 1;
    public int TotalLevels { get; private set; }
    public ApprovalRoutingMode RoutingMode { get; private set; } = ApprovalRoutingMode.Sequential;
    public string RequestedPermissionKey { get; private set; } = string.Empty;
    public DateTime? LevelDueAtUtc { get; private set; }
    public string? FinalDecisionBy { get; private set; }
    public DateTime? CompletedAtUtc { get; private set; }
    public string? CancellationReason { get; private set; }
    public bool SignatureCaptured { get; private set; }

    public IReadOnlyCollection<ApprovalTask> Tasks => _tasks.AsReadOnly();

    public static Result<ApprovalRequest> Start(
        ApprovalSubjectType subjectType, long subjectEntityId, string subjectLabel, long? orgUnitId,
        string submittedBy, int totalLevels, ApprovalRoutingMode routingMode, string requestedPermissionKey,
        int slaHoursPerLevel, DateTime utcNow)
    {
        if (subjectEntityId <= 0) return Result<ApprovalRequest>.Failure("A subject entity is required.");
        if (totalLevels < 1) return Result<ApprovalRequest>.Failure("At least one approval level is required.");
        if (string.IsNullOrWhiteSpace(submittedBy)) return Result<ApprovalRequest>.Failure("Submitter identity is required.");

        var request = new ApprovalRequest
        {
            SubjectType = subjectType,
            SubjectEntityId = subjectEntityId,
            SubjectLabel = subjectLabel,
            OrgUnitId = orgUnitId,
            SubmittedBy = submittedBy,
            SubmittedAtUtc = utcNow,
            TotalLevels = totalLevels,
            RoutingMode = routingMode,
            RequestedPermissionKey = requestedPermissionKey,
            LevelDueAtUtc = utcNow.AddHours(slaHoursPerLevel)
        };
        request.RaiseDomainEvent(new ApprovalRequestSubmittedDomainEvent(request.Id, subjectType, subjectEntityId, submittedBy));
        return Result<ApprovalRequest>.Success(request);
    }

    public void AttachTask(ApprovalTask task)
    {
        if (task.ApprovalRequestId != Id) return;
        _tasks.Add(task);
    }

    public bool CanAct(string actorEmployeeId, Func<string, string?, bool> isDelegateOf)
    {
        var pending = _tasks.Where(t => t.Level == CurrentLevel && t.Status == ApprovalTaskStatus.Pending).ToList();
        if (pending.Count == 0) return false;
        return pending.Any(t =>
            (t.AssigneeEmployeeId is not null && t.AssigneeEmployeeId == actorEmployeeId) ||
            (t.AssigneeEmployeeId is null) || // role-based task: permission check happens in the handler
            (t.AssigneeEmployeeId is not null && isDelegateOf(t.AssigneeEmployeeId, actorEmployeeId)));
    }

    public Result RecordTaskOutcome(ApprovalTask task, bool approved, string actorId, string? comments,
        string? attachmentPath, DateTime utcNow)
    {
        if (Status != ApprovalRequestStatus.Pending && Status != ApprovalRequestStatus.Escalated)
            return Result.Failure("This approval request is no longer active.");
        if (task.ApprovalRequestId != Id || task.Level != CurrentLevel)
            return Result.Failure("The task does not belong to the request's current approval level.");

        var outcome = task.ApplyOutcome(approved, actorId, comments, attachmentPath, utcNow);
        if (outcome.IsFailure) return outcome;

        if (!approved)
        {
            Reject(actorId, comments, utcNow);
            return Result.Success();
        }

        var pendingAtLevel = _tasks.Where(t => t.Level == CurrentLevel && t.Status == ApprovalTaskStatus.Pending).ToList();
        if (pendingAtLevel.Count > 0)
            return Result.Success(); // parallel mode: wait for the remaining approvers at this level

        if (CurrentLevel < TotalLevels)
        {
            CurrentLevel++;
            return Result.Success();
        }
        Approve(actorId, utcNow);
        return Result.Success();
    }

    private void Approve(string actorId, DateTime utcNow)
    {
        Status = ApprovalRequestStatus.Approved;
        FinalDecisionBy = actorId;
        CompletedAtUtc = utcNow;
        RaiseDomainEvent(new ApprovalRequestCompletedDomainEvent(Id, SubjectType, SubjectEntityId, Status, actorId, null));
    }

    private void Reject(string actorId, string? comments, DateTime utcNow)
    {
        Status = ApprovalRequestStatus.Rejected;
        FinalDecisionBy = actorId;
        CompletedAtUtc = utcNow;
        _tasks.Where(t => t.Status == ApprovalTaskStatus.Pending).ToList()
              .ForEach(t => t.Skip("Superseded by rejection at an earlier level", actorId));
        RaiseDomainEvent(new ApprovalRequestCompletedDomainEvent(Id, SubjectType, SubjectEntityId, Status, actorId, comments));
    }

    public Result Cancel(string actorId, string reason)
    {
        if (Status is ApprovalRequestStatus.Approved or ApprovalRequestStatus.Rejected)
            return Result.Failure("A completed approval request cannot be cancelled.");
        Status = ApprovalRequestStatus.Cancelled;
        CancellationReason = reason;
        CompletedAtUtc = DateTime.UtcNow;
        _tasks.Where(t => t.Status == ApprovalTaskStatus.Pending).ToList()
              .ForEach(t => t.Skip(reason, actorId));
        return Result.Success();
    }

    public Result EscalateOverdueLevel(string escalationTargetId, string reason, string actorId, DateTime utcNow)
    {
        if (Status != ApprovalRequestStatus.Pending && Status != ApprovalRequestStatus.Escalated)
            return Result.Failure("Only pending approvals can be escalated.");
        if (!LevelDueAtUtc.HasValue || utcNow <= LevelDueAtUtc.Value)
            return Result.Failure("The current level has not breached its SLA yet.");

        Status = ApprovalRequestStatus.Escalated;
        var pending = _tasks.Where(t => t.Level == CurrentLevel && t.Status == ApprovalTaskStatus.Pending).ToList();
        ApprovalTask? escalated = null;
        foreach (var task in pending)
        {
            task.MarkEscalated(escalationTargetId, reason, actorId);
            escalated = task;
        }
        if (escalated is not null)
            RaiseDomainEvent(new ApprovalTaskEscalatedDomainEvent(escalated.Id, Id, escalated.AssigneeEmployeeId ?? string.Empty, escalationTargetId, reason));
        return Result.Success();
    }

    public void CaptureSignature(string actorId)
    {
        SignatureCaptured = true;
        TouchRevision(actorId);
    }

    public void ReplaceTasks(IReadOnlyList<ApprovalTask> tasks)
    {
        _tasks.Clear();
        _tasks.AddRange(tasks);
    }
}

public sealed class ApprovalTask : Entity<long>
{
    private ApprovalTask() { }

    public long ApprovalRequestId { get; private set; }
    public int Level { get; private set; }
    public string AssigneeRoleName { get; private set; } = string.Empty;
    public string? AssigneeEmployeeId { get; private set; }
    public ApprovalTaskStatus Status { get; private set; } = ApprovalTaskStatus.Pending;
    public string? ActionedByEmployeeId { get; private set; }
    public DateTime? ActionedAtUtc { get; private set; }
    public string? Comments { get; private set; }
    public string? AttachmentPath { get; private set; }
    public DateTime? DueAtUtc { get; private set; }
    public string? DelegatedFromEmployeeId { get; private set; }
    public string? EscalationReason { get; private set; }

    public static ApprovalTask PendingTask(long requestId, int level, string roleName, string? assigneeEmployeeId, DateTime? dueAtUtc) =>
        new()
        {
            ApprovalRequestId = requestId,
            Level = level,
            AssigneeRoleName = roleName,
            AssigneeEmployeeId = assigneeEmployeeId,
            DueAtUtc = dueAtUtc
        };

    public Result ApplyOutcome(bool approved, string actorId, string? comments, string? attachmentPath, DateTime utcNow)
    {
        if (Status != ApprovalTaskStatus.Pending && Status != ApprovalTaskStatus.Delegated)
            return Result.Failure("This approval task has already been actioned.");
        Status = approved ? ApprovalTaskStatus.Approved : ApprovalTaskStatus.Rejected;
        ActionedByEmployeeId = actorId;
        ActionedAtUtc = utcNow;
        Comments = string.IsNullOrWhiteSpace(comments) ? null : comments.Trim();
        AttachmentPath = string.IsNullOrWhiteSpace(attachmentPath) ? null : attachmentPath.Trim();
        return Result.Success();
    }

    public void Skip(string reason, string actorId)
    {
        if (Status != ApprovalTaskStatus.Pending) return;
        Status = ApprovalTaskStatus.Skipped;
        Comments = reason;
        ActionedByEmployeeId = actorId;
        ActionedAtUtc = DateTime.UtcNow;
    }

    public void MarkEscalated(string escalationTargetId, string reason, string actorId)
    {
        if (Status != ApprovalTaskStatus.Pending) return;
        Status = ApprovalTaskStatus.Escalated;
        EscalationReason = reason;
        DelegatedFromEmployeeId = AssigneeEmployeeId;
        AssigneeEmployeeId = escalationTargetId;
        RevisedBy = actorId;
        RevisionDateUtc = DateTime.UtcNow;
    }

    public Result DelegateTo(string delegateEmployeeId, string actorId)
    {
        if (Status != ApprovalTaskStatus.Pending)
            return Result.Failure("Only pending tasks can be delegated.");
        if (string.IsNullOrWhiteSpace(delegateEmployeeId))
            return Result.Failure("A delegate employee is required.");
        DelegatedFromEmployeeId = AssigneeEmployeeId ?? actorId;
        AssigneeEmployeeId = delegateEmployeeId;
        Status = ApprovalTaskStatus.Delegated;
        TouchRevision(actorId);
        return Result.Success();
    }
}

/// <summary>
/// Immutable, append-only approval history entry. Entries form a SHA-256 hash
/// chain (each entry hashes its payload together with the previous entry's hash)
/// so tampering with any historical record is detectable.
/// </summary>
public sealed class ApprovalHistoryEntry : Entity<long>
{
    private ApprovalHistoryEntry() { }

    public long ApprovalRequestId { get; private set; }
    public int Sequence { get; private set; }
    public string ActorId { get; private set; } = string.Empty;
    public string Action { get; private set; } = string.Empty;
    public string FromStatus { get; private set; } = string.Empty;
    public string ToStatus { get; private set; } = string.Empty;
    public int? TaskLevel { get; private set; }
    public string? Comments { get; private set; }
    public string? AttachmentPath { get; private set; }
    public string? PreviousEntrySha256 { get; private set; }
    public string PayloadSha256 { get; private set; } = string.Empty;
    public DateTime OccurredAtUtc { get; private set; }

    public static ApprovalHistoryEntry Append(
        long requestId, int sequence, string actorId, string action, string fromStatus, string toStatus,
        int? taskLevel, string? comments, string? attachmentPath, string? previousHash, DateTime utcNow)
    {
        var payload = string.Join('|',
            requestId, sequence, actorId, action, fromStatus, toStatus,
            taskLevel?.ToString() ?? string.Empty, comments ?? string.Empty, attachmentPath ?? string.Empty,
            previousHash ?? string.Empty, utcNow.ToString("O"));
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload)));
        return new ApprovalHistoryEntry
        {
            ApprovalRequestId = requestId,
            Sequence = sequence,
            ActorId = actorId,
            Action = action,
            FromStatus = fromStatus,
            ToStatus = toStatus,
            TaskLevel = taskLevel,
            Comments = string.IsNullOrWhiteSpace(comments) ? null : comments.Trim(),
            AttachmentPath = string.IsNullOrWhiteSpace(attachmentPath) ? null : attachmentPath.Trim(),
            PreviousEntrySha256 = previousHash,
            PayloadSha256 = hash,
            OccurredAtUtc = utcNow,
            CreatedBy = actorId
        };
    }
}
