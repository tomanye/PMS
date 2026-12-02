using BSC.Application.Common;
using BSC.Infrastructure.Security;
using FluentValidation;
using Serilog;

namespace BSC.Web.Middleware;

public sealed class GlobalExceptionMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (UnauthorizedAccessException uex)
        {
            if (BscAccessGuardAttribute.IsAjaxOrApiRequest(context.Request))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                await context.Response.WriteAsJsonAsync(new { error = uex.Message });
            }
            else
            {
                var returnUrl = Uri.EscapeDataString(context.Request.PathBase + context.Request.Path + context.Request.QueryString);
                context.Response.Redirect($"/Account/Account/Login?returnUrl={returnUrl}");
            }
        }
        catch (ForbiddenAccessException fex)
        {
            if (BscAccessGuardAttribute.IsAjaxOrApiRequest(context.Request))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                await context.Response.WriteAsJsonAsync(new
                {
                    error = fex.Message,
                    requiredPermission = fex.RequiredPermission
                });
            }
            else
            {
                context.Response.Redirect("/Account/Account/AccessDenied");
            }
        }
        catch (ValidationException vex)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            await context.Response.WriteAsJsonAsync(new
            {
                error = "Validation failed",
                details = vex.Errors.Select(e => new { e.PropertyName, e.ErrorMessage })
            });
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Unhandled exception on {Method} {Path}", context.Request.Method, context.Request.Path);
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            await context.Response.WriteAsJsonAsync(new { error = "An unexpected server error occurred." });
        }
    }
}
