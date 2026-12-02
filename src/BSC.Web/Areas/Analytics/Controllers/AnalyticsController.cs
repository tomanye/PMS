using BSC.Application.Abstractions;
using BSC.Application.Analytics;
using BSC.Infrastructure.Security;
using BSC.Shared;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace BSC.Web.Areas.Analytics.Controllers;

public sealed record ReportTemplateVm(long Id, string Name, ReportType ReportType, string GroupByField, string AggregationMode, bool IsShared);
public sealed record ScheduledReportVm(long Id, long ReportTemplateId, string CronExpression, ExportFormat ExportFormat, string RecipientEmailsCsv, DateTime? LastRunAtUtc);

public sealed record ReportBuilderViewModel(
    BuildReportQuery ActiveFilter,
    GeneratedReportDto Report,
    IReadOnlyList<ReportTemplateVm> Templates,
    IReadOnlyList<ScheduledReportVm> Schedules);

[Area("Analytics")]
[BscAccessGuard]
[BscPermission(BscPermissions.AnalyticsRead)]
public sealed class AnalyticsController(
    IMediator mediator,
    IBscReadRepository readRepo,
    IEnterpriseReportingRepository reportingRepo,
    IAnalyticsExcelExporter exporter,
    IReportExportEngine reportExportEngine,
    ICurrentUserContext currentUser) : Controller
{
    public async Task<IActionResult> Index(OrgHierarchyLevel? level = null, string? costCenter = null, CancellationToken ct = default)
    {
        var snapshot = await mediator.Send(new Get207010DashboardQuery(level, costCenter), ct);
        return View(snapshot);
    }

    [BscPermission(BscPermissions.AnalyticsExport)]
    public async Task<IActionResult> ExportCsv(OrgHierarchyLevel? level = null, CancellationToken ct = default)
    {
        var snapshot = await mediator.Send(new Get207010DashboardQuery(level), ct);
        return File(exporter.Export207010Csv(snapshot), "text/csv", $"BSC_207010_{DateTime.UtcNow:yyyyMMdd}.csv");
    }

    public async Task<IActionResult> Reports(
        ReportType reportType = ReportType.ExecutiveBalancedScorecard,
        long? orgUnitId = null,
        PerspectiveKind? perspective = null,
        long? objectiveId = null,
        long? kpiId = null,
        long? reportingPeriodId = null,
        string groupByField = "Perspective",
        bool includeNonEligibleAudit = false,
        CancellationToken ct = default)
    {
        ViewBag.OrgUnits = await readRepo.GetOrgUnitsAsync(ct);
        ViewBag.Objectives = await readRepo.GetObjectivesAsync(null, null, ct);
        ViewBag.Kpis = await readRepo.GetKpisAsync(null, null, ct);
        ViewBag.Periods = await readRepo.GetReportingPeriodsAsync(ct);

        var query = new BuildReportQuery(reportType, orgUnitId, perspective, objectiveId, kpiId, reportingPeriodId, groupByField, includeNonEligibleAudit);
        var report = await mediator.Send(query, ct);
        var templates = (await reportingRepo.ListTemplatesAsync(currentUser.EmployeeId.Value, ct))
            .Select(t => new ReportTemplateVm(t.Id, t.Name, t.ReportType, t.GroupByField, t.AggregationMode, t.IsShared)).ToList();
        var schedules = (await reportingRepo.ListSchedulesAsync(ct))
            .Select(s => new ScheduledReportVm(s.Id, s.ReportTemplateId, s.CronExpression, s.ExportFormat, s.RecipientEmailsCsv, s.LastRunAtUtc)).ToList();

        return View(new ReportBuilderViewModel(query, report, templates, schedules));
    }

    [BscPermission(BscPermissions.AnalyticsExport, BscPermissions.AnalyticsPrint)]
    public async Task<IActionResult> DownloadReport(
        ReportType reportType = ReportType.ExecutiveBalancedScorecard,
        ExportFormat format = ExportFormat.Csv,
        long? orgUnitId = null,
        PerspectiveKind? perspective = null,
        long? objectiveId = null,
        long? kpiId = null,
        long? reportingPeriodId = null,
        string groupByField = "Perspective",
        bool includeNonEligibleAudit = false,
        CancellationToken ct = default)
    {
        if (format is ExportFormat.Csv or ExportFormat.Excel && !currentUser.HasPermission(BscPermissions.AnalyticsExport))
            return Forbid();
        if (format == ExportFormat.HtmlPrintable && !currentUser.HasPermission(BscPermissions.AnalyticsPrint))
            return Forbid();
        if (format == ExportFormat.Pdf && !currentUser.HasAnyPermission(BscPermissions.AnalyticsExport, BscPermissions.AnalyticsPrint))
            return Forbid();

        var report = await mediator.Send(new BuildReportQuery(reportType, orgUnitId, perspective, objectiveId, kpiId, reportingPeriodId, groupByField, includeNonEligibleAudit), ct);
        var (content, contentType, ext) = reportExportEngine.ExportReport(report, format);
        var fileName = $"BSC_{reportType}_{DateTime.UtcNow:yyyyMMdd_HHmm}.{ext}";
        return File(content, contentType, fileName);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.AnalyticsExport)]
    public async Task<IActionResult> SaveTemplate(SaveReportTemplateCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess
            ? $"Report template '{cmd.Name}' saved (#{res.Value})."
            : res.Error;
        return RedirectToAction(nameof(Reports), new { reportType = cmd.ReportType, orgUnitId = cmd.OrgUnitId, perspective = cmd.Perspective, groupByField = cmd.GroupByField });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.AnalyticsExport)]
    public async Task<IActionResult> ScheduleReport(ScheduleReportDistributionCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess
            ? $"Scheduled Hangfire report subscription #{res.Value} activated."
            : res.Error;
        return RedirectToAction(nameof(Reports));
    }

    public async Task<IActionResult> AiInsights(long? orgUnitId = null, CancellationToken ct = default)
    {
        ViewBag.OrgUnits = await readRepo.GetOrgUnitsAsync(ct);
        ViewBag.SelectedOrgUnitId = orgUnitId;
        var insights = await mediator.Send(new GetAiPerformanceInsightsQuery(orgUnitId), ct);
        return View(insights);
    }
}
