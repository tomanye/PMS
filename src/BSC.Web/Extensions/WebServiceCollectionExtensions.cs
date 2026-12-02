using BSC.Application;
using BSC.Infrastructure;
using BSC.Web.Filters;

namespace BSC.Web.Extensions;

public static class WebServiceCollectionExtensions
{
    public static IServiceCollection AddBscCleanArchitecture(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<GlobalUiAuditActionFilter>();
        services.AddControllersWithViews(options =>
        {
            options.Filters.AddService<GlobalUiAuditActionFilter>();
        });
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new()
            {
                Title = "BSC Enterprise Clean Architecture API",
                Version = "v1",
                Description = "Clean Architecture Modular Monolith API migrated from OnePMS"
            });
        });
        services.AddSignalR();
        services.AddHealthChecks();
        services.AddDistributedMemoryCache();
        services.AddSession(opts =>
        {
            opts.IdleTimeout = TimeSpan.FromMinutes(60);
            opts.Cookie.Name = ".BSC.Enterprise.Session";
            opts.Cookie.HttpOnly = true;
            opts.Cookie.IsEssential = true;
            opts.Cookie.SameSite = SameSiteMode.Lax;
        });

        // Layer-specific DI extensions enforcing Clean Architecture dependency rules
        services.AddBscApplication();
        services.AddBscInfrastructure(configuration);
        services.AddScoped<BSC.Web.Localization.IBscUiLocalizer, BSC.Web.Localization.HttpBscUiLocalizer>();

                // Optional distributed cache (Redis) — enabled when a connection string is configured.
        var redisConnection = configuration["Cache:Redis:ConnectionString"];
        if (!string.IsNullOrWhiteSpace(redisConnection))
        {
            services.AddStackExchangeRedisCache(redisOpts =>
            {
                redisOpts.Configuration = redisConnection;
                redisOpts.InstanceName = configuration["Cache:Redis:InstanceName"] ?? "bsc:";
            });
        }

        return services;
    }
}
