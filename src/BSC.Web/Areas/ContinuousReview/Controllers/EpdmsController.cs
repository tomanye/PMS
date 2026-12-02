using BSC.Application.Abstractions;
using BSC.Application.ContinuousReview;
using BSC.Domain.ContinuousReview;
using BSC.Infrastructure.Security;
using BSC.Shared;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace BSC.Web.Areas.ContinuousReview.Controllers;

public sealed record EpdmsRecordVm(
    long Id,
    string EmployeeId,
    long OrgUnitId,
    EpdmsCadence Cadence,
    int CalendarYear,
    int CalendarMonth,
    int FiscalQuarter,
    string DeliverableTitle,
    decimal PlannedValue,
    decimal ActualValue,
    decimal AchievementPercent,
    bool IsLowPerformed,
    bool SignedByEmployee,
    string? CoachingNotes);

public sealed record EpdmsIndexVm(IReadOnlyList<EpdmsRecordVm> Records);

[Area("ContinuousReview")]
[BscAccessGuard]
[BscPermission(BscPermissions.EpdmsRead)]
public sealed class EpdmsController(
    IMediator mediator,
    IEpdmsRepository repo,
    IBscReadRepository readRepo,
    ICurrentUserContext currentUser) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        ViewBag.OrgUnits = await readRepo.GetOrgUnitsAsync(ct);
        var list = await repo.ListByEmployeeAsync(
            currentUser.HasUnrestrictedEnterpriseScope ? null : currentUser.EmployeeId.Value, ct);
        var vms = list.Select(r => new EpdmsRecordVm(
            r.Id, r.EmployeeId, r.OrgUnitId, r.Cadence, r.CalendarYear, r.CalendarMonth,
            r.FiscalQuarter, r.DeliverableTitle, r.PlannedValue, r.ActualValue,
            r.AchievementPercent, r.IsLowPerformed, r.SignedByEmployee, r.CoachingNotes)).ToList();
        return View(new EpdmsIndexVm(vms));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.EpdmsCreate)]
    public async Task<IActionResult> RecordCheckIn(RecordMonthlyEpdmsCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess ? "Monthly/Quarterly EPDMS check-in recorded." : res.Error;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.EpdmsUpdate)]
    public async Task<IActionResult> SignCheckIn(long recordId, CancellationToken ct)
    {
        var res = await mediator.Send(new SignEpdmsByEmployeeCommand(recordId), ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess ? "EPDMS check-in signed." : res.Error;
        return RedirectToAction(nameof(Index));
    }
}
