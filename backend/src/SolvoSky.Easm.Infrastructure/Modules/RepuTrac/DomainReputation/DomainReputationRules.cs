using System.Globalization;

using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Modules.RepuTrac.IpReputation;
using SolvoSky.Easm.Infrastructure.Scanning;
using SolvoSky.Easm.Infrastructure.Scanning.Evidence;

namespace SolvoSky.Easm.Infrastructure.Modules.RepuTrac.DomainReputation;

/// <param name="CertState">CertPulse's certificate state for the domain (Valid / Expiring / Expired / Invalid), null when not scanned.</param>
/// <param name="MailStatus">Email Spoofing's status (Spoof-protected / Partial protection / Spoofable), null when not scanned.</param>
/// <param name="RegisteredAt">Registration date from WHOIS WatchGuard, null when unknown.</param>
/// <param name="Urlhaus">abuse.ch URLhaus host answer (malware download URLs on the domain).</param>
/// <param name="Phishing">phishunt.io phishing list: Checked false = the list could not be read; Match = the listed entry.</param>
/// <param name="Parent">Set for a subdomain that is listed itself: the verified domain it was found under.</param>
/// <param name="Subdomains">What was found on the domain's live subdomains; null when there are none (or for a subdomain).</param>
internal sealed record DomainReputationFacts(
    string Domain,
    IReadOnlyList<ListCheck> Lists,
    UrlhausLookup Urlhaus,
    PhishingCheck Phishing,
    string? CertState,
    string? MailStatus,
    DateTimeOffset? RegisteredAt,
    DateTimeOffset Now,
    string? Parent = null,
    SubdomainCheck? Subdomains = null);

/// <summary>The live subdomains of a domain: how many were checked, and the ones that are listed themselves.</summary>
internal sealed record SubdomainCheck(int Checked, IReadOnlyList<ListedSubdomain> Listed);

internal sealed record ListedSubdomain(string Name, string Issue, ListImpact Impact);

internal sealed record PhishingCheck(bool Checked, string? Match)
{
    public static readonly PhishingCheck NotChecked = new(false, null);
    public static readonly PhishingCheck NotListed = new(true, null);
}

/// <param name="Issue">The worst listing in plain words; null when not listed.</param>
internal sealed record DomainReputationOutcome(string Reputation, int Score, RuleResult Rule, FindingEvidence Evidence, string? Issue, ListImpact Impact);

/// <summary>
/// Domain Reputation rules. Sources: the DNS blocklists (Spamhaus DBL, SURBL), abuse.ch URLhaus (malware URLs on the
/// domain: online now = critical, offline but added in the last 90 days = minor, older = history only) and the
/// phishunt.io phishing list (a listing = major: it is an automated detector, so it is not treated as proof alone).
/// Trust score starts at 100: a listing costs 80 (phishing, malware, botnet), 60 (spam, a compromised site abused for
/// spam, a phishing-list report) or 30 (a minor list) for the worst one plus 10 for each further source; an
/// expired or invalid certificate 20 (expiring 5); a domain registered less than 30 days ago 15 (less than 180 days 5);
/// a spoofable email domain 15 (partial protection 5). Severity: Critical – phishing, malware or botnet listing; High –
/// a spam or compromised-site listing, or trust under 50; Medium – a minor listing or trust under 75; else Low.
/// The listings decide; the other signals come from earlier CertPulse, WHOIS and Email Security scans.
/// <para>
/// Subdomains: lists answer for a whole domain, so a listing the parent has too is not repeated. A subdomain listed on
/// its own (a hacked site) gets its own row, scored by the same rules without the age and e-mail signals, and costs the
/// parent 40 (phishing, malware, botnet), 30 (spam, compromised) or 10 (minor). A source is named only where it
/// detected something, as in IP Reputation.
/// </para>
/// </summary>
internal static class DomainReputationRules
{
    public const string Clean = "Clean";
    public const string Listed = "Listed";
    public const string SubdomainListed = "Subdomain listed";
    private const int MaxNamesShown = 10;

    public const string Secure = "Secure";
    public const string Insecure = "Insecure";
    public const string Unknown = "Unknown";

    public const string UrlhausName = "URLhaus";
    public const string PhishuntName = "phishunt.io";

    /// <summary>Offline malware URLs added within this many days still cost points; older ones are history only.</summary>
    public const int UrlhausRecentDays = 90;

    /// <summary>The outcome, or null when no blocklist could be checked (the last result is then kept).</summary>
    public static DomainReputationOutcome? Evaluate(DomainReputationFacts facts)
    {
        ArgumentNullException.ThrowIfNull(facts);
        if (facts.Lists.All(l => l.Result.Answer == ZoneAnswer.Unavailable)
            && facts.Urlhaus.Status != UrlhausStatus.Found
            && !facts.Phishing.Checked)
        {
            return null;
        }

        var bad = facts.Lists
            .Where(l => l.Result.Answer == ZoneAnswer.Listed)
            .SelectMany(l => l.Result.Hits.Where(h => h.Impact >= ListImpact.Minor).Select(h => (Source: l.List.Name, Hit: h)))
            .ToList();
        var urlhausHit = UrlhausHit(facts.Urlhaus.Report, facts.Now);
        if (urlhausHit is { Impact: >= ListImpact.Minor } urlhausBad)
        {
            bad.Add((UrlhausName, urlhausBad));
        }

        if (facts.Phishing.Match is { } phishingMatch)
        {
            bad.Add((PhishuntName, new BlocklistHit("Reported phishing domain", ListImpact.Major, phishingMatch)));
        }

        var badSources = bad.Select(h => h.Source).Distinct(StringComparer.Ordinal).ToList();
        var listPenalty = bad.Count == 0 ? 0 : bad.Max(h => Penalty(h.Hit.Impact)) + (10 * (badSources.Count - 1));

        var (sslPenalty, sslText, sslTone, sslFacet) = facts.CertState switch
        {
            "Expired" => (20, "Expired", Tone.Bad, Insecure),
            "Invalid" => (20, "Invalid", Tone.Bad, Insecure),
            "Expiring" => (5, "Expiring", Tone.Warn, Secure),
            "Valid" => (0, "Valid", Tone.Good, Secure),
            _ => (0, Unknown, Tone.Neutral, Unknown),
        };

        var ageDays = facts.RegisteredAt is { } registered ? (int)Math.Floor((facts.Now - registered).TotalDays) : (int?)null;
        var agePenalty = ageDays switch
        {
            < 30 => 15,
            < 180 => 5,
            _ => 0,
        };
        var mailPenalty = facts.MailStatus switch
        {
            "Spoofable" => 15,
            "Partial protection" => 5,
            _ => 0,
        };

        var listedSubdomains = facts.Subdomains?.Listed ?? [];
        var subdomainPenalty = listedSubdomains.Count == 0 ? 0 : listedSubdomains.Max(l => l.Impact) switch
        {
            ListImpact.Critical => 40,
            ListImpact.Major => 30,
            _ => 10,
        };

        var score = Math.Clamp(100 - listPenalty - sslPenalty - agePenalty - mailPenalty - subdomainPenalty, 0, 100);
        var severity = bad.Any(h => h.Hit.Impact == ListImpact.Critical) ? FindingSeverity.Critical
            : bad.Any(h => h.Hit.Impact == ListImpact.Major) || score < 50 ? FindingSeverity.High
            : bad.Count > 0 || score < 75 ? FindingSeverity.Medium
            : FindingSeverity.Low;
        var reputation = badSources.Count > 0 ? Listed : listedSubdomains.Count > 0 ? SubdomainListed : Clean;
        var worst = bad.OrderByDescending(h => h.Hit.Impact).Select(h => h.Hit).FirstOrDefault();
        var answered = facts.Lists.Count(l => l.Result.Answer != ZoneAnswer.Unavailable)
            + (facts.Urlhaus.Report is null ? 0 : 1)
            + (facts.Phishing.Checked ? 1 : 0);
        var subdomainNote = listedSubdomains.Count > 0 ? $"; {Count(listedSubdomains.Count, "subdomain")} listed" : string.Empty;
        var note = (worst is null
            ? $"Not listed on any of {Count(answered, "blacklist")} checked"
            : $"Listed on {Number(badSources.Count)} of {Count(answered, "blacklist")}: {string.Join(", ", badSources)} ({worst.Category})") + subdomainNote;

        var columns = new Dictionary<string, CellValue>(StringComparer.Ordinal)
        {
            ["score"] = new(Number(score), score >= 75 ? Tone.Good : score >= 50 ? Tone.Warn : Tone.Bad),
            ["blacklists"] = new(Number(badSources.Count), badSources.Count == 0 ? Tone.Good : Tone.Bad),
            ["ssl"] = new(sslText, sslTone),
            ["where"] = new(Where(facts, badSources, listedSubdomains), Tone.Neutral),
        };
        var facets = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            ["reputation"] = [reputation],
            ["lists"] = badSources.Count > 0 ? badSources : ["None"],
            ["ssl"] = [sslFacet],
        };

        var cards = new List<EvidenceCard>
        {
            TrustCard(facts, score, listPenalty, sslPenalty, agePenalty, mailPenalty, subdomainPenalty),
            StatusCard(badSources.Count, answered),
        };
        cards.AddRange(facts.Lists.Where(l => l.Result.Answer == ZoneAnswer.Listed).Select(l => ListCard(facts.Domain, l)));
        if (urlhausHit is not null && facts.Urlhaus.Report is { } report)
        {
            cards.Add(UrlhausCard(report, urlhausHit));
        }

        if (facts.Phishing.Match is { } match)
        {
            cards.Add(PhishingCard(match));
        }

        if (facts.Subdomains is { } subdomains)
        {
            cards.Add(SubdomainsCard(subdomains, subdomainPenalty));
        }

        cards.Add(SslCard(facts.CertState, sslPenalty));
        if (facts.Parent is null)
        {
            cards.Add(AgeCard(facts.RegisteredAt, ageDays, agePenalty));
            cards.Add(MailCard(facts.MailStatus, mailPenalty));
        }

        return new DomainReputationOutcome(
            reputation, score, new RuleResult(severity, note), new FindingEvidence(note, null, columns, cards, facets), worst?.Category, worst?.Impact ?? ListImpact.Info);
    }

    /// <summary>
    /// A list's answer for a subdomain without what it already says about the parent domain: lists answer "listed" for
    /// every name below a listed domain, which is one problem, not one per subdomain. Without an answer for the parent
    /// nothing can be told apart, so the subdomain counts as not checked.
    /// </summary>
    public static BlocklistResult OwnListing(BlocklistResult subdomain, BlocklistResult parent)
    {
        ArgumentNullException.ThrowIfNull(subdomain);
        ArgumentNullException.ThrowIfNull(parent);
        if (parent.Answer == ZoneAnswer.Unavailable)
        {
            return BlocklistResult.Unavailable;
        }

        if (subdomain.Answer != ZoneAnswer.Listed)
        {
            return subdomain;
        }

        var own = subdomain.Hits.Where(h => !parent.Hits.Contains(h)).ToList();
        return own.Count == 0 ? BlocklistResult.NotListed : new BlocklistResult(ZoneAnswer.Listed, own);
    }

    /// <summary>Line under the domain in the table.</summary>
    private static string Where(DomainReputationFacts facts, List<string> badSources, IReadOnlyList<ListedSubdomain> listedSubdomains)
    {
        var parts = new List<string>();
        if (facts.Parent is { } parent)
        {
            parts.Add($"Subdomain of {parent}");
        }

        if (badSources.Count > 0)
        {
            parts.Add($"Listed on {string.Join(", ", badSources)}");
        }

        if (listedSubdomains.Count > 0)
        {
            parts.Add($"{Count(listedSubdomains.Count, "subdomain")} listed");
        }
        else if (facts.Subdomains is { Checked: > 0 } subdomains)
        {
            parts.Add($"{Count(subdomains.Checked, "subdomain")} checked");
        }

        return string.Join(" · ", parts);
    }

    /// <summary>The name itself and how its trust score was worked out.</summary>
    private static EvidenceCard TrustCard(DomainReputationFacts facts, int score, int list, int ssl, int age, int mail, int subdomain)
    {
        var lines = new List<string> { $"{(facts.Parent is null ? "Domain" : "Subdomain")}: {facts.Domain}" };
        if (facts.Parent is { } parent)
        {
            lines.Add($"Found under: {parent}");
        }

        var costs = new (string Name, int Cost)[]
        {
            ("blacklists", list), ("listed subdomain", subdomain), ("certificate", ssl), ("domain age", age), ("e-mail spoofing", mail),
        };
        var counted = costs.Where(c => c.Cost > 0).ToList();
        var why = counted.Count == 0
            ? "Nothing was found, so the score stays 100."
            : $"100 − {string.Join(" − ", counted.Select(c => $"{Number(c.Cost)} ({c.Name})"))} = {Number(score)}{(counted.Sum(c => c.Cost) > 100 ? " (never below 0)" : string.Empty)}.";
        return new EvidenceCard(
            facts.Parent is null ? "Domain" : "Subdomain",
            $"Score {Number(score)}/100",
            score >= 75 ? Tone.Good : score >= 50 ? Tone.Warn : Tone.Bad,
            lines,
            [],
            $"How the score is worked out: {why}");
    }

    private static EvidenceCard StatusCard(int listed, int answered) => listed == 0
        ? new EvidenceCard("Blacklist status", "Not listed", Tone.Good, [$"Not listed on any of {Count(answered, "blacklist")} checked"], [], "No action needed.")
        : new EvidenceCard("Blacklist status", "Listed", Tone.Bad, [$"Listed on {Number(listed)} of {Count(answered, "blacklist")} checked"], [], "Fix the issues below first, then request removal. The next scan checks again.");

    private static EvidenceCard SubdomainsCard(SubdomainCheck check, int penalty)
    {
        if (check.Listed.Count == 0)
        {
            return new EvidenceCard("Subdomains", "Clean", Tone.Good, [$"{Count(check.Checked, "live subdomain")} checked, 0 listed on their own"], [], "No action needed.");
        }

        var lines = new List<string> { $"{Number(check.Listed.Count)} of {Count(check.Checked, "live subdomain")} listed" };
        lines.AddRange(check.Listed.Take(MaxNamesShown).Select(l => $"{l.Name}: {l.Issue}"));
        if (check.Listed.Count > MaxNamesShown)
        {
            lines.Add($"+{Number(check.Listed.Count - MaxNamesShown)} more");
        }

        lines.Add(Cost(penalty));
        return new EvidenceCard(
            "Subdomains",
            $"{Number(check.Listed.Count)} listed",
            Tone.Bad,
            lines,
            [],
            "Each listed subdomain has its own row in the table with the details and the fix.");
    }

    private static int Penalty(ListImpact impact) => impact switch
    {
        ListImpact.Critical => 80,
        ListImpact.Major => 60,
        ListImpact.Minor => 30,
        _ => 0,
    };

    /// <summary>URLhaus finding: online malware URLs = critical, offline ones added recently = minor, older = info (no cost).</summary>
    internal static BlocklistHit? UrlhausHit(UrlhausReport? report, DateTimeOffset now)
    {
        if (report is not { Total: > 0 })
        {
            return null;
        }

        var urls = report.Total == 1 ? "1 malware URL" : $"{Number(report.Total)} malware URLs";
        if (report.Online > 0)
        {
            return new BlocklistHit($"Serving malware now ({Number(report.Online)} online)", ListImpact.Critical, urls);
        }

        return report.LatestAdded is { } added && now - added <= TimeSpan.FromDays(UrlhausRecentDays)
            ? new BlocklistHit("Recent malware URLs, now offline", ListImpact.Minor, urls)
            : new BlocklistHit("Old malware URLs, all offline", ListImpact.Info, urls);
    }

    private static EvidenceCard UrlhausCard(UrlhausReport report, BlocklistHit hit)
    {
        var lines = new List<string> { $"Issue: {hit.Category}", $"{hit.Code} on record, {Number(report.Online)} online" };
        if (report.Threats.Count > 0)
        {
            lines.Add($"Threat: {string.Join(", ", report.Threats)}");
        }

        if (report.LatestAdded is { } added)
        {
            lines.Add($"Last reported {added.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}");
        }

        return new EvidenceCard(
            "URLhaus (abuse.ch)",
            hit.Impact >= ListImpact.Minor ? "Listed" : "History",
            hit.Impact == ListImpact.Critical ? Tone.Bad : hit.Impact == ListImpact.Minor ? Tone.Warn : Tone.Neutral,
            lines,
            report.Reference is { } reference ? [reference] : [],
            report.Online > 0
                ? "Remove the malware files from the site now, find how they were uploaded (hacked CMS, plugin, password), then the URLs go offline on URLhaus."
                : "The URLs are offline; check the site was cleaned and patched so it is not abused again.");
    }

    private static EvidenceCard PhishingCard(string match) => new(
        PhishuntName,
        "Listed",
        Tone.Bad,
        ["Issue: Reported as hosting phishing pages", $"Listed entry: {match}"],
        [],
        "Check the site for phishing pages (fake login or payment pages), remove them and secure the site; the list drops domains that are no longer phishing.");

    private static EvidenceCard ListCard(string domain, ListCheck check)
    {
        var codes = string.Join(", ", check.Result.Hits.Select(h => h.Code).Distinct(StringComparer.Ordinal));
        return new EvidenceCard(
            check.List.Name,
            "Listed",
            Tone.Bad,
            [.. check.Result.Hits.Select(h => $"Issue: {h.Category}")],
            [$"{DomainBlocklists.QueryName(domain, check.List.DisplayZone)} → {codes}"],
            $"Find and remove the cause (phishing pages, malware, spam links on the site or a hacked page), then request removal at {check.List.RemovalUrl}.");
    }

    private static EvidenceCard SslCard(string? state, int penalty) => state is null
        ? new EvidenceCard("SSL certificate (SSL Certificates)", "Not scanned", Tone.Neutral, ["No SSL Certificates result for this domain yet."], [], "Run Surface Intelligence to include the certificate in the trust score.")
        : new EvidenceCard(
            "SSL certificate (SSL Certificates)",
            state,
            state == "Valid" ? Tone.Good : state == "Expiring" ? Tone.Warn : Tone.Bad,
            [$"Certificate state from the last SSL Certificates scan: {state}", Cost(penalty)],
            [],
            state == "Valid" ? "No action needed." : "Renew or replace the certificate (see Surface Intelligence › SSL Certificates).");

    private static EvidenceCard AgeCard(DateTimeOffset? registered, int? ageDays, int penalty) => registered is not { } date
        ? new EvidenceCard("Domain age (WHOIS)", "Unknown", Tone.Neutral, ["The registry did not publish a registration date."], [], "No action needed.")
        : new EvidenceCard(
            "Domain age (WHOIS)",
            ageDays < 180 ? "New domain" : "Established",
            ageDays < 30 ? Tone.Bad : ageDays < 180 ? Tone.Warn : Tone.Good,
            [$"Registered {date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)} ({Number(ageDays ?? 0)} days ago)", Cost(penalty)],
            [],
            ageDays < 180 ? "New domains are trusted less by mail and web filters; this improves on its own with time." : "No action needed.");

    private static EvidenceCard MailCard(string? status, int penalty) => status is null or "Unverified"
        ? new EvidenceCard("Email spoofing (Mail Defense)", "Not scanned", Tone.Neutral, ["No Email Spoofing result for this domain yet."], [], "Run Mail Defense to include spoofing protection in the trust score.")
        : new EvidenceCard(
            "Email spoofing (Mail Defense)",
            status,
            status == "Spoof-protected" ? Tone.Good : status == "Partial protection" ? Tone.Warn : Tone.Bad,
            [$"Spoofing status from the last Mail Defense scan: {status}", Cost(penalty)],
            [],
            status == "Spoof-protected" ? "No action needed." : "Enforce DMARC (quarantine or reject) and an SPF fail policy (see Mail Defense › Email Spoofing).");

    private static string Cost(int penalty) => penalty == 0 ? "No effect on the trust score" : $"Trust score −{Number(penalty)}";

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Count(int value, string noun) => $"{Number(value)} {noun}{(value == 1 ? string.Empty : "s")}";
}