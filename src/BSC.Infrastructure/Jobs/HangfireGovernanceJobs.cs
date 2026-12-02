using BSC.Application.Abstractions;
using BSC.Application.Analytics;
using BSC.Domain.Governance;
using BSC.Infrastructure.Persistence;
using Hangfire;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BSC.Infrastructure.Jobs;

public sealed class HangfireJobScheduler(IBackgroundJobClient client) : IBackgroundJobScheduler
{
    public void EnqueueScorecardAggregation(long orgUnitId, long reportingPeriodId) =>
        client.Enqueue<BscGovernanceRecurringJobs>(j => j.RecalculateOrgUnitScorecardAsync(orgUnitId, reportingPeriodId));

    public void EnqueueEvaluationReminder(long cycleId) =>
        client.Enqueue<BscGovernanceRecurringJobs>(j => j.Send360InvitationsAndRemindersAsync(cycleId));
}

public sealed class BscGovernanceRecurringJobs(
    BscDbContext db,
    IMediator mediator,
    IEnterpriseReportingRepository reportingRepo,
    IReportExportEngine reportExportEngine,
    IRealtimeNotificationPublisher realtime,
    ILogger<BscGovernanceRecurringJobs> logger)
{
    [AutomaticRetry(Attempts = 3)]
    public async Task RecalculateOrgUnitScorecardAsync(long orgUnitId, long reportingPeriodId)
    {
        var records = await db.KpiPerformanceRecords
            .Where(r => r.OrgUnitId == orgUnitId && r.ReportingPeriodId == reportingPeriodId)
            .ToListAsync();

        var avg = records.Count == 0 ? 0m : Math.Round(records.Average(r => r.AchievementPercent), 2);
        logger.LogInformation("Aggregated OrgUnit {OrgUnitId} Period {PeriodId}: {Count} KPIs, Avg {Avg}%",
            orgUnitId, reportingPeriodId, records.Count, avg);

        await realtime.PublishDashboardRefreshAsync($"org-{orgUnitId}", new
        {
            eventType = "ScorecardAggregated",
            orgUnitId,
            reportingPeriodId,
            averageAchievement = avg
        });
    }

    [AutomaticRetry(Attempts = 3)]
    public async Task Send360InvitationsAndRemindersAsync(long cycleId)
    {
        var cycle = await db.Feedback360Cycles
            .Include(c => c.Invitations)
            .FirstOrDefaultAsync(c => c.Id == cycleId);

        if (cycle is null) return;

        var pending = cycle.Invitations.Where(i => !i.SubmittedAtUtc.HasValue && !string.IsNullOrWhiteSpace(i.RaterEmployeeId)).ToList();
        foreach (var inv in pending)
        {
            var note = new NotificationMessage
            {
                RecipientEmployeeId = inv.RaterEmployeeId!,
                Title = "360-Degree Feedback Pending",
                Message = $"Please submit confidential 360 feedback for cycle '{cycle.Name}' before {cycle.ClosesAtUtc:yyyy-MM-dd}.",
                Category = "Feedback360"
            };
            await db.Notifications.AddAsync(note);
            await realtime.PublishEmployeeNotificationAsync(inv.RaterEmployeeId!, note);
        }
        await db.SaveChangesAsync();
    }

    [AutomaticRetry(Attempts = 3)]
    public async Task CheckPipFourDaySlaBreachesAsync()
    {
        var now = DateTime.UtcNow;
        var breached = await db.PipPlans
            .Where(p => !p.EmployeeApproved && p.AcknowledgementDeadlineUtc < now)
            .ToListAsync();

        foreach (var pip in breached)
        {
            var escalation = new NotificationMessage
            {
                RecipientEmployeeId = pip.SupervisorId,
                Title = "PIP 4-Day SLA Escalation",
                Message = $"PIP plan #{pip.Id} for employee {pip.EmployeeId} exceeded the 4-day acknowledgement SLA.",
                Category = "PIP_SLA"
            };
            await db.Notifications.AddAsync(escalation);
            await realtime.PublishEmployeeNotificationAsync(pip.SupervisorId, escalation);
        }
        if (breached.Count > 0) await db.SaveChangesAsync();
    }

    [AutomaticRetry(Attempts = 2)]
    public async Task ExecuteScheduledReportsAsync()
    {
        var schedules = await db.ScheduledReports
            .Where(s => s.IsEnabled)
            .ToListAsync();

        foreach (var sub in schedules)
        {
            var tpl = await reportingRepo.FindTemplateAsync(sub.ReportTemplateId);
            if (tpl is null) continue;

            var report = await mediator.Send(new BuildReportQuery(
                tpl.ReportType,
                tpl.FilterOrgUnitId,
                tpl.FilterPerspective,
                tpl.FilterObjectiveId,
                tpl.FilterKpiId,
                tpl.FilterReportingPeriodId,
                tpl.GroupByField));

            var exported = reportExportEngine.ExportReport(report, sub.ExportFormat);
            sub.MarkExecuted();

            await db.Notifications.AddAsync(new NotificationMessage
            {
                RecipientEmployeeId = tpl.OwnerEmployeeId,
                Title = $"Scheduled Report Ready: {tpl.Name}",
                Message = $"Generated {sub.ExportFormat} report ({exported.Content.Length} bytes) for recipients: {sub.RecipientEmailsCsv}",
                Category = "ScheduledReport"
            });

            logger.LogInformation("Executed scheduled report #{ScheduleId} ({TemplateName}) -> {Bytes} bytes ({Ext})",
                sub.Id, tpl.Name, exported.Content.Length, exported.FileExtension);
        }

        if (schedules.Count > 0)
            await db.SaveChangesAsync();
    }
}
