using BSC.Application.Abstractions;
using BSC.Application.Scorecard;
using BSC.Infrastructure.Security;
using BSC.Shared;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace BSC.Web.Areas.BSC.Controllers;

public sealed record ObjectiveReviewInput(long Id, string? Comments = null);

[Area("BSC")]
[BscAccessGuard]
[BscPermission(BscPermissions.ObjectivesRead)]
public sealed class ObjectivesController(IMediator mediator, IBscReadRepository readRepo, IOrgScopeAccessService orgScope) : Controller
{
    public async Task<IActionResult> Index(
        string? search = null,
        string? sortBy = null,
        bool sortDescending = false,
        int page = 1,
        bool includeArchived = false,
        long? orgUnitId = null,
        PerspectiveKind? perspective = null,
        long? strategyMapId = null,
        CancellationToken ct = default)
    {
        var allowedOrgIds = await orgScope.GetAccessibleOrgUnitIdsAsync(ct);
        var allUnits = await readRepo.GetOrgUnitsAsync(ct);
        ViewBag.OrgUnits = allowedOrgIds is null ? allUnits : allUnits.Where(u => allowedOrgIds.Contains(u.Id)).ToList();
        ViewBag.Maps = (await mediator.Send(new SearchStrategyMapsQuery(new ListQueryRequest(PageSize: 50)), ct)).Items;
        ViewBag.Employees = await readRepo.GetEmployeesAsync(ct);
        ViewBag.Search = search;
        ViewBag.SelectedPerspective = perspective;
        ViewBag.SelectedOrgUnitId = orgUnitId;
        ViewBag.IncludeArchived = includeArchived;

        var result = await mediator.Send(
            new SearchObjectivesQuery(new ListQueryRequest(search, sortBy, sortDescending, page, 20, includeArchived), orgUnitId, perspective, strategyMapId),
            ct);
        return View(result);
    }

    public async Task<IActionResult> Detail(long id, CancellationToken ct = default)
    {
        var detail = await mediator.Send(new GetObjectiveDetailQuery(id), ct);
        if (detail is null)
        {
            TempData["Error"] = "Strategic objective not found.";
            return RedirectToAction(nameof(Index));
        }
        return View(detail);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.ObjectivesCreate)]
    public async Task<IActionResult> Create(CreateObjectiveCommand cmd, long? returnDesignerMapId = null, CancellationToken ct = default)
    {
        var res = await mediator.Send(cmd, ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess
            ? $"Strategic objective created (#{res.Value})."
            : res.Error;

        if (returnDesignerMapId.HasValue)
            return RedirectToAction("Designer", "StrategyMaps", new { id = returnDesignerMapId.Value });
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.ObjectivesUpdate)]
    public async Task<IActionResult> Update(UpdateObjectiveCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess ? "Objective updated." : res.Error;
        return RedirectToAction(nameof(Detail), new { id = cmd.Id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.ObjectivesDelete)]
    public async Task<IActionResult> Archive(long id, CancellationToken ct)
    {
        var res = await mediator.Send(new ArchiveObjectiveCommand(id), ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess ? "Objective archived." : res.Error;
        return RedirectToAction(nameof(Index));
    }

    // --- DevExpress 26.1 JSON CRUD Endpoints ---
    [HttpGet]
    public async Task<IActionResult> ListJson(
        string? search = null,
        long? orgUnitId = null,
        PerspectiveKind? perspective = null,
        long? strategyMapId = null,
        bool includeArchived = false,
        CancellationToken ct = default)
    {
        var result = await mediator.Send(
            new SearchObjectivesQuery(new ListQueryRequest(search, null, false, 1, 200, includeArchived), orgUnitId, perspective, strategyMapId),
            ct);
        return Json(result.Items);
    }

    [HttpGet]
    public async Task<IActionResult> GetJson(long id, CancellationToken ct = default)
    {
        var dto = await mediator.Send(new GetObjectiveEditQuery(id), ct);
        return dto is null ? NotFound(new { error = "Strategic objective not found." }) : Json(dto);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.ObjectivesCreate)]
    public async Task<IActionResult> CreateJson([FromBody] CreateObjectiveCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, id = res.Value, message = $"Strategic objective '{cmd.Code}' created." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.ObjectivesUpdate)]
    public async Task<IActionResult> UpdateJson([FromBody] UpdateObjectiveFullCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "Strategic objective updated." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.ObjectivesDelete)]
    public async Task<IActionResult> ArchiveJson(long id, CancellationToken ct)
    {
        var res = await mediator.Send(new ArchiveObjectiveCommand(id), ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "Strategic objective archived." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.ObjectivesDelete)]
    public async Task<IActionResult> RestoreJson(long id, CancellationToken ct)
    {
        var res = await mediator.Send(new RestoreObjectiveCommand(id), ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "Strategic objective restored." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.ObjectivesApprove)]
    public async Task<IActionResult> ApproveJson([FromBody] ObjectiveReviewInput input, CancellationToken ct)
    {
        var res = await mediator.Send(new ReviewObjectiveCommand(input.Id, true, input.Comments), ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "Strategic objective approved." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.ObjectivesReject)]
    public async Task<IActionResult> RejectJson([FromBody] ObjectiveReviewInput input, CancellationToken ct)
    {
        var res = await mediator.Send(new ReviewObjectiveCommand(input.Id, false, input.Comments), ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "Strategic objective returned / rejected." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.ObjectivesDelete)]
    public async Task<IActionResult> DeleteJson(long id, CancellationToken ct)
    {
        var res = await mediator.Send(new DeleteObjectiveCommand(id), ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "Strategic objective deleted." })
            : BadRequest(new { ok = false, error = res.Error });
    }
}
