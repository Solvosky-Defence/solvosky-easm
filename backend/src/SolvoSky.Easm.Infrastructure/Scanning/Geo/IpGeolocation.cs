using System.Globalization;
using System.Net;
using System.Text.Json;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Application.Common.Validation;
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
    string? Network = null)
{
    public static readonly GeoLookup NotFound = new(false, false);
    public static readonly GeoLookup Limited = new(false, true);
}

internal interface IIpGeolocator
{
    string Source { get; }

    Task<GeoLookup> LookupAsync(IPAddress address, CancellationToken cancellationToken);
}

/// <summary>
/// ipapi.co (HTTPS, JSON). Works without a key at a low daily limit (development); production should set
/// <see cref="ScanningOptions.GeoApiKey"/> (paid plan, secret store). Only the public IP address is sent – never a
/// host name, an organisation or any customer data.
/// </summary>
internal sealed class IpApiGeolocator(IHttpClientFactory httpClientFactory, IOptions<ScanningOptions> options) : IIpGeolocator
{
    public const string HttpClientName = "scanner-geo";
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

    public async Task<int> RefreshAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;
        if (!settings.GeoLocation)
        {
            return 0;
        }

        var now = clock.UtcNow;
        var addressLists = await db.Assets.IgnoreQueryFilters().AsNoTracking()
            .Where(a => a.State != AssetState.Inactive && a.Addresses.Count > 0)
            .Select(a => a.Addresses)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var addresses = addressLists.SelectMany(list => list)
            .Select(Canonical)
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
            .OrderBy(ip => known.ContainsKey(ip)) // never-seen addresses first
            .Take(settings.SafeGeoLookupsPerRun)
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
                location.Apply(geolocator.Source, result.CountryCode, result.Country, result.Region, result.City, result.Latitude, result.Longitude, result.Asn, result.Network, clock.UtcNow);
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
