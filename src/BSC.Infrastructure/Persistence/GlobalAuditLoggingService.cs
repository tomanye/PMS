using BSC.Application.Abstractions;
using BSC.Application.Governance;
using BSC.Domain.Governance;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BSC.Infrastructure.Persistence;

public sealed class GlobalAuditLoggingService(
    IServiceScopeFactory scopeFactory,
    ICurrentUserContext currentUser,
    BscDbContext readDb,
    ILogger<GlobalAuditLoggingService> logger) : IGlobalAuditLoggingService
{
    public async Task LogUiOperationAsync(UiAuditRecordRequest request, CancellationToken ct = default)
    {
        try
        {
            var actorId = currentUser.IsAuthenticated
                ? currentUser.EmployeeId.Value
                : (!string.IsNullOrWhiteSpace(request.ExplicitActorId) ? request.ExplicitActorId.Trim() : "ANONYMOUS");

            var userName = currentUser.IsAuthenticated
                ? (!string.IsNullOrWhiteSpace(currentUser.Email) ? currentUser.Email : currentUser.FullName)
                : (!string.IsNullOrWhiteSpace(request.ExplicitUserName) ? request.ExplicitUserName.Trim() : string.Empty);

            var entry = new AuditLogEntry
            {
                ActorId = Truncate(actorId, 64) ?? "ANONYMOUS",
                UserName = Truncate(userName, 200) ?? string.Empty,
                ActionType = Truncate(string.IsNullOrWhiteSpace(request.ActionType) ? "Unknown" : request.ActionType.Trim(), 64) ?? "Unknown",
                EntityName = Truncate(string.IsNullOrWhiteSpace(request.EntityName) ? "System" : request.EntityName.Trim(), 120) ?? "System",
                EntityKey = Truncate(string.IsNullOrWhiteSpace(request.EntityKey) ? "-" : request.EntityKey.Trim(), 120) ?? "-",
                Source = Truncate(string.IsNullOrWhiteSpace(request.Source) ? "UI" : request.Source.Trim(), 32) ?? "UI",
                HttpMethod = Truncate(request.HttpMethod?.Trim(), 16) ?? string.Empty,
                RequestPath = Truncate(request.RequestPath?.Trim(), 500) ?? string.Empty,
                Module = Truncate(request.Module?.Trim(), 100),
                Summary = Truncate(request.Summary?.Trim(), 1000),
                HttpStatusCode = request.HttpStatusCode,
                Succeeded = request.Succeeded,
                ClientIp = Truncate(request.ClientIp?.Trim(), 64),
                ChangesJson = GlobalAuditSanitizer.SanitizeJsonString(request.DetailsJson),
                OccurredAtUtc = DateTime.UtcNow
            };

            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<BscDbContext>();
            await db.AuditLogs.AddAsync(entry, ct);
            await db.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Global audit logging failed for {ActionType} on {EntityName}.", request.ActionType, request.EntityName);
        }
    }

    public async Task<IReadOnlyList<AuditLogEntry>> QueryComplianceLogsAsync(AuditComplianceQuery query, CancellationToken ct = default)
    {
        var q = readDb.AuditLogs.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(query.ActorId))
        {
            var actor = query.ActorId.Trim();
            q = q.Where(x => x.ActorId.Contains(actor) || x.UserName.Contains(actor));
        }

        if (!string.IsNullOrWhiteSpace(query.ActionType))
        {
            var action = query.ActionType.Trim();
            q = q.Where(x => x.ActionType == action);
        }

        if (!string.IsNullOrWhiteSpace(query.EntityName))
        {
            var entity = query.EntityName.Trim();
            q = q.Where(x => x.EntityName == entity || (x.Module != null && x.Module == entity));
        }

        if (!string.IsNullOrWhiteSpace(query.Source))
        {
            var source = query.Source.Trim();
            q = q.Where(x => x.Source == source);
        }

        if (query.FromUtc.HasValue)
            q = q.Where(x => x.OccurredAtUtc >= query.FromUtc.Value);

        if (query.ToUtc.HasValue)
            q = q.Where(x => x.OccurredAtUtc <= query.ToUtc.Value);

        if (query.SucceededOnly.HasValue)
            q = q.Where(x => x.Succeeded == query.SucceededOnly.Value);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            q = q.Where(x =>
                x.ActorId.Contains(term)
                || x.UserName.Contains(term)
                || x.EntityName.Contains(term)
                || x.EntityKey.Contains(term)
                || x.ActionType.Contains(term)
                || x.RequestPath.Contains(term)
                || (x.Module != null && x.Module.Contains(term))
                || (x.Summary != null && x.Summary.Contains(term)));
        }

        var take = Math.Clamp(query.Take, 1, 1000);
        return await q
            .OrderByDescending(x => x.OccurredAtUtc)
            .ThenByDescending(x => x.Id)
            .Take(take)
            .ToListAsync(ct);
    }

    private static string? Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrEmpty(value))
            return value;
        return value.Length <= maxLength ? value : value[..maxLength];
    }
}
