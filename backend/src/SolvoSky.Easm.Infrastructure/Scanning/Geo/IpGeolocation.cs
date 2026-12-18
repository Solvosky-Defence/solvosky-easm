using System.Globalization;
using System.Net;
using System.Text.Json;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Application.Common.Validation;
using SolvoSky.Easm.Application.Findings;
using SolvoSky.Easm.Application.Modules.BrandGuard;
using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Persistence;

namespace SolvoSky.Easm.Infrastructure.Scanning.Geo;

/// <summary>Location of one public IP address, as answered by a geolocation service.</summary>
internal sealed record GeoLookup(
    bool Found,
    bool RateLimited,
    string? CountryCode = null,
    string? Country = null,
    string? Region = null,
    string? City = null,
    double? Latitude = null,
    double? Longitude = null,
    string? Asn = null,
    string? Network = null,
    string? Source = null)
{
    public static readonly GeoLookup NotFound = new(false, false);
    public static readonly GeoLookup Limited = new(false, true);
}

internal interface IIpGeolocator
{
    string Source { get; }

    Task<GeoLookup> LookupAsync(IPAddress address, CancellationToken cancellationToken);
}

/// <summary>One IP location service; several are tried in turn by <see cref="ChainedGeolocator"/>.</summary>
internal interface IGeoProvider : IIpGeolocator
{
}

/// <summary>
/// Tries the configured free services in order (ipinfo.io, freeipapi.com, ipapi.co). A service that rate-limits is
/// skipped for the rest of the run; one that has no answer for an address hands it to the next. Only the public IP
/// address is ever sent. One instance per run (scoped), so the "rate limited" memory resets each run.
/// </summary>
internal sealed class ChainedGeolocator(IEnumerable<IGeoProvider> providers) : IIpGeolocator
{
    private readonly IReadOnlyList<IGeoProvider> providers = providers.ToList();
    private readonly HashSet<string> limited = new(StringComparer.Ordinal);

    public string Source => "chain";

    public async Task<GeoLookup> LookupAsync(IPAddress address, CancellationToken cancellationToken)
    {
        foreach (var provider in providers)
        {
            if (limited.Contains(provider.Source))
            {
                continue;
            }

            var result = await provider.LookupAsync(address, cancellationToken).ConfigureAwait(false);
            if (result.RateLimited)
            {
                limited.Add(provider.Source);
                continue;
            }

            if (result.Found)
            {
                return result with { Source = provider.Source };
            }
        }

        return limited.Count >= providers.Count ? GeoLookup.Limited : GeoLookup.NotFound;
    }
}

/// <summary>ipinfo.io (HTTPS). Works without a token at a daily limit; an optional token (secret store) raises it.</summary>
internal sealed class IpInfoGeolocator(IHttpClientFactory httpClientFactory, IOptions<ScanningOptions> options) : IGeoProvider
{
    public string Source => "ipinfo.io";

    public async Task<GeoLookup> LookupAsync(IPAddress address, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(address);
        var token = options.Value.GeoIpinfoToken;
        var url = $"https://ipinfo.io/{Uri.EscapeDataString(address.ToString())}/json"
            + (string.IsNullOrWhiteSpace(token) ? string.Empty : "?token=" + Uri.EscapeDataString(token.Trim()));
        var body = await GeoHttp.GetAsync(httpClientFactory, url, cancellationToken).ConfigureAwait(false);
        return body.Limited ? GeoLookup.Limited : body.Json is null ? GeoLookup.NotFound : Parse(body.Json);
    }

    internal static GeoLookup Parse(byte[] json)
    {
        using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 8 });
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object || root.TryGetProperty("bogon", out _) || GeoHttp.Text(root, "error") is not null)
        {
            return GeoLookup.NotFound;
        }

        double? latitude = null, longitude = null;
        var loc = GeoHttp.Text(root, "loc")?.Split(',');
        if (loc is { Length: 2 }
            && double.TryParse(loc[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var lat)
            && double.TryParse(loc[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var lon))
        {
            latitude = lat;
            longitude = lon;
        }

        var code = GeoHttp.Text(root, "country");
        var org = GeoHttp.Text(root, "org"); // "AS16509 Amazon.com, Inc."
        string? asn = null;
        var network = org;
        if (org is not null && org.StartsWith("AS", StringComparison.Ordinal) && org.IndexOf(' ', StringComparison.Ordinal) is > 2 and var space)
        {
            asn = org[..space];
            network = org[(space + 1)..];
        }

        return new GeoLookup(true, false, code, GeoHttp.CountryName(code), GeoHttp.Text(root, "region"), GeoHttp.Text(root, "city"), latitude, longitude, asn, network);
    }
}

/// <summary>freeipapi.com (HTTPS, about 60 lookups a minute without a key).</summary>
internal sealed class FreeIpApiGeolocator(IHttpClientFactory httpClientFactory) : IGeoProvider
{
    public string Source => "freeipapi.com";

    public async Task<GeoLookup> LookupAsync(IPAddress address, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(address);
        var body = await GeoHttp.GetAsync(httpClientFactory, $"https://freeipapi.com/api/json/{Uri.EscapeDataString(address.ToString())}", cancellationToken).ConfigureAwait(false);
        return body.Limited ? GeoLookup.Limited : body.Json is null ? GeoLookup.NotFound : Parse(body.Json);
    }

    internal static GeoLookup Parse(byte[] json)
    {
        using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 8 });
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            return GeoLookup.NotFound;
        }

        var latitude = GeoHttp.Number(root, "latitude");
        var longitude = GeoHttp.Number(root, "longitude");
        if (latitude is null || longitude is null || (latitude == 0 && longitude == 0))
        {
            return GeoLookup.NotFound; // 0,0 = unknown in this service
        }

        return new GeoLookup(true, false, GeoHttp.Text(root, "countryCode"), GeoHttp.Text(root, "countryName"), GeoHttp.Text(root, "regionName"), GeoHttp.Text(root, "cityName"), latitude, longitude);
    }
}

/// <summary>Shared HTTP and JSON helpers of the location services (HTTPS via the public-address guard, 64 KB max).</summary>
internal static class GeoHttp
{
    public const string HttpClientName = "scanner-geo";
    private const int MaxResponseBytes = 64 * 1024;

    public static async Task<(byte[]? Json, bool Limited)> GetAsync(IHttpClientFactory factory, string url, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await factory.CreateClient(HttpClientName).GetAsync(url, cancellationToken).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                return (null, true);
            }

            if (response.StatusCode != HttpStatusCode.OK)
            {
                return (null, false);
            }

            return (await OutboundSafety.ReadLimitedAsync(response.Content, MaxResponseBytes, cancellationToken).ConfigureAwait(false), false);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return (null, false);
        }
    }

    public static string? Text(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    public static double? Number(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.Number when value.TryGetDouble(out var number) => number,
            JsonValueKind.String when double.TryParse(value.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) => parsed,
            _ => null,
        };
    }

    /// <summary>English country name for an ISO 3166 alpha-2 code; null when unknown.</summary>
    public static string? CountryName(string? code)
    {
        if (code is not { Length: 2 } || !code.All(char.IsAsciiLetter))
        {
            return null;
        }

        try
        {
            return new RegionInfo(code.ToUpperInvariant()).EnglishName;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}

/// <summary>
/// ipapi.co (HTTPS, JSON). Works without a key at a low daily limit (development); production should set
/// <see cref="ScanningOptions.GeoApiKey"/> (paid plan, secret store). Only the public IP address is sent – never a
/// host name, an organisation or any customer data.
/// </summary>
internal sealed class IpApiGeolocator(IHttpClientFactory httpClientFactory, IOptions<ScanningOptions> options) : IGeoProvider
{
    public const string HttpClientName = GeoHttp.HttpClientName;
    private const int MaxResponseBytes = 64 * 1024;

    public string Source => "ipapi.co";

    public async Task<GeoLookup> LookupAsync(IPAddress address, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(address);
        var key = options.Value.GeoApiKey;
        var url = $"https://ipapi.co/{Uri.EscapeDataString(address.ToString())}/json/"
            + (string.IsNullOrWhiteSpace(key) ? string.Empty : "?key=" + Uri.EscapeDataString(key.Trim()));

        try
        {
            using var response = await httpClientFactory.CreateClient(HttpClientName).GetAsync(url, cancellationToken).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                return GeoLookup.Limited;
            }

            if (response.StatusCode != HttpStatusCode.OK)
            {
                return GeoLookup.NotFound;
            }

            var body = await OutboundSafety.ReadLimitedAsync(response.Content, MaxResponseBytes, cancellationToken).ConfigureAwait(false);
            return body is null ? GeoLookup.NotFound : Parse(body);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or JsonException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return GeoLookup.NotFound;
        }
    }

    /// <summary>Reads the service's JSON answer (separated for unit tests).</summary>
    internal static GeoLookup Parse(byte[] json)
    {
        using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 8 });
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            return GeoLookup.NotFound;
        }

        if (root.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.True)
        {
            var reason = Text(root, "reason");
            return reason is not null && reason.Contains("rate", StringComparison.OrdinalIgnoreCase) ? GeoLookup.Limited : GeoLookup.NotFound;
        }

        return new GeoLookup(
            true,
            false,
            Text(root, "country_code"),
            Text(root, "country_name"),
            Text(root, "region"),
            Text(root, "city"),
            Number(root, "latitude"),
            Number(root, "longitude"),
            Text(root, "asn"),
            Text(root, "org"));
    }

    private static string? Text(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static double? Number(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.Number when value.TryGetDouble(out var number) => number,
            JsonValueKind.String when double.TryParse(value.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) => parsed,
            _ => null,
        };
    }
}

/// <summary>
/// Keeps results.ip_locations up to date for the public addresses of all live assets (Worker): new addresses first,
/// then entries older than 30 days; failed lookups are retried after a day. At most
/// <see cref="ScanningOptions.GeoLookupsPerRun"/> lookups per run, one per second; a rate limit ends the run.
/// </summary>
internal sealed partial class IpGeolocationRefresher(
    EasmDbContext db,
    IIpGeolocator geolocator,
    IClock clock,
    IOptions<ScanningOptions> options,
    ILogger<IpGeolocationRefresher> logger)
{
    private static readonly TimeSpan RefreshAfter = TimeSpan.FromDays(30);
    private static readonly TimeSpan RetryFailedAfter = TimeSpan.FromDays(1);

    public Task<int> RefreshAsync(CancellationToken cancellationToken) =>
        RefreshAsync(options.Value.SafeGeoLookupsPerRun, cancellationToken);

    /// <param name="maxLookups">Upper bound for this run (e.g. a few right after a scan).</param>
    public async Task<int> RefreshAsync(int maxLookups, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        if (!settings.GeoLocation)
        {
            return 0;
        }

        var now = clock.UtcNow;
        var assets = await db.Assets.IgnoreQueryFilters().AsNoTracking()
            .Where(a => a.State != AssetState.Inactive && a.Addresses.Count > 0)
            .Select(a => new { Main = a.Kind == AssetKind.Domain || a.Value == a.RootDomain, a.Addresses })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        // Addresses of the monitored domains themselves (WHOIS WatchGuard "Location") are located first.
        var main = assets.Where(a => a.Main).SelectMany(a => a.Addresses).Select(Canonical).OfType<string>().ToHashSet(StringComparer.Ordinal);
        // Also the first address of each open Domain Impersonation look-alike (the Location flag), for rows scanned
        // before their country was looked up or past the scan's lookup cap.
        var lookalikeEvidence = await db.Findings.IgnoreQueryFilters().AsNoTracking()
            .Where(f => f.SubModuleCode == ScanModules.DomainImpersonation && f.Status == FindingStatus.Open && f.Evidence != null)
            .Select(f => f.Evidence)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var lookalikes = lookalikeEvidence
            .Select(e => Canonical(DomainImpersonationColumns.FirstAddress(EvidenceColumns.ColumnText(e, "ip"))));

        var addresses = assets.SelectMany(a => a.Addresses)
            .Select(Canonical)
            .Concat(lookalikes)
            .OfType<string>()
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (addresses.Count == 0)
        {
            return 0;
        }

        var known = new Dictionary<string, IpLocation>(StringComparer.Ordinal);
        foreach (var chunk in addresses.Chunk(5000))
        {
            foreach (var location in await db.IpLocations.Where(l => chunk.Contains(l.Ip)).ToListAsync(cancellationToken).ConfigureAwait(false))
            {
                known[location.Ip] = location;
            }
        }

        var due = addresses
            .Where(ip => !known.TryGetValue(ip, out var l) || l.LookedUpAt < now - (l.Failed ? RetryFailedAfter : RefreshAfter))
            .OrderByDescending(ip => main.Contains(ip)) // the domains' own addresses first
            .ThenBy(ip => known.ContainsKey(ip)) // then never-seen addresses
            .Take(Math.Clamp(maxLookups, 1, 1000))
            .ToList();

        var done = 0;
        using var pacer = new Pacer(1);
        foreach (var ip in due)
        {
            await pacer.WaitAsync(cancellationToken).ConfigureAwait(false);
            var result = await geolocator.LookupAsync(IPAddress.Parse(ip), cancellationToken).ConfigureAwait(false);
            if (result.RateLimited)
            {
                LogRateLimited(logger, geolocator.Source, done);
                break;
            }

            if (!known.TryGetValue(ip, out var location))
            {
                location = IpLocation.For(ip);
                db.IpLocations.Add(location);
                known[ip] = location;
            }

            if (result.Found)
            {
                location.Apply(result.Source ?? geolocator.Source, result.CountryCode, result.Country, result.Region, result.City, result.Latitude, result.Longitude, result.Asn, result.Network, clock.UtcNow);
            }
            else
            {
                location.MarkFailed(geolocator.Source, clock.UtcNow);
            }

            if (++done % 25 == 0)
            {
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        if (done > 0)
        {
            LogRefreshed(logger, done, due.Count);
        }

        return done;
    }

    /// <summary>Public addresses only, in canonical form; anything else is ignored.</summary>
    internal static string? Canonical(string? value) =>
        IPAddress.TryParse(value, out var address) && IpRanges.IsPublic(address) ? address.ToString() : null;

    [LoggerMessage(Level = LogLevel.Information, Message = "IP geolocation: {Done} of {Due} due addresses looked up")]
    private static partial void LogRefreshed(ILogger logger, int done, int due);

    [LoggerMessage(Level = LogLevel.Warning, Message = "IP geolocation: {Source} rate limit reached after {Done} lookups; continuing next run")]
    private static partial void LogRateLimited(ILogger logger, string source, int done);
}