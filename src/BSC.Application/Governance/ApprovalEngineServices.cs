using System.Text.Json;
using BSC.Application.Abstractions;
using BSC.Application.Cascading;
using BSC.Application.Communications;
using BSC.Application.Evaluation;
using BSC.Application.KPI;
using BSC.Application.Scorecard;
using BSC.Domain.Common;
using BSC.Domain.Governance;
using BSC.Domain.Organization;
using BSC.Domain.Scorecard;
using BSC.Shared;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Logging;

namespace BSC.Application.Governance;

// ---------------------------------------------------------------------------
// Repository contract
// ---------------------------------------------------------------------------

public interface IApprovalRepository
{
    Task<IReadOnlyList<ApprovalMatrixRule>> ListRulesAsync(bool includeInactive = false, CancellationToken ct = default);
    Task<ApprovalMatrixRule?> FindRuleAsync(long id, CancellationToken ct = default);
    Task AddRuleAsync(ApprovalMatrixRule rule, CancellationToken ct = default);
    void RemoveRule(ApprovalMatrixRule rule);

    Task<PagedResult<ApprovalRequest>> SearchRequestsAsync(ListQueryRequest query, ApprovalRequestStatus? status,
        string? approverEmployeeId, long? orgUnitId, CancellationToken ct = default);
    Task<ApprovalRequest?> FindRequestAsync(long id, CancellationToken ct = default);
    Task<ApprovalRequest?> FindActiveRequestForSubjectAsync(ApprovalSubjectType subjectType, long subjectEntityId, CancellationToken ct = default);
    Task AddRequestAsync(ApprovalRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<ApprovalRequest>> ListOverdueRequestsAsync(DateTime utcNow, CancellationToken ct = default);

    Task<ApprovalHistoryEntry?> FindLastHistoryEntryAsync(long requestId, CancellationToken ct = default);
    Task AddHistoryEntryAsync(ApprovalHistoryEntry entry, CancellationToken ct = default);
    Task<IReadOnlyList<ApprovalHistoryEntry>> ListHistoryAsync(long requestId, CancellationToken ct = default);

    /// <summary>True when delegateId holds an active ActingDelegationWindow for principalId.</summary>
    Task<bool> IsActingDelegateAsync(string principalEmployeeId, string delegateEmployeeId, CancellationToken ct = default);

    /// <summary>One active employee holding the given role (for escalation routing).</summary>
    Task<string?> ResolveRoleMemberEmployeeIdAsync(string roleName, CancellationToken ct = default);
}

public sealed record ApprovalResolutionPlan(
    ApprovalMatrixRule Rule, int TotalLevels, ApprovalRoutingMode RoutingMode,
    IReadOnlyList<string> RoleLevels, IReadOnlyList<string?> EmployeeLevels, int SlaHoursPerLevel,
    bool RequireSignature, string ResolvedFromRuleName);

/// <summary>
/// Pure approval-matrix resolver: picks the first active rule (by ascending Priority)
/// whose conditions match the submission context, defaulting to a single-level plan.
/// </summary>
public static class ApprovalMatrixResolver
{
    public static ApprovalResolutionPlan Resolve(
        IReadOnlyList<ApprovalMatrixRule> rules,
        ApprovalSubjectType subjectType,
        OrgHierarchyLevel? hierarchyLevel,
        PerspectiveKind? perspective,
        RiskSeverity? risk,
        decimal? weightPercent,
        string defaultApproverRole)
    {
        var match = rules
            .Where(r => r.IsActive)
            .OrderBy(r => r.Priority)
            .FirstOrDefault(r => r.Matches(subjectType, hierarchyLevel, perspective, risk, weightPercent));

        if (match is null)
            return new ApprovalResolutionPlan(
                null!, 1, ApprovalRoutingMode.Sequential, [defaultApproverRole], [null], 24, false, "System default (single level)");

        var roles = match.RoleLevels();
        var employees = new List<string?>(new string?[match.ApprovalLevels]);
        if (!string.IsNullOrWhiteSpace(match.ApproverEmployeeCsv))
        {
            var parsed = match.ApproverEmployeeCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(e => string.IsNullOrWhiteSpace(e) ? (string?)null : e)
                .Take(match.ApprovalLevels).ToList();
            for (int i = 0; i < parsed.Count; i++) employees[i] = parsed[i];
        }

        return new ApprovalResolutionPlan(match, match.ApprovalLevels, match.RoutingMode, roles,
            employees, match.SlaHoursPerLevel, match.RequireSignatureOnFinalLevel, match.RuleName);
    }
}

// ---------------------------------------------------------------------------
// Matrix configuration commands
// ---------------------------------------------------------------------------

public sealed record ConfigureApprovalMatrixRuleCommand(
    string RuleName, int Priority, ApprovalSubjectType? SubjectType, OrgHierarchyLevel? HierarchyLevel,
    PerspectiveKind? Perspective, RiskSeverity? MinRiskSeverity, decimal? MinWeightPercent,
    int ApprovalLevels, ApprovalRoutingMode RoutingMode, string ApproverRoleCsv, string? ApproverEmployeeCsv,
    int SlaHoursPerLevel, string? EscalationRoleName, bool RequireSignatureOnFinalLevel)
    : ICommand<long>, IRequirePermission { public string RequiredPermission => BscPermissions.ApprovalsConfigure; }

public sealed class ConfigureApprovalMatrixRuleValidator : AbstractValidator<ConfigureApprovalMatrixRuleCommand>
{
    public ConfigureApprovalMatrixRuleValidator()
    {
        RuleFor(x => x.RuleName).NotEmpty().MaximumLength(120);
        RuleFor(x => x.ApprovalLevels).InclusiveBetween(1, 6);
        RuleFor(x => x.SlaHoursPerLevel).InclusiveBetween(1, 1440);
        RuleFor(x => x.ApproverRoleCsv).NotEmpty();
        RuleFor(x => x.MinWeightPercent).InclusiveBetween(0, 100).When(x => x.MinWeightPercent.HasValue);
    }
}

public sealed record UpdateApprovalMatrixRuleCommand(
    long Id, string RuleName, int Priority, int ApprovalLevels, ApprovalRoutingMode RoutingMode,
    string ApproverRoleCsv, string? ApproverEmployeeCsv, int SlaHoursPerLevel, string? EscalationRoleName,
    bool RequireSignatureOnFinalLevel, bool IsActive)
    : ICommand, IRequirePermission { public string RequiredPermission => BscPermissions.ApprovalsConfigure; }

public sealed record DeleteApprovalMatrixRuleCommand(long Id) : ICommand, IRequirePermission
{ public string RequiredPermission => BscPermissions.ApprovalsConfigure; }

public sealed record ListApprovalMatrixRulesQuery(bool IncludeInactive = false)
    : IQuery<IReadOnlyList<ApprovalMatrixRule>>, IRequirePermission { public string RequiredPermission => BscPermissions.ApprovalsRead; }

// ---------------------------------------------------------------------------
// Submission + task actions
// ---------------------------------------------------------------------------

public sealed record SubmitForApprovalCommand(
    ApprovalSubjectType SubjectType, long SubjectEntityId, string SubjectLabel, long? OrgUnitId,
    OrgHierarchyLevel? HierarchyLevel, PerspectiveKind? Perspective, RiskSeverity? Risk, decimal? WeightPercent,
    string? RequestedPermissionKey)
    : ICommand<long>, IRequirePermission { public string RequiredPermission => BscPermissions.ApprovalsSubmit; }

public sealed class SubmitForApprovalValidator : AbstractValidator<SubmitForApprovalCommand>
{
    public SubmitForApprovalValidator()
    {
        RuleFor(x => x.SubjectEntityId).GreaterThan(0);
        RuleFor(x => x.SubjectLabel).NotEmpty().MaximumLength(250);
    }
}

public sealed record ActionApprovalTaskCommand(
    long ApprovalRequestId, bool Approved, string? Comments, string? AttachmentPath, bool SignFinalDecision = false)
    : ICommand, IRequirePermission { public string RequiredPermission => BscPermissions.ApprovalsAct; }

public sealed record DelegateApprovalTaskCommand(long ApprovalRequestId, string DelegateEmployeeId)
    : ICommand, IRequirePermission { public string RequiredPermission => BscPermissions.ApprovalsDelegate; }

public sealed record CancelApprovalRequestCommand(long ApprovalRequestId, string Reason)
    : ICommand, IRequirePermission { public string RequiredPermission => BscPermissions.ApprovalsCancel; }

public sealed record EscalateOverdueApprovalsCommand : ICommand<int>;

// ---------------------------------------------------------------------------
// Queries
// ---------------------------------------------------------------------------

public sealed record ApprovalRequestListItemDto(
    long Id, ApprovalSubjectType SubjectType, long SubjectEntityId, string SubjectLabel, long? OrgUnitId,
    ApprovalRequestStatus Status, int CurrentLevel, int TotalLevels, string SubmittedBy, DateTime SubmittedAtUtc,
    DateTime? DueAtUtc, ApprovalRoutingMode RoutingMode);

public sealed record ApprovalTaskDto(
    long TaskId, int Level, string AssigneeRoleName, string? AssigneeEmployeeId, ApprovalTaskStatus Status,
    string? ActionedByEmployeeId, DateTime? ActionedAtUtc, string? Comments, DateTime? DueAtUtc, string? DelegatedFrom);

public sealed record ApprovalRequestDetailDto(
    ApprovalRequest Request, IReadOnlyList<ApprovalTaskDto> Tasks, IReadOnlyList<ApprovalHistoryEntry> History);

public sealed record SearchApprovalRequestsQuery(ListQueryRequest Filter, ApprovalRequestStatus? Status = null, string? InboxOfEmployeeId = null)
    : IQuery<PagedResult<ApprovalRequestListItemDto>>, IRequirePermission { public string RequiredPermission => BscPermissions.ApprovalsRead; }

public sealed record GetApprovalRequestDetailQuery(long ApprovalRequestId)
    : IQuery<ApprovalRequestDetailDto?>, IRequirePermission { public string RequiredPermission => BscPermissions.ApprovalsRead; }

// ---------------------------------------------------------------------------
// Handlers
// ---------------------------------------------------------------------------

public sealed class ApprovalMatrixCommandHandlers(
    IApprovalRepository repo, IUnitOfWork uow, ICurrentUserContext currentUser)
    : IRequestHandler<ConfigureApprovalMatrixRuleCommand, Result<long>>,
      IRequestHandler<UpdateApprovalMatrixRuleCommand, Result>,
      IRequestHandler<DeleteApprovalMatrixRuleCommand, Result>,
      IRequestHandler<ListApprovalMatrixRulesQuery, IReadOnlyList<ApprovalMatrixRule>>
{
    private string Actor => currentUser.IsAuthenticated ? currentUser.EmployeeId.Value : "SYSTEM";

    public async Task<Result<long>> Handle(ConfigureApprovalMatrixRuleCommand request, CancellationToken ct)
    {
        var res = ApprovalMatrixRule.Create(
            request.RuleName, request.Priority, request.SubjectType, request.HierarchyLevel, request.Perspective,
            request.MinRiskSeverity, request.MinWeightPercent, request.ApprovalLevels, request.RoutingMode,
            request.ApproverRoleCsv, request.ApproverEmployeeCsv, request.SlaHoursPerLevel,
            request.EscalationRoleName, request.RequireSignatureOnFinalLevel, Actor);
        if (res.IsFailure) return Result<long>.Failure(res.Error!);
        await repo.AddRuleAsync(res.Value!, ct);
        await uow.SaveChangesAsync(ct);
        return Result<long>.Success(res.Value!.Id);
    }

    public async Task<Result> Handle(UpdateApprovalMatrixRuleCommand request, CancellationToken ct)
    {
        var rule = await repo.FindRuleAsync(request.Id, ct);
        if (rule is null) return Result.Failure("Approval matrix rule not found.");
        var res = rule.Update(request.RuleName, request.Priority, request.ApprovalLevels, request.RoutingMode,
            request.ApproverRoleCsv, request.ApproverEmployeeCsv, request.SlaHoursPerLevel,
            request.EscalationRoleName, request.RequireSignatureOnFinalLevel, request.IsActive, Actor);
        if (res.IsFailure) return res;
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> Handle(DeleteApprovalMatrixRuleCommand request, CancellationToken ct)
    {
        var rule = await repo.FindRuleAsync(request.Id, ct);
        if (rule is null) return Result.Failure("Approval matrix rule not found.");
        repo.RemoveRule(rule);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public Task<IReadOnlyList<ApprovalMatrixRule>> Handle(ListApprovalMatrixRulesQuery request, CancellationToken ct) =>
        repo.ListRulesAsync(request.IncludeInactive, ct);
}

public sealed class ApprovalRequestCommandHandlers(
    IApprovalRepository repo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser,
    IOrgScopeAccessService orgScope,
    IRealtimeNotificationPublisher realtime,
    ICommunicationsRepository comms,
    IPublisher publisher,
    IMetricsCollector metrics,
    ILogger<ApprovalRequestCommandHandlers> logger)
    : IRequestHandler<SubmitForApprovalCommand, Result<long>>,
      IRequestHandler<ActionApprovalTaskCommand, Result>,
      IRequestHandler<DelegateApprovalTaskCommand, Result>,
      IRequestHandler<CancelApprovalRequestCommand, Result>,
      IRequestHandler<EscalateOverdueApprovalsCommand, Result<int>>
{
    private string Actor => currentUser.IsAuthenticated ? currentUser.EmployeeId.Value : "SYSTEM";

    public async Task<Result<long>> Handle(SubmitForApprovalCommand request, CancellationToken ct)
    {
        var active = await repo.FindActiveRequestForSubjectAsync(request.SubjectType, request.SubjectEntityId, ct);
        if (active is not null)
            return Result<long>.Failure($"This subject already has an active approval request (# {active.Id}).");

        var rules = await repo.ListRulesAsync(ct: ct);
        var plan = ApprovalMatrixResolver.Resolve(rules, request.SubjectType, request.HierarchyLevel,
            request.Perspective, request.Risk, request.WeightPercent, PmsRoles.CorporateHr);

        var now = DateTime.UtcNow;
        var start = ApprovalRequest.Start(request.SubjectType, request.SubjectEntityId, request.SubjectLabel,
            request.OrgUnitId, Actor, plan.TotalLevels, plan.RoutingMode,
            request.RequestedPermissionKey ?? BscPermissions.ApprovalsAct, plan.SlaHoursPerLevel, now);
        if (start.IsFailure) return Result<long>.Failure(start.Error!);
        var approvalRequest = start.Value!;

        for (int level = 1; level <= plan.TotalLevels; level++)
        {
            var role = plan.RoleLevels.Count >= level ? plan.RoleLevels[level - 1] : plan.RoleLevels[^1];
            var assignee = plan.EmployeeLevels.Count >= level ? plan.EmployeeLevels[level - 1] : null;
            // Parallel routing runs every level simultaneously; sequential tasks stay pending until reached.
            var due = plan.RoutingMode == ApprovalRoutingMode.Parallel
                ? now.AddHours(plan.SlaHoursPerLevel)
                : level == 1 ? now.AddHours(plan.SlaHoursPerLevel) : (DateTime?)null;
            var createTask = plan.RoutingMode == ApprovalRoutingMode.Parallel || level == 1;
            if (createTask)
                approvalRequest.AttachTask(ApprovalTask.PendingTask(approvalRequest.Id, level, role, assignee, due));
        }

        await repo.AddRequestAsync(approvalRequest, ct);
        metrics.ApprovalSubmitted(request.SubjectType, plan.TotalLevels);
        await AppendHistoryAsync(approvalRequest.Id, "Submitted", "New", "Pending", null,
            $"Submitted via approval matrix rule '{plan.ResolvedFromRuleName}'", ct);
        await uow.SaveChangesAsync(ct);

        await NotifyAssigneesAsync(approvalRequest, ct);
        logger.LogInformation("Approval request {RequestId} for {SubjectType}/{SubjectId} started with {Levels} level(s) via rule {Rule}",
            approvalRequest.Id, request.SubjectType, request.SubjectEntityId, plan.TotalLevels, plan.ResolvedFromRuleName);
        return Result<long>.Success(approvalRequest.Id);
    }

    public async Task<Result> Handle(ActionApprovalTaskCommand request, CancellationToken ct)
    {
        var approvalRequest = await repo.FindRequestAsync(request.ApprovalRequestId, ct);
        if (approvalRequest is null) return Result.Failure("Approval request not found.");
        if (approvalRequest.Status is ApprovalRequestStatus.Approved or ApprovalRequestStatus.Rejected or ApprovalRequestStatus.Cancelled)
            return Result.Failure("This approval request is already closed.");

        // Authorization: the actor must be a task assignee, an active delegate of the
        // assignee, or a role holder (permission check already ran; org scope must include the subject).
        if (approvalRequest.OrgUnitId.HasValue && !await orgScope.CanAccessOrgUnitAsync(approvalRequest.OrgUnitId.Value, ct))
            return Result.Failure("The approval subject is outside your organizational scope.");

        ApprovalTask? task = null;
        foreach (var candidate in approvalRequest.Tasks.Where(t =>
                     t.Level == approvalRequest.CurrentLevel && t.Status is ApprovalTaskStatus.Pending or ApprovalTaskStatus.Delegated))
        {
            if (candidate.AssigneeEmployeeId is null ||
                candidate.AssigneeEmployeeId.Equals(Actor, StringComparison.OrdinalIgnoreCase))
            {
                task = candidate;
                break;
            }
            if (await repo.IsActingDelegateAsync(candidate.AssigneeEmployeeId, Actor, ct))
            {
                task = candidate;
                break;
            }
        }
        if (task is null)
            return Result.Failure("You are not the assignee (or an active delegate) of the current approval level.");

        var fromStatus = approvalRequest.Status.ToString();
        var outcome = approvalRequest.RecordTaskOutcome(task, request.Approved, Actor, request.Comments, request.AttachmentPath, DateTime.UtcNow);
        if (outcome.IsFailure) return outcome;
        if (request.SignFinalDecision && approvalRequest.Status == ApprovalRequestStatus.Approved)
            approvalRequest.CaptureSignature(Actor);

        await AppendHistoryAsync(approvalRequest.Id, request.Approved ? "Approved" : "Rejected",
            fromStatus, approvalRequest.Status.ToString(), task.Level, request.Comments, ct, request.AttachmentPath);
        await uow.SaveChangesAsync(ct);

        if (approvalRequest.Status is ApprovalRequestStatus.Approved or ApprovalRequestStatus.Rejected)
        {
            metrics.ApprovalCompleted(approvalRequest.SubjectType, approvalRequest.Status.ToString());
            if (task.ActionedAtUtc is not null)
                metrics.ApprovalLevelWaited((long)(DateTime.UtcNow - approvalRequest.SubmittedAtUtc).TotalHours);
            await NotifySubjectOwnerAsync(approvalRequest, approvalRequest.Status == ApprovalRequestStatus.Approved ? "Approved" : "Rejected", ct);
            realtime.PublishDashboardRefreshAsync(approvalRequest.OrgUnitId.HasValue ? $"org-{approvalRequest.OrgUnitId}" : "enterprise",
                new { type = "approvalCompleted", requestId = approvalRequest.Id, status = approvalRequest.Status.ToString() }, ct);
            await publisher.Publish(new ApprovalCompletedIntegrationEvent(approvalRequest.Id,
                approvalRequest.SubjectType, approvalRequest.SubjectEntityId, approvalRequest.Status,
                approvalRequest.FinalDecisionBy ?? Actor, approvalRequest.Tasks
                    .Where(t => t.ActionedAtUtc.HasValue).OrderByDescending(t => t.ActionedAtUtc)
                    .FirstOrDefault()?.Comments), ct);
        }
        return Result.Success();
    }

    public async Task<Result> Handle(DelegateApprovalTaskCommand request, CancellationToken ct)
    {
        var approvalRequest = await repo.FindRequestAsync(request.ApprovalRequestId, ct);
        if (approvalRequest is null) return Result.Failure("Approval request not found.");
        var task = approvalRequest.Tasks.FirstOrDefault(t => t.Level == approvalRequest.CurrentLevel &&
            t.Status == ApprovalTaskStatus.Pending &&
            (t.AssigneeEmployeeId is null || t.AssigneeEmployeeId.Equals(Actor, StringComparison.OrdinalIgnoreCase)));
        if (task is null) return Result.Failure("No pending approval task for you at the current level.");

        var res = task.DelegateTo(request.DelegateEmployeeId, Actor);
        if (res.IsFailure) return res;
        await AppendHistoryAsync(approvalRequest.Id, "Delegated", "Pending", "Delegated", task.Level,
            $"Delegated to {request.DelegateEmployeeId}", ct);
        await uow.SaveChangesAsync(ct);
        await NotifyAssigneesAsync(approvalRequest, ct);
        return Result.Success();
    }

    public async Task<Result> Handle(CancelApprovalRequestCommand request, CancellationToken ct)
    {
        var approvalRequest = await repo.FindRequestAsync(request.ApprovalRequestId, ct);
        if (approvalRequest is null) return Result.Failure("Approval request not found.");
        if (!approvalRequest.SubmittedBy.Equals(Actor, StringComparison.OrdinalIgnoreCase) &&
            !currentUser.HasPermission(BscPermissions.ApprovalsConfigure))
            return Result.Failure("Only the submitter or an approval administrator can cancel this request.");

        var res = approvalRequest.Cancel(Actor, request.Reason);
        if (res.IsFailure) return res;
        await AppendHistoryAsync(approvalRequest.Id, "Cancelled", "Pending", "Cancelled", null, request.Reason, ct);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    /// <summary>SLA escalation sweep: invoked by the Hangfire recurring job.</summary>
    public async Task<Result<int>> Handle(EscalateOverdueApprovalsCommand request, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var overdue = await repo.ListOverdueRequestsAsync(now, ct);
        var rules = await repo.ListRulesAsync(ct: ct);
        int escalated = 0;
        foreach (var approvalRequest in overdue)
        {
            var roleName = PmsRoles.CorporateHr;
            var match = rules.Where(r => r.IsActive).OrderBy(r => r.Priority)
                .FirstOrDefault(r => r.Matches(approvalRequest.SubjectType, null, null, null, null));
            if (!string.IsNullOrWhiteSpace(match?.EscalationRoleName))
                roleName = match.EscalationRoleName!;
            var target = await repo.ResolveRoleMemberEmployeeIdAsync(roleName, ct);
            if (target is null)
            {
                logger.LogWarning("Approval escalation skipped for request {RequestId}: no active member of role {Role}",
                    approvalRequest.Id, roleName);
                continue;
            }
            var res = approvalRequest.EscalateOverdueLevel(target, $"SLA breach: level {approvalRequest.CurrentLevel} overdue", "SYSTEM", now);
            if (res.IsFailure) continue;
            await AppendHistoryAsync(approvalRequest.Id, "Escalated", "Pending", "Escalated", approvalRequest.CurrentLevel,
                $"Escalated to {target} (role {roleName})", ct);
            escalated++;
            var notification = new NotificationMessage
            {
                RecipientEmployeeId = target,
                Title = "Approval escalated",
                Message = $"{approvalRequest.SubjectType} '{approvalRequest.SubjectLabel}' escalated to you: level {approvalRequest.CurrentLevel} breached its SLA.",
                Category = "Approvals",
                CreatedAtUtc = DateTime.UtcNow
            };
            await comms.AddNotificationAsync(notification, ct);
            await realtime.PublishEmployeeNotificationAsync(target, notification, ct);
        }
        if (escalated > 0) await uow.SaveChangesAsync(ct);
        return Result<int>.Success(escalated);
    }

    private async Task AppendHistoryAsync(long requestId, string action, string fromStatus, string toStatus,
        int? level, string? comments, CancellationToken ct, string? attachmentPath = null)
    {
        var last = await repo.FindLastHistoryEntryAsync(requestId, ct);
        var next = ApprovalHistoryEntry.Append(requestId, (last?.Sequence ?? 0) + 1, Actor, action,
            fromStatus, toStatus, level, comments, attachmentPath, last?.PayloadSha256, DateTime.UtcNow);
        await repo.AddHistoryEntryAsync(next, ct);
    }

    private async Task NotifyAssigneesAsync(ApprovalRequest approvalRequest, CancellationToken ct)
    {
        foreach (var task in approvalRequest.Tasks.Where(t => t.Level == approvalRequest.CurrentLevel && t.Status == ApprovalTaskStatus.Pending))
        {
            if (task.AssigneeEmployeeId is null) continue;
            var message = new NotificationMessage
            {
                RecipientEmployeeId = task.AssigneeEmployeeId,
                Title = "Approval required",
                Message = $"{approvalRequest.SubjectType} '{approvalRequest.SubjectLabel}' is waiting for your approval (level {task.Level} of {approvalRequest.TotalLevels}).",
                Category = "Approvals",
                CreatedAtUtc = DateTime.UtcNow
            };
            await comms.AddNotificationAsync(message, ct);
            await realtime.PublishEmployeeNotificationAsync(task.AssigneeEmployeeId, message, ct);
        }
    }

    private async Task NotifySubjectOwnerAsync(ApprovalRequest approvalRequest, string decision, CancellationToken ct)
    {
        var message = new NotificationMessage
        {
            RecipientEmployeeId = approvalRequest.SubmittedBy,
            Title = $"Approval {decision.ToLowerInvariant()}",
            Message = $"Your {approvalRequest.SubjectType} '{approvalRequest.SubjectLabel}' was {decision.ToLowerInvariant()} by {Actor}.",
            Category = "Approvals",
            CreatedAtUtc = DateTime.UtcNow
        };
        await comms.AddNotificationAsync(message, ct);
        await realtime.PublishEmployeeNotificationAsync(approvalRequest.SubmittedBy, message, ct);
        await Task.CompletedTask;
    }
}

public sealed class ApprovalQueryHandlers(IApprovalRepository repo, IOrgScopeAccessService orgScope)
    : IRequestHandler<SearchApprovalRequestsQuery, PagedResult<ApprovalRequestListItemDto>>,
      IRequestHandler<GetApprovalRequestDetailQuery, ApprovalRequestDetailDto?>
{
    public async Task<PagedResult<ApprovalRequestListItemDto>> Handle(SearchApprovalRequestsQuery request, CancellationToken ct)
    {
        var allowed = await orgScope.GetAccessibleOrgUnitIdsAsync(ct);
        var page = await repo.SearchRequestsAsync(request.Filter, request.Status, request.InboxOfEmployeeId, null, ct);
        var filtered = page.Items
            .Where(r => !r.OrgUnitId.HasValue || allowed is null || allowed.Contains(r.OrgUnitId.Value))
            .Select(r => new ApprovalRequestListItemDto(r.Id, r.SubjectType, r.SubjectEntityId, r.SubjectLabel,
                r.OrgUnitId, r.Status, r.CurrentLevel, r.TotalLevels, r.SubmittedBy, r.SubmittedAtUtc,
                r.LevelDueAtUtc, r.RoutingMode))
            .ToList();
        return new PagedResult<ApprovalRequestListItemDto>(filtered, page.TotalCount, page.Page, page.PageSize);
    }

    public async Task<ApprovalRequestDetailDto?> Handle(GetApprovalRequestDetailQuery request, CancellationToken ct)
    {
        var approvalRequest = await repo.FindRequestAsync(request.ApprovalRequestId, ct);
        if (approvalRequest is null) return null;
        var history = await repo.ListHistoryAsync(request.ApprovalRequestId, ct);
        return new ApprovalRequestDetailDto(approvalRequest,
            approvalRequest.Tasks.Select(t => new ApprovalTaskDto(t.Id, t.Level, t.AssigneeRoleName,
                t.AssigneeEmployeeId, t.Status, t.ActionedByEmployeeId, t.ActionedAtUtc, t.Comments, t.DueAtUtc,
                t.DelegatedFromEmployeeId)).ToList(),
            history);
    }
}

// ---------------------------------------------------------------------------
// Domain-integration handlers: apply the final decision to the business subject
// ---------------------------------------------------------------------------

/// <summary>
/// Applies the final approval-engine decision to the underlying domain object using
/// the same approve/reject methods the direct handlers use, so business rules and
/// audit remain identical whichever path drives the decision.
/// </summary>
/// <summary>Application-level integration event dispatched after the approval request is committed.</summary>
public sealed record ApprovalCompletedIntegrationEvent(
    long ApprovalRequestId, ApprovalSubjectType SubjectType, long SubjectEntityId,
    ApprovalRequestStatus FinalStatus, string FinalApproverId, string? Comments) : INotification;

public sealed class ApprovalCompletionIntegrationHandler(
    IStrategyMapAndObjectiveRepository objectiveRepo,
    IKpiCrudRepository kpiRepo,
    IInitiativeAndRiskRepository initiativeRepo,
    ICascadeLinkWriteRepository cascadeRepo,
    IEvaluationRepository evaluationRepo,
    IUnitOfWork uow,
    ILogger<ApprovalCompletionIntegrationHandler> logger)
    : INotificationHandler<ApprovalCompletedIntegrationEvent>
{
    public async Task Handle(ApprovalCompletedIntegrationEvent notification, CancellationToken ct)
    {
        try
        {
            switch (notification.SubjectType)
            {
                case ApprovalSubjectType.StrategicObjective:
                    var objective = await objectiveRepo.FindObjectiveAsync(notification.SubjectEntityId, ct);
                    if (objective is null) break;
                    if (notification.FinalStatus == ApprovalRequestStatus.Approved) objective.Approve(notification.FinalApproverId, notification.Comments);
                    else if (notification.FinalStatus == ApprovalRequestStatus.Rejected) objective.Reject(notification.FinalApproverId, notification.Comments);
                    break;

                case ApprovalSubjectType.KpiPerformanceRecord:
                    var record = await kpiRepo.FindRecordAsync(notification.SubjectEntityId, ct);
                    if (record is null) break;
                    if (notification.FinalStatus == ApprovalRequestStatus.Approved) record.Approve(notification.FinalApproverId, notification.Comments);
                    else if (notification.FinalStatus == ApprovalRequestStatus.Rejected) record.Reject(notification.FinalApproverId, notification.Comments);
                    break;

                case ApprovalSubjectType.KpiInitiative:
                    var initiative = await initiativeRepo.FindInitiativeAsync(notification.SubjectEntityId, ct);
                    if (initiative is null) break;
                    if (notification.FinalStatus == ApprovalRequestStatus.Approved) initiative.Approve(notification.FinalApproverId, notification.Comments);
                    else if (notification.FinalStatus == ApprovalRequestStatus.Rejected) initiative.Reject(notification.FinalApproverId, notification.Comments);
                    break;

                case ApprovalSubjectType.ObjectiveCascadeLink:
                    var link = await cascadeRepo.FindCascadeLinkAsync(notification.SubjectEntityId, ct);
                    if (link is null) break;
                    if (notification.FinalStatus is ApprovalRequestStatus.Approved or ApprovalRequestStatus.Rejected)
                        link.Review(notification.FinalStatus == ApprovalRequestStatus.Approved, notification.FinalApproverId, notification.Comments);
                    break;

                case ApprovalSubjectType.PerformanceEvaluation:
                    var evaluation = await evaluationRepo.FindAsync(notification.SubjectEntityId, ct);
                    if (evaluation is null) break;
                    if (notification.FinalStatus == ApprovalRequestStatus.Approved) evaluation.ApproveAndLock(notification.FinalApproverId);
                    break;

                default:
                    logger.LogInformation("Approval request {RequestId} completed with {Status}; no direct domain write-back configured for {SubjectType}",
                        notification.ApprovalRequestId, notification.FinalStatus, notification.SubjectType);
                    return;
            }

            await uow.SaveChangesAsync(ct);
            logger.LogInformation("Approval completion applied to {SubjectType}/{SubjectId} with status {Status} by {Actor}",
                notification.SubjectType, notification.SubjectEntityId, notification.FinalStatus, notification.FinalApproverId);
        }
        catch (Exception ex)
        {
            // The outbox sweeper retries this event; never break the approval flow itself.
            logger.LogError(ex, "Failed to apply approval completion to {SubjectType}/{SubjectId}",
                notification.SubjectType, notification.SubjectEntityId);
            throw;
        }
    }
}
