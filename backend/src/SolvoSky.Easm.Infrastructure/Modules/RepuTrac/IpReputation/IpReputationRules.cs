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

internal sealed record IpReputationOutcome(string Reputation, int Score, RuleResult Rule, FindingEvidence Evidence);

/// <summary>
/// IP Reputation rules. Reputation score = 100 − risk, where risk is the AbuseIPDB score or the worst listing
/// (botnet / hijacked network 100, Spamhaus SBL / CSS / XBL 70, a community spam list 40), whichever is higher, plus 10
/// for each further list. Listings that say nothing about the address itself (Spamhaus PBL, UCEPROTECT Level 2 / 3,
/// South Korean networks, most SPFBL answers) are shown but cost nothing.
/// Severity: Critical – botnet C&amp;C (Feodo Tracker), Spamhaus DROP, or AbuseIPDB score 75+; High – Spamhaus SBL / CSS
/// / XBL, AbuseIPDB 25–74 or two or more lists; Medium – one community list or AbuseIPDB 1–24; Low – clean.
/// </summary>
internal static class IpReputationRules
{
    public const string Clean = "Clean";
    public const string Reported = "Reported";
    public const string Listed = "Listed";

    public const string AbuseIpDbName = "AbuseIPDB";
    public const string FeodoName = "abuse.ch Feodo Tracker";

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
            hits.Add((FeodoName, new BlocklistHit("Botnet command-and-control server", ListImpact.Critical, "listed")));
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
            Listed => $"Listed on {Number(badSources.Count)} of {Number(answered)} blocklists: {string.Join(", ", badSources)}" + (abuse > 0 ? $"; AbuseIPDB score {Number(abuse)}" : string.Empty),
            Reported => $"Reported for abuse: AbuseIPDB score {Number(abuse)}, {Count(reports, "report")} in 90 days",
            _ when answered == 0 => "No abuse reports",
            _ => $"Not listed as a bad source on any of {Count(answered, "blocklist")} checked"
                + (hits.Count > 0 ? $"; for information: {string.Join(", ", hits.Select(h => h.Source).Distinct(StringComparer.Ordinal))}" : string.Empty),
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
            ["lists"] = badSources.Count > 0 ? badSources : ["None"],
            ["country"] = [country ?? "Unknown"],
        };

        var cards = new List<EvidenceCard> { AbuseCard(facts.Abuse) };
        if (!facts.Lists.Any(l => l.List.Spamhaus))
        {
            cards.Add(SpamhausOffCard);
        }

        cards.AddRange(facts.Lists.Select(l => ListCard(facts.Address, l)));
        cards.Add(FeodoCard(facts.Feodo));
        cards = [.. cards.OrderBy(c => c.Tone is Tone.Bad or Tone.Warn ? 0 : 1)]; // problems first, otherwise in list order
        return new IpReputationOutcome(reputation, score, new RuleResult(severity, note), new FindingEvidence(note, null, columns, cards, facets));
    }

    private static int Penalty(ListImpact impact) => impact switch
    {
        ListImpact.Critical => 100,
        ListImpact.Major => 70,
        ListImpact.Minor => 40,
        _ => 0,
    };

    private static EvidenceCard AbuseCard(AbuseLookup lookup)
    {
        if (lookup.Report is not { } report)
        {
            var why = lookup.Status switch
            {
                AbuseLookupStatus.NotConfigured => "No AbuseIPDB key is set (setting Scanning:AbuseIpDbKey).",
                AbuseLookupStatus.Limited => "The daily AbuseIPDB limit is used up; the address is checked again on the next scan.",
                _ => "AbuseIPDB did not answer; the address is checked again on the next scan.",
            };
            return new EvidenceCard(AbuseIpDbName, "Not checked", Tone.Neutral, [why], [], "No action needed for this source.");
        }

        var lines = new List<string>
        {
            $"Abuse confidence score {Number(report.Score)} of 100",
            $"{Count(report.Reports, "report")} from {Count(report.Reporters, "source")} in the last 90 days",
        };
        if (report.LastReportedAt is { } last)
        {
            lines.Add($"Last reported {last.ToOffset(IstCalendar.Offset).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}");
        }

        if (report.UsageType is { } usage)
        {
            lines.Add($"Usage type: {usage}");
        }

        if (report.Isp is { } isp)
        {
            lines.Add($"ISP: {isp}");
        }

        if (report.Whitelisted)
        {
            lines.Add("On the AbuseIPDB allow list");
        }

        var status = report.Score == 0 ? "Not reported" : $"Score {Number(report.Score)}";
        var tone = report.Score == 0 ? Tone.Good : report.Score >= 25 ? Tone.Bad : Tone.Warn;
        var recommendation = report.Score == 0
            ? "No action needed."
            : "Find what on this server sends attacks or spam (a compromised service, an open relay, malware) and fix it; reports age out of the score over 90 days.";
        return new EvidenceCard(AbuseIpDbName, status, tone, lines, [], recommendation);
    }

    private static readonly EvidenceCard SpamhausOffCard = new(
        "Spamhaus ZEN",
        "Not checked",
        Tone.Neutral,
        ["No Spamhaus key is set (setting Scanning:SpamhausDqsKey): SBL, CSS, XBL (with CBL) and PBL are not checked."],
        [],
        "No action needed for this source.");

    private static EvidenceCard ListCard(IPAddress address, ListCheck check)
    {
        var query = Blocklists.QueryName(address, check.List.DisplayZone);
        switch (check.Result.Answer)
        {
            case ZoneAnswer.Listed:
                var bad = check.Result.Hits.Any(h => h.Impact >= ListImpact.Minor);
                return new EvidenceCard(
                    check.List.Name,
                    bad ? "Listed" : "Information",
                    bad ? Tone.Bad : Tone.Neutral,
                    [.. check.Result.Hits.Select(h => $"{h.Category} ({h.Code})")],
                    query is null ? [] : [$"{query} → {string.Join(", ", check.Result.Hits.Select(h => h.Code))}"],
                    bad
                        ? $"Fix the cause (spam, infection, open relay), then request removal at {check.List.RemovalUrl}."
                        : check.List.InfoAdvice);
            case ZoneAnswer.NotListed:
                return new EvidenceCard(check.List.Name, "Not listed", Tone.Good, [check.List.Spamhaus ? "Not on SBL, CSS, XBL (with CBL) or PBL" : $"Not on {check.List.Name}"], query is null ? [] : [$"{query} → not listed"], "No action needed.");
            default:
                var why = query is null
                    ? "IPv6 address: this list publishes IPv4 data only."
                    : "The list gave no usable answer; checked again on the next scan.";
                return new EvidenceCard(check.List.Name, "Not checked", Tone.Neutral, [why], [], "No action needed for this source.");
        }
    }

    private static EvidenceCard FeodoCard(bool? listed) => listed switch
    {
        true => new EvidenceCard(
            FeodoName,
            "Listed",
            Tone.Bad,
            ["Botnet command-and-control server seen in the last 30 days"],
            [FeodoTrackerList.Url],
            "Isolate the server now: investigate it, clean or rebuild it, then ask abuse.ch for removal."),
        false => new EvidenceCard(FeodoName, "Not listed", Tone.Good, ["Not a known botnet command-and-control server"], [], "No action needed."),
        null => new EvidenceCard(FeodoName, "Not checked", Tone.Neutral, ["The list could not be downloaded; checked again on the next scan."], [], "No action needed for this source."),
    };

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Count(int value, string noun) => $"{Number(value)} {noun}{(value == 1 ? string.Empty : "s")}";
}