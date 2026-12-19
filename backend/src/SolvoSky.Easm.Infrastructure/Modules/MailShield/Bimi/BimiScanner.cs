using Microsoft.Extensions.Logging;

using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Persistence;
using SolvoSky.Easm.Infrastructure.Scanning;
using SolvoSky.Easm.Infrastructure.Scanning.Dns;
using SolvoSky.Easm.Infrastructure.Scanning.Evidence;

namespace SolvoSky.Easm.Infrastructure.Modules.MailShield.Bimi;

/// <summary>
/// Email Security › BIMI Records: the default._bimi record, its SVG logo and mark certificate (read over validated
/// HTTPS, size-capped, never rendered). Informational only.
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
                logo = file.Ok ? BimiChecks.CheckLogo(file.Body) with { Image = BimiChecks.StoredImage(file.Body) } : new LogoResult("Unreachable", Tone.Bad, Unreachable(file.Error));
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

        return BimiRules.Evaluate(new BimiFacts(lookup, records, rawLogo, rawCertificate, logo, certificate));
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
    MarkCertificateResult? Certificate);

/// <summary>
/// BIMI is brand display only, so every result is informational (Low). Problems with the record, logo or
/// certificate are still shown in the status ("Needs fixes"), the note and the detail cards.
/// </summary>
internal static class BimiRules
{
    public static MailOutcome Evaluate(BimiFacts f)
    {
        var unverified = f.Lookup.Kind == RecordLookupKind.Unconfirmed;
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
            (severity, note, summary) = (FindingSeverity.Low, MailText.IssueSummary(issues), "Needs fixes");
        }
        else
        {
            (severity, note, summary) = (FindingSeverity.Low, null, f.Certificate is null ? "Published (no certificate)" : "BIMI ready");
        }

        var columns = new Dictionary<string, CellValue>(StringComparer.Ordinal)
        {
            ["bimiVersion"] = versionCell,
            ["logo"] = new(Clip(f.LogoUrl) ?? "—", f.Logo?.Tone ?? Tone.Neutral),
            ["logoImage"] = new(f.Logo?.Image ?? "—", Tone.Neutral), // the logo itself, shown in the Logo column
            ["certificate"] = new(Clip(f.CertificateUrl) ?? "—", f.Certificate?.Tone ?? Tone.Neutral),
            ["certificateKind"] = new(f.Certificate?.Kind ?? "—", Tone.Neutral), // VMC or CMC, shown under the badge
        };

        // Information only: the table row is the whole result (no detail cards).
        return new MailOutcome(new RuleResult(severity, note), new FindingEvidence(summary, null, columns, []), unverified);
    }

    private static string? Clip(string? value) => Scanning.OutboundSafety.CleanText(value, 300);
}