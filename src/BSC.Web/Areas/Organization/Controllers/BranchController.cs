using BSC.Application.Abstractions;
using BSC.Application.Organization;
using BSC.Domain.Organization;
using BSC.Infrastructure.Security;
using BSC.Shared;
using BSC.Application.Abstractions;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace BSC.Web.Areas.Organization.Controllers;

public sealed record BranchRegionVm(long Id, string Code, string Name, string? NameAm, string? CoordinatorEmployeeId, string? Notes);
public sealed record BranchZoneVm(long Id, long RegionId, string RegionName, string Code, string Name, string? NameAm, string? ZoneManagerEmployeeId);
public sealed record BranchWorkspaceVm(IReadOnlyList<BranchRegionVm> Regions, IReadOnlyList<BranchZoneVm> Zones, IReadOnlyList<BranchListItemDto> Branches);

[Area("Organization")]
[BscAccessGuard]
[BscPermission(BscPermissions.BranchesRead)]
public sealed class BranchController(IMediator mediator, IBscReadRepository readRepo) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct = default)
    {
        var regions = await mediator.Send(new ListRegionsQuery(), ct);
        var zones = await mediator.Send(new ListZonesQuery(null), ct);
        var branches = await mediator.Send(
            new GetBranchListQuery(new ListQueryRequest(PageSize: 200), null, null, null), ct);

        var regionById = regions.ToDictionary(r => r.Id);
        var vms = zones.Select(z => new BranchZoneVm(z.Id, z.RegionId,
            regionById.TryGetValue(z.RegionId, out var r) ? r.Name : $"Region {z.RegionId}",
            z.Code, z.Name, z.NameAm, z.ZoneManagerEmployeeId)).ToList();

        return View(new BranchWorkspaceVm(
            regions.Select(r => new BranchRegionVm(r.Id, r.Code, r.Name, r.NameAm, r.CoordinatorEmployeeId, r.Notes)).ToList(),
            vms, branches.Items));
    }

    public async Task<IActionResult> Rankings(long reportingPeriodId, CancellationToken ct = default)
    {
        var periods = (await readRepo.GetReportingPeriodsAsync(ct))
            .Select(p => new { p.Id, p.Code, p.FiscalYearLabel })
            .ToList();
        if (reportingPeriodId <= 0 && periods.Count > 0) reportingPeriodId = periods[0].Id;
        var report = reportingPeriodId > 0
            ? await mediator.Send(new GetBranchRankingQuery(reportingPeriodId), ct)
            : null;
        ViewBag.Periods = periods;
        ViewBag.ReportingPeriodId = reportingPeriodId;
        return View(report);
    }

    // --- Regions -------------------------------------------------------------

    [HttpGet]
    public async Task<IActionResult> RegionsJson(CancellationToken ct = default) =>
        Json((await mediator.Send(new ListRegionsQuery(), ct)).Select(r => new
        {
            id = r.Id, code = r.Code, name = r.Name, nameAm = r.NameAm,
            coordinatorEmployeeId = r.CoordinatorEmployeeId, notes = r.Notes
        }));

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.BranchesCreate)]
    public async Task<IActionResult> CreateRegionJson([FromBody] CreateRegionCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, id = res.Value, message = $"Region '{cmd.Name}' created." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.BranchesUpdate)]
    public async Task<IActionResult> UpdateRegionJson([FromBody] UpdateRegionCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "Region updated." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.BranchesDelete)]
    public async Task<IActionResult> ArchiveRegionJson(long id, CancellationToken ct)
    {
        var res = await mediator.Send(new ArchiveRegionCommand(id), ct);
        return res.IsSuccess ? Ok(new { ok = true, message = "Region archived." })
                             : BadRequest(new { ok = false, error = res.Error });
    }

    // --- Zones ---------------------------------------------------------------

    [HttpGet]
    public async Task<IActionResult> ZonesJson(long? regionId = null, CancellationToken ct = default)
    {
        var zones = await mediator.Send(new ListZonesQuery(regionId), ct);
        var regions = await mediator.Send(new ListRegionsQuery(), ct);
        var regionById = regions.ToDictionary(r => r.Id);
        return Json(zones.Select(z => new
        {
            id = z.Id, regionId = z.RegionId,
            regionName = regionById.TryGetValue(z.RegionId, out var r) ? r.Name : $"Region {z.RegionId}",
            code = z.Code, name = z.Name, nameAm = z.NameAm, zoneManagerEmployeeId = z.ZoneManagerEmployeeId
        }));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.BranchesCreate)]
    public async Task<IActionResult> CreateZoneJson([FromBody] CreateZoneCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, id = res.Value, message = $"Zone '{cmd.Name}' created." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.BranchesUpdate)]
    public async Task<IActionResult> UpdateZoneJson([FromBody] UpdateZoneCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "Zone updated." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    // --- Branches ------------------------------------------------------------

    [HttpGet]
    public async Task<IActionResult> ListJson(string? search = null, long? regionId = null, long? zoneId = null, int status = 0, CancellationToken ct = default)
    {
        var statusFilter = status > 0 ? (BranchStatus?)status : null;
        var page = await mediator.Send(new GetBranchListQuery(new ListQueryRequest(search, null, false, 1, 250), regionId, zoneId, statusFilter), ct);
        return Json(page.Items);
    }

    [HttpGet]
    public async Task<IActionResult> GetJson(long id, CancellationToken ct = default)
    {
        var branch = await mediator.Send(new GetBranchDetailQuery(id), ct);
        return branch is null
            ? NotFound(new { error = "Branch not found." })
            : Json(new
            {
                id = branch.Id, branchCode = branch.BranchCode, name = branch.Name, nameAm = branch.NameAm,
                zoneId = branch.ZoneId, orgUnitId = branch.OrgUnitId, operationalType = (int)branch.OperationalType,
                branchStatus = (int)branch.BranchStatus, city = branch.City, physicalAddress = branch.PhysicalAddress,
                latitude = branch.Latitude, longitude = branch.Longitude, openingDate = branch.OpeningDate,
                contactPhone = branch.ContactPhone, contactEmail = branch.ContactEmail, notes = branch.Notes,
                branchManagerEmployeeId = branch.BranchManagerEmployeeId,
                functionalManagerEmployeeId = branch.FunctionalManagerEmployeeId
            });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.BranchesCreate)]
    public async Task<IActionResult> CreateJson([FromBody] CreateBranchCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, id = res.Value, message = $"Branch '{cmd.BranchCode}' registered." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.BranchesUpdate)]
    public async Task<IActionResult> UpdateJson([FromBody] UpdateBranchCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "Branch updated." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.BranchesUpdate)]
    public async Task<IActionResult> AssignManagementJson([FromBody] AssignBranchManagementCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "Branch management assignments updated." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.BranchesUpdate)]
    public async Task<IActionResult> ChangeStatusJson([FromBody] ChangeBranchStatusCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = $"Branch status set to {cmd.NewStatus}." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.BranchesDelete)]
    public async Task<IActionResult> ArchiveJson(long id, CancellationToken ct)
    {
        var res = await mediator.Send(new ArchiveBranchCommand(id), ct);
        return res.IsSuccess ? Ok(new { ok = true, message = "Branch archived." })
                             : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.BranchesUpdate)]
    public async Task<IActionResult> RestoreJson(long id, CancellationToken ct)
    {
        var res = await mediator.Send(new RestoreBranchCommand(id), ct);
        return res.IsSuccess ? Ok(new { ok = true, message = "Branch restored." })
                             : BadRequest(new { ok = false, error = res.Error });
    }

    // --- Bulk target assignment ----------------------------------------------

    public IActionResult BulkTargets() => View();

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.BranchesBulkTargets)]
    public async Task<IActionResult> BulkTargetsJson([FromBody] BulkAssignBranchTargetsCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new
            {
                ok = true,
                message = $"Bulk assignment complete: {res.Value!.BranchesMatched} branch(es), {res.Value!.KpiDefinitionsMatched} KPI definition(s), {res.Value!.TargetsCreated} target(s) created, {res.Value!.TargetsUpdated} updated.",
                data = res.Value
            })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.BranchesBulkTargets)]
    public async Task<IActionResult> RolloutKpiTemplateJson([FromBody] CreateBranchKpiFromTemplateCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = $"Template rollout complete: {res.Value!.BranchesMatched} branch(es) matched, {res.Value!.TargetsCreated} branch KPI(s) created." })
            : BadRequest(new { ok = false, error = res.Error });
    }
}
