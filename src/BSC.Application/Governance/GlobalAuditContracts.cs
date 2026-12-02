using System.Text.Json;
using BSC.Domain.Governance;

namespace BSC.Application.Governance;

public sealed record UiAuditRecordRequest(
    string ActionType,
    string EntityName,
    string? EntityKey = null,
    string? Module = null,
    string? Summary = null,
    string? HttpMethod = null,
    string? RequestPath = null,
    int? HttpStatusCode = null,
    bool Succeeded = true,
    string? DetailsJson = null,
    string Source = "UI",
    string? ClientIp = null,
    string? ExplicitActorId = null,
    string? ExplicitUserName = null);

public sealed record AuditComplianceQuery(
    string? ActorId = null,
    string? ActionType = null,
    string? EntityName = null,
    string? Source = null,
    string? Search = null,
    DateTime? FromUtc = null,
    DateTime? ToUtc = null,
    bool? SucceededOnly = null,
    int Take = 250);

public interface IGlobalAuditLoggingService
{
    Task LogUiOperationAsync(UiAuditRecordRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<AuditLogEntry>> QueryComplianceLogsAsync(AuditComplianceQuery query, CancellationToken ct = default);
}

public static class GlobalAuditSanitizer
{
    private static readonly string[] SensitiveTokens =
    [
        "password",
        "passcode",
        "token",
        "secret",
        "apikey",
        "api_key",
        "__requestverificationtoken",
        "securitystamp",
        "concurrencystamp",
        "cookie",
        "authorization"
    ];

    public static bool IsSensitiveKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
            return false;

        var lowered = key.Trim().ToLowerInvariant();
        return SensitiveTokens.Any(t => lowered.Contains(t, StringComparison.Ordinal));
    }

    public static string? SanitizeObjectToJson(object? payload, int maxLength = 4000)
    {
        if (payload is null)
            return null;

        try
        {
            var rawJson = JsonSerializer.Serialize(payload);
            return SanitizeJsonString(rawJson, maxLength);
        }
        catch
        {
            return null;
        }
    }

    public static string? SanitizeJsonString(string? rawJson, int maxLength = 4000)
    {
        if (string.IsNullOrWhiteSpace(rawJson))
            return null;

        try
        {
            using var doc = JsonDocument.Parse(rawJson);
            var sanitized = RedactElement(doc.RootElement);
            var serialized = JsonSerializer.Serialize(sanitized);
            return serialized.Length <= maxLength ? serialized : serialized[..maxLength];
        }
        catch
        {
            var trimmed = rawJson.Trim();
            return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
        }
    }

    private static object? RedactElement(JsonElement element) =>
        element.ValueKind switch
        {
            JsonValueKind.Object => element.EnumerateObject()
                .ToDictionary(
                    p => p.Name,
                    p => IsSensitiveKey(p.Name) ? (object?)"[REDACTED]" : RedactElement(p.Value)),
            JsonValueKind.Array => element.EnumerateArray().Select(RedactElement).ToList(),
            JsonValueKind.String => element.GetString(),
            JsonValueKind.Number => element.TryGetDecimal(out var dec) ? dec : element.GetDouble(),
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => null
        };
}
