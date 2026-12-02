using System.Diagnostics;
using System.Diagnostics.Metrics;
using BSC.Application.Abstractions;
using BSC.Domain.ContinuousReview;
using BSC.Domain.Governance;
using BSC.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Context;

namespace BSC.Infrastructure.Observability;

// ---------------------------------------------------------------------------
// Health checks (custom, package-free: DB, Hangfire storage, distributed cache)
// ---------------------------------------------------------------------------

public sealed class DatabaseHealthCheck(BscDbContext db, ILogger<DatabaseHealthCheck> logger) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        try
        {
            var canConnect = await db.Database.CanConnectAsync(ct);
            return canConnect
                ? HealthCheckResult.Healthy("SQL Server reachable; EF model OK")
                : HealthCheckResult.Degraded("SQL Server connection could not be established");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Database health check failed");
            return HealthCheckResult.Unhealthy("Database health check threw an exception", ex);
        }
    }
}

public sealed class DistributedCacheHealthCheck(IDistributedCache? cache) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        if (cache is null) return HealthCheckResult.Healthy("No distributed cache configured (in-memory fallback)");
        try
        {
            var probeKey = "bsc:health:probe";
            await cache.SetStringAsync(probeKey, DateTime.UtcNow.ToString("O"),
                new Microsoft.Extensions.Caching.Distributed.DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(30)
                }, ct);
            var roundtrip = await cache.GetAsync(probeKey, ct);
            return roundtrip is { Length: > 0 }
                ? HealthCheckResult.Healthy("Distributed cache round-trip OK")
                : HealthCheckResult.Degraded("Distributed cache write succeeded but read returned empty");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Degraded("Distributed cache unavailable; falling back to memory", ex);
        }
    }
}

public sealed class HangfireStorageHealthCheck(Hangfire.JobStorage storage) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        try
        {
            var monitoring = Hangfire.JobStorage.Current.GetMonitoringApi();
            var queueDepth = monitoring.EnqueuedCount("default");
            return Task.FromResult(HealthCheckResult.Healthy($"Hangfire storage OK; default queue depth {queueDepth}"));
        }
        catch (Exception ex)
        {
            return Task.FromResult(HealthCheckResult.Unhealthy("Hangfire storage unreachable", ex));
        }
    }
}

// ---------------------------------------------------------------------------
// Correlation ID propagation (request header → response header → log scope)
// ---------------------------------------------------------------------------

public sealed class CorrelationIdMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Correlation-Id";

    public async Task InvokeAsync(HttpContext context, ILogger<CorrelationIdMiddleware> logger)
    {
        var correlationId = context.Request.Headers[HeaderName].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(correlationId))
            correlationId = context.TraceIdentifier;

        context.Items[HeaderName] = correlationId;
        context.Response.Headers[HeaderName] = correlationId;
        context.Features.Set(new CorrelationIdFeature(correlationId));

        using (LogContext.PushProperty("CorrelationId", correlationId))
        using (LogContext.PushProperty("UserAgent", context.Request.Headers.UserAgent.ToString()))
        {
            await next(context);
        }
    }
}

public sealed record CorrelationIdFeature(string CorrelationId);

// ---------------------------------------------------------------------------
// Business metrics (exposed via OpenTelemetry when enabled; always usable)
// ---------------------------------------------------------------------------

public sealed class BscBusinessMetrics : IDisposable
{
    public const string MeterName = "BSC.Enterprise";
    private readonly Meter _meter = new(MeterName, "1.0.0");

    public Counter<long> ApprovalsSubmitted { get; }
    public Counter<long> ApprovalsCompleted { get; }
    public Counter<long> KpiRecordsSubmitted { get; }
    public Counter<long> CheckInsSubmitted { get; }
    public Counter<long> OfflineSyncItems { get; }
    public Counter<long> BranchTargetsBulkAssigned { get; }
    public Histogram<long> ApprovalLevelDurationHours { get; }

    public BscBusinessMetrics()
    {
        ApprovalsSubmitted = _meter.CreateCounter<long>("bsc.approvals.submitted", description: "Approval requests submitted");
        ApprovalsCompleted = _meter.CreateCounter<long>("bsc.approvals.completed", description: "Approval requests completed");
        KpiRecordsSubmitted = _meter.CreateCounter<long>("bsc.kpi.records_submitted", description: "KPI performance records submitted");
        CheckInsSubmitted = _meter.CreateCounter<long>("bsc.checkins.submitted", description: "Continuous check-ins submitted");
        OfflineSyncItems = _meter.CreateCounter<long>("bsc.offline.sync_items", description: "Offline-captured records synced");
        BranchTargetsBulkAssigned = _meter.CreateCounter<long>("bsc.branches.bulk_targets", description: "Bulk branch target assignments");
        ApprovalLevelDurationHours = _meter.CreateHistogram<long>("bsc.approvals.level_duration_hours", unit: "h",
            description: "Hours a level waited before decision");
    }

    public void Dispose() => _meter.Dispose();
}

/// <summary>Application-layer metric facade so handlers don't depend on the Meter directly.</summary>
public sealed class MetricsCollector(BscBusinessMetrics metrics) : IMetricsCollector
{
    public void ApprovalSubmitted(ApprovalSubjectType subjectType, int levels) =>
        metrics.ApprovalsSubmitted.Add(1, new KeyValuePair<string, object?>("subject", subjectType.ToString()), new KeyValuePair<string, object?>("levels", levels));
    public void ApprovalCompleted(ApprovalSubjectType subjectType, string outcome) =>
        metrics.ApprovalsCompleted.Add(1, new KeyValuePair<string, object?>("subject", subjectType.ToString()), new KeyValuePair<string, object?>("outcome", outcome));
    public void KpiRecordSubmitted(long orgUnitId) =>
        metrics.KpiRecordsSubmitted.Add(1, new KeyValuePair<string, object?>("orgUnit", orgUnitId));
    public void CheckInSubmitted(CheckInMood mood) =>
        metrics.CheckInsSubmitted.Add(1, new KeyValuePair<string, object?>("mood", mood.ToString()));
    public void OfflineSynced(int count) => metrics.OfflineSyncItems.Add(count);
    public void BulkTargetsAssigned(int kpis) => metrics.BranchTargetsBulkAssigned.Add(kpis);
    public void ApprovalLevelWaited(long hours) => metrics.ApprovalLevelDurationHours.Record(Math.Max(0, hours));
}
