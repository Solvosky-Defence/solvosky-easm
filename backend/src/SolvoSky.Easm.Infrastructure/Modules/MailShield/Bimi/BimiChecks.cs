using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

using SolvoSky.Easm.Infrastructure.Scanning.Evidence;

namespace SolvoSky.Easm.Infrastructure.Modules.MailShield.Bimi;

internal sealed record LogoResult(string Status, string Tone, string Detail);

internal sealed record MarkCertificateResult(string Status, string Tone, string Detail);

/// <summary>
/// BIMI logo and mark certificate checks. Files are only parsed as text / certificates, never rendered or executed.
/// </summary>
internal static class BimiChecks
{
    public const int MaxLogoBytes = 1024 * 1024;
    public const int MaxCertificateBytes = 256 * 1024;
    public const int RecommendedLogoBytes = 32 * 1024;

    /// <summary>Verified Mark Certificate / Common Mark Certificate extended key usage (BIMI).</summary>
    public const string BimiKeyUsageOid = "1.3.6.1.5.5.7.3.31";

    /// <summary>SVG Tiny Portable/Secure checks: SVG root with baseProfile="tiny-ps", no script, no external references.</summary>
    public static LogoResult CheckLogo(byte[] body)
    {
        var text = Encoding.UTF8.GetString(body);
        var root = text.IndexOf("<svg", StringComparison.OrdinalIgnoreCase);
        if (root < 0)
        {
            return new LogoResult("Not SVG", Tone.Bad, "The logo is not an SVG file.");
        }

        var rootEnd = text.IndexOf('>', root);
        var rootTag = rootEnd > root ? text[root..rootEnd] : text[root..];
        var problems = new List<string>();
        if (!rootTag.Contains("baseProfile=\"tiny-ps\"", StringComparison.OrdinalIgnoreCase) && !rootTag.Contains("baseProfile='tiny-ps'", StringComparison.OrdinalIgnoreCase))
        {
            problems.Add("baseProfile=\"tiny-ps\" is missing");
        }

        if (text.Contains("<script", StringComparison.OrdinalIgnoreCase))
        {
            problems.Add("contains script");
        }

        if (text.Contains("xlink:href=\"http", StringComparison.OrdinalIgnoreCase) || text.Contains("href=\"http", StringComparison.OrdinalIgnoreCase))
        {
            problems.Add("references external content");
        }

        if (!text.Contains("<title", StringComparison.OrdinalIgnoreCase))
        {
            problems.Add("has no <title>");
        }

        var size = $"{body.Length / 1024.0:0.#} KB";
        if (problems.Count > 0)
        {
            return new LogoResult("Not Tiny PS", Tone.Warn, $"SVG ({size}) but not SVG Tiny PS: {string.Join(", ", problems)}.");
        }

        return body.Length > RecommendedLogoBytes
            ? new LogoResult("Valid", Tone.Good, $"SVG Tiny PS, {size} (above the recommended 32 KB).")
            : new LogoResult("Valid", Tone.Good, $"SVG Tiny PS, {size}.");
    }

    /// <summary>First certificate of a PEM chain: BIMI key usage, validity dates, issuer and subject.</summary>
    public static MarkCertificateResult CheckCertificate(byte[] body, DateTimeOffset now)
    {
        X509Certificate2 certificate;
        try
        {
            certificate = X509Certificate2.CreateFromPem(Encoding.ASCII.GetString(body));
        }
        catch (Exception exception) when (exception is CryptographicException or ArgumentException)
        {
            return new MarkCertificateResult("Invalid", Tone.Bad, "The file is not a PEM certificate.");
        }

        using (certificate)
        {
            var issuer = Scanning.OutboundSafety.CleanText(certificate.GetNameInfo(X509NameType.SimpleName, forIssuer: true), 100) ?? "unknown issuer";
            var subject = Scanning.OutboundSafety.CleanText(certificate.GetNameInfo(X509NameType.SimpleName, forIssuer: false), 100) ?? "unknown subject";
            var expires = new DateTimeOffset(certificate.NotAfter.ToUniversalTime(), TimeSpan.Zero);
            var isMark = certificate.Extensions.OfType<X509EnhancedKeyUsageExtension>()
                .Any(e => e.EnhancedKeyUsages.Cast<Oid>().Any(o => o.Value == BimiKeyUsageOid));
            var detail = $"{subject} · issued by {issuer} · valid until {expires:yyyy-MM-dd}.";
            if (!isMark)
            {
                return new MarkCertificateResult("Not a mark certificate", Tone.Bad, "The certificate has no BIMI key usage. " + detail);
            }

            if (expires < now)
            {
                return new MarkCertificateResult("Expired", Tone.Bad, detail);
            }

            return certificate.NotBefore.ToUniversalTime() > now.UtcDateTime
                ? new MarkCertificateResult("Not yet valid", Tone.Warn, detail)
                : new MarkCertificateResult("Valid", Tone.Good, detail);
        }
    }
}
