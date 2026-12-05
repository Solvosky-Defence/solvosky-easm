using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

using SolvoSky.Easm.Application.Common.Validation;
using SolvoSky.Easm.Infrastructure.Scanning;

namespace SolvoSky.Easm.Infrastructure.Modules.AssetScope.SubdomainMapper.Discovery;

/// <summary>
/// Names a source returned for one domain. <see cref="Failed"/>: the source could not be read completely.
/// <see cref="Optional"/>: a best-effort extra source whose failure does not make the scan Partial.
/// </summary>
internal sealed record SourceResult(string Source, IReadOnlyCollection<string> Names, bool Failed, string? ErrorCode, bool Optional = false)
{
    /// <summary>Certificate issuers per name (Certificate Transparency sources only).</summary>
    public IReadOnlyDictionary<string, CertificateHint>? Certificates { get; init; }

    public static SourceResult Error(string source, string code) => new(source, [], true, code);
}

/// <summary>A passive source of candidate names (never touches the customer's servers).</summary>
internal interface ISubdomainSource
{
    string Name { get; }

    Task<SourceResult> FindAsync(string rootDomain, int maxNames, CancellationToken cancellationToken);
}

/// <summary>
/// Candidate names are only hints: nothing from a source is stored until DNS proves it. This class makes sure a
/// hint is at least a valid name strictly inside the verified domain (no look-alike such as evil-example.com,
/// no wildcards, no e-mail addresses, punycode for IDNs).
/// </summary>
internal static class CandidateNames
{
    public static bool TryNormalize(string? raw, string rootDomain, out string name)
    {
        name = string.Empty;
        if (string.IsNullOrWhiteSpace(raw) || raw.Length > DomainName.MaxLength + 2)
        {
            return false;
        }

        var value = raw.Trim().ToLowerInvariant();
        if (value.StartsWith("*.", StringComparison.Ordinal))
        {
            value = value[2..];
        }

        if (value.Contains('*', StringComparison.Ordinal) || !DomainName.TryNormalize(value, out var normalized))
        {
            return false;
        }

        if (!string.Equals(normalized, rootDomain, StringComparison.Ordinal)
            && !normalized.EndsWith("." + rootDomain, StringComparison.Ordinal))
        {
            return false;
        }

        name = normalized;
        return true;
    }

    public static void AddSplit(ICollection<string> names, string? value, string rootDomain, int maxNames)
    {
        if (value is null)
        {
            return;
        }

        foreach (var part in value.Split(['\n', '\r', ',', ' '], StringSplitOptions.RemoveEmptyEntries))
        {
            if (names.Count >= maxNames)
            {
                return;
            }

            if (TryNormalize(part, rootDomain, out var name))
            {
                names.Add(name);
            }
        }
    }
}

/// <summary>
/// Certificate Transparency logs through crt.sh: every public TLS certificate ever issued for the domain. The
/// response is streamed, element by element, with a hard size cap; crt.sh is often slow, so it is retried.
/// </summary>
internal sealed class CrtShSource(IHttpClientFactory httpClientFactory) : ISubdomainSource
{
    public const string HttpClientName = "scanner-crtsh";
    private const long MaxResponseBytes = 50L * 1024 * 1024;

    public string Name => "crt.sh";

    public async Task<SourceResult> FindAsync(string rootDomain, int maxNames, CancellationToken cancellationToken)
    {
        // Large domains (thousands of certificates) often make crt.sh answer 502/503 or time out on the full
        // history. Two tries for everything, then one for unexpired certificates only (much smaller, and the names
        // that still resolve today are almost all on current certificates).
        var full = $"https://crt.sh/?q={Uri.EscapeDataString("%." + rootDomain)}&output=json&deduplicate=Y";
        var current = full + "&exclude=expired";
        string? lastError = null;

        for (var attempt = 1; attempt <= 3; attempt++)
        {
            var unexpiredOnly = attempt == 3;
            var url = unexpiredOnly ? current : full;
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(90));
            try
            {
                using var response = await httpClientFactory.CreateClient(HttpClientName)
                    .GetAsync(url, HttpCompletionOption.ResponseHeadersRead, timeout.Token)
                    .ConfigureAwait(false);
                if (response.StatusCode != HttpStatusCode.OK)
                {
                    lastError = "http_" + ((int)response.StatusCode).ToString(CultureInfo.InvariantCulture);
                }
                else if (response.Content.Headers.ContentLength is > MaxResponseBytes)
                {
                    return SourceResult.Error(Name, "response_too_large");
                }
                else
                {
                    await using var body = await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
                    await using var limited = new LimitedStream(body, MaxResponseBytes);
                    var names = new HashSet<string>(StringComparer.Ordinal);
                    var hints = new Dictionary<string, CertificateHint>(StringComparer.Ordinal);
                    var options = new JsonSerializerOptions { MaxDepth = 8 };
                    await foreach (var entry in JsonSerializer.DeserializeAsyncEnumerable<JsonElement>(limited, options, timeout.Token).ConfigureAwait(false))
                    {
                        if (entry.ValueKind != JsonValueKind.Object)
                        {
                            continue;
                        }

                        if (entry.TryGetProperty("name_value", out var value) && value.ValueKind == JsonValueKind.String)
                        {
                            CandidateNames.AddSplit(names, value.GetString(), rootDomain, maxNames);
                            CertificateHints.Add(
                                hints,
                                value.GetString(),
                                entry.TryGetProperty("issuer_name", out var issuer) && issuer.ValueKind == JsonValueKind.String ? issuer.GetString() : null,
                                entry.TryGetProperty("not_after", out var notAfter) && notAfter.ValueKind == JsonValueKind.String ? CertificateHints.ParseDate(notAfter.GetString()) : null,
                                rootDomain,
                                maxNames * 2);
                        }

                        if (entry.TryGetProperty("common_name", out var common) && common.ValueKind == JsonValueKind.String)
                        {
                            CandidateNames.AddSplit(names, common.GetString(), rootDomain, maxNames);
                        }

                        if (names.Count >= maxNames)
                        {
                            break;
                        }
                    }

                    return new SourceResult(Name, names, false, unexpiredOnly ? "unexpired_only" : null) { Certificates = hints };
                }
            }
            catch (LimitedStream.LimitExceededException)
            {
                return SourceResult.Error(Name, "response_too_large");
            }
            catch (JsonException)
            {
                lastError = "invalid_response";
            }
            catch (Exception exception) when (exception is HttpRequestException or IOException)
            {
                lastError = "unreachable";
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                lastError = "timeout";
            }

            if (attempt < 3)
            {
                await Task.Delay(TimeSpan.FromSeconds(5 * attempt), cancellationToken).ConfigureAwait(false);
            }
        }

        return SourceResult.Error(Name, lastError ?? "unreachable");
    }
}

/// <summary>
/// Certificate Transparency through SSLMate Cert Spotter (second, independent CT index). Paged with <c>after</c>;
/// works without a key at a low rate, with a key (secret store) at a higher one. A 429 stops paging; what was read
/// so far is still used, and the result is marked incomplete.
/// </summary>
internal sealed class CertSpotterSource(IHttpClientFactory httpClientFactory, Microsoft.Extensions.Options.IOptions<ScanningOptions> options) : ISubdomainSource
{
    public const string HttpClientName = "scanner-certspotter";
    private const int MaxPages = 20;
    private const int MaxPageBytes = 5 * 1024 * 1024;
    private const int MaxRateLimitWaits = 2;
    private static readonly TimeSpan MaxRateLimitWait = TimeSpan.FromSeconds(60);

    public string Name => "certspotter";

    public async Task<SourceResult> FindAsync(string rootDomain, int maxNames, CancellationToken cancellationToken)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        var hints = new Dictionary<string, CertificateHint>(StringComparer.Ordinal);
        SourceResult Result(bool failed, string? code) => new(Name, names, failed, code) { Certificates = hints };
        string? after = null;
        var waits = 0;

        for (var page = 0; page < MaxPages && names.Count < maxNames; page++)
        {
            var url = $"https://api.certspotter.com/v1/issuances?domain={Uri.EscapeDataString(rootDomain)}&include_subdomains=true&expand=dns_names&expand=issuer"
                + (after is null ? string.Empty : "&after=" + Uri.EscapeDataString(after));

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(30));
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                var key = options.Value.CertSpotterApiKey;
                if (!string.IsNullOrWhiteSpace(key))
                {
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key.Trim());
                }

                using var response = await httpClientFactory.CreateClient(HttpClientName)
                    .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token)
                    .ConfigureAwait(false);
                if (response.StatusCode == HttpStatusCode.TooManyRequests)
                {
                    // Without an API key the free limit is low. Wait as asked (at most a minute, twice per domain)
                    // and read the same page again; beyond that, keep what was read and mark it incomplete.
                    var wait = response.Headers.RetryAfter?.Delta
                        ?? (response.Headers.RetryAfter?.Date is { } until ? (TimeSpan?)(until - DateTimeOffset.UtcNow) : null)
                        ?? TimeSpan.FromSeconds(20);
                    if (waits >= MaxRateLimitWaits || wait > MaxRateLimitWait)
                    {
                        return Result(true, "rate_limited");
                    }

                    waits++;
                    await Task.Delay(wait < TimeSpan.FromSeconds(1) ? TimeSpan.FromSeconds(1) : wait, cancellationToken).ConfigureAwait(false);
                    page--;
                    continue;
                }

                if (response.StatusCode != HttpStatusCode.OK)
                {
                    return Result(true, "http_" + ((int)response.StatusCode).ToString(CultureInfo.InvariantCulture));
                }

                var body = await OutboundSafety.ReadLimitedAsync(response.Content, MaxPageBytes, timeout.Token).ConfigureAwait(false);
                if (body is null)
                {
                    return Result(true, "response_too_large");
                }

                using var document = JsonDocument.Parse(body, new JsonDocumentOptions { MaxDepth = 8 });
                if (document.RootElement.ValueKind != JsonValueKind.Array)
                {
                    return Result(true, "invalid_response");
                }

                string? lastId = null;
                foreach (var issuance in document.RootElement.EnumerateArray())
                {
                    if (issuance.ValueKind != JsonValueKind.Object)
                    {
                        continue;
                    }

                    if (issuance.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String)
                    {
                        lastId = id.GetString();
                    }

                    if (issuance.TryGetProperty("dns_names", out var dnsNames) && dnsNames.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var dnsName in dnsNames.EnumerateArray())
                        {
                            if (dnsName.ValueKind == JsonValueKind.String)
                            {
                                CandidateNames.AddSplit(names, dnsName.GetString(), rootDomain, maxNames);
                                CertificateHints.Add(
                                    hints,
                                    dnsName.GetString(),
                                    issuance.TryGetProperty("issuer", out var issuer) && issuer.ValueKind == JsonValueKind.Object
                                        && issuer.TryGetProperty("name", out var issuerName) && issuerName.ValueKind == JsonValueKind.String
                                        ? issuerName.GetString()
                                        : null,
                                    issuance.TryGetProperty("not_after", out var notAfter) && notAfter.ValueKind == JsonValueKind.String ? CertificateHints.ParseDate(notAfter.GetString()) : null,
                                    rootDomain,
                                    maxNames * 2);
                            }
                        }
                    }
                }

                // An empty page or no id means the end; an id that is not a plain number is not trusted for paging.
                if (lastId is null || lastId.Length > 30 || !lastId.All(char.IsAsciiDigit))
                {
                    return Result(false, null);
                }

                after = lastId;
            }
            catch (JsonException)
            {
                return Result(true, "invalid_response");
            }
            catch (HttpRequestException)
            {
                return Result(true, "unreachable");
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return Result(true, "timeout");
            }
        }

        return Result(false, null);
    }
}

/// <summary>Read-only stream wrapper that throws once more than the allowed number of bytes has been read.</summary>
internal sealed class LimitedStream(Stream inner, long maxBytes) : Stream
{
    private long total;

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => total;
        set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count) => Count(inner.Read(buffer, offset, count));

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
        Count(await inner.ReadAsync(buffer, cancellationToken).ConfigureAwait(false));

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    public override void Flush()
    {
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    private int Count(int read)
    {
        total += read;
        if (total > maxBytes)
        {
            throw new LimitExceededException();
        }

        return read;
    }

    internal sealed class LimitExceededException() : IOException("Response exceeded the allowed size.");
}