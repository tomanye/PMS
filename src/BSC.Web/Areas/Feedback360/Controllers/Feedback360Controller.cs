using BSC.Application.Feedback360;
using BSC.Domain.Evaluation;
using BSC.Infrastructure.Security;
using BSC.Shared;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace BSC.Web.Areas.Feedback360.Controllers;

[Area("Feedback360")]
[BscAccessGuard]
[BscPermission(BscPermissions.Feedback360Read)]
public sealed class Feedback360Controller(IMediator mediator) : Controller
{
    public IActionResult Index() => View();

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.Feedback360Create)]
    public async Task<IActionResult> CreateCycle(Create360CycleCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess ? $"360 feedback cycle #{res.Value} launched." : res.Error;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.Feedback360Create)]
    public async Task<IActionResult> LaunchCycle(
        string name,
        string subjectEmployeeId,
        string fiscalYearLabel,
        DateTime opensAtUtc,
        DateTime closesAtUtc,
        bool isAnonymous,
        string? supervisorEmail,
        string? peerEmail,
        string? subordinateEmail,
        string? selfEmail,
        CancellationToken ct)
    {
        var invites = new List<(string? RaterEmployeeId, string RaterEmail, RaterCategory Category)>();
        if (!string.IsNullOrWhiteSpace(supervisorEmail)) invites.Add((null, supervisorEmail, RaterCategory.Supervisor));
        if (!string.IsNullOrWhiteSpace(peerEmail)) invites.Add((null, peerEmail, RaterCategory.Peer));
        if (!string.IsNullOrWhiteSpace(subordinateEmail)) invites.Add((null, subordinateEmail, RaterCategory.Subordinate));
        if (!string.IsNullOrWhiteSpace(selfEmail)) invites.Add((subjectEmployeeId, selfEmail, RaterCategory.Self));

        var cmd = new Create360CycleCommand(name, subjectEmployeeId, fiscalYearLabel, opensAtUtc, closesAtUtc, isAnonymous, invites);
        var res = await mediator.Send(cmd, ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess ? $"360 feedback cycle #{res.Value} launched with {invites.Count} invitations." : res.Error;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.Feedback360Update)]
    public async Task<IActionResult> SubmitResponse(Submit360ResponseCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess ? "Confidential 360 feedback recorded." : res.Error;
        return RedirectToAction(nameof(Index));
    }
}
