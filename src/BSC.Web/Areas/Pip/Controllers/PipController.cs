using BSC.Application.Abstractions;
using BSC.Application.Pip;
using BSC.Domain.Pip;
using BSC.Infrastructure.Security;
using BSC.Shared;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace BSC.Web.Areas.Pip.Controllers;

public sealed record PipPlanVm(
    long Id,
    string EmployeeId,
    string SupervisorId,
    string DeficiencySummary,
    string CoachingObjective,
    DateTime AcknowledgementDeadlineUtc,
    bool EmployeeApproved,
    bool IsSlaBreached,
    PipWorkflowStatus WorkflowStatus);

public sealed record PipIndexVm(IReadOnlyList<PipPlanVm> Plans);

[Area("Pip")]
[BscAccessGuard]
[BscPermission(BscPermissions.PipRead)]
public sealed class PipController(
    IMediator mediator,
    IPipRepository repo,
    IBscReadRepository readRepo,
    ICurrentUserContext currentUser) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        ViewBag.OrgUnits = await readRepo.GetOrgUnitsAsync(ct);
        var now = DateTime.UtcNow;
        var plans = await repo.ListByEmployeeAsync(
            currentUser.HasUnrestrictedEnterpriseScope ? null : currentUser.EmployeeId.Value, ct);
        var vms = plans.Select(p => new PipPlanVm(
            p.Id, p.EmployeeId, p.SupervisorId, p.DeficiencySummary, p.CoachingObjective,
            p.AcknowledgementDeadlineUtc, p.EmployeeApproved, p.IsSlaBreached(now), p.WorkflowStatus)).ToList();
        return View(new PipIndexVm(vms));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.PipCreate)]
    public async Task<IActionResult> Create(CreatePipCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess ? "PIP created with 4-day acknowledgement SLA." : res.Error;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.PipUpdate)]
    public async Task<IActionResult> Acknowledge(long pipId, CancellationToken ct)
    {
        var res = await mediator.Send(new ApprovePipByEmployeeCommand(pipId), ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess ? "PIP acknowledged by employee." : res.Error;
        return RedirectToAction(nameof(Index));
    }
}
