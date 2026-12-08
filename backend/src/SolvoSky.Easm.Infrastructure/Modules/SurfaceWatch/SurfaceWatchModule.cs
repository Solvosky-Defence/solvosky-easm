using Microsoft.Extensions.DependencyInjection;

using SolvoSky.Easm.Infrastructure.Modules.SurfaceWatch.CertPulse;
using SolvoSky.Easm.Infrastructure.Modules.SurfaceWatch.HeaderHealth;
using SolvoSky.Easm.Infrastructure.Modules.SurfaceWatch.OpenPorts;
using SolvoSky.Easm.Infrastructure.Modules.SurfaceWatch.SubdomainTakeover;
using SolvoSky.Easm.Infrastructure.Modules.SurfaceWatch.Waflyzer;
using SolvoSky.Easm.Infrastructure.Scanning;

namespace SolvoSky.Easm.Infrastructure.Modules.SurfaceWatch;

/// <summary>
/// SurfaceWatch module (Worker only): Header Health, CertPulse, Open Ports, Subdomain Takeover and WAFlyzer, run in
/// this order (WAFlyzer last: its test request may make a firewall block the scanner for a while). All talk only to
/// the customer's own verified hosts (pinned public addresses; Open Ports skips CDN edge addresses) and the two DNS
/// resolvers; no third-party data source is used.
/// </summary>
internal static class SurfaceWatchModule
{
    public static IServiceCollection AddSurfaceWatchModule(this IServiceCollection services)
    {
        services.AddScoped<IModuleScanner, HeaderHealthScanner>();
        services.AddScoped<IModuleScanner, CertPulseScanner>();
        services.AddScoped<IModuleScanner, OpenPortsScanner>();
        services.AddScoped<IModuleScanner, SubdomainTakeoverScanner>();
        services.AddScoped<IModuleScanner, WaflyzerScanner>();
        return services;
    }
}