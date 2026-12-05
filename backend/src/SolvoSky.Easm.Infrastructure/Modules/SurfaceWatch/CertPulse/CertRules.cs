using System.Globalization;

using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Scanning;
using SolvoSky.Easm.Infrastructure.Scanning.Evidence;

namespace SolvoSky.Easm.Infrastructure.Modules.SurfaceWatch.CertPulse;

internal sealed record CertOutcome(RuleResult Rule, FindingEvidence Evidence);

/// <summary>
/// CertPulse rules for the certificate a site presents on port 443. The worst problem decides the severity:
/// expired Critical; not yet valid, wrong host name, self-signed, untrusted issuer or a failed handshake High;
/// 7 days or less left High; 30 days or less Medium; incomplete chain, weak key (RSA under 2048 bits), SHA-1/MD5
/// signature or TLS 1.0/1.1 negotiated Medium; otherwise Low. Certificate state: Expired / Invalid / Expiring / Valid;
/// SSL protection: Protected / Warning / Not detected or invalid.
/// </summary>
internal static class CertRules
{
    public const string Valid = "Valid";
    public const string Expiring = "Expiring";
    public const string Expired = "Expired";
    public const string Invalid = "Invalid";

    public const string Protected = "Protected";
    public const string Warning = "Warning";
    public const string NotProtected = "Not detected / Invalid";

    private const int ExpiringDays = 30;
    private const int UrgentDays = 7;
    private const int MinRsaBits = 2048;

    public static CertOutcome Evaluate(string host, TlsObservation tls, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        ArgumentNullException.ThrowIfNull(tls);
        var problems = new List<(FindingSeverity Severity, string Text)>();
        var invalid = false;

        if (!tls.HasCertificate)
        {
            problems.Add((FindingSeverity.High, "HTTPS handshake failed: the site presented no usable certificate"));
            invalid = true;
        }
        else
        {
            var notAfter = tls.NotAfter!.Value;
            var daysLeft = (int)Math.Floor((notAfter - now).TotalDays);
            if (now > notAfter)
            {
                problems.Add((FindingSeverity.Critical, $"Certificate expired on {Day(notAfter)}"));
            }
            else if (daysLeft <= UrgentDays)
            {
                problems.Add((FindingSeverity.High, $"Certificate expires in {Days(daysLeft)}"));
            }
            else if (daysLeft <= ExpiringDays)
            {
                problems.Add((FindingSeverity.Medium, $"Certificate expires in {Days(daysLeft)}"));
            }

            if (tls.NotBefore is { } notBefore && now < notBefore)
            {
                problems.Add((FindingSeverity.High, $"Certificate is not valid before {Day(notBefore)}"));
                invalid = true;
            }

            if (tls.NameMismatch)
            {
                problems.Add((FindingSeverity.High, $"Certificate does not cover {host}"));
                invalid = true;
            }

            if (tls.SelfSigned)
            {
                problems.Add((FindingSeverity.High, "Self-signed certificate: browsers show a warning"));
                invalid = true;
            }
            else if (tls.UntrustedRoot)
            {
                problems.Add((FindingSeverity.High, "Issued by a certificate authority browsers do not trust"));
                invalid = true;
            }
            else if (tls.IncompleteChain)
            {
                problems.Add((FindingSeverity.Medium, "Incomplete chain: the server does not send the intermediate certificate"));
            }

            if (!tls.HandshakeCompleted)
            {
                problems.Add((FindingSeverity.High, "HTTPS handshake failed after the certificate was sent"));
                invalid = true;
            }

            if (tls.KeyAlgorithm == "RSA" && tls.KeySize is { } bits && bits < MinRsaBits)
            {
                problems.Add((FindingSeverity.Medium, $"Weak key: RSA {bits.ToString(CultureInfo.InvariantCulture)} bits"));
            }

            if (tls.SignatureAlgorithm is { } signature
                && (signature.Contains("sha1", StringComparison.OrdinalIgnoreCase) || signature.Contains("md5", StringComparison.OrdinalIgnoreCase)))
            {
                problems.Add((FindingSeverity.Medium, $"Weak signature algorithm: {signature}"));
            }

            if (tls.Protocol is "TLS 1.0" or "TLS 1.1")
            {
                problems.Add((FindingSeverity.Medium, $"Outdated protocol negotiated: {tls.Protocol}"));
            }
        }

        var expired = tls.NotAfter is { } end && now > end;
        var expiring = !expired && tls.NotAfter is { } ends && (ends - now).TotalDays <= ExpiringDays;
        var certState = expired ? Expired : invalid ? Invalid : expiring ? Expiring : Valid;
        var worst = problems.Count == 0 ? FindingSeverity.Low : problems.Max(p => p.Severity);
        var sslState = certState is Expired or Invalid ? NotProtected : problems.Count > 0 ? Warning : Protected;
        var tone = sslState == Protected ? Tone.Good : sslState == Warning ? Tone.Warn : Tone.Bad;
        var issuer = tls.Issuer ?? "Unknown";
        var main = problems.OrderByDescending(p => p.Severity).Select(p => p.Text).FirstOrDefault();

        var columns = new Dictionary<string, CellValue>(StringComparer.Ordinal)
        {
            ["ssl"] = new(sslState, tone),
            ["issuer"] = new(issuer, Tone.Neutral),
            ["expiration"] = new(tls.NotAfter is { } date ? Day(date) : "—", Tone.Neutral),
        };
        var facets = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            ["certState"] = [certState],
            ["sslState"] = [sslState],
            ["issuer"] = [issuer],
        };

        var lines = new List<string>();
        if (tls.HasCertificate)
        {
            lines.Add($"Issued to: {tls.Subject ?? "unknown"}");
            if (tls.DnsNames.Count > 0)
            {
                lines.Add($"Covers: {string.Join(", ", tls.DnsNames.Take(10))}{(tls.DnsNames.Count > 10 ? $" (+{(tls.DnsNames.Count - 10).ToString(CultureInfo.InvariantCulture)} more)" : string.Empty)}");
            }

            lines.Add($"Issuer: {issuer}");
            lines.Add($"Valid from {Day(tls.NotBefore!.Value)} to {Day(tls.NotAfter!.Value)}");
            lines.Add($"Key: {tls.KeyAlgorithm ?? "unknown"}{(tls.KeySize is { } size ? $" {size.ToString(CultureInfo.InvariantCulture)} bits" : string.Empty)} · signature {tls.SignatureAlgorithm ?? "unknown"}");
        }

        if (tls.Protocol is not null)
        {
            lines.Add($"Protocol: {tls.Protocol}");
        }

        lines.AddRange(problems.OrderByDescending(p => p.Severity).Select(p => p.Text));
        var card = new EvidenceCard("TLS certificate", certState, tone, lines, tls.Thumbprint is null ? [] : [$"SHA-256 {tls.Thumbprint}"], Recommendation(certState, problems.Count > 0));
        var summary = main ?? $"Valid certificate by {issuer}";
        return new CertOutcome(new RuleResult(worst, main), new FindingEvidence(summary, null, columns, [card], facets));
    }

    private static string Recommendation(string certState, bool hasProblems) => certState switch
    {
        Expired => "Renew the certificate now and install it on every server behind this name; enable automatic renewal.",
        Invalid => "Install a certificate from a trusted authority that covers this host name, with the full chain.",
        Expiring => "Renew the certificate before it expires; enable automatic renewal (e.g. ACME / Let's Encrypt).",
        _ => hasProblems
            ? "Send the full chain, use an RSA 2048+ or ECDSA key with a SHA-256 signature, and allow only TLS 1.2 and 1.3."
            : "No change indicated by this check.",
    };

    /// <summary>India date (yyyy-MM-dd), like every date in the workspace.</summary>
    private static string Day(DateTimeOffset value) => value.ToOffset(IstCalendar.Offset).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string Days(int days) => days <= 0 ? "less than a day" : days == 1 ? "1 day" : $"{days.ToString(CultureInfo.InvariantCulture)} days";
}