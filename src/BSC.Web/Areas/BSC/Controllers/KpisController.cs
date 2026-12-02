using BSC.Application.Abstractions;
using BSC.Application.Cascading;
using BSC.Application.KPI;
using BSC.Application.Scorecard;
using BSC.Domain.Scorecard;
using BSC.Infrastructure.Security;
using BSC.Shared;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace BSC.Web.Areas.BSC.Controllers;

[Area("BSC")]
[BscAccessGuard]
[BscPermission(BscPermissions.KpisRead)]
public sealed class KpisController(
    IMediator mediator,
    IBscReadRepository readRepo,
    global::BSC.Application.KPI.IKpiCrudRepository kpiRepo) : Controller
{
    public async Task<IActionResult> Index(
        string? search = null,
        string? sortBy = null,
        bool sortDescending = false,
        int page = 1,
        bool includeArchived = false,
        long? orgUnitId = null,
        long? objectiveId = null,
        CancellationToken ct = default)
    {
        ViewBag.OrgUnits = await readRepo.GetOrgUnitsAsync(ct);
        ViewBag.Objectives = await readRepo.GetObjectivesAsync(null, null, ct);
        ViewBag.Search = search;
        ViewBag.IncludeArchived = includeArchived;

        var result = await mediator.Send(
            new SearchKpisQuery(new ListQueryRequest(search, sortBy, sortDescending, page, 20, includeArchived), orgUnitId, objectiveId),
            ct);
        return View(result);
    }

    public async Task<IActionResult> Detail(long id, CancellationToken ct = default)
    {
        var detail = await mediator.Send(new GetKpiDetailQuery(id), ct);
        if (detail is null)
        {
            TempData["Error"] = "KPI definition not found.";
            return RedirectToAction(nameof(Index));
        }

        ViewBag.KpiEntity = await kpiRepo.FindAsync(id, ct);
        ViewBag.Versions = await mediator.Send(new GetKpiVersionsQuery(id), ct);
        ViewBag.Traceability = await mediator.Send(new TraceUpwardKpiQuery(id), ct);
        var schedules = await mediator.Send(new GetKpiQuarterlyScheduleQuery(), ct);
        ViewBag.QuarterlySchedule = schedules.FirstOrDefault(s => s.KpiId == id);
        return View(detail);
    }

    [HttpGet]
    public IActionResult FormulaPreview(
        string expression,
        decimal actual = 95m,
        decimal target = 100m,
        decimal numerator = 95m,
        decimal denominator = 100m,
        decimal baseline = 80m)
    {
        var res = FormulaExpressionEvaluator.Evaluate(expression, actual, target, numerator, denominator, baseline);
        return Json(new { isSuccess = res.IsSuccess, value = res.IsSuccess ? res.Value : 0m, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.KpisCreate)]
    public async Task<IActionResult> Create(CreateKpiCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess
            ? $"KPI Definition '{cmd.Code}' created (#{res.Value})."
            : res.Error;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.KpisUpdate)]
    public async Task<IActionResult> Update(UpdateKpiCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess ? "KPI definition updated." : res.Error;
        return RedirectToAction(nameof(Detail), new { id = cmd.Id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.KpisUpdate)]
    public async Task<IActionResult> UpdateAdvancedConfig(UpdateKpiAdvancedConfigCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess
            ? "Advanced KPI engine configuration updated and new version snapshot recorded."
            : res.Error;
        return RedirectToAction(nameof(Detail), new { id = cmd.KpiId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.KpisUpdate)]
    public async Task<IActionResult> UpsertQuarterlyTarget(UpsertKpiQuarterlyTargetCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess
            ? "Ethiopian quarterly targets (ሐ/ነ/መ → ሚ/ግ/ሰ) updated."
            : res.Error;
        return RedirectToAction(nameof(Detail), new { id = cmd.KpiDefinitionId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.KpisDelete)]
    public async Task<IActionResult> Archive(long id, CancellationToken ct)
    {
        var res = await mediator.Send(new ArchiveKpiCommand(id), ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess ? "KPI definition archived." : res.Error;
        return RedirectToAction(nameof(Index));
    }

    // --- DevExpress 26.1 JSON CRUD Endpoints ---
    [HttpGet]
    public async Task<IActionResult> ListJson(
        string? search = null,
        long? orgUnitId = null,
        long? objectiveId = null,
        bool includeArchived = false,
        CancellationToken ct = default)
    {
        var result = await mediator.Send(
            new SearchKpisQuery(new ListQueryRequest(search, null, false, 1, 250, includeArchived), orgUnitId, objectiveId),
            ct);
        return Json(result.Items);
    }

    [HttpGet]
    public async Task<IActionResult> GetJson(long id, CancellationToken ct = default)
    {
        var dto = await mediator.Send(new GetKpiForEditQuery(id), ct);
        return dto is null ? NotFound(new { error = "KPI definition not found." }) : Json(dto);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.KpisCreate)]
    public async Task<IActionResult> CreateJson([FromBody] CreateKpiCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, id = res.Value, message = $"KPI Definition '{cmd.Code}' created." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.KpisUpdate)]
    public async Task<IActionResult> UpdateJson([FromBody] UpdateKpiFullCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "KPI definition updated." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.KpisDelete)]
    public async Task<IActionResult> ArchiveJson(long id, CancellationToken ct)
    {
        var res = await mediator.Send(new ArchiveKpiCommand(id), ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "KPI definition archived." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.KpisDelete)]
    public async Task<IActionResult> RestoreJson(long id, CancellationToken ct)
    {
        var res = await mediator.Send(new RestoreKpiCommand(id), ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "KPI definition restored." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.KpisDelete)]
    public async Task<IActionResult> DeleteJson(long id, CancellationToken ct)
    {
        var res = await mediator.Send(new DeleteKpiCommand(id), ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "KPI definition permanently deleted." })
            : BadRequest(new { ok = false, error = res.Error });
    }
}

