using BSC.Application.Abstractions;
using BSC.Application.Documents;
using BSC.Domain.Scorecard;
using BSC.Infrastructure.Security;
using BSC.Shared;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace BSC.Web.Areas.Configuration.Controllers;

[Area("Configuration")]
[BscAccessGuard]
[BscPermission(BscPermissions.EvidenceRead)]
public sealed class DocumentControlController(IMediator mediator) : Controller
{
    public async Task<IActionResult> Index(string? search = null, int status = 0, CancellationToken ct = default)
    {
        var statusFilter = status > 0 ? (EvidenceDocumentStatus?)status : null;
        var page = await mediator.Send(new SearchEvidenceDocumentsQuery(new ListQueryRequest(search, null, false, 1, 100), null, statusFilter), ct);
        var policies = await mediator.Send(new ListRetentionPoliciesQuery(), ct);
        ViewBag.StatusFilter = status;
        ViewBag.Search = search;
        return View((page.Items, policies));
    }

    [HttpGet]
    public async Task<IActionResult> ListJson(string? search = null, CancellationToken ct = default)
    {
        var page = await mediator.Send(new SearchEvidenceDocumentsQuery(new ListQueryRequest(search, null, false, 1, 200)), ct);
        return Json(page.Items.Select(d => new
        {
            id = d.Id, kpiRecordId = d.KpiPerformanceRecordId, fileName = d.FileName, contentType = d.ContentType,
            sizeBytes = d.FileSizeBytes, version = d.VersionNumber, status = (int)d.DocumentStatus,
            accessLevel = (int)d.AccessLevel, legalHold = d.LegalHold, uploadedBy = d.UploadedBy,
            uploadedAtUtc = d.CreationDateUtc, checksum = d.ChecksumSha256, category = d.DocumentCategory
        }));
    }

    [HttpGet]
    public async Task<IActionResult> VersionsJson(long documentId, CancellationToken ct = default) =>
        Json((await mediator.Send(new GetEvidenceVersionHistoryQuery(documentId), ct)).Select(v => new
        {
            versionNumber = v.VersionNumber, fileName = v.FileName, sizeBytes = v.FileSizeBytes,
            uploadedBy = v.UploadedBy, uploadedAtUtc = v.UploadedAtUtc, changeNote = v.ChangeNote,
            isCurrent = v.IsCurrent, checksum = v.ChecksumSha256
        }));

    [HttpGet]
    public async Task<IActionResult> AccessLogJson(long documentId, CancellationToken ct = default) =>
        Json((await mediator.Send(new GetEvidenceAccessLogQuery(documentId), ct)).Select(l => new
        {
            action = l.Action.ToString(), actorId = l.ActorId, wasAllowed = l.WasAllowed,
            reason = l.Reason, occurredAtUtc = l.OccurredAtUtc
        }));

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.EvidenceUpload)]
    public async Task<IActionResult> UploadJson([FromBody] UploadEvidenceDocumentCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, id = res.Value, message = "Evidence document uploaded and versioned." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.EvidenceManageVersions)]
    public async Task<IActionResult> NewVersionJson([FromBody] PromoteEvidenceVersionCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = $"Version {res.Value} promoted." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.EvidenceManageVersions)]
    public async Task<IActionResult> CheckOutJson(long id, CancellationToken ct)
    {
        var res = await mediator.Send(new CheckOutEvidenceCommand(id), ct);
        return res.IsSuccess ? Ok(new { ok = true, message = "Document checked out to you." })
                             : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.EvidenceManageVersions)]
    public async Task<IActionResult> CheckInJson(long id, CancellationToken ct)
    {
        var res = await mediator.Send(new CheckInEvidenceCommand(id), ct);
        return res.IsSuccess ? Ok(new { ok = true, message = "Document checked in." })
                             : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.EvidenceControl)]
    public async Task<IActionResult> LegalHoldJson([FromBody] ApplyEvidenceLegalHoldCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess ? Ok(new { ok = true, message = cmd.OnHold ? "Legal hold applied." : "Legal hold removed." })
                             : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.EvidenceControl)]
    public async Task<IActionResult> DisposeJson(long id, CancellationToken ct)
    {
        var res = await mediator.Send(new DisposeEvidenceCommand(id), ct);
        return res.IsSuccess ? Ok(new { ok = true, message = "Document marked as disposed." })
                             : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpGet]
    [BscPermission(BscPermissions.EvidenceDownload)]
    public async Task<IActionResult> Download(long id, CancellationToken ct = default)
    {
        var result = await mediator.Send(new DownloadEvidenceCommand(id, HttpContext.Connection.RemoteIpAddress?.ToString()), ct);
        if (!result.Allowed || result.Document is null)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { ok = false, error = result.Reason ?? "Download denied." });
        }
        var path = result.Document.StoragePath;
        if (!System.IO.File.Exists(path))
            return NotFound(new { ok = false, error = "The stored file is no longer present at its registered path." });
        TempData["Success"] = "Download recorded in the evidence access log.";
        return PhysicalFile(path, result.Document.ContentType, result.Document.FileName);
    }

    // --- Compliance: SoD + access reviews ------------------------------------

    [HttpGet]
    public async Task<IActionResult> SoDCheckJson(string permissions, CancellationToken ct = default)
    {
        var held = permissions.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var conflicts = await mediator.Send(new CheckSoDComplianceQuery(held), ct);
        return Json(conflicts);
    }

    [HttpGet]
    public async Task<IActionResult> AccessReviewsJson(string? campaign = null, CancellationToken ct = default) =>
        Json((await mediator.Send(new ListAccessReviewsQuery(campaign), ct)).Select(r => new
        {
            id = r.Id, campaign = r.ReviewCampaign, subjectUserId = r.SubjectUserId, subjectUserName = r.SubjectUserName,
            rolesCsv = r.RolesCsv, decision = r.Decision.ToString(), reviewerUserId = r.ReviewerUserId,
            reviewedAtUtc = r.ReviewedAtUtc, justification = r.Justification
        }));

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.EvidenceAccessReview)]
    public async Task<IActionResult> CreateAccessReviewJson([FromBody] CreateAccessReviewCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, id = res.Value, message = "Access review record created." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.EvidenceAccessReview)]
    public async Task<IActionResult> RecordAccessReviewJson([FromBody] RecordAccessReviewDecisionCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "Access review decision recorded." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.EvidenceControl)]
    public async Task<IActionResult> CreateRetentionPolicyJson([FromBody] CreateRetentionPolicyCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, id = res.Value, message = "Retention policy created." })
            : BadRequest(new { ok = false, error = res.Error });
    }
}
