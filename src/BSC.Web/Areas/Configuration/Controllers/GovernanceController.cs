using BSC.Application.Abstractions;
using BSC.Application.Configuration;
using BSC.Infrastructure.Security;
using BSC.Shared;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace BSC.Web.Areas.Configuration.Controllers;

public sealed record ReportingPeriodVm(long Id, string Code, string Name, CycleFrequency Frequency, string FiscalYearLabel, DateOnly StartDate, DateOnly EndDate, bool IsClosed);
public sealed record RatingBandVm(int Score, decimal? MinPercentInclusive, decimal? MaxPercentInclusive, string Label, string ColorHex);
public sealed record StandardObjectiveVm(long Id, string Perspective, string StrategicTheme, string ObjectiveName, string? Description);
public sealed record StandardKpiVm(long Id, string Perspective, string KpiName, string Formula, string Unit, string Frequency, string Direction, string? Description = null);

public sealed record GovernanceIndexVm(
    IReadOnlyList<ReportingPeriodVm> Periods,
    IReadOnlyList<RatingBandVm> RatingBands,
    IReadOnlyList<StandardObjectiveVm> StandardObjectives,
    IReadOnlyList<StandardKpiVm> StandardKpis);

[Area("Configuration")]
[BscAccessGuard]
[BscPermission(BscPermissions.GovernanceRead)]
public sealed class GovernanceController(
    IMediator mediator,
    IBscReadRepository readRepo,
    IConfigurationRepository configRepo) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var periods = (await readRepo.GetReportingPeriodsAsync(ct))
            .Select(p => new ReportingPeriodVm(p.Id, p.Code, p.Name, p.Frequency, p.FiscalYearLabel, p.StartDate, p.EndDate, p.IsClosed)).ToList();
        var bands = (await configRepo.ListRatingBandsAsync(ct))
            .Select(b => new RatingBandVm(b.Score, b.MinPercentInclusive, b.MaxPercentInclusive, b.Label, b.ColorHex)).ToList();
        var objs = (await configRepo.ListStandardObjectivesAsync(ct))
            .Select(o => new StandardObjectiveVm(o.Id, o.Perspective, o.StrategicTheme, o.ObjectiveName, o.Description)).ToList();
        var kpis = (await configRepo.ListStandardKpisAsync(ct))
            .Select(k => new StandardKpiVm(k.Id, k.Perspective, k.KpiName, k.Formula, k.Unit, k.Frequency, k.Direction, k.Description)).ToList();

        return View(new GovernanceIndexVm(periods, bands, objs, kpis));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.GovernanceCreate)]
    public async Task<IActionResult> AddStandardObjective(AddStandardObjectiveCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess ? "Standard objective catalog item added." : res.Error;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.GovernanceCreate)]
    public async Task<IActionResult> AddStandardKpi(AddStandardKpiCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess ? "Standard KPI catalog item added." : res.Error;
        return RedirectToAction(nameof(Index));
    }

    // --- DevExpress 26.1 JSON CRUD Endpoints ---
    [HttpGet]
    public async Task<IActionResult> DataJson(CancellationToken ct = default)
    {
        var periods = (await readRepo.GetReportingPeriodsAsync(ct))
            .Select(p => new ReportingPeriodVm(p.Id, p.Code, p.Name, p.Frequency, p.FiscalYearLabel, p.StartDate, p.EndDate, p.IsClosed)).ToList();
        var bands = (await configRepo.ListRatingBandsAsync(ct))
            .Select(b => new RatingBandVm(b.Score, b.MinPercentInclusive, b.MaxPercentInclusive, b.Label, b.ColorHex)).ToList();
        var objs = (await configRepo.ListStandardObjectivesAsync(ct))
            .Select(o => new StandardObjectiveVm(o.Id, o.Perspective, o.StrategicTheme, o.ObjectiveName, o.Description)).ToList();
        var kpis = (await configRepo.ListStandardKpisAsync(ct))
            .Select(k => new StandardKpiVm(k.Id, k.Perspective, k.KpiName, k.Formula, k.Unit, k.Frequency, k.Direction, k.Description)).ToList();

        return Json(new GovernanceIndexVm(periods, bands, objs, kpis));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.GovernanceCreate)]
    public async Task<IActionResult> CreatePeriodJson([FromBody] CreateReportingPeriodCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, id = res.Value, message = $"Reporting period '{cmd.Code}' created." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.GovernanceUpdate)]
    public async Task<IActionResult> UpdatePeriodJson([FromBody] UpdateReportingPeriodCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "Reporting period updated." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.GovernanceDelete)]
    public async Task<IActionResult> DeletePeriodJson(long id, CancellationToken ct)
    {
        var res = await mediator.Send(new DeleteReportingPeriodCommand(id), ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "Reporting period deleted." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.GovernanceUpdate)]
    public async Task<IActionResult> SaveBandJson([FromBody] SaveRatingScaleBandCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = $"Rating band {cmd.Score}/5 saved." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.GovernanceDelete)]
    public async Task<IActionResult> DeleteBandJson(int score, CancellationToken ct)
    {
        var res = await mediator.Send(new DeleteRatingScaleBandCommand(score), ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = $"Rating band {score}/5 deleted." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.GovernanceCreate)]
    public async Task<IActionResult> AddObjectiveCatalogJson([FromBody] AddStandardObjectiveCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, id = res.Value, message = "Standard objective added to catalog." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.GovernanceUpdate)]
    public async Task<IActionResult> UpdateObjectiveCatalogJson([FromBody] UpdateStandardObjectiveCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "Standard objective updated." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.GovernanceDelete)]
    public async Task<IActionResult> DeleteObjectiveCatalogJson(long id, CancellationToken ct)
    {
        var res = await mediator.Send(new DeleteStandardObjectiveCommand(id), ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "Standard objective deleted." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.GovernanceCreate)]
    public async Task<IActionResult> AddKpiCatalogJson([FromBody] AddStandardKpiCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, id = res.Value, message = "Standard KPI added to catalog." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.GovernanceUpdate)]
    public async Task<IActionResult> UpdateKpiCatalogJson([FromBody] UpdateStandardKpiCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "Standard KPI updated." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.GovernanceDelete)]
    public async Task<IActionResult> DeleteKpiCatalogJson(long id, CancellationToken ct)
    {
        var res = await mediator.Send(new DeleteStandardKpiCommand(id), ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "Standard KPI deleted." })
            : BadRequest(new { ok = false, error = res.Error });
    }
}
