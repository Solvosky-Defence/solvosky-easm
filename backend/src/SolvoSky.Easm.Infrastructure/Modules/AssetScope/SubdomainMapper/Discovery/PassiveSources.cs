using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

using SolvoSky.Easm.Infrastructure.Scanning;

namespace SolvoSky.Easm.Infrastructure.Modules.AssetScope.SubdomainMapper.Discovery;

/// <summary>
/// Free passive sources besides Certificate Transparency: passive DNS, web archives and search indexes. They find
/// hosts that never had a certificate of their own (mail, VPN, internal and wildcard-covered names). Like every
/// source they only give HINTS – nothing is stored until both resolvers prove the name.
/// These services are free and rate-limited: one that fails is recorded as a failed step but does not make the scan
/// "Partial" (<see cref="SourceResult.Optional"/>); the Certificate Transparency sources still do.
/// </summary>
internal abstract class TextSubdomainSource(IHttpClientFactory httpClientFactory) : ISubdomainSource
{
    public const string HttpClientName = "scanner-passive";
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(60);

    public abstract string Name { get; }

    /// <summary>Largest response read (bytes); anything after it is ignored, what was read is still used.</summary>
    protected virtual int MaxResponseBytes => 10 * 1024 * 1024;

    protected abstract Uri BuildUrl(string rootDomain);

    /// <summary>A body that is a refusal in disguise (HTTP 200 with "API count exceeded" …) → error code.</summary>
    protected virtual string? RefusalCode(string body) => null;

    /// <summary>Adds an API key or other header to each request (none by default).</summary>
    protected virtual void AddHeaders(HttpRequestMessage request)
    {
    }

    /// <summary>A source that needs a key it does not have is skipped (recorded, not counted as a failure).</summary>
    protected virtual bool CanRun => true;

    public async Task<SourceResult> FindAsync(string rootDomain, int maxNames, CancellationToken cancellationToken)
    {
        if (!CanRun)
        {
            return new SourceResult(Name, [], false, "no_api_key", Optional: true);
        }

        string? lastError = null;
        for (var attempt = 1; attempt <= 2; attempt++)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(RequestTimeout);
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, BuildUrl(rootDomain));
                AddHeaders(request);
                using var response = await httpClientFactory.CreateClient(HttpClientName)
                    .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token)
                    .ConfigureAwait(false);
                if (response.StatusCode == HttpStatusCode.TooManyRequests)
                {
                    return Fail("rate_limited");
                }

                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                    return new SourceResult(Name, [], false, null, Optional: true); // nothing known for the domain
                }

                if (response.StatusCode != HttpStatusCode.OK)
                {
                    lastError = "http_" + ((int)response.StatusCode).ToString(CultureInfo.InvariantCulture);
                    if ((int)response.StatusCode < 500)
                    {
                        break; // 4xx will not change on a retry
                    }
                }
                else
                {
                    var body = await ReadPrefixAsync(response.Content, MaxResponseBytes, timeout.Token).ConfigureAwait(false);
                    if (RefusalCode(body) is { } refusal)
                    {
                        return Fail(refusal);
                    }

                    return new SourceResult(Name, ExtractNames(body, rootDomain, maxNames), false, null, Optional: true);
                }
            }
            catch (HttpRequestException)
            {
                lastError = "unreachable";
            }
            catch (IOException)
            {
                lastError = "unreachable";
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                lastError = "timeout";
            }

            if (attempt < 2)
            {
                await Task.Delay(TimeSpan.FromSeconds(3), cancellationToken).ConfigureAwait(false);
            }
        }

        return Fail(lastError ?? "unreachable");
    }

    private SourceResult Fail(string code) => new(Name, [], true, code, Optional: true);

    /// <summary>
    /// Every host name inside the domain that appears anywhere in the text (JSON, CSV, URL lists – one parser for
    /// all formats). Each match still has to pass <see cref="CandidateNames.TryNormalize"/>.
    /// </summary>
    internal static HashSet<string> ExtractNames(string body, string rootDomain, int maxNames)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        var pattern = new Regex(
            @"(?<![a-z0-9_.-])(?:[a-z0-9_*](?:[a-z0-9_-]{0,61}[a-z0-9_])?\.)*" + Regex.Escape(rootDomain) + "(?![a-z0-9-])",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
            TimeSpan.FromSeconds(5));
        try
        {
            foreach (Match match in pattern.Matches(body))
            {
                if (names.Count >= maxNames)
                {
                    break;
                }

                if (CandidateNames.TryNormalize(match.Value, rootDomain, out var name))
                {
                    names.Add(name);
                }
            }
        }
        catch (RegexMatchTimeoutException)
        {
            // keep what was found so far
        }

        return names;
    }

    private static async Task<string> ReadPrefixAsync(HttpContent content, int maxBytes, CancellationToken cancellationToken)
    {
        await using var stream = await content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        var buffer = new byte[maxBytes];
        var total = 0;
        int read;
        while (total < maxBytes && (read = await stream.ReadAsync(buffer.AsMemory(total, maxBytes - total), cancellationToken).ConfigureAwait(false)) > 0)
        {
            total += read;
        }

        return Encoding.UTF8.GetString(buffer, 0, total);
    }
}

/// <summary>HackerTarget host search (passive DNS; free, about 50 queries a day without a key).</summary>
internal sealed class HackerTargetSource(IHttpClientFactory httpClientFactory) : TextSubdomainSource(httpClientFactory)
{
    public override string Name => "hackertarget";

    protected override Uri BuildUrl(string rootDomain) =>
        new($"https://api.hackertarget.com/hostsearch/?q={Uri.EscapeDataString(rootDomain)}");

    protected override string? RefusalCode(string body) =>
        body.Contains("API count exceeded", StringComparison.OrdinalIgnoreCase) ? "rate_limited"
        : body.StartsWith("error", StringComparison.OrdinalIgnoreCase) ? "refused"
        : null;
}

/// <summary>
/// AlienVault OTX passive DNS. OTX now answers 403 "Authentication required" without a key, so the source runs only
/// with a free OTX key (<c>Scanning:OtxApiKey</c>, secret store only) and is skipped otherwise.
/// </summary>
internal sealed class AlienVaultSource(IHttpClientFactory httpClientFactory, Microsoft.Extensions.Options.IOptions<ScanningOptions> options)
    : TextSubdomainSource(httpClientFactory)
{
    public override string Name => "alienvault";

    protected override bool CanRun => !string.IsNullOrWhiteSpace(options.Value.OtxApiKey);

    protected override void AddHeaders(HttpRequestMessage request) =>
        request.Headers.TryAddWithoutValidation("X-OTX-API-KEY", options.Value.OtxApiKey!.Trim());

    protected override Uri BuildUrl(string rootDomain) =>
        new($"https://otx.alienvault.com/api/v1/indicators/domain/{Uri.EscapeDataString(rootDomain)}/passive_dns");
}

/// <summary>RapidDNS: a free passive DNS index (an HTML page listing the domain's known host names).</summary>
internal sealed class RapidDnsSource(IHttpClientFactory httpClientFactory) : TextSubdomainSource(httpClientFactory)
{
    public override string Name => "rapiddns";

    protected override Uri BuildUrl(string rootDomain) =>
        new($"https://rapiddns.io/subdomain/{Uri.EscapeDataString(rootDomain)}?full=1");
}

/// <summary>Internet Archive (Wayback Machine) CDX index: every host of the domain ever archived.</summary>
internal sealed class WaybackSource(IHttpClientFactory httpClientFactory) : TextSubdomainSource(httpClientFactory)
{
    public override string Name => "wayback";

    protected override int MaxResponseBytes => 30 * 1024 * 1024;

    protected override Uri BuildUrl(string rootDomain) =>
        new($"https://web.archive.org/cdx/search/cdx?url=*.{Uri.EscapeDataString(rootDomain)}&fl=original&collapse=urlkey&limit=150000");
}

/// <summary>urlscan.io public scans of the domain (free search API, limited without a key).</summary>
internal sealed class UrlscanSource(IHttpClientFactory httpClientFactory) : TextSubdomainSource(httpClientFactory)
{
    public override string Name => "urlscan";

    protected override Uri BuildUrl(string rootDomain) =>
        new($"https://urlscan.io/api/v1/search/?q=domain:{Uri.EscapeDataString(rootDomain)}&size=1000");
}