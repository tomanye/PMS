using System.Text.Json;
using BSC.Application.Abstractions;
using BSC.Application.Governance;
using BSC.Shared;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;

namespace BSC.Web.Filters;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class AuditComplianceActionAttribute(
    string actionType,
    string? entityName = null,
    string? module = null) : Attribute
{
    public string ActionType { get; } = actionType;
    public string? EntityName { get; } = entityName;
    public string? Module { get; } = module;
}

public sealed class GlobalUiAuditActionFilter(
    IGlobalAuditLoggingService auditService,
    ICurrentUserContext currentUser) : IAsyncActionFilter
{
    private static readonly HashSet<string> MutationMethods = new(StringComparer.OrdinalIgnoreCase)
    {
        HttpMethods.Post,
        HttpMethods.Put,
        HttpMethods.Patch,
        HttpMethods.Delete
    };

    private static readonly HashSet<string> AllowedUiActionHints = new(StringComparer.OrdinalIgnoreCase)
    {
        "Create", "Read", "Update", "Delete", "Approve", "Reject",
        "Archive", "Restore", "Export", "Print", "Assign", "Import",
        "SignIn", "SignOut"
    };

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var descriptor = context.ActionDescriptor as ControllerActionDescriptor;
        var method = context.HttpContext.Request.Method;
        var attr = descriptor?.MethodInfo
            .GetCustomAttributes(typeof(AuditComplianceActionAttribute), true)
            .OfType<AuditComplianceActionAttribute>()
            .FirstOrDefault()
            ?? descriptor?.ControllerTypeInfo
                .GetCustomAttributes(typeof(AuditComplianceActionAttribute), true)
                .OfType<AuditComplianceActionAttribute>()
                .FirstOrDefault();

        var isClientAuditBeacon = descriptor is not null
            && string.Equals(descriptor.ControllerName, "Audit", StringComparison.OrdinalIgnoreCase)
            && string.Equals(descriptor.ActionName, "RecordClientActionJson", StringComparison.OrdinalIgnoreCase);

        if (isClientAuditBeacon)
        {
            await next();
            return;
        }

        var isComplianceRead = attr is not null || IsExportOrPrintAction(descriptor?.ActionName);
        var shouldAudit = MutationMethods.Contains(method) || isComplianceRead;

        if (!shouldAudit)
        {
            await next();
            return;
        }

        var argsSnapshot = CaptureSafeArguments(context.ActionArguments);
        var executed = await next();

        var statusCode = ResolveStatusCode(executed, context.HttpContext.Response.StatusCode);
        var succeeded = ResolveSucceeded(executed, statusCode);

        var controllerName = descriptor?.ControllerName ?? "Unknown";
        var actionName = descriptor?.ActionName ?? "Unknown";
        var areaName = context.RouteData.Values.TryGetValue("area", out var areaVal) ? areaVal?.ToString() : null;
        var uiActionHeader = context.HttpContext.Request.Headers["X-Bsc-Ui-Action"].FirstOrDefault();
        var uiEntityHeader = context.HttpContext.Request.Headers["X-Bsc-Ui-Entity"].FirstOrDefault();
        var uiTrigger = context.HttpContext.Request.Headers["X-Bsc-Ui-Trigger"].FirstOrDefault();

        var resolvedAction = attr?.ActionType
            ?? (AllowedUiActionHints.Contains(uiActionHeader ?? string.Empty) ? uiActionHeader : null)
            ?? InferCrudAction(method, actionName);

        var resolvedEntity = attr?.EntityName
            ?? (!string.IsNullOrWhiteSpace(uiEntityHeader) ? SanitizeShortLabel(uiEntityHeader, 120) : null)
            ?? NormalizeEntityName(controllerName, actionName);

        var resolvedModule = attr?.Module
            ?? (!string.IsNullOrWhiteSpace(areaName) ? $"{areaName}/{controllerName}" : controllerName);

        var entityKey = ResolveEntityKey(context, executed) ?? "-";
        var requestPath = (context.HttpContext.Request.PathBase + context.HttpContext.Request.Path).Value ?? string.Empty;
        var isUiSource = !string.IsNullOrWhiteSpace(uiTrigger)
            || !requestPath.StartsWith("/api/", StringComparison.OrdinalIgnoreCase);

        var explicitActorId = !currentUser.IsAuthenticated
            ? context.HttpContext.Session.GetString("bsc:employeeId")
            : null;
        var explicitUserName = !currentUser.IsAuthenticated
            ? ExtractLoginEmail(context.ActionArguments)
            : null;

        var summary = $"{resolvedAction} {resolvedEntity}" +
            (entityKey != "-" ? $" (#{entityKey})" : string.Empty) +
            $" via {method} {requestPath}" +
            (succeeded ? string.Empty : $" [Failed HTTP {statusCode}]");

        var detailsObj = new
        {
            controller = controllerName,
            action = actionName,
            uiRoute = SanitizeShortLabel(context.HttpContext.Request.Headers["X-Bsc-Ui-Route"].FirstOrDefault(), 200),
            arguments = argsSnapshot,
            error = executed.Exception?.Message ?? ExtractFailureReason(executed.Result)
        };

        await auditService.LogUiOperationAsync(
            new UiAuditRecordRequest(
                ActionType: resolvedAction,
                EntityName: resolvedEntity,
                EntityKey: entityKey,
                Module: resolvedModule,
                Summary: summary,
                HttpMethod: method,
                RequestPath: requestPath,
                HttpStatusCode: statusCode,
                Succeeded: succeeded,
                DetailsJson: GlobalAuditSanitizer.SanitizeObjectToJson(detailsObj),
                Source: isUiSource ? "UI" : "API",
                ClientIp: context.HttpContext.Connection.RemoteIpAddress?.ToString(),
                ExplicitActorId: explicitActorId,
                ExplicitUserName: explicitUserName),
            CancellationToken.None);
    }

    private static bool IsExportOrPrintAction(string? actionName)
    {
        if (string.IsNullOrWhiteSpace(actionName))
            return false;
        return actionName.Contains("Export", StringComparison.OrdinalIgnoreCase)
            || actionName.Contains("DownloadReport", StringComparison.OrdinalIgnoreCase)
            || actionName.Contains("Print", StringComparison.OrdinalIgnoreCase);
    }

    private static string InferCrudAction(string method, string actionName)
    {
        if (actionName.Equals("Login", StringComparison.OrdinalIgnoreCase)) return "SignIn";
        if (actionName.Equals("Logout", StringComparison.OrdinalIgnoreCase)) return "SignOut";
        if (actionName.Contains("Approve", StringComparison.OrdinalIgnoreCase)) return "Approve";
        if (actionName.Contains("Reject", StringComparison.OrdinalIgnoreCase)) return "Reject";
        if (actionName.Contains("Review", StringComparison.OrdinalIgnoreCase)) return "Review";
        if (actionName.Contains("Archive", StringComparison.OrdinalIgnoreCase)) return "Archive";
        if (actionName.Contains("Restore", StringComparison.OrdinalIgnoreCase)) return "Restore";
        if (actionName.Contains("Export", StringComparison.OrdinalIgnoreCase) || actionName.Contains("Download", StringComparison.OrdinalIgnoreCase)) return "Export";
        if (actionName.Contains("Print", StringComparison.OrdinalIgnoreCase)) return "Print";
        if (actionName.Contains("Import", StringComparison.OrdinalIgnoreCase)) return "Import";
        if (actionName.Contains("Delete", StringComparison.OrdinalIgnoreCase) || actionName.Contains("Remove", StringComparison.OrdinalIgnoreCase) || method.Equals(HttpMethods.Delete, StringComparison.OrdinalIgnoreCase)) return "Delete";
        if (actionName.Contains("Create", StringComparison.OrdinalIgnoreCase) || actionName.Contains("Add", StringComparison.OrdinalIgnoreCase) || actionName.Contains("Submit", StringComparison.OrdinalIgnoreCase) || actionName.Contains("Record", StringComparison.OrdinalIgnoreCase) || actionName.Contains("Grant", StringComparison.OrdinalIgnoreCase) || actionName.Contains("Provision", StringComparison.OrdinalIgnoreCase)) return "Create";
        if (actionName.Contains("Update", StringComparison.OrdinalIgnoreCase) || actionName.Contains("Edit", StringComparison.OrdinalIgnoreCase) || actionName.Contains("Save", StringComparison.OrdinalIgnoreCase) || actionName.Contains("Set", StringComparison.OrdinalIgnoreCase) || actionName.Contains("Reset", StringComparison.OrdinalIgnoreCase) || actionName.Contains("Attach", StringComparison.OrdinalIgnoreCase) || actionName.Contains("Assign", StringComparison.OrdinalIgnoreCase) || method.Equals(HttpMethods.Put, StringComparison.OrdinalIgnoreCase) || method.Equals(HttpMethods.Patch, StringComparison.OrdinalIgnoreCase)) return "Update";
        return method.Equals(HttpMethods.Get, StringComparison.OrdinalIgnoreCase) ? "Read" : "Update";
    }

    private static string NormalizeEntityName(string controllerName, string actionName)
    {
        if (actionName.Contains("Holiday", StringComparison.OrdinalIgnoreCase)) return "EthiopianHoliday";
        if (actionName.Contains("OrgUnit", StringComparison.OrdinalIgnoreCase)) return "OrgUnit";
        if (actionName.Contains("Employee", StringComparison.OrdinalIgnoreCase)) return "Employee";
        if (actionName.Contains("PerspectiveWeight", StringComparison.OrdinalIgnoreCase)) return "PerspectiveWeight";
        if (actionName.Contains("Period", StringComparison.OrdinalIgnoreCase)) return "ReportingPeriod";
        if (actionName.Contains("Band", StringComparison.OrdinalIgnoreCase)) return "RatingScaleBand";
        if (actionName.Contains("Role", StringComparison.OrdinalIgnoreCase)) return "RbacRole";
        if (actionName.Contains("UserAccess", StringComparison.OrdinalIgnoreCase)) return "UserAccess";
        return controllerName;
    }

    private static Dictionary<string, object?> CaptureSafeArguments(IDictionary<string, object?> args)
    {
        var result = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        foreach (var kvp in args)
        {
            if (kvp.Key is "ct" or "cancellationToken" || kvp.Value is CancellationToken or IFormFile or IFormFileCollection)
                continue;

            result[kvp.Key] = GlobalAuditSanitizer.IsSensitiveKey(kvp.Key)
                ? "[REDACTED]"
                : kvp.Value;
        }
        return result;
    }

    private static string? ExtractLoginEmail(IDictionary<string, object?> args)
    {
        foreach (var val in args.Values)
        {
            if (val is null) continue;
            var prop = val.GetType().GetProperty("Email");
            if (prop?.GetValue(val) is string email && !string.IsNullOrWhiteSpace(email))
                return email.Trim().ToLowerInvariant();
        }
        return null;
    }

    private static string? ResolveEntityKey(ActionExecutingContext context, ActionExecutedContext executed)
    {
        if (executed.Result is ObjectResult { Value: not null } objRes)
        {
            var idVal = objRes.Value.GetType().GetProperty("id")?.GetValue(objRes.Value)
                ?? objRes.Value.GetType().GetProperty("Id")?.GetValue(objRes.Value);
            if (idVal is not null && !string.IsNullOrWhiteSpace(idVal.ToString()))
                return idVal.ToString();
        }

        string[] keyCandidates = ["id", "Id", "recordId", "RecordId", "employeeId", "EmployeeId", "kpiId", "KpiId", "strategyMapId", "StrategyMapId", "holidayId", "HolidayId", "roleId", "RoleId", "userId", "UserId"];
        foreach (var key in keyCandidates)
        {
            if (context.RouteData.Values.TryGetValue(key, out var rVal) && rVal is not null)
                return rVal.ToString();
            if (context.HttpContext.Request.Query.TryGetValue(key, out var qVal) && !string.IsNullOrWhiteSpace(qVal))
                return qVal.ToString();
            if (context.ActionArguments.TryGetValue(key, out var aVal) && aVal is not null)
                return aVal.ToString();
        }

        foreach (var arg in context.ActionArguments.Values)
        {
            if (arg is null) continue;
            var t = arg.GetType();
            if (t.IsPrimitive || arg is string || arg is decimal) continue;
            foreach (var key in keyCandidates)
            {
                var p = t.GetProperty(key);
                var val = p?.GetValue(arg);
                if (val is not null && !string.IsNullOrWhiteSpace(val.ToString()) && val.ToString() != "0")
                    return val.ToString();
            }
        }

        return null;
    }

    private static int ResolveStatusCode(ActionExecutedContext executed, int responseStatusCode)
    {
        if (executed.Exception is not null && !executed.ExceptionHandled)
            return StatusCodes.Status500InternalServerError;
        if (executed.Result is IStatusCodeActionResult statusResult && statusResult.StatusCode.HasValue)
            return statusResult.StatusCode.Value;
        if (executed.Result is ForbidResult)
            return StatusCodes.Status403Forbidden;
        if (executed.Result is UnauthorizedResult)
            return StatusCodes.Status401Unauthorized;
        return responseStatusCode > 0 ? responseStatusCode : StatusCodes.Status200OK;
    }

    private static bool ResolveSucceeded(ActionExecutedContext executed, int statusCode)
    {
        if (executed.Exception is not null && !executed.ExceptionHandled)
            return false;
        if (statusCode >= 400)
            return false;
        if (executed.Result is ObjectResult { Value: not null } objRes)
        {
            var okProp = objRes.Value.GetType().GetProperty("ok") ?? objRes.Value.GetType().GetProperty("isSuccess");
            if (okProp?.GetValue(objRes.Value) is bool b && !b)
                return false;
        }
        return true;
    }

    private static string? ExtractFailureReason(IActionResult? result)
    {
        if (result is ObjectResult { Value: not null } objRes)
        {
            var errProp = objRes.Value.GetType().GetProperty("error") ?? objRes.Value.GetType().GetProperty("Error");
            return errProp?.GetValue(objRes.Value)?.ToString();
        }
        return null;
    }

    private static string? SanitizeShortLabel(string? value, int maxLen)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var clean = new string(value.Trim().Where(ch => !char.IsControl(ch)).ToArray());
        return clean.Length <= maxLen ? clean : clean[..maxLen];
    }
}
