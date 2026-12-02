using System.Security.Claims;
using System.Text;
using BSC.Application.Analytics;
using BSC.Application.Communications;
using BSC.Application.Configuration;
using BSC.Application.ContinuousReview;
using BSC.Application.Delegation;
using BSC.Application.Evaluation;
using BSC.Application.Identity;
using BSC.Application.Organization;
using BSC.Application.Pip;
using BSC.Domain.Configuration;
using BSC.Domain.ContinuousReview;
using BSC.Domain.Evaluation;
using BSC.Domain.Governance;
using BSC.Domain.Scorecard;
using BSC.Domain.Organization;
using BSC.Domain.Pip;
using BSC.Infrastructure.Security;
using BSC.Shared;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BSC.Infrastructure.Persistence;

public sealed class OrganizationRepository(BscDbContext db) : IOrganizationRepository
{
    public async Task<IReadOnlyList<OrgUnit>> ListOrgUnitsAsync(CancellationToken ct = default) =>
        await db.OrgUnits.AsNoTracking().OrderBy(x => x.HierarchyLevel).ThenBy(x => x.Name).ToListAsync(ct);

    public async Task<IReadOnlyList<Employee>> ListEmployeesAsync(CancellationToken ct = default) =>
        await db.Employees.AsNoTracking().OrderBy(x => x.FullName).ToListAsync(ct);

    public Task<OrgUnit?> FindOrgUnitAsync(long orgUnitId, CancellationToken ct = default) =>
        db.OrgUnits.FirstOrDefaultAsync(x => x.Id == orgUnitId, ct);

    public Task<Employee?> FindEmployeeByIdAsync(string employeeId, CancellationToken ct = default) =>
        db.Employees.FirstOrDefaultAsync(x => x.EmployeeId == employeeId, ct);

    public async Task AddOrgUnitAsync(OrgUnit unit, CancellationToken ct = default) =>
        await db.OrgUnits.AddAsync(unit, ct);

    public async Task<(int ChildUnits, int Employees, int Objectives, int Kpis)> CountOrgUnitDependentsAsync(long orgUnitId, CancellationToken ct = default)
    {
        var childUnits = await db.OrgUnits.CountAsync(x => x.ParentId == orgUnitId, ct);
        var employees = await db.Employees.CountAsync(x => x.OrgUnitId == orgUnitId, ct);
        var objectives = await db.StrategicObjectives.CountAsync(x => x.OrgUnitId == orgUnitId, ct);
        var kpis = await db.KpiDefinitions.CountAsync(x => x.OrgUnitId == orgUnitId, ct);
        return (childUnits, employees, objectives, kpis);
    }

    public void RemoveOrgUnit(OrgUnit unit) =>
        db.OrgUnits.Remove(unit);

    public async Task AddEmployeeAsync(Employee employee, CancellationToken ct = default) =>
        await db.Employees.AddAsync(employee, ct);

    public void RemoveEmployee(Employee employee) =>
        db.Employees.Remove(employee);
}

public sealed class DelegationRepository(BscDbContext db) : IDelegationRepository
{
    public async Task<IReadOnlyList<ActingDelegationWindow>> ListAllAsync(CancellationToken ct = default) =>
        await db.ActingDelegations.AsNoTracking().OrderByDescending(d => d.StartUtc).ToListAsync(ct);

    public Task<ActingDelegationWindow?> FindAsync(long delegationId, CancellationToken ct = default) =>
        db.ActingDelegations.FirstOrDefaultAsync(d => d.Id == delegationId, ct);

    public async Task AddAsync(ActingDelegationWindow window, CancellationToken ct = default) =>
        await db.ActingDelegations.AddAsync(window, ct);
}

public sealed class EpdmsRepository(BscDbContext db) : IEpdmsRepository
{
    public async Task<IReadOnlyList<EpdmsRecord>> ListByEmployeeAsync(string? employeeId, CancellationToken ct = default) =>
        await db.EpdmsRecords.AsNoTracking()
            .Where(x => string.IsNullOrWhiteSpace(employeeId) || x.EmployeeId == employeeId)
            .OrderByDescending(x => x.CalendarYear).ThenByDescending(x => x.CalendarMonth)
            .ToListAsync(ct);

    public Task<EpdmsRecord?> FindByIdAsync(long id, CancellationToken ct = default) =>
        db.EpdmsRecords.FirstOrDefaultAsync(x => x.Id == id, ct);

    public async Task AddAsync(EpdmsRecord record, CancellationToken ct = default) =>
        await db.EpdmsRecords.AddAsync(record, ct);
}

public sealed class EvaluationAndPipRepository(BscDbContext db) : IEvaluationRepository, IPipRepository
{
    public Task<PerformanceEvaluation?> FindAsync(long evaluationId, CancellationToken ct = default) =>
        db.PerformanceEvaluations.FirstOrDefaultAsync(x => x.Id == evaluationId, ct);

    public async Task AddAsync(PerformanceEvaluation eval, CancellationToken ct = default) =>
        await db.PerformanceEvaluations.AddAsync(eval, ct);

    public async Task<IReadOnlyList<PipPlan>> ListByEmployeeAsync(string? employeeId, CancellationToken ct = default) =>
        await db.PipPlans.AsNoTracking().Include(p => p.Reviews)
            .Where(x => string.IsNullOrWhiteSpace(employeeId) || x.EmployeeId == employeeId)
            .OrderByDescending(x => x.CreationDateUtc)
            .ToListAsync(ct);

    Task<PipPlan?> IPipRepository.FindAsync(long pipId, CancellationToken ct) =>
        db.PipPlans.Include(p => p.Reviews).FirstOrDefaultAsync(p => p.Id == pipId, ct);

    public async Task AddAsync(PipPlan pip, CancellationToken ct = default) =>
        await db.PipPlans.AddAsync(pip, ct);
}

public sealed class ConfigurationAndCommsRepository(BscDbContext db) : IConfigurationRepository, ICommunicationsRepository
{
    public async Task<IReadOnlyList<RatingScaleBand>> ListRatingBandsAsync(CancellationToken ct = default) =>
        await db.RatingScaleBands.AsNoTracking().OrderBy(r => r.Score).ToListAsync(ct);

    public Task<RatingScaleBand?> FindRatingBandByScoreAsync(int score, CancellationToken ct = default) =>
        db.RatingScaleBands.FirstOrDefaultAsync(r => r.Score == score, ct);

    public void RemoveRatingBand(RatingScaleBand band) =>
        db.RatingScaleBands.Remove(band);

    public async Task<IReadOnlyList<StandardObjectiveCatalog>> ListStandardObjectivesAsync(CancellationToken ct = default) =>
        await db.StandardObjectives.AsNoTracking().Where(x => x.Status == RecordStatus.Active).ToListAsync(ct);

    public Task<StandardObjectiveCatalog?> FindStandardObjectiveAsync(long id, CancellationToken ct = default) =>
        db.StandardObjectives.FirstOrDefaultAsync(x => x.Id == id, ct);

    public void RemoveStandardObjective(StandardObjectiveCatalog item) =>
        db.StandardObjectives.Remove(item);

    public async Task<IReadOnlyList<StandardKpiCatalog>> ListStandardKpisAsync(CancellationToken ct = default) =>
        await db.StandardKpis.AsNoTracking().Where(x => x.Status == RecordStatus.Active).ToListAsync(ct);

    public Task<StandardKpiCatalog?> FindStandardKpiAsync(long id, CancellationToken ct = default) =>
        db.StandardKpis.FirstOrDefaultAsync(x => x.Id == id, ct);

    public void RemoveStandardKpi(StandardKpiCatalog item) =>
        db.StandardKpis.Remove(item);

    public Task<ReportingPeriod?> FindReportingPeriodAsync(long id, CancellationToken ct = default) =>
        db.ReportingPeriods.FirstOrDefaultAsync(p => p.Id == id, ct);

    public async Task AddReportingPeriodAsync(ReportingPeriod period, CancellationToken ct = default) =>
        await db.ReportingPeriods.AddAsync(period, ct);

    public Task<int> CountPeriodRecordsAsync(long periodId, CancellationToken ct = default) =>
        db.KpiPerformanceRecords.CountAsync(r => r.ReportingPeriodId == periodId, ct);

    public void RemoveReportingPeriod(ReportingPeriod period) =>
        db.ReportingPeriods.Remove(period);

    public async Task UpsertRatingBandAsync(RatingScaleBand band, CancellationToken ct = default)
    {
        var existing = await db.RatingScaleBands.FirstOrDefaultAsync(r => r.Score == band.Score, ct);
        if (existing is null) await db.RatingScaleBands.AddAsync(band, ct);
        else
        {
            existing.MinPercentInclusive = band.MinPercentInclusive;
            existing.MaxPercentInclusive = band.MaxPercentInclusive;
            existing.Label = band.Label;
        }
    }

    public async Task AddStandardObjectiveAsync(StandardObjectiveCatalog item, CancellationToken ct = default) =>
        await db.StandardObjectives.AddAsync(item, ct);

    public async Task AddStandardKpiAsync(StandardKpiCatalog item, CancellationToken ct = default) =>
        await db.StandardKpis.AddAsync(item, ct);

    public async Task<IReadOnlyList<NotificationMessage>> ListForEmployeeAsync(string employeeId, CancellationToken ct = default) =>
        await db.Notifications.AsNoTracking()
            .Where(n => n.RecipientEmployeeId == employeeId)
            .OrderByDescending(n => n.CreatedAtUtc)
            .ToListAsync(ct);

    public async Task AddNotificationAsync(NotificationMessage message, CancellationToken ct = default) =>
        await db.Notifications.AddAsync(message, ct);

    public async Task MarkReadAsync(long notificationId, string employeeId, CancellationToken ct = default)
    {
        var msg = await db.Notifications.FirstOrDefaultAsync(n => n.Id == notificationId && n.RecipientEmployeeId == employeeId, ct);
        if (msg is not null) msg.IsRead = true;
    }
}

public sealed class IdentityAccountService(
    UserManager<ApplicationUser> userManager,
    RoleManager<ApplicationRole> roleManager,
    IBscPermissionCacheInvalidator cacheInvalidator) : IIdentityAccountService
{
    public async Task<Result<string>> ProvisionUserAsync(
        string employeeId, string fullName, string email, string roleName,
        long orgUnitId, string costCenter, string initialPassword, CancellationToken ct = default)
    {
        var idRes = EmployeeId.Create(employeeId);
        if (idRes.IsFailure) return Result<string>.Failure(idRes.Error!);

        var normalizedEmail = email.Trim().ToLowerInvariant();
        if (await userManager.FindByEmailAsync(normalizedEmail) is not null)
            return Result<string>.Failure($"An account with email '{normalizedEmail}' already exists.");

        var role = await roleManager.FindByNameAsync(roleName);
        if (role is null)
        {
            role = new ApplicationRole { Name = roleName, Description = $"Enterprise role {roleName}" };
            await roleManager.CreateAsync(role);
            foreach (var perm in BscPermissions.GetDefaultPermissionsForRole(roleName))
                await roleManager.AddClaimAsync(role, new Claim(BscClaimTypes.Permission, perm));
        }

        var user = new ApplicationUser
        {
            UserName = normalizedEmail,
            Email = normalizedEmail,
            EmployeeId = idRes.Value.Value,
            FullName = fullName.Trim(),
            OrgUnitId = orgUnitId > 0 ? orgUnitId : null,
            CostCenter = string.IsNullOrWhiteSpace(costCenter) ? "CORP01" : costCenter.Trim().ToUpperInvariant(),
            EmailConfirmed = true,
            LockoutEnabled = true
        };

        var created = await userManager.CreateAsync(user, initialPassword);
        if (!created.Succeeded)
            return Result<string>.Failure(string.Join("; ", created.Errors.Select(e => e.Description)));

        await userManager.AddToRoleAsync(user, role.Name!);
        cacheInvalidator.InvalidateUser(user.Id);
        return Result<string>.Success(user.EmployeeId);
    }

    public async Task<Result> UpdateUserRoleAsync(string employeeId, string newRoleName, CancellationToken ct = default)
    {
        var idRes = EmployeeId.Create(employeeId);
        if (idRes.IsFailure) return Result.Failure(idRes.Error!);

        var user = await userManager.Users.FirstOrDefaultAsync(u => u.EmployeeId == idRes.Value.Value, ct);
        if (user is null) return Result.Failure("User not found.");

        var currentRoles = await userManager.GetRolesAsync(user);
        if (currentRoles.Count > 0)
            await userManager.RemoveFromRolesAsync(user, currentRoles);
        if (!await roleManager.RoleExistsAsync(newRoleName))
            await roleManager.CreateAsync(new ApplicationRole { Name = newRoleName });
        await userManager.AddToRoleAsync(user, newRoleName);
        await userManager.UpdateSecurityStampAsync(user);
        cacheInvalidator.InvalidateUser(user.Id);
        return Result.Success();
    }
}

public sealed class RbacManagementService(
    BscDbContext db,
    UserManager<ApplicationUser> userManager,
    RoleManager<ApplicationRole> roleManager,
    IBscPermissionCacheInvalidator cacheInvalidator) : IRbacManagementService
{
    private static readonly HashSet<string> SystemRoleNames = new(StringComparer.OrdinalIgnoreCase)
    {
        PmsRoles.SuperAdmin, PmsRoles.CorporateHr, PmsRoles.CorporateVp, PmsRoles.Director,
        PmsRoles.Manager, PmsRoles.BranchManager, PmsRoles.TeamLeader,
        PmsRoles.DivisionalHrMgmt, PmsRoles.DivisionalHrNonMgmt, PmsRoles.NonManagementEmployee
    };

    public async Task<RbacWorkspaceDto> GetWorkspaceAsync(CancellationToken ct = default)
    {
        var roles = await db.Roles.AsNoTracking().OrderBy(r => r.Name).ToListAsync(ct);
        var roleClaims = await db.RoleClaims.AsNoTracking()
            .Where(rc => rc.ClaimType == BscClaimTypes.Permission && rc.ClaimValue != null)
            .ToListAsync(ct);
        var userRoles = await db.UserRoles.AsNoTracking().ToListAsync(ct);
        var users = await db.Users.AsNoTracking().OrderBy(u => u.FullName).ThenBy(u => u.Email).ToListAsync(ct);
        var userClaims = await db.UserClaims.AsNoTracking()
            .Where(uc => uc.ClaimType == BscClaimTypes.Permission && uc.ClaimValue != null)
            .ToListAsync(ct);
        var orgUnits = await db.OrgUnits.AsNoTracking().ToDictionaryAsync(u => u.Id, ct);

        var roleDict = roles.ToDictionary(r => r.Id, r => r.Name ?? string.Empty);
        var rolePermsMap = roleClaims
            .GroupBy(rc => rc.RoleId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.ClaimValue!).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToArray());

        var roleDtos = roles.Select(r =>
        {
            var rName = r.Name ?? string.Empty;
            var perms = rolePermsMap.TryGetValue(r.Id, out var rp) ? rp : [];
            if (string.Equals(rName, PmsRoles.SuperAdmin, StringComparison.OrdinalIgnoreCase) && perms.Length == 0)
                perms = [.. BscPermissions.AllKeys];
            var count = userRoles.Count(ur => ur.RoleId == r.Id);
            return new RbacRoleDto(
                r.Id,
                rName,
                r.Description ?? string.Empty,
                SystemRoleNames.Contains(rName),
                count,
                perms);
        }).ToList();

        var now = DateTimeOffset.UtcNow;
        var userDtos = users.Select(u =>
        {
            var assignedRoleIds = userRoles.Where(ur => ur.UserId == u.Id).Select(ur => ur.RoleId).ToList();
            var assignedRoleNames = assignedRoleIds
                .Where(roleDict.ContainsKey)
                .Select(rid => roleDict[rid])
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(n => n)
                .ToArray();

            var directPerms = userClaims
                .Where(uc => uc.UserId == u.Id)
                .Select(uc => uc.ClaimValue!)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x)
                .ToArray();

            var effectiveSet = new HashSet<string>(directPerms, StringComparer.OrdinalIgnoreCase);
            foreach (var rid in assignedRoleIds)
            {
                if (rolePermsMap.TryGetValue(rid, out var rp))
                    foreach (var p in rp) effectiveSet.Add(p);
            }
            if (assignedRoleNames.Contains(PmsRoles.SuperAdmin, StringComparer.OrdinalIgnoreCase))
            {
                foreach (var k in BscPermissions.AllKeys) effectiveSet.Add(k);
            }

            var effectiveList = effectiveSet.OrderBy(x => x).ToArray();
            var orgName = u.OrgUnitId.HasValue && orgUnits.TryGetValue(u.OrgUnitId.Value, out var ou)
                ? ou.Name
                : "Enterprise";
            var isLocked = u.LockoutEnabled && u.LockoutEnd.HasValue && u.LockoutEnd.Value > now;
            var persona = BscPermissions.ResolveDashboardPersona(assignedRoleNames, effectiveList);

            return new RbacUserDto(
                u.Id,
                u.UserName ?? u.Email ?? u.EmployeeId,
                u.EmployeeId,
                string.IsNullOrWhiteSpace(u.FullName) ? (u.Email ?? u.EmployeeId) : u.FullName,
                u.Email ?? string.Empty,
                u.OrgUnitId,
                orgName,
                u.CostCenter,
                isLocked,
                assignedRoleNames,
                directPerms,
                effectiveList,
                persona);
        }).ToList();

        return new RbacWorkspaceDto(BscPermissions.Catalog, roleDtos, userDtos);
    }

    public async Task<Result<string>> CreateRoleAsync(string name, string description, IReadOnlyList<string> permissions, CancellationToken ct = default)
    {
        var trimmed = name.Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
            return Result<string>.Failure("Role name is required.");
        if (await roleManager.RoleExistsAsync(trimmed))
            return Result<string>.Failure($"Role '{trimmed}' already exists.");

        var role = new ApplicationRole { Name = trimmed, Description = description.Trim() };
        var res = await roleManager.CreateAsync(role);
        if (!res.Succeeded)
            return Result<string>.Failure(string.Join("; ", res.Errors.Select(e => e.Description)));

        var validPerms = FilterValidPermissions(permissions);
        foreach (var perm in validPerms)
            await roleManager.AddClaimAsync(role, new Claim(BscClaimTypes.Permission, perm));

        cacheInvalidator.InvalidateAll();
        return Result<string>.Success(role.Id);
    }

    public async Task<Result> UpdateRoleAsync(string roleId, string name, string description, IReadOnlyList<string> permissions, CancellationToken ct = default)
    {
        var role = await roleManager.FindByIdAsync(roleId);
        if (role is null) return Result.Failure("Role not found.");

        var trimmed = name.Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
            return Result.Failure("Role name is required.");

        if (!string.Equals(role.Name, trimmed, StringComparison.OrdinalIgnoreCase) &&
            SystemRoleNames.Contains(role.Name ?? string.Empty))
        {
            return Result.Failure($"Built-in system role '{role.Name}' cannot be renamed.");
        }

        role.Name = trimmed;
        role.Description = description.Trim();
        var updateRes = await roleManager.UpdateAsync(role);
        if (!updateRes.Succeeded)
            return Result.Failure(string.Join("; ", updateRes.Errors.Select(e => e.Description)));

        await ReplaceRolePermissionClaimsAsync(role, permissions);
        cacheInvalidator.InvalidateAll();
        return Result.Success();
    }

    public async Task<Result> DeleteRoleAsync(string roleId, CancellationToken ct = default)
    {
        var role = await roleManager.FindByIdAsync(roleId);
        if (role is null) return Result.Failure("Role not found.");

        if (SystemRoleNames.Contains(role.Name ?? string.Empty))
            return Result.Failure($"Built-in system role '{role.Name}' cannot be deleted.");

        var assignedCount = await db.UserRoles.CountAsync(ur => ur.RoleId == roleId, ct);
        if (assignedCount > 0)
            return Result.Failure($"Cannot delete role '{role.Name}' while {assignedCount} user(s) are assigned to it.");

        var res = await roleManager.DeleteAsync(role);
        if (!res.Succeeded)
            return Result.Failure(string.Join("; ", res.Errors.Select(e => e.Description)));

        cacheInvalidator.InvalidateAll();
        return Result.Success();
    }

    public async Task<Result> SaveRolePermissionsAsync(string roleId, IReadOnlyList<string> permissions, CancellationToken ct = default)
    {
        var role = await roleManager.FindByIdAsync(roleId);
        if (role is null) return Result.Failure("Role not found.");

        await ReplaceRolePermissionClaimsAsync(role, permissions);
        cacheInvalidator.InvalidateAll();
        return Result.Success();
    }

    public async Task<Result> SaveUserAccessAsync(
        string userId,
        IReadOnlyList<string> roles,
        IReadOnlyList<string> directPermissions,
        long? orgUnitId,
        string? costCenter,
        bool isLockedOut,
        CancellationToken ct = default)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user is null) return Result.Failure("User account not found.");

        var distinctRoles = roles.Where(r => !string.IsNullOrWhiteSpace(r)).Select(r => r.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (distinctRoles.Count == 0)
            return Result.Failure("At least one role must be assigned.");

        foreach (var rName in distinctRoles)
        {
            if (!await roleManager.RoleExistsAsync(rName))
                return Result.Failure($"Role '{rName}' does not exist.");
        }

        var existingRoles = await userManager.GetRolesAsync(user);
        var toRemove = existingRoles.Where(r => !distinctRoles.Contains(r, StringComparer.OrdinalIgnoreCase)).ToList();
        var toAdd = distinctRoles.Where(r => !existingRoles.Contains(r, StringComparer.OrdinalIgnoreCase)).ToList();

        if (toRemove.Count > 0)
        {
            var remRes = await userManager.RemoveFromRolesAsync(user, toRemove);
            if (!remRes.Succeeded) return Result.Failure(string.Join("; ", remRes.Errors.Select(e => e.Description)));
        }
        if (toAdd.Count > 0)
        {
            var addRes = await userManager.AddToRolesAsync(user, toAdd);
            if (!addRes.Succeeded) return Result.Failure(string.Join("; ", addRes.Errors.Select(e => e.Description)));
        }

        var existingClaims = (await userManager.GetClaimsAsync(user))
            .Where(c => c.Type == BscClaimTypes.Permission)
            .ToList();
        if (existingClaims.Count > 0)
            await userManager.RemoveClaimsAsync(user, existingClaims);

        var validDirect = FilterValidPermissions(directPermissions);
        if (validDirect.Count > 0)
        {
            await userManager.AddClaimsAsync(
                user,
                validDirect.Select(p => new Claim(BscClaimTypes.Permission, p)));
        }

        user.OrgUnitId = orgUnitId is > 0 ? orgUnitId : null;
        if (!string.IsNullOrWhiteSpace(costCenter))
            user.CostCenter = costCenter.Trim().ToUpperInvariant();
        user.LockoutEnabled = true;
        user.LockoutEnd = isLockedOut ? DateTimeOffset.UtcNow.AddYears(100) : null;

        var updRes = await userManager.UpdateAsync(user);
        if (!updRes.Succeeded)
            return Result.Failure(string.Join("; ", updRes.Errors.Select(e => e.Description)));

        await userManager.UpdateSecurityStampAsync(user);
        cacheInvalidator.InvalidateUser(user.Id);
        return Result.Success();
    }

    public async Task<Result> ResetUserPasswordAsync(string userId, string newPassword, CancellationToken ct = default)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user is null) return Result.Failure("User account not found.");

        var token = await userManager.GeneratePasswordResetTokenAsync(user);
        var res = await userManager.ResetPasswordAsync(user, token, newPassword);
        if (!res.Succeeded)
            return Result.Failure(string.Join("; ", res.Errors.Select(e => e.Description)));

        user.LockoutEnd = null;
        await userManager.UpdateSecurityStampAsync(user);
        cacheInvalidator.InvalidateUser(user.Id);
        return Result.Success();
    }

    private async Task ReplaceRolePermissionClaimsAsync(ApplicationRole role, IReadOnlyList<string> permissions)
    {
        var existing = (await roleManager.GetClaimsAsync(role))
            .Where(c => c.Type == BscClaimTypes.Permission)
            .ToList();
        foreach (var c in existing)
            await roleManager.RemoveClaimAsync(role, c);

        var effectivePerms = string.Equals(role.Name, PmsRoles.SuperAdmin, StringComparison.OrdinalIgnoreCase)
            ? BscPermissions.AllKeys.ToList()
            : FilterValidPermissions(permissions);

        foreach (var perm in effectivePerms)
            await roleManager.AddClaimAsync(role, new Claim(BscClaimTypes.Permission, perm));
    }

    private static List<string> FilterValidPermissions(IEnumerable<string>? permissions)
    {
        if (permissions is null) return [];
        var catalogSet = BscPermissions.AllKeys.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return permissions
            .Where(p => !string.IsNullOrWhiteSpace(p) && catalogSet.Contains(p.Trim()))
            .Select(p => catalogSet.First(k => string.Equals(k, p.Trim(), StringComparison.OrdinalIgnoreCase)))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(p => p)
            .ToList();
    }
}

public sealed class AnalyticsCsvAndWorkbookExporter : IAnalyticsExcelExporter
{
    public byte[] Export207010Csv(Dashboard207010SnapshotDto snapshot)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Scope,Employees,Evaluated,AverageScoreOutOf5,Top20,Middle70,Bottom10");
        var d = snapshot.Distribution207010;
        sb.AppendLine($"\"{snapshot.ScopeLabel}\",{snapshot.ScopedEmployeeCount},{d.TotalEvaluated},{d.EnterpriseAverageScoreOutOf5:F2},{d.Top20Count},{d.Middle70Count},{d.Bottom10Count}");
        return Encoding.UTF8.GetBytes(sb.ToString());
    }

    public byte[] Export207010Workbook(Dashboard207010SnapshotDto snapshot) => Export207010Csv(snapshot);
}
