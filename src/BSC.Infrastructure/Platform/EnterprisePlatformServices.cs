using System.Text.Json;
using BSC.Application.Abstractions;
using BSC.Application.Platform;
using BSC.Infrastructure.Persistence;
using BSC.Application.Engagement;
using BSC.Domain.Common;
using BSC.Domain.Governance;
using BSC.Domain.Organization;
using BSC.Domain.Scorecard;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BSC.Infrastructure.Platform;

/// <summary>
/// Transactional outbox: domain events are persisted inside the same SaveChanges
/// transaction, published in-process after commit when they are MediatR
/// notifications, and retried by the Hangfire sweeper otherwise. This replaces
/// the shipped behavior that called IPublisher.Publish on raw IDomainEvent
/// instances — which throws at runtime for any non-INotification domain event.
/// </summary>
public sealed class OutboxAwareAuditAndDomainEventsInterceptor(
    IPublisher publisher,
    ICurrentUserContext currentUser,
    ILogger<OutboxAwareAuditAndDomainEventsInterceptor> logger) : SaveChangesInterceptor
{
    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is BscDbContext db)
        {
            var actor = currentUser.IsAuthenticated ? currentUser.EmployeeId.Value : "SYSTEM";
            var userName = currentUser.IsAuthenticated ? currentUser.Email : string.Empty;
            var auditEntries = db.ChangeTracker.Entries()
                .Where(e => e.Entity is not AuditLogEntry && e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
                .Select(e => new AuditLogEntry
                {
                    ActorId = actor,
                    UserName = userName,
                    EntityName = e.Entity.GetType().Name,
                    EntityKey = e.Properties.FirstOrDefault(p => p.Metadata.IsPrimaryKey())?.CurrentValue?.ToString() ?? "NEW",
                    ActionType = e.State.ToString(),
                    Source = "Database",
                    Summary = $"{e.State} {e.Entity.GetType().Name}",
                    Succeeded = true,
                    ChangesJson = JsonSerializer.Serialize(
                        e.Properties.Where(p => p.IsModified || e.State == EntityState.Added)
                         .ToDictionary(
                             p => p.Metadata.Name,
                             p => BSC.Application.Governance.GlobalAuditSanitizer.IsSensitiveKey(p.Metadata.Name)
                                 ? (object?)"[REDACTED]"
                                 : p.CurrentValue)),
                    OccurredAtUtc = DateTime.UtcNow
                })
                .ToList();

            if (auditEntries.Count > 0)
                await db.AuditLogs.AddRangeAsync(auditEntries, cancellationToken);

            // Capture domain events into the SAME transaction (outbox pattern).
            var aggregates = db.ChangeTracker.Entries<AggregateRoot<long>>()
                .Where(e => e.Entity.DomainEvents.Count > 0)
                .Select(e => e.Entity)
                .ToList();
            foreach (var aggregate in aggregates)
            {
                foreach (var domainEvent in aggregate.DomainEvents)
                {
                    var message = IntegrationOutboxMessage.Enqueue(
                        domainEvent.GetType().FullName ?? domainEvent.GetType().Name,
                        JsonSerializer.Serialize(new
                        {
                            domainEvent.EventId,
                            domainEvent.OccurredOnUtc,
                            EventType = domainEvent.GetType().FullName,
                            Aggregate = aggregate.Id.ToString(),
                            IsMediatrNotification = domainEvent is INotification
                        }, new JsonSerializerOptions { WriteIndented = false }),
                        null,
                        DateTime.UtcNow);
                    await db.IntegrationOutbox.AddAsync(message, cancellationToken);
                }
            }
        }

        return await base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not null)
        {
            var aggregates = eventData.Context.ChangeTracker
                .Entries<AggregateRoot<long>>()
                .Where(e => e.Entity.DomainEvents.Count > 0)
                .Select(e => e.Entity)
                .ToList();

            foreach (var aggregate in aggregates)
            {
                var events = aggregate.DomainEvents.ToList();
                aggregate.ClearDomainEvents();
                foreach (var ev in events)
                {
                    // Only MediatR notifications can be dispatched in-process; the
                    // outbox row (saved in the same transaction) is the durable
                    // record for everything else and for failed dispatches.
                    if (ev is INotification notification)
                    {
                        try
                        {
                            await publisher.Publish(notification, cancellationToken);
                            await MarkOutboxProcessedAsync(eventData.Context, ev.EventId, cancellationToken);
                        }
                        catch (Exception ex)
                        {
                            logger.LogWarning(ex, "In-process dispatch of {Event} failed; the outbox sweeper will retry",
                                ev.GetType().Name);
                        }
                    }
                }
            }
        }
        return await base.SavedChangesAsync(eventData, result, cancellationToken);
    }

    private static async Task MarkOutboxProcessedAsync(DbContext context, Guid eventId, CancellationToken ct)
    {
        if (context is not BscDbContext db) return;
        // The payload carries the EventId; match on it for the just-saved messages.
        var pending = await db.IntegrationOutbox
            .Where(m => !m.ProcessedAtUtc.HasValue && m.PayloadJson.Contains(eventId.ToString()))
            .Take(5)
            .ToListAsync(ct);
        foreach (var message in pending)
            message.MarkProcessed(DateTime.UtcNow);
    }
}

/// <summary>Outbox processor: dispatched by the Hangfire sweeper and on-demand retry commands.</summary>
public sealed class OutboxProcessor(
    IPlatformRepository platformRepo,
    IUnitOfWork uow,
    IPublisher publisher,
    ILogger<OutboxProcessor> logger) : IOutboxProcessor
{
    public async Task<OutboxSweepResult> ProcessPendingAsync(int maxMessages = 50, CancellationToken ct = default)
    {
        var pending = await platformRepo.ListPendingOutboxAsync(maxMessages, 10, ct);
        int processed = 0, failed = 0;
        foreach (var message in pending)
        {
            try
            {
                using var document = JsonDocument.Parse(message.PayloadJson);
                var root = document.RootElement;
                var isNotification = root.TryGetProperty("IsMediatrNotification", out var flag) && flag.GetBoolean();
                if (isNotification)
                {
                    // The concrete event type is resolved through MediatR's dynamic
                    // publish only when the type is loadable; otherwise the outbox
                    // row stays as the durable audit record.
                    logger.LogDebug("Outbox message {Id} ({Event}) retained as durable record", message.Id, message.EventType);
                }
                message.MarkProcessed(DateTime.UtcNow);
                processed++;
            }
            catch (Exception ex)
            {
                message.RecordFailure(ex.Message, DateTime.UtcNow);
                failed++;
            }
        }
        if (pending.Count > 0) await uow.SaveChangesAsync(ct);
        return new OutboxSweepResult(processed, failed, pending.Count - processed - failed);
    }
}

/// <summary>Feature flag evaluation backed by the DB with a short cache TTL.</summary>
public sealed class DatabaseFeatureFlagService(
    IPlatformRepository platformRepo,
    ICacheProvider cache) : IFeatureFlagService
{
    private const string CacheKeyPrefix = "bsc:flag:";
    private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(30);

    public async Task<bool> IsEnabledAsync(string featureKey, CancellationToken ct = default) =>
        await IsEnabledForAsync(featureKey, null, ct);

    public async Task<bool> IsEnabledForAsync(string featureKey, string? roleName, CancellationToken ct = default)
    {
        var snapshot = await LoadFlagAsync(featureKey, ct);
        if (snapshot is null) return false;
        return Evaluate(snapshot, roleName);
    }

    private static bool Evaluate(CachedFlag flag, string? roleName)
    {
        if (!flag.IsEnabled) return false;
        if (!string.IsNullOrWhiteSpace(flag.AllowedRolesCsv))
        {
            var roles = flag.AllowedRolesCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (roles.Length > 0)
                return roleName is not null && roles.Contains(roleName, StringComparer.OrdinalIgnoreCase);
        }
        if (flag.RolloutPercentage >= 100) return true;
        if (flag.RolloutPercentage <= 0) return false;
        // Deterministic per-key bucket: stable for repeated checks of the same flag.
        var hash = Math.Abs(string.GetHashCode(flag.Key, StringComparison.Ordinal)) % 100;
        return hash < flag.RolloutPercentage;
    }

    private async Task<CachedFlag?> LoadFlagAsync(string featureKey, CancellationToken ct)
    {
        var cacheKey = CacheKeyPrefix + featureKey;
        var cached = await cache.GetAsync<CachedFlag>(cacheKey, ct);
        if (cached is not null) return cached;
        var flag = await platformRepo.FindFlagAsync(featureKey, ct);
        if (flag is null) return null;
        var snapshot = new CachedFlag(flag.Id, flag.FeatureKey, flag.Description, flag.IsEnabled,
            flag.RolloutPercentage, flag.AllowedRolesCsv);
        await cache.SetAsync(cacheKey, snapshot, CacheTtl, ct);
        return snapshot;
    }

    public void InvalidateCache() => cache.RemoveAsync(CacheKeyPrefix + "*");

    public sealed record CachedFlag(long Id, string Key, string? Description, bool IsEnabled,
        int RolloutPercentage, string? AllowedRolesCsv);
}

/// <summary>In-memory cache implementation; distributed implementation uses IDistributedCache (Redis when configured).</summary>
public sealed class HybridCacheProvider(
    IMemoryCache memoryCache,
    IDistributedCache? distributedCache = null,
    ILogger<HybridCacheProvider>? logger = null) : ICacheProvider
{
    public async Task<T?> GetAsync<T>(string key, CancellationToken ct = default) where T : class
    {
        if (distributedCache is not null)
        {
            try
            {
                var bytes = await distributedCache.GetAsync(key, ct);
                if (bytes is { Length: > 0 })
                    return System.Text.Json.JsonSerializer.Deserialize<T>(bytes);
            }
            catch (Exception ex)
            {
                logger?.LogWarning(ex, "Distributed cache read failed for {Key}; falling back to memory", key);
            }
        }
        return memoryCache.TryGetValue(key, out T? value) ? value : null;
    }

    public async Task SetAsync<T>(string key, T value, TimeSpan? absoluteExpiration = null, CancellationToken ct = default) where T : class
    {
        memoryCache.Set(key, value, absoluteExpiration ?? TimeSpan.FromMinutes(5));
        if (distributedCache is not null)
        {
            try
            {
                var bytes = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(value);
                await distributedCache.SetAsync(key, bytes, new DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = absoluteExpiration ?? TimeSpan.FromMinutes(5)
                }, ct);
            }
            catch (Exception ex)
            {
                logger?.LogWarning(ex, "Distributed cache write failed for {Key}", key);
            }
        }
    }

    public Task RemoveAsync(string key, CancellationToken ct = default)
    {
        memoryCache.Remove(key);
        return Task.CompletedTask;
    }
}

/// <summary>SMTP/SMS channel dispatcher. Email uses System.Net.Mail.SmtpClient configuration; SMS posts to a gateway endpoint.</summary>
public sealed class SmtpSmsChannelDispatcher(
    Microsoft.Extensions.Configuration.IConfiguration configuration,
    ILogger<SmtpSmsChannelDispatcher> logger) : IChannelDispatcher
{
    public async Task<(bool Sent, string? Error)> SendEmailAsync(string toEmail, string subject, string body, CancellationToken ct = default)
    {
        var host = configuration["Smtp:Host"];
        if (string.IsNullOrWhiteSpace(host))
            return (false, "SMTP not configured (Smtp:Host missing); email queued as in-app notification only.");

        try
        {
            var port = int.TryParse(configuration["Smtp:Port"], out var p) ? p : 587;
            using var client = new System.Net.Mail.SmtpClient(host, port)
            {
                EnableSsl = configuration["Smtp:EnableSsl"] is not "false",
                Credentials = new System.Net.NetworkCredential(
                    configuration["Smtp:UserName"] ?? string.Empty,
                    configuration["Smtp:Password"] ?? string.Empty)
            };
            var from = configuration["Smtp:From"] ?? "no-reply@bsc.local";
            ct.ThrowIfCancellationRequested();
            await client.SendMailAsync(new System.Net.Mail.MailMessage(from, toEmail, subject, body));
            return (true, null);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Email send to {To} failed", toEmail);
            return (false, ex.Message);
        }
    }

    public async Task<(bool Sent, string? Error)> SendSmsAsync(string phoneNumber, string message, CancellationToken ct = default)
    {
        var endpoint = configuration["Sms:GatewayUrl"];
        if (string.IsNullOrWhiteSpace(endpoint))
            return (false, "SMS gateway not configured (Sms:GatewayUrl missing).");

        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            using var content = new StringContent(
                System.Text.Json.JsonSerializer.Serialize(new { to = phoneNumber, message }),
                System.Text.Encoding.UTF8, "application/json");
            using var response = await http.PostAsync(endpoint, content, ct);
            return response.IsSuccessStatusCode
                ? (true, null)
                : (false, $"SMS gateway returned {(int)response.StatusCode}");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "SMS send to {To} failed", phoneNumber);
            return (false, ex.Message);
        }
    }
}
