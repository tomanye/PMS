using BSC.Application.Abstractions;
using BSC.Application.Engagement;
using BSC.Application.Organization;
using BSC.Domain.Governance;
using BSC.Infrastructure.Security;
using BSC.Shared;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace BSC.Web.Areas.Communications.Controllers;

[Area("Communications")]
[BscAccessGuard]
[BscPermission(BscPermissions.NotificationsRead)]
public sealed class EngagementController(IMediator mediator, ICurrentUserContext currentUser) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct = default)
    {
        var prefs = await mediator.Send(new ListMyNotificationPreferencesQuery(), ct);
        var templates = await mediator.Send(new ListNotificationTemplatesQuery(), ct);
        ViewBag.Preferences = prefs;
        ViewBag.Templates = templates;
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.NotificationPrefsUpdate)]
    public async Task<IActionResult> SavePreferenceJson([FromBody] SaveNotificationPreferenceCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess ? Ok(new { ok = true, message = "Notification preference saved." })
                             : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpGet]
    public async Task<IActionResult> MyPreferencesJson(CancellationToken ct = default) =>
        Json((await mediator.Send(new ListMyNotificationPreferencesQuery(), ct)).Select(p => new
        {
            category = p.Category, inApp = p.InAppEnabled, email = p.EmailEnabled,
            sms = p.SmsEnabled, digest = (int)p.DigestFrequency
        }));

    [HttpGet]
    public async Task<IActionResult> TemplatesJson(CancellationToken ct = default) =>
        Json((await mediator.Send(new ListNotificationTemplatesQuery(), ct)).Select(t => new
        {
            id = t.Id, key = t.TemplateKey, language = t.Language, channel = (int)t.Channel,
            subject = t.Subject, body = t.Body, isActive = t.IsActive
        }));

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.NotificationTemplatesManage)]
    public async Task<IActionResult> SaveTemplateJson([FromBody] SaveNotificationTemplateCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, id = res.Value, message = "Notification template saved." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    // --- Discussion threads ---------------------------------------------------

    [HttpGet]
    public async Task<IActionResult> ThreadJson(long threadId, CancellationToken ct = default)
    {
        var thread = await mediator.Send(new GetDiscussionThreadQuery(threadId), ct);
        if (thread is null) return NotFound(new { error = "Discussion thread not found." });
        return Json(new
        {
            id = thread.Id, subjectType = thread.SubjectType, subjectEntityId = thread.SubjectEntityId,
            title = thread.Title, isLocked = thread.IsLocked,
            comments = thread.Comments.Select(c => new
            {
                id = c.Id, author = c.AuthorEmployeeId, body = c.Body,
                mentions = c.MentionsCsv, createdAtUtc = c.CreatedAtUtc, editedAtUtc = c.EditedAtUtc
            })
        });
    }

    [HttpGet]
    public async Task<IActionResult> ThreadForSubjectJson(string subjectType, long subjectEntityId, CancellationToken ct = default)
    {
        var thread = await mediator.Send(new FindDiscussionForSubjectQuery(subjectType, subjectEntityId), ct);
        if (thread is null) return Json(new { exists = false });
        return Json(new { exists = true, id = thread.Id, title = thread.Title, isLocked = thread.IsLocked });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.DiscussionsParticipate)]
    public async Task<IActionResult> StartThreadJson([FromBody] StartDiscussionThreadCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, id = res.Value, message = "Discussion started." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.DiscussionsParticipate)]
    public async Task<IActionResult> CommentJson([FromBody] AddDiscussionCommentCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, id = res.Value, message = "Comment added; @mentions were notified." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.DiscussionsParticipate)]
    public async Task<IActionResult> EditCommentJson([FromBody] EditDiscussionCommentCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess ? Ok(new { ok = true, message = "Comment updated." })
                             : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.DiscussionsParticipate)]
    public async Task<IActionResult> LockThreadJson([FromBody] LockDiscussionThreadCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess ? Ok(new { ok = true, message = cmd.Lock ? "Thread locked." : "Thread unlocked." })
                             : BadRequest(new { ok = false, error = res.Error });
    }
}
