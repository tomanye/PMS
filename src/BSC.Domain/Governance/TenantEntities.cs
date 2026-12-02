using BSC.Domain.Common;
using BSC.Shared;

namespace BSC.Domain.Governance;

public sealed record TenantRegisteredDomainEvent(long TenantId, string TenantCode, string ActorId) : DomainEventBase;

/// <summary>
/// Tenant master record for multi-branch/multi-entity operation (shared database,
/// shared schema with tenant-scoped master data). Business records inherit
/// tenancy through their OrgUnit assignment; OrgUnit and Employee carry the
/// direct TenantId with EF global query filters.
/// </summary>
public sealed class Tenant : AggregateRoot<long>
{
    private Tenant() { }

    public string TenantCode { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string? NameAm { get; private set; }
    public string? PrimaryContactEmail { get; private set; }
    public string? HostDomain { get; private set; }
    public string DefaultLanguage { get; private set; } = "en";
    public string DefaultFiscalYearLabel { get; private set; } = "2019 EC";
    public bool IsDefault { get; private set; }
    public string? Notes { get; private set; }

    public static Result<Tenant> Create(
        string tenantCode, string name, string? nameAm, string? primaryContactEmail,
        string? hostDomain, string defaultLanguage, string defaultFiscalYearLabel, string actorId)
    {
        if (string.IsNullOrWhiteSpace(tenantCode) || tenantCode.Trim().Length > 24)
            return Result<Tenant>.Failure("Tenant code is required and must be at most 24 characters.");
        if (!System.Text.RegularExpressions.Regex.IsMatch(tenantCode.Trim(), @"^[A-Za-z0-9\-]{2,24}$"))
            return Result<Tenant>.Failure("Tenant code may contain only letters, digits, and dashes (2-24 characters).");
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 200)
            return Result<Tenant>.Failure("Tenant name is required and must be at most 200 characters.");
        if (!string.IsNullOrWhiteSpace(primaryContactEmail) && !primaryContactEmail.Contains('@'))
            return Result<Tenant>.Failure("Primary contact email is not valid.");
        if (defaultLanguage is not ("en" or "am"))
            return Result<Tenant>.Failure("Default language must be 'en' or 'am'.");

        var tenant = new Tenant
        {
            TenantCode = tenantCode.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            NameAm = string.IsNullOrWhiteSpace(nameAm) ? null : nameAm.Trim(),
            PrimaryContactEmail = string.IsNullOrWhiteSpace(primaryContactEmail) ? null : primaryContactEmail.Trim().ToLowerInvariant(),
            HostDomain = string.IsNullOrWhiteSpace(hostDomain) ? null : hostDomain.Trim().ToLowerInvariant(),
            DefaultLanguage = defaultLanguage,
            DefaultFiscalYearLabel = string.IsNullOrWhiteSpace(defaultFiscalYearLabel) ? "2019 EC" : defaultFiscalYearLabel.Trim(),
            CreatedBy = actorId
        };
        tenant.RaiseDomainEvent(new TenantRegisteredDomainEvent(tenant.Id, tenant.TenantCode, actorId));
        return Result<Tenant>.Success(tenant);
    }

    public Result Update(string name, string? nameAm, string? primaryContactEmail, string? hostDomain,
        string defaultLanguage, string defaultFiscalYearLabel, string? notes, string actorId)
    {
        if (string.IsNullOrWhiteSpace(name)) return Result.Failure("Tenant name is required.");
        if (defaultLanguage is not ("en" or "am")) return Result.Failure("Default language must be 'en' or 'am'.");

        Name = name.Trim();
        NameAm = string.IsNullOrWhiteSpace(nameAm) ? null : nameAm.Trim();
        PrimaryContactEmail = string.IsNullOrWhiteSpace(primaryContactEmail) ? null : primaryContactEmail.Trim().ToLowerInvariant();
        HostDomain = string.IsNullOrWhiteSpace(hostDomain) ? null : hostDomain.Trim().ToLowerInvariant();
        DefaultLanguage = defaultLanguage;
        DefaultFiscalYearLabel = string.IsNullOrWhiteSpace(defaultFiscalYearLabel) ? DefaultFiscalYearLabel : defaultFiscalYearLabel.Trim();
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        TouchRevision(actorId);
        return Result.Success();
    }

    public void MarkAsDefault(string actorId)
    {
        IsDefault = true;
        TouchRevision(actorId);
    }

    public Result Archive(string actorId)
    {
        if (IsDefault) return Result.Failure("The default tenant cannot be archived.");
        Status = RecordStatus.Inactive;
        TouchRevision(actorId);
        return Result.Success();
    }

    public Result Restore(string actorId)
    {
        Status = RecordStatus.Active;
        TouchRevision(actorId);
        return Result.Success();
    }
}
