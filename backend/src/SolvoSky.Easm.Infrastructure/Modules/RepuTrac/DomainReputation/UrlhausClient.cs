using System.Globalization;
using System.Net;
using System.Text.Json;

using Microsoft.Extensions.Options;

using SolvoSky.Easm.Application.Common.Caching;
using SolvoSky.Easm.Infrastructure.Scanning;
using SolvoSky.Easm.Infrastructure.Scanning.Geo;

namespace SolvoSky.Easm.Infrastructure.Modules.RepuTrac.DomainReputation;

/// <summary>What URLhaus knows about a host: malware download URLs reported on it (Total 0 = nothing on record).</summary>
internal sealed record UrlhausReport(int Total, int Online, DateTimeOffset? LatestAdded, IReadOnlyList<string> Threats, string? Reference)
{
    public static readonly UrlhausReport Nothing = new(0, 0, null, [], null);
}

internal enum UrlhausStatus
{
    Found,

    /// <summary>No abuse.ch Auth-Key configured (URLhaus answers nothing without one).</summary>
    NotConfigured,

    /// <summary>No usable answer (network error, rejected key, unexpected response).</summary>
    Unavailable,
}

internal sealed record UrlhausLookup(UrlhausStatus Status, UrlhausReport? Report)
{
    public static readonly UrlhausLookup NotConfigured = new(UrlhausStatus.NotConfigured, null);
    public static readonly UrlhausLookup Unavailable = new(UrlhausStatus.Unavailable, null);
}

/// <summary>
/// abuse.ch URLhaus host query: malware download URLs reported on a domain (online now or in the past). Only the
/// domain name is sent. The abuse.ch Auth-Key comes from the secret store and is sent in the Auth-Key header (never in
/// the URL or a log). Answers are cached for 6 hours in the shared cache, so repeated scans stay within fair use;
/// failures are not cached. The free community API is for non-commercial use – commercial use needs a Spamhaus
/// subscription.
/// </summary>
internal sealed class UrlhausClient(IHttpClientFactory httpClients, IOptions<ScanningOptions> options, IAppCache cache)
{
    public const string HttpClientName = "scanner-urlhaus";
    private const string Endpoint = "https://urlhaus-api.abuse.ch/v1/host/";
    private const string ReferencePrefix = "https://urlhaus.abuse.ch/";
    private const int MaxBytes = 1024 * 1024;
    private const int MaxUrls = 1000;
    private static readonly CacheEntryOptions CacheFor = new(TimeSpan.FromHours(6), TimeSpan.FromHours(1));

    public bool Configured => KeyOf(options.Value.AbuseChAuthKey) is not null;

    public async Task<UrlhausLookup> LookupAsync(string domain, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(domain);
        if (KeyOf(options.Value.AbuseChAuthKey) is not { } key)
        {
            return UrlhausLookup.NotConfigured;
        }

        try
        {
            var report = await cache.GetOrCreateAsync(
                CacheKey.ForPlatform("reputation", "urlhaus", ("host", domain)),
                ct => FetchAsync(domain, key, ct),
                CacheFor,
                cancellationToken).ConfigureAwait(false);
            return new UrlhausLookup(UrlhausStatus.Found, report);
        }
        catch (UrlhausException)
        {
            return UrlhausLookup.Unavailable;
        }
    }

    /// <summary>A key is printable ASCII without spaces; anything else is not used.</summary>
    private static string? KeyOf(string? value)
    {
        var key = value?.Trim();
        return key is { Length: >= 16 and <= 200 } && key.All(c => c > ' ' && c < 127) ? key : null;
    }

    private async ValueTask<UrlhausReport> FetchAsync(string domain, string key, CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint)
            {
                Content = new FormUrlEncodedContent([new KeyValuePair<string, string>("host", domain)]),
            };
            request.Headers.TryAddWithoutValidation("Auth-Key", key);
            request.Headers.Accept.ParseAdd("application/json");
            using var response = await httpClients.CreateClient(HttpClientName).SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            if (response.StatusCode != HttpStatusCode.OK
                || await OutboundSafety.ReadLimitedAsync(response.Content, MaxBytes, cancellationToken).ConfigureAwait(false) is not { } body
                || Parse(body) is not { } report)
            {
                throw new UrlhausException();
            }

            return report;
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or JsonException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            throw new UrlhausException();
        }
    }

    /// <summary>A host answer: "ok" with its URLs, "no_results" = nothing on record; anything else is null (not usable).</summary>
    internal static UrlhausReport? Parse(byte[] json)
    {
        using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 16 });
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var status = GeoHttp.Text(root, "query_status");
        if (status == "no_results")
        {
            return UrlhausReport.Nothing;
        }

        if (status != "ok")
        {
            return null;
        }

        var online = 0;
        var seen = 0;
        DateTimeOffset? latest = null;
        var threats = new SortedSet<string>(StringComparer.Ordinal);
        if (root.TryGetProperty("urls", out var urls) && urls.ValueKind == JsonValueKind.Array)
        {
            foreach (var url in urls.EnumerateArray().Take(MaxUrls))
            {
                if (url.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                seen++;
                if (GeoHttp.Text(url, "url_status") == "online")
                {
                    online++;
                }

                if (ParseDate(GeoHttp.Text(url, "date_added")) is { } added && (latest is null || added > latest))
                {
                    latest = added;
                }

                if (OutboundSafety.CleanText(GeoHttp.Text(url, "threat"), 40) is { } threat && threats.Count < 5)
                {
                    threats.Add(threat.Replace('_', ' '));
                }
            }
        }

        var total = (int)Math.Clamp(GeoHttp.Number(root, "url_count") ?? seen, seen, int.MaxValue);
        var reference = GeoHttp.Text(root, "urlhaus_reference") is { } link && link.StartsWith(ReferencePrefix, StringComparison.Ordinal) && link.Length <= 200
            ? link
            : null;
        return new UrlhausReport(total, online, latest, [.. threats], reference);
    }

    /// <summary>URLhaus writes dates as "2019-01-15 07:09:01 UTC".</summary>
    private static DateTimeOffset? ParseDate(string? text) =>
        text is not null && DateTimeOffset.TryParseExact(
            text.Replace(" UTC", string.Empty, StringComparison.Ordinal),
            "yyyy-MM-dd HH:mm:ss",
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal,
            out var value)
            ? value
            : null;

    /// <summary>Thrown inside the cache factory, so a failure is never cached.</summary>
    private sealed class UrlhausException : Exception;
}