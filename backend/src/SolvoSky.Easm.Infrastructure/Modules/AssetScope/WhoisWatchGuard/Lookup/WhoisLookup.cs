using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

using SolvoSky.Easm.Application.Common.Validation;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Scanning;

namespace SolvoSky.Easm.Infrastructure.Modules.AssetScope.WhoisWatchGuard.Lookup;

internal enum WhoisOutcome
{
    Found,

    /// <summary>The authoritative registry answered that the domain does not exist (RDAP 404 / "no match").</summary>
    NotFound,

    /// <summary>No authoritative answer could be obtained; nothing is concluded.</summary>
    Unavailable,
}

/// <param name="RegisteredDomain">The name the registry knows (the identifier itself or one of its parents).</param>
internal sealed record WhoisLookupResult(WhoisOutcome Outcome, WhoisSnapshot? Snapshot, string? ErrorCode, string? RegisteredDomain = null);

/// <summary>Looks up registration data of one registrable domain.</summary>
internal interface IWhoisLookup
{
    Task<WhoisLookupResult> LookupAsync(string domain, CancellationToken cancellationToken);
}

/// <summary>
/// RDAP first: the registry's RDAP server is taken from the IANA bootstrap file (data.iana.org, cached 24 h), so
/// the answer always comes from the authoritative registry, never from a third-party WHOIS aggregator. For thin
/// registries the registrar's RDAP server (linked by the registry) is read as well, for the registrant / privacy
/// data only. Port-43 WHOIS is used only for top-level domains that have no RDAP service, through the server IANA
/// names for that TLD. Every outbound connection goes through the public-address guard; responses are size-capped.
/// </summary>
internal sealed class WhoisLookup(IHttpClientFactory httpClientFactory, TimeProvider timeProvider) : IWhoisLookup
{
    public const string HttpClientName = "scanner-rdap";
    private const int MaxRdapBytes = 1024 * 1024;
    private const int MaxBootstrapBytes = 2 * 1024 * 1024;
    private const int MaxWhoisBytes = 256 * 1024;
    private static readonly TimeSpan BootstrapLifetime = TimeSpan.FromHours(24);
    private static readonly SemaphoreSlim BootstrapGate = new(1, 1);
    private static readonly SemaphoreSlim RegistryGate = new(1, 1);
    private static Dictionary<string, Uri>? bootstrap;
    private static DateTimeOffset bootstrapLoadedAt;
    private static DateTimeOffset lastRegistryCall;

    /// <summary>
    /// Registration data of <paramref name="domain"/>. An identifier can be a host below the registered domain
    /// (onlinesbi.sbi.bank.in under sbi.bank.in): registries only know registered names, so the name and then each
    /// parent (at least two labels) is tried until the registry knows one. No answer at all (network, registry down)
    /// stops at once and concludes nothing; "not found" is only reported when no level is known.
    /// </summary>
    public async Task<WhoisLookupResult> LookupAsync(string domain, CancellationToken cancellationToken)
    {
        if (!DomainName.TryNormalize(domain, out var name))
        {
            return new WhoisLookupResult(WhoisOutcome.Unavailable, null, "invalid_domain");
        }

        var labels = name.Split('.');
        WhoisLookupResult? first = null;
        for (var start = 0; start <= labels.Length - 2; start++)
        {
            var candidate = string.Join('.', labels[start..]);
            var result = await LookupExactAsync(candidate, cancellationToken).ConfigureAwait(false);
            if (result.Outcome == WhoisOutcome.Found)
            {
                return result with { RegisteredDomain = candidate };
            }

            // A registry that answers for a host with its parent's record fails the exact-name check: try the parent.
            if (result.Outcome == WhoisOutcome.Unavailable && result.ErrorCode is not "rdap_invalid_response" and not "whois_mismatch")
            {
                return result;
            }

            first ??= result;
        }

        return first ?? new WhoisLookupResult(WhoisOutcome.Unavailable, null, "invalid_domain");
    }

    private async Task<WhoisLookupResult> LookupExactAsync(string name, CancellationToken cancellationToken)
    {
        var tld = name[(name.LastIndexOf('.') + 1)..];
        var services = await GetBootstrapAsync(cancellationToken).ConfigureAwait(false);
        if (services is null)
        {
            return new WhoisLookupResult(WhoisOutcome.Unavailable, null, "rdap_bootstrap_unavailable");
        }

        return services.TryGetValue(tld, out var baseUri)
            ? await RdapAsync(baseUri, name, cancellationToken).ConfigureAwait(false)
            : await Port43Async(name, tld, cancellationToken).ConfigureAwait(false);
    }

    private async Task<WhoisLookupResult> RdapAsync(Uri baseUri, string name, CancellationToken cancellationToken)
    {
        var (status, body) = await GetRdapAsync(new Uri(baseUri, "domain/" + Uri.EscapeDataString(name)), cancellationToken).ConfigureAwait(false);
        if (status == HttpStatusCode.NotFound)
        {
            return new WhoisLookupResult(WhoisOutcome.NotFound, null, "rdap_not_found");
        }

        if (status != HttpStatusCode.OK || body is null)
        {
            return new WhoisLookupResult(WhoisOutcome.Unavailable, null, status is null ? "rdap_unreachable" : "rdap_http_" + ((int)status).ToString(CultureInfo.InvariantCulture));
        }

        if (!RdapParser.TryParse(body, name, out var registry) || registry is null)
        {
            return new WhoisLookupResult(WhoisOutcome.Unavailable, null, "rdap_invalid_response");
        }

        // Thin registry (no registrant data): read the registrar's RDAP record for privacy, if the registry links one.
        var privacy = registry.PrivacyEnabled;
        var registrar = registry.Registrar;
        if (privacy is null && registry.RegistrarRdapLink is { } link && !string.Equals(link.Host, baseUri.Host, StringComparison.OrdinalIgnoreCase))
        {
            var (registrarStatus, registrarBody) = await GetRdapAsync(link, cancellationToken).ConfigureAwait(false);
            if (registrarStatus == HttpStatusCode.OK && registrarBody is not null
                && RdapParser.TryParse(registrarBody, name, out var fromRegistrar) && fromRegistrar is not null)
            {
                privacy = fromRegistrar.PrivacyEnabled;
                if (string.IsNullOrEmpty(registrar))
                {
                    registrar = fromRegistrar.Registrar;
                }
            }
        }

        return new WhoisLookupResult(WhoisOutcome.Found, new WhoisSnapshot(
            WhoisSource.Rdap,
            baseUri.Host,
            string.IsNullOrEmpty(registrar) ? null : registrar,
            registry.RegistrarIanaId,
            registry.RegisteredAt,
            registry.UpdatedAt,
            registry.ExpiresAt,
            registry.StatusCodes,
            registry.NameServers,
            privacy,
            registry.DnssecSigned), null);
    }

    private async Task<(HttpStatusCode? Status, byte[]? Body)> GetRdapAsync(Uri uri, CancellationToken cancellationToken)
    {
        if (uri.Scheme != Uri.UriSchemeHttps || uri.HostNameType != UriHostNameType.Dns)
        {
            return (null, null);
        }

        await ThrottleAsync(cancellationToken).ConfigureAwait(false);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/rdap+json"));
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json", 0.8));
            using var response = await httpClientFactory.CreateClient(HttpClientName)
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token)
                .ConfigureAwait(false);
            if (response.StatusCode != HttpStatusCode.OK)
            {
                return (response.StatusCode, null);
            }

            return (response.StatusCode, await OutboundSafety.ReadLimitedAsync(response.Content, MaxRdapBytes, timeout.Token).ConfigureAwait(false));
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return (null, null);
        }
    }

    /// <summary>At most one registry request per second from this process (registries rate-limit aggressively).</summary>
    private async Task ThrottleAsync(CancellationToken cancellationToken)
    {
        await RegistryGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var wait = lastRegistryCall + TimeSpan.FromSeconds(1) - timeProvider.GetUtcNow();
            if (wait > TimeSpan.Zero)
            {
                await Task.Delay(wait, cancellationToken).ConfigureAwait(false);
            }

            lastRegistryCall = timeProvider.GetUtcNow();
        }
        finally
        {
            RegistryGate.Release();
        }
    }

    /// <summary>IANA RDAP bootstrap for DNS (RFC 9224): TLD → first HTTPS base URL. Cached for 24 hours.</summary>
    private async Task<Dictionary<string, Uri>?> GetBootstrapAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        if (bootstrap is not null && now - bootstrapLoadedAt < BootstrapLifetime)
        {
            return bootstrap;
        }

        await BootstrapGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (bootstrap is not null && now - bootstrapLoadedAt < BootstrapLifetime)
            {
                return bootstrap;
            }

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(30));
            using var response = await httpClientFactory.CreateClient(HttpClientName)
                .GetAsync(new Uri("https://data.iana.org/rdap/dns.json"), HttpCompletionOption.ResponseHeadersRead, timeout.Token)
                .ConfigureAwait(false);
            if (response.StatusCode != HttpStatusCode.OK)
            {
                return bootstrap; // keep using a stale copy rather than nothing
            }

            var body = await OutboundSafety.ReadLimitedAsync(response.Content, MaxBootstrapBytes, timeout.Token).ConfigureAwait(false);
            var parsed = body is null ? null : ParseBootstrap(body);
            if (parsed is { Count: > 0 })
            {
                bootstrap = parsed;
                bootstrapLoadedAt = now;
            }

            return bootstrap;
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or JsonException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return bootstrap;
        }
        finally
        {
            BootstrapGate.Release();
        }
    }

    internal static Dictionary<string, Uri> ParseBootstrap(ReadOnlySpan<byte> json)
    {
        var result = new Dictionary<string, Uri>(StringComparer.Ordinal);
        var reader = new Utf8JsonReader(json, new JsonReaderOptions { MaxDepth = 8 });
        using var document = JsonDocument.ParseValue(ref reader);
        if (!document.RootElement.TryGetProperty("services", out var services) || services.ValueKind != JsonValueKind.Array)
        {
            return result;
        }

        foreach (var service in services.EnumerateArray())
        {
            if (service.ValueKind != JsonValueKind.Array || service.GetArrayLength() < 2
                || service[0].ValueKind != JsonValueKind.Array || service[1].ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            var url = service[1].EnumerateArray()
                .Where(u => u.ValueKind == JsonValueKind.String)
                .Select(u => Uri.TryCreate(u.GetString(), UriKind.Absolute, out var parsed) ? parsed : null)
                .FirstOrDefault(u => u is { Scheme: "https", HostNameType: UriHostNameType.Dns } && string.IsNullOrEmpty(u.UserInfo));
            if (url is null)
            {
                continue;
            }

            // Base URLs end with "/" per RFC 9224; make sure relative paths append instead of replacing.
            var baseUri = url.AbsoluteUri.EndsWith('/') ? url : new Uri(url.AbsoluteUri + "/");
            foreach (var tld in service[0].EnumerateArray())
            {
                var value = tld.ValueKind == JsonValueKind.String ? tld.GetString()?.ToLowerInvariant() : null;
                if (value is { Length: > 0 and <= 63 } && value.All(c => char.IsAsciiLetterOrDigit(c) || c == '-'))
                {
                    result.TryAdd(value, baseUri);
                }
            }
        }

        return result;
    }

    // ── Port 43 (only TLDs without RDAP) ─────────────────────────────────────────────────────────────────────

    private async Task<WhoisLookupResult> Port43Async(string name, string tld, CancellationToken cancellationToken)
    {
        var iana = await QueryPort43Async("whois.iana.org", tld, cancellationToken).ConfigureAwait(false);
        var server = iana is null ? null : WhoisTextParser.ReferralServer(iana);
        if (server is null)
        {
            return new WhoisLookupResult(WhoisOutcome.Unavailable, null, "whois_no_server");
        }

        var text = await QueryPort43Async(server, name, cancellationToken).ConfigureAwait(false);
        if (text is null)
        {
            return new WhoisLookupResult(WhoisOutcome.Unavailable, null, "whois_unreachable");
        }

        return WhoisTextParser.Parse(text, name, server);
    }

    private async Task<string?> QueryPort43Async(string server, string query, CancellationToken cancellationToken)
    {
        if (!DomainName.TryNormalize(server, out var host))
        {
            return null;
        }

        await ThrottleAsync(cancellationToken).ConfigureAwait(false);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        try
        {
            await using var stream = await OutboundSafety.ConnectPublicAsync(new DnsEndPoint(host, 43), [43], null, timeout.Token).ConfigureAwait(false);
            var request = Encoding.ASCII.GetBytes(query + "\r\n");
            await stream.WriteAsync(request, timeout.Token).ConfigureAwait(false);

            using var buffer = new MemoryStream();
            var chunk = new byte[8192];
            int read;
            while ((read = await stream.ReadAsync(chunk, timeout.Token).ConfigureAwait(false)) > 0)
            {
                if (buffer.Length + read > MaxWhoisBytes)
                {
                    return null;
                }

                buffer.Write(chunk, 0, read);
            }

            return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or SocketException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return null;
        }
    }
}

/// <summary>
/// Reads classic WHOIS text. Formats differ per registry, so only well-known labels are read and only ISO-style
/// dates are accepted; a value that cannot be read is left empty (never guessed). The text must mention the
/// domain we asked for, otherwise it is rejected.
/// </summary>
internal static class WhoisTextParser
{
    private static readonly string[] NotFoundMarkers = ["no match for", "not found", "no data found", "no entries found", "status: free", "status: available", "domain not found"];
    private static readonly string[] RegistrarLabels = ["registrar", "sponsoring registrar", "registrar name"];
    private static readonly string[] ExpiryLabels = ["registry expiry date", "registrar registration expiration date", "expiry date", "expiration date", "expires", "paid-till", "expire"];
    private static readonly string[] CreatedLabels = ["creation date", "created", "registered on", "registration time"];
    private static readonly string[] UpdatedLabels = ["updated date", "last updated", "last-update", "changed", "last modified"];
    private static readonly string[] NameServerLabels = ["name server", "nserver", "nameserver", "name servers"];
    private static readonly string[] StatusLabels = ["domain status", "status", "state"];
    private static readonly string[] RegistrantLabels = ["registrant name", "registrant organization", "registrant"];
    private static readonly string[] DateFormats =
    [
        "yyyy-MM-dd'T'HH:mm:ssK", "yyyy-MM-dd'T'HH:mm:ss.fffK", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK", "yyyy-MM-dd'T'HH:mm:ss",
        "yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd", "yyyy.MM.dd", "yyyy/MM/dd",
    ];

    public static string? ReferralServer(string ianaText)
    {
        foreach (var (key, value) in Lines(ianaText))
        {
            if (key is "whois" or "refer" && DomainName.TryNormalize(value, out var server))
            {
                return server;
            }
        }

        return null;
    }

    public static WhoisLookupResult Parse(string text, string domain, string server)
    {
        var lower = text.ToLowerInvariant();
        if (!lower.Contains(domain, StringComparison.Ordinal))
        {
            return NotFoundMarkers.Any(m => lower.Contains(m, StringComparison.Ordinal))
                ? new WhoisLookupResult(WhoisOutcome.NotFound, null, "whois_not_found")
                : new WhoisLookupResult(WhoisOutcome.Unavailable, null, "whois_mismatch");
        }

        string? registrar = null, registrant = null;
        DateTimeOffset? expires = null, created = null, updated = null;
        var nameServers = new List<string>();
        var statuses = new List<string>();
        var privacyRemark = false;

        foreach (var (key, value) in Lines(text))
        {
            if (RegistrarLabels.Contains(key))
            {
                registrar ??= OutboundSafety.CleanText(value, WhoisRecord.RegistrarMaxLength);
            }
            else if (ExpiryLabels.Contains(key))
            {
                expires ??= Date(value);
            }
            else if (CreatedLabels.Contains(key))
            {
                created ??= Date(value);
            }
            else if (UpdatedLabels.Contains(key))
            {
                updated ??= Date(value);
            }
            else if (NameServerLabels.Contains(key))
            {
                var first = value.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
                if (DomainName.TryNormalize(first, out var ns) && nameServers.Count < WhoisRecord.MaxListItems)
                {
                    nameServers.Add(ns);
                }
            }
            else if (StatusLabels.Contains(key))
            {
                var code = value.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
                if (code is { Length: > 1 and <= 40 } && code.All(char.IsAsciiLetter) && statuses.Count < WhoisRecord.MaxListItems)
                {
                    statuses.Add(char.ToLowerInvariant(code[0]) + code[1..]);
                }
            }
            else if (RegistrantLabels.Contains(key))
            {
                registrant ??= OutboundSafety.CleanText(value, 200);
            }

            if (value.Contains("redacted for privacy", StringComparison.OrdinalIgnoreCase))
            {
                privacyRemark = true;
            }
        }

        bool? privacy = privacyRemark || RdapParser.IsPrivacyText(registrant) ? true : registrant is not null ? false : null;
        return new WhoisLookupResult(WhoisOutcome.Found, new WhoisSnapshot(
            WhoisSource.Whois,
            server,
            registrar,
            null,
            created,
            updated,
            expires,
            statuses.Distinct(StringComparer.Ordinal).ToList(),
            nameServers.Distinct(StringComparer.Ordinal).ToList(),
            privacy,
            null), null);
    }

    private static IEnumerable<(string Key, string Value)> Lines(string text)
    {
        foreach (var raw in text.Split('\n').Take(2000))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line[0] is '%' or '#' or '>')
            {
                continue;
            }

            var colon = line.IndexOf(':', StringComparison.Ordinal);
            if (colon <= 0 || colon > 60)
            {
                continue;
            }

            var value = line[(colon + 1)..].Trim();
            if (value.Length is > 0 and <= 300)
            {
                yield return (line[..colon].Trim().ToLowerInvariant(), value);
            }
        }
    }

    internal static DateTimeOffset? Date(string value)
    {
        var candidate = value.Split([' ', '\t'], 2, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? value;
        foreach (var text in new[] { value.Trim(), candidate })
        {
            if (DateTimeOffset.TryParseExact(text, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var parsed)
                && parsed.Year is > 1980 and < 2200)
            {
                return parsed;
            }
        }

        return null;
    }
}
