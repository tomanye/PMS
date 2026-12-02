using BSC.Application.Abstractions;
using BSC.Application.Cascading;
using BSC.Application.KPI;
using BSC.Infrastructure.Security;
using BSC.Shared;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BSC.Web.Areas.BSC.Controllers.Api;

[ApiController]
[Authorize]
[BscPermission(BscPermissions.DashboardView)]
[Route("api/v1/dashboards")]
public sealed class BscDashboardApiController(
    IMediator mediator,
    ICurrentUserContext currentUser,
    IOrgScopeAccessService orgScope) : ControllerBase
{
    [HttpGet("kpi-trend/{kpiId:long}")]
    [BscPermission(BscPermissions.DashboardView, BscPermissions.KpisRead)]
    public async Task<ActionResult<KpiTrendDashboardDto>> GetKpiTrend(long kpiId, CancellationToken ct) =>
        Ok(await mediator.Send(new GetKpiTrendDashboardQuery(kpiId), ct));

    [HttpGet("organizational")]
    [BscPermission(BscPermissions.DashboardViewAll, BscPermissions.DashboardAdmin)]
    public async Task<ActionResult<OrganizationalDashboardDto>> GetOrganizationalDashboard(
        [FromQuery] long? reportingPeriodId,
        [FromQuery] PerspectiveKind? perspective,
        CancellationToken ct) =>
        Ok(await mediator.Send(new GetOrganizationalDashboardQuery(reportingPeriodId, perspective), ct));

    [HttpGet("branch/{branchOrgUnitId:long}")]
    [BscPermission(BscPermissions.DashboardView)]
    public async Task<ActionResult<BranchDashboardDto>> GetBranchDashboard(
        long branchOrgUnitId,
        [FromQuery] long? reportingPeriodId,
        CancellationToken ct)
    {
        if (!await orgScope.CanAccessOrgUnitAsync(branchOrgUnitId, ct))
            return Forbid();

        return Ok(await mediator.Send(new GetBranchDashboardQuery(branchOrgUnitId, reportingPeriodId), ct));
    }

    [HttpGet("individual")]
    [BscPermission(BscPermissions.DashboardView)]
    public async Task<ActionResult<IndividualDashboardDto>> GetIndividualDashboard(
        [FromQuery] string? employeeId,
        [FromQuery] long? reportingPeriodId,
        CancellationToken ct)
    {
        var targetId = string.IsNullOrWhiteSpace(employeeId) ? currentUser.EmployeeId.Value : employeeId.Trim();
        if (!await orgScope.CanAccessEmployeeAsync(targetId, ct))
            return Forbid();

        return Ok(await mediator.Send(new GetIndividualDashboardQuery(targetId, reportingPeriodId), ct));
    }

    [HttpGet("cascading-tree")]
    [BscPermission(BscPermissions.DashboardView, BscPermissions.CascadingRead)]
    public async Task<ActionResult<CascadingTreeOverviewDto>> GetCascadingTree(
        [FromQuery] long? orgUnitId,
        [FromQuery] PerspectiveKind? perspective,
        [FromQuery] long? reportingPeriodId,
        [FromQuery] bool branchesOnly = false,
        CancellationToken ct = default) =>
        Ok(await mediator.Send(new GetHierarchicalTreeQuery(orgUnitId, perspective, reportingPeriodId, branchesOnly), ct));
}
