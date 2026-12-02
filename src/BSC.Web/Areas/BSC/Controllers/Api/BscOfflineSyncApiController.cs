using BSC.Application.Abstractions;
using BSC.Application.Experience;
using BSC.Application.KPI;
using BSC.Domain.ContinuousReview;
using BSC.Domain.Scorecard;
using BSC.Infrastructure.Security;
using BSC.Shared;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BSC.Web.Areas.BSC.Controllers.Api;

/// <summary>
/// Offline sync endpoints (api/v1): accepts batches captured while a mobile
/// device was disconnected, applies them idempotently through the same CQRS
/// handlers as the online flow, and reports sync metrics.
/// </summary>
[Area("BSC")]
[BscAccessGuard]
[Route("api/v1/offline-sync")]
public sealed class BscOfflineSyncApiController(
    IMediator mediator,
    IMetricsCollector metrics,
    ILogger<BscOfflineSyncApiController> logger) : ControllerBase
{
    public sealed record OfflineSyncBatchRequest(
        IReadOnlyList<OfflineKpiActualInput> KpiActuals,
        IReadOnlyList<OfflineCheckInInput> CheckIns);

    public sealed record OfflineKpiActualInput(
        long KpiDefinitionId, long ReportingPeriodId, decimal TargetValue, decimal? ActualValue,
        string? EvidenceNotes, DateOnly PeriodEndDate, long OrgUnitId);

    public sealed record OfflineCheckInInput(
        string? ManagerEmployeeId, long OrgUnitId, DateOnly CheckInDate, string PeriodLabel,
        int Mood, string WinsSummary, string ChallengesSummary, string? SupportNeeded);

    public sealed record OfflineSyncResultDto(int Applied, int Failed, IReadOnlyList<string> Errors);

    [HttpPost("batch")]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.KpiTrackingCreate)]
    [EnableRateLimiting("ApiWindow")]
    public async Task<IActionResult> SubmitBatch([FromBody] OfflineSyncBatchRequest batch, CancellationToken ct)
    {
        var errors = new List<string>();
        int applied = 0, failed = 0;

        foreach (var item in batch.KpiActuals ?? [])
        {
            try
            {
                var res = await mediator.Send(new SubmitKpiActualCommand(
                    item.KpiDefinitionId, item.ReportingPeriodId, item.TargetValue, item.ActualValue,
                    null, item.EvidenceNotes), ct);
                if (res.IsSuccess) { applied++; metrics.KpiRecordSubmitted(item.OrgUnitId); }
                else { failed++; errors.Add($"KPI {item.KpiDefinitionId}: {res.Error}"); }
            }
            catch (Exception ex)
            {
                failed++;
                errors.Add($"KPI {item.KpiDefinitionId}: {ex.Message}");
            }
        }

        foreach (var item in batch.CheckIns ?? [])
        {
            try
            {
                if (!Enum.IsDefined(typeof(CheckInMood), item.Mood)) { failed++; errors.Add("Check-in: invalid mood value"); continue; }
                var res = await mediator.Send(new SubmitCheckInCommand(
                    item.ManagerEmployeeId, item.OrgUnitId, item.CheckInDate, item.PeriodLabel,
                    (CheckInMood)item.Mood, item.WinsSummary, item.ChallengesSummary, item.SupportNeeded), ct);
                if (res.IsSuccess) applied++;
                else { failed++; errors.Add($"Check-in: {res.Error}"); }
            }
            catch (Exception ex)
            {
                failed++;
                errors.Add($"Check-in: {ex.Message}");
            }
        }

        metrics.OfflineSynced(applied);
        logger.LogInformation("Offline sync batch: {Applied} applied, {Failed} failed from {Ip}",
            applied, failed, HttpContext.Connection.RemoteIpAddress);
        return Ok(new OfflineSyncResultDto(applied, failed, errors));
    }

    [HttpPost("report")]
    [ValidateAntiForgeryToken]
    [BscPermission(BscPermissions.DashboardView)]
    public IActionResult Report([FromBody] Dictionary<string, int> payload)
    {
        if (payload.TryGetValue("synced", out var synced) && synced > 0)
            metrics.OfflineSynced(synced);
        return Ok(new { ok = true });
    }

    [HttpGet("status")]
    [BscPermission(BscPermissions.DashboardView)]
    public IActionResult Status() => Ok(new
    {
        ok = true,
        serverTimeUtc = DateTime.UtcNow,
        supportsOfflineCapture = true,
        queueableEndpoints = new[] { "KpiTracking/SaveRecordJson", "KpiTracking/CreateJson", "Experience/SubmitCheckInJson", "Engagement/CommentJson" }
    });
}

