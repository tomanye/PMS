using BSC.Application.Abstractions;
using BSC.Application.Scorecard;
using BSC.Infrastructure.Security;
using BSC.Shared;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace BSC.Web.Areas.BSC.Controllers;

public sealed record PlanImportWorkspaceVm(
    IReadOnlyList<PlanningCycleDto> Cycles,
    IReadOnlyList<Domain.Scorecard.PlanImportBatch> Batches,
    IReadOnlyList<StrategyMapSummaryDto> StrategyMaps,
    IReadOnlyList<Domain.Organization.OrgUnit> OrgUnits,
    ParsedBscPlanPreviewDto? Preview);

[Area("BSC")]
[BscAccessGuard]
[BscPermission(BscPermissions.PlanImportRead)]
public sealed class PlanImportController(
    IMediator mediator,
    IBscReadRepository readRepo,
    IBscExcelPlanParser excelParser) : Controller
{
    private const long MaxUploadBytes = 15 * 1024 * 1024;
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".xlsx", ".xls", ".csv"
    };

    private async Task<PlanImportWorkspaceVm> BuildVmAsync(ParsedBscPlanPreviewDto? preview, CancellationToken ct)
    {
        var cycles = await mediator.Send(new GetPlanningCyclesQuery(), ct);
        var batches = await mediator.Send(new GetPlanImportBatchesQuery(), ct);
        var maps = await mediator.Send(new SearchStrategyMapsQuery(new ListQueryRequest(PageSize: 100, IncludeArchived: true)), ct);
        var units = await readRepo.GetOrgUnitsAsync(ct);
        return new PlanImportWorkspaceVm(cycles, batches, maps.Items, units, preview);
    }

    public async Task<IActionResult> Index(CancellationToken ct = default)
    {
        var vm = await BuildVmAsync(null, ct);
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.PlanImportCreate)]
    [RequestSizeLimit(MaxUploadBytes)]
    public async Task<IActionResult> PreviewUpload(IFormFile? file, string? sheetName = "2019 plan", CancellationToken ct = default)
    {
        if (file is null || file.Length == 0)
        {
            TempData["Error"] = "Please select a valid Plan 2019 (.xlsx, .xls, or .csv) file.";
            return RedirectToAction(nameof(Index));
        }
        if (file.Length > MaxUploadBytes)
        {
            TempData["Error"] = "Uploaded file exceeds the 15 MB limit.";
            return RedirectToAction(nameof(Index));
        }

        var safeName = Path.GetFileName(file.FileName);
        var ext = Path.GetExtension(safeName);
        if (!AllowedExtensions.Contains(ext))
        {
            TempData["Error"] = "Unsupported file format. Only .xlsx, .xls, and .csv are allowed.";
            return RedirectToAction(nameof(Index));
        }

        await using var stream = file.OpenReadStream();
        var parsed = await excelParser.ParseAsync(stream, safeName, string.IsNullOrWhiteSpace(sheetName) ? "2019 plan" : sheetName, ct);
        if (parsed.IsFailure)
        {
            TempData["Error"] = parsed.Error;
            return RedirectToAction(nameof(Index));
        }

        var vm = await BuildVmAsync(parsed.Value, ct);
        return View("Index", vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.PlanImportCreate)]
    [RequestSizeLimit(MaxUploadBytes)]
    public async Task<IActionResult> CommitImport(
        IFormFile? file,
        long strategyMapId,
        long targetOrgUnitId,
        string? sheetName = "2019 plan",
        string planYearLabel = "2019 EC",
        CancellationToken ct = default)
    {
        if (file is null || file.Length == 0)
        {
            TempData["Error"] = "Please attach the Excel/CSV file before committing import.";
            return RedirectToAction(nameof(Index));
        }
        if (file.Length > MaxUploadBytes)
        {
            TempData["Error"] = "Uploaded file exceeds the 15 MB limit.";
            return RedirectToAction(nameof(Index));
        }

        var safeName = Path.GetFileName(file.FileName);
        var ext = Path.GetExtension(safeName);
        if (!AllowedExtensions.Contains(ext))
        {
            TempData["Error"] = "Unsupported file format. Only .xlsx, .xls, and .csv are allowed.";
            return RedirectToAction(nameof(Index));
        }

        using var ms = new MemoryStream();
        await file.CopyToAsync(ms, ct);

        var res = await mediator.Send(new ImportBscExcelPlanCommand(
            ms.ToArray(),
            safeName,
            string.IsNullOrWhiteSpace(sheetName) ? "2019 plan" : sheetName,
            strategyMapId,
            targetOrgUnitId,
            string.IsNullOrWhiteSpace(planYearLabel) ? "2019 EC" : planYearLabel), ct);

        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess
            ? $"Plan 2019 Excel batch #{res.Value} imported cleanly with Amharic perspectives, objectives, KPIs, and quarterly targets."
            : res.Error;

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.PlanImportCreate)]
    public async Task<IActionResult> CreateCycle(
        string cycleCode,
        string titleAm,
        string titleEn,
        string ethiopianYearLabel,
        DateOnly startDate,
        DateOnly endDate,
        bool isMultiYear,
        CancellationToken ct = default)
    {
        var res = await mediator.Send(new CreatePlanningCycleCommand(
            cycleCode, titleAm, titleEn, ethiopianYearLabel, startDate, endDate, isMultiYear), ct);

        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess
            ? $"Planning cycle '{cycleCode}' created (#{res.Value})."
            : res.Error;

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.PlanImportApprove)]
    public async Task<IActionResult> TransitionWorkflow(
        long planningCycleId,
        PlanWorkflowStatus targetStatus,
        string? changeNote,
        CancellationToken ct = default)
    {
        var res = await mediator.Send(new TransitionPlanWorkflowCommand(planningCycleId, targetStatus, changeNote), ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess
            ? $"Planning cycle transitioned to {targetStatus} with immutable JSON snapshot."
            : res.Error;

        return RedirectToAction(nameof(Index));
    }
}
