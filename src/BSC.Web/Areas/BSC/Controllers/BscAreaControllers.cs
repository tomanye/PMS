using BSC.Application.Abstractions;
using BSC.Application.Cascading;
using BSC.Application.KPI;
using BSC.Application.Scorecard;
using BSC.Infrastructure.Security;
using BSC.Shared;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace BSC.Web.Areas.BSC.Controllers;

[Area("BSC")]
[BscAccessGuard]
[BscPermission(BscPermissions.DashboardView)]
public sealed class DashboardController(
    IMediator mediator,
    IBscReadRepository readRepo,
    ICurrentUserContext currentUser,
    IOrgScopeAccessService orgScope) : Controller
{
    public async Task<IActionResult> Index(
        string? lens = null,
        long? reportingPeriodId = null,
        PerspectiveKind? perspective = null,
        long? branchOrgUnitId = null,
        long? kpiId = null,
        CancellationToken ct = default)
    {
        var persona = currentUser.DashboardPersona;
        var canEnterprise = currentUser.HasAnyPermission(BscPermissions.DashboardViewAll, BscPermissions.DashboardAdmin)
            || currentUser.HasUnrestrictedEnterpriseScope;
        var isManagerPersona = string.Equals(persona, "Manager", StringComparison.OrdinalIgnoreCase)
            || currentUser.HasAnyPermission(BscPermissions.KpiTrackingApprove, BscPermissions.CascadingApprove);

        var allowedLenses = new List<string>();
        if (canEnterprise)
            allowedLenses.Add("Organizational");
        if (canEnterprise || isManagerPersona)
            allowedLenses.Add("Branch");
        if (currentUser.HasAnyPermission(BscPermissions.KpisRead, BscPermissions.KpiTrackingRead, BscPermissions.DashboardView))
            allowedLenses.Add("KpiTrend");
        if (currentUser.HasAnyPermission(BscPermissions.ObjectivesRead, BscPermissions.DashboardView))
            allowedLenses.Add("Objective");
        allowedLenses.Add("Individual");

        var distinctLenses = allowedLenses.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var defaultLens = distinctLenses.First();
        var activeLens = !string.IsNullOrWhiteSpace(lens) && distinctLenses.Contains(lens, StringComparer.OrdinalIgnoreCase)
            ? distinctLenses.First(l => string.Equals(l, lens, StringComparison.OrdinalIgnoreCase))
            : defaultLens;

        var allowedOrgIds = await orgScope.GetAccessibleOrgUnitIdsAsync(ct);
        var periods = await readRepo.GetReportingPeriodsAsync(ct);
        var allOrgUnits = await readRepo.GetOrgUnitsAsync(ct);
        var orgUnits = allowedOrgIds is null
            ? allOrgUnits
            : allOrgUnits.Where(u => allowedOrgIds.Contains(u.Id)).ToList();

        var allKpis = await readRepo.GetKpisAsync(null, null, ct);
        var kpis = allowedOrgIds is null
            ? allKpis
            : allKpis.Where(k => allowedOrgIds.Contains(k.OrgUnitId)
                || string.Equals(k.OwnerEmployeeId, currentUser.EmployeeId.Value, StringComparison.OrdinalIgnoreCase)).ToList();

        var scopedKpiIds = kpis.Select(k => k.Id).ToHashSet();
        var allRecords = await readRepo.GetKpiRecordsAsync(null, reportingPeriodId, null, ct);
        var records = allowedOrgIds is null
            ? allRecords
            : allRecords.Where(r => scopedKpiIds.Contains(r.KpiDefinitionId)
                || string.Equals(r.OwnerEmployeeId, currentUser.EmployeeId.Value, StringComparison.OrdinalIgnoreCase)
                || string.Equals(r.CreatedBy, currentUser.EmployeeId.Value, StringComparison.OrdinalIgnoreCase)).ToList();

        var pendingApprovalsCount = records.Count(r => r.ApprovalStatus == ApprovalStatus.Submitted);
        var myRecords = records.Where(r => string.Equals(r.OwnerEmployeeId, currentUser.EmployeeId.Value, StringComparison.OrdinalIgnoreCase)
            || string.Equals(r.CreatedBy, currentUser.EmployeeId.Value, StringComparison.OrdinalIgnoreCase)
            || kpis.Any(k => k.Id == r.KpiDefinitionId && string.Equals(k.OwnerEmployeeId, currentUser.EmployeeId.Value, StringComparison.OrdinalIgnoreCase))).ToList();
        var myPendingCount = myRecords.Count(r => r.ApprovalStatus != ApprovalStatus.Approved);

        ViewBag.Lens = activeLens;
        ViewBag.AllowedLenses = distinctLenses;
        ViewBag.DashboardPersona = persona;
        ViewBag.ReportingPeriodId = reportingPeriodId;
        ViewBag.Perspective = perspective;
        ViewBag.Periods = periods;
        ViewBag.OrgUnits = orgUnits;
        ViewBag.Kpis = kpis;
        ViewBag.PendingApprovalsCount = pendingApprovalsCount;
        ViewBag.MyKpiCount = kpis.Count(k => string.Equals(k.OwnerEmployeeId, currentUser.EmployeeId.Value, StringComparison.OrdinalIgnoreCase));
        ViewBag.MyPendingSubmissionsCount = myPendingCount;
        ViewBag.OrgUnitCount = orgUnits.Count;

        var fallbackBranchId = orgUnits.FirstOrDefault(u => u.Id == currentUser.OrgUnitId)?.Id
            ?? orgUnits.FirstOrDefault()?.Id
            ?? currentUser.OrgUnitId
            ?? 1L;
        ViewBag.SelectedBranchId = branchOrgUnitId.HasValue && (allowedOrgIds is null || allowedOrgIds.Contains(branchOrgUnitId.Value))
            ? branchOrgUnitId.Value
            : fallbackBranchId;
        ViewBag.SelectedKpiId = kpiId.HasValue && scopedKpiIds.Contains(kpiId.Value)
            ? kpiId.Value
            : kpis.FirstOrDefault()?.Id ?? 1L;
        ViewBag.EmployeeId = currentUser.EmployeeId.Value;

        var orgSnapshot = await mediator.Send(new GetOrganizationalDashboardQuery(reportingPeriodId, perspective), ct);
        return View(orgSnapshot);
    }
}

[Area("BSC")]
[BscAccessGuard]
[BscPermission(BscPermissions.CascadingRead)]
public sealed class CascadingTreeController(IMediator mediator, IBscReadRepository readRepo) : Controller
{
    public async Task<IActionResult> Index(
        long? orgUnitId = null,
        PerspectiveKind? perspective = null,
        long? reportingPeriodId = null,
        bool branchesOnly = false,
        long? traceKpiId = null,
        CancellationToken ct = default)
    {
        ViewBag.OrgUnits = await readRepo.GetOrgUnitsAsync(ct);
        ViewBag.Periods = await readRepo.GetReportingPeriodsAsync(ct);
        ViewBag.Objectives = await readRepo.GetObjectivesAsync(null, null, ct);
        var kpis = await readRepo.GetKpisAsync(null, null, ct);
        ViewBag.Kpis = kpis;
        ViewBag.SelectedOrgUnitId = orgUnitId;
        ViewBag.SelectedPerspective = perspective;
        ViewBag.SelectedPeriodId = reportingPeriodId;
        ViewBag.BranchesOnly = branchesOnly;
        ViewBag.GapReport = await mediator.Send(new GetStrategicGapAnalysisQuery(), ct);

        var effectiveTraceId = traceKpiId ?? kpis.LastOrDefault()?.Id;
        ViewBag.TraceKpiId = effectiveTraceId;
        ViewBag.ReverseTrace = effectiveTraceId.HasValue
            ? await mediator.Send(new TraceUpwardKpiQuery(effectiveTraceId.Value), ct)
            : null;

        var tree = await mediator.Send(new GetHierarchicalTreeQuery(orgUnitId, perspective, reportingPeriodId, branchesOnly), ct);
        return View(tree);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.CascadingCreate)]
    public async Task<IActionResult> CascadeObjective(CascadeObjectiveCommand cmd, CancellationToken ct)
    {
        var result = await mediator.Send(cmd, ct);
        TempData[result.IsSuccess ? "Success" : "Error"] = result.IsSuccess
            ? "Objective cascaded successfully across organizational levels (pending approval)."
            : result.Error;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.CascadingApprove, BscPermissions.CascadingReject)]
    public async Task<IActionResult> ReviewCascadeLink(ReviewCascadeLinkCommand cmd, CancellationToken ct)
    {
        var result = await mediator.Send(cmd, ct);
        TempData[result.IsSuccess ? "Success" : "Error"] = result.IsSuccess
            ? (cmd.Approve ? "Cascade alignment approved." : "Cascade alignment rejected.")
            : result.Error;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.CascadingCreate)]
    public async Task<IActionResult> CascadeKpi(CascadeKpiCommand cmd, CancellationToken ct)
    {
        var result = await mediator.Send(cmd, ct);
        TempData[result.IsSuccess ? "Success" : "Error"] = result.IsSuccess
            ? $"KPI cascaded with customized target (#{result.Value})."
            : result.Error;
        return RedirectToAction(nameof(Index));
    }
}

public sealed record KpiTrackingRecordVm(
    long Id,
    long KpiDefinitionId,
    string KpiCode,
    string KpiName,
    long ReportingPeriodId,
    string PeriodName,
    decimal TargetValue,
    decimal? ActualValue,
    decimal AchievementPercent,
    int RatingScore,
    ApprovalStatus ApprovalStatus,
    string? EvidenceNotes);

[Area("BSC")]
[BscAccessGuard]
[BscPermission(BscPermissions.KpiTrackingRead)]
public sealed class KpiTrackingController(IMediator mediator, IBscReadRepository readRepo) : Controller
{
    public async Task<IActionResult> Index(long? orgUnitId = null, long? reportingPeriodId = null, string? planYearLabel = "2019 EC", CancellationToken ct = default)
    {
        var kpis = (await readRepo.GetKpisAsync(orgUnitId, null, ct)).ToDictionary(k => k.Id);
        var periods = (await readRepo.GetReportingPeriodsAsync(ct)).ToDictionary(p => p.Id);
        ViewBag.Kpis = kpis.Values.ToList();
        ViewBag.Periods = periods.Values.ToList();
        ViewBag.PlanYearLabel = planYearLabel ?? "2019 EC";
        ViewBag.QuarterlySchedule = await mediator.Send(new GetKpiQuarterlyScheduleQuery(planYearLabel, orgUnitId), ct);

        var records = await readRepo.GetKpiRecordsAsync(null, reportingPeriodId, orgUnitId, ct);
        var vms = records.Select(r => new KpiTrackingRecordVm(
            r.Id, r.KpiDefinitionId,
            kpis.GetValueOrDefault(r.KpiDefinitionId)?.Code ?? $"#{r.KpiDefinitionId}",
            kpis.GetValueOrDefault(r.KpiDefinitionId)?.Name ?? "KPI",
            r.ReportingPeriodId,
            periods.GetValueOrDefault(r.ReportingPeriodId)?.Name ?? $"Period #{r.ReportingPeriodId}",
            r.TargetValue, r.ActualValue, r.AchievementPercent, r.RatingScore, r.ApprovalStatus, r.EvidenceNotes)).ToList();
        return View(vms);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.KpiTrackingCreate)]
    public async Task<IActionResult> RecordQuarterActual(RecordQuarterlyActualCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess
            ? $"Quarter Q{cmd.Quarter} actual saved for Ethiopian Plan {cmd.PlanYearLabel}."
            : res.Error;
        return RedirectToAction(nameof(Index), new { planYearLabel = cmd.PlanYearLabel });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.KpiTrackingCreate)]
    public async Task<IActionResult> SubmitActual(SubmitKpiActualCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess
            ? "KPI actual recorded and achievement percentage calculated."
            : res.Error;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.KpiTrackingApprove, BscPermissions.KpiTrackingReject)]
    public async Task<IActionResult> ReviewRecord(ApproveKpiRecordCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess
            ? (cmd.Approve ? "KPI performance record approved and locked." : "KPI record returned for revision.")
            : res.Error;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.KpiTrackingCreate, BscPermissions.KpiTrackingUpdate)]
    public async Task<IActionResult> AttachEvidence(AttachKpiEvidenceCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess
            ? "Supporting evidence document metadata attached."
            : res.Error;
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    [BscPermission(BscPermissions.KpiTrackingRead)]
    public async Task<IActionResult> ScheduleJson(string? planYearLabel = "2019 EC", long? orgUnitId = null, CancellationToken ct = default)
    {
        var schedule = await mediator.Send(new GetKpiQuarterlyScheduleQuery(planYearLabel, orgUnitId), ct);
        return Json(schedule);
    }

    [HttpGet]
    [BscPermission(BscPermissions.KpiTrackingRead)]
    public async Task<IActionResult> RecordsListJson(long? orgUnitId = null, long? reportingPeriodId = null, CancellationToken ct = default)
    {
        var kpis = (await readRepo.GetKpisAsync(orgUnitId, null, ct)).ToDictionary(k => k.Id);
        var periods = (await readRepo.GetReportingPeriodsAsync(ct)).ToDictionary(p => p.Id);
        var records = await readRepo.GetKpiRecordsAsync(null, reportingPeriodId, orgUnitId, ct);
        var vms = records.Select(r => new KpiTrackingRecordVm(
            r.Id, r.KpiDefinitionId,
            kpis.GetValueOrDefault(r.KpiDefinitionId)?.Code ?? $"#{r.KpiDefinitionId}",
            kpis.GetValueOrDefault(r.KpiDefinitionId)?.Name ?? "KPI",
            r.ReportingPeriodId,
            periods.GetValueOrDefault(r.ReportingPeriodId)?.Name ?? $"Period #{r.ReportingPeriodId}",
            r.TargetValue, r.ActualValue, r.AchievementPercent, r.RatingScore, r.ApprovalStatus, r.EvidenceNotes)).ToList();
        return Json(vms);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.KpiTrackingCreate)]
    public async Task<IActionResult> RecordQuarterActualJson([FromBody] RecordQuarterlyActualCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = $"Quarter Q{cmd.Quarter} actual saved for Ethiopian Plan {cmd.PlanYearLabel}." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.KpiTrackingCreate)]
    public async Task<IActionResult> SubmitActualJson([FromBody] SubmitKpiActualCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, id = res.Value, message = "KPI actual recorded and score calculated." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.KpiTrackingUpdate)]
    public async Task<IActionResult> UpdateRecordJson([FromBody] UpdateKpiPerformanceRecordCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "KPI performance record updated." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.KpiTrackingApprove, BscPermissions.KpiTrackingReject)]
    public async Task<IActionResult> ReviewRecordJson([FromBody] ApproveKpiRecordCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = cmd.Approve ? "KPI performance record approved." : "KPI record returned for revision." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.KpiTrackingDelete)]
    public async Task<IActionResult> DeleteRecordJson(long id, CancellationToken ct)
    {
        var res = await mediator.Send(new DeleteKpiPerformanceRecordCommand(id), ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "KPI performance record deleted." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.KpiTrackingCreate, BscPermissions.KpiTrackingUpdate)]
    public async Task<IActionResult> AttachEvidenceJson([FromBody] AttachKpiEvidenceCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, id = res.Value, message = "Supporting evidence attached." })
            : BadRequest(new { ok = false, error = res.Error });
    }
}
