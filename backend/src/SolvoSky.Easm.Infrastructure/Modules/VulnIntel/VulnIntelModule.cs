using Microsoft.Extensions.DependencyInjection;

using SolvoSky.Easm.Infrastructure.Modules.VulnIntel.AdminPortal;
using SolvoSky.Easm.Infrastructure.Modules.VulnIntel.Vulnerabilities;
using SolvoSky.Easm.Infrastructure.Scanning;

namespace SolvoSky.Easm.Infrastructure.Modules.VulnIntel;

/// <summary>
/// VulnIntel module (Worker only): Vulnerabilities, with its data sources – NIST NVD (optional key in the secret store),
/// the CISA catalogue of exploited vulnerabilities and FIRST EPSS. The software comes from InfraSight and SurfaceWatch.
/// Admin Portal reads known admin addresses of the live web sites (read-only, no login tried).
/// </summary>
internal static class VulnIntelModule
{
    public static IServiceCollection AddVulnIntelModule(this IServiceCollection services)
    {
        services.AddScannerHttpClient(NvdClient.HttpClientName, TimeSpan.FromSeconds(90));
        services.AddSingleton<NvdClient>();
        services.AddScannerHttpClient(ExploitData.HttpClientName, TimeSpan.FromSeconds(60));
        services.AddSingleton<ExploitData>();
        services.AddScoped<IModuleScanner, VulnerabilityScanner>();
        services.AddScoped<IModuleScanner, AdminPortalScanner>();
        return services;
    }
}