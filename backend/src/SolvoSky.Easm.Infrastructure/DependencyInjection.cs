using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SolvoSky.Easm.Application.Catalog;
using SolvoSky.Easm.Application.Common.Caching;
using SolvoSky.Easm.Application.Common.Security;
using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Infrastructure.Caching;
using SolvoSky.Easm.Infrastructure.Catalog;
using SolvoSky.Easm.Infrastructure.Persistence;
using SolvoSky.Easm.Infrastructure.Security;
using SolvoSky.Easm.Infrastructure.Time;

namespace SolvoSky.Easm.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Registers Infrastructure services: database, cache, clock and readers.</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration, string environmentName)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentException.ThrowIfNullOrWhiteSpace(environmentName);

        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<IClock, SystemClock>();

        // Replaced by the API's token-based implementations in Phase B (register those before AddInfrastructure).
        services.TryAddScoped<ICurrentUser, AnonymousCurrentUser>();
        services.TryAddScoped<ICurrentOrganization, NoCurrentOrganization>();

        AddDatabase(services);
        AddCaching(services, configuration, environmentName);

        services.AddScoped<IModuleRegistryReader, ModuleRegistryReader>();

        return services;
    }

    private static void AddDatabase(IServiceCollection services)
    {
        services.AddScoped<AuditingInterceptor>();

        services.AddDbContext<EasmDbContext>((serviceProvider, options) =>
        {
            // Runtime connection uses the least-privilege role easm_app (DML only). Migrations run separately
            // as easm_owner – never from the running application (docs/foundation/12).
            var connectionString = serviceProvider.GetRequiredService<IConfiguration>().GetConnectionString("Postgres") ?? string.Empty;

            options
                .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", "public"))
                .AddInterceptors(serviceProvider.GetRequiredService<AuditingInterceptor>());

            // Never enable sensitive data logging: it would write parameter values (personal data) to logs.
        });
    }

    private static void AddCaching(IServiceCollection services, IConfiguration configuration, string environmentName)
    {
        services.AddHybridCache(options =>
        {
            options.MaximumPayloadBytes = 1024 * 1024; // 1 MB – large results are not cached.
            options.MaximumKeyLength = 512;
            options.DefaultEntryOptions = new HybridCacheEntryOptions
            {
                Expiration = TimeSpan.FromMinutes(5),
                LocalCacheExpiration = TimeSpan.FromMinutes(1),
            };
        });

        // L2 (shared) cache. Without Redis the app runs with the in-process L1 cache only (Development);
        // Staging/Production require Redis (validated by the API at startup).
        var redis = configuration.GetConnectionString("Redis");
        if (!string.IsNullOrWhiteSpace(redis))
        {
            services.AddStackExchangeRedisCache(options => options.Configuration = redis);
        }

        services.AddSingleton(new CacheKeyPrefix(CacheKeyPrefix.FromEnvironment(environmentName)));
        services.AddSingleton<IAppCache, HybridAppCache>();
    }
}
