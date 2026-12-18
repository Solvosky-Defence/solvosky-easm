using Microsoft.Extensions.DependencyInjection;

using SolvoSky.Easm.Infrastructure.Modules.AssetScope.SubdomainMapper;
using SolvoSky.Easm.Infrastructure.Modules.AssetScope.SubdomainMapper.Discovery;
using SolvoSky.Easm.Infrastructure.Modules.AssetScope.WhoisWatchGuard;
using SolvoSky.Easm.Infrastructure.Modules.AssetScope.WhoisWatchGuard.Lookup;
using SolvoSky.Easm.Infrastructure.Scanning;

namespace SolvoSky.Easm.Infrastructure.Modules.AssetScope;

/// <summary>
/// AssetScope module (Worker only): Subdomain Mapper and WHOIS WatchGuard scanners with their data sources.
/// Everything AssetScope-specific is registered here; the shared engine only sees <see cref="IModuleScanner"/>.
/// </summary>
internal static class AssetScopeModule
{
    public static IServiceCollection AddAssetScopeModule(this IServiceCollection services)
    {
        // Subdomain Mapper: passive discovery sources (hints only; DNS proves every name).
        services.AddScannerHttpClient(CrtShSource.HttpClientName, TimeSpan.FromMinutes(3));
        services.AddScannerHttpClient(CertSpotterSource.HttpClientName, TimeSpan.FromMinutes(1));
        services.AddScannerHttpClient(TextSubdomainSource.HttpClientName, TimeSpan.FromSeconds(90));
        services.AddScoped<ISubdomainSource, CrtShSource>();
        services.AddScoped<ISubdomainSource, CertSpotterSource>();
        services.AddScoped<ISubdomainSource, HackerTargetSource>();
        services.AddScoped<ISubdomainSource, AlienVaultSource>();
        services.AddScoped<ISubdomainSource, WaybackSource>();
        services.AddScoped<ISubdomainSource, UrlscanSource>();
        services.AddScoped<ISubdomainSource, RapidDnsSource>();
        services.AddScoped<IModuleScanner, SubdomainMapperScanner>();

        // WHOIS WatchGuard: registry lookups (RDAP, port-43 fallback).
        services.AddScannerHttpClient(WhoisLookup.HttpClientName, TimeSpan.FromMinutes(1));
        services.AddSingleton<IWhoisLookup, WhoisLookup>();
        services.AddScoped<IModuleScanner, WhoisWatchGuardScanner>();
        return services;
    }
}