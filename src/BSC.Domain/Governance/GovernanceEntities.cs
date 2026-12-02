using BSC.Domain.Common;

namespace BSC.Domain.Governance;

public sealed class WindowGate : AggregateRoot<long>
{
    private WindowGate() { }
    public string GateCode { get; private set; } = string.Empty;
    public string Title { get; private set; } = string.Empty;
    public string FiscalYearLabel { get; private set; } = string.Empty;
    public DateTime OpensAtUtc { get; private set; }
    public DateTime ClosesAtUtc { get; private set; }
    public bool IsManuallyLocked { get; private set; }

    public bool IsOpenAt(DateTime utcNow) => !IsManuallyLocked && utcNow >= OpensAtUtc && utcNow <= ClosesAtUtc;
}

public sealed class RatingScaleBand : Entity<long>
{
    public int Score { get; set; }
    public decimal? MinPercentInclusive { get; set; }
    public decimal? MaxPercentInclusive { get; set; }
    public string Label { get; set; } = string.Empty;
    public string ColorHex { get; set; } = "#2563eb";
}

public sealed class AuditLogEntry
{
    public long Id { get; set; }
    public string ActorId { get; set; } = "SYSTEM";
    public string UserName { get; set; } = string.Empty;
    public string EntityName { get; set; } = string.Empty;
    public string EntityKey { get; set; } = string.Empty;
    public string ActionType { get; set; } = string.Empty;
    public string Source { get; set; } = "Database";
    public string HttpMethod { get; set; } = string.Empty;
    public string RequestPath { get; set; } = string.Empty;
    public string? Module { get; set; }
    public string? Summary { get; set; }
    public int? HttpStatusCode { get; set; }
    public bool Succeeded { get; set; } = true;
    public string? ClientIp { get; set; }
    public string? ChangesJson { get; set; }
    public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class NotificationMessage
{
    public long Id { get; set; }
    public string RecipientEmployeeId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string Category { get; set; } = "Governance";
    public bool IsRead { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
