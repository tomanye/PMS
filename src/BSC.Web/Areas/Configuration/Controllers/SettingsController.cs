using BSC.Application.Abstractions;
using BSC.Application.Configuration;
using BSC.Application.Organization;
using BSC.Application.Scorecard;
using BSC.Domain.Configuration;
using BSC.Domain.Governance;
using BSC.Domain.Organization;
using BSC.Domain.Scorecard;
using BSC.Infrastructure.Persistence;
using BSC.Infrastructure.Security;
using BSC.Shared;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace BSC.Web.Areas.Configuration.Controllers;

public sealed record RoleMatrixRowVm(string RoleName, string ScopeDescription, bool CanApprovePlans, bool CanConfigureSettings, bool CanManageCascading);

public sealed record EnterpriseSettingsIndexVm(
    EnterpriseSettingsDto Settings,
    IReadOnlyList<OrgUnit> OrgUnits,
    IReadOnlyList<Employee> Employees,
    long SelectedStrategyMapId,
    IReadOnlyList<StrategyMap> StrategyMaps,
    IReadOnlyList<PerspectiveWeightDto> PerspectiveWeights,
    IReadOnlyList<EthiopianMonthMetadata> EthiopianMonths,
    IReadOnlyList<EthiopianHolidayConfig> Holidays,
    IReadOnlyList<ReportingPeriod> ReportingPeriods,
    IReadOnlyList<PlanningCycleDto> PlanningCycles,
    IReadOnlyList<WindowGate> WindowGates,
    IReadOnlyList<RoleMatrixRowVm> RoleMatrix,
    IReadOnlyList<AuditLogEntry> AuditLogs,
    IReadOnlyList<PlanImportBatch> ImportBatches,
    EthiopianDateValue TodayEthiopian,
    DateOnly TodayGregorian);

[Area("Configuration")]
[BscAccessGuard]
public sealed class SettingsController(
    IMediator mediator,
    IBscReadRepository readRepo,
    IOrganizationRepository orgRepo,
    IStrategyMapAndObjectiveRepository mapRepo,
    RoleManager<ApplicationRole> roleManager,
    IOrgScopeAccessService orgScope) : Controller
{
    [BscPermission(BscPermissions.SettingsRead, BscPermissions.OrganizationRead)]
    public async Task<IActionResult> Index(long? strategyMapId = null, string? activeTab = null, CancellationToken ct = default)
    {
        var settings = await mediator.Send(new GetEnterpriseSettingsQuery(), ct);
        var orgUnits = await readRepo.GetOrgUnitsAsync(ct);
        var employees = await readRepo.GetEmployeesAsync(ct);
        var mapsPage = await mapRepo.SearchStrategyMapsAsync(new ListQueryRequest(PageSize: 100), null, ct);
        var maps = mapsPage.Items;
        var selectedMapId = strategyMapId
            ?? maps.FirstOrDefault(m => m.MapCode == "PLAN-2019-MAP")?.Id
            ?? maps.FirstOrDefault()?.Id
            ?? 0L;

        var weights = selectedMapId > 0
            ? await mediator.Send(new GetPerspectiveWeightsQuery(selectedMapId, null), ct)
            : BscBilingualCatalog.Perspectives.Values
                .OrderBy(p => p.Kind)
                .Select(p => new PerspectiveWeightDto(0, 0, p.Kind, p.AmharicName, p.EnglishName, p.DefaultWeightPercent, true))
                .ToList();

        var holidays = await mediator.Send(new GetEthiopianHolidaysQuery(), ct);
        var periods = await readRepo.GetReportingPeriodsAsync(ct);
        var cycles = await mediator.Send(new GetPlanningCyclesQuery(), ct);
        var gates = await mediator.Send(new GetWindowGatesQuery(), ct);
        var auditLogs = await mediator.Send(new GetRecentAuditLogsQuery(50), ct);
        var importBatches = await mediator.Send(new GetPlanImportBatchesQuery(), ct);

        var roleNames = roleManager.Roles.Select(r => r.Name!).OrderBy(n => n).ToList();
        var roleMatrix = roleNames.Select(name => new RoleMatrixRowVm(
            name,
            name switch
            {
                PmsRoles.SuperAdmin => "Unrestricted Enterprise Root Administration",
                PmsRoles.CorporateHr => "Enterprise Strategy, Eligibility, Settings & Appraisals",
                PmsRoles.CorporateVp => "Corporate Executive Review & Multi-Directorate Approval",
                PmsRoles.Director => "Directorate Scorecard, Cascading & KPI Sign-Off",
                PmsRoles.Manager or PmsRoles.BranchManager => "Department / Branch Scorecard & Actual Verification",
                PmsRoles.TeamLeader => "Team Execution, EPDMS Check-Ins & Individual Cascading",
                PmsRoles.DivisionalHrMgmt or PmsRoles.DivisionalHrNonMgmt => "Divisional HR Eligibility & Audit Support",
                _ => "Individual KPI Actual Submission & Self-Appraisal"
            },
            CanApprovePlans: name is PmsRoles.SuperAdmin or PmsRoles.CorporateHr or PmsRoles.CorporateVp or PmsRoles.Director,
            CanConfigureSettings: name is PmsRoles.SuperAdmin or PmsRoles.CorporateHr,
            CanManageCascading: name is PmsRoles.SuperAdmin or PmsRoles.CorporateHr or PmsRoles.CorporateVp or PmsRoles.Director or PmsRoles.Manager or PmsRoles.BranchManager
        )).ToList();

        var todayGc = DateOnly.FromDateTime(DateTime.UtcNow);
        var todayEc = EthiopianCalendarEngine.ToEthiopian(todayGc);
        ViewBag.ActiveTab = activeTab ?? "0";

        return View(new EnterpriseSettingsIndexVm(
            settings,
            orgUnits,
            employees,
            selectedMapId,
            maps,
            weights,
            BscBilingualCatalog.EthiopianMonths,
            holidays,
            periods,
            cycles,
            gates,
            roleMatrix,
            auditLogs,
            importBatches,
            todayEc,
            todayGc));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.SettingsManageSettings)]
    public async Task<IActionResult> SaveSettings(UpdateEnterpriseSettingsCommand cmd, string? activeTab = null, CancellationToken ct = default)
    {
        var res = await mediator.Send(cmd, ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess
            ? "Enterprise settings & Ethiopian calendar rules saved."
            : res.Error;
        return RedirectToAction(nameof(Index), new { activeTab });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.SettingsManageSettings)]
    public async Task<IActionResult> UpdatePerspectiveWeights(UpdatePerspectiveWeightsCommand cmd, CancellationToken ct = default)
    {
        var res = await mediator.Send(cmd, ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess
            ? "BSC four-perspective weights (100% total) updated."
            : res.Error;
        return RedirectToAction(nameof(Index), new { strategyMapId = cmd.StrategyMapId, activeTab = "1" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.SettingsManageSettings)]
    public async Task<IActionResult> AddHoliday(AddEthiopianHolidayCommand cmd, CancellationToken ct = default)
    {
        var res = await mediator.Send(cmd, ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess
            ? "Ethiopian calendar holiday added."
            : res.Error;
        return RedirectToAction(nameof(Index), new { activeTab = "3" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.SettingsManageSettings)]
    public async Task<IActionResult> DeleteHoliday(long holidayId, CancellationToken ct = default)
    {
        var res = await mediator.Send(new DeleteEthiopianHolidayCommand(holidayId), ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess
            ? "Ethiopian holiday removed."
            : res.Error;
        return RedirectToAction(nameof(Index), new { activeTab = "3" });
    }

    [HttpGet]
    [BscPermission(BscPermissions.SettingsRead, BscPermissions.OrganizationRead)]
    public IActionResult ConvertDate(DateOnly? gregorianDate = null, int? ethYear = null, int? ethMonth = null, int? ethDay = null)
    {
        if (gregorianDate.HasValue)
        {
            var ec = EthiopianCalendarEngine.ToEthiopian(gregorianDate.Value);
            return Json(new
            {
                direction = "GC_TO_EC",
                gregorian = gregorianDate.Value.ToString("yyyy-MM-dd"),
                ethiopianNumeric = $"{ec.Day}/{ec.Month}/{ec.Year} ዓ.ም",
                ethiopianAmharic = $"{ec.AmharicMonthName} {ec.Day}፣ {ec.Year} ዓ.ም",
                ethiopianEnglish = $"{ec.EnglishMonthName} {ec.Day}, {ec.Year} EC",
                isLeapYear = ec.IsLeapYear,
                pagumeDays = EthiopianCalendarEngine.GetDaysInEthiopianMonth(ec.Year, 13),
                fiscalQuarter = $"Q{ec.FiscalQuarter}"
            });
        }

        if (ethYear.HasValue && ethMonth.HasValue && ethDay.HasValue)
        {
            var clampedMonth = Math.Clamp(ethMonth.Value, 1, 13);
            var maxDays = EthiopianCalendarEngine.GetDaysInEthiopianMonth(ethYear.Value, clampedMonth);
            var clampedDay = Math.Clamp(ethDay.Value, 1, maxDays);
            var gc = EthiopianCalendarEngine.ToGregorian(ethYear.Value, clampedMonth, clampedDay);
            var ec = EthiopianCalendarEngine.ToEthiopian(gc);
            return Json(new
            {
                direction = "EC_TO_GC",
                gregorian = gc.ToString("yyyy-MM-dd"),
                ethiopianNumeric = $"{ec.Day}/{ec.Month}/{ec.Year} ዓ.ም",
                ethiopianAmharic = $"{ec.AmharicMonthName} {ec.Day}፣ {ec.Year} ዓ.ም",
                ethiopianEnglish = $"{ec.EnglishMonthName} {ec.Day}, {ec.Year} EC",
                isLeapYear = ec.IsLeapYear,
                pagumeDays = EthiopianCalendarEngine.GetDaysInEthiopianMonth(ec.Year, 13),
                fiscalQuarter = $"Q{ec.FiscalQuarter}"
            });
        }

        return BadRequest(new { error = "Provide gregorianDate or ethYear/ethMonth/ethDay." });
    }

    // --- DevExpress 26.1 JSON CRUD Endpoints for Ethiopian Holidays ---
    [HttpGet]
    [BscPermission(BscPermissions.SettingsRead)]
    public async Task<IActionResult> HolidaysJson(CancellationToken ct = default)
    {
        var holidays = await mediator.Send(new GetEthiopianHolidaysQuery(), ct);
        var items = holidays.Select(h => new
        {
            h.Id,
            h.NameAm,
            h.NameEn,
            h.EthMonth,
            MonthName = BscBilingualCatalog.GetMonthAmharicName((EthiopianMonth)h.EthMonth),
            h.EthDay,
            h.IsPublicHoliday,
            h.Notes
        }).ToList();
        return Json(items);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.SettingsManageSettings)]
    public async Task<IActionResult> AddHolidayJson([FromBody] AddEthiopianHolidayCommand cmd, CancellationToken ct = default)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, id = res.Value, message = $"Ethiopian holiday '{cmd.NameEn}' added." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.SettingsManageSettings)]
    public async Task<IActionResult> UpdateHolidayJson([FromBody] UpdateEthiopianHolidayCommand cmd, CancellationToken ct = default)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "Ethiopian holiday updated." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.SettingsManageSettings)]
    public async Task<IActionResult> DeleteHolidayJson(long holidayId, CancellationToken ct = default)
    {
        var res = await mediator.Send(new DeleteEthiopianHolidayCommand(holidayId), ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "Ethiopian holiday removed." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    // --- DevExpress 26.1 JSON CRUD Endpoints for Org Structure (Tab 1 in SettingsView) ---
    [HttpGet]
    [BscPermission(BscPermissions.SettingsRead, BscPermissions.OrganizationRead)]
    public async Task<IActionResult> OrgUnitsJson(bool includeInactive = false, CancellationToken ct = default)
    {
        var allowedOrgIds = await orgScope.GetAccessibleOrgUnitIdsAsync(ct);
        var rawUnits = await orgRepo.ListOrgUnitsAsync(ct);
        var employees = await orgRepo.ListEmployeesAsync(ct);
        var unitLookup = rawUnits.ToDictionary(u => u.Id, u => u.Name);
        var empLookup = employees.ToDictionary(e => e.EmployeeId, e => e.FullName, StringComparer.OrdinalIgnoreCase);

        var items = rawUnits
            .Where(u => (includeInactive || u.Status == RecordStatus.Active)
                && (allowedOrgIds is null || allowedOrgIds.Contains(u.Id)))
            .OrderBy(u => (int)u.HierarchyLevel)
            .ThenBy(u => u.Code)
            .Select(u => new
            {
                u.Id,
                u.Code,
                u.Name,
                HierarchyLevel = (int)u.HierarchyLevel,
                LevelName = u.HierarchyLevel.ToString(),
                OrgUnitType = string.IsNullOrWhiteSpace(u.OrgUnitType) ? OrgUnitTypes.FromLevel(u.HierarchyLevel) : u.OrgUnitType,
                u.ParentId,
                ParentName = u.ParentId.HasValue ? unitLookup.GetValueOrDefault(u.ParentId.Value, $"Unit #{u.ParentId.Value}") : "Top Level",
                u.CostCenter,
                u.HeadEmployeeId,
                HeadEmployeeName = !string.IsNullOrWhiteSpace(u.HeadEmployeeId) ? empLookup.GetValueOrDefault(u.HeadEmployeeId, u.HeadEmployeeId) : "Unassigned",
                u.Location,
                u.IsBranch,
                IsActive = u.Status == RecordStatus.Active
            })
            .ToList();

        return Json(items);
    }

    [HttpGet]
    [BscPermission(BscPermissions.SettingsRead, BscPermissions.OrganizationRead)]
    public async Task<IActionResult> GetOrgUnitJson(long id, CancellationToken ct = default)
    {
        if (!await orgScope.CanAccessOrgUnitAsync(id, ct))
        {
            return Forbid();
        }
        var dto = await mediator.Send(new GetOrgUnitEditQuery(id), ct);
        return dto is null ? NotFound(new { ok = false, error = "Organizational unit not found." }) : Json(dto);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.OrganizationCreate)]
    public async Task<IActionResult> CreateOrgUnitJson([FromBody] CreateOrgUnitCommand cmd, CancellationToken ct = default)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, id = res.Value, message = $"Organizational unit '{cmd.Code}' created." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.OrganizationUpdate)]
    public async Task<IActionResult> UpdateOrgUnitJson([FromBody] UpdateOrgUnitCommand cmd, CancellationToken ct = default)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "Organizational unit updated." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.OrganizationDelete)]
    public async Task<IActionResult> DeleteOrgUnitJson(long id, CancellationToken ct = default)
    {
        var res = await mediator.Send(new DeleteOrgUnitCommand(id), ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "Organizational unit deleted." })
            : BadRequest(new { ok = false, error = res.Error });
    }
}
