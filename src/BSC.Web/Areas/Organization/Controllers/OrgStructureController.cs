using BSC.Application.Abstractions;
using BSC.Application.Organization;
using BSC.Domain.Organization;
using BSC.Infrastructure.Security;
using BSC.Shared;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace BSC.Web.Areas.Organization.Controllers;

public sealed record OrgUnitVm(long Id, string Code, string Name, OrgHierarchyLevel HierarchyLevel, long? ParentId, string CostCenter, string? HeadEmployeeId, string Location, bool IsBranch);
public sealed record EmployeeVm(
    string EmployeeId,
    string FullName,
    string Email,
    string JobTitle,
    long OrgUnitId,
    string OrgUnitName,
    string CostCenter,
    string? SupervisorId,
    OrgHierarchyLevel HierarchyLevel,
    EmployeeLifecycleStatus LifecycleStatus = EmployeeLifecycleStatus.Active,
    DateOnly? HireDate = null,
    DateOnly? SeparationDate = null,
    DateOnly? LeaveStartDate = null,
    DateOnly? LeaveEndDate = null);
public sealed record OrgStructureIndexVm(string? Search, IReadOnlyList<OrgUnitVm> OrgUnits, IReadOnlyList<EmployeeVm> Employees);

[Area("Organization")]
[BscAccessGuard]
[BscPermission(BscPermissions.OrganizationRead)]
public sealed class OrgStructureController(
    IMediator mediator,
    IOrganizationRepository orgRepo,
    IOrgScopeAccessService orgScope) : Controller
{
    public async Task<IActionResult> Index(string? search = null, CancellationToken ct = default)
    {
        var allowedIds = await orgScope.GetAccessibleOrgUnitIdsAsync(ct);
        var rawUnits = await orgRepo.ListOrgUnitsAsync(ct);
        if (allowedIds is not null)
        {
            rawUnits = rawUnits.Where(u => allowedIds.Contains(u.Id)).ToList();
        }
        var rawEmployees = await orgRepo.ListEmployeesAsync(ct);
        if (allowedIds is not null)
        {
            rawEmployees = rawEmployees.Where(e => allowedIds.Contains(e.OrgUnitId)).ToList();
        }
        var unitLookup = rawUnits.ToDictionary(u => u.Id, u => u.Name);

        var filteredUnits = rawUnits
            .Where(u => string.IsNullOrWhiteSpace(search) ||
                        u.Code.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                        u.Name.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                        u.CostCenter.Contains(search, StringComparison.OrdinalIgnoreCase))
            .Select(u => new OrgUnitVm(u.Id, u.Code, u.Name, u.HierarchyLevel, u.ParentId, u.CostCenter, u.HeadEmployeeId, u.Location, u.IsBranch))
            .ToList();

        var filteredEmps = rawEmployees
            .Where(e => string.IsNullOrWhiteSpace(search) ||
                        e.EmployeeId.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                        e.FullName.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                        e.CostCenter.Contains(search, StringComparison.OrdinalIgnoreCase))
            .Select(e => new EmployeeVm(
                e.EmployeeId, e.FullName, e.Email, e.JobTitle, e.OrgUnitId,
                unitLookup.GetValueOrDefault(e.OrgUnitId, $"Unit #{e.OrgUnitId}"),
                e.CostCenter, e.SupervisorId, e.HierarchyLevel, e.LifecycleStatus,
                e.HireDate, e.SeparationDate, e.LeaveStartDate, e.LeaveEndDate))
            .ToList();

        return View(new OrgStructureIndexVm(search, filteredUnits, filteredEmps));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.OrganizationCreate)]
    public async Task<IActionResult> CreateOrgUnit(CreateOrgUnitCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess ? "Organizational unit created." : res.Error;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.OrganizationUpdate)]
    public async Task<IActionResult> UpdateHierarchy(UpdateOrgUnitHierarchyCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess ? "Organizational hierarchy updated." : res.Error;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.OrganizationCreate)]
    public async Task<IActionResult> ImportEmployees(ImportEmployeesCsvCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess
            ? $"Imported {res.Value!.ImportedCount} employees ({res.Value.SkippedDuplicateCount} duplicates skipped)."
            : res.Error;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.OrganizationCreate)]
    public async Task<IActionResult> ImportEmployeesCsvText(string csvLines, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(csvLines))
        {
            TempData["Error"] = "Paste at least one CSV employee row.";
            return RedirectToAction(nameof(Index));
        }

        var rows = new List<CsvEmployeeRow>();
        foreach (var rawLine in csvLines.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var cols = rawLine.Split(',').Select(c => c.Trim()).ToArray();
            if (cols.Length < 6) continue;
            if (!long.TryParse(cols[4], out var orgUnitId)) continue;
            var level = cols.Length >= 8 && Enum.TryParse<OrgHierarchyLevel>(cols[7], true, out var parsed)
                ? parsed
                : OrgHierarchyLevel.Individual;
            var sup = cols.Length >= 7 && !string.IsNullOrWhiteSpace(cols[6]) ? cols[6] : null;
            rows.Add(new CsvEmployeeRow(cols[0], cols[1], cols[2], cols[3], orgUnitId, cols[5], sup, level));
        }

        if (rows.Count == 0)
        {
            TempData["Error"] = "No valid rows parsed. Format: EmployeeId,FullName,Email,JobTitle,OrgUnitId,CostCenter,SupervisorId,Level";
            return RedirectToAction(nameof(Index));
        }

        var res = await mediator.Send(new ImportEmployeesCsvCommand(rows), ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess
            ? $"Imported {res.Value!.ImportedCount} employees ({res.Value.SkippedDuplicateCount} duplicates skipped, {res.Value.Errors.Count} errors)."
            : res.Error;
        return RedirectToAction(nameof(Index));
    }

    // --- DevExpress 26.1 JSON CRUD Endpoints ---
    [HttpGet]
    public async Task<IActionResult> OrgUnitsJson(CancellationToken ct = default)
    {
        var allowedIds = await orgScope.GetAccessibleOrgUnitIdsAsync(ct);
        var rawUnits = await orgRepo.ListOrgUnitsAsync(ct);
        var items = rawUnits
            .Where(u => u.Status == RecordStatus.Active && (allowedIds is null || allowedIds.Contains(u.Id)))
            .Select(u => new OrgUnitVm(u.Id, u.Code, u.Name, u.HierarchyLevel, u.ParentId, u.CostCenter, u.HeadEmployeeId, u.Location, u.IsBranch))
            .ToList();
        return Json(items);
    }

    [HttpGet]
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
    public async Task<IActionResult> CreateOrgUnitJson([FromBody] CreateOrgUnitCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, id = res.Value, message = $"Organizational unit '{cmd.Code}' created." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.OrganizationUpdate)]
    public async Task<IActionResult> UpdateOrgUnitJson([FromBody] UpdateOrgUnitCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "Organizational unit updated." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.OrganizationDelete)]
    public async Task<IActionResult> DeleteOrgUnitJson(long id, CancellationToken ct)
    {
        var res = await mediator.Send(new DeleteOrgUnitCommand(id), ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "Organizational unit deleted." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpGet]
    public async Task<IActionResult> EmployeesJson(CancellationToken ct = default)
    {
        var allowedIds = await orgScope.GetAccessibleOrgUnitIdsAsync(ct);
        var rawUnits = await orgRepo.ListOrgUnitsAsync(ct);
        var rawEmployees = await orgRepo.ListEmployeesAsync(ct);
        var unitLookup = rawUnits.ToDictionary(u => u.Id, u => u.Name);
        var items = rawEmployees
            .Where(e => e.Status == RecordStatus.Active && (allowedIds is null || allowedIds.Contains(e.OrgUnitId)))
            .Select(e => new EmployeeVm(
                e.EmployeeId, e.FullName, e.Email, e.JobTitle, e.OrgUnitId,
                unitLookup.GetValueOrDefault(e.OrgUnitId, $"Unit #{e.OrgUnitId}"),
                e.CostCenter, e.SupervisorId, e.HierarchyLevel, e.LifecycleStatus,
                e.HireDate, e.SeparationDate, e.LeaveStartDate, e.LeaveEndDate))
            .ToList();
        return Json(items);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.OrganizationCreate)]
    public async Task<IActionResult> CreateEmployeeJson([FromBody] CreateEmployeeCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, id = res.Value, message = $"Employee '{res.Value}' added." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.OrganizationUpdate)]
    public async Task<IActionResult> UpdateEmployeeJson([FromBody] UpdateEmployeeCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = $"Employee '{cmd.EmployeeId}' updated." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.OrganizationDelete)]
    public async Task<IActionResult> DeleteEmployeeJson(string employeeId, CancellationToken ct)
    {
        var res = await mediator.Send(new DeleteEmployeeCommand(employeeId), ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = $"Employee '{employeeId}' removed." })
            : BadRequest(new { ok = false, error = res.Error });
    }
}
