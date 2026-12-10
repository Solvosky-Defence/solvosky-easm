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

    /// <summary>The kind of activity a listing means, for answers without an entry in <see cref="Codes"/>.</summary>
    public Threat Threat { get; init; } = Threat.Spam;

    /// <summary>How a listing that is never counted is named in the results, and why it is not counted.</summary>
    public string LowImpactStatus { get; init; } = "Network listed";

    /// <summary>What to do about a listing that does not accuse the address itself.</summary>
    public string NetworkAdvice { get; init; } = "No action needed for a web server. A mail server here should send through your mail provider.";

    /// <summary>False: answers that do not accuse the address say too little to be shown (SPFBL "no mail server here").</summary>
    public bool ShowNetworkListing { get; init; } = true;

    /// <summary>The kinds of activity this list reports; its answer says nothing about the others.</summary>
    public Threat Covers { get; init; } = Threat.Spam;

    /// <summary>False: the list publishes no test entry (127.0.0.2); its name servers are looked up instead.</summary>
    public bool HasTestEntry { get; init; } = true;

    /// <summary>
    /// True: there is no way to test that the list is alive, so only a listing is believed. "Not listed" is read as
    /// "no answer" and the list is then not counted among the checked ones.
    /// </summary>
    public bool OnlyListingsCount { get; init; }
}

/// <summary>
/// DNS blocklists (DNSBL, RFC 5782): the address's octets reversed in front of the list's zone, asked as an A record –
/// an answer in 127.0.0.0/8 means listed, "does not exist" means not listed. Every zone is checked once per scan with
/// its test entries: 127.0.0.2 must be listed, so a refused or broken list is never read as "clean", and 127.0.0.1 must
/// not be, so a closed list that answers "listed" to everything is never believed. A list that fails is skipped for the
/// scan. IPv4 only: the lists used here publish no IPv6 data.
/// <para>
/// Only lists that answered through the two resolvers the scanner uses, with real data, are here (checked 2026-12-10
/// against the lists of two public checkers: scripts/check-blocklists.ps1 shows the comparison). Closed lists (SORBS, NiX Spam, WPBL, inps.de …) and lists that refuse public resolvers (SpamRATS) are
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
        List("Mailspike", "bl.mailspike.net", "https://mailspike.org/") with
        {
            // Holds z.mailspike.net (.2) and the bad end of rep.mailspike.net (.10 worst – .12 bad, .13 suspicious).
            Codes = new Dictionary<int, (string, ListImpact, Threat)>
            {
                [2] = ("Source of spam or unwanted traffic", ListImpact.Minor, Threat.Spam),
                [10] = ("Worst mail reputation", ListImpact.Minor, Threat.Spam),
                [11] = ("Very bad mail reputation", ListImpact.Minor, Threat.Spam),
                [12] = ("Bad mail reputation", ListImpact.Minor, Threat.Spam),
                [13] = ("Suspicious mail reputation", ListImpact.Info, Threat.Spam),
            },
        },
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
        List("SwiNOG", "dnsrbl.swinog.ch", "http://antispam.imp.ch/") with
        {
            Category = "Contacted a spam trap",
            HasTestEntry = false,
        },
        List("DrMX", "bl.drmx.org", "http://www.drmx.org/") with { HasTestEntry = false },
        List("JIPPG", "mail-abuse.blacklist.jippg.org", "http://blacklist.jippg.org/"),
        List("Spam Eating Monkey", "bl.spameatingmonkey.net", "https://spameatingmonkey.com/lookup"),
        List("Spam Eating Monkey Backscatter", "backscatter.spameatingmonkey.net", "https://spameatingmonkey.com/lookup") with
        {
            Category = "Mail server sends bounces to strangers (backscatter)",
        },
        List("Suomispam", "bl.suomispam.net", "http://suomispam.net/") with
        {
            Codes = new Dictionary<int, (string, ListImpact, Threat)>
            {
                [3] = ("Bulk e-mail sender", ListImpact.Info, Threat.Spam),
            },
        },
        List("InterServer", "rbl.interserver.net", "http://sigs.interserver.net/") with { Category = "Source of spam or attacks" },
        List("NoSolicitado", "bl.nosolicitado.org", "http://www.nosolicitado.org/"),
        List("BlockedServers", "rbl.blockedservers.com", "https://www.blockedservers.com/") with { Category = "Source of spam or port scans" },
        List("GBUdb", "truncate.gbudb.net", "http://www.gbudb.com/truncate/"),
        List("Abuse.ro", "rbl.abuse.ro", "https://www.abuse.ro/") with
        {
            Codes = new Dictionary<int, (string, ListImpact, Threat)>
            {
                [3] = ("Abused or infected address", ListImpact.Minor, Threat.Malware),
                [4] = ("Address range that sends spam", ListImpact.Info, Threat.Spam),
            },
            Covers = Threat.Spam | Threat.Malware,
        },
        List("NordSpam", "bl.nordspam.com", "https://www.nordspam.com/"),
        List("Junk Email Filter", "black.junkemailfilter.com", "http://wiki.junkemailfilter.com/"),
        List("Tornevall", "dnsbl.tornevall.org", "https://www.tornevall.net/") with
        {
            Category = "Listed without a stated reason",
            Impact = ListImpact.Info,
            ShowNetworkListing = false,
            HasTestEntry = false,
            Covers = Threat.Attack,
            Codes = TornevallCodes(),
        },
        List("Tor exit nodes", "torexit.dan.me.uk", "https://www.dan.me.uk/dnsbl") with
        {
            Category = "Tor exit node: anonymous traffic, attacks included, leaves from this address",
            Threat = Threat.Attack,
            Covers = Threat.Attack,
        },

        // Lists that also contain large mail or network services (Gmail, Amazon, 1.1.1.1): shown, never counted.
        LowTrust("0spam", "0spam.fusionzero.com", "https://0spam.fusionzero.com/") with
        {
            Codes = new Dictionary<int, (string, ListImpact, Threat)>
            {
                [1] = (LowTrustCategory, ListImpact.Info, Threat.Spam), // its normal answer; other lists refuse with it
            },
        },
        LowTrust("JustSpam", "dnsbl.justspam.org", "http://www.justspam.org/"),
        LowTrust("Pedantic", "spam.pedantic.org", "http://www.pedantic.org/"),
        LowTrust("ScientificSpam", "bl.scientificspam.net", "https://www.scientificspam.net/"),
        LowTrust("ZapBL", "dnsbl.zapbl.net", "https://zapbl.net/lookup"),

        // Lists other checkers use that cannot be tested for being alive: reported only when they contain the address.
        Unverified("DNS Servicios", "rbl.dns-servicios.com", "http://rbl.dns-servicios.com/") with
        {
            Category = "Source of spam or unwanted traffic",
            Impact = ListImpact.Minor,
        },
        Unverified("PolSpam", "bl.rbl.polspam.pl", "https://polspam.pl/"), // lists 8.8.8.8 and Outlook
        Unverified("Fast.net", "fnrbl.fast.net", "https://multirbl.valli.org/detail/fnrbl.fast.net.html"), // home connections
        Unverified("Kempt.net", "dnsbl.kempt.net", "http://www.kempt.net/dnsbl/"),
        Unverified("DNSBL Ukraine", "dnsbl.net.ua", "https://multirbl.valli.org/detail/dnsbl.net.ua.html"),
        Unverified("TRIUMF", "rbl2.triumf.ca", "https://multirbl.valli.org/detail/rbl2.triumf.ca.html"),
        Unverified("Scrollout F1", "bl.rbl.scrolloutf1.com", "http://www.scrolloutf1.com/"),
        List("South Korean networks", "korea.services.net", "http://korea.services.net/") with
        {
            Category = "The address range belongs to a South Korean network (the list contains good and bad ones)",
            Impact = ListImpact.Info,
            NetworkAdvice = "No action needed.",
        },
    ];

    private const string LowTrustCategory = "Listed for spam by a strict list that also lists large, legitimate services";

    private static DnsBlocklist LowTrust(string name, string zone, string removalUrl) => List(name, zone, removalUrl) with
    {
        Category = LowTrustCategory,
        Impact = ListImpact.Info,
        LowImpactStatus = "Low-trust list",
        NetworkAdvice = $"Usually no action needed. If e-mail from this address is refused, ask for removal at {removalUrl}.",
    };

    private static DnsBlocklist Unverified(string name, string zone, string removalUrl) => LowTrust(name, zone, removalUrl) with
    {
        Category = "Listed by a small list whose rules are not clear",
        OnlyListingsCount = true,
    };

    /// <summary>
    /// Tornevall answers with a sum of flags: 2 working proxy, 4 phishing or fraud, 32 second exit (Tor), 64 abuse of
    /// web forms and services, 128 anonymising service. Other flags alone (16 …) are no accusation.
    /// </summary>
    private static Dictionary<int, (string Category, ListImpact Impact, Threat Threat)> TornevallCodes()
    {
        var codes = new Dictionary<int, (string Category, ListImpact Impact, Threat Threat)>();
        for (var flags = 2; flags <= 254; flags++)
        {
            if ((flags & (4 | 64)) != 0)
            {
                codes[flags] = ("Phishing, fraud or abuse of web forms", ListImpact.Minor, Threat.Attack);
            }
            else if ((flags & (2 | 32 | 128)) != 0)
            {
                codes[flags] = ("Open proxy, Tor exit or anonymising service", ListImpact.Minor, Threat.Attack);
            }
        }

        return codes;
    }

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
    /// Whether a list can be believed: its test entry is listed (or, for a list without one, its zone exists)
    /// and the control address is not listed.
    /// </summary>
    public static bool IsWorking(DnsBlocklist list, DnsResponse test, DnsResponse control)
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(test);
        ArgumentNullException.ThrowIfNull(control);
        if (list.OnlyListingsCount)
        {
            return control.Outcome != DnsOutcome.Error && Interpret(list, control).Answer != ZoneAnswer.Listed;
        }

        var alive = list.HasTestEntry
            ? Interpret(list, test).Answer == ZoneAnswer.Listed
            : test.Outcome == DnsOutcome.NoError; // a closed zone does not exist (NXDOMAIN) or gives an error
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

        var notListed = list.OnlyListingsCount ? BlocklistResult.Unavailable : BlocklistResult.NotListed;
        if (response.Outcome == DnsOutcome.NxDomain)
        {
            return notListed;
        }

        var codes = response.Answers
            .Where(a => a.Type == DnsRecordType.A)
            .Select(a => IPAddress.Parse(a.Data).GetAddressBytes())
            .ToList();
        if (codes.Count == 0)
        {
            return notListed;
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
                : new BlocklistHit(list.Category, list.Impact, text, list.Threat);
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