using BSC.Application.Abstractions;
using BSC.Domain.Governance;
using BSC.Domain.Organization;
using BSC.Application.Platform;
using BSC.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace BSC.Infrastructure.Platform;

/// <summary>Scoped tenant context filled by the resolution middleware.</summary>
public sealed class HttpTenantContext : ITenantContext
{
    public long? TenantId { get; set; }
    public string? TenantCode { get; set; }
    public bool IsResolved { get; set; }
}

/// <summary>
/// Resolves the tenant for every request from, in priority order:
///   1. the authenticated user's "tenant" claim (populated at sign-in / JIT / JWT),
///   2. the X-Tenant-Code header (system-to-system API clients),
///   3. the request host matched against Tenant.HostDomain,
///   4. the configured default tenant.
/// Results are cached per code/host for the process lifetime of the cache entry.
/// </summary>
public sealed class TenantResolutionMiddleware(
    RequestDelegate next,
    IMemoryCache cache,
    ILogger<TenantResolutionMiddleware> logger)
{
    private const string CacheKeyPrefix = "bsc:tenant:code:";

    public async Task InvokeAsync(HttpContext context, ITenantContext tenantContext)
    {
        long? tenantId = null;
        string? tenantCode = null;

        var claimValue = context.User?.FindFirst("tenant")?.Value;
        if (long.TryParse(claimValue, out var fromClaim))
        {
            tenantId = fromClaim;
            tenantCode = await ResolveCodeAsync(tenantId.Value, context.RequestServices);
        }

        if (tenantId is null)
        {
            var headerCode = context.Request.Headers["X-Tenant-Code"].ToString();
            if (!string.IsNullOrWhiteSpace(headerCode))
            {
                var resolved = await ResolveByCodeAsync(headerCode, context.RequestServices);
                if (resolved is not null) { tenantId = resolved.Id; tenantCode = resolved.TenantCode; }
            }
        }

        if (tenantId is null)
        {
            var host = context.Request.Host.Host;
            if (!string.IsNullOrWhiteSpace(host) && !IsLocalHost(host))
            {
                var byHost = await cache.GetOrCreateAsync(CacheKeyPrefix + "host:" + host, async entry =>
                {
                    entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5);
                    var tenantRepo = context.RequestServices.GetRequiredService<ITenantRepository>();
                    var tenants = await tenantRepo.ListTenantsAsync(includeInactive: false);
                    return tenants.FirstOrDefault(t => !string.IsNullOrWhiteSpace(t.HostDomain)
                        && host.EndsWith(t.HostDomain, StringComparison.OrdinalIgnoreCase));
                });
                if (byHost is not null) { tenantId = byHost.Id; tenantCode = byHost.TenantCode; }
            }
        }

        if (tenantId is null)
        {
            var fallback = await cache.GetOrCreateAsync(CacheKeyPrefix + "default", async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5);
                var tenantRepo = context.RequestServices.GetRequiredService<ITenantRepository>();
                return await tenantRepo.FindDefaultTenantAsync();
            });
            if (fallback is not null) { tenantId = fallback.Id; tenantCode = fallback.TenantCode; }
        }

        if (tenantContext is HttpTenantContext httpTenant)
        {
            httpTenant.TenantId = tenantId;
            httpTenant.TenantCode = tenantCode;
            httpTenant.IsResolved = tenantId.HasValue;
        }
        context.Items["bsc:tenantId"] = tenantId;
        context.Response.Headers["X-Tenant"] = tenantCode ?? "default";

        await next(context);
    }

    private static bool IsLocalHost(string host) =>
        host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
        || host.StartsWith("127.", StringComparison.Ordinal)
        || host.StartsWith("[::", StringComparison.Ordinal);

    private async Task<string?> ResolveCodeAsync(long tenantId, IServiceProvider services)
    {
        return await cache.GetOrCreateAsync(CacheKeyPrefix + "id:" + tenantId, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5);
            var repo = services.GetRequiredService<ITenantRepository>();
            var tenant = await repo.FindTenantAsync(tenantId);
            return tenant?.TenantCode;
        });
    }

    private async Task<Tenant?> ResolveByCodeAsync(string code, IServiceProvider services)
    {
        return await cache.GetOrCreateAsync(CacheKeyPrefix + code.ToUpperInvariant(), async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5);
            var repo = services.GetRequiredService<ITenantRepository>();
            return await repo.FindTenantByCodeAsync(code);
        });
    }
}
