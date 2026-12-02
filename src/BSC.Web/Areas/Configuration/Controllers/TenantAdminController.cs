using BSC.Application.Abstractions;
using BSC.Application.Experience;
using BSC.Domain.ContinuousReview;
using BSC.Application.Platform;
using BSC.Infrastructure.Security;
using BSC.Shared;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace BSC.Web.Areas.Configuration.Controllers;

/// <summary>Tenant administration (multi-tenancy) + competency framework endpoints.</summary>
[Area("Configuration")]
[BscAccessGuard]
public sealed class TenantAdminController(IMediator mediator) : Controller
{
    [BscPermission(BscPermissions.PlatformTenantsManage)]
    public async Task<IActionResult> Tenants(CancellationToken ct = default)
    {
        var tenants = await mediator.Send(new ListTenantsQuery(true), ct);
        return View(tenants);
    }

    [HttpGet]
    [BscPermission(BscPermissions.PlatformTenantsManage)]
    public async Task<IActionResult> TenantsJson(CancellationToken ct = default) =>
        Json((await mediator.Send(new ListTenantsQuery(true), ct)).Select(t => new
        {
            id = t.Id, code = t.TenantCode, name = t.Name, nameAm = t.NameAm,
            contact = t.PrimaryContactEmail, hostDomain = t.HostDomain,
            defaultLanguage = t.DefaultLanguage, fiscalYear = t.DefaultFiscalYearLabel,
            isDefault = t.IsDefault, isActive = t.Status == global::BSC.Shared.RecordStatus.Active
        }));

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.PlatformTenantsManage)]
    public async Task<IActionResult> SaveTenantJson([FromBody] CreateTenantCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, id = res.Value, message = $"Tenant '{cmd.Name}' registered." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.PlatformTenantsManage)]
    public async Task<IActionResult> UpdateTenantJson([FromBody] UpdateTenantCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess ? Ok(new { ok = true, message = "Tenant updated." })
                             : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.PlatformTenantsManage)]
    public async Task<IActionResult> ArchiveTenantJson(long id, CancellationToken ct)
    {
        var res = await mediator.Send(new ArchiveTenantCommand(id), ct);
        return res.IsSuccess ? Ok(new { ok = true, message = "Tenant archived." })
                             : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.PlatformTenantsManage)]
    public async Task<IActionResult> RestoreTenantJson(long id, CancellationToken ct)
    {
        var res = await mediator.Send(new RestoreTenantCommand(id), ct);
        return res.IsSuccess ? Ok(new { ok = true, message = "Tenant restored." })
                             : BadRequest(new { ok = false, error = res.Error });
    }

    // --- Competency framework ---------------------------------------------------

    [HttpGet]
    [BscPermission(BscPermissions.CompetenciesRead)]
    public async Task<IActionResult> CompetencyLevelsJson(long competencyId, CancellationToken ct = default) =>
        Json((await mediator.Send(new ListCompetencyLevelsQuery(competencyId), ct)).Select(l => new
        {
            id = l.Id, levelNumber = l.LevelNumber, name = l.LevelName, descriptor = l.Descriptor
        }));

    [HttpGet]
    [BscPermission(BscPermissions.CompetenciesRead)]
    public async Task<IActionResult> RoleProfilesJson(string? roleName = null, CancellationToken ct = default) =>
        Json((await mediator.Send(new ListRoleCompetencyProfilesQuery(roleName), ct)).Select(p => new
        {
            id = p.Id, roleName = p.RoleName, competencyId = p.CompetencyCatalogItemId,
            requiredLevel = p.RequiredLevel, isCritical = p.IsCritical
        }));

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.CompetenciesManage)]
    public async Task<IActionResult> DefineCompetencyLevelJson([FromBody] DefineCompetencyLevelCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess ? Ok(new { ok = true, id = res.Value, message = "Proficiency level defined." })
                             : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.CompetenciesManage)]
    public async Task<IActionResult> SetRoleRequirementJson([FromBody] SetRoleCompetencyRequirementCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess ? Ok(new { ok = true, id = res.Value, message = "Role competency requirement saved." })
                             : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpGet]
    [BscPermission(BscPermissions.CompetenciesRead)]
    public async Task<IActionResult> GapAnalysisJson(string? employeeId, string? roleName, long reportingPeriodId, CancellationToken ct = default)
    {
        try
        {
            var report = await mediator.Send(new GetCompetencyGapQuery(employeeId, roleName, reportingPeriodId), ct);
            return Json(report);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { ok = false, error = ex.Message });
        }
    }

    [HttpGet]
    [BscPermission(BscPermissions.CompetenciesRead)]
    public async Task<IActionResult> TeamGapsJson(long orgUnitId, long reportingPeriodId, CancellationToken ct = default) =>
        Json(await mediator.Send(new GetTeamCompetencyGapsQuery(orgUnitId, reportingPeriodId), ct));
}
