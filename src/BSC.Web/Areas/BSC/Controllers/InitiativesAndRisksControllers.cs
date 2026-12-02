using BSC.Application.Abstractions;
using BSC.Application.Scorecard;
using BSC.Domain.Scorecard;
using BSC.Infrastructure.Security;
using BSC.Shared;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace BSC.Web.Areas.BSC.Controllers;

public sealed record ActionPlanItemVm(long Id, string Title, string? AssigneeEmployeeId, DateOnly DueDate, ActionPlanStatus ActionStatus, string? DeliverableNotes);

public sealed record InitiativeItemVm(
    long Id,
    long ObjectiveId,
    string ObjectiveTitle,
    string Code,
    string Title,
    string? TitleAm,
    string? Description,
    string? OwnerEmployeeId,
    string? ResponsibleOwnerName,
    decimal BudgetAmount,
    DateOnly StartDate,
    DateOnly DueDate,
    decimal ProgressPercent,
    InitiativeStatus InitiativeStatus,
    IReadOnlyList<ActionPlanItemVm> ActionPlans,
    long? ResponsibleOrgUnitId = null,
    string? ResponsibleOrgUnitName = null,
    StrategicPriority Priority = StrategicPriority.Medium,
    ApprovalStatus ApprovalStatus = ApprovalStatus.Draft);

public sealed record InitiativeReviewInput(long Id, string? Comments = null);

public sealed record RiskItemVm(
    long Id,
    long ObjectiveId,
    string ObjectiveTitle,
    string Title,
    RiskSeverity Severity,
    RiskStatus RiskStatus,
    string? MitigationPlan,
    string? CorrectiveAction,
    string? OwnerEmployeeId);

[Area("BSC")]
[BscAccessGuard]
[BscPermission(BscPermissions.InitiativesRead)]
public sealed class InitiativesController(IMediator mediator, IBscReadRepository readRepo, IOrgScopeAccessService orgScope) : Controller
{
    public async Task<IActionResult> Index(string? search = null, int page = 1, long? objectiveId = null, CancellationToken ct = default)
    {
        var allowedOrgIds = await orgScope.GetAccessibleOrgUnitIdsAsync(ct);
        var allUnits = await readRepo.GetOrgUnitsAsync(ct);
        var scopedUnits = allowedOrgIds is null ? allUnits : allUnits.Where(u => allowedOrgIds.Contains(u.Id)).ToList();
        var unitLookup = allUnits.ToDictionary(u => u.Id, u => u.Name);

        var allObjectives = await readRepo.GetObjectivesAsync(null, null, ct);
        var scopedObjectives = allowedOrgIds is null
            ? allObjectives
            : allObjectives.Where(o => allowedOrgIds.Contains(o.OrgUnitId)).ToList();
        var objectives = allObjectives.ToDictionary(o => o.Id);

        ViewBag.Objectives = scopedObjectives;
        ViewBag.OrgUnits = scopedUnits;
        ViewBag.Employees = await readRepo.GetEmployeesAsync(ct);
        ViewBag.Search = search;

        var raw = await mediator.Send(new SearchInitiativesQuery(new ListQueryRequest(search, Page: page, PageSize: 20), objectiveId), ct);
        var mapped = raw.Items.Select(i => new InitiativeItemVm(
            i.Id, i.ObjectiveId, objectives.GetValueOrDefault(i.ObjectiveId)?.Title ?? $"Objective #{i.ObjectiveId}",
            i.Code, i.Title, i.TitleAm, i.Description, i.OwnerEmployeeId, i.ResponsibleOwnerName, i.BudgetAmount, i.StartDate, i.DueDate,
            i.ProgressPercent, i.InitiativeStatus,
            i.ActionPlans.Select(a => new ActionPlanItemVm(a.Id, a.Title, a.AssigneeEmployeeId, a.DueDate, a.ActionStatus, a.DeliverableNotes)).ToList(),
            i.ResponsibleOrgUnitId,
            i.ResponsibleOrgUnitId.HasValue ? unitLookup.GetValueOrDefault(i.ResponsibleOrgUnitId.Value, $"Unit #{i.ResponsibleOrgUnitId.Value}") : null,
            i.Priority,
            i.ApprovalStatus)).ToList();

        return View(new PagedResult<InitiativeItemVm>(mapped, raw.TotalCount, raw.Page, raw.PageSize));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.InitiativesCreate)]
    public async Task<IActionResult> Create(CreateInitiativeCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess ? "Strategic initiative created." : res.Error;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.InitiativesUpdate)]
    public async Task<IActionResult> UpdateProgress(UpdateInitiativeCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess ? "Initiative progress updated." : res.Error;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.InitiativesUpdate)]
    public async Task<IActionResult> AddActionPlan(AddActionPlanCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess ? "Action plan deliverable added." : res.Error;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.InitiativesDelete)]
    public async Task<IActionResult> Archive(long id, CancellationToken ct)
    {
        var res = await mediator.Send(new ArchiveInitiativeCommand(id), ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess ? "Initiative archived." : res.Error;
        return RedirectToAction(nameof(Index));
    }

    // --- DevExpress 26.1 JSON CRUD Endpoints ---
    [HttpGet]
    public async Task<IActionResult> ListJson(string? search = null, long? objectiveId = null, bool includeArchived = false, CancellationToken ct = default)
    {
        var unitLookup = (await readRepo.GetOrgUnitsAsync(ct)).ToDictionary(u => u.Id, u => u.Name);
        var objectives = (await readRepo.GetObjectivesAsync(null, null, ct)).ToDictionary(o => o.Id);
        var raw = await mediator.Send(new SearchInitiativesQuery(new ListQueryRequest(search, null, false, 1, 200, includeArchived), objectiveId), ct);
        var mapped = raw.Items.Select(i => new InitiativeItemVm(
            i.Id, i.ObjectiveId, objectives.GetValueOrDefault(i.ObjectiveId)?.Title ?? $"Objective #{i.ObjectiveId}",
            i.Code, i.Title, i.TitleAm, i.Description, i.OwnerEmployeeId, i.ResponsibleOwnerName, i.BudgetAmount, i.StartDate, i.DueDate,
            i.ProgressPercent, i.InitiativeStatus,
            i.ActionPlans.Select(a => new ActionPlanItemVm(a.Id, a.Title, a.AssigneeEmployeeId, a.DueDate, a.ActionStatus, a.DeliverableNotes)).ToList(),
            i.ResponsibleOrgUnitId,
            i.ResponsibleOrgUnitId.HasValue ? unitLookup.GetValueOrDefault(i.ResponsibleOrgUnitId.Value, $"Unit #{i.ResponsibleOrgUnitId.Value}") : null,
            i.Priority,
            i.ApprovalStatus)).ToList();
        return Json(mapped);
    }

    [HttpGet]
    public async Task<IActionResult> GetJson(long id, CancellationToken ct = default)
    {
        var dto = await mediator.Send(new GetInitiativeEditQuery(id), ct);
        return dto is null ? NotFound(new { ok = false, error = "Initiative not found." }) : Json(dto);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.InitiativesCreate)]
    public async Task<IActionResult> CreateJson([FromBody] CreateInitiativeCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, id = res.Value, message = $"Strategic initiative '{cmd.Code}' created." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.InitiativesUpdate)]
    public async Task<IActionResult> UpdateJson([FromBody] UpdateInitiativeFullCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "Initiative updated." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.InitiativesDelete)]
    public async Task<IActionResult> ArchiveJson(long id, CancellationToken ct)
    {
        var res = await mediator.Send(new ArchiveInitiativeCommand(id), ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "Initiative archived." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.InitiativesApprove)]
    public async Task<IActionResult> ApproveJson([FromBody] InitiativeReviewInput input, CancellationToken ct)
    {
        var res = await mediator.Send(new ReviewInitiativeCommand(input.Id, true, input.Comments), ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "Strategic initiative approved." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.InitiativesReject)]
    public async Task<IActionResult> RejectJson([FromBody] InitiativeReviewInput input, CancellationToken ct)
    {
        var res = await mediator.Send(new ReviewInitiativeCommand(input.Id, false, input.Comments), ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "Strategic initiative returned / rejected." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.InitiativesDelete)]
    public async Task<IActionResult> DeleteJson(long id, CancellationToken ct)
    {
        var res = await mediator.Send(new DeleteInitiativeCommand(id), ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "Initiative and action plans deleted." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.InitiativesUpdate)]
    public async Task<IActionResult> AddActionPlanJson([FromBody] AddActionPlanCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, id = res.Value, message = "Action plan item added." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.InitiativesUpdate)]
    public async Task<IActionResult> UpdateActionPlanJson([FromBody] UpdateActionPlanCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "Action plan item updated." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.InitiativesUpdate)]
    public async Task<IActionResult> DeleteActionPlanJson(long id, CancellationToken ct)
    {
        var res = await mediator.Send(new DeleteActionPlanCommand(id), ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "Action plan item removed." })
            : BadRequest(new { ok = false, error = res.Error });
    }
}

[Area("BSC")]
[BscAccessGuard]
[BscPermission(BscPermissions.RisksRead)]
public sealed class RisksController(IMediator mediator, IBscReadRepository readRepo) : Controller
{
    public async Task<IActionResult> Index(string? search = null, int page = 1, long? objectiveId = null, CancellationToken ct = default)
    {
        var objectives = (await readRepo.GetObjectivesAsync(null, null, ct)).ToDictionary(o => o.Id);
        ViewBag.Objectives = objectives.Values.ToList();
        ViewBag.Search = search;

        var raw = await mediator.Send(new SearchRisksQuery(new ListQueryRequest(search, Page: page, PageSize: 20), objectiveId), ct);
        var mapped = raw.Items.Select(r => new RiskItemVm(
            r.Id, r.ObjectiveId, objectives.GetValueOrDefault(r.ObjectiveId)?.Title ?? $"Objective #{r.ObjectiveId}",
            r.Title, r.Severity, r.RiskStatus, r.MitigationPlan, r.CorrectiveAction, r.OwnerEmployeeId)).ToList();

        return View(new PagedResult<RiskItemVm>(mapped, raw.TotalCount, raw.Page, raw.PageSize));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.RisksCreate)]
    public async Task<IActionResult> Create(CreateRiskCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess ? "Strategic risk logged." : res.Error;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.RisksUpdate)]
    public async Task<IActionResult> UpdateMitigation(UpdateRiskCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess ? "Risk mitigation updated." : res.Error;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.RisksDelete)]
    public async Task<IActionResult> Archive(long id, CancellationToken ct)
    {
        var res = await mediator.Send(new ArchiveRiskCommand(id), ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess ? "Risk archived." : res.Error;
        return RedirectToAction(nameof(Index));
    }

    // --- DevExpress 26.1 JSON CRUD Endpoints ---
    [HttpGet]
    public async Task<IActionResult> ListJson(string? search = null, long? objectiveId = null, bool includeArchived = false, CancellationToken ct = default)
    {
        var objectives = (await readRepo.GetObjectivesAsync(null, null, ct)).ToDictionary(o => o.Id);
        var raw = await mediator.Send(new SearchRisksQuery(new ListQueryRequest(search, null, false, 1, 200, includeArchived), objectiveId), ct);
        var mapped = raw.Items.Select(r => new RiskItemVm(
            r.Id, r.ObjectiveId, objectives.GetValueOrDefault(r.ObjectiveId)?.Title ?? $"Objective #{r.ObjectiveId}",
            r.Title, r.Severity, r.RiskStatus, r.MitigationPlan, r.CorrectiveAction, r.OwnerEmployeeId)).ToList();
        return Json(mapped);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.RisksCreate)]
    public async Task<IActionResult> CreateJson([FromBody] CreateRiskCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, id = res.Value, message = "Strategic risk logged." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.RisksUpdate)]
    public async Task<IActionResult> UpdateJson([FromBody] UpdateRiskFullCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "Strategic risk updated." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.RisksDelete)]
    public async Task<IActionResult> ArchiveJson(long id, CancellationToken ct)
    {
        var res = await mediator.Send(new ArchiveRiskCommand(id), ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "Risk archived." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.RisksDelete)]
    public async Task<IActionResult> DeleteJson(long id, CancellationToken ct)
    {
        var res = await mediator.Send(new DeleteRiskCommand(id), ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "Strategic risk permanently deleted." })
            : BadRequest(new { ok = false, error = res.Error });
    }
}
