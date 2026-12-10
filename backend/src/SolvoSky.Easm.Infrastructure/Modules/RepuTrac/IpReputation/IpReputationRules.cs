using System.Globalization;
using System.Net;

using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Scanning;
using SolvoSky.Easm.Infrastructure.Scanning.Evidence;
using SolvoSky.Easm.Infrastructure.Scanning.Geo;

namespace SolvoSky.Easm.Infrastructure.Modules.RepuTrac.IpReputation;

/// <summary>One DNS blocklist's answer for the address (Unavailable when the list was skipped or for IPv6).</summary>
internal sealed record ListCheck(DnsBlocklist List, BlocklistResult Result);

/// <param name="Feodo">On the Feodo Tracker list; null when the list could not be read.</param>
/// <param name="Country">Country name for the table when AbuseIPDB gives none (from the IP location data).</param>
internal sealed record IpReputationFacts(IPAddress Address, AbuseLookup Abuse, IReadOnlyList<ListCheck> Lists, bool? Feodo, string? Country);

/// <param name="Sources">The lists the address is on, for the scan log only (never stored or shown).</param>
internal sealed record IpReputationOutcome(string Reputation, int Score, RuleResult Rule, FindingEvidence Evidence, IReadOnlyList<string> Sources);

/// <summary>
/// IP Reputation rules. Reputation score = 100 − risk, where risk is the AbuseIPDB score or the worst listing
/// (botnet / hijacked network 100, Spamhaus SBL / CSS / XBL 70, a community spam list 40), whichever is higher, plus 10
/// for each further list. Listings that say nothing about the address itself (Spamhaus PBL, UCEPROTECT Level 2 / 3,
/// South Korean networks, most SPFBL answers) are ignored.
/// Severity: Critical – botnet C&amp;C (Feodo Tracker), Spamhaus DROP, or AbuseIPDB score 75+; High – Spamhaus SBL / CSS
/// / XBL, AbuseIPDB 25–74 or two or more lists; Medium – one community list or AbuseIPDB 1–24; Low – clean.
/// <para>
/// The stored result never names a source, a query or a removal page: customers see what was found (blacklist status,
/// spam, attacks, malware), not where it was looked up. The scanner logs the names for the operator.
/// </para>
/// </summary>
internal static class IpReputationRules
{
    public const string Clean = "Clean";
    public const string Reported = "Reported";
    public const string Listed = "Listed";

    private const string FeodoSource = "Feodo Tracker";

    /// <summary>The outcome, or null when no source could be checked (the last result is then kept).</summary>
    public static IpReputationOutcome? Evaluate(IpReputationFacts facts)
    {
        ArgumentNullException.ThrowIfNull(facts);
        var checkedAny = facts.Abuse.Status == AbuseLookupStatus.Found
            || facts.Lists.Any(l => l.Result.Answer != ZoneAnswer.Unavailable)
            || facts.Feodo is not null;
        if (!checkedAny)
        {
            return null;
        }

        var hits = facts.Lists
            .Where(l => l.Result.Answer == ZoneAnswer.Listed)
            .SelectMany(l => l.Result.Hits.Select(h => (Source: l.List.Name, Hit: h)))
            .ToList();
        if (facts.Feodo == true)
        {
            hits.Add((FeodoSource, new BlocklistHit("Botnet command-and-control server", ListImpact.Critical, "listed", Threat.Malware)));
        }

        var answered = facts.Lists.Count(l => l.Result.Answer != ZoneAnswer.Unavailable) + (facts.Feodo is null ? 0 : 1);
        var bad = hits.Where(h => h.Hit.Impact >= ListImpact.Minor).ToList();
        var badSources = bad.Select(h => h.Source).Distinct(StringComparer.Ordinal).ToList();
        var abuse = facts.Abuse.Report?.Score ?? 0;
        var worst = bad.Count == 0 ? 0 : bad.Max(h => Penalty(h.Hit.Impact));
        var risk = Math.Min(100, Math.Max(abuse, worst) + (10 * Math.Max(0, badSources.Count - 1)));
        var score = 100 - risk;

        var severity = bad.Any(h => h.Hit.Impact == ListImpact.Critical) || abuse >= 75 ? FindingSeverity.Critical
            : bad.Any(h => h.Hit.Impact == ListImpact.Major) || abuse >= 25 || badSources.Count >= 2 ? FindingSeverity.High
            : badSources.Count == 1 || abuse >= 1 ? FindingSeverity.Medium
            : FindingSeverity.Low;
        var reputation = badSources.Count > 0 ? Listed : abuse > 0 ? Reported : Clean;
        var reports = facts.Abuse.Report?.Reports ?? 0;
        var note = reputation switch
        {
            Listed => $"Listed on {Number(badSources.Count)} of {Count(answered, "blacklist")}" + (abuse > 0 ? $"; abuse score {Number(abuse)} of 100" : string.Empty),
            Reported => $"Reported for abuse: score {Number(abuse)} of 100, {Count(reports, "report")} in 90 days",
            _ => answered > 0 ? $"Not listed on any of {Count(answered, "blacklist")} checked" : "No abuse reports",
        };

        var country = facts.Abuse.Report?.CountryCode is { } code ? GeoHttp.CountryName(code) ?? code : facts.Country;
        var ip = facts.Address.ToString();
        var scoreTone = score >= 70 ? Tone.Good : score >= 40 ? Tone.Warn : Tone.Bad;
        var columns = new Dictionary<string, CellValue>(StringComparer.Ordinal)
        {
            ["ip"] = new(ip, Tone.Neutral),
            ["score"] = new(Number(score), scoreTone),
            ["country"] = new(country ?? "Unknown", Tone.Neutral),
        };
        var facets = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            ["reputation"] = [reputation],
            ["threats"] = Threats(bad.Select(h => h.Hit.Threat), abuse),
            ["country"] = [country ?? "Unknown"],
        };

        var covered = facts.Lists
            .Where(l => l.Result.Answer != ZoneAnswer.Unavailable)
            .Aggregate(facts.Feodo is null ? Threat.None : Threat.Malware, (all, l) => all | l.List.Covers);
        if (facts.Abuse.Report is not null)
        {
            covered |= Threat.Attack;
        }

        var found = bad.Select(h => h.Hit).ToList();
        EvidenceCard[] cards =
        [
            BlacklistCard(badSources.Count, answered),
            ThreatCard("Spam activity", Threat.Spam, covered, found, "No spam activity reported", "Find what sends spam from this server (a hacked mailbox or website, an open relay) and stop it."),
            AttackCard(facts.Abuse.Report, covered, found),
            ThreatCard("Malware and botnet", Threat.Malware, covered, found, "Not known as infected or as part of a botnet", "Isolate the server, scan it for malware, then clean or rebuild it."),
        ];
        return new IpReputationOutcome(reputation, score, new RuleResult(severity, note), new FindingEvidence(note, null, columns, cards, facets), badSources);
    }

    private static List<string> Threats(IEnumerable<Threat> listed, int abuse)
    {
        var all = listed.Aggregate(abuse > 0 ? Threat.Attack : Threat.None, (a, t) => a | t);
        var names = new List<string>();
        if (all.HasFlag(Threat.Spam))
        {
            names.Add("Spam");
        }

        if (all.HasFlag(Threat.Attack))
        {
            names.Add("Attacks");
        }

        if (all.HasFlag(Threat.Malware))
        {
            names.Add("Malware");
        }

        return names.Count > 0 ? names : ["None"];
    }

    private static int Penalty(ListImpact impact) => impact switch
    {
        ListImpact.Critical => 100,
        ListImpact.Major => 70,
        ListImpact.Minor => 40,
        _ => 0,
    };

    private static EvidenceCard BlacklistCard(int listed, int answered) => answered == 0
        ? NotChecked("Blacklist status")
        : listed == 0
            ? new EvidenceCard("Blacklist status", "Not listed", Tone.Good, [$"Not listed on any of {Count(answered, "blacklist")} checked"], [], "No action needed.")
            : new EvidenceCard(
                "Blacklist status",
                "Listed",
                Tone.Bad,
                [$"Listed on {Number(listed)} of {Count(answered, "blacklist")} checked"],
                [],
                "Fix the causes below. Many listings end on their own once the activity stops; the next scan checks again.");

    private static EvidenceCard ThreatCard(string name, Threat threat, Threat covered, List<BlocklistHit> found, string clean, string advice)
    {
        var lines = Reasons(found, threat);
        return lines.Count > 0 ? new EvidenceCard(name, "Detected", Tone.Bad, lines, [], advice)
            : covered.HasFlag(threat) ? new EvidenceCard(name, "Clean", Tone.Good, [clean], [], "No action needed.")
            : NotChecked(name);
    }

    /// <summary>Attacks: the blacklist reasons together with the abuse reports of the last 90 days.</summary>
    private static EvidenceCard AttackCard(AbuseReport? report, Threat covered, List<BlocklistHit> found)
    {
        const string name = "Attacks and abuse reports";
        var lines = Reasons(found, Threat.Attack);
        var listed = lines.Count > 0;
        var score = report?.Score ?? 0;
        if (report is not null && (score > 0 || report.Reports > 0))
        {
            lines.Add($"Abuse score {Number(score)} of 100");
            lines.Add($"{Count(report.Reports, "report")} from {Count(report.Reporters, "reporter")} in the last 90 days");
            if (report.LastReportedAt is { } last)
            {
                lines.Add($"Last reported {last.ToOffset(IstCalendar.Offset).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}");
            }
        }

        if (listed || score > 0)
        {
            return new EvidenceCard(
                name,
                listed ? "Detected" : "Reported",
                listed || score >= 25 ? Tone.Bad : Tone.Warn,
                lines,
                [],
                "Find what on this server attacks others (a compromised service, an open proxy, malware) and fix it; reports lose weight over 90 days.");
        }

        if (!covered.HasFlag(Threat.Attack))
        {
            return NotChecked(name);
        }

        return new EvidenceCard(name, "Clean", Tone.Good, lines.Count > 0 ? lines : ["No attacks or abuse reported"], [], "No action needed.");
    }

    private static EvidenceCard NotChecked(string name) =>
        new(name, "Not checked", Tone.Neutral, ["Could not be checked in this scan; checked again on the next one."], [], "No action needed.");

    private static List<string> Reasons(List<BlocklistHit> found, Threat threat) =>
        [.. found.Where(h => h.Threat == threat).Select(h => h.Category).Distinct(StringComparer.Ordinal)];

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Count(int value, string noun) => $"{Number(value)} {noun}{(value == 1 ? string.Empty : "s")}";
}