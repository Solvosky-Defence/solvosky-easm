using System.Text;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Application.Common.Validation;
using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Persistence;
using SolvoSky.Easm.Infrastructure.Scanning;
using SolvoSky.Easm.Infrastructure.Scanning.Dns;
using SolvoSky.Easm.Infrastructure.Scanning.Evidence;

namespace SolvoSky.Easm.Infrastructure.Modules.MailShield.MailSecurity;

/// <summary>
/// Email Security › Mail Security: how mail reaches the domain – MX hosts, MTA-STS (record and policy file),
/// TLS-RPT and a light STARTTLS test of the MX hosts. DNS needs both resolvers to agree; the policy file is read
/// over validated HTTPS only; the STARTTLS test never sends mail.
/// </summary>
internal sealed class MailSecurityScanner(
    EasmDbContext db,
    IDnsOverHttps doh,
    FindingWriter findings,
    AssetObservationWriter observations,
    IHttpClientFactory httpClients,
    IOptions<ScanningOptions> options,
    IClock clock,
    ILogger<MailSecurityScanner> logger) : MailScannerBase(db, doh, findings, observations, clock, logger)
{
    private const int MaxProbedHosts = 3;

    public override string SubModuleCode => ScanModules.MailSecurity;

    protected override string FindingType => "mail-security";

    protected override async Task<MailOutcome> CheckAsync(string domain, DnsVerifier dns, CancellationToken cancellationToken)
    {
        var mx = await dns.LookupMxAsync(domain, cancellationToken).ConfigureAwait(false);
        var stsRecord = await dns.LookupTextAsync("_mta-sts." + domain, cancellationToken).ConfigureAwait(false);
        var tlsRpt = await dns.LookupTextAsync("_smtp._tls." + domain, cancellationToken).ConfigureAwait(false);

        MtaStsPolicy? policy = null;
        string? policyError = null;
        var stsRecords = MailText.WithVersion(stsRecord.Records, "v=STSv1");
        if (stsRecords.Count > 0)
        {
            var url = new Uri($"https://mta-sts.{domain}/.well-known/mta-sts.txt");
            var file = await MailWeb.GetAsync(httpClients, url, MtaStsPolicy.MaxBytes, cancellationToken).ConfigureAwait(false);
            if (file.Ok)
            {
                policy = MtaStsPolicy.Parse(Encoding.UTF8.GetString(file.Body));
                policyError = policy.Valid ? null : "invalid";
            }
            else
            {
                policyError = file.Error;
            }
        }

        var probes = new List<StartTlsResult>();
        if (options.Value.SmtpStartTlsTest && mx.Kind == RecordLookupKind.Found)
        {
            // Only a valid host name goes into the EHLO line (no CR/LF or spaces from configuration).
            var helo = DomainName.TryNormalize(options.Value.SmtpHeloName, out var name) ? name : "localhost";
            foreach (var host in mx.Hosts.Where(h => h.Host != DohParser.NullMx).Take(MaxProbedHosts))
            {
                var resolution = await dns.ResolveAsync(host.Host, cancellationToken).ConfigureAwait(false);
                probes.Add(resolution is { Kind: ResolutionKind.Resolved, Addresses.Count: > 0 }
                    ? await SmtpStartTlsProbe.ProbeAsync(host.Host, resolution.Addresses, helo, cancellationToken).ConfigureAwait(false)
                    : new StartTlsResult(host.Host, "Not tested", Tone.Neutral, "The host name did not resolve on both resolvers."));
            }
        }

        return MailSecurityRules.Evaluate(domain, new MailSecurityFacts(mx, stsRecord, stsRecords, policy, policyError, tlsRpt, probes, options.Value.SmtpStartTlsTest));
    }
}

internal sealed record MailSecurityFacts(
    MxLookup Mx,
    TextLookup StsLookup,
    IReadOnlyList<string> StsRecords,
    MtaStsPolicy? Policy,
    string? PolicyError,
    TextLookup TlsRptLookup,
    IReadOnlyList<StartTlsResult> Probes,
    bool StartTlsEnabled);

/// <summary>
/// Mail Security result: summary, column values, severity and detail cards.
/// Severity: STARTTLS not offered High; invalid certificate, MTA-STS policy error or no MX record Medium; else Low.
/// </summary>
internal static class MailSecurityRules
{
    public static MailOutcome Evaluate(string domain, MailSecurityFacts f)
    {
        var unverified = f.Mx.Kind == RecordLookupKind.Unconfirmed || f.StsLookup.Kind == RecordLookupKind.Unconfirmed || f.TlsRptLookup.Kind == RecordLookupKind.Unconfirmed;
        var nullMx = f.Mx.Kind == RecordLookupKind.Found && f.Mx.Hosts.All(h => h.Host == DohParser.NullMx);
        var noMx = f.Mx.Kind == RecordLookupKind.NoRecord;

        var mxCell = f.Mx.Kind switch
        {
            RecordLookupKind.Unconfirmed => new CellValue("Unverified", Tone.Neutral),
            RecordLookupKind.NoRecord => new CellValue("Not found", Tone.Warn),
            _ when nullMx => new CellValue("Null MX", Tone.Neutral),
            // Most preferred mail server, e.g. "hp-com.mail.protection.outlook.com +7".
            _ => new CellValue(f.Mx.Hosts[0].Host.TrimEnd('.') + (f.Mx.Hosts.Count > 1 ? $" +{f.Mx.Hosts.Count - 1}" : string.Empty), Tone.Good),
        };

        var stsCell = f.StsLookup.Kind == RecordLookupKind.Unconfirmed ? new CellValue("Unverified", Tone.Neutral)
            : f.StsRecords.Count == 0 ? new CellValue("None", Tone.Warn)
            : f.StsRecords.Count > 1 || f.PolicyError is not null ? new CellValue("Policy error", Tone.Bad)
            : f.Policy!.Mode switch
            {
                "enforce" => new CellValue("Enforce", Tone.Good),
                "testing" => new CellValue("Testing", Tone.Warn),
                _ => new CellValue("None", Tone.Warn),
            };

        var rptRecords = MailText.WithVersion(f.TlsRptLookup.Records, "v=TLSRPTv1");
        var rptReports = rptRecords.Count == 1 && MailText.Tags(rptRecords[0]).TryGetValue("rua", out var rua) && rua.Length > 0 ? rua : null;
        var rptCell = f.TlsRptLookup.Kind == RecordLookupKind.Unconfirmed ? new CellValue("Unverified", Tone.Neutral)
            : rptRecords.Count == 0 ? new CellValue("None", Tone.Neutral)
            : rptReports is null ? new CellValue("Invalid", Tone.Warn)
            : new CellValue("Published", Tone.Good);

        var tested = f.Probes.Where(p => p.Status != "Not tested").ToList();
        var tlsCell = tested.Count == 0 ? new CellValue("Not tested", Tone.Neutral)
            : tested.Any(p => p.Status == "Not offered") ? new CellValue("Not offered", Tone.Bad)
            : tested.Any(p => p.Status == "Invalid certificate") ? new CellValue("Invalid certificate", Tone.Warn)
            : new CellValue("Supported", Tone.Good);

        var issues = new List<string>();
        if (!nullMx)
        {
            if (noMx)
            {
                issues.Add("MX · Not found");
            }

            if (tlsCell.Text is "Not offered" or "Invalid certificate")
            {
                issues.Add("STARTTLS · " + tlsCell.Text);
            }

            if (stsCell.Text is "None" or "Testing" or "Policy error")
            {
                issues.Add("MTA-STS · " + stsCell.Text);
            }

            if (rptCell.Text is "None" or "Invalid")
            {
                issues.Add("TLS-RPT · " + rptCell.Text);
            }
        }

        FindingSeverity severity;
        string? note;
        string summary;
        if (unverified)
        {
            (severity, note, summary) = (FindingSeverity.Low, "DNS answers could not be confirmed", "Unverified");
        }
        else if (nullMx)
        {
            (severity, note, summary) = (FindingSeverity.Low, null, "Does not accept mail");
        }
        else if (tlsCell.Text == "Not offered")
        {
            (severity, note, summary) = (FindingSeverity.High, "STARTTLS not offered: inbound mail travels unencrypted", "Unencrypted delivery");
        }
        else
        {
            var medium = noMx || tlsCell.Text == "Invalid certificate" || stsCell.Text == "Policy error";
            severity = medium ? FindingSeverity.Medium : FindingSeverity.Low;
            note = issues.Count == 0 ? null : MailText.IssueSummary(issues);
            summary = noMx ? "No MX record" : stsCell.Text == "Enforce" ? "TLS enforced" : "Opportunistic TLS";
        }

        var columns = new Dictionary<string, CellValue>(StringComparer.Ordinal)
        {
            ["mx"] = mxCell,
            ["mtaSts"] = stsCell,
            ["tlsRpt"] = rptCell,
            ["starttls"] = tlsCell,
            ["issue"] = new(nullMx || unverified ? "—" : MailText.IssueSummary(issues), issues.Count == 0 ? Tone.Good : Tone.Warn),
        };

        var checks = new List<EvidenceCard>
        {
            MxCard(domain, f, nullMx, mxCell),
            StartTlsCard(f, tlsCell, nullMx),
            MtaStsCard(domain, f, stsCell),
            TlsRptCard(domain, rptRecords, rptReports, rptCell),
        };
        return new MailOutcome(new RuleResult(severity, note), new FindingEvidence(summary, null, columns, checks), unverified);
    }

    private static EvidenceCard MxCard(string domain, MailSecurityFacts f, bool nullMx, CellValue cell)
    {
        var records = f.Mx.Hosts.Select(h => $"{h.Preference} {h.Host.TrimEnd('.')}.").ToList();
        var lines = new List<string>();
        string recommendation;
        if (nullMx)
        {
            lines.Add($"{domain} publishes a null MX record: it does not accept mail.");
            recommendation = "No change needed if the domain never receives mail.";
        }
        else if (f.Mx.Kind == RecordLookupKind.NoRecord)
        {
            lines.Add("No MX record was found. Senders fall back to the domain's A record.");
            recommendation = "Publish MX records for your mail service, or a null MX (\"0 .\") if the domain receives no mail.";
        }
        else if (f.Mx.Kind == RecordLookupKind.Unconfirmed)
        {
            lines.Add("The MX answers of the two resolvers did not match.");
            recommendation = "The DNS answers could not be confirmed; the next scan checks again.";
        }
        else
        {
            lines.Add($"{f.Mx.Hosts.Count} mail host{(f.Mx.Hosts.Count == 1 ? string.Empty : "s")} published, lowest preference is used first.");
            lines.Add(f.StartTlsEnabled ? "SMTP delivery was not tested; only the STARTTLS handshake." : "SMTP delivery was not tested.");
            recommendation = "No MX change indicated by this DNS check.";
        }

        return new EvidenceCard("MX", cell.Text, cell.Tone, lines, records, recommendation);
    }

    private static EvidenceCard StartTlsCard(MailSecurityFacts f, CellValue cell, bool nullMx)
    {
        var lines = f.Probes.Select(p => $"{p.Host} · {p.Status} · {p.Detail}").ToList();
        if (lines.Count == 0)
        {
            lines.Add(!f.StartTlsEnabled ? "The STARTTLS test is turned off for this scanner."
                : nullMx || f.Mx.Kind != RecordLookupKind.Found ? "No mail host to test." : "No mail host could be tested.");
        }

        lines.Add("Test: EHLO, STARTTLS and QUIT on port 25. No message is sent.");
        var recommendation = cell.Text switch
        {
            "Not offered" => "Enable STARTTLS on every MX host so mail is encrypted in transit.",
            "Invalid certificate" => "Install a valid certificate matching the MX host name (needed for MTA-STS enforce).",
            "Supported" => "No STARTTLS change indicated by this check.",
            _ => "Port 25 could not be tested from the scanner; check STARTTLS from another network if needed.",
        };
        return new EvidenceCard("STARTTLS", cell.Text, cell.Tone, lines, [], recommendation);
    }

    private static EvidenceCard MtaStsCard(string domain, MailSecurityFacts f, CellValue cell)
    {
        var lines = new List<string>();
        var records = new List<string>(f.StsRecords);
        string recommendation;
        if (f.StsLookup.Kind == RecordLookupKind.Unconfirmed)
        {
            lines.Add("The DNS answers could not be confirmed.");
            recommendation = "The next scan checks again.";
        }
        else if (f.StsRecords.Count == 0)
        {
            lines.Add("No MTA-STS announcement was found.");
            recommendation = "Consider an MTA-STS policy for incoming mail.";
        }
        else
        {
            lines.Add($"Announcement at _mta-sts.{domain}.");
            if (f.StsRecords.Count > 1)
            {
                lines.Add("More than one MTA-STS record is published; senders ignore the policy.");
            }

            if (f.PolicyError is not null)
            {
                lines.Add(f.PolicyError switch
                {
                    "invalid" => "The policy file is not valid (version, mode, mx or max_age).",
                    "tls_invalid" => $"https://mta-sts.{domain} has an invalid certificate.",
                    "too_large" => "The policy file is larger than 64 KB.",
                    var e when e.StartsWith("http_", StringComparison.Ordinal) => $"The policy file returned HTTP {e[5..]}.",
                    _ => $"https://mta-sts.{domain} could not be reached.",
                });
            }

            if (f.Policy is { } p)
            {
                lines.Add($"Policy mode: {p.Mode ?? "missing"}, max_age {p.MaxAge?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "missing"}.");
                var uncovered = f.Mx.Hosts.Where(h => h.Host != DohParser.NullMx && !p.Covers(h.Host)).Select(h => h.Host).ToList();
                if (p.Mode != "none" && uncovered.Count > 0)
                {
                    lines.Add("MX hosts not listed in the policy: " + string.Join(", ", uncovered.Take(5)) + ".");
                }

                records.Add(string.Join('\n', new[] { $"version: {p.Version}", $"mode: {p.Mode}" }.Concat(p.MxPatterns.Select(m => $"mx: {m}")).Append($"max_age: {p.MaxAge}")));
            }

            recommendation = cell.Text switch
            {
                "Enforce" => "No MTA-STS change indicated by this check.",
                "Testing" => "Move the policy to mode: enforce once TLS-RPT reports show no failures.",
                "Policy error" => "Fix the policy so senders can apply it: one TXT record, and a valid file served over HTTPS.",
                _ => "Set mode: testing, then enforce, so senders require TLS.",
            };
        }

        return new EvidenceCard("MTA-STS", cell.Text, cell.Tone, lines, records, recommendation);
    }

    private static EvidenceCard TlsRptCard(string domain, IReadOnlyList<string> records, string? reports, CellValue cell)
    {
        var lines = records.Count == 0
            ? new List<string> { "No TLS reporting record was found." }
            : new List<string> { $"Record at _smtp._tls.{domain}.", reports is null ? "No valid rua= destination." : $"Reports go to {reports}." };
        var recommendation = cell.Text switch
        {
            "Published" => "No TLS-RPT change indicated by this DNS check.",
            "Invalid" => "Publish one v=TLSRPTv1 record with a rua= mailto: or https: destination.",
            "Unverified" => "The DNS answers could not be confirmed; the next scan checks again.",
            _ => "Publish a TLS-RPT record if incoming mail needs TLS failure reporting.",
        };
        return new EvidenceCard("TLS-RPT", cell.Text, cell.Tone, lines, records, recommendation);
    }
}
