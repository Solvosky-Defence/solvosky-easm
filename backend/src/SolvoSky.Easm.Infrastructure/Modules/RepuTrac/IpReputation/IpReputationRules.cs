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
/// <param name="Identifier">The verified identifier the address was found for (a domain, a subdomain or the address itself).</param>
/// <param name="Hosts">Host names of that identifier that resolve to the address.</param>
internal sealed record IpReputationFacts(IPAddress Address, AbuseLookup Abuse, IReadOnlyList<ListCheck> Lists, bool? Feodo, string? Country, string? Identifier = null, IReadOnlyList<string>? Hosts = null);

internal sealed record IpReputationOutcome(string Reputation, int Score, RuleResult Rule, FindingEvidence Evidence);

/// <summary>
/// IP Reputation rules. Reputation score = 100 − risk, where risk is the AbuseIPDB score or the worst listing
/// (botnet / hijacked network 100, Spamhaus SBL / CSS / XBL 70, a community spam list 40), whichever is higher, plus 10
/// for each further list, at most 40 (the lists overlap). Listings that say nothing about the address itself (Spamhaus PBL, UCEPROTECT Level 2 / 3,
/// South Korean networks, lists that also contain Gmail or 1.1.1.1) are shown as low-impact listings and cost nothing; other checkers count them, so hiding them
/// would look like a miss. Most SPFBL answers say too little to be shown.
/// Severity: Critical – botnet C&amp;C (Feodo Tracker), Spamhaus DROP, or AbuseIPDB score 75+; High – Spamhaus SBL / CSS
/// / XBL, AbuseIPDB 25–74 or two or more lists; Medium – one community list or AbuseIPDB 1–24; Low – clean.
/// <para>
/// A source is named only where it detected something: then the result shows where, what the issue is, the proof and how
/// to fix it. Sources without a detection are never named, only counted ("not listed on any of N").
/// </para>
/// </summary>
internal static class IpReputationRules
{
    public const string Clean = "Clean";
    public const string Reported = "Reported";
    public const string Listed = "Listed";

    public const string AbuseIpDbName = "AbuseIPDB";
    public const string FeodoName = "abuse.ch Feodo Tracker";
    private const int MaxHostsShown = 10;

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
            hits.Add((FeodoName, new BlocklistHit("Botnet command-and-control server", ListImpact.Critical, "listed", Threat.Malware)));
        }

        var answered = facts.Lists.Count(l => l.Result.Answer != ZoneAnswer.Unavailable) + (facts.Feodo is null ? 0 : 1);
        var bad = hits.Where(h => h.Hit.Impact >= ListImpact.Minor).ToList();
        var badSources = bad.Select(h => h.Source).Distinct(StringComparer.Ordinal).ToList();
        var networks = facts.Lists
            .Where(l => l.List.ShowNetworkListing && l.Result.Answer == ZoneAnswer.Listed && l.Result.Hits.All(h => h.Impact == ListImpact.Info))
            .ToList();
        var networkNote = networks.Count > 0 ? $"; low-impact: {string.Join(", ", networks.Select(n => n.List.Name))}" : string.Empty;
        var abuse = facts.Abuse.Report?.Score ?? 0;
        var threats = bad.Aggregate(abuse > 0 ? Threat.Attack : Threat.None, (all, h) => all | h.Hit.Threat);
        var worst = bad.Count == 0 ? 0 : bad.Max(h => Penalty(h.Hit.Impact));
        var risk = Math.Min(100, Math.Max(abuse, worst) + FurtherLists(badSources.Count));
        var score = 100 - risk;

        var severity = bad.Any(h => h.Hit.Impact == ListImpact.Critical) || abuse >= 75 ? FindingSeverity.Critical
            : bad.Any(h => h.Hit.Impact == ListImpact.Major) || abuse >= 25 || badSources.Count >= 2 ? FindingSeverity.High
            : badSources.Count == 1 || abuse >= 1 ? FindingSeverity.Medium
            : FindingSeverity.Low;
        var reputation = badSources.Count > 0 ? Listed : abuse > 0 ? Reported : Clean;
        var reports = facts.Abuse.Report?.Reports ?? 0;
        var note = reputation switch
        {
            Listed => $"Listed on {Number(badSources.Count + networks.Count)} of {Count(answered, "blacklist")}: {string.Join(", ", badSources)}" + (abuse > 0 ? $"; {AbuseIpDbName} score {Number(abuse)}" : string.Empty) + networkNote,
            Reported => $"Reported for abuse: {AbuseIpDbName} score {Number(abuse)}, {Count(reports, "report")} in 90 days{networkNote}",
            _ when answered == 0 => "No abuse reports",
            _ when networks.Count > 0 => $"Listed on {Number(networks.Count)} of {Count(answered, "blacklist")}, low impact only: {string.Join(", ", networks.Select(n => n.List.Name))}",
            _ => $"Not listed on any of {Count(answered, "blacklist")} checked",
        };

        var country = facts.Abuse.Report?.CountryCode is { } code ? GeoHttp.CountryName(code) ?? code : facts.Country;
        var ip = facts.Address.ToString();
        var scoreTone = score >= 70 ? Tone.Good : score >= 40 ? Tone.Warn : Tone.Bad;
        var columns = new Dictionary<string, CellValue>(StringComparer.Ordinal)
        {
            ["ip"] = new(ip, Tone.Neutral),
            ["score"] = new(Number(score), scoreTone),
            ["country"] = new(country ?? "Unknown", Tone.Neutral),
            ["where"] = new(Where(facts, badSources, networks, abuse), Tone.Neutral),
        };
        var facets = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            ["reputation"] = [reputation],
            ["threats"] = ThreatNames(threats),
            ["country"] = [country ?? "Unknown"],
        };

        var covered = facts.Lists
            .Where(l => l.Result.Answer != ZoneAnswer.Unavailable)
            .Aggregate(facts.Feodo is null ? Threat.None : Threat.Malware, (all, l) => all | l.List.Covers);
        if (facts.Abuse.Report is not null)
        {
            covered |= Threat.Attack;
        }

        var cards = new List<EvidenceCard>
        {
            AddressCard(facts, ip, country, scoreTone, score, Math.Max(abuse, worst), abuse > worst, badSources.Count),
            BlacklistCard(badSources.Count, answered, networks.Count),
        };
        cards.AddRange(facts.Lists
            .Select(l => (l.List, Hits: l.Result.Hits.Where(h => h.Impact >= ListImpact.Minor).ToList()))
            .Where(l => l.Hits.Count > 0)
            .OrderByDescending(l => l.Hits.Max(h => h.Impact))
            .Select(l => ListingCard(facts.Address, l.List, l.Hits)));
        if (facts.Feodo == true)
        {
            cards.Insert(2, FeodoCard); // the worst detection first
        }

        if (facts.Abuse.Report is { Score: > 0 } report)
        {
            cards.Add(AbuseCard(facts.Address, report));
        }

        cards.AddRange(networks.Select(n => NetworkCard(facts.Address, n)));

        // What was looked for and not found, without naming the sources.
        AddClean(cards, "Spam activity", Threat.Spam, covered, threats, "No spam activity reported");
        AddClean(cards, "Attacks and abuse reports", Threat.Attack, covered, threats, "No attacks or abuse confirmed");
        AddClean(cards, "Malware and botnet", Threat.Malware, covered, threats, "Not known as infected or as part of a botnet");
        return new IpReputationOutcome(reputation, score, new RuleResult(severity, note), new FindingEvidence(note, null, columns, cards, facets));
    }

    private static List<string> ThreatNames(Threat all)
    {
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

    /// <summary>Line under the address in the table: where it was detected, and the site it belongs to.</summary>
    private static string Where(IpReputationFacts facts, List<string> badSources, List<ListCheck> networks, int abuse)
    {
        var parts = new List<string>();
        if (badSources.Count > 0)
        {
            parts.Add($"Listed on {string.Join(", ", badSources.Take(3))}" + (badSources.Count > 3 ? $" +{Number(badSources.Count - 3)}" : string.Empty));
        }
        else if (abuse > 0)
        {
            parts.Add($"Reported on {AbuseIpDbName}");
        }
        else if (networks.Count > 0)
        {
            parts.Add($"Low-impact listing: {string.Join(", ", networks.Select(n => n.List.Name))}");
        }

        if (facts.Hosts is { Count: > 0 } hosts)
        {
            parts.Add(hosts[0] + (hosts.Count > 1 ? $" +{Number(hosts.Count - 1)}" : string.Empty));
        }

        return string.Join(" · ", parts);
    }

    /// <summary>The address itself: whose it is, where it is and how its score was worked out.</summary>
    private static EvidenceCard AddressCard(IpReputationFacts facts, string ip, string? country, string tone, int score, int risk, bool byReports, int lists)
    {
        var lines = new List<string> { $"IP address: {ip}" };
        if (facts.Identifier is { } identifier && identifier != ip)
        {
            lines.Add($"Found for: {identifier}");
        }

        if (facts.Hosts is { Count: > 0 } hosts)
        {
            lines.Add($"Host names: {string.Join(", ", hosts.Take(MaxHostsShown))}" + (hosts.Count > MaxHostsShown ? $" +{Number(hosts.Count - MaxHostsShown)} more" : string.Empty));
        }

        lines.Add($"Country: {country ?? "Unknown"}");
        if (facts.Abuse.Report?.Isp is { } isp)
        {
            lines.Add($"ISP: {isp}");
        }

        if (facts.Abuse.Report?.UsageType is { } usage)
        {
            lines.Add($"Usage type: {usage}");
        }

        var further = FurtherLists(lists);
        var why = risk == 0
            ? "Nothing was found that affects the score, so it stays 100."
            : $"100 − {Number(risk)} ({(byReports ? "abuse reports" : "worst blacklist")})"
                + (further > 0 ? $" − {Number(further)} ({Count(lists - 1, "further blacklist")})" : string.Empty)
                + (risk + further > 100 ? " = 0 (never below 0)." : $" = {Number(score)}.");
        return new EvidenceCard("IP address", $"Score {Number(score)}/100", tone, lines, [], $"How the score is worked out: {why}");
    }

    /// <summary>Every further list costs 10, at most 40: many lists share the same data.</summary>
    private static int FurtherLists(int lists) => 10 * Math.Clamp(lists - 1, 0, 4);

    private static int Penalty(ListImpact impact) => impact switch
    {
        ListImpact.Critical => 100,
        ListImpact.Major => 70,
        ListImpact.Minor => 40,
        _ => 0,
    };

    /// <summary>The same count other checkers show (every listing), and how many of them affect the score.</summary>
    private static EvidenceCard BlacklistCard(int listed, int answered, int lowImpact)
    {
        const string name = "Blacklist status";
        if (answered == 0)
        {
            return NotChecked(name);
        }

        if (listed + lowImpact == 0)
        {
            return new EvidenceCard(name, "Not listed", Tone.Good, [$"Not listed on any of {Count(answered, "blacklist")} checked"], [], "No action needed.");
        }

        var lines = new List<string> { $"Listed on {Number(listed + lowImpact)} of {Count(answered, "blacklist")} checked" };
        if (lowImpact > 0)
        {
            lines.Add($"Affecting the score: {Number(listed)}, low impact: {Number(lowImpact)}");
        }

        return listed > 0
            ? new EvidenceCard(name, "Listed", Tone.Bad, lines, [], "Fix the issues below first, then request removal from each blacklist. The next scan checks again.")
            : new EvidenceCard(name, "Low impact only", Tone.Warn, lines, [], "Nothing that affects the score. See the rows below for details.");
    }

    /// <summary>One blacklist the address is on: where, the issue, the answer as proof and how to get off it.</summary>
    private static EvidenceCard ListingCard(IPAddress address, DnsBlocklist list, List<BlocklistHit> hits)
    {
        var threats = hits.Aggregate(Threat.None, (all, h) => all | h.Threat);
        var query = Blocklists.QueryName(address, list.DisplayZone);
        return new EvidenceCard(
            list.Name,
            "Listed",
            Tone.Bad,
            [.. hits.Select(h => $"Issue: {h.Category}").Distinct(StringComparer.Ordinal), $"Type: {string.Join(", ", ThreatNames(threats))}"],
            query is null ? [] : [$"{query} → {string.Join(", ", hits.Select(h => h.Code))}"],
            $"{Advice(threats)} Then request removal at {list.RemovalUrl}.");
    }

    /// <summary>A listing that is never counted (the network, provider or country, or a low-trust list): shown for completeness.</summary>
    private static EvidenceCard NetworkCard(IPAddress address, ListCheck check)
    {
        var query = Blocklists.QueryName(address, check.List.DisplayZone);
        return new EvidenceCard(
            check.List.Name,
            check.List.LowImpactStatus,
            Tone.Warn,
            [.. check.Result.Hits.Select(h => $"Issue: {h.Category}").Distinct(StringComparer.Ordinal), "Type: Low impact, not counted in the score"],
            query is null ? [] : [$"{query} → {string.Join(", ", check.Result.Hits.Select(h => h.Code))}"],
            check.List.NetworkAdvice);
    }

    private static readonly EvidenceCard FeodoCard = new(
        FeodoName,
        "Listed",
        Tone.Bad,
        ["Issue: Botnet command-and-control server seen in the last 30 days", "Type: Malware"],
        [FeodoTrackerList.Url],
        $"{Advice(Threat.Malware)} Then ask abuse.ch for removal.");

    private static EvidenceCard AbuseCard(IPAddress address, AbuseReport report)
    {
        var lines = new List<string>
        {
            $"Issue: Reported for abuse, score {Number(report.Score)} of 100",
            "Type: Attacks",
            $"{Count(report.Reports, "report")} from {Count(report.Reporters, "reporter")} in the last 90 days",
        };
        if (report.LastReportedAt is { } last)
        {
            lines.Add($"Last reported {last.ToOffset(IstCalendar.Offset).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}");
        }

        return new EvidenceCard(
            AbuseIpDbName,
            "Reported",
            report.Score >= 25 ? Tone.Bad : Tone.Warn,
            lines,
            [$"https://www.abuseipdb.com/check/{address}"],
            $"{Advice(Threat.Attack)} Reports lose weight over 90 days.");
    }

    private static string Advice(Threat threats) =>
        threats.HasFlag(Threat.Malware) ? "Isolate the server, scan it for malware, then clean or rebuild it."
        : threats.HasFlag(Threat.Attack) ? "Find what on this server attacks others (a compromised service, an open proxy, malware) and fix it."
        : "Find what sends spam from this server (a hacked mailbox or website, an open relay) and stop it.";

    /// <summary>Adds the row of a threat that was not detected: clean, or not checked when no source could tell.</summary>
    private static void AddClean(List<EvidenceCard> cards, string name, Threat threat, Threat covered, Threat detected, string clean)
    {
        if (!detected.HasFlag(threat))
        {
            cards.Add(covered.HasFlag(threat)
                ? new EvidenceCard(name, "Clean", Tone.Good, [clean], [], "No action needed.")
                : NotChecked(name));
        }
    }

    private static EvidenceCard NotChecked(string name) =>
        new(name, "Not checked", Tone.Neutral, ["Could not be checked in this scan; checked again on the next one."], [], "No action needed.");

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Count(int value, string noun) => $"{Number(value)} {noun}{(value == 1 ? string.Empty : "s")}";
}