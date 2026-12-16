using SolvoSky.Easm.Domain.Results;

namespace SolvoSky.Easm.Infrastructure.Scanning.Dns;

/// <summary>
/// Reads the public DNS records of one host for the asset page (A, AAAA, MX, CNAME, NS, TXT, CAA, SOA, with TTL),
/// through the same fixed DNS-over-HTTPS resolvers as the rest of the scan engine. Google is asked first and
/// Cloudflare only for a type Google could not answer. Returns null when no type could be answered at all, so the
/// records stored from an earlier scan are kept rather than wiped.
/// </summary>
internal static class DnsRecordCollector
{
    private static readonly DnsRecordType[] Types =
    [
        DnsRecordType.A,
        DnsRecordType.AAAA,
        DnsRecordType.MX,
        DnsRecordType.CNAME,
        DnsRecordType.NS,
        DnsRecordType.TXT,
        DnsRecordType.CAA,
        DnsRecordType.SOA,
    ];

    public static async Task<IReadOnlyList<DnsRecordEntry>?> CollectAsync(IDnsOverHttps doh, string host, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(doh);
        ArgumentException.ThrowIfNullOrWhiteSpace(host);

        var records = new List<DnsRecordEntry>();
        var answered = 0;
        foreach (var type in Types)
        {
            var response = await doh.QueryAsync(DohProvider.Google, host, type, cancellationToken).ConfigureAwait(false);
            if (response.Outcome == DnsOutcome.Error)
            {
                response = await doh.QueryAsync(DohProvider.Cloudflare, host, type, cancellationToken).ConfigureAwait(false);
            }

            if (response.Outcome == DnsOutcome.Error)
            {
                continue;
            }

            answered++;
            records.AddRange(response.Answers
                .Where(a => a.Type == type)
                .Select(a => new DnsRecordEntry(type.ToString(), RelativeName(a.Name, host), Value(a), a.Ttl)));
        }

        return answered == 0 ? null : DnsRecordSet.Clean(records);
    }

    /// <summary>"@" for the host itself, "www" for www.bank.in under bank.in, the full name otherwise.</summary>
    public static string RelativeName(string name, string host)
    {
        if (string.Equals(name, host, StringComparison.Ordinal))
        {
            return "@";
        }

        return name.EndsWith($".{host}", StringComparison.Ordinal) ? name[..^(host.Length + 1)] : name;
    }

    /// <summary>MX records show their preference in front of the mail server, as in a zone file.</summary>
    private static string Value(DnsAnswer answer) =>
        answer.Type == DnsRecordType.MX && answer.Preference is { } preference ? $"{preference} {answer.Data}" : answer.Data;
}