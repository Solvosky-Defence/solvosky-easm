using System.Globalization;
using System.Text;

namespace SolvoSky.Easm.Infrastructure.Modules.AssetScope.SubdomainMapper.Discovery;

/// <summary>Who issued the newest certificate a Certificate Transparency log lists for a name.</summary>
internal sealed record CertificateHint(string Issuer, DateTimeOffset? NotAfter);

/// <summary>
/// "Issued by" from Certificate Transparency logs, for hosts whose own certificate we could not read (not reachable
/// on HTTPS). Keys are names inside the verified domain, or "*.name" for wildcard certificates. Values are plain text
/// (issuer organisation), cleaned and clipped; nothing here is trusted beyond display.
/// </summary>
internal static class CertificateHints
{
    private const int MaxIssuerLength = 100;

    public static void Add(Dictionary<string, CertificateHint> hints, string? names, string? issuerDn, DateTimeOffset? notAfter, string rootDomain, int maxEntries)
    {
        var issuer = Organization(issuerDn);
        if (issuer is null || string.IsNullOrWhiteSpace(names))
        {
            return;
        }

        foreach (var part in names.Split(['\n', '\r', ',', ' '], StringSplitOptions.RemoveEmptyEntries))
        {
            var raw = part.Trim().ToLowerInvariant();
            var wildcard = raw.StartsWith("*.", StringComparison.Ordinal);
            if (!CandidateNames.TryNormalize(wildcard ? raw[2..] : raw, rootDomain, out var name))
            {
                continue;
            }

            var key = wildcard ? "*." + name : name;
            if (hints.TryGetValue(key, out var current))
            {
                if ((notAfter ?? DateTimeOffset.MinValue) > (current.NotAfter ?? DateTimeOffset.MinValue))
                {
                    hints[key] = new CertificateHint(issuer, notAfter); // newest certificate wins
                }
            }
            else if (hints.Count < maxEntries)
            {
                hints[key] = new CertificateHint(issuer, notAfter);
            }
        }
    }

    /// <summary>The hint for a host: its own certificate, else a wildcard certificate of its parent.</summary>
    public static CertificateHint? For(IReadOnlyDictionary<string, CertificateHint> hints, string name)
    {
        if (hints.TryGetValue(name, out var exact))
        {
            return exact;
        }

        var dot = name.IndexOf('.', StringComparison.Ordinal);
        return dot > 0 && hints.TryGetValue("*." + name[(dot + 1)..], out var wildcard) ? wildcard : null;
    }

    /// <summary>Keeps the newest hint per key when several sources report the same name.</summary>
    public static void Merge(Dictionary<string, CertificateHint> into, IReadOnlyDictionary<string, CertificateHint>? from)
    {
        if (from is null)
        {
            return;
        }

        foreach (var (key, hint) in from)
        {
            if (!into.TryGetValue(key, out var current) || (hint.NotAfter ?? DateTimeOffset.MinValue) > (current.NotAfter ?? DateTimeOffset.MinValue))
            {
                into[key] = hint;
            }
        }
    }

    /// <summary>Organisation (O=) of an issuer distinguished name, else its common name (CN=).</summary>
    internal static string? Organization(string? distinguishedName)
    {
        if (string.IsNullOrWhiteSpace(distinguishedName) || distinguishedName.Length > 1000)
        {
            return null;
        }

        string? organization = null;
        string? commonName = null;
        foreach (var part in SplitDn(distinguishedName))
        {
            var equals = part.IndexOf('=', StringComparison.Ordinal);
            if (equals <= 0)
            {
                continue;
            }

            var type = part[..equals].Trim();
            var value = part[(equals + 1)..].Trim().Trim('"').Trim();
            if (type.Equals("O", StringComparison.OrdinalIgnoreCase))
            {
                organization ??= value;
            }
            else if (type.Equals("CN", StringComparison.OrdinalIgnoreCase))
            {
                commonName ??= value;
            }
        }

        return Clean(organization) ?? Clean(commonName);
    }

    public static DateTimeOffset? ParseDate(string? value) =>
        DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var parsed)
            ? parsed
            : null;

    private static IEnumerable<string> SplitDn(string dn)
    {
        var current = new StringBuilder();
        var quoted = false;
        foreach (var c in dn)
        {
            if (c == '"')
            {
                quoted = !quoted;
            }

            if (c == ',' && !quoted)
            {
                yield return current.ToString();
                current.Clear();
                continue;
            }

            current.Append(c);
        }

        yield return current.ToString();
    }

    private static string? Clean(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var text = new string(value.Where(c => !char.IsControl(c)).ToArray()).Trim();
        return text.Length == 0 ? null : text.Length > MaxIssuerLength ? text[..MaxIssuerLength] : text;
    }
}
