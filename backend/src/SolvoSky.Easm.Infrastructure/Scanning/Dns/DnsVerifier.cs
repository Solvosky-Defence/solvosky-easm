using System.Net;
using System.Net.Http.Headers;

namespace SolvoSky.Easm.Infrastructure.Scanning.Dns;

internal enum DohProvider
{
    Google,
    Cloudflare,
}

/// <summary>One DNS question to one DNS-over-HTTPS provider.</summary>
internal interface IDnsOverHttps
{
    Task<DnsResponse> QueryAsync(DohProvider provider, string name, DnsRecordType type, CancellationToken cancellationToken);
}

/// <summary>
/// DNS over HTTPS to Google Public DNS and Cloudflare 1.1.1.1. HTTPS means answers cannot be spoofed on the way
/// (unlike plain UDP DNS), and two independent operators let the verifier require agreement. Fixed endpoints only.
/// </summary>
internal sealed class DohClient(IHttpClientFactory httpClientFactory) : IDnsOverHttps
{
    public const string HttpClientName = "scanner-doh";
    private const int MaxResponseBytes = 64 * 1024;
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(6);

    public async Task<DnsResponse> QueryAsync(DohProvider provider, string name, DnsRecordType type, CancellationToken cancellationToken)
    {
        var url = provider switch
        {
            DohProvider.Google => $"https://dns.google/resolve?name={Uri.EscapeDataString(name)}&type={(int)type}",
            _ => $"https://cloudflare-dns.com/dns-query?name={Uri.EscapeDataString(name)}&type={(int)type}",
        };

        for (var attempt = 1; attempt <= 2; attempt++)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(RequestTimeout);
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/dns-json"));
                using var response = await httpClientFactory.CreateClient(HttpClientName)
                    .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token)
                    .ConfigureAwait(false);
                if (response.StatusCode == HttpStatusCode.OK)
                {
                    var body = await OutboundSafety.ReadLimitedAsync(response.Content, MaxResponseBytes, timeout.Token).ConfigureAwait(false);
                    var parsed = body is null ? DnsResponse.Failed : DohParser.Parse(body);
                    if (parsed.Outcome != DnsOutcome.Error)
                    {
                        return parsed;
                    }
                }
            }
            catch (HttpRequestException)
            {
                // Network problem: retried once below, then reported as Error (never as "does not exist").
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                // Per-request timeout.
            }

            if (attempt == 1)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(500), cancellationToken).ConfigureAwait(false);
            }
        }

        return DnsResponse.Failed;
    }
}

internal enum ResolutionKind
{
    /// <summary>Both resolvers agree the name exists.</summary>
    Resolved,

    /// <summary>Both resolvers agree: the name is a CNAME to a target that does not exist.</summary>
    Dangling,

    /// <summary>Both resolvers agree the name does not exist.</summary>
    NotFound,

    /// <summary>Errors or disagreement: nothing may be concluded or stored.</summary>
    Unconfirmed,
}

internal sealed record Resolution(ResolutionKind Kind, IReadOnlyList<IPAddress> Addresses, IReadOnlyList<string> CnameChain)
{
    public static readonly Resolution Unconfirmed = new(ResolutionKind.Unconfirmed, [], []);
    public static readonly Resolution NotFound = new(ResolutionKind.NotFound, [], []);
}

internal enum RecordLookupKind
{
    /// <summary>Both resolvers returned the same record(s).</summary>
    Found,

    /// <summary>Both resolvers agree there is no such record (name missing or no record of the type).</summary>
    NoRecord,

    /// <summary>Errors or disagreement: nothing may be concluded.</summary>
    Unconfirmed,
}

/// <summary>TXT records both resolvers agree on, and the CNAME chain that led to them (e.g. a DKIM key hosted elsewhere).</summary>
internal sealed record TextLookup(RecordLookupKind Kind, IReadOnlyList<string> Records, IReadOnlyList<string> CnameChain)
{
    public static readonly TextLookup Unconfirmed = new(RecordLookupKind.Unconfirmed, [], []);
    public static readonly TextLookup NoRecord = new(RecordLookupKind.NoRecord, [], []);
}

/// <summary>An MX host and its preference; <see cref="DohParser.NullMx"/> means the domain accepts no email.</summary>
internal sealed record MxHost(string Host, int Preference);

internal sealed record MxLookup(RecordLookupKind Kind, IReadOnlyList<MxHost> Hosts)
{
    public static readonly MxLookup Unconfirmed = new(RecordLookupKind.Unconfirmed, []);
    public static readonly MxLookup NoRecord = new(RecordLookupKind.NoRecord, []);
}

/// <summary>
/// Proof rule for every name the scanner stores: the name must be confirmed by BOTH independent resolvers.
/// Any error or disagreement gives <see cref="ResolutionKind.Unconfirmed"/>, which is never stored as a new asset and
/// never marks a known asset as gone. Calls are paced by the scan's DNS pacer.
/// </summary>
internal sealed class DnsVerifier(IDnsOverHttps doh, Pacer pacer)
{
    public async Task<Resolution> ResolveAsync(string name, CancellationToken cancellationToken)
    {
        var resolution = await ResolveTypeAsync(name, DnsRecordType.A, cancellationToken).ConfigureAwait(false);

        // Name exists on both but has no IPv4 address: try IPv6 before concluding "exists without address".
        if (resolution is { Kind: ResolutionKind.Resolved, Addresses.Count: 0 })
        {
            var v6 = await ResolveTypeAsync(name, DnsRecordType.AAAA, cancellationToken).ConfigureAwait(false);
            if (v6.Kind == ResolutionKind.Resolved)
            {
                return v6 with { CnameChain = v6.CnameChain.Count > 0 ? v6.CnameChain : resolution.CnameChain };
            }
        }

        return resolution;
    }

    /// <summary>Host names in MX or NS records that BOTH resolvers return.</summary>
    public async Task<IReadOnlyList<string>> LookupNamesAsync(string name, DnsRecordType type, CancellationToken cancellationToken)
    {
        var (first, second) = await QueryBothAsync(name, type, cancellationToken).ConfigureAwait(false);
        if (first.Outcome != DnsOutcome.NoError || second.Outcome != DnsOutcome.NoError)
        {
            return [];
        }

        var a = first.Answers.Where(x => x.Type == type).Select(x => x.Data).ToHashSet(StringComparer.Ordinal);
        return second.Answers.Where(x => x.Type == type && a.Contains(x.Data)).Select(x => x.Data).Distinct(StringComparer.Ordinal).ToList();
    }

    private async Task<Resolution> ResolveTypeAsync(string name, DnsRecordType type, CancellationToken cancellationToken)
    {
        var (first, second) = await QueryBothAsync(name, type, cancellationToken).ConfigureAwait(false);
        return Classify(name, type, first, second);
    }

    /// <summary>The agreement rule, separated for unit tests.</summary>
    internal static Resolution Classify(string name, DnsRecordType type, DnsResponse first, DnsResponse second)
    {
        if (first.Outcome == DnsOutcome.Error || second.Outcome == DnsOutcome.Error)
        {
            return Resolution.Unconfirmed;
        }

        var firstChain = DohParser.CnameChain(name, first.Answers);
        var secondChain = DohParser.CnameChain(name, second.Answers);

        if (first.Outcome == DnsOutcome.NoError && second.Outcome == DnsOutcome.NoError)
        {
            var addresses = first.Answers.Concat(second.Answers)
                .Where(a => a.Type == type)
                .Select(a => a.Data)
                .Distinct(StringComparer.Ordinal)
                .Select(IPAddress.Parse)
                .ToList();
            return new Resolution(ResolutionKind.Resolved, addresses, firstChain.Count >= secondChain.Count ? firstChain : secondChain);
        }

        if (first.Outcome == DnsOutcome.NxDomain && second.Outcome == DnsOutcome.NxDomain)
        {
            // NXDOMAIN together with a CNAME = the alias points to a name that does not exist. Both must show the
            // same final target, otherwise it is not proven.
            if (firstChain.Count > 0 && secondChain.Count > 0 && string.Equals(firstChain[^1], secondChain[^1], StringComparison.Ordinal))
            {
                return new Resolution(ResolutionKind.Dangling, [], firstChain);
            }

            return firstChain.Count == 0 && secondChain.Count == 0 ? Resolution.NotFound : Resolution.Unconfirmed;
        }

        return Resolution.Unconfirmed;
    }

    /// <summary>TXT records of a name that BOTH resolvers return (CNAMEs are followed by the resolvers).</summary>
    public async Task<TextLookup> LookupTextAsync(string name, CancellationToken cancellationToken)
    {
        var (first, second) = await QueryBothAsync(name, DnsRecordType.TXT, cancellationToken).ConfigureAwait(false);
        if (first.Outcome == DnsOutcome.Error || second.Outcome == DnsOutcome.Error || first.Outcome != second.Outcome)
        {
            return TextLookup.Unconfirmed;
        }

        var a = first.Answers.Where(x => x.Type == DnsRecordType.TXT).Select(x => x.Data).ToList();
        var b = second.Answers.Where(x => x.Type == DnsRecordType.TXT).Select(x => x.Data).ToHashSet(StringComparer.Ordinal);
        var agreed = a.Where(b.Contains).Distinct(StringComparer.Ordinal).ToList();
        if (agreed.Count == 0)
        {
            return a.Count == 0 && b.Count == 0 ? TextLookup.NoRecord : TextLookup.Unconfirmed;
        }

        var chain = DohParser.CnameChain(name, first.Answers);
        return new TextLookup(RecordLookupKind.Found, agreed, chain);
    }

    /// <summary>MX hosts (with preference) that BOTH resolvers return, most preferred first.</summary>
    public async Task<MxLookup> LookupMxAsync(string domain, CancellationToken cancellationToken)
    {
        var (first, second) = await QueryBothAsync(domain, DnsRecordType.MX, cancellationToken).ConfigureAwait(false);
        if (first.Outcome == DnsOutcome.Error || second.Outcome == DnsOutcome.Error || first.Outcome != second.Outcome)
        {
            return MxLookup.Unconfirmed;
        }

        static IEnumerable<MxHost> Hosts(DnsResponse r) =>
            r.Answers.Where(x => x.Type == DnsRecordType.MX).Select(x => new MxHost(x.Data, x.Preference ?? 0));

        var b = Hosts(second).ToHashSet();
        var agreed = Hosts(first).Where(b.Contains).Distinct().OrderBy(h => h.Preference).ThenBy(h => h.Host, StringComparer.Ordinal).ToList();
        if (agreed.Count == 0)
        {
            return Hosts(first).Any() || b.Count > 0 ? MxLookup.Unconfirmed : MxLookup.NoRecord;
        }

        return new MxLookup(RecordLookupKind.Found, agreed);
    }

    private async Task<(DnsResponse First, DnsResponse Second)> QueryBothAsync(string name, DnsRecordType type, CancellationToken cancellationToken)
    {
        await pacer.WaitAsync(cancellationToken).ConfigureAwait(false);
        var google = doh.QueryAsync(DohProvider.Google, name, type, cancellationToken);
        var cloudflare = doh.QueryAsync(DohProvider.Cloudflare, name, type, cancellationToken);
        await Task.WhenAll(google, cloudflare).ConfigureAwait(false);
        return (await google.ConfigureAwait(false), await cloudflare.ConfigureAwait(false));
    }
}