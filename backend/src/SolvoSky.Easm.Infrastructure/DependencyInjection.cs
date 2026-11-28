using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SolvoSky.Easm.Application.Common.Caching;
using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Infrastructure.Caching;
using SolvoSky.Easm.Infrastructure.Time;

namespace SolvoSky.Easm.Infrastructure;

public static class DependencyInjection
{
    /// <summary>
    /// Registers Infrastructure services. Database (EF Core + PostgreSQL) is added in task A14.
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration, string environmentName)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentException.ThrowIfNullOrWhiteSpace(environmentName);

        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<IClock, SystemClock>();

        AddCaching(services, configuration, environmentName);

        return services;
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
