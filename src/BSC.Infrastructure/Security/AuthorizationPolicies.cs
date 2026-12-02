using System.Security.Claims;
using BSC.Application.Abstractions;
using BSC.Domain.Organization;
using BSC.Infrastructure.Persistence;
using BSC.Shared;
using Hangfire.Dashboard;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace BSC.Infrastructure.Security;

public sealed class HttpCurrentUserContext(IHttpContextAccessor httpAccessor) : ICurrentUserContext
{
    private ClaimsPrincipal? User => httpAccessor.HttpContext?.User;

    public bool IsAuthenticated => User?.Identity?.IsAuthenticated == true;

    public EmployeeId EmployeeId
    {
        get
        {
            var raw = User?.FindFirstValue(BscClaimTypes.EmployeeId) ?? "00000000";
            var res = EmployeeId.Create(raw);
            return res.IsSuccess ? res.Value : EmployeeId.Create("00000000").Value;
        }
    }

    public long? OrgUnitId => long.TryParse(User?.FindFirstValue(BscClaimTypes.OrgUnitId), out var id) ? id : null;

    public string CostCenterPrefix3 => User?.FindFirstValue(BscClaimTypes.CostCenter) is { Length: >= 3 } cc ? cc[..3] : "ALL";

    public string FullName =>
        User?.FindFirstValue(BscClaimTypes.FullName)
        ?? User?.Identity?.Name
        ?? "Guest";

    public string Email =>
        User?.FindFirstValue(ClaimTypes.Email)
        ?? User?.Identity?.Name
        ?? string.Empty;

    public IReadOnlyList<string> Roles =>
        User?.FindAll(ClaimTypes.Role).Select(c => c.Value).Distinct(StringComparer.OrdinalIgnoreCase).ToArray()
        ?? [];

    public IReadOnlyList<string> Permissions =>
        User?.FindAll(BscClaimTypes.Permission).Select(c => c.Value).Distinct(StringComparer.OrdinalIgnoreCase).ToArray()
        ?? [];

    public string DashboardPersona =>
        User?.FindFirstValue(BscClaimTypes.DashboardPersona)
        ?? BscPermissions.ResolveDashboardPersona(Roles, Permissions);

    public bool HasUnrestrictedEnterpriseScope =>
        IsInRole(PmsRoles.SuperAdmin)
        || IsInRole(PmsRoles.CorporateHr)
        || IsInRole(PmsRoles.CorporateVp)
        || HasPermission(BscPermissions.DashboardViewAll);

    public bool IsInRole(string role) => User?.IsInRole(role) == true;

    public bool HasPermission(string permission) =>
        IsAuthenticated &&
        (IsInRole(PmsRoles.SuperAdmin) ||
         User!.HasClaim(c => c.Type == BscClaimTypes.Permission && string.Equals(c.Value, permission, StringComparison.OrdinalIgnoreCase)));

    public bool HasAnyPermission(params string[] permissions) =>
        permissions.Length == 0 || permissions.Any(HasPermission);
}

public sealed class OrgScopeAccessService(
    ICurrentUserContext currentUser,
    BscDbContext db) : IOrgScopeAccessService
{
    private IReadOnlySet<long>? _cachedUnitIds;
    private bool _resolved;

    public async Task<IReadOnlySet<long>?> GetAccessibleOrgUnitIdsAsync(CancellationToken ct = default)
    {
        if (!currentUser.IsAuthenticated)
            return new HashSet<long>();

        if (currentUser.HasUnrestrictedEnterpriseScope)
            return null;

        if (_resolved)
            return _cachedUnitIds;

        if (!currentUser.OrgUnitId.HasValue)
        {
            _cachedUnitIds = new HashSet<long>();
            _resolved = true;
            return _cachedUnitIds;
        }

        var activeUnits = await db.OrgUnits.AsNoTracking()
            .Where(u => u.Status == RecordStatus.Active)
            .Select(u => new { u.Id, u.ParentId })
            .ToListAsync(ct);

        var childrenByParent = activeUnits
            .Where(u => u.ParentId.HasValue)
            .GroupBy(u => u.ParentId!.Value)
            .ToDictionary(g => g.Key, g => g.Select(x => x.Id).ToList());

        var accessible = new HashSet<long> { currentUser.OrgUnitId.Value };
        var queue = new Queue<long>();
        queue.Enqueue(currentUser.OrgUnitId.Value);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            if (!childrenByParent.TryGetValue(current, out var children))
                continue;
            foreach (var childId in children)
            {
                if (accessible.Add(childId))
                    queue.Enqueue(childId);
            }
        }

        _cachedUnitIds = accessible;
        _resolved = true;
        return _cachedUnitIds;
    }

    public async Task<bool> CanAccessOrgUnitAsync(long orgUnitId, CancellationToken ct = default)
    {
        var accessible = await GetAccessibleOrgUnitIdsAsync(ct);
        return accessible is null || accessible.Contains(orgUnitId);
    }

    public async Task<bool> CanAccessEmployeeAsync(string? employeeId, CancellationToken ct = default)
    {
        if (!currentUser.IsAuthenticated)
            return false;
        if (currentUser.HasUnrestrictedEnterpriseScope)
            return true;
        if (string.IsNullOrWhiteSpace(employeeId))
            return false;

        var empIdRes = EmployeeId.Create(employeeId);
        var normalized = empIdRes.IsSuccess ? empIdRes.Value.Value : employeeId.Trim();
        if (string.Equals(normalized, currentUser.EmployeeId.Value, StringComparison.OrdinalIgnoreCase))
            return true;

        var empOrgUnitId = await db.Employees.AsNoTracking()
            .Where(e => e.EmployeeId == normalized)
            .Select(e => (long?)e.OrgUnitId)
            .FirstOrDefaultAsync(ct);

        return empOrgUnitId.HasValue && await CanAccessOrgUnitAsync(empOrgUnitId.Value, ct);
    }
}

public static class BscPolicies
{
    public const string EnterpriseGovernance = "Policy:EnterpriseGovernance";
    public const string BranchManagement = "Policy:BranchManagement";
    public const string Confidential360 = "Policy:Confidential360";
    public const string PermissionPrefix = "BscPerm:";
}

public sealed class OrgScopeRequirement : IAuthorizationRequirement { }

public sealed class OrgScopeAuthorizationHandler(ICurrentUserContext currentUser)
    : AuthorizationHandler<OrgScopeRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, OrgScopeRequirement requirement)
    {
        if (currentUser.IsAuthenticated &&
            (currentUser.HasUnrestrictedEnterpriseScope || currentUser.OrgUnitId.HasValue))
        {
            context.Succeed(requirement);
        }
        return Task.CompletedTask;
    }
}

public sealed class BscPermissionRequirement(IReadOnlyList<string> requiredPermissions) : IAuthorizationRequirement
{
    public IReadOnlyList<string> RequiredPermissions { get; } = requiredPermissions;
}

public sealed class BscPermissionPolicyProvider(IOptions<AuthorizationOptions> options) : IAuthorizationPolicyProvider
{
    private readonly DefaultAuthorizationPolicyProvider _fallback = new(options);

    public Task<AuthorizationPolicy> GetDefaultPolicyAsync() => _fallback.GetDefaultPolicyAsync();
    public Task<AuthorizationPolicy?> GetFallbackPolicyAsync() => _fallback.GetFallbackPolicyAsync();

    public Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        if (policyName.StartsWith(BscPolicies.PermissionPrefix, StringComparison.Ordinal))
        {
            var raw = policyName[BscPolicies.PermissionPrefix.Length..];
            var perms = raw.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var policy = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .AddRequirements(new BscPermissionRequirement(perms))
                .Build();
            return Task.FromResult<AuthorizationPolicy?>(policy);
        }

        return _fallback.GetPolicyAsync(policyName);
    }
}

public sealed class BscPermissionAuthorizationHandler(ICurrentUserContext currentUser)
    : AuthorizationHandler<BscPermissionRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, BscPermissionRequirement requirement)
    {
        if (!currentUser.IsAuthenticated)
            return Task.CompletedTask;

        if (requirement.RequiredPermissions.Count == 0 ||
            currentUser.HasAnyPermission([.. requirement.RequiredPermissions]))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class BscPermissionAttribute : AuthorizeAttribute
{
    public BscPermissionAttribute(params string[] anyPermissions)
    {
        Policy = $"{BscPolicies.PermissionPrefix}{string.Join('|', anyPermissions)}";
    }
}

public sealed class BscUserClaimsPrincipalFactory(
    UserManager<ApplicationUser> userManager,
    RoleManager<ApplicationRole> roleManager,
    IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<ApplicationUser, ApplicationRole>(userManager, roleManager, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        SetOrReplaceClaim(identity, BscClaimTypes.EmployeeId, user.EmployeeId);
        if (user.OrgUnitId.HasValue)
            SetOrReplaceClaim(identity, BscClaimTypes.OrgUnitId, user.OrgUnitId.Value.ToString());
        SetOrReplaceClaim(identity, BscClaimTypes.CostCenter, user.CostCenter);
        SetOrReplaceClaim(identity, BscClaimTypes.FullName, string.IsNullOrWhiteSpace(user.FullName) ? (user.Email ?? user.UserName ?? user.EmployeeId) : user.FullName);
        return identity;
    }

    private static void SetOrReplaceClaim(ClaimsIdentity identity, string type, string value)
    {
        foreach (var existing in identity.FindAll(type).ToList())
            identity.RemoveClaim(existing);
        identity.AddClaim(new Claim(type, value));
    }
}

public interface IBscPermissionCacheInvalidator
{
    void InvalidateUser(string userId);
    void InvalidateAll();
}

internal sealed record CachedEffectiveAccess(
    string EmployeeId,
    long? OrgUnitId,
    string CostCenter,
    string FullName,
    bool IsBlocked,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> Permissions,
    string Persona,
    long? TenantId = null);

public sealed class BscClaimsTransformation(
    IServiceProvider serviceProvider,
    IMemoryCache cache) : IClaimsTransformation, IBscPermissionCacheInvalidator
{
    private const string CacheVersionKey = "bsc:rbac:cache_version";
    private const string TransformedMarkerClaim = "bsc:claims_transformed";

    public void InvalidateUser(string userId)
    {
        var ver = GetVersion();
        cache.Remove(BuildUserKey(userId, ver));
    }

    public void InvalidateAll()
    {
        var next = GetVersion() + 1;
        cache.Set(CacheVersionKey, next);
    }

    private long GetVersion() => cache.GetOrCreate(CacheVersionKey, _ => 1L);
    private static string BuildUserKey(string userId, long version) => $"bsc:rbac:v{version}:user:{userId}";

    public async Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        if (principal.Identity is not ClaimsIdentity identity || !identity.IsAuthenticated)
            return principal;

        if (identity.HasClaim(c => c.Type == TransformedMarkerClaim))
            return principal;

        var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
            return principal;

        var version = GetVersion();
        var cacheKey = BuildUserKey(userId, version);
        var effective = await cache.GetOrCreateAsync(cacheKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(30);
            using var scope = serviceProvider.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<BscDbContext>();
            var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
            if (user is null)
                return null;

            var isLocked = user.LockoutEnabled && user.LockoutEnd.HasValue && user.LockoutEnd.Value > DateTimeOffset.UtcNow;
            var emp = await db.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.EmployeeId == user.EmployeeId);
            var isSeparated = emp?.LifecycleStatus == EmployeeLifecycleStatus.Separated || emp?.Status == RecordStatus.Deleted;

            if (isLocked || isSeparated)
            {
                return new CachedEffectiveAccess(
                    user.EmployeeId, user.OrgUnitId, user.CostCenter,
                    user.FullName, true, [], [], "Employee", user.TenantId);
            }

            var roleRecords = await (
                from ur in db.UserRoles.AsNoTracking()
                join r in db.Roles.AsNoTracking() on ur.RoleId equals r.Id
                where ur.UserId == user.Id && r.Name != null
                select new { r.Id, Name = r.Name! })
                .ToListAsync();

            var roleIds = roleRecords.Select(r => r.Id).ToList();
            var roles = roleRecords.Select(r => r.Name).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

            var nowUtc = DateTime.UtcNow;
            var activeDelegations = await db.ActingDelegations.AsNoTracking()
                .Where(d => d.DelegateEmployeeId == user.EmployeeId && !d.IsRevoked && d.Status == RecordStatus.Active && d.StartUtc <= nowUtc && d.EndUtc >= nowUtc)
                .Select(d => d.RoleName)
                .ToListAsync();

            foreach (var delRole in activeDelegations)
            {
                if (!roles.Contains(delRole, StringComparer.OrdinalIgnoreCase))
                    roles.Add(delRole);
            }

            var delegatedRoleIds = activeDelegations.Count == 0
                ? new List<string>()
                : await db.Roles.AsNoTracking()
                    .Where(r => r.Name != null && activeDelegations.Contains(r.Name))
                    .Select(r => r.Id)
                    .ToListAsync();

            var allRoleIds = roleIds.Concat(delegatedRoleIds).Distinct().ToList();
            var rolePermissions = allRoleIds.Count == 0
                ? new List<string>()
                : await db.RoleClaims.AsNoTracking()
                    .Where(rc => allRoleIds.Contains(rc.RoleId) && rc.ClaimType == BscClaimTypes.Permission && rc.ClaimValue != null)
                    .Select(rc => rc.ClaimValue!)
                    .ToListAsync();

            var userPermissions = await db.UserClaims.AsNoTracking()
                .Where(uc => uc.UserId == user.Id && uc.ClaimType == BscClaimTypes.Permission && uc.ClaimValue != null)
                .Select(uc => uc.ClaimValue!)
                .ToListAsync();

            var permSet = new HashSet<string>(rolePermissions, StringComparer.OrdinalIgnoreCase);
            foreach (var up in userPermissions)
                permSet.Add(up);

            if (roles.Contains(PmsRoles.SuperAdmin, StringComparer.OrdinalIgnoreCase))
            {
                foreach (var k in BscPermissions.AllKeys)
                    permSet.Add(k);
            }
            else if (permSet.Count == 0 && roles.Count > 0)
            {
                foreach (var r in roles)
                    foreach (var p in BscPermissions.GetDefaultPermissionsForRole(r))
                        permSet.Add(p);
            }

            var permList = permSet.OrderBy(p => p).ToArray();
            var persona = BscPermissions.ResolveDashboardPersona(roles, permList);

            return new CachedEffectiveAccess(
                user.EmployeeId,
                user.OrgUnitId,
                user.CostCenter,
                string.IsNullOrWhiteSpace(user.FullName) ? (user.Email ?? user.UserName ?? user.EmployeeId) : user.FullName,
                false,
                roles,
                permList,
                persona,
                user.TenantId);
        });

        if (effective is null || effective.IsBlocked)
        {
            return new ClaimsPrincipal(new ClaimsIdentity());
        }

        var clone = principal.Clone();
        var clonedIdentity = clone.Identities.First();

        foreach (var c in clonedIdentity.FindAll(ClaimTypes.Role).ToList())
            clonedIdentity.RemoveClaim(c);
        foreach (var c in clonedIdentity.FindAll(BscClaimTypes.Permission).ToList())
            clonedIdentity.RemoveClaim(c);
        foreach (var c in clonedIdentity.FindAll(BscClaimTypes.DashboardPersona).ToList())
            clonedIdentity.RemoveClaim(c);
        foreach (var c in clonedIdentity.FindAll(BscClaimTypes.EmployeeId).ToList())
            clonedIdentity.RemoveClaim(c);
        foreach (var c in clonedIdentity.FindAll(BscClaimTypes.OrgUnitId).ToList())
            clonedIdentity.RemoveClaim(c);
        foreach (var c in clonedIdentity.FindAll(BscClaimTypes.CostCenter).ToList())
            clonedIdentity.RemoveClaim(c);
        foreach (var c in clonedIdentity.FindAll(BscClaimTypes.FullName).ToList())
            clonedIdentity.RemoveClaim(c);

        clonedIdentity.AddClaim(new Claim(BscClaimTypes.EmployeeId, effective.EmployeeId));
        if (effective.OrgUnitId.HasValue)
            clonedIdentity.AddClaim(new Claim(BscClaimTypes.OrgUnitId, effective.OrgUnitId.Value.ToString()));
        clonedIdentity.AddClaim(new Claim(BscClaimTypes.CostCenter, effective.CostCenter));
        clonedIdentity.AddClaim(new Claim(BscClaimTypes.FullName, effective.FullName));
        clonedIdentity.AddClaim(new Claim(BscClaimTypes.DashboardPersona, effective.Persona));
        if (effective.TenantId.HasValue)
            clonedIdentity.AddClaim(new Claim("tenant", effective.TenantId.Value.ToString()));

        foreach (var role in effective.Roles)
            clonedIdentity.AddClaim(new Claim(ClaimTypes.Role, role));
        foreach (var perm in effective.Permissions)
            clonedIdentity.AddClaim(new Claim(BscClaimTypes.Permission, perm));

        clonedIdentity.AddClaim(new Claim(TransformedMarkerClaim, "1"));
        return clone;
    }
}

/// <summary>
/// Preserved OnePMS BscAccessGuardAttribute with Acting Delegation elevation and AJAX 401/403 awareness.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class BscAccessGuardAttribute(params string[] allowedRoles) : Attribute, IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var currentUser = context.HttpContext.RequestServices.GetRequiredService<ICurrentUserContext>();
        var readRepo = context.HttpContext.RequestServices.GetRequiredService<IBscReadRepository>();
        var isApiOrAjax = IsAjaxOrApiRequest(context.HttpContext.Request);

        if (!currentUser.IsAuthenticated)
        {
            var req = context.HttpContext.Request;
            var returnUrl = req.PathBase + req.Path + req.QueryString;
            context.Result = isApiOrAjax
                ? new UnauthorizedObjectResult(new { error = "Authentication required." })
                : new RedirectToActionResult("Login", "Account", new { area = "Account", returnUrl });
            return;
        }

        if (allowedRoles.Length == 0 || allowedRoles.Any(currentUser.IsInRole))
            return;

        var delegations = await readRepo.GetActiveDelegationsAsync(
            currentUser.EmployeeId.Value,
            DateTime.UtcNow,
            context.HttpContext.RequestAborted);

        if (delegations.Any(d => allowedRoles.Contains(d.RoleName, StringComparer.OrdinalIgnoreCase)))
            return;

        context.Result = isApiOrAjax
            ? new ObjectResult(new { error = "Access denied. Insufficient role privileges." }) { StatusCode = StatusCodes.Status403Forbidden }
            : new RedirectToActionResult("AccessDenied", "Account", new { area = "Account" });
    }

    public static bool IsAjaxOrApiRequest(HttpRequest request) =>
        request.Path.StartsWithSegments("/api")
        || string.Equals(request.Headers.XRequestedWith, "XMLHttpRequest", StringComparison.OrdinalIgnoreCase)
        || request.Headers.Accept.Any(a => a?.Contains("application/json", StringComparison.OrdinalIgnoreCase) == true)
        || request.Path.Value?.EndsWith("Json", StringComparison.OrdinalIgnoreCase) == true;
}

public sealed class BscHangfireDashboardAuthorizationFilter : IDashboardAuthorizationFilter
{
    public bool Authorize(DashboardContext context)
    {
        var http = context.GetHttpContext();
        var currentUser = http.RequestServices.GetService<ICurrentUserContext>();
        if (currentUser is null || !currentUser.IsAuthenticated)
            return false;

        return currentUser.IsInRole(PmsRoles.SuperAdmin)
            || currentUser.HasPermission(BscPermissions.SettingsManageSettings)
            || currentUser.HasPermission(BscPermissions.DashboardAdmin);
    }
}
