using Microsoft.Extensions.DependencyInjection;

using SolvoSky.Easm.Infrastructure.Modules.RepuTrac.DomainReputation;
using SolvoSky.Easm.Infrastructure.Modules.RepuTrac.IpReputation;
using SolvoSky.Easm.Infrastructure.Scanning;

namespace SolvoSky.Easm.Infrastructure.Modules.RepuTrac;

/// <summary>
/// RepuTrac module (Worker only): IP Reputation with its data sources – AbuseIPDB (key in the secret store), DNS
/// blocklists over the scanner's DNS-over-HTTPS client and the abuse.ch Feodo Tracker list – and Domain Reputation
/// (domain blocklists, abuse.ch URLhaus, the phishunt.io phishing list, plus what CertPulse, WHOIS WatchGuard and
/// Email Spoofing already found).
/// </summary>
internal static class RepuTracModule
{
    public static IServiceCollection AddRepuTracModule(this IServiceCollection services)
    {
        services.AddScannerHttpClient(AbuseIpDbClient.HttpClientName, TimeSpan.FromSeconds(20));
        services.AddScoped<AbuseIpDbClient>();
        services.AddScannerHttpClient(FeodoTrackerList.HttpClientName, TimeSpan.FromSeconds(60));
        services.AddSingleton<FeodoTrackerList>();
        services.AddScannerHttpClient(UrlhausClient.HttpClientName, TimeSpan.FromSeconds(20));
        services.AddScoped<UrlhausClient>();
        services.AddScannerHttpClient(PhishingDomainList.HttpClientName, TimeSpan.FromSeconds(60));
        services.AddSingleton<PhishingDomainList>();
        services.AddScoped<IModuleScanner, IpReputationScanner>();
        services.AddScoped<IModuleScanner, DomainReputationScanner>();
        return services;
    }
}