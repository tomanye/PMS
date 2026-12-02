using BSC.Domain.Common;
using BSC.Shared;

namespace BSC.Domain.Governance;

/// <summary>
/// Transactional outbox row. Domain events captured during SaveChanges are
/// persisted in the same transaction and dispatched after commit; a Hangfire
/// sweeper retries any message whose in-process dispatch failed.
/// </summary>
public sealed class IntegrationOutboxMessage : Entity<long>
{
    private IntegrationOutboxMessage() { }

    public string EventType { get; private set; } = string.Empty;
    public string PayloadJson { get; private set; } = string.Empty;
    public string? CorrelationId { get; private set; }
    public DateTime OccurredAtUtc { get; private set; }
    public DateTime? ProcessedAtUtc { get; private set; }
    public int RetryCount { get; private set; }
    public string? LastError { get; private set; }

    public static IntegrationOutboxMessage Enqueue(string eventType, string payloadJson, string? correlationId, DateTime utcNow) =>
        new()
        {
            EventType = eventType,
            PayloadJson = payloadJson,
            CorrelationId = correlationId,
            OccurredAtUtc = utcNow,
            CreatedBy = "SYSTEM"
        };

    public void MarkProcessed(DateTime utcNow)
    {
        ProcessedAtUtc = utcNow;
    }

    public void RecordFailure(string error, DateTime utcNow)
    {
        RetryCount++;
        LastError = error.Length > 2000 ? error[..2000] : error;
        RevisedBy = "SYSTEM";
        RevisionDateUtc = utcNow;
    }

    public bool IsPending => !ProcessedAtUtc.HasValue;
    public bool IsReadyForRetry(int maxRetries, DateTime utcNow) =>
        !ProcessedAtUtc.HasValue && RetryCount < maxRetries &&
        (!RevisionDateUtc.HasValue || utcNow >= RevisionDateUtc.Value.AddSeconds(Math.Min(300, 5 * Math.Pow(2, Math.Min(RetryCount, 6)))));
}

/// <summary>Configurable feature flag for controlled feature rollout.</summary>
public sealed class FeatureFlag : AggregateRoot<long>
{
    private FeatureFlag() { }

    public string FeatureKey { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public bool IsEnabled { get; private set; }
    /// <summary>Percentage of users (0-100) for gradual rollout; 100 = everyone.</summary>
    public int RolloutPercentage { get; private set; } = 100;
    /// <summary>When non-empty, only these roles see the feature regardless of rollout percentage.</summary>
    public string? AllowedRolesCsv { get; private set; }
    public string UpdatedBy { get; private set; } = string.Empty;
    public DateTime UpdatedAtUtc { get; private set; }

    public static Result<FeatureFlag> Create(string featureKey, string? description, bool isEnabled, int rolloutPercentage, string? allowedRolesCsv, string actorId)
    {
        if (string.IsNullOrWhiteSpace(featureKey) || featureKey.Trim().Length > 100)
            return Result<FeatureFlag>.Failure("A feature key of at most 100 characters is required.");
        if (rolloutPercentage is < 0 or > 100)
            return Result<FeatureFlag>.Failure("Rollout percentage must be between 0 and 100.");

        return Result<FeatureFlag>.Success(new FeatureFlag
        {
            FeatureKey = featureKey.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            IsEnabled = isEnabled,
            RolloutPercentage = rolloutPercentage,
            AllowedRolesCsv = string.IsNullOrWhiteSpace(allowedRolesCsv) ? null : allowedRolesCsv,
            UpdatedBy = actorId,
            UpdatedAtUtc = DateTime.UtcNow
        });
    }

    public bool IsEnabledFor(string? roleName, bool stableUserBucketEnabled)
    {
        if (!IsEnabled) return false;
        if (!string.IsNullOrWhiteSpace(AllowedRolesCsv))
        {
            var roles = AllowedRolesCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (roles.Length > 0)
                return roleName is not null && roles.Contains(roleName, StringComparer.OrdinalIgnoreCase);
        }
        if (RolloutPercentage >= 100) return true;
        if (RolloutPercentage <= 0) return false;
        return stableUserBucketEnabled;
    }

    public Result Update(string? description, bool isEnabled, int rolloutPercentage, string? allowedRolesCsv, string actorId)
    {
        if (rolloutPercentage is < 0 or > 100)
            return Result.Failure("Rollout percentage must be between 0 and 100.");
        Description = string.IsNullOrWhiteSpace(description) ? Description : description.Trim();
        IsEnabled = isEnabled;
        RolloutPercentage = rolloutPercentage;
        AllowedRolesCsv = string.IsNullOrWhiteSpace(allowedRolesCsv) ? null : allowedRolesCsv;
        UpdatedBy = actorId;
        UpdatedAtUtc = DateTime.UtcNow;
        TouchRevision(actorId);
        return Result.Success();
    }
}

/// <summary>Machine account for system-to-system API authentication (API key -> SHA-256 hash stored).</summary>
public sealed class SystemApiClient : AggregateRoot<long>
{
    private SystemApiClient() { }

    public string ClientName { get; private set; } = string.Empty;
    /// <summary>First 8 chars of the raw key, kept for identification; the raw key itself is never stored.</summary>
    public string ApiKeyPrefix { get; private set; } = string.Empty;
    public string ApiKeySha256 { get; private set; } = string.Empty;
    public string ScopesCsv { get; private set; } = string.Empty;
    public bool IsActive { get; private set; } = true;
    public DateTime? LastUsedAtUtc { get; private set; }

    public static Result<(SystemApiClient Client, string RawKey)> Issue(string clientName, string scopesCsv, string actorId, Func<string> keyGenerator)
    {
        if (string.IsNullOrWhiteSpace(clientName)) return Result<(SystemApiClient, string)>.Failure("A client name is required.");
        var rawKey = keyGenerator();
        if (string.IsNullOrWhiteSpace(rawKey) || rawKey.Length < 32)
            return Result<(SystemApiClient, string)>.Failure("Generated API keys must be at least 32 characters.");

        var client = new SystemApiClient
        {
            ClientName = clientName.Trim(),
            ApiKeyPrefix = rawKey[..8],
            ApiKeySha256 = ComputeKeyHash(rawKey),
            ScopesCsv = string.IsNullOrWhiteSpace(scopesCsv) ? "reports.read" : scopesCsv.Trim(),
            CreatedBy = actorId
        };
        return Result<(SystemApiClient, string)>.Success((client, rawKey));
    }

    public static string ComputeKeyHash(string rawKey) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(rawKey)));

    public bool MatchesKey(string rawKey) =>
        IsActive && string.Equals(ApiKeySha256, ComputeKeyHash(rawKey), StringComparison.Ordinal);

    public void TouchUsage(DateTime utcNow) { LastUsedAtUtc = utcNow; }
    public void Revoke(string actorId) { IsActive = false; TouchRevision(actorId); }
}

/// <summary>Inbound employee master-data snapshot from an HRIS sync run (positions, grades, managers, cost centers).</summary>
public sealed class HrisEmployeeSnapshot : Entity<long>
{
    private HrisEmployeeSnapshot() { }

    public string SourceSystem { get; private set; } = "HRIS";
    public string ExternalEmployeeId { get; private set; } = string.Empty;
    public string FullName { get; private set; } = string.Empty;
    public string Email { get; private set; } = string.Empty;
    public string JobTitle { get; private set; } = string.Empty;
    public string? PositionCode { get; private set; }
    public string? Grade { get; private set; }
    public string OrgUnitCode { get; private set; } = string.Empty;
    public string? ManagerExternalId { get; private set; }
    public string CostCenter { get; private set; } = string.Empty;
    public string? EmploymentType { get; private set; }
    public string? SnapshotJson { get; private set; }
    public DateTime SyncedAtUtc { get; private set; }
    public bool AppliedToEmployeeMaster { get; private set; }
    public string? AppliedException { get; private set; }

    public static Result<HrisEmployeeSnapshot> Create(
        string sourceSystem, string externalEmployeeId, string fullName, string email, string jobTitle,
        string? positionCode, string? grade, string orgUnitCode, string? managerExternalId, string costCenter,
        string? employmentType, string? snapshotJson, string actorId)
    {
        if (string.IsNullOrWhiteSpace(externalEmployeeId) || string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(email))
            return Result<HrisEmployeeSnapshot>.Failure("External employee id, full name and email are required.");
        if (string.IsNullOrWhiteSpace(orgUnitCode)) return Result<HrisEmployeeSnapshot>.Failure("An organizational unit code is required.");
        if (string.IsNullOrWhiteSpace(costCenter)) return Result<HrisEmployeeSnapshot>.Failure("A cost center is required.");

        return Result<HrisEmployeeSnapshot>.Success(new HrisEmployeeSnapshot
        {
            SourceSystem = string.IsNullOrWhiteSpace(sourceSystem) ? "HRIS" : sourceSystem.Trim(),
            ExternalEmployeeId = externalEmployeeId.Trim(),
            FullName = fullName.Trim(),
            Email = email.Trim().ToLowerInvariant(),
            JobTitle = string.IsNullOrWhiteSpace(jobTitle) ? "Staff" : jobTitle.Trim(),
            PositionCode = string.IsNullOrWhiteSpace(positionCode) ? null : positionCode.Trim(),
            Grade = string.IsNullOrWhiteSpace(grade) ? null : grade.Trim(),
            OrgUnitCode = orgUnitCode.Trim().ToUpperInvariant(),
            ManagerExternalId = string.IsNullOrWhiteSpace(managerExternalId) ? null : managerExternalId.Trim(),
            CostCenter = costCenter.Trim().ToUpperInvariant(),
            EmploymentType = string.IsNullOrWhiteSpace(employmentType) ? null : employmentType.Trim(),
            SnapshotJson = snapshotJson,
            SyncedAtUtc = DateTime.UtcNow,
            CreatedBy = actorId
        });
    }

    public void MarkApplied(string actorId)
    {
        AppliedToEmployeeMaster = true;
        AppliedException = null;
        TouchRevision(actorId);
    }

    public void MarkFailed(string exception, string actorId)
    {
        AppliedToEmployeeMaster = false;
        AppliedException = exception.Length > 1000 ? exception[..1000] : exception;
        TouchRevision(actorId);
    }
}
