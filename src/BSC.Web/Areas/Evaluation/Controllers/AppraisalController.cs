using BSC.Application.Abstractions;
using BSC.Application.Evaluation;
using BSC.Domain.Evaluation;
using BSC.Infrastructure.Security;
using BSC.Shared;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace BSC.Web.Areas.Evaluation.Controllers;

public sealed record AppraisalItemVm(
    long Id,
    string EmployeeId,
    long OrgUnitId,
    string CostCenter,
    long ReportingPeriodId,
    decimal KpiCompositePercent,
    decimal CompetencyScoreOutOf5,
    decimal FinalScoreOutOf5,
    PerformanceBucket207010 Bucket207010,
    EvaluationWorkflowStatus WorkflowStatus,
    bool IsLockedApproved);

public sealed record AppraisalIndexVm(IReadOnlyList<AppraisalItemVm> Evaluations);

[Area("Evaluation")]
[BscAccessGuard]
[BscPermission(BscPermissions.AppraisalsRead)]
public sealed class AppraisalController(
    IMediator mediator,
    IBscReadRepository readRepo,
    ICurrentUserContext currentUser) : Controller
{
    public async Task<IActionResult> Index(long? reportingPeriodId = null, CancellationToken ct = default)
    {
        var units = (await readRepo.GetOrgUnitsAsync(ct)).ToDictionary(u => u.Id);
        ViewBag.OrgUnits = units.Values.ToList();
        ViewBag.Periods = await readRepo.GetReportingPeriodsAsync(ct);

        var evals = await readRepo.GetEvaluationsAsync(
            currentUser.HasUnrestrictedEnterpriseScope ? null : currentUser.EmployeeId.Value,
            reportingPeriodId,
            ct);
        var vms = evals.Select(e => new AppraisalItemVm(
            e.Id, e.EmployeeId, e.OrgUnitId,
            units.GetValueOrDefault(e.OrgUnitId)?.CostCenter ?? "CORP01",
            e.ReportingPeriodId, e.KpiCompositePercent, e.CompetencyScoreOutOf5,
            e.FinalScoreOutOf5, e.Bucket207010, e.WorkflowStatus, e.IsLockedApproved)).ToList();

        return View(new AppraisalIndexVm(vms));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.AppraisalsCreate)]
    public async Task<IActionResult> Evaluate(EvaluateEmployeeKpisCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess ? "Employee appraisal evaluated." : res.Error;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.AppraisalsApprove)]
    public async Task<IActionResult> ApproveSecondLine(ApproveEvaluationSecondLineCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess ? "Evaluation second-line approved and locked." : res.Error;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.AppraisalsReject)]
    public async Task<IActionResult> RevertByHr(RevertEvaluationCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess ? "Evaluation reverted by Corporate HR." : res.Error;
        return RedirectToAction(nameof(Index));
    }
}
