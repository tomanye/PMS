using System.Text.Json;
using BSC.Application.Abstractions;
using BSC.Application.Communications;
using BSC.Domain.ContinuousReview;
using BSC.Domain.Governance;
using BSC.Domain.Organization;
using BSC.Shared;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Logging;

namespace BSC.Application.Platform;

public interface IPlatformRepository
{
    Task<FeatureFlag?> FindFlagAsync(string featureKey, CancellationToken ct = default);
    Task<IReadOnlyList<FeatureFlag>> ListFlagsAsync(CancellationToken ct = default);
    Task AddFlagAsync(FeatureFlag flag, CancellationToken ct = default);

    Task<IReadOnlyList<IntegrationOutboxMessage>> ListPendingOutboxAsync(int maxMessages, int maxRetries, CancellationToken ct = default);
    Task AddOutboxMessageAsync(IntegrationOutboxMessage message, CancellationToken ct = default);
    Task<IntegrationOutboxMessage?> FindOutboxMessageAsync(long id, CancellationToken ct = default);

    Task<IReadOnlyList<SystemApiClient>> ListApiClientsAsync(CancellationToken ct = default);
    Task<SystemApiClient?> FindApiClientByPrefixAsync(string prefix, CancellationToken ct = default);
    Task AddApiClientAsync(SystemApiClient client, CancellationToken ct = default);

    Task<IReadOnlyList<HrisEmployeeSnapshot>> ListUnappliedSnapshotsAsync(int maxRows, CancellationToken ct = default);
    Task AddHrisSnapshotAsync(HrisEmployeeSnapshot snapshot, CancellationToken ct = default);
    Task<HrisEmployeeSnapshot?> FindHrisSnapshotAsync(long id, CancellationToken ct = default);

    Task<OrgUnit?> FindOrgUnitByCodeAsync(string code, CancellationToken ct = default);
    Task AddOrgUnitAsync(OrgUnit unit, CancellationToken ct = default);
    Task<Employee?> FindEmployeeByEmployeeIdAsync(string employeeId, CancellationToken ct = default);
    Task AddEmployeeAsync(Employee employee, CancellationToken ct = default);
}

// ---------------------------------------------------------------------------
// Multi-tenancy
// ---------------------------------------------------------------------------

public interface ITenantRepository
{
    Task<Tenant?> FindTenantAsync(long id, CancellationToken ct = default);
    Task<Tenant?> FindTenantByCodeAsync(string tenantCode, CancellationToken ct = default);
    Task<Tenant?> FindDefaultTenantAsync(CancellationToken ct = default);
    Task<IReadOnlyList<Tenant>> ListTenantsAsync(bool includeInactive = false, CancellationToken ct = default);
    Task AddTenantAsync(Tenant tenant, CancellationToken ct = default);
    Task<bool> TenantCodeExistsAsync(string tenantCode, CancellationToken ct = default);
    Task<bool> HostDomainExistsAsync(string hostDomain, CancellationToken ct = default);
}

public sealed record CreateTenantCommand(string TenantCode, string Name, string? NameAm, string? PrimaryContactEmail,
    string? HostDomain, string DefaultLanguage, string DefaultFiscalYearLabel)
    : ICommand<long>, IRequirePermission { public string RequiredPermission => BscPermissions.PlatformTenantsManage; }

public sealed class CreateTenantValidator : AbstractValidator<CreateTenantCommand>
{
    public CreateTenantValidator()
    {
        RuleFor(x => x.TenantCode).NotEmpty().MaximumLength(24).Matches("^[A-Za-z0-9-]{2,24}$");
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.DefaultLanguage).Must(l => l is "en" or "am");
    }
}

public sealed record UpdateTenantCommand(long Id, string Name, string? NameAm, string? PrimaryContactEmail,
    string? HostDomain, string DefaultLanguage, string DefaultFiscalYearLabel, string? Notes)
    : ICommand, IRequirePermission { public string RequiredPermission => BscPermissions.PlatformTenantsManage; }

public sealed record ArchiveTenantCommand(long Id) : ICommand, IRequirePermission
{ public string RequiredPermission => BscPermissions.PlatformTenantsManage; }

public sealed record RestoreTenantCommand(long Id) : ICommand, IRequirePermission
{ public string RequiredPermission => BscPermissions.PlatformTenantsManage; }

public sealed record ListTenantsQuery(bool IncludeInactive = false)
    : IQuery<IReadOnlyList<Tenant>>, IRequirePermission { public string RequiredPermission => BscPermissions.PlatformTenantsManage; }

public sealed record ResolveTenantByHostQuery(string Host) : IQuery<Tenant?>;

public sealed class TenantCommandHandlers(
    ITenantRepository repo, IUnitOfWork uow, ICurrentUserContext currentUser, ILogger<TenantCommandHandlers> logger)
    : IRequestHandler<CreateTenantCommand, Result<long>>,
      IRequestHandler<UpdateTenantCommand, Result>,
      IRequestHandler<ArchiveTenantCommand, Result>,
      IRequestHandler<RestoreTenantCommand, Result>,
      IRequestHandler<ListTenantsQuery, IReadOnlyList<Tenant>>,
      IRequestHandler<ResolveTenantByHostQuery, Tenant?>
{
    private string Actor => currentUser.IsAuthenticated ? currentUser.EmployeeId.Value : "SYSTEM";

    public async Task<Result<long>> Handle(CreateTenantCommand request, CancellationToken ct)
    {
        if (await repo.TenantCodeExistsAsync(request.TenantCode.Trim(), ct))
            return Result<long>.Failure($"Tenant code '{request.TenantCode.Trim().ToUpperInvariant()}' already exists.");
        if (!string.IsNullOrWhiteSpace(request.HostDomain) && await repo.HostDomainExistsAsync(request.HostDomain.Trim(), ct))
            return Result<long>.Failure($"Host domain '{request.HostDomain}' is already assigned to another tenant.");

        var res = Tenant.Create(request.TenantCode, request.Name, request.NameAm, request.PrimaryContactEmail,
            request.HostDomain, request.DefaultLanguage, request.DefaultFiscalYearLabel, Actor);
        if (res.IsFailure) return Result<long>.Failure(res.Error!);
        await repo.AddTenantAsync(res.Value!, ct);
        await uow.SaveChangesAsync(ct);
        logger.LogInformation("Tenant {Code} created by {Actor}", res.Value!.TenantCode, Actor);
        return Result<long>.Success(res.Value!.Id);
    }

    public async Task<Result> Handle(UpdateTenantCommand request, CancellationToken ct)
    {
        var tenant = await repo.FindTenantAsync(request.Id, ct);
        if (tenant is null) return Result.Failure("Tenant not found.");
        var res = tenant.Update(request.Name, request.NameAm, request.PrimaryContactEmail, request.HostDomain,
            request.DefaultLanguage, request.DefaultFiscalYearLabel, request.Notes, Actor);
        if (res.IsFailure) return res;
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> Handle(ArchiveTenantCommand request, CancellationToken ct)
    {
        var tenant = await repo.FindTenantAsync(request.Id, ct);
        if (tenant is null) return Result.Failure("Tenant not found.");
        var res = tenant.Archive(Actor);
        if (res.IsFailure) return res;
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> Handle(RestoreTenantCommand request, CancellationToken ct)
    {
        var tenant = await repo.FindTenantAsync(request.Id, ct);
        if (tenant is null) return Result.Failure("Tenant not found.");
        tenant.Restore(Actor);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public Task<IReadOnlyList<Tenant>> Handle(ListTenantsQuery request, CancellationToken ct) =>
        repo.ListTenantsAsync(request.IncludeInactive, ct);

    public async Task<Tenant?> Handle(ResolveTenantByHostQuery request, CancellationToken ct)
    {
        var host = request.Host.Trim().ToLowerInvariant();
        var tenants = await repo.ListTenantsAsync(includeInactive: false, ct);
        return tenants.FirstOrDefault(t => !string.IsNullOrWhiteSpace(t.HostDomain) && host.EndsWith(t.HostDomain, StringComparison.OrdinalIgnoreCase))
               ?? tenants.FirstOrDefault(t => t.IsDefault);
    }
}

/// <summary>Cache abstraction: in-memory by default, distributed (Redis) when configured.</summary>
public interface ICacheProvider
{
    Task<T?> GetAsync<T>(string key, CancellationToken ct = default) where T : class;
    Task SetAsync<T>(string key, T value, TimeSpan? absoluteExpiration = null, CancellationToken ct = default) where T : class;
    Task RemoveAsync(string key, CancellationToken ct = default);
}

/// <summary>Runtime feature-flag evaluation with request-safe caching.</summary>
public interface IFeatureFlagService
{
    Task<bool> IsEnabledAsync(string featureKey, CancellationToken ct = default);
    Task<bool> IsEnabledForAsync(string featureKey, string? roleName, CancellationToken ct = default);
    void InvalidateCache();
}

// ---------------------------------------------------------------------------
// Feature flags
// ---------------------------------------------------------------------------

public sealed record UpsertFeatureFlagCommand(string FeatureKey, string? Description, bool IsEnabled, int RolloutPercentage, string? AllowedRolesCsv)
    : ICommand<long>, IRequirePermission { public string RequiredPermission => BscPermissions.PlatformFlagsManage; }

public sealed class UpsertFeatureFlagValidator : AbstractValidator<UpsertFeatureFlagCommand>
{
    public UpsertFeatureFlagValidator()
    {
        RuleFor(x => x.FeatureKey).NotEmpty().MaximumLength(100);
        RuleFor(x => x.RolloutPercentage).InclusiveBetween(0, 100);
    }
}

public sealed record ListFeatureFlagsQuery : IQuery<IReadOnlyList<FeatureFlag>>, IRequirePermission
{ public string RequiredPermission => BscPermissions.PlatformFlagsManage; }

// ---------------------------------------------------------------------------
// Outbox
// ---------------------------------------------------------------------------

public sealed record ListPendingOutboxQuery(int Take = 100) : IQuery<IReadOnlyList<IntegrationOutboxMessage>>, IRequirePermission
{ public string RequiredPermission => BscPermissions.PlatformOutboxView; }

public sealed record RetryOutboxMessageCommand(long MessageId) : ICommand, IRequirePermission
{ public string RequiredPermission => BscPermissions.PlatformOutboxView; }

/// <summary>
/// Outbox processor used by the Hangfire sweeper and on-demand retry. Publishes
/// pending messages through MediatR when they implement INotification, records
/// failures with exponential backoff, and never throws to the caller.
/// </summary>
public interface IOutboxProcessor
{
    Task<OutboxSweepResult> ProcessPendingAsync(int maxMessages = 50, CancellationToken ct = default);
}

public sealed record OutboxSweepResult(int Processed, int Failed, int StillPending);

// ---------------------------------------------------------------------------
// API clients (system-to-system auth)
// ---------------------------------------------------------------------------

public sealed record IssueApiClientCommand(string ClientName, string ScopesCsv)
    : ICommand<IssuedApiClientDto>, IRequirePermission { public string RequiredPermission => BscPermissions.PlatformApiClientsManage; }

public sealed record IssuedApiClientDto(long Id, string ClientName, string RawKey, string ScopesCsv);

public sealed record RevokeApiClientCommand(long ClientId) : ICommand, IRequirePermission
{ public string RequiredPermission => BscPermissions.PlatformApiClientsManage; }

public sealed record ListApiClientsQuery : IQuery<IReadOnlyList<SystemApiClient>>, IRequirePermission
{ public string RequiredPermission => BscPermissions.PlatformApiClientsManage; }

// ---------------------------------------------------------------------------
// HRIS synchronization
// ---------------------------------------------------------------------------

public sealed record HrisEmployeeRecordInput(
    string ExternalEmployeeId, string FullName, string Email, string JobTitle, string? PositionCode,
    string? Grade, string OrgUnitCode, string? ManagerExternalId, string CostCenter, string? EmploymentType);

public sealed record IngestHrisSnapshotCommand(string SourceSystem, IReadOnlyList<HrisEmployeeRecordInput> Records)
    : ICommand<HrisSyncResult>, IRequirePermission { public string RequiredPermission => BscPermissions.PlatformHrisSync; }

public sealed class IngestHrisSnapshotValidator : AbstractValidator<IngestHrisSnapshotCommand>
{
    public IngestHrisSnapshotValidator()
    {
        RuleFor(x => x.SourceSystem).NotEmpty().MaximumLength(60);
        RuleFor(x => x.Records).NotEmpty();
    }
}

public sealed record HrisSyncResult(int SnapshotsIngested, int EmployeesCreated, int EmployeesUpdated, int OrgUnitsCreated, int Failures, IReadOnlyList<string> Errors);

public sealed record ApplyHrisSnapshotsCommand : ICommand<HrisSyncResult>, IRequirePermission
{ public string RequiredPermission => BscPermissions.PlatformHrisSync; }

// ---------------------------------------------------------------------------
// Handlers
// ---------------------------------------------------------------------------

public sealed class PlatformCommandHandlers(
    IPlatformRepository repo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser,
    IFeatureFlagService featureFlags,
    ILogger<PlatformCommandHandlers> logger)
    : IRequestHandler<UpsertFeatureFlagCommand, Result<long>>,
      IRequestHandler<ListFeatureFlagsQuery, IReadOnlyList<FeatureFlag>>,
      IRequestHandler<IssueApiClientCommand, Result<IssuedApiClientDto>>,
      IRequestHandler<RevokeApiClientCommand, Result>,
      IRequestHandler<ListApiClientsQuery, IReadOnlyList<SystemApiClient>>
{
    private string Actor => currentUser.IsAuthenticated ? currentUser.EmployeeId.Value : "SYSTEM";

    public async Task<Result<long>> Handle(UpsertFeatureFlagCommand request, CancellationToken ct)
    {
        var existing = await repo.FindFlagAsync(request.FeatureKey, ct);
        if (existing is null)
        {
            var res = FeatureFlag.Create(request.FeatureKey, request.Description, request.IsEnabled,
                request.RolloutPercentage, request.AllowedRolesCsv, Actor);
            if (res.IsFailure) return Result<long>.Failure(res.Error!);
            await repo.AddFlagAsync(res.Value!, ct);
            await uow.SaveChangesAsync(ct);
            featureFlags.InvalidateCache();
            return Result<long>.Success(res.Value!.Id);
        }
        var update = existing.Update(request.Description, request.IsEnabled, request.RolloutPercentage, request.AllowedRolesCsv, Actor);
        if (update.IsFailure) return Result<long>.Failure(update.Error!);
        await uow.SaveChangesAsync(ct);
        featureFlags.InvalidateCache();
        return Result<long>.Success(existing.Id);
    }

    public Task<IReadOnlyList<FeatureFlag>> Handle(ListFeatureFlagsQuery request, CancellationToken ct) =>
        repo.ListFlagsAsync(ct);

    public async Task<Result<IssuedApiClientDto>> Handle(IssueApiClientCommand request, CancellationToken ct)
    {
        var res = SystemApiClient.Issue(request.ClientName, request.ScopesCsv, Actor,
            () => Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)));
        if (res.IsFailure) return Result<IssuedApiClientDto>.Failure(res.Error!);
        var (client, rawKey) = res.Value!;
        await repo.AddApiClientAsync(client, ct);
        await uow.SaveChangesAsync(ct);
        // The raw key is returned exactly once and never persisted.
        logger.LogInformation("API client {Client} ({Id}) issued by {Actor}", client.ClientName, client.Id, Actor);
        return Result<IssuedApiClientDto>.Success(new IssuedApiClientDto(client.Id, client.ClientName, rawKey, client.ScopesCsv));
    }

    public async Task<Result> Handle(RevokeApiClientCommand request, CancellationToken ct)
    {
        var clients = await repo.ListApiClientsAsync(ct);
        var client = clients.FirstOrDefault(c => c.Id == request.ClientId);
        if (client is null) return Result.Failure("API client not found.");
        client.Revoke(Actor);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public Task<IReadOnlyList<SystemApiClient>> Handle(ListApiClientsQuery request, CancellationToken ct) =>
        repo.ListApiClientsAsync(ct);
}

public sealed class PlatformQueryHandlers(IPlatformRepository repo)
    : IRequestHandler<ListPendingOutboxQuery, IReadOnlyList<IntegrationOutboxMessage>>
{
    public Task<IReadOnlyList<IntegrationOutboxMessage>> Handle(ListPendingOutboxQuery request, CancellationToken ct) =>
        repo.ListPendingOutboxAsync(request.Take, 10, ct);
}

/// <summary>
/// Applies HRIS snapshots to the employee master: creates missing OrgUnits and
/// Employees, updates job title / supervisor / cost center, and derives the
/// management hierarchy level for automatic role assignment inputs.
/// </summary>
public sealed class HrisSyncHandlers(
    IPlatformRepository repo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser,
    ILogger<HrisSyncHandlers> logger)
    : IRequestHandler<IngestHrisSnapshotCommand, Result<HrisSyncResult>>,
      IRequestHandler<ApplyHrisSnapshotsCommand, Result<HrisSyncResult>>
{
    private string Actor => currentUser.IsAuthenticated ? currentUser.EmployeeId.Value : "SYSTEM";

    public async Task<Result<HrisSyncResult>> Handle(IngestHrisSnapshotCommand request, CancellationToken ct)
    {
        int ingested = 0;
        var errors = new List<string>();
        foreach (var record in request.Records)
        {
            var res = HrisEmployeeSnapshot.Create(request.SourceSystem, record.ExternalEmployeeId, record.FullName,
                record.Email, record.JobTitle, record.PositionCode, record.Grade, record.OrgUnitCode,
                record.ManagerExternalId, record.CostCenter, record.EmploymentType,
                JsonSerializer.Serialize(record), Actor);
            if (res.IsFailure)
            {
                errors.Add($"{record.ExternalEmployeeId}: {res.Error}");
                continue;
            }
            await repo.AddHrisSnapshotAsync(res.Value!, ct);
            ingested++;
        }
        await uow.SaveChangesAsync(ct);
        logger.LogInformation("HRIS ingest from {Source}: {Ingested} snapshots, {Errors} rejected", request.SourceSystem, ingested, errors.Count);
        return Result<HrisSyncResult>.Success(new HrisSyncResult(ingested, 0, 0, 0, errors.Count, errors));
    }

    public async Task<Result<HrisSyncResult>> Handle(ApplyHrisSnapshotsCommand request, CancellationToken ct)
    {
        var snapshots = await repo.ListUnappliedSnapshotsAsync(500, ct);
        int created = 0, updated = 0, orgCreated = 0, failures = 0;
        var errors = new List<string>();

        foreach (var snapshot in snapshots)
        {
            try
            {
                var orgUnit = await repo.FindOrgUnitByCodeAsync(snapshot.OrgUnitCode, ct);
                if (orgUnit is null)
                {
                    var unitRes = OrgUnit.Create(snapshot.OrgUnitCode, snapshot.OrgUnitCode, OrgHierarchyLevel.Department,
                        null, snapshot.CostCenter, null, null, false, Actor);
                    if (unitRes.IsFailure)
                    {
                        snapshot.MarkFailed(unitRes.Error!, Actor);
                        failures++;
                        errors.Add($"{snapshot.ExternalEmployeeId}: {unitRes.Error}");
                        continue;
                    }
                    await repo.AddOrgUnitAsync(unitRes.Value!, ct);
                    orgUnit = unitRes.Value!;
                    orgCreated++;
                }

                var existingEmployee = await repo.FindEmployeeByEmployeeIdAsync(snapshot.ExternalEmployeeId, ct);
                if (existingEmployee is null)
                {
                    var empRes = Employee.Create(snapshot.ExternalEmployeeId, snapshot.FullName, snapshot.Email,
                        snapshot.JobTitle, orgUnit.Id, snapshot.CostCenter, null,
                        createdBy: Actor);
                    if (empRes.IsFailure)
                    {
                        snapshot.MarkFailed(empRes.Error!, Actor);
                        failures++;
                        errors.Add($"{snapshot.ExternalEmployeeId}: {empRes.Error}");
                        continue;
                    }
                    await repo.AddEmployeeAsync(empRes.Value!, ct);
                    created++;
                }
                else
                {
                    existingEmployee.UpdateDetails(snapshot.FullName, snapshot.Email, snapshot.JobTitle,
                        orgUnit.Id, snapshot.CostCenter, null, OrgHierarchyLevel.Individual,
                        EmployeeLifecycleStatus.Active, existingEmployee.HireDate, null,
                        existingEmployee.LeaveStartDate, existingEmployee.LeaveEndDate, Actor);
                    updated++;
                }
                snapshot.MarkApplied(Actor);
            }
            catch (Exception ex)
            {
                snapshot.MarkFailed(ex.Message, Actor);
                failures++;
                errors.Add($"{snapshot.ExternalEmployeeId}: {ex.Message}");
            }
        }

        await uow.SaveChangesAsync(ct);
        logger.LogInformation("HRIS apply: created {Created} employees, updated {Updated}, {OrgCreated} org units, {Failures} failures",
            created, updated, orgCreated, failures);
        return Result<HrisSyncResult>.Success(new HrisSyncResult(snapshots.Count, created, updated, orgCreated, failures, errors));
    }
}
