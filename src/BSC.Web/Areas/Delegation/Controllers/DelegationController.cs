using BSC.Application.Delegation;
using BSC.Infrastructure.Security;
using BSC.Shared;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace BSC.Web.Areas.Delegation.Controllers;

public sealed record DelegationItemVm(
    long Id,
    string PrincipalEmployeeId,
    string DelegateEmployeeId,
    string RoleName,
    string CostCenter,
    DateTime StartUtc,
    DateTime EndUtc,
    string? Reason,
    bool IsRevoked,
    bool IsCurrentlyActive);

[Area("Delegation")]
[BscAccessGuard]
[BscPermission(BscPermissions.DelegationRead)]
public sealed class DelegationController(
    IMediator mediator,
    IDelegationRepository repo) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var items = (await repo.ListAllAsync(ct))
            .Select(d => new DelegationItemVm(
                d.Id,
                d.PrincipalEmployeeId,
                d.DelegateEmployeeId,
                d.RoleName,
                d.CostCenter,
                d.StartUtc,
                d.EndUtc,
                d.Reason,
                d.IsRevoked,
                d.IsActiveAt(now)))
            .ToList();
        return View(items);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.DelegationCreate)]
    public async Task<IActionResult> Assign(AssignActingDelegationCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess ? "Acting delegation window granted." : res.Error;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.DelegationDelete)]
    public async Task<IActionResult> Revoke(long delegationId, CancellationToken ct)
    {
        var res = await mediator.Send(new RevokeActingDelegationCommand(delegationId), ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess ? "Acting delegation revoked." : res.Error;
        return RedirectToAction(nameof(Index));
    }
}
