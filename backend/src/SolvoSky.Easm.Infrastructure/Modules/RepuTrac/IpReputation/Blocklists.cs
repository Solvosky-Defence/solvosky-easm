using System.Globalization;
using System.Net;
using System.Net.Sockets;

using SolvoSky.Easm.Infrastructure.Scanning.Dns;

namespace SolvoSky.Easm.Infrastructure.Modules.RepuTrac.IpReputation;

/// <summary>How much a listing says about an address.</summary>
internal enum ListImpact
{
    /// <summary>
    /// Says nothing bad about this address: a policy (Spamhaus PBL, an end-user range) or a listing of a whole network,
    /// provider or country (UCEPROTECT Level 2 / 3, the South Korean list). Shown as a network listing, never counted.
    /// </summary>
    Info,

    /// <summary>A spam list run by volunteers or with automatic listing (SpamCop, Barracuda, DroneBL …).</summary>
    Minor,

    /// <summary>A manual or exploit listing on a list most mail servers enforce (Spamhaus SBL, CSS, XBL).</summary>
    Major,

    /// <summary>A hijacked network or a botnet command server (Spamhaus DROP, Feodo Tracker).</summary>
    Critical,
}

/// <summary>The kinds of bad activity a listing can mean.</summary>
[Flags]
internal enum Threat
{
    None = 0,
    Spam = 1,
    Attack = 2,
    Malware = 4,
}

internal enum ZoneAnswer
{
    Listed,
    NotListed,

    /// <summary>No usable answer: DNS error, a refusal code (127.255.255.x) or an answer outside 127.0.0.0/8.</summary>
    Unavailable,
}

/// <summary>One reason a list gives for an address (decoded from its 127.0.0.x answer).</summary>
/// <param name="Category">The issue in plain words, shown to the customer.</param>
internal sealed record BlocklistHit(string Category, ListImpact Impact, string Code, Threat Threat = Threat.Spam);

/// <summary>The answer of one list for one address.</summary>
internal sealed record BlocklistResult(ZoneAnswer Answer, IReadOnlyList<BlocklistHit> Hits)
{
    public static readonly BlocklistResult NotListed = new(ZoneAnswer.NotListed, []);
    public static readonly BlocklistResult Unavailable = new(ZoneAnswer.Unavailable, []);
}

/// <param name="Zone">The zone queried. For Spamhaus it contains the DQS key and must never be shown or stored.</param>
/// <param name="DisplayZone">The zone as shown in the evidence (without any key).</param>
internal sealed record DnsBlocklist(string Name, string Zone, string DisplayZone, bool Spamhaus, string RemovalUrl)
{
    /// <summary>What a listing means, for answers without an entry in <see cref="Codes"/>.</summary>
    public string Category { get; init; } = "Source of spam or unwanted traffic";

    public ListImpact Impact { get; init; } = ListImpact.Minor;

    /// <summary>Meaning of the last number of the answer (127.0.0.x), for lists whose answers differ.</summary>
    public IReadOnlyDictionary<int, (string Category, ListImpact Impact, Threat Threat)>? Codes { get; init; }

    /// <summary>What to do about a listing that does not accuse the address itself.</summary>
    public string NetworkAdvice { get; init; } = "No action needed for a web server. A mail server here should send through your mail provider.";

    /// <summary>False: answers that do not accuse the address say too little to be shown (SPFBL "no mail server here").</summary>
    public bool ShowNetworkListing { get; init; } = true;

    /// <summary>The kinds of activity this list reports; its answer says nothing about the others.</summary>
    public Threat Covers { get; init; } = Threat.Spam;

    /// <summary>False: the list publishes no test entry (127.0.0.2); its name servers are looked up instead.</summary>
    public bool HasTestEntry { get; init; } = true;
}

/// <summary>
/// DNS blocklists (DNSBL, RFC 5782): the address's octets reversed in front of the list's zone, asked as an A record –
/// an answer in 127.0.0.0/8 means listed, "does not exist" means not listed. Every zone is checked once per scan with
/// its test entries: 127.0.0.2 must be listed, so a refused or broken list is never read as "clean", and 127.0.0.1 must
/// not be, so a closed list that answers "listed" to everything is never believed. A list that fails is skipped for the
/// scan. IPv4 only: the lists used here publish no IPv6 data.
/// <para>
/// Only lists that answered both tests through the two resolvers the scanner uses, with real data, are here (checked
/// 2026-12-10). Closed lists (SORBS, NiX Spam, WPBL, inps.de …) and lists that refuse public resolvers (SpamRATS) are
/// left out on purpose: they would always say "not listed". The full table is in docs/scanning.md.
/// </para>
/// </summary>
internal static class Blocklists
{
    private const string ProviderAdvice = "This address itself is not accused: other addresses of the same provider send spam. Only e-mail sent from this address can be affected; if it is, ask the provider to clean up its network or send through a mail service. Do not pay for a faster removal.";

    /// <summary>The free public lists.</summary>
    private static readonly DnsBlocklist[] Public =
    [
        List("SpamCop", "bl.spamcop.net", "https://www.spamcop.net/bl.shtml"),
        List("PSBL", "psbl.surriel.com", "https://psbl.org/"),
        List("Barracuda", "b.barracudacentral.org", "https://www.barracudacentral.org/rbl/removal-request"),
        List("UCEPROTECT Level 1", "dnsbl-1.uceprotect.net", "https://www.uceprotect.net/en/rblcheck.php"),
        List("UCEPROTECT Level 2", "dnsbl-2.uceprotect.net", "https://www.uceprotect.net/en/rblcheck.php") with
        {
            Category = "Other addresses in this network range send spam",
            Impact = ListImpact.Info,
            NetworkAdvice = ProviderAdvice,
        },
        List("UCEPROTECT Level 3", "dnsbl-3.uceprotect.net", "https://www.uceprotect.net/en/rblcheck.php") with
        {
            Category = "The whole provider is listed because other addresses of it send spam",
            Impact = ListImpact.Info,
            NetworkAdvice = ProviderAdvice,
        },
        List("Backscatterer", "ips.backscatterer.org", "https://www.backscatterer.org/") with
        {
            Category = "Mail server sends bounces or sender checks to strangers (backscatter)",
        },
        List("DroneBL", "dnsbl.dronebl.org", "https://dronebl.org/lookup") with
        {
            Category = "Abused or infected host",
            Covers = Threat.Attack | Threat.Malware,
            Codes = new Dictionary<int, (string, ListImpact, Threat)>
            {
                [1] = ("Test entry", ListImpact.Info, Threat.Attack), // DroneBL answers its test entry with 127.0.0.1
                [2] = ("Sample entry", ListImpact.Info, Threat.Attack),
                [3] = ("IRC spam drone", ListImpact.Minor, Threat.Malware),
                [6] = ("Worm or spambot", ListImpact.Minor, Threat.Malware),
                [7] = ("DDoS drone", ListImpact.Minor, Threat.Malware),
                [8] = ("Open SOCKS proxy", ListImpact.Minor, Threat.Attack),
                [9] = ("Open HTTP proxy", ListImpact.Minor, Threat.Attack),
                [10] = ("Proxy chain", ListImpact.Minor, Threat.Attack),
                [11] = ("Web page proxy", ListImpact.Minor, Threat.Attack),
                [12] = ("Open DNS resolver", ListImpact.Minor, Threat.Attack),
                [13] = ("Password guessing (brute force)", ListImpact.Minor, Threat.Attack),
                [14] = ("Open Wingate proxy", ListImpact.Minor, Threat.Attack),
                [15] = ("Compromised router or gateway", ListImpact.Minor, Threat.Malware),
                [16] = ("Autorooting worm", ListImpact.Minor, Threat.Malware),
                [17] = ("Botnet address (detected automatically)", ListImpact.Minor, Threat.Malware),
            },
        },
        List("SPFBL", "dnsbl.spfbl.net", "https://matrix.spfbl.net/") with
        {
            // Only .2 is a bad reputation. .4 is every address without a mail server, GitHub's and Microsoft's included.
            Category = "Listed without a known reason",
            Impact = ListImpact.Info,
            ShowNetworkListing = false,
            Codes = new Dictionary<int, (string, ListImpact, Threat)>
            {
                [2] = ("Bad reputation confirmed by complaints", ListImpact.Minor, Threat.Spam),
                [3] = ("Suspected or wrongly configured mail server", ListImpact.Info, Threat.Spam),
                [4] = ("No mail server found at this address", ListImpact.Info, Threat.Spam),
                [5] = ("Network whose abuse contact does not respond", ListImpact.Info, Threat.Spam),
            },
        },
        List("Mailspike", "z.mailspike.net", "https://mailspike.org/"),
        List("s5h.net", "all.s5h.net", "http://s5h.net/rbl"),
        List("Anonmails", "spam.dnsbl.anonmails.de", "https://anonmails.de/dnsbl.php"),
        List("SINGULARis", "singular.ttk.pte.hu", "http://singular.ttk.pte.hu/en/"),
        List("Fabel Spamsources", "spamsources.fabel.dk", "https://www.spamsources.fabel.dk/"),
        List("Digibase Spambot", "spambot.bls.digibase.ca", "https://multirbl.valli.org/detail/spambot.bls.digibase.ca.html"),
        List("ImproWare Spam", "spamrbl.imp.ch", "http://antispam.imp.ch/") with
        {
            Category = "Contacted a spam trap",
            HasTestEntry = false,
        },
        List("South Korean networks", "korea.services.net", "http://korea.services.net/") with
        {
            Category = "The address range belongs to a South Korean network (the list contains good and bad ones)",
            Impact = ListImpact.Info,
            NetworkAdvice = "No action needed.",
        },
    ];

    private static DnsBlocklist List(string name, string zone, string removalUrl) => new(name, zone, zone, false, removalUrl);

    /// <summary>Lists checked: the free public lists, and Spamhaus ZEN first when a DQS key is configured.</summary>
    public static IReadOnlyList<DnsBlocklist> For(string? spamhausDqsKey)
    {
        var lists = new List<DnsBlocklist>(Public);
        if (ValidDqsKey(spamhausDqsKey) is { } key)
        {
            lists.Insert(0, new DnsBlocklist("Spamhaus ZEN", $"{key}.zen.dq.spamhaus.net", "zen.dq.spamhaus.net", true, "https://check.spamhaus.org/")
            {
                Covers = Threat.Spam | Threat.Attack | Threat.Malware,
            });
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

    /// <summary>The address no list may contain (127.0.0.1, RFC 5782).</summary>
    public static string ControlName(string zone) => "1.0.0.127." + zone;

    /// <summary>
    /// Whether a list can be believed: its test entry is listed (or, for a list without one, its name servers answer)
    /// and the control address is not listed.
    /// </summary>
    public static bool IsWorking(DnsBlocklist list, DnsResponse test, DnsResponse control)
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(test);
        var alive = list.HasTestEntry
            ? Interpret(list, test).Answer == ZoneAnswer.Listed
            : test.Outcome == DnsOutcome.NoError && test.Answers.Any(a => a.Type == DnsRecordType.NS);
        return alive && Interpret(list, control).Answer != ZoneAnswer.Listed;
    }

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
        // 127.0.0.0/8 is a hijacked or wildcard answer. 127.0.0.1 is how some lists refuse a resolver (DroneBL alone
        // gives it a meaning). None of them may be read as a listing.
        if (codes.Any(c => c[0] != 127 || (c[1] == 255 && c[2] == 255) || (IsLoopback(c) && list.Codes?.ContainsKey(1) != true)))
        {
            return BlocklistResult.Unavailable;
        }

        var hits = codes
            .Select(c => Decode(list, c))
            .DistinctBy(h => h.Code)
            .ToList();
        return new BlocklistResult(ZoneAnswer.Listed, hits);
    }

    private static bool IsLoopback(byte[] code) => code is [127, 0, 0, 1];

    /// <summary>Spamhaus return codes (ZEN); other lists by their own codes, or the list's general meaning.</summary>
    private static BlocklistHit Decode(DnsBlocklist list, byte[] code)
    {
        var text = string.Join('.', code.Select(b => b.ToString(CultureInfo.InvariantCulture)));
        if (!list.Spamhaus)
        {
            return code is [127, 0, 0, _] && list.Codes is { } meanings && meanings.TryGetValue(code[3], out var meaning)
                ? new BlocklistHit(meaning.Category, meaning.Impact, text, meaning.Threat)
                : new BlocklistHit(list.Category, list.Impact, text);
        }

        return (code[1], code[2], code[3]) switch
        {
            (0, 0, 2) => new BlocklistHit("Known spam or abuse source", ListImpact.Major, text),
            (0, 0, 3) => new BlocklistHit("Low-reputation mail sender", ListImpact.Major, text),
            (0, 0, >= 4 and <= 7) => new BlocklistHit("Infected or exploited host", ListImpact.Major, text, Threat.Malware),
            (0, 0, 9) => new BlocklistHit("Hijacked or criminal network", ListImpact.Critical, text, Threat.Attack),
            (0, 0, 10 or 11) => new BlocklistHit("End-user address range, should not send mail directly", ListImpact.Info, text),
            _ => new BlocklistHit("Listed", ListImpact.Major, text),
        };
    }
}