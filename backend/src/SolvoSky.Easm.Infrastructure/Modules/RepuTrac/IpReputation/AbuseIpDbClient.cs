using System.Net;
using System.Text.Json;

using Microsoft.Extensions.Options;

using SolvoSky.Easm.Application.Common.Caching;
using SolvoSky.Easm.Infrastructure.Scanning;
using SolvoSky.Easm.Infrastructure.Scanning.Geo;

namespace SolvoSky.Easm.Infrastructure.Modules.RepuTrac.IpReputation;

/// <summary>What AbuseIPDB knows about an address (reports from the last 90 days).</summary>
internal sealed record AbuseReport(
    int Score,
    string? CountryCode,
    int Reports,
    int Reporters,
    string? UsageType,
    string? Isp,
    DateTimeOffset? LastReportedAt,
    bool Whitelisted);

internal enum AbuseLookupStatus
{
    Found,

    /// <summary>No AbuseIPDB key configured.</summary>
    NotConfigured,

    /// <summary>The daily limit is used up (HTTP 429); no more lookups this scan.</summary>
    Limited,

    /// <summary>No usable answer (network error, rejected key, unexpected response).</summary>
    Unavailable,
}

internal sealed record AbuseLookup(AbuseLookupStatus Status, AbuseReport? Report)
{
    public static readonly AbuseLookup NotConfigured = new(AbuseLookupStatus.NotConfigured, null);
    public static readonly AbuseLookup Limited = new(AbuseLookupStatus.Limited, null);
    public static readonly AbuseLookup Unavailable = new(AbuseLookupStatus.Unavailable, null);
}

/// <summary>
/// AbuseIPDB check API (v2): abuse confidence score 0–100, country and the number of reports in the last 90 days.
/// Only the public address is sent. The key comes from the secret store and is sent in the Key header (never in the
/// URL or a log). Answers are cached for 24 hours in the shared cache, so repeated scans do not use the daily quota
/// (free plan: 1,000 checks a day); failures are not cached.
/// </summary>
internal sealed class AbuseIpDbClient(IHttpClientFactory httpClients, IOptions<ScanningOptions> options, IAppCache cache)
{
    public const string HttpClientName = "scanner-abuseipdb";
    private const int MaxBytes = 64 * 1024;
    private static readonly CacheEntryOptions CacheFor = new(TimeSpan.FromHours(24), TimeSpan.FromHours(1));

    public bool Configured => KeyOf(options.Value.AbuseIpDbKey) is not null;

    public async Task<AbuseLookup> LookupAsync(IPAddress address, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(address);
        if (KeyOf(options.Value.AbuseIpDbKey) is not { } key)
        {
            return AbuseLookup.NotConfigured;
        }

        var ip = address.ToString();
        try
        {
            var report = await cache.GetOrCreateAsync(
                CacheKey.ForPlatform("reputation", "abuseipdb", ("ip", ip)),
                ct => FetchAsync(ip, key, ct),
                CacheFor,
                cancellationToken).ConfigureAwait(false);
            return new AbuseLookup(AbuseLookupStatus.Found, report);
        }
        catch (AbuseIpDbException exception)
        {
            return exception.Limited ? AbuseLookup.Limited : AbuseLookup.Unavailable;
        }
    }

    /// <summary>A key is printable ASCII without spaces; anything else is not used.</summary>
    private static string? KeyOf(string? value)
    {
        var key = value?.Trim();
        return key is { Length: >= 16 and <= 200 } && key.All(c => c > ' ' && c < 127) ? key : null;
    }

    private async ValueTask<AbuseReport> FetchAsync(string ip, string key, CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"https://api.abuseipdb.com/api/v2/check?ipAddress={Uri.EscapeDataString(ip)}&maxAgeInDays=90");
            request.Headers.TryAddWithoutValidation("Key", key);
            request.Headers.Accept.ParseAdd("application/json");
            using var response = await httpClients.CreateClient(HttpClientName).SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                throw new AbuseIpDbException(limited: true);
            }

            if (response.StatusCode != HttpStatusCode.OK
                || await OutboundSafety.ReadLimitedAsync(response.Content, MaxBytes, cancellationToken).ConfigureAwait(false) is not { } body
                || Parse(body) is not { } report)
            {
                throw new AbuseIpDbException(limited: false);
            }

            return report;
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or JsonException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            throw new AbuseIpDbException(limited: false);
        }
    }

    /// <summary>The "data" object of a check answer; null when it is not one.</summary>
    internal static AbuseReport? Parse(byte[] json)
    {
        using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 8 });
        if (document.RootElement.ValueKind != JsonValueKind.Object
            || !document.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object
            || GeoHttp.Number(data, "abuseConfidenceScore") is not { } score)
        {
            return null;
        }

        DateTimeOffset? last = GeoHttp.Text(data, "lastReportedAt") is { } text && DateTimeOffset.TryParse(text, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeUniversal, out var parsed)
            ? parsed
            : null;
        var code = GeoHttp.Text(data, "countryCode");
        return new AbuseReport(
            (int)Math.Clamp(score, 0, 100),
            code is { Length: 2 } && code.All(char.IsAsciiLetter) ? code.ToUpperInvariant() : null,
            (int)Math.Clamp(GeoHttp.Number(data, "totalReports") ?? 0, 0, int.MaxValue),
            (int)Math.Clamp(GeoHttp.Number(data, "numDistinctUsers") ?? 0, 0, int.MaxValue),
            Clip(GeoHttp.Text(data, "usageType"), 80),
            Clip(GeoHttp.Text(data, "isp"), 120),
            last,
            data.TryGetProperty("isWhitelisted", out var white) && white.ValueKind == JsonValueKind.True);
    }

    private static string? Clip(string? value, int max) => OutboundSafety.CleanText(value, max);

    /// <summary>Thrown inside the cache factory, so a failure is never cached.</summary>
    private sealed class AbuseIpDbException(bool limited) : Exception
    {
        public bool Limited { get; } = limited;
    }
}