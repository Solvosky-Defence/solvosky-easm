using Microsoft.Extensions.Logging;

using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Modules.MailShield.EmailSpoofing;
using SolvoSky.Easm.Infrastructure.Persistence;
using SolvoSky.Easm.Infrastructure.Scanning;
using SolvoSky.Easm.Infrastructure.Scanning.Dns;

namespace SolvoSky.Easm.Infrastructure.Modules.MailShield.Bimi;

/// <summary>
/// Email Security › BIMI Records: the default._bimi record, its SVG logo and mark certificate (read over validated
/// HTTPS, size-capped, never rendered) and the DMARC enforcement BIMI needs.
/// </summary>
internal sealed class BimiScanner(
    EasmDbContext db,
    IDnsOverHttps doh,
    FindingWriter findings,
    AssetObservationWriter observations,
    IHttpClientFactory httpClients,
    IClock clock,
    ILogger<BimiScanner> logger) : MailScannerBase(db, doh, findings, observations, clock, logger)
{
    public override string SubModuleCode => ScanModules.BimiRecords;

    protected override string FindingType => "bimi-record";

    protected override async Task<MailOutcome> CheckAsync(string domain, DnsVerifier dns, CancellationToken cancellationToken)
    {
        var lookup = await dns.LookupTextAsync("default._bimi." + domain, cancellationToken).ConfigureAwait(false);
        var dmarc = await DmarcCheck.RunAsync(domain, dns.LookupTextAsync, cancellationToken).ConfigureAwait(false);
        var records = MailText.WithVersion(lookup.Records, "v=BIMI1");

        LogoResult? logo = null;
        MarkCertificateResult? certificate = null;
        Uri? logoUrl = null, certificateUrl = null;
        string? rawLogo = null, rawCertificate = null;
        if (records.Count == 1)
        {
            var tags = MailText.Tags(records[0]);
            rawLogo = tags.GetValueOrDefault("l");
            rawCertificate = tags.GetValueOrDefault("a");
            logoUrl = MailText.SafeHttpsUrl(rawLogo);
            certificateUrl = MailText.SafeHttpsUrl(rawCertificate);

            if (logoUrl is not null)
            {
                var file = await MailWeb.GetAsync(httpClients, logoUrl, BimiChecks.MaxLogoBytes, cancellationToken).ConfigureAwait(false);
                logo = file.Ok ? BimiChecks.CheckLogo(file.Body) : new LogoResult("Unreachable", Tone.Bad, Unreachable(file.Error));
            }
            else if (!string.IsNullOrWhiteSpace(rawLogo))
            {
                logo = new LogoResult("Invalid URL", Tone.Bad, "The logo must be an https:// URL on the default port.");
            }

            if (certificateUrl is not null)
            {
                var file = await MailWeb.GetAsync(httpClients, certificateUrl, BimiChecks.MaxCertificateBytes, cancellationToken).ConfigureAwait(false);
                certificate = file.Ok ? BimiChecks.CheckCertificate(file.Body, Clock.UtcNow) : new MarkCertificateResult("Unreachable", Tone.Bad, Unreachable(file.Error));
            }
            else if (!string.IsNullOrWhiteSpace(rawCertificate))
            {
                certificate = new MarkCertificateResult("Invalid URL", Tone.Bad, "The certificate must be an https:// URL on the default port.");
            }
        }

        return BimiRules.Evaluate(domain, new BimiFacts(lookup, records, rawLogo, rawCertificate, logo, certificate, dmarc));
    }

    private static string Unreachable(string? error) => error switch
    {
        "tls_invalid" => "The HTTPS certificate of the server is invalid.",
        "too_large" => "The file is larger than allowed.",
        { } e when e.StartsWith("http_", StringComparison.Ordinal) => $"The server returned HTTP {e[5..]}.",
        _ => "The file could not be downloaded.",
    };
}

internal sealed record BimiFacts(
    TextLookup Lookup,
    IReadOnlyList<string> Records,
    string? LogoUrl,
    string? CertificateUrl,
    LogoResult? Logo,
    MarkCertificateResult? Certificate,
    DmarcResult Dmarc);

/// <summary>Severity: a published but broken BIMI setup (record, logo, certificate or DMARC) Medium; else Low.</summary>
internal static class BimiRules
{
    public static MailOutcome Evaluate(string domain, BimiFacts f)
    {
        var unverified = f.Lookup.Kind == RecordLookupKind.Unconfirmed || f.Dmarc.Unverified;
        var published = f.Records.Count > 0;
        var recordValid = f.Records.Count == 1 && !string.IsNullOrWhiteSpace(f.LogoUrl);

        var versionCell = f.Lookup.Kind == RecordLookupKind.Unconfirmed ? new CellValue("Unverified", Tone.Neutral)
            : !published ? new CellValue("Not found", Tone.Neutral)
            : f.Records.Count > 1 ? new CellValue("Multiple records", Tone.Bad)
            : !recordValid ? new CellValue("Invalid", Tone.Warn)
            : new CellValue("BIMI1", Tone.Good);

        var issues = new List<string>();
        if (published && !unverified)
        {
            if (!recordValid)
            {
                issues.Add(f.Records.Count > 1 ? "More than one BIMI record" : "No logo (l=) in the record");
            }

            if (f.Logo is { Tone: not Tone.Good })
            {
                issues.Add("Logo · " + f.Logo.Status);
            }

            if (f.Certificate is { Tone: not Tone.Good })
            {
                issues.Add("Certificate · " + f.Certificate.Status);
            }

            if (!f.Dmarc.Enforces)
            {
                issues.Add("DMARC not enforced");
            }
        }

        FindingSeverity severity;
        string? note;
        string summary;
        if (unverified)
        {
            (severity, note, summary) = (FindingSeverity.Low, "DNS answers could not be confirmed", "Unverified");
        }
        else if (!published)
        {
            (severity, note, summary) = (FindingSeverity.Low, null, "Not published");
        }
        else if (issues.Count > 0)
        {
            (severity, note, summary) = (FindingSeverity.Medium, MailText.IssueSummary(issues), "Needs fixes");
        }
        else
        {
            (severity, note, summary) = (FindingSeverity.Low, null, f.Certificate is null ? "Published (no certificate)" : "BIMI ready");
        }

        var columns = new Dictionary<string, CellValue>(StringComparer.Ordinal)
        {
            ["bimiVersion"] = versionCell,
            ["logo"] = new(Clip(f.LogoUrl) ?? "—", f.Logo?.Tone ?? Tone.Neutral),
            ["certificate"] = new(Clip(f.CertificateUrl) ?? "—", f.Certificate?.Tone ?? Tone.Neutral),
        };

        var checks = new List<MailCheck> { RecordCard(domain, f, versionCell), LogoCard(f), CertificateCard(f), DmarcCard(f.Dmarc) };
        return new MailOutcome(new RuleResult(severity, note), new MailEvidence(summary, null, columns, checks), unverified);
    }

    private static string? Clip(string? value) => Scanning.OutboundSafety.CleanText(value, 300);

    private static MailCheck RecordCard(string domain, BimiFacts f, CellValue cell)
    {
        var lines = new List<string> { $"Record source: default._bimi.{domain}." };
        lines.Add(f.Records.Count switch
        {
            0 => "No BIMI record was found.",
            1 => string.IsNullOrWhiteSpace(f.LogoUrl) ? "The record has no logo URL (l=)." : "The record names a logo" + (f.CertificateUrl is null ? "." : " and a mark certificate."),
            _ => "More than one BIMI record is published; mail clients ignore them.",
        });
        var recommendation = cell.Text switch
        {
            "BIMI1" => "No BIMI record change indicated by this DNS check.",
            "Not found" => "Optional: publish a BIMI record to show your logo in supporting inboxes (requires DMARC enforcement).",
            "Unverified" => "The DNS answers could not be confirmed; the next scan checks again.",
            _ => "Publish exactly one record: v=BIMI1; l=https://…/logo.svg; a=https://…/vmc.pem",
        };
        return new MailCheck("BIMI record", cell.Text, cell.Tone, lines, f.Records, recommendation);
    }

    private static MailCheck LogoCard(BimiFacts f)
    {
        if (f.Logo is null)
        {
            return new MailCheck("Logo", "Not checked", Tone.Neutral, ["No logo URL to check."], [], "Publish an SVG Tiny PS logo over HTTPS.");
        }

        var recommendation = f.Logo.Status == "Valid"
            ? "No logo change indicated by this check."
            : "Serve a square SVG Tiny PS logo (baseProfile=\"tiny-ps\", with <title>, no scripts or external links) over HTTPS.";
        return new MailCheck("Logo", f.Logo.Status, f.Logo.Tone, [f.Logo.Detail], Clip(f.LogoUrl) is { } u ? [u] : [], recommendation);
    }

    private static MailCheck CertificateCard(BimiFacts f)
    {
        if (f.Certificate is null)
        {
            return new MailCheck("Mark certificate", "None", Tone.Neutral, ["No mark certificate (a=) is published."], [],
                "Gmail and Apple Mail show the logo only with a Verified or Common Mark Certificate (VMC/CMC).");
        }

        var recommendation = f.Certificate.Status switch
        {
            "Valid" => "No certificate change indicated by this check.",
            "Expired" => "Renew the mark certificate and publish the new PEM file.",
            _ => "Publish a VMC or CMC from an authorised issuer as a PEM file over HTTPS.",
        };
        return new MailCheck("Mark certificate", f.Certificate.Status, f.Certificate.Tone, [f.Certificate.Detail], Clip(f.CertificateUrl) is { } u ? [u] : [], recommendation);
    }

    private static MailCheck DmarcCard(DmarcResult d)
    {
        var line = d.Enforces ? $"DMARC is enforced ({d.Status})." : $"DMARC is {d.Status.ToLowerInvariant()}: BIMI needs p=quarantine or p=reject for all mail.";
        return new MailCheck("DMARC requirement", d.Enforces ? "Met" : "Not met", d.Enforces ? Tone.Good : Tone.Warn, [line], d.Record is null ? [] : [d.Record],
            d.Enforces ? "No DMARC change needed for BIMI." : "Move DMARC to p=quarantine (pct=100) or p=reject before relying on BIMI.");
    }
}
