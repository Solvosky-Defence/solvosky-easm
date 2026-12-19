using Microsoft.Extensions.DependencyInjection;

using SolvoSky.Easm.Infrastructure.Modules.VulnIntel.AdminPortal;
using SolvoSky.Easm.Infrastructure.Modules.VulnIntel.AppMisconfig;
using SolvoSky.Easm.Infrastructure.Modules.VulnIntel.Libraries;
using SolvoSky.Easm.Infrastructure.Modules.VulnIntel.Vulnerabilities;
using SolvoSky.Easm.Infrastructure.Scanning;

namespace SolvoSky.Easm.Infrastructure.Modules.VulnIntel;

/// <summary>
/// VulnIntel module (Worker only): Vulnerabilities, with its data sources – NIST NVD (optional key in the secret store),
/// the CISA catalogue of exploited vulnerabilities and FIRST EPSS. The software comes from InfraSight and SurfaceWatch.
/// Library Scanner reads the JavaScript libraries of the live web sites and checks them on OSV.dev (latest versions from
/// the npm registry). Admin Portal reads known admin addresses of the live web sites (read-only, no login tried).
/// App Misconfiguration checks the configuration of the live web sites (headers, cookies, CORS, exposed files …).
/// </summary>
internal static class VulnIntelModule
{
    public static IServiceCollection AddVulnIntelModule(this IServiceCollection services)
    {
        services.AddScannerHttpClient(NvdClient.HttpClientName, TimeSpan.FromSeconds(90));
        services.AddSingleton<NvdClient>();
        services.AddScannerHttpClient(ExploitData.HttpClientName, TimeSpan.FromSeconds(60));
        services.AddSingleton<ExploitData>();
        services.AddScannerHttpClient(OsvClient.HttpClientName, TimeSpan.FromSeconds(30));
        services.AddSingleton<OsvClient>();
        services.AddScannerHttpClient(NpmRegistry.HttpClientName, TimeSpan.FromSeconds(20));
        services.AddSingleton<NpmRegistry>();
        services.AddScoped<IModuleScanner, VulnerabilityScanner>();
        services.AddScoped<IModuleScanner, LibraryScanner>();
        services.AddScoped<IModuleScanner, AdminPortalScanner>();
        services.AddScoped<IModuleScanner, AppMisconfigScanner>();
        return services;
    }
}