using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Text.Json;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using SolvoSky.Easm.Infrastructure.Scanning;

namespace SolvoSky.Easm.Infrastructure.Modules.VulnIntel.Vulnerabilities;

/// <summary>
/// CVEs of one product from NIST's National Vulnerability Database (API 2.0). Only the product name is sent, never
/// anything about the customer; which versions are affected is decided here (<see cref="CveMatcher"/>). Two questions per
/// product: CVEs NVD has analysed (by its CPE name), and CVEs that name the product but are not analysed yet – since
/// April 2026 NVD analyses only a part of them – whose versions come from the vendor's own CVE entry.
/// <para>
/// NVD allows 5 requests in 30 seconds without a key and 50 with one, so requests run one at a time with a pause. A
/// product's CVEs are kept in memory for a day and shared by all scans. When NVD does not answer, the last data is used
/// for up to a week; without any, the product is reported as not checked – never as "no vulnerabilities".
/// </para>
/// </summary>
internal sealed partial class NvdClient(IHttpClientFactory httpClients, IOptions<ScanningOptions> options, TimeProvider timeProvider, ILogger<NvdClient> logger) : IDisposable
{
    public const string HttpClientName = "scanner-nvd";
    private const string Endpoint = "https://services.nvd.nist.gov/rest/json/cves/2.0";
    private const int PageSize = 300;
    private const int MaxPages = 12;
    private const int MaxBytes = 32 * 1024 * 1024;
    private const int Attempts = 3;
    private static readonly TimeSpan CacheFor = TimeSpan.FromHours(24);
    private static readonly TimeSpan UseOldFor = TimeSpan.FromDays(7);
    private static readonly TimeSpan PauseWithoutKey = TimeSpan.FromSeconds(6.5);
    private static readonly TimeSpan PauseWithKey = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan PauseAfterRefusal = TimeSpan.FromSeconds(15);

    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly ConcurrentDictionary<string, (DateTimeOffset At, IReadOnlyList<CveRecord> Cves)> cache = new(StringComparer.Ordinal);
    private DateTimeOffset nextRequestAt = DateTimeOffset.MinValue;

    /// <summary>The product's CVEs, or null when NVD could not be read and there is no recent copy.</summary>
    public async Task<IReadOnlyList<CveRecord>?> CvesAsync(SoftwareProduct product, DateTimeOffset now, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(product);
        if (cache.TryGetValue(product.Code, out var cached) && now - cached.At < CacheFor)
        {
            return cached.Cves;
        }

        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (cache.TryGetValue(product.Code, out cached) && now - cached.At < CacheFor)
            {
                return cached.Cves; // another scan read it while this one waited
            }

            if (await ReadAsync(product, cancellationToken).ConfigureAwait(false) is { } cves)
            {
                cache[product.Code] = (now, cves);
                LogRead(logger, product.Name, cves.Count);
                return cves;
            }
        }
        finally
        {
            gate.Release();
        }

        LogUnavailable(logger, product.Name);
        return cached.Cves is not null && now - cached.At < UseOldFor ? cached.Cves : null;
    }

    private async Task<IReadOnlyList<CveRecord>?> ReadAsync(SoftwareProduct product, CancellationToken cancellationToken)
    {
        var cves = new Dictionary<string, CveRecord>(StringComparer.Ordinal);
        var queries = product.Cpes.Select(cpe => $"virtualMatchString={Uri.EscapeDataString("cpe:2.3:a:" + cpe)}").ToList();
        if (product.SearchPhrase is { } phrase)
        {
            queries.Add($"keywordSearch={Uri.EscapeDataString(phrase)}&keywordExactMatch");
        }

        foreach (var query in queries)
        {
            for (var page = 0; page < MaxPages; page++)
            {
                var start = (page * PageSize).ToString(CultureInfo.InvariantCulture);
                if (await GetAsync(new Uri($"{Endpoint}?{query}&resultsPerPage={PageSize}&startIndex={start}"), cancellationToken).ConfigureAwait(false) is not { } body)
                {
                    return null; // half an answer would look like fixed vulnerabilities
                }

                int total;
                try
                {
                    (total, var found) = NvdParser.Parse(body, product);
                    foreach (var cve in found)
                    {
                        cves[cve.Id] = cve;
                    }
                }
                catch (Exception exception) when (exception is JsonException or InvalidOperationException)
                {
                    return null;
                }

                if ((page + 1) * PageSize >= total)
                {
                    break;
                }
            }
        }

        return cves.Values.ToList();
    }

    /// <summary>One paced request (the caller holds the gate); refusals and server errors are tried again.</summary>
    private async Task<byte[]?> GetAsync(Uri url, CancellationToken cancellationToken)
    {
        var key = KeyOf(options.Value.NvdApiKey);
        for (var attempt = 1; attempt <= Attempts; attempt++)
        {
            var wait = nextRequestAt - timeProvider.GetUtcNow();
            if (wait > TimeSpan.Zero)
            {
                await Task.Delay(wait, cancellationToken).ConfigureAwait(false);
            }

            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                if (key is not null)
                {
                    request.Headers.TryAddWithoutValidation("apiKey", key);
                }

                using var response = await httpClients.CreateClient(HttpClientName).SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
                if (response.StatusCode == HttpStatusCode.OK)
                {
                    return await OutboundSafety.ReadLimitedAsync(response.Content, MaxBytes, cancellationToken).ConfigureAwait(false);
                }

                LogRefused(logger, (int)response.StatusCode);
                if (key is not null && response.StatusCode == HttpStatusCode.NotFound)
                {
                    key = null; // NVD answers 404 to a key it does not know: go on without it
                }
            }
            catch (Exception exception) when (exception is HttpRequestException or IOException
                || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
            {
                LogRefused(logger, 0);
            }
            finally
            {
                nextRequestAt = timeProvider.GetUtcNow() + (key is null ? PauseWithoutKey : PauseWithKey);
            }

            nextRequestAt = timeProvider.GetUtcNow() + PauseAfterRefusal;
        }

        return null;
    }

    /// <summary>NVD keys are GUIDs; anything else is not sent.</summary>
    private static string? KeyOf(string? value) => Guid.TryParse(value?.Trim(), out var key) ? key.ToString("D") : null;

    public void Dispose() => gate.Dispose();

    [LoggerMessage(Level = LogLevel.Information, Message = "NVD: {Count} CVEs on record for {Product}")]
    private static partial void LogRead(ILogger logger, string product, int count);

    [LoggerMessage(Level = LogLevel.Warning, Message = "NVD refused a request or did not answer (HTTP {Status})")]
    private static partial void LogRefused(ILogger logger, int status);

    [LoggerMessage(Level = LogLevel.Warning, Message = "NVD: the CVEs of {Product} could not be read; the product keeps its earlier results")]
    private static partial void LogUnavailable(ILogger logger, string product);
}