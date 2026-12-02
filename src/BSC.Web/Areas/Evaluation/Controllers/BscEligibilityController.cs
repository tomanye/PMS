using BSC.Application.Abstractions;
using BSC.Application.Eligibility;
using BSC.Domain.Evaluation;
using BSC.Infrastructure.Security;
using BSC.Shared;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace BSC.Web.Areas.Evaluation.Controllers;

public sealed record PeriodSelectItemVm(long Id, string Code, string Name, DateOnly StartDate, DateOnly EndDate);
public sealed record OrgUnitSelectItemVm(long Id, string Code, string Name, string CostCenter);
public sealed record EmployeeSelectItemVm(string EmployeeId, string FullName, long OrgUnitId, string CostCenter);

public sealed record BscEligibilityPageVm(
    long SelectedPeriodId,
    long? SelectedOrgUnitId,
    BscEligibilityStatus? SelectedStatus,
    BscExclusionReason? SelectedReason,
    string? Search,
    bool CanManageEligibility,
    PeriodEligibilitySummaryDto Summary,
    IReadOnlyList<EmployeeBscEligibilityDto> Records,
    IReadOnlyList<PeriodSelectItemVm> Periods,
    IReadOnlyList<OrgUnitSelectItemVm> OrgUnits,
    IReadOnlyList<EmployeeSelectItemVm> Employees);

[Area("Evaluation")]
[BscAccessGuard]
[BscPermission(BscPermissions.EligibilityRead)]
public sealed class BscEligibilityController(
    IMediator mediator,
    IBscReadRepository readRepo,
    ICurrentUserContext currentUser) : Controller
{
    private bool HasManagementPermission() =>
        currentUser.HasAnyPermission(
            BscPermissions.EligibilityCreate,
            BscPermissions.EligibilityUpdate,
            BscPermissions.EligibilityApprove) ||
        currentUser.IsInRole(PmsRoles.SuperAdmin) ||
        currentUser.IsInRole(PmsRoles.CorporateHr);

    public async Task<IActionResult> Index(
        long? evaluationPeriodId = null,
        long? orgUnitId = null,
        BscEligibilityStatus? status = null,
        BscExclusionReason? reason = null,
        string? search = null,
        CancellationToken ct = default)
    {
        var periods = (await readRepo.GetReportingPeriodsAsync(ct))
            .Select(p => new PeriodSelectItemVm(p.Id, p.Code, p.Name, p.StartDate, p.EndDate))
            .ToList();

        var selectedPeriodId = evaluationPeriodId ?? periods.FirstOrDefault()?.Id ?? 1L;
        var units = (await readRepo.GetOrgUnitsAsync(ct))
            .Where(u => currentUser.HasUnrestrictedEnterpriseScope ||
                        u.CostCenter.StartsWith(currentUser.CostCenterPrefix3, StringComparison.OrdinalIgnoreCase))
            .Select(u => new OrgUnitSelectItemVm(u.Id, u.Code, u.Name, u.CostCenter))
            .ToList();

        var employees = (await readRepo.GetEmployeesAsync(ct))
            .Where(e => currentUser.HasUnrestrictedEnterpriseScope ||
                        e.CostCenter.StartsWith(currentUser.CostCenterPrefix3, StringComparison.OrdinalIgnoreCase))
            .Select(e => new EmployeeSelectItemVm(e.EmployeeId, e.FullName, e.OrgUnitId, e.CostCenter))
            .ToList();

        var summary = await mediator.Send(new GetPeriodEligibilitySummaryQuery(selectedPeriodId, orgUnitId), ct);
        var records = await mediator.Send(new GetEmployeeBscEligibilityQuery(selectedPeriodId, orgUnitId, status, reason, search), ct);

        return View(new BscEligibilityPageVm(
            selectedPeriodId,
            orgUnitId,
            status,
            reason,
            search,
            HasManagementPermission(),
            summary,
            records,
            periods,
            units,
            employees));
    }

    [HttpGet]
    public async Task<IActionResult> GridData(
        long evaluationPeriodId,
        long? orgUnitId = null,
        BscEligibilityStatus? status = null,
        BscExclusionReason? reason = null,
        string? search = null,
        CancellationToken ct = default)
    {
        var rows = await mediator.Send(
            new GetEmployeeBscEligibilityQuery(evaluationPeriodId, orgUnitId, status, reason, search),
            ct);
        return Json(new { data = rows, totalCount = rows.Count });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.EligibilityCreate)]
    public async Task<IActionResult> EvaluatePeriod(EvaluatePeriodEligibilityCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess
            ? $"Evaluated rule-based BSC eligibility for {res.Value} employee(s)."
            : res.Error;
        return RedirectToAction(nameof(Index), new { evaluationPeriodId = cmd.EvaluationPeriodId, orgUnitId = cmd.OrgUnitId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.EligibilityUpdate)]
    public async Task<IActionResult> OverrideEligibility(SetEmployeeBscEligibilityCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess
            ? $"Employee {cmd.EmployeeId} eligibility updated to {cmd.EligibilityStatus} (record #{res.Value})."
            : res.Error;
        return RedirectToAction(nameof(Index), new { evaluationPeriodId = cmd.EvaluationPeriodId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.EligibilityUpdate)]
    public async Task<IActionResult> BulkUpdate(
        long evaluationPeriodId,
        string employeeIdsCsv,
        BscEligibilityStatus eligibilityStatus,
        BscExclusionReason exclusionReason,
        DateOnly effectiveFrom,
        DateOnly effectiveTo,
        int? activeDaysOverride,
        string justification,
        CancellationToken ct)
    {
        var employeeIds = (employeeIdsCsv ?? string.Empty)
            .Split([',', ';', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();

        var cmd = new BulkUpdateBscEligibilityCommand(
            evaluationPeriodId,
            employeeIds,
            eligibilityStatus,
            exclusionReason,
            effectiveFrom,
            effectiveTo,
            activeDaysOverride,
            justification);

        var res = await mediator.Send(cmd, ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess
            ? $"Bulk eligibility override applied to {res.Value} employee(s)."
            : res.Error;
        return RedirectToAction(nameof(Index), new { evaluationPeriodId });
    }
}
