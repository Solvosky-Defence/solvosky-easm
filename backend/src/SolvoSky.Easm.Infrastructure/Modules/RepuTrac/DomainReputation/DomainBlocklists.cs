using System.Globalization;
using System.Net;

using SolvoSky.Easm.Infrastructure.Modules.RepuTrac.IpReputation;
using SolvoSky.Easm.Infrastructure.Scanning.Dns;

namespace SolvoSky.Easm.Infrastructure.Modules.RepuTrac.DomainReputation;

/// <summary>
/// Domain blocklists (RFC 5782 "RHSBL"): the domain name in front of the list's zone, asked as an A record – an answer
/// in 127.0.0.0/8 means listed, "does not exist" means not listed. Each list is checked once per scan with its
/// permanent test entry; a list that does not answer it is skipped for the scan, so a refused list is never read as
/// "clean". Spamhaus DBL needs a DQS key (public resolvers are refused); SURBL is free for low volumes and answers
/// 127.0.0.1 when it refuses a resolver, which is read as "not checked".
/// </summary>
internal static class DomainBlocklists
{
    public const string SpamhausDbl = "Spamhaus DBL";
    public const string Surbl = "SURBL";

    public static IReadOnlyList<DnsBlocklist> For(string? spamhausDqsKey)
    {
        var lists = new List<DnsBlocklist>
        {
            new(Surbl, "multi.surbl.org", "multi.surbl.org", false, "https://surbl.org/surbl-analysis"),
        };
        if (Blocklists.ValidDqsKey(spamhausDqsKey) is { } key)
        {
            lists.Insert(0, new DnsBlocklist(SpamhausDbl, $"{key}.dbl.dq.spamhaus.net", "dbl.dq.spamhaus.net", true, "https://check.spamhaus.org/"));
        }

        return lists;
    }

    /// <summary>The name to ask: the domain in front of the zone.</summary>
    public static string QueryName(string domain, string zone) => $"{domain.Trim().TrimEnd('.').ToLowerInvariant()}.{zone}";

    /// <summary>The permanent test entry of each list (always listed).</summary>
    public static string TestName(DnsBlocklist list) => list.Spamhaus ? $"dbltest.com.{list.Zone}" : $"test.surbl.org.{list.Zone}";

    public static BlocklistResult Interpret(DnsBlocklist list, DnsResponse response)
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(response);
        if (response.Outcome == DnsOutcome.Error)
        {
            return BlocklistResult.Unavailable;
        }

        if (response.Outcome == DnsOutcome.NxDomain)
        {
            return BlocklistResult.NotListed;
        }

        var codes = response.Answers
            .Where(a => a.Type == DnsRecordType.A)
            .Select(a => IPAddress.Parse(a.Data).GetAddressBytes())
            .ToList();
        if (codes.Count == 0)
        {
            return BlocklistResult.NotListed;
        }

        // Spamhaus errors (127.255.255.x, 127.0.1.255 "IP query"), SURBL "blocked" (127.0.0.1) and anything outside
        // 127.0.0.0/8 are never a listing.
        if (codes.Any(c => c[0] != 127 || (c[1] == 255 && c[2] == 255)
            || (list.Spamhaus && !(c[1] == 0 && c[2] == 1 && c[3] != 255))
            || (!list.Spamhaus && c[1] == 0 && c[2] == 0 && c[3] == 1)))
        {
            return BlocklistResult.Unavailable;
        }

        var hits = codes.SelectMany(c => Decode(list, c)).DistinctBy(h => (h.Code, h.Category)).ToList();
        return hits.Count == 0 ? BlocklistResult.NotListed : new BlocklistResult(ZoneAnswer.Listed, hits);
    }

    private static IEnumerable<BlocklistHit> Decode(DnsBlocklist list, byte[] code)
    {
        var text = string.Join('.', code.Select(b => b.ToString(CultureInfo.InvariantCulture)));
        if (list.Spamhaus)
        {
            yield return code[3] switch
            {
                2 => new BlocklistHit("Low-reputation (spam) domain", ListImpact.Major, text),
                4 => new BlocklistHit("Phishing domain", ListImpact.Critical, text),
                5 => new BlocklistHit("Malware domain", ListImpact.Critical, text),
                6 => new BlocklistHit("Botnet command-and-control domain", ListImpact.Critical, text),
                102 => new BlocklistHit("Legitimate site abused for spam (compromised)", ListImpact.Major, text),
                103 => new BlocklistHit("Legitimate site abused as a spam redirector (compromised)", ListImpact.Major, text),
                104 => new BlocklistHit("Legitimate site abused for phishing (compromised)", ListImpact.Critical, text),
                105 => new BlocklistHit("Legitimate site abused for malware (compromised)", ListImpact.Critical, text),
                106 => new BlocklistHit("Legitimate site abused for botnet C&C (compromised)", ListImpact.Critical, text),
                _ => new BlocklistHit("Listed", ListImpact.Major, text),
            };
            yield break;
        }

        // SURBL multi: one bit per source list.
        var bits = code[3];
        if ((bits & 8) != 0)
        {
            yield return new BlocklistHit("Phishing (PH)", ListImpact.Critical, text);
        }

        if ((bits & 16) != 0)
        {
            yield return new BlocklistHit("Malware (MW)", ListImpact.Critical, text);
        }

        if ((bits & 32) != 0)
        {
            yield return new BlocklistHit("Abuse / spam (ABUSE)", ListImpact.Major, text);
        }

        if ((bits & 64) != 0)
        {
            yield return new BlocklistHit("Cracked or compromised site (CR)", ListImpact.Major, text);
        }

        if ((bits & 6) != 0)
        {
            yield return new BlocklistHit("Spam (legacy list)", ListImpact.Minor, text);
        }
    }
}