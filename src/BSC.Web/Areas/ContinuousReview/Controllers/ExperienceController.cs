using BSC.Application.Abstractions;
using BSC.Application.Experience;
using BSC.Domain.ContinuousReview;
using BSC.Infrastructure.Security;
using BSC.Shared;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace BSC.Web.Areas.ContinuousReview.Controllers;

public sealed record ExperienceWorkspaceVm(
    IReadOnlyList<global::BSC.Domain.ContinuousReview.EmployeeCheckIn> CheckIns,
    IReadOnlyList<global::BSC.Domain.ContinuousReview.CompetencyCatalogItem> Competencies,
    IReadOnlyList<global::BSC.Domain.ContinuousReview.IndividualDevelopmentPlan> Idps,
    IReadOnlyList<global::BSC.Domain.ContinuousReview.RecognitionAward> Recognition,
    IReadOnlyList<global::BSC.Domain.ContinuousReview.CalibrationSession> Calibration);

[Area("ContinuousReview")]
[BscAccessGuard]
public sealed class ExperienceController(IMediator mediator, ICurrentUserContext currentUser) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct = default)
    {
        var checkIns = await mediator.Send(new SearchCheckInsQuery(new ListQueryRequest(PageSize: 50),
            currentUser.IsAuthenticated ? currentUser.EmployeeId.Value : null), ct);
        var competencies = await mediator.Send(new ListCompetenciesQuery(), ct);
        var idps = await mediator.Send(new SearchIdpsQuery(new ListQueryRequest(PageSize: 50)), ct);
        var recognition = await mediator.Send(new ListRecognitionQuery(), ct);
        var sessions = await mediator.Send(new SearchCalibrationSessionsQuery(new ListQueryRequest(PageSize: 30)), ct);
        return View(new ExperienceWorkspaceVm(checkIns.Items, competencies, idps.Items, recognition, sessions.Items));
    }

    // --- Check-ins -------------------------------------------------------------

    [HttpGet]
    public async Task<IActionResult> CheckInsJson(string? employeeId = null, CancellationToken ct = default)
    {
        var page = await mediator.Send(new SearchCheckInsQuery(new ListQueryRequest(PageSize: 100), employeeId), ct);
        return Json(page.Items.Select(c => new
        {
            id = c.Id, employeeId = c.EmployeeId, managerEmployeeId = c.ManagerEmployeeId,
            checkInDate = c.CheckInDate, periodLabel = c.PeriodLabel, mood = c.Mood.ToString(),
            wins = c.WinsSummary, challenges = c.ChallengesSummary, supportNeeded = c.SupportNeeded,
            managerResponse = c.ManagerResponse, status = c.CheckInStatus.ToString(),
            followUps = c.FollowUps.Select(f => new { f.Action, f.DueDate, f.IsCompleted })
        }));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.CheckInsCreate)]
    public async Task<IActionResult> SubmitCheckInJson([FromBody] SubmitCheckInCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, id = res.Value, message = "Check-in submitted to your manager." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.CheckInsRespond)]
    public async Task<IActionResult> RespondCheckInJson([FromBody] RespondToCheckInCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess ? Ok(new { ok = true, message = "Response recorded; the employee has been notified." })
                             : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.CheckInsRespond)]
    public async Task<IActionResult> CloseCheckInJson(long id, CancellationToken ct)
    {
        var res = await mediator.Send(new CloseCheckInCommand(id), ct);
        return res.IsSuccess ? Ok(new { ok = true, message = "Check-in closed." })
                             : BadRequest(new { ok = false, error = res.Error });
    }

    // --- Competencies ------------------------------------------------------------

    [HttpGet]
    public async Task<IActionResult> CompetenciesJson(CancellationToken ct = default) =>
        Json((await mediator.Send(new ListCompetenciesQuery(true), ct)).Select(c => new
        {
            id = c.Id, code = c.Code, name = c.Name, nameAm = c.NameAm, cluster = c.Cluster,
            description = c.Description, isActive = c.IsActive
        }));

    [HttpGet]
    public async Task<IActionResult> CompetencyRatingsJson(string employeeId, long reportingPeriodId, CancellationToken ct = default) =>
        Json((await mediator.Send(new GetCompetencyProfileQuery(employeeId, reportingPeriodId), ct)).Select(r => new
        {
            competencyId = r.CompetencyCatalogItemId, rating = r.RatingOutOf5,
            ratedBy = r.RatedByEmployeeId, comments = r.Comments, ratedAtUtc = r.RatedAtUtc
        }));

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.CompetenciesManage)]
    public async Task<IActionResult> CreateCompetencyJson([FromBody] CreateCompetencyCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, id = res.Value, message = "Competency added to the catalog." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.CompetenciesRate)]
    public async Task<IActionResult> RateCompetencyJson([FromBody] RateCompetencyCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess ? Ok(new { ok = true, message = "Competency rating recorded." })
                             : BadRequest(new { ok = false, error = res.Error });
    }

    // --- IDPs -----------------------------------------------------------------

    [HttpGet]
    public async Task<IActionResult> IdpsJson(string? employeeId = null, CancellationToken ct = default)
    {
        var page = await mediator.Send(new SearchIdpsQuery(new ListQueryRequest(PageSize: 100), employeeId), ct);
        return Json(page.Items.Select(p => new
        {
            id = p.Id, employeeId = p.EmployeeId, fiscalYear = p.FiscalYearLabel, goal = p.DevelopmentGoal,
            actions = p.PlannedActions, mentor = p.MentorEmployeeId, competencyId = p.CompetencyCatalogItemId,
            status = p.PlanStatus.ToString(), progress = p.ProgressPercent, targetDate = p.TargetDate
        }));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.IdpManage)]
    public async Task<IActionResult> CreateIdpJson([FromBody] CreateIdpCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess ? Ok(new { ok = true, id = res.Value, message = "Development plan created." })
                             : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.IdpManage)]
    public async Task<IActionResult> UpdateIdpProgressJson([FromBody] UpdateIdpProgressCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess ? Ok(new { ok = true, message = "Progress updated." })
                             : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.IdpManage)]
    public async Task<IActionResult> ActivateIdpJson(long id, CancellationToken ct)
    {
        var res = await mediator.Send(new ActivateIdpCommand(id), ct);
        return res.IsSuccess ? Ok(new { ok = true, message = "Plan activated." })
                             : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.IdpManage)]
    public async Task<IActionResult> CancelIdpJson([FromBody] CancelIdpCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess ? Ok(new { ok = true, message = "Plan cancelled." })
                             : BadRequest(new { ok = false, error = res.Error });
    }

    // --- Recognition --------------------------------------------------------------

    [HttpGet]
    public async Task<IActionResult> RecognitionJson(string? employeeId = null, CancellationToken ct = default) =>
        Json((await mediator.Send(new ListRecognitionQuery(employeeId), ct)).Select(r => new
        {
            id = r.Id, employeeId = r.EmployeeId, awardedBy = r.AwardedByEmployeeId,
            type = r.AwardType.ToString(), points = r.Points, citation = r.Citation,
            awardedAtUtc = r.AwardedAtUtc
        }));

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.RecognitionCreate)]
    public async Task<IActionResult> GiveRecognitionJson([FromBody] GiveRecognitionCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess ? Ok(new { ok = true, id = res.Value, message = "Recognition awarded and the employee notified." })
                             : BadRequest(new { ok = false, error = res.Error });
    }

    // --- Calibration ----------------------------------------------------------------

    [HttpGet]
    public async Task<IActionResult> CalibrationJson(CancellationToken ct = default)
    {
        var page = await mediator.Send(new SearchCalibrationSessionsQuery(new ListQueryRequest(PageSize: 100)), ct);
        return Json(page.Items.Select(s => new
        {
            id = s.Id, name = s.SessionName, reportingPeriodId = s.ReportingPeriodId, orgUnitId = s.OrgUnitId,
            facilitator = s.FacilitatorEmployeeId, scheduledAtUtc = s.ScheduledAtUtc,
            status = s.SessionStatus.ToString(), adjustments = s.Adjustments.Count
        }));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.CalibrationManage)]
    public async Task<IActionResult> CreateCalibrationJson([FromBody] CreateCalibrationSessionCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess ? Ok(new { ok = true, id = res.Value, message = "Calibration session scheduled." })
                             : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.CalibrationManage)]
    public async Task<IActionResult> StartCalibrationJson(long id, CancellationToken ct)
    {
        var res = await mediator.Send(new StartCalibrationSessionCommand(id), ct);
        return res.IsSuccess ? Ok(new { ok = true, message = "Session started." })
                             : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.CalibrationManage)]
    public async Task<IActionResult> AddCalibrationAdjustmentJson([FromBody] AddCalibrationAdjustmentCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess ? Ok(new { ok = true, message = "Adjustment recorded and applied to the evaluation." })
                             : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.CalibrationManage)]
    public async Task<IActionResult> CompleteCalibrationJson([FromBody] CompleteCalibrationSessionCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess ? Ok(new { ok = true, message = "Session completed; adjustments are locked." })
                             : BadRequest(new { ok = false, error = res.Error });
    }
}
