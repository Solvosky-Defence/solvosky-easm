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
internal sealed record DomainReputationFacts(
    string Domain,
    IReadOnlyList<ListCheck> Lists,
    UrlhausLookup Urlhaus,
    PhishingCheck Phishing,
    string? CertState,
    string? MailStatus,
    DateTimeOffset? RegisteredAt,
    DateTimeOffset Now);

internal sealed record PhishingCheck(bool Checked, string? Match)
{
    public static readonly PhishingCheck NotChecked = new(false, null);
    public static readonly PhishingCheck NotListed = new(true, null);
}

internal sealed record DomainReputationOutcome(string Reputation, int Score, RuleResult Rule, FindingEvidence Evidence);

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
/// </summary>
internal static class DomainReputationRules
{
    public const string Clean = "Clean";
    public const string Listed = "Listed";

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

        var score = Math.Clamp(100 - listPenalty - sslPenalty - agePenalty - mailPenalty, 0, 100);
        var severity = bad.Any(h => h.Hit.Impact == ListImpact.Critical) ? FindingSeverity.Critical
            : bad.Any(h => h.Hit.Impact == ListImpact.Major) || score < 50 ? FindingSeverity.High
            : bad.Count > 0 || score < 75 ? FindingSeverity.Medium
            : FindingSeverity.Low;
        var reputation = badSources.Count > 0 ? Listed : Clean;
        var worst = bad.OrderByDescending(h => h.Hit.Impact).Select(h => h.Hit.Category).FirstOrDefault();
        var note = reputation == Listed
            ? $"Listed on {string.Join(", ", badSources)}: {worst}"
            : $"Not listed on any checked blocklist; trust score {Number(score)}";

        var columns = new Dictionary<string, CellValue>(StringComparer.Ordinal)
        {
            ["score"] = new(Number(score), score >= 75 ? Tone.Good : score >= 50 ? Tone.Warn : Tone.Bad),
            ["blacklists"] = new(Number(badSources.Count), badSources.Count == 0 ? Tone.Good : Tone.Bad),
            ["ssl"] = new(sslText, sslTone),
        };
        var facets = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            ["reputation"] = [reputation],
            ["lists"] = badSources.Count > 0 ? badSources : ["None"],
            ["ssl"] = [sslFacet],
        };

        var cards = new List<EvidenceCard>();
        cards.AddRange(facts.Lists.Select(l => ListCard(facts.Domain, l)));
        cards.Add(UrlhausCard(facts.Urlhaus, urlhausHit));
        cards.Add(PhishingCard(facts.Phishing));
        cards.Add(SslCard(facts.CertState, sslPenalty));
        cards.Add(AgeCard(facts.RegisteredAt, ageDays, agePenalty));
        cards.Add(MailCard(facts.MailStatus, mailPenalty));
        return new DomainReputationOutcome(reputation, score, new RuleResult(severity, note), new FindingEvidence(note, null, columns, cards, facets));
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

    private static EvidenceCard UrlhausCard(UrlhausLookup lookup, BlocklistHit? hit)
    {
        const string Name = "URLhaus (abuse.ch)";
        if (lookup.Status == UrlhausStatus.NotConfigured)
        {
            return new EvidenceCard(Name, "Not configured", Tone.Neutral, ["No abuse.ch Auth-Key is set, so URLhaus was not asked."], [], "Add the abuse.ch Auth-Key in the secret store to include URLhaus.");
        }

        if (lookup.Report is not { } report)
        {
            return new EvidenceCard(Name, "Not checked", Tone.Neutral, ["URLhaus did not answer this scan."], [], "No action needed for this source.");
        }

        if (hit is null)
        {
            return new EvidenceCard(Name, "Not listed", Tone.Good, ["No malware URLs reported on this domain."], [], "No action needed.");
        }

        var lines = new List<string> { hit.Category, $"{hit.Code} on record, {Number(report.Online)} online" };
        if (report.Threats.Count > 0)
        {
            lines.Add($"Threat: {string.Join(", ", report.Threats)}");
        }

        if (report.LatestAdded is { } added)
        {
            lines.Add($"Last reported {added.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}");
        }

        return new EvidenceCard(
            Name,
            hit.Impact >= ListImpact.Minor ? "Listed" : "History",
            hit.Impact == ListImpact.Critical ? Tone.Bad : hit.Impact == ListImpact.Minor ? Tone.Warn : Tone.Neutral,
            lines,
            report.Reference is { } reference ? [reference] : [],
            report.Online > 0
                ? "Remove the malware files from the site now, find how they were uploaded (hacked CMS, plugin, password), then the URLs go offline on URLhaus."
                : "The URLs are offline; check the site was cleaned and patched so it is not abused again.");
    }

    private static EvidenceCard PhishingCard(PhishingCheck check) => check switch
    {
        { Checked: false } => new EvidenceCard("phishunt.io", "Not checked", Tone.Neutral, ["The phishing list could not be downloaded this scan."], [], "No action needed for this source."),
        { Match: { } match } => new EvidenceCard(
            "phishunt.io",
            "Listed",
            Tone.Bad,
            ["Reported as hosting phishing pages", $"Listed entry: {match}"],
            [],
            "Check the site for phishing pages (fake login or payment pages), remove them and secure the site; the list drops domains that are no longer phishing."),
        _ => new EvidenceCard("phishunt.io", "Not listed", Tone.Good, ["Not on the phishing domain list"], [], "No action needed."),
    };

    private static EvidenceCard ListCard(string domain, ListCheck check)
    {
        var query = DomainBlocklists.QueryName(domain, check.List.DisplayZone);
        return check.Result.Answer switch
        {
            ZoneAnswer.Listed => new EvidenceCard(
                check.List.Name,
                "Listed",
                Tone.Bad,
                [.. check.Result.Hits.Select(h => $"{h.Category} ({h.Code})")],
                [$"{query} → {string.Join(", ", check.Result.Hits.Select(h => h.Code).Distinct(StringComparer.Ordinal))}"],
                $"Find and remove the cause (phishing pages, malware, spam links on the site or a hacked page), then request removal at {check.List.RemovalUrl}."),
            ZoneAnswer.NotListed => new EvidenceCard(check.List.Name, "Not listed", Tone.Good, [$"Not on {check.List.Name}"], [$"{query} → not listed"], "No action needed."),
            _ => new EvidenceCard(check.List.Name, "Not checked", Tone.Neutral, ["The list did not answer its test query; it was skipped this scan."], [], "No action needed for this source."),
        };
    }

    private static EvidenceCard SslCard(string? state, int penalty) => state is null
        ? new EvidenceCard("SSL certificate (CertPulse)", "Not scanned", Tone.Neutral, ["No CertPulse result for this domain yet."], [], "Run SurfaceWatch to include the certificate in the trust score.")
        : new EvidenceCard(
            "SSL certificate (CertPulse)",
            state,
            state == "Valid" ? Tone.Good : state == "Expiring" ? Tone.Warn : Tone.Bad,
            [$"Certificate state from the last CertPulse scan: {state}", Cost(penalty)],
            [],
            state == "Valid" ? "No action needed." : "Renew or replace the certificate (see SurfaceWatch › CertPulse).");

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
        ? new EvidenceCard("Email spoofing (Email Security)", "Not scanned", Tone.Neutral, ["No Email Spoofing result for this domain yet."], [], "Run Email Security to include spoofing protection in the trust score.")
        : new EvidenceCard(
            "Email spoofing (Email Security)",
            status,
            status == "Spoof-protected" ? Tone.Good : status == "Partial protection" ? Tone.Warn : Tone.Bad,
            [$"Spoofing status from the last Email Security scan: {status}", Cost(penalty)],
            [],
            status == "Spoof-protected" ? "No action needed." : "Enforce DMARC (quarantine or reject) and an SPF fail policy (see Email Security › Email Spoofing).");

    private static string Cost(int penalty) => penalty == 0 ? "No effect on the trust score" : $"Trust score −{Number(penalty)}";

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
}