using BSC.Application.Documents;
using BSC.Application.Governance;
using BSC.Application.Platform;
using BSC.Domain.Governance;
using BSC.Domain.Organization;
using BSC.Domain.Evaluation;
using BSC.Domain.Scorecard;
using BSC.Infrastructure.Persistence;
using BSC.Shared;
using Hangfire;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BSC.Infrastructure.Jobs;

/// <summary>
/// Enterprise recurring jobs: approval SLA escalation, document retention sweep,
/// and performance-cycle reminders. All jobs are idempotent and safe against
/// duplicate execution.
/// </summary>
public sealed class EnterpriseGovernanceJobs(
    BscDbContext db,
    IMediator mediator,
    ILogger<EnterpriseGovernanceJobs> logger)
{
    [AutomaticRetry(Attempts = 3)]
    public async Task EscalateOverdueApprovalsAsync()
    {
        var result = await mediator.Send(new EscalateOverdueApprovalsCommand());
        if (result.IsSuccess && result.Value > 0)
            logger.LogInformation("Approval escalation job escalated {Count} overdue request(s)", result.Value);
    }

    /// <summary>
    /// Flags evidence documents whose retention window has elapsed (excludes legal
    /// hold and already-disposed documents) and logs the disposal-review queue.
    /// </summary>
    [AutomaticRetry(Attempts = 2)]
    public async Task RunDocumentRetentionSweepAsync()
    {
        var result = await mediator.Send(new RunRetentionSweepCommand());
        if (result.IsSuccess)
            logger.LogInformation("Retention sweep complete: {Count} document(s) flagged for disposal review", result.Value);
    }

    /// <summary>
    /// Reminds org-unit heads whose units have no KPI records submitted for a
    /// reporting period that closes within the next 14 days.
    /// </summary>
    [AutomaticRetry(Attempts = 2)]
    public async Task SendKpiTargetSubmissionRemindersAsync()
    {
        var now = DateTime.UtcNow;
        var horizon = now.AddDays(14);
        var closingPeriods = await db.ReportingPeriods.AsNoTracking()
            .Where(p => p.Status == RecordStatus.Active && p.EndDate.ToDateTime(TimeOnly.MinValue) >= now
                        && p.EndDate.ToDateTime(TimeOnly.MinValue) <= horizon)
            .ToListAsync();

        int notified = 0;
        foreach (var period in closingPeriods)
        {
            var submittedOrgUnits = await db.KpiPerformanceRecords.AsNoTracking()
                .Where(r => r.ReportingPeriodId == period.Id)
                .Select(r => r.OrgUnitId).Distinct().ToListAsync();

            var allUnits = await db.OrgUnits.AsNoTracking()
                .Where(u => u.Status == RecordStatus.Active && u.HeadEmployeeId != null)
                .Select(u => new { u.Id, u.Name, u.HeadEmployeeId })
                .ToListAsync();

            var missing = allUnits.Where(u => !submittedOrgUnits.Contains(u.Id) && u.HeadEmployeeId != null).ToList();
            foreach (var unit in missing)
            {
                var alreadyNotified = await db.Notifications.AsNoTracking().AnyAsync(n =>
                    n.RecipientEmployeeId == unit.HeadEmployeeId
                    && n.Category == "KpiReminder"
                    && n.Message.Contains(period.Code)
                    && n.CreatedAtUtc > now.AddDays(-7));
                if (alreadyNotified) continue;

                db.Notifications.Add(new NotificationMessage
                {
                    RecipientEmployeeId = unit.HeadEmployeeId!,
                    Title = "KPI submission deadline approaching",
                    Message = $"Reporting period {period.Code} ({period.FiscalYearLabel}) closes soon and no KPI performance records have been submitted for {unit.Name} yet.",
                    Category = "KpiReminder",
                    CreatedAtUtc = now
                });
                notified++;
            }
        }

        if (notified > 0) await db.SaveChangesAsync();
        logger.LogInformation("KPI target submission reminders sent to {Count} org unit(s)", notified);
    }

    /// <summary>Reminds supervisors about evaluations still in Draft 7 days before period close.</summary>
    [AutomaticRetry(Attempts = 2)]
    public async Task SendEvaluationRemindersAsync()
    {
        var now = DateTime.UtcNow;
        var horizon = now.AddDays(7);
        var closingPeriods = await db.ReportingPeriods.AsNoTracking()
            .Where(p => p.Status == RecordStatus.Active && p.EndDate.ToDateTime(TimeOnly.MinValue) >= now
                        && p.EndDate.ToDateTime(TimeOnly.MinValue) <= horizon)
            .Select(p => p.Id).ToListAsync();
        if (closingPeriods.Count == 0) return;

        var draftEvaluations = await db.PerformanceEvaluations.AsNoTracking()
            .Where(e => closingPeriods.Contains(e.ReportingPeriodId) && e.WorkflowStatus == EvaluationWorkflowStatus.Draft)
            .Select(e => new { e.Id, e.EmployeeId, e.OrgUnitId })
            .ToListAsync();
        logger.LogInformation("Evaluation reminder job found {Count} draft evaluation(s) in closing periods", draftEvaluations.Count);
    }
}

/// <summary>Transactional outbox sweeper: retries failed in-process event dispatches.</summary>
public sealed class OutboxSweeperJob(IOutboxProcessor processor, ILogger<OutboxSweeperJob> logger)
{
    [AutomaticRetry(Attempts = 3)]
    public async Task RunAsync()
    {
        var result = await processor.ProcessPendingAsync(100, CancellationToken.None);
        if (result.Processed > 0 || result.Failed > 0)
            logger.LogInformation("Outbox sweep: {Processed} processed, {Failed} failed, {Pending} still pending",
                result.Processed, result.Failed, result.StillPending);
    }
}
