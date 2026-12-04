using Microsoft.Extensions.DependencyInjection;

using SolvoSky.Easm.Infrastructure.Modules.InfraSight.HistoricIp;
using SolvoSky.Easm.Infrastructure.Modules.InfraSight.TechStack;
using SolvoSky.Easm.Infrastructure.Scanning;

namespace SolvoSky.Easm.Infrastructure.Modules.InfraSight;

/// <summary>InfraSight module (Worker only): Tech Stack and Historic IP scanners with their data sources.</summary>
internal static class InfraSightModule
{
    public static IServiceCollection AddInfraSightModule(this IServiceCollection services)
    {
        // Tech Stack: release / end-of-life data (product names only), cached in memory.
        services.AddScannerHttpClient(EndOfLifeCatalog.HttpClientName, TimeSpan.FromSeconds(20));
        services.AddSingleton<EndOfLifeCatalog>();
        services.AddScoped<IModuleScanner, TechStackScanner>();

        // Historic IP: passive DNS (domain name only).
        services.AddScannerHttpClient(PassiveDnsClient.HttpClientName, TimeSpan.FromSeconds(60));
        services.AddScoped<PassiveDnsClient>();
        services.AddScoped<IModuleScanner, HistoricIpScanner>();
        return services;
    }
}
