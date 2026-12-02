using System.Globalization;
using System.Security.Claims;
using System.Threading.RateLimiting;
using BSC.Infrastructure.Jobs;
using BSC.Infrastructure.Observability;
using BSC.Infrastructure.Platform;
using BSC.Infrastructure.Persistence;
using BSC.Infrastructure.Persistence;
using BSC.Infrastructure.Realtime;
using BSC.Web.Extensions;
using BSC.Web.Middleware;
using Hangfire;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((ctx, lc) => lc
    .ReadFrom.Configuration(ctx.Configuration)
    .WriteTo.Console());

builder.Services.AddBscCleanArchitecture(builder.Configuration);

// --- OpenTelemetry: distributed tracing + metrics (OTLP exporter when configured) ---
if (builder.Configuration.GetValue<bool>("OpenTelemetry:Enabled"))
{
    builder.Services.AddOpenTelemetry()
        .ConfigureResource(resource => resource.AddService(
            builder.Configuration["OpenTelemetry:ServiceName"] ?? "BSC.Enterprise"))
        .WithTracing(tracing => tracing
            .AddAspNetCoreInstrumentation()
            .AddSource("BSC.Enterprise")
            .AddOtlpExporter())
        .WithMetrics(metrics => metrics
            .AddAspNetCoreInstrumentation()
            .AddMeter(BscBusinessMetrics.MeterName)
            .AddOtlpExporter());
}

// --- Rate limiting: protects /api and JSON CRUD endpoints against abuse -------------
builder.Services.AddRateLimiter(opts =>
{
    opts.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    opts.AddPolicy("ApiWindow", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User?.Identity?.Name ?? context.Connection.RemoteIpAddress?.ToString() ?? "anonymous",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = builder.Configuration.GetValue<int>("RateLimiting:PermitLimit", 300),
            Window = TimeSpan.FromSeconds(builder.Configuration.GetValue<int>("RateLimiting:WindowSeconds", 60)),
            QueueLimit = 0
        }));
    opts.OnRejected = async (context, ct) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        await context.HttpContext.Response.WriteAsJsonAsync(
            new { error = "Too many requests. Please retry later." }, ct);
    };
});

// --- SSO: optional OpenID Connect with Just-In-Time user provisioning ---------------
if (builder.Configuration.GetSection("Sso:OpenIdConnect").GetChildren().Any(c => c["Authority"] is not null))
{
    var oidcSection = builder.Configuration.GetSection("Sso:OpenIdConnect");
    var jwtRoleClaim = oidcSection["RoleClaimType"] ?? "roles";
    builder.Services.AddAuthentication()
        .AddOpenIdConnect("OIDC", "Single Sign-On", options =>
        {
            options.Authority = oidcSection["Authority"];
            options.ClientId = oidcSection["ClientId"]!;
            options.ClientSecret = oidcSection["ClientSecret"];
            options.ResponseType = oidcSection["ResponseType"] ?? "code";
            options.UsePkce = oidcSection.GetValue<bool>("UsePkce", true);
            options.SaveTokens = false;
            options.SignInScheme = IdentityConstants.ExternalScheme;
            options.GetClaimsFromUserInfoEndpoint = true;
            options.MapInboundClaims = true;
            options.TokenValidationParameters.RoleClaimType = jwtRoleClaim;

            foreach (var scope in (oidcSection["Scopes"] ?? "openid profile email").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                options.Scope.Add(scope);

            // Just-In-Time provisioning: create/refresh the ApplicationUser (and link
            // the employee id) on first external sign-in. Role assignment from HR
            // position is applied by the HRIS sync; SSO users get the default role.
            options.Events.OnTokenValidated = async context =>
            {
                var userManager = context.HttpContext.RequestServices
                    .GetRequiredService<UserManager<ApplicationUser>>();
                var configuration = context.HttpContext.RequestServices
                    .GetRequiredService<IConfiguration>();

                var email = context.Principal?.FindFirstValue(ClaimTypes.Email)
                            ?? context.Principal?.FindFirstValue("preferred_username");
                if (string.IsNullOrWhiteSpace(email)) return;

                var user = await userManager.FindByEmailAsync(email);
                if (user is null)
                {
                    user = new ApplicationUser
                    {
                        UserName = email,
                        Email = email,
                        EmailConfirmed = true,
                        FullName = context.Principal?.FindFirstValue(ClaimTypes.Name) ?? email,
                        EmployeeId = context.Principal?.FindFirstValue("employeeId") ?? "00000000",
                        CostCenter = "CORP"
                    };
                    var create = await userManager.CreateAsync(user);
                    if (!create.Succeeded)
                    {
                        context.HandleResponse();
                        return;
                    }
                    if (configuration.GetValue<bool>("Sso:AutoAssignDefaultExternalRole", true))
                        await userManager.AddToRoleAsync(user, "Non_ManagementEmployee");
                }
                else if (string.IsNullOrWhiteSpace(user.FullName) &&
                         context.Principal?.FindFirstValue(ClaimTypes.Name) is { Length: > 0 } fullName)
                {
                    user.FullName = fullName;
                    await userManager.UpdateAsync(user);
                }
            };
        })
        .AddJwtBearer("Bearer", options =>
        {
            var oidc = builder.Configuration.GetSection("Sso:OpenIdConnect");
            options.Authority = oidc["Authority"];
            options.Audience = oidc["ApiAudience"];
            options.TokenValidationParameters.RoleClaimType = oidc["RoleClaimType"] ?? "roles";
            options.SaveToken = true;
        });
}

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<BscDbContext>();
    await db.Database.MigrateAsync();
}

if (app.Environment.IsDevelopment() || builder.Configuration.GetValue<bool>("SeedDatabaseOnStartup"))
{
    await BscDatabaseSeeder.SeedAsync(app.Services);
}

app.UseMiddleware<GlobalExceptionMiddleware>();
app.UseMiddleware<CorrelationIdMiddleware>();

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

app.UseRateLimiter();
app.UseMiddleware<TenantResolutionMiddleware>();
app.UseSession();
app.UseAuthentication();
app.UseAuthorization();

app.UseSerilogRequestLogging(opts =>
{
    opts.EnrichDiagnosticContext = (diag, http) =>
    {
        if (http.Items.TryGetValue(CorrelationIdMiddleware.HeaderName, out var cid))
            diag.Set("CorrelationId", cid);
        if (http.Items.TryGetValue("bsc:tenantId", out var tenant))
            diag.Set("TenantId", tenant);
        if (http.User.Identity?.IsAuthenticated == true)
            diag.Set("User", http.User.Identity.Name ?? "authenticated");
    };
});
app.UseSwagger();
app.UseSwaggerUI();

app.UseHangfireDashboard("/hangfire", new DashboardOptions
{
    Authorization = [new BSC.Infrastructure.Security.BscHangfireDashboardAuthorizationFilter()]
});
RecurringJob.AddOrUpdate<BscGovernanceRecurringJobs>(
    "pip-4day-sla-monitor",
    j => j.CheckPipFourDaySlaBreachesAsync(),
    Cron.Hourly);
RecurringJob.AddOrUpdate<BscGovernanceRecurringJobs>(
    "scheduled-bsc-reports",
    j => j.ExecuteScheduledReportsAsync(),
    Cron.Daily(7));

// Enterprise enhancement recurring jobs
RecurringJob.AddOrUpdate<EnterpriseGovernanceJobs>(
    "approval-sla-escalation",
    j => j.EscalateOverdueApprovalsAsync(),
    builder.Configuration["Jobs:ApprovalSlaCron"] ?? "*/15 * * * *");
RecurringJob.AddOrUpdate<EnterpriseGovernanceJobs>(
    "document-retention-sweep",
    j => j.RunDocumentRetentionSweepAsync(),
    builder.Configuration["Jobs:RetentionCron"] ?? Cron.Daily(2));
RecurringJob.AddOrUpdate<EnterpriseGovernanceJobs>(
    "kpi-target-reminders",
    j => j.SendKpiTargetSubmissionRemindersAsync(),
    builder.Configuration["Jobs:KpiReminderCron"] ?? "0 8 * * *");
RecurringJob.AddOrUpdate<EnterpriseGovernanceJobs>(
    "evaluation-reminders",
    j => j.SendEvaluationRemindersAsync(),
    builder.Configuration["Jobs:EvaluationReminderCron"] ?? "0 8 * * 1");
RecurringJob.AddOrUpdate<OutboxSweeperJob>(
    "outbox-sweeper",
    j => j.RunAsync(),
    builder.Configuration["Jobs:OutboxCron"] ?? "*/5 * * * *");

app.MapHealthChecks("/health");
app.MapHealthChecks("/health/ready", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready"),
    ResponseWriter = async (context, report) =>
    {
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(new
        {
            status = report.Status.ToString(),
            checks = report.Entries.Select(e => new { e.Key, status = e.Value.Status.ToString(), e.Value.Description }),
            totalDurationMs = report.TotalDuration.TotalMilliseconds
        });
    }
});
app.MapHub<BscRealtimeHub>("/hubs/bsc-realtime");

app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}");

app.MapControllerRoute(
    name: "default",
    pattern: "{area=BSC}/{controller=Dashboard}/{action=Index}/{id?}");

app.Run();
