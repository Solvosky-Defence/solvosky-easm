using Microsoft.Extensions.DependencyInjection;

using SolvoSky.Easm.Infrastructure.Modules.BrandGuard.DomainImpersonation;
using SolvoSky.Easm.Infrastructure.Scanning;

namespace SolvoSky.Easm.Infrastructure.Modules.BrandGuard;

/// <summary>
/// Brand Defense module (Worker only): Domain Impersonation. It reuses the scanner's DNS-over-HTTPS client, the RDAP
/// lookup of WHOIS Discovery (Asset Radar) and the phishunt.io list of Domain Reputation (Threat Reputation), which
/// those modules register. Its own sources (no key): crt.sh certificate search for the brand and the WhoisDS newly
/// registered domains lists (downloaded, kept in memory).
/// </summary>
internal static class BrandGuardModule
{
    public static IServiceCollection AddBrandGuardModule(this IServiceCollection services)
    {
        services.AddScannerHttpClient(CertificateLogSearch.HttpClientName, TimeSpan.FromMinutes(2));
        services.AddScannerHttpClient(NewDomainFeed.HttpClientName, TimeSpan.FromSeconds(60));
        services.AddSingleton<CertificateLogSearch>();
        services.AddSingleton<NewDomainFeed>();
        services.AddScoped<IModuleScanner, DomainImpersonationScanner>();
        return services;
    }
}
