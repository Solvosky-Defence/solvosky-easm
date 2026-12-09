using System.Globalization;
using System.Net;
using System.Net.Sockets;

using SolvoSky.Easm.Infrastructure.Scanning.Dns;

namespace SolvoSky.Easm.Infrastructure.Modules.RepuTrac.IpReputation;

/// <summary>How much a listing says about an address.</summary>
internal enum ListImpact
{
    /// <summary>Policy only (e.g. Spamhaus PBL: an end-user range that should not send mail directly) – not a bad sign.</summary>
    Info,

    /// <summary>A spam list run by volunteers or with automatic listing (SpamCop, PSBL).</summary>
    Minor,

    /// <summary>A manual or exploit listing on a list most mail servers enforce (Spamhaus SBL, CSS, XBL).</summary>
    Major,

    /// <summary>A hijacked network or a botnet command server (Spamhaus DROP, Feodo Tracker).</summary>
    Critical,
}

internal enum ZoneAnswer
{
    Listed,
    NotListed,

    /// <summary>No usable answer: DNS error, a refusal code (127.255.255.x) or an answer outside 127.0.0.0/8.</summary>
    Unavailable,
}

/// <summary>One reason a list gives for an address (decoded from its 127.0.0.x answer).</summary>
internal sealed record BlocklistHit(string Category, ListImpact Impact, string Code);

/// <summary>The answer of one list for one address.</summary>
internal sealed record BlocklistResult(ZoneAnswer Answer, IReadOnlyList<BlocklistHit> Hits)
{
    public static readonly BlocklistResult NotListed = new(ZoneAnswer.NotListed, []);
    public static readonly BlocklistResult Unavailable = new(ZoneAnswer.Unavailable, []);
}

/// <param name="Zone">The zone queried. For Spamhaus it contains the DQS key and must never be shown or stored.</param>
/// <param name="DisplayZone">The zone as shown in the evidence (without any key).</param>
internal sealed record DnsBlocklist(string Name, string Zone, string DisplayZone, bool Spamhaus, string RemovalUrl);

/// <summary>
/// DNS blocklists (DNSBL, RFC 5782): the address's octets reversed in front of the list's zone, asked as an A record –
/// an answer in 127.0.0.0/8 means listed, "does not exist" means not listed. Every zone is checked once per scan with
/// its test entry 127.0.0.2 (always listed); a list that does not answer that test is skipped for the scan, so a
/// refused or broken list is never read as "clean". IPv4 only: the lists used here publish no IPv6 data.
/// </summary>
internal static class Blocklists
{
    /// <summary>Lists checked: two free community lists, and Spamhaus ZEN when a DQS key is configured.</summary>
    public static IReadOnlyList<DnsBlocklist> For(string? spamhausDqsKey)
    {
        var lists = new List<DnsBlocklist>
        {
            new("SpamCop", "bl.spamcop.net", "bl.spamcop.net", false, "https://www.spamcop.net/bl.shtml"),
            new("PSBL", "psbl.surriel.com", "psbl.surriel.com", false, "https://psbl.org/"),
        };
        if (ValidDqsKey(spamhausDqsKey) is { } key)
        {
            lists.Insert(0, new DnsBlocklist("Spamhaus ZEN", $"{key}.zen.dq.spamhaus.net", "zen.dq.spamhaus.net", true, "https://check.spamhaus.org/"));
        }

        return lists;
    }

    /// <summary>A DQS key is letters and digits only (it becomes a DNS label); anything else is not used.</summary>
    internal static string? ValidDqsKey(string? key)
    {
        var value = key?.Trim().ToLowerInvariant();
        return value is { Length: >= 8 and <= 63 } && value.All(char.IsAsciiLetterOrDigit) ? value : null;
    }

    /// <summary>The name to ask for an IPv4 address (1.2.3.4 → 4.3.2.1.zone); null for IPv6.</summary>
    public static string? QueryName(IPAddress address, string zone)
    {
        ArgumentNullException.ThrowIfNull(address);
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (address.AddressFamily != AddressFamily.InterNetwork)
        {
            return null;
        }

        var bytes = address.GetAddressBytes();
        return string.Create(CultureInfo.InvariantCulture, $"{bytes[3]}.{bytes[2]}.{bytes[1]}.{bytes[0]}.{zone}");
    }

    /// <summary>The test entry every list keeps listed (127.0.0.2).</summary>
    public static string TestName(string zone) => "2.0.0.127." + zone;

    /// <summary>Reads a list's answer: listed (with the decoded reasons), not listed, or unavailable.</summary>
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

        // 127.255.255.x: the list refused the query (public resolver, over quota, bad key). Anything outside
        // 127.0.0.0/8 is a hijacked or wildcard answer. Neither may be read as a listing.
        if (codes.Any(c => c[0] != 127 || (c[1] == 255 && c[2] == 255)))
        {
            return BlocklistResult.Unavailable;
        }

        var hits = codes
            .Select(c => Decode(list, c))
            .DistinctBy(h => h.Code)
            .ToList();
        return new BlocklistResult(ZoneAnswer.Listed, hits);
    }

    /// <summary>Spamhaus return codes (ZEN); other lists answer 127.0.0.2 for "listed".</summary>
    private static BlocklistHit Decode(DnsBlocklist list, byte[] code)
    {
        var text = string.Join('.', code.Select(b => b.ToString(CultureInfo.InvariantCulture)));
        if (!list.Spamhaus)
        {
            return new BlocklistHit("Spam source", ListImpact.Minor, text);
        }

        return (code[1], code[2], code[3]) switch
        {
            (0, 0, 2) => new BlocklistHit("SBL – spam or abuse source (manual listing)", ListImpact.Major, text),
            (0, 0, 3) => new BlocklistHit("SBL CSS – low-reputation sender", ListImpact.Major, text),
            (0, 0, >= 4 and <= 7) => new BlocklistHit("XBL – infected or exploited host", ListImpact.Major, text),
            (0, 0, 9) => new BlocklistHit("DROP – hijacked or criminal network", ListImpact.Critical, text),
            (0, 0, 10 or 11) => new BlocklistHit("PBL – end-user range, should not send mail directly", ListImpact.Info, text),
            _ => new BlocklistHit("Listed", ListImpact.Major, text),
        };
    }
}