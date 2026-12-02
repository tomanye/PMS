using BSC.Application.Abstractions;
using BSC.Application.Governance;
using BSC.Domain.Governance;
using BSC.Infrastructure.Security;
using BSC.Shared;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace BSC.Web.Areas.Configuration.Controllers;

public sealed record ApprovalWorkspaceVm(
    IReadOnlyList<ApprovalRequestListItemDto> Inbox,
    IReadOnlyList<ApprovalMatrixRule> MatrixRules);

[Area("Configuration")]
[BscAccessGuard]
[BscPermission(BscPermissions.ApprovalsRead)]
public sealed class ApprovalController(IMediator mediator, ICurrentUserContext currentUser) : Controller
{
    public async Task<IActionResult> Index(string? status = null, CancellationToken ct = default)
    {
        var statusFilter = Enum.TryParse<ApprovalRequestStatus>(status, out var parsed) ? parsed : (ApprovalRequestStatus?)null;
        var inbox = await mediator.Send(new SearchApprovalRequestsQuery(new ListQueryRequest(PageSize: 50), statusFilter,
            currentUser.IsAuthenticated ? currentUser.EmployeeId.Value : null), ct);
        var rules = await mediator.Send(new ListApprovalMatrixRulesQuery(true), ct);
        ViewBag.StatusFilter = status;
        return View(new ApprovalWorkspaceVm(inbox.Items, rules));
    }

    public async Task<IActionResult> Detail(long id, CancellationToken ct = default)
    {
        var detail = await mediator.Send(new GetApprovalRequestDetailQuery(id), ct);
        return detail is null ? NotFound() : View(detail);
    }

    [HttpGet]
    public async Task<IActionResult> ListJson(string? search = null, int status = 0, CancellationToken ct = default)
    {
        var statusFilter = status > 0 ? (ApprovalRequestStatus?)status : null;
        var page = await mediator.Send(new SearchApprovalRequestsQuery(new ListQueryRequest(search, null, false, 1, 200), statusFilter,
            currentUser.IsAuthenticated ? currentUser.EmployeeId.Value : null), ct);
        return Json(page.Items);
    }

    [HttpGet]
    public async Task<IActionResult> MatrixJson(CancellationToken ct = default) =>
        Json((await mediator.Send(new ListApprovalMatrixRulesQuery(true), ct)).Select(r => new
        {
            id = r.Id, ruleName = r.RuleName, priority = r.Priority,
            subjectType = r.SubjectType.HasValue ? (int)r.SubjectType.Value : (int?)null,
            hierarchyLevel = r.HierarchyLevel.HasValue ? (int)r.HierarchyLevel.Value : (int?)null,
            perspective = r.Perspective.HasValue ? (int)r.Perspective.Value : (int?)null,
            minRiskSeverity = r.MinRiskSeverity.HasValue ? (int)r.MinRiskSeverity.Value : (int?)null,
            minWeightPercent = r.MinWeightPercent,
            approvalLevels = r.ApprovalLevels, routingMode = (int)r.RoutingMode,
            approverRoleCsv = r.ApproverRoleCsv, slaHoursPerLevel = r.SlaHoursPerLevel,
            escalationRoleName = r.EscalationRoleName, requireSignature = r.RequireSignatureOnFinalLevel,
            isActive = r.IsActive
        }));

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.ApprovalsConfigure)]
    public async Task<IActionResult> SaveMatrixRuleJson([FromBody] ConfigureApprovalMatrixRuleCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, id = res.Value, message = "Approval matrix rule saved." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.ApprovalsConfigure)]
    public async Task<IActionResult> UpdateMatrixRuleJson([FromBody] UpdateApprovalMatrixRuleCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "Approval matrix rule updated." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.ApprovalsConfigure)]
    public async Task<IActionResult> DeleteMatrixRuleJson(long id, CancellationToken ct)
    {
        var res = await mediator.Send(new DeleteApprovalMatrixRuleCommand(id), ct);
        return res.IsSuccess ? Ok(new { ok = true, message = "Rule deleted." })
                             : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.ApprovalsSubmit)]
    public async Task<IActionResult> SubmitJson([FromBody] SubmitForApprovalCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, id = res.Value, message = $"Approval request #{res.Value} submitted." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.ApprovalsAct)]
    public async Task<IActionResult> ActionJson([FromBody] ActionApprovalTaskCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = cmd.Approved ? "Approval recorded." : "Rejection recorded." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.ApprovalsDelegate)]
    public async Task<IActionResult> DelegateJson([FromBody] DelegateApprovalTaskCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "Task delegated." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.ApprovalsCancel)]
    public async Task<IActionResult> CancelJson([FromBody] CancelApprovalRequestCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "Approval request cancelled." })
            : BadRequest(new { ok = false, error = res.Error });
    }
}
