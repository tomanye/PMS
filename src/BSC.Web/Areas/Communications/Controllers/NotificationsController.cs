using BSC.Application.Abstractions;
using BSC.Application.Communications;
using BSC.Infrastructure.Security;
using BSC.Shared;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace BSC.Web.Areas.Communications.Controllers;

public sealed record NotificationVm(long Id, string Category, string Title, string Message, bool IsRead, DateTime CreatedAtUtc);

[Area("Communications")]
[BscAccessGuard]
[BscPermission(BscPermissions.NotificationsRead)]
public sealed class NotificationsController(
    IMediator mediator,
    ICommunicationsRepository repo,
    ICurrentUserContext currentUser) : Controller
{
    public async Task<IActionResult> Index(bool unreadOnly = false, CancellationToken ct = default)
    {
        ViewBag.UnreadOnly = unreadOnly;
        var raw = await repo.ListForEmployeeAsync(currentUser.EmployeeId.Value, ct);
        var vms = raw
            .Where(n => !unreadOnly || !n.IsRead)
            .Select(n => new NotificationVm(n.Id, n.Category, n.Title, n.Message, n.IsRead, n.CreatedAtUtc))
            .ToList();
        return View(vms);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.NotificationsUpdate)]
    public async Task<IActionResult> MarkRead(long notificationId, CancellationToken ct)
    {
        await mediator.Send(new MarkNotificationReadCommand(notificationId), ct);
        return RedirectToAction(nameof(Index));
    }
}
