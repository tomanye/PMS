using BSC.Application.Abstractions;
using BSC.Application.Cascading;
using BSC.Application.Scorecard;
using BSC.Infrastructure.Security;
using BSC.Shared;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace BSC.Web.Areas.BSC.Controllers;

[Area("BSC")]
[BscAccessGuard]
[BscPermission(BscPermissions.StrategyMapsRead)]
public sealed class StrategyMapsController(IMediator mediator, IBscReadRepository readRepo) : Controller
{
    public async Task<IActionResult> Index(
        string? search = null,
        string? sortBy = null,
        bool sortDescending = false,
        int page = 1,
        bool includeArchived = false,
        long? orgUnitId = null,
        CancellationToken ct = default)
    {
        ViewBag.OrgUnits = await readRepo.GetOrgUnitsAsync(ct);
        ViewBag.Search = search;
        ViewBag.SortBy = sortBy;
        ViewBag.SortDescending = sortDescending;
        ViewBag.IncludeArchived = includeArchived;

        var result = await mediator.Send(
            new SearchStrategyMapsQuery(new ListQueryRequest(search, sortBy, sortDescending, page, 15, includeArchived), orgUnitId),
            ct);
        return View(result);
    }

    public async Task<IActionResult> Designer(long? id = null, CancellationToken ct = default)
    {
        ViewBag.OrgUnits = await readRepo.GetOrgUnitsAsync(ct);
        var maps = await mediator.Send(new SearchStrategyMapsQuery(new ListQueryRequest(PageSize: 50)), ct);
        ViewBag.AllMaps = maps.Items;

        var targetId = id ?? maps.Items.FirstOrDefault()?.Id ?? 0;
        if (targetId <= 0)
        {
            ViewBag.Workspace = null;
            ViewBag.PerspectiveWeights = Array.Empty<PerspectiveWeightDto>();
            ViewBag.GapReport = null;
            return View((StrategyMapDesignerDto?)null);
        }

        var designer = await mediator.Send(new GetStrategyMapDesignerQuery(targetId), ct);
        ViewBag.Workspace = await mediator.Send(new GetDesignerWorkspaceQuery(targetId), ct);
        ViewBag.PerspectiveWeights = await mediator.Send(new GetPerspectiveWeightsQuery(targetId), ct);
        ViewBag.GapReport = await mediator.Send(new GetStrategicGapAnalysisQuery(targetId), ct);
        return View(designer);
    }

    [HttpGet]
    public async Task<IActionResult> DesignerWorkspaceData(long strategyMapId, CancellationToken ct = default)
    {
        var workspace = await mediator.Send(new GetDesignerWorkspaceQuery(strategyMapId), ct);
        if (workspace is null) return NotFound();
        return Json(workspace);
    }

    [HttpGet]
    public async Task<IActionResult> TraceUpwardKpi(long kpiId, CancellationToken ct = default)
    {
        var trace = await mediator.Send(new TraceUpwardKpiQuery(kpiId), ct);
        return trace is null ? NotFound() : Json(trace);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.StrategyMapsUpdate)]
    public async Task<IActionResult> MoveObjectiveTier([FromBody] MoveObjectiveTierCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return Json(new { isSuccess = res.IsSuccess, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.StrategyMapsUpdate)]
    public async Task<IActionResult> AssignKpiToObjective([FromBody] AssignKpiToObjectiveCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return Json(new { isSuccess = res.IsSuccess, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.StrategyMapsUpdate)]
    public async Task<IActionResult> AssignInitiativeToObjective([FromBody] AssignInitiativeToObjectiveCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return Json(new { isSuccess = res.IsSuccess, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.StrategyMapsDelete)]
    public async Task<IActionResult> DeleteCascadeLink([FromBody] DeleteOrArchiveCascadeLinkCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return Json(new { isSuccess = res.IsSuccess, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.StrategyMapsUpdate)]
    public async Task<IActionResult> UpdatePerspectiveWeights(UpdatePerspectiveWeightsCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess
            ? "Four BSC perspective governance weights updated (100% balanced)."
            : res.Error;
        return RedirectToAction(nameof(Designer), new { id = cmd.StrategyMapId });
    }

    public async Task<IActionResult> Detail(long id, CancellationToken ct = default)
    {
        var designer = await mediator.Send(new GetStrategyMapDesignerQuery(id), ct);
        if (designer is null)
        {
            TempData["Error"] = "Strategy Map not found.";
            return RedirectToAction(nameof(Index));
        }
        return View(designer);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.StrategyMapsCreate)]
    public async Task<IActionResult> Create(CreateStrategyMapCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess
            ? $"Strategy Map created (#{res.Value})."
            : res.Error;
        return res.IsSuccess
            ? RedirectToAction(nameof(Designer), new { id = res.Value })
            : RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.StrategyMapsUpdate)]
    public async Task<IActionResult> Update(UpdateStrategyMapCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess ? "Strategy Map updated." : res.Error;
        return RedirectToAction(nameof(Detail), new { id = cmd.Id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.StrategyMapsDelete)]
    public async Task<IActionResult> Archive(long id, CancellationToken ct)
    {
        var res = await mediator.Send(new ArchiveStrategyMapCommand(id), ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess ? "Strategy Map archived." : res.Error;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.StrategyMapsUpdate)]
    public async Task<IActionResult> AddCauseLink(AddCauseEffectLinkCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess
            ? "Cause-and-effect hypothesis link added to Strategy Map."
            : res.Error;
        return RedirectToAction(nameof(Designer), new { id = cmd.StrategyMapId });
    }

    // --- DevExpress 26.1 JSON CRUD Endpoints ---
    [HttpGet]
    public async Task<IActionResult> ListJson(string? search = null, long? orgUnitId = null, bool includeArchived = false, CancellationToken ct = default)
    {
        var result = await mediator.Send(new SearchStrategyMapsQuery(new ListQueryRequest(search, null, false, 1, 200, includeArchived), orgUnitId), ct);
        return Json(result.Items);
    }

    [HttpGet]
    public async Task<IActionResult> GetJson(long id, CancellationToken ct = default)
    {
        var dto = await mediator.Send(new GetStrategyMapEditQuery(id), ct);
        return dto is null ? NotFound(new { error = "Strategy Map not found." }) : Json(dto);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.StrategyMapsCreate)]
    public async Task<IActionResult> CreateJson([FromBody] CreateStrategyMapCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, id = res.Value, message = $"Strategy Map '{cmd.MapCode}' created." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.StrategyMapsUpdate)]
    public async Task<IActionResult> UpdateJson([FromBody] UpdateStrategyMapFullCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "Strategy Map updated successfully." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.StrategyMapsDelete)]
    public async Task<IActionResult> ArchiveJson(long id, CancellationToken ct)
    {
        var res = await mediator.Send(new ArchiveStrategyMapCommand(id), ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "Strategy Map archived." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.StrategyMapsDelete)]
    public async Task<IActionResult> RestoreJson(long id, CancellationToken ct)
    {
        var res = await mediator.Send(new RestoreStrategyMapCommand(id), ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "Strategy Map restored to active status." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.StrategyMapsDelete)]
    public async Task<IActionResult> DeleteJson(long id, CancellationToken ct)
    {
        var res = await mediator.Send(new DeleteStrategyMapCommand(id), ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "Strategy Map permanently deleted." })
            : BadRequest(new { ok = false, error = res.Error });
    }
}
