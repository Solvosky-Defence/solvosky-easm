using Microsoft.Extensions.Logging;

using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Application.Modules.MailShield;
using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Persistence;
using SolvoSky.Easm.Infrastructure.Scanning;
using SolvoSky.Easm.Infrastructure.Scanning.Dns;
using SolvoSky.Easm.Infrastructure.Scanning.Evidence;

namespace SolvoSky.Easm.Infrastructure.Modules.MailShield.EmailSpoofing;

/// <summary>
/// Email Security › Email Spoofing: SPF, DMARC and DKIM of each verified domain, read from DNS (both resolvers must
/// agree). One finding per domain; the worst result decides the severity.
/// </summary>
internal sealed class EmailSpoofingScanner(
    EasmDbContext db,
    IDnsOverHttps doh,
    FindingWriter findings,
    AssetObservationWriter observations,
    IClock clock,
    ILogger<EmailSpoofingScanner> logger) : MailScannerBase(db, doh, findings, observations, clock, logger)
{
    public override string SubModuleCode => ScanModules.EmailSpoofing;

    protected override string FindingType => "email-spoofing";

    protected override async Task<MailOutcome> CheckAsync(string domain, DnsVerifier dns, CancellationToken cancellationToken)
    {
        TextLookupFn lookup = dns.LookupTextAsync;
        var spf = await SpfCheck.RunAsync(domain, lookup, cancellationToken).ConfigureAwait(false);
        var dmarc = await DmarcCheck.RunAsync(domain, lookup, cancellationToken).ConfigureAwait(false);
        var dkim = await DkimCheck.RunAsync(domain, lookup, cancellationToken).ConfigureAwait(false);
        return EmailSpoofingRules.Evaluate(domain, spf, dmarc, dkim);
    }
}

/// <summary>
/// Spoofing status (template categories), grade and severity:
/// <list type="bullet">
/// <item>Unverified – SPF or DMARC could not be confirmed on both resolvers.</item>
/// <item>Spoofable – no DMARC enforcement (missing, invalid or p=none): anyone can send as the domain.</item>
/// <item>Partial protection – DMARC enforces, but SPF does not (missing, neutral, +all, too many lookups) or pct &lt; 100.</item>
/// <item>Spoof-protected – DMARC quarantine/reject for all mail and an SPF fail policy.</item>
/// </list>
/// Severity: Spoofable without SPF Critical, Spoofable High, Partial Medium, Protected Low.
/// Grade: A protected with DKIM and DMARC reports, B protected, C partial, D spoofable with SPF, F nothing.
/// </summary>
internal static class EmailSpoofingRules
{
    public static MailOutcome Evaluate(string domain, SpfResult spf, DmarcResult dmarc, DkimResult dkim)
    {
        var unverified = spf.Unverified && spf.Record is null || dmarc.Unverified;
        string summary;
        string grade;
        RuleResult rule;
        if (unverified)
        {
            summary = "Unverified";
            grade = "–";
            rule = new RuleResult(FindingSeverity.Low, "DNS answers could not be confirmed");
        }
        else if (!dmarc.Enforces)
        {
            var noSpf = spf.Record is null || spf.Status == "Allows all";
            summary = "Spoofable";
            grade = noSpf ? "F" : "D";
            rule = new RuleResult(
                noSpf ? FindingSeverity.Critical : FindingSeverity.High,
                dmarc.Status == "Missing" ? "No DMARC policy: the domain can be spoofed" : $"DMARC {dmarc.Status.ToLowerInvariant()}: spoofed mail is not blocked");
        }
        else if (!spf.Enforces)
        {
            summary = "Partial protection";
            grade = "C";
            rule = new RuleResult(FindingSeverity.Medium, $"SPF {spf.Status.ToLowerInvariant()}");
        }
        else
        {
            summary = "Spoof-protected";
            var complete = dkim.Status == "Key published" && dmarc.Reports is not null;
            grade = complete ? "A" : "B";
            rule = new RuleResult(FindingSeverity.Low, dkim.Status == "Key published" ? null : $"DKIM {dkim.Status.ToLowerInvariant()} at common selectors");
        }

        var columns = new Dictionary<string, CellValue>(StringComparer.Ordinal)
        {
            ["spoofStatus"] = new(summary, EmailSpoofingColumns.ToneOf(summary)),
            ["spf"] = new(spf.Status, spf.Tone),
            ["dmarc"] = new(dmarc.Status, dmarc.Tone),
            ["dkim"] = new(dkim.Status, dkim.Tone),
        };

        var checks = new List<EvidenceCard> { DmarcCard(domain, dmarc), SpfCard(domain, spf), DkimCard(dkim) };
        return new MailOutcome(rule, new FindingEvidence(summary, grade, columns, checks), unverified);
    }

    private static EvidenceCard DmarcCard(string domain, DmarcResult d)
    {
        var lines = new List<string> { $"Policy source: _dmarc.{d.PolicySource ?? domain}." };
        if (d.PolicySource is not null)
        {
            lines.Add($"{domain} has no DMARC record of its own; the subdomain policy of {d.PolicySource} applies to it.");
        }

        if (d.Policy is not null && d.PolicySource is not null)
        {
            lines.Add($"Policy for {domain}: {d.Policy}" + (d.Percent < 100 ? $", pct={d.Percent}" : string.Empty) + ".");
            lines.Add(d.Reports is null ? "No aggregate reports (rua) are requested." : $"Aggregate reports go to {d.Reports}.");
        }
        else if (d.Policy is not null)
        {
            lines.Add($"Published policy: p={d.Policy}" + (d.Percent < 100 ? $", pct={d.Percent}" : string.Empty) + ".");
            lines.Add(d.SubdomainPolicy is null ? "Subdomains follow the domain policy." : $"Subdomain policy: sp={d.SubdomainPolicy}.");
            lines.Add(d.Reports is null ? "No aggregate reports (rua) are requested." : $"Aggregate reports go to {d.Reports}.");
        }

        var recommendation = d.Status switch
        {
            "Missing" => "Publish a DMARC record, start with p=none and rua reporting, then move to p=quarantine and p=reject.",
            "Multiple records" or "Invalid" => "Publish exactly one valid DMARC record with a p= tag (none, quarantine or reject).",
            "Unverified" => "The DNS answers could not be confirmed; the next scan checks again.",
            _ when d.Policy == "none" => "Monitoring only: move to p=quarantine and then p=reject once legitimate senders pass.",
            _ when d.Percent < 100 => "Apply the policy to all mail (remove pct or set pct=100).",
            _ when d.Reports is null => "Add rua= reporting to see who sends mail as your domain.",
            _ => "No DMARC policy change indicated by this DNS check.",
        };
        return new EvidenceCard("DMARC", d.Status, d.Tone, lines, d.Record is null ? [] : [d.Record], recommendation);
    }

    private static EvidenceCard SpfCard(string domain, SpfResult s)
    {
        var lines = new List<string>();
        if (s.Record is not null && s.Status != "Multiple records")
        {
            lines.Add($"SPF policy published at {domain}.");
            lines.AddRange(s.Includes);
            lines.Add($"Policy chain: {s.Lookups} of {SpfCheck.LookupLimit} DNS-dependent terms. Address-dependent results require a sending IP and envelope sender.");
        }

        lines.AddRange(s.Notes);
        var recommendation = s.Status switch
        {
            "Missing" => "Publish an SPF record listing your mail services, ending in -all (or ~all while testing).",
            "Multiple records" => "Merge the SPF records into one; receivers reject a domain with several.",
            "Too many lookups" => "Reduce the DNS-dependent terms to 10 or fewer (flatten or remove unused includes).",
            "Allows all" => "Replace +all with -all: +all lets any server send as your domain.",
            "Neutral" or "No all mechanism" => "End the record with -all (or ~all) so unlisted servers fail SPF.",
            "Soft fail" => "Consider -all once all senders are listed; ~all marks but does not reject.",
            "Unverified" => "The DNS answers could not be confirmed; the next scan checks again.",
            _ => "No SPF policy change indicated by this DNS check.",
        };
        return new EvidenceCard("SPF", s.Status, s.Tone, lines, s.Record is null ? [] : [s.Record], recommendation);
    }

    private static EvidenceCard DkimCard(DkimResult d)
    {
        var lines = d.Keys.Count == 0
            ? new List<string> { $"No key at the {DkimCheck.CommonSelectors.Length} common selectors checked." }
            : d.Keys.Select(k => $"{k.Selector}._domainkey → {k.Target ?? "(published here)"} · {k.Status}{(k.Bits is { } b ? $" · RSA {b}" : string.Empty)}").ToList();
        var records = d.Keys.Select(k => $"{k.Selector}._domainkey{(k.Target is null ? string.Empty : " → " + k.Target)}\n{k.Record}").ToList();
        var recommendation = d.Status switch
        {
            "Key published" => "The public key is published. Check an outgoing message to confirm active DKIM signing.",
            "Weak key" => "Rotate to a 2048-bit RSA key; keys under 1024 bits can be broken.",
            "Revoked" => "Only revoked keys were found; publish the active signing key.",
            _ => "No key was found at common selectors. Confirm DKIM signing with your mail provider (the selector may be custom).",
        };
        return new EvidenceCard("DKIM", d.Status, d.Tone, lines, records, recommendation);
    }
}