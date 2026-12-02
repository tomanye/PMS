using BSC.Application.Abstractions;
using BSC.Application.Analytics;
using BSC.Application.Cascading;
using BSC.Application.Communications;
using BSC.Application.Configuration;
using BSC.Application.ContinuousReview;
using BSC.Application.Documents;
using BSC.Application.Engagement;
using BSC.Application.Experience;
using BSC.Application.Platform;
using BSC.Application.Delegation;
using BSC.Application.Eligibility;
using BSC.Application.Evaluation;
using BSC.Application.Governance;
using BSC.Application.Identity;
using BSC.Application.KPI;
using BSC.Application.Organization;
using BSC.Application.Pip;
using BSC.Application.Scorecard;
using BSC.Infrastructure.Analytics;
using BSC.Infrastructure.Import;
using BSC.Infrastructure.Jobs;
using BSC.Infrastructure.Observability;
using BSC.Infrastructure.Persistence;
using BSC.Infrastructure.Platform;
using BSC.Infrastructure.Realtime;
using BSC.Infrastructure.Security;
using Hangfire;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BSC.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddBscInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connStr = configuration.GetConnectionString("SqlServer")
            ?? configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:SqlServer or ConnectionStrings:DefaultConnection is required for SQL Server.");

        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUserContext, HttpCurrentUserContext>();
        services.AddScoped<ITenantContext, HttpTenantContext>();
        services.AddScoped<ITenantRepository, TenantRepository>();
        services.AddScoped<IOrgScopeAccessService, OrgScopeAccessService>();
        services.AddScoped<OutboxAwareAuditAndDomainEventsInterceptor>();
        services.AddScoped<AuditAndDomainEventsInterceptor>(); // retained for tooling; the outbox-aware interceptor is wired below

        services.AddDbContext<BscDbContext>((sp, opts) =>
        {
            opts.UseSqlServer(connStr, sql => sql.MigrationsAssembly(typeof(BscDbContext).Assembly.FullName));
            opts.AddInterceptors(sp.GetRequiredService<OutboxAwareAuditAndDomainEventsInterceptor>());
        });

        // --- Enterprise enhancement modules: repositories ------------------------
        services.AddScoped<IBranchRepository, BranchRepository>();
        services.AddScoped<IApprovalRepository, ApprovalRepository>();
        services.AddScoped<IDocumentControlRepository, DocumentControlRepository>();
        services.AddScoped<IEngagementRepository, EngagementRepository>();
        services.AddScoped<IEmployeeExperienceRepository, EmployeeExperienceRepository>();
        services.AddScoped<IPlatformRepository, PlatformRepository>();
        services.AddScoped<IAnalyticsRepository, AnalyticsRepository>();
        services.AddScoped<ICompetencyFrameworkRepository, CompetencyFrameworkRepository>();

        // --- Platform runtime services ------------------------------------------
        services.AddSingleton<ICacheProvider, HybridCacheProvider>();
        services.AddScoped<IFeatureFlagService, DatabaseFeatureFlagService>();
        services.AddScoped<IChannelDispatcher, SmtpSmsChannelDispatcher>();
        services.AddScoped<IOutboxProcessor, OutboxProcessor>();
        services.AddSingleton<BscBusinessMetrics>();
        services.AddScoped<IMetricsCollector, MetricsCollector>();
        services.AddScoped<EnterpriseGovernanceJobs>();
        services.AddScoped<OutboxSweeperJob>();
        services.AddScoped<BscGovernanceRecurringJobs>();

        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<BscDbContext>());
        services.AddScoped<IBscReadRepository, BscRepositories>();
        services.AddScoped<IBscWriteRepository, BscRepositories>();
        services.AddScoped<IStrategyMapAndObjectiveRepository, EnterpriseScorecardRepositories>();
        services.AddScoped<ICascadeLinkWriteRepository, EnterpriseScorecardRepositories>();
        services.AddScoped<IKpiCrudRepository, EnterpriseScorecardRepositories>();
        services.AddScoped<IInitiativeAndRiskRepository, EnterpriseScorecardRepositories>();
        services.AddScoped<IEnterpriseReportingRepository, EnterpriseScorecardRepositories>();
        services.AddScoped<IEnterprisePlanRepository, EnterprisePlanRepositories>();
        services.AddScoped<IDesignerWriteRepository, EnterprisePlanRepositories>();
        services.AddSingleton<IBscExcelPlanParser, OpenXmlBscPlanParser>();
        services.AddScoped<IOrganizationRepository, OrganizationRepository>();
        services.AddScoped<IDelegationRepository, DelegationRepository>();
        services.AddScoped<IEpdmsRepository, EpdmsRepository>();
        services.AddScoped<IEvaluationRepository, EvaluationAndPipRepository>();
        services.AddScoped<IBscEligibilityRepository, BscEligibilityRepository>();
        services.AddScoped<IPipRepository, EvaluationAndPipRepository>();
        services.AddScoped<IConfigurationRepository, ConfigurationAndCommsRepository>();
        services.AddScoped<IEnterpriseSettingsRepository, EnterpriseSettingsRepository>();
        services.AddScoped<ICommunicationsRepository, ConfigurationAndCommsRepository>();
        services.AddScoped<IGlobalAuditLoggingService, GlobalAuditLoggingService>();
        services.AddMemoryCache();
        services.AddScoped<IIdentityAccountService, IdentityAccountService>();
        services.AddScoped<IRbacManagementService, RbacManagementService>();
        services.AddSingleton<IAnalyticsExcelExporter, AnalyticsCsvAndWorkbookExporter>();
        services.AddSingleton<IReportExportEngine, EnterpriseReportExportEngine>();
        services.AddSingleton<IAiPerformanceAdvisor, GeminiAndStatisticalAiAdvisor>();

        services.AddIdentity<ApplicationUser, ApplicationRole>(opts =>
        {
            opts.Password.RequireDigit = true;
            opts.Password.RequiredLength = 10;
            opts.Password.RequireNonAlphanumeric = true;
            opts.Lockout.AllowedForNewUsers = true;
            opts.Lockout.MaxFailedAccessAttempts = 5;
            opts.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            opts.User.RequireUniqueEmail = true;
        })
        .AddEntityFrameworkStores<BscDbContext>()
        .AddClaimsPrincipalFactory<BscUserClaimsPrincipalFactory>()
        .AddDefaultTokenProviders();

        services.Configure<SecurityStampValidatorOptions>(opts =>
        {
            opts.ValidationInterval = TimeSpan.FromMinutes(2);
        });

        services.ConfigureApplicationCookie(opts =>
        {
            opts.LoginPath = "/Account/Account/Login";
            opts.LogoutPath = "/Account/Account/Logout";
            opts.AccessDeniedPath = "/Account/Account/AccessDenied";
            opts.ExpireTimeSpan = TimeSpan.FromMinutes(60);
            opts.SlidingExpiration = true;
            opts.Cookie.Name = ".BSC.Enterprise.Auth";
            opts.Cookie.HttpOnly = true;
            opts.Cookie.SameSite = SameSiteMode.Lax;
            opts.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
            opts.Events.OnRedirectToLogin = ctx =>
            {
                if (BscAccessGuardAttribute.IsAjaxOrApiRequest(ctx.Request))
                {
                    ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return ctx.Response.WriteAsJsonAsync(new { error = "Authentication required. Your session may have expired." });
                }
                ctx.Response.Redirect(ctx.RedirectUri);
                return Task.CompletedTask;
            };
            opts.Events.OnRedirectToAccessDenied = ctx =>
            {
                if (BscAccessGuardAttribute.IsAjaxOrApiRequest(ctx.Request))
                {
                    ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return ctx.Response.WriteAsJsonAsync(new { error = "Access denied. Missing required permission." });
                }
                ctx.Response.Redirect(ctx.RedirectUri);
                return Task.CompletedTask;
            };
        });

        services.AddSingleton<BscClaimsTransformation>();
        services.AddSingleton<IClaimsTransformation>(sp => sp.GetRequiredService<BscClaimsTransformation>());
        services.AddSingleton<IBscPermissionCacheInvalidator>(sp => sp.GetRequiredService<BscClaimsTransformation>());

        services.AddAuthorization(opts =>
        {
            opts.AddPolicy(BscPolicies.EnterpriseGovernance, p => p.RequireRole("SuperAdmin", "Corporate_HR", "Corporate_VP", "Director"));
            opts.AddPolicy(BscPolicies.BranchManagement, p => p.RequireRole("SuperAdmin", "Corporate_HR", "Branch_Manager", "Director"));
            opts.AddPolicy(BscPolicies.Confidential360, p => p.AddRequirements(new OrgScopeRequirement()));
        });
        services.AddSingleton<IAuthorizationPolicyProvider, BscPermissionPolicyProvider>();
        services.AddScoped<IAuthorizationHandler, BscPermissionAuthorizationHandler>();
        services.AddScoped<IAuthorizationHandler, OrgScopeAuthorizationHandler>();

        services.AddHangfire(cfg => cfg
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
            .UseSqlServerStorage(connStr));
        services.AddHangfireServer();

        services.AddScoped<IBackgroundJobScheduler, HangfireJobScheduler>();
        services.AddScoped<BscGovernanceRecurringJobs>();
        services.AddSingleton<IRealtimeNotificationPublisher, SignalRRealtimePublisher>();

        return services;
    }
}
