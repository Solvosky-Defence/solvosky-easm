using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace SolvoSky.Easm.Infrastructure.Scanning;

/// <summary>Named HTTP clients for scanner data sources (core and modules register theirs the same way).</summary>
internal static class ScanHttpClients
{
    /// <summary>
    /// A client for a fixed, trusted data source: HTTPS on port 443 to public addresses only, no redirects, no
    /// cookies, no proxy (<see cref="OutboundSafety.CreatePublicHttpsHandler"/>), our scanner User-Agent.
    /// </summary>
    public static IServiceCollection AddScannerHttpClient(this IServiceCollection services, string name, TimeSpan timeout)
    {
        services.AddHttpClient(name, (serviceProvider, client) =>
            {
                client.Timeout = timeout;
                client.DefaultRequestHeaders.UserAgent.ParseAdd(serviceProvider.GetRequiredService<IOptions<ScanningOptions>>().Value.SafeUserAgent);
            })
            .ConfigurePrimaryHttpMessageHandler(OutboundSafety.CreatePublicHttpsHandler);
        return services;
    }
}
