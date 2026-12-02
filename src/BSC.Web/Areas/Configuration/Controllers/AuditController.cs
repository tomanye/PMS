using System.Text;
using BSC.Application.Abstractions;
using BSC.Application.Governance;
using BSC.Infrastructure.Security;
using BSC.Shared;
using BSC.Web.Filters;
using BSC.Web.Localization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BSC.Web.Areas.Configuration.Controllers;

public sealed record ClientAuditBeaconInput(
    string ActionType,
    string EntityName,
    string? EntityKey = null,
    string? Module = null,
    string? Summary = null);

[Area("Configuration")]
[BscAccessGuard]
public sealed class AuditController(
    IGlobalAuditLoggingService auditService,
    IBscUiLocalizer localizer) : Controller
{
    private static readonly HashSet<string> AllowedClientActions = new(StringComparer.OrdinalIgnoreCase)
    {
        "Export", "Print", "View", "Create", "Update", "Delete", "Approve", "Reject"
    };

    [HttpGet]
    [BscPermission(BscPermissions.SettingsRead, BscPermissions.RbacRead)]
    public IActionResult Index() => View();

    [HttpGet]
    [BscPermission(BscPermissions.SettingsRead, BscPermissions.RbacRead)]
    public async Task<IActionResult> ListJson(
        string? actorId = null,
        string? actionType = null,
        string? entityName = null,
        string? source = null,
        string? search = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        bool? succeededOnly = null,
        int take = 250,
        CancellationToken ct = default)
    {
        var query = new AuditComplianceQuery(
            ActorId: actorId,
            ActionType: actionType,
            EntityName: entityName,
            Source: source,
            Search: search,
            FromUtc: fromDate?.ToUniversalTime(),
            ToUtc: toDate?.Date.AddDays(1).AddTicks(-1).ToUniversalTime(),
            SucceededOnly: succeededOnly,
            Take: take);

        var logs = await auditService.QueryComplianceLogsAsync(query, ct);
        var items = logs.Select(a => new
        {
            a.Id,
            a.ActorId,
            a.UserName,
            a.ActionType,
            a.EntityName,
            a.EntityKey,
            a.Source,
            a.Module,
            a.Summary,
            a.HttpMethod,
            a.RequestPath,
            a.HttpStatusCode,
            a.Succeeded,
            a.ClientIp,
            a.ChangesJson,
            OccurredAtUtc = a.OccurredAtUtc.ToString("yyyy-MM-ddTHH:mm:ssZ"),
            OccurredAtDisplay = localizer.FormatDate(DateOnly.FromDateTime(a.OccurredAtUtc)) + " " + a.OccurredAtUtc.ToString("HH:mm:ss") + " UTC"
        }).ToList();

        return Json(items);
    }

    [HttpGet]
    [BscPermission(BscPermissions.SettingsManageSettings, BscPermissions.AnalyticsExport)]
    [AuditComplianceAction("Export", "AuditLog", "Configuration/Audit")]
    public async Task<IActionResult> ExportCsv(
        string? actorId = null,
        string? actionType = null,
        string? entityName = null,
        string? source = null,
        string? search = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        CancellationToken ct = default)
    {
        var logs = await auditService.QueryComplianceLogsAsync(
            new AuditComplianceQuery(
                ActorId: actorId,
                ActionType: actionType,
                EntityName: entityName,
                Source: source,
                Search: search,
                FromUtc: fromDate?.ToUniversalTime(),
                ToUtc: toDate?.Date.AddDays(1).AddTicks(-1).ToUniversalTime(),
                Take: 1000),
            ct);

        var sb = new StringBuilder();
        sb.AppendLine("Id,OccurredAtUtc,ActorId,UserName,Source,Module,ActionType,EntityName,EntityKey,Summary,HttpMethod,RequestPath,HttpStatusCode,Succeeded,ClientIp");
        foreach (var l in logs)
        {
            sb.Append(l.Id).Append(',');
            sb.Append(CsvCell(l.OccurredAtUtc.ToString("O"))).Append(',');
            sb.Append(CsvCell(l.ActorId)).Append(',');
            sb.Append(CsvCell(l.UserName)).Append(',');
            sb.Append(CsvCell(l.Source)).Append(',');
            sb.Append(CsvCell(l.Module)).Append(',');
            sb.Append(CsvCell(l.ActionType)).Append(',');
            sb.Append(CsvCell(l.EntityName)).Append(',');
            sb.Append(CsvCell(l.EntityKey)).Append(',');
            sb.Append(CsvCell(l.Summary)).Append(',');
            sb.Append(CsvCell(l.HttpMethod)).Append(',');
            sb.Append(CsvCell(l.RequestPath)).Append(',');
            sb.Append(l.HttpStatusCode?.ToString() ?? string.Empty).Append(',');
            sb.Append(l.Succeeded ? "Success" : "Failed").Append(',');
            sb.AppendLine(CsvCell(l.ClientIp));
        }

        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
        return File(bytes, "text/csv; charset=utf-8", $"bsc-compliance-audit-{DateTime.UtcNow:yyyyMMddHHmmss}.csv");
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RecordClientActionJson([FromBody] ClientAuditBeaconInput? input, CancellationToken ct = default)
    {
        if (input is null || string.IsNullOrWhiteSpace(input.ActionType) || string.IsNullOrWhiteSpace(input.EntityName))
            return BadRequest(new { ok = false, error = "ActionType and EntityName are required." });

        var actionType = AllowedClientActions.Contains(input.ActionType.Trim())
            ? input.ActionType.Trim()
            : "ClientAction";

        await auditService.LogUiOperationAsync(
            new UiAuditRecordRequest(
                ActionType: actionType,
                EntityName: input.EntityName.Trim(),
                EntityKey: input.EntityKey,
                Module: input.Module ?? "UI",
                Summary: input.Summary ?? $"{actionType} {input.EntityName.Trim()} triggered in UI",
                HttpMethod: HttpMethods.Post,
                RequestPath: HttpContext.Request.Headers["X-Bsc-Ui-Route"].FirstOrDefault() ?? HttpContext.Request.Path.Value,
                HttpStatusCode: StatusCodes.Status200OK,
                Succeeded: true,
                DetailsJson: GlobalAuditSanitizer.SanitizeObjectToJson(new { clientTriggered = true, input.Summary }),
                Source: "UI",
                ClientIp: HttpContext.Connection.RemoteIpAddress?.ToString()),
            ct);

        return Ok(new { ok = true });
    }

    private static string CsvCell(string? raw)
    {
        if (string.IsNullOrEmpty(raw))
            return "\"\"";
        var s = raw.Replace("\r", " ").Replace("\n", " ");
        if (s[0] is '=' or '+' or '-' or '@')
            s = "'" + s;
        return "\"" + s.Replace("\"", "\"\"") + "\"";
    }
}
