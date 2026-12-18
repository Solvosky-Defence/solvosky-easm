using System.Globalization;
using System.Net;
using System.Text.Json;

using Microsoft.Extensions.Logging;

using SolvoSky.Easm.Infrastructure.Modules.AssetScope.SubdomainMapper.Discovery;

namespace SolvoSky.Easm.Infrastructure.Modules.BrandGuard.DomainImpersonation;

/// <summary>Look-alike names a source saw, and whether the source answered at all (no answer is never "nothing found").</summary>
internal sealed record SourceNames(IReadOnlyDictionary<string, string> Names, bool Answered, string? Note = null)
{
    public static readonly SourceNames Skipped = new(new Dictionary<string, string>(StringComparer.Ordinal), true);
}

/// <summary>
/// Certificate Transparency logs through crt.sh: almost every phishing site gets a free HTTPS certificate, and every
/// certificate is published. crt.sh can search for names that <b>start with</b> a word (<c>vsbank%</c> – a "contains"
/// search is not supported), so the brand is searched as the first word of a name and after <c>www.</c>. That finds the
/// brand with any ending under any TLD (<c>vsbank-kyc.top</c>, <c>kalupurbanks.com</c>) and brand-named hosts on free
/// hosting (<c>kalupurbank.zapto.xyz</c>). Only the brand word is sent. Brands shorter than 4 letters are not searched
/// (millions of names). crt.sh is often slow or busy (502): each search is tried twice, then once for unexpired
/// certificates only, within a time budget; the response is streamed with a size cap.
/// </summary>
internal sealed partial class CertificateLogSearch(IHttpClientFactory httpClients, ILogger<CertificateLogSearch> logger)
{
    public const string HttpClientName = "scanner-crtsh-brand";
    public const int MinBrandLength = 4;
    private const long MaxResponseBytes = 50L * 1024 * 1024;
    private const int MaxNames = 5000;
    private static readonly TimeSpan Budget = TimeSpan.FromMinutes(4);
    private static readonly TimeSpan PerTry = TimeSpan.FromSeconds(90);

    /// <summary>Look-alike name → where it was seen, for one brand.</summary>
    public async Task<SourceNames> SearchAsync(DomainParts original, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(original);
        if (original.Label.Length < MinBrandLength)
        {
            return SourceNames.Skipped with { Note = "ct_brand_too_short" };
        }

        using var budget = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        budget.CancelAfter(Budget);
        var found = new Dictionary<string, string>(StringComparer.Ordinal);
        var answered = 0;
        foreach (var prefix in new[] { original.Label, "www." + original.Label })
        {
            var names = await QueryAsync(prefix + "%", budget.Token).ConfigureAwait(false);
            if (names is null)
            {
                if (budget.IsCancellationRequested)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    break;
                }

                continue;
            }

            answered++;
            foreach (var name in names)
            {
                if (BrandMatch.Lookalike(original, name) is { } lookalike && found.Count < MaxNames)
                {
                    found.TryAdd(lookalike, "Certificate Transparency logs (crt.sh)");
                }
            }
        }

        return new SourceNames(found, answered > 0, answered == 0 ? "ct_unavailable" : null);
    }

    /// <summary>The names on the certificates matching the pattern, or null when crt.sh gave no usable answer.</summary>
    private async Task<IReadOnlyCollection<string>?> QueryAsync(string pattern, CancellationToken cancellationToken)
    {
        var full = $"https://crt.sh/?q={Uri.EscapeDataString(pattern)}&output=json&deduplicate=Y";
        string? lastError = null;
        for (var attempt = 1; attempt <= 3 && !cancellationToken.IsCancellationRequested; attempt++)
        {
            var url = attempt == 3 ? full + "&exclude=expired" : full;
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(PerTry);
            try
            {
                using var response = await httpClients.CreateClient(HttpClientName)
                    .GetAsync(new Uri(url), HttpCompletionOption.ResponseHeadersRead, timeout.Token)
                    .ConfigureAwait(false);
                // crt.sh answers [] when nothing matches; 404 / 502 / 503 mean it could not run the search.
                if (response.StatusCode != HttpStatusCode.OK)
                {
                    lastError = "http_" + ((int)response.StatusCode).ToString(CultureInfo.InvariantCulture);
                }
                else
                {
                    await using var body = await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
                    await using var limited = new LimitedStream(body, MaxResponseBytes);
                    return await ReadNamesAsync(limited, timeout.Token).ConfigureAwait(false);
                }
            }
            catch (LimitedStream.LimitExceededException)
            {
                lastError = "response_too_large";
                break;
            }
            catch (JsonException)
            {
                lastError = "invalid_response";
            }
            catch (Exception e) when (e is HttpRequestException or IOException
                || (e is OperationCanceledException && !cancellationToken.IsCancellationRequested))
            {
                lastError = e is OperationCanceledException ? "timeout" : "unreachable";
            }

            if (attempt < 3)
            {
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(5 * attempt), cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }

        LogUnavailable(logger, pattern, lastError ?? "budget");
        return null;
    }

    /// <summary>All names (name_value lines and common names) of a crt.sh JSON answer, streamed element by element.</summary>
    internal static async Task<IReadOnlyCollection<string>> ReadNamesAsync(Stream json, CancellationToken cancellationToken)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        var options = new JsonSerializerOptions { MaxDepth = 8 };
        await foreach (var entry in JsonSerializer.DeserializeAsyncEnumerable<JsonElement>(json, options, cancellationToken).ConfigureAwait(false))
        {
            if (entry.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            foreach (var property in new[] { "name_value", "common_name" })
            {
                if (entry.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String)
                {
                    foreach (var line in (value.GetString() ?? string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    {
                        names.Add(line.ToLowerInvariant());
                    }
                }
            }

            if (names.Count >= MaxNames * 4)
            {
                break;
            }
        }

        return names;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "crt.sh search {Pattern} gave no usable answer ({Error}); certificate logs skipped for it this time")]
    private static partial void LogUnavailable(ILogger logger, string pattern, string error);
}
