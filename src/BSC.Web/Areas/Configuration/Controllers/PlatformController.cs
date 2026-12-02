using BSC.Application.Abstractions;
using BSC.Application.Analytics;
using BSC.Application.Platform;
using BSC.Domain.Governance;
using BSC.Infrastructure.Security;
using BSC.Shared;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace BSC.Web.Areas.Configuration.Controllers;

[Area("Configuration")]
[BscAccessGuard]
public sealed class PlatformController(
    IMediator mediator,
    IFeatureFlagService featureFlags,
    IOutboxProcessor outboxProcessor) : Controller
{
    [BscPermission(BscPermissions.PlatformFlagsManage)]
    public async Task<IActionResult> Index(CancellationToken ct = default)
    {
        var flags = await mediator.Send(new ListFeatureFlagsQuery(), ct);
        var clients = await mediator.Send(new ListApiClientsQuery(), ct);
        ViewBag.Flags = flags;
        ViewBag.ApiClients = clients;
        ViewBag.PendingOutbox = await mediator.Send(new ListPendingOutboxQuery(50), ct);
        return View();
    }

    [HttpGet]
    [BscPermission(BscPermissions.PlatformFlagsManage)]
    public async Task<IActionResult> FlagsJson(CancellationToken ct = default) =>
        Json((await mediator.Send(new ListFeatureFlagsQuery(), ct)).Select(f => new
        {
            key = f.FeatureKey, description = f.Description, isEnabled = f.IsEnabled,
            rollout = f.RolloutPercentage, allowedRolesCsv = f.AllowedRolesCsv, updatedAtUtc = f.UpdatedAtUtc
        }));

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.PlatformFlagsManage)]
    public async Task<IActionResult> SaveFlagJson([FromBody] UpsertFeatureFlagCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, id = res.Value, message = $"Feature flag '{cmd.FeatureKey}' saved." })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpGet]
    public async Task<IActionResult> FlagEnabledJson(string key, CancellationToken ct = default) =>
        Json(new { key, enabled = await featureFlags.IsEnabledAsync(key, ct) });

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.PlatformApiClientsManage)]
    public async Task<IActionResult> IssueApiClientJson([FromBody] IssueApiClientCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new { ok = true, message = "API client issued. Copy the key now: it is shown only once.", rawKey = res.Value!.RawKey, id = res.Value!.Id })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.PlatformApiClientsManage)]
    public async Task<IActionResult> RevokeApiClientJson(long id, CancellationToken ct)
    {
        var res = await mediator.Send(new RevokeApiClientCommand(id), ct);
        return res.IsSuccess ? Ok(new { ok = true, message = "API client revoked." })
                             : BadRequest(new { ok = false, error = res.Error });
    }

    // --- HRIS ------------------------------------------------------------------

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.PlatformHrisSync)]
    public async Task<IActionResult> IngestHrisJson([FromBody] IngestHrisSnapshotCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return res.IsSuccess
            ? Ok(new
            {
                ok = true,
                message = $"HRIS ingest: {res.Value!.SnapshotsIngested} snapshot(s) stored, {res.Value!.Failures} rejected.",
                data = res.Value
            })
            : BadRequest(new { ok = false, error = res.Error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.PlatformHrisSync)]
    public async Task<IActionResult> ApplyHrisJson(CancellationToken ct)
    {
        var res = await mediator.Send(new ApplyHrisSnapshotsCommand(), ct);
        return res.IsSuccess
            ? Ok(new
            {
                ok = true,
                message = $"HRIS apply: {res.Value!.EmployeesCreated} created, {res.Value!.EmployeesUpdated} updated, {res.Value!.OrgUnitsCreated} org unit(s) created, {res.Value!.Failures} failure(s)."
            })
            : BadRequest(new { ok = false, error = res.Error });
    }

    // --- Outbox -----------------------------------------------------------------

    [HttpGet]
    [BscPermission(BscPermissions.PlatformOutboxView)]
    public async Task<IActionResult> OutboxJson(CancellationToken ct = default)
    {
        var pending = await mediator.Send(new ListPendingOutboxQuery(100), ct);
        return Json(pending.Select(m => new
        {
            id = m.Id, eventType = m.EventType, occurredAtUtc = m.OccurredAtUtc,
            retryCount = m.RetryCount, lastError = m.LastError
        }));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.PlatformOutboxView)]
    public async Task<IActionResult> RunOutboxSweepJson(CancellationToken ct)
    {
        var result = await outboxProcessor.ProcessPendingAsync(100, ct);
        return Ok(new { ok = true, message = $"Outbox sweep: {result.Processed} processed, {result.Failed} failed, {result.StillPending} pending." });
    }

    // --- Analytics: risk / anomalies / what-if / ask --------------------------------

    [HttpGet]
    [BscPermission(BscPermissions.AnalyticsRiskView)]
    public async Task<IActionResult> KpiRiskJson(long? orgUnitId = null, CancellationToken ct = default) =>
        Json(await mediator.Send(new ForecastKpiRiskQuery(orgUnitId), ct));

    [HttpGet]
    [BscPermission(BscPermissions.AnalyticsRiskView)]
    public async Task<IActionResult> AnomaliesJson(long? orgUnitId = null, decimal zThreshold = 2.0m, CancellationToken ct = default) =>
        Json(await mediator.Send(new DetectSubmissionAnomaliesQuery(orgUnitId, zThreshold), ct));

    [HttpGet]
    [BscPermission(BscPermissions.AnalyticsWhatIf)]
    public async Task<IActionResult> WhatIfJson(long orgUnitId, long reportingPeriodId, CancellationToken ct = default)
    {
        try
        {
            var result = await mediator.Send(new WhatIfScenarioQuery(orgUnitId, reportingPeriodId), ct);
            return Json(result);
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { ok = false, error = ex.Message });
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.AnalyticsNaturalLanguage)]
    public async Task<IActionResult> AskJson([FromBody] AskBusinessQuestionQuery cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        return Ok(new
        {
            ok = true,
            intent = res.InterpretedIntent,
            answer = res.Answer,
            understood = res.Understood,
            parameters = res.Parameters,
            suggestedFollowUp = res.SuggestedFollowUp
        });
    }
}

