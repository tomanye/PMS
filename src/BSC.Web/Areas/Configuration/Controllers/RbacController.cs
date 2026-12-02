using BSC.Application.Abstractions;
using BSC.Application.Identity;
using BSC.Infrastructure.Security;
using BSC.Shared;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace BSC.Web.Areas.Configuration.Controllers;

[Area("Configuration")]
[BscAccessGuard]
[BscPermission(BscPermissions.RbacRead)]
public sealed class RbacController(
    IMediator mediator,
    IBscReadRepository readRepo) : Controller
{
    public IActionResult Index() => View();

    [HttpGet]
    public async Task<IActionResult> WorkspaceJson(CancellationToken ct = default)
    {
        var workspace = await mediator.Send(new GetRbacWorkspaceQuery(), ct);
        var orgUnits = (await readRepo.GetOrgUnitsAsync(ct))
            .Where(u => u.Status == RecordStatus.Active)
            .OrderBy(u => u.HierarchyLevel)
            .ThenBy(u => u.Code)
            .Select(u => new
            {
                id = u.Id,
                code = u.Code,
                name = u.Name,
                costCenter = u.CostCenter,
                label = $"{u.Code} — {u.Name}"
            })
            .ToList();

        var employees = (await readRepo.GetEmployeesAsync(ct))
            .Where(e => e.Status == RecordStatus.Active)
            .OrderBy(e => e.EmployeeId)
            .Select(e => new
            {
                employeeId = e.EmployeeId,
                fullName = e.FullName,
                email = e.Email,
                orgUnitId = e.OrgUnitId,
                costCenter = e.CostCenter,
                label = $"{e.EmployeeId} — {e.FullName} ({e.Email})"
            })
            .ToList();

        return Json(new
        {
            permissionCatalog = workspace.PermissionCatalog,
            roles = workspace.Roles,
            users = workspace.Users,
            orgUnits,
            employees
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.RbacCreate)]
    public async Task<IActionResult> CreateRoleJson([FromBody] CreateRoleCommand cmd, CancellationToken ct = default)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, id = res.Value, message = $"Role '{cmd.Name}' created with {cmd.Permissions?.Count ?? 0} permission(s)." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.RbacUpdate)]
    public async Task<IActionResult> UpdateRoleJson([FromBody] UpdateRoleCommand cmd, CancellationToken ct = default)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = $"Role '{cmd.Name}' updated and permissions refreshed." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.RbacUpdate)]
    public async Task<IActionResult> SaveRolePermissionsJson([FromBody] SaveRolePermissionsCommand cmd, CancellationToken ct = default)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "Role permissions updated immediately." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.RbacDelete)]
    public async Task<IActionResult> DeleteRoleJson(string roleId, CancellationToken ct = default)
    {
        var res = await mediator.Send(new DeleteRoleCommand(roleId), ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "Role deleted." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.RbacCreate)]
    public async Task<IActionResult> ProvisionUserJson([FromBody] ProvisionUserCommand cmd, CancellationToken ct = default)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, id = res.Value, message = $"User account '{cmd.Email}' provisioned." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.RbacUpdate)]
    public async Task<IActionResult> SaveUserAccessJson([FromBody] SaveUserAccessCommand cmd, CancellationToken ct = default)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "User roles, direct permissions, and security status updated." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.RbacManageSettings)]
    public async Task<IActionResult> ResetPasswordJson([FromBody] ResetUserPasswordCommand cmd, CancellationToken ct = default)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "User password reset and security tokens rotated." })
            : BadRequest(new { ok = false, error = res.Error });
    }
}
