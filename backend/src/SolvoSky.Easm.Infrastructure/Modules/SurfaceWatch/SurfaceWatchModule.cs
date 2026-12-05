using Microsoft.Extensions.DependencyInjection;

using SolvoSky.Easm.Infrastructure.Modules.SurfaceWatch.CertPulse;
using SolvoSky.Easm.Infrastructure.Modules.SurfaceWatch.HeaderHealth;
using SolvoSky.Easm.Infrastructure.Modules.SurfaceWatch.OpenPorts;
using SolvoSky.Easm.Infrastructure.Scanning;

namespace SolvoSky.Easm.Infrastructure.Modules.SurfaceWatch;

/// <summary>
/// SurfaceWatch module (Worker only): Header Health, CertPulse and Open Ports. All talk only to the customer's own
/// verified hosts (pinned public addresses; Open Ports skips CDN edge addresses); no third-party data source is used.
/// </summary>
internal static class SurfaceWatchModule
{
    public static IServiceCollection AddSurfaceWatchModule(this IServiceCollection services)
    {
        services.AddScoped<IModuleScanner, HeaderHealthScanner>();
        services.AddScoped<IModuleScanner, CertPulseScanner>();
        services.AddScoped<IModuleScanner, OpenPortsScanner>();
        return services;
    }
}