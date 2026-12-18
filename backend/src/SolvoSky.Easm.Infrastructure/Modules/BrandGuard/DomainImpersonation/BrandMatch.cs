using SolvoSky.Easm.Application.Common.Validation;

namespace SolvoSky.Easm.Infrastructure.Modules.BrandGuard.DomainImpersonation;

/// <summary>
/// Decides whether a host name seen in the outside world (a certificate, the newly registered domains list) imitates
/// the customer's brand, and which name the finding is about:
/// <list type="bullet">
/// <item>the brand in the registered name (<c>kalupurbanks.com</c>, <c>vsbank-kyc.top</c>, <c>vsbamk.xyz</c>) → that registered domain;</item>
/// <item>the brand only in a subdomain of someone else's domain (<c>kalupurbank.zapto.xyz</c> on a free host) → the full host name.</item>
/// </list>
/// The customer's own domain and everything under it never matches. Short brands need more proof (fewer false alarms):
/// 3 letters or fewer only the exact name or the brand followed by a hyphen; 4 letters the brand at the start or end
/// of a word of the registered name; 5 or more also inside a subdomain label and one typo away (two from 9 letters), also as read (rn → m, 0 → o).
/// </summary>
internal static class BrandMatch
{
    private const int ContainsFrom = 4;
    private const int FuzzyFrom = 5;
    private const int TwoTyposFrom = 9;

    /// <summary>The name to file the look-alike under, or null when the host does not imitate the brand.</summary>
    public static string? Lookalike(DomainParts original, string host)
    {
        ArgumentNullException.ThrowIfNull(original);
        if (!DomainName.TryNormalize(host.Trim().TrimStart('*', '.'), out var name) || IsOwn(original, name))
        {
            return null;
        }

        var parts = DomainSuffixes.Registrable(name);
        if (parts is null)
        {
            return null;
        }

        var brand = original.Label;
        var registered = parts.Label;
        if (Matches(brand, registered, registrable: true))
        {
            return parts.Name;
        }

        // Only a subdomain carries the brand: someone else's domain (often free hosting or dynamic DNS) with a
        // brand-named host. Too weak for short brands.
        if (brand.Length < FuzzyFrom)
        {
            return null;
        }

        var rest = name.Length > parts.Name.Length ? name[..^(parts.Name.Length + 1)] : string.Empty;
        var labels = rest.Split('.', StringSplitOptions.RemoveEmptyEntries);
        return labels.Any(label => label != "www" && Matches(brand, label, registrable: false)) ? name : null;
    }

    /// <summary>The customer's own registered domain or a name under it.</summary>
    public static bool IsOwn(DomainParts original, string name) =>
        name == original.Name || name.EndsWith("." + original.Name, StringComparison.Ordinal);

    private static bool Matches(string brand, string label, bool registrable)
    {
        var unicode = LookalikeGenerator.ToUnicode(label);
        var read = Read(unicode);
        if (brand.Length < ContainsFrom)
        {
            return registrable && (read == brand || read.StartsWith(brand + "-", StringComparison.Ordinal));
        }

        if (brand.Length < FuzzyFrom)
        {
            // 4 letters: the brand must start or end a word (hdfc.one, hdfcergo…, west88hdfc), not sit inside random letters (fhdfcek).
            return registrable && AtWordEdge(read, brand);
        }

        if (read.Contains(brand, StringComparison.Ordinal) || read.Replace("-", string.Empty, StringComparison.Ordinal).Contains(brand, StringComparison.Ordinal))
        {
            return true;
        }

        // One or two typos away from the brand, on the whole label or on one of its hyphen-separated words.
        var allowed = brand.Length >= TwoTyposFrom ? 2 : 1;
        return new[] { read }.Concat(read.Split('-', StringSplitOptions.RemoveEmptyEntries))
            .Any(word => Math.Abs(word.Length - brand.Length) <= allowed && LookalikeSimilarity.Distance(word, brand) <= allowed);
    }

    /// <summary>The brand at the start or the end of the label or of one of its words (a letter never touches it on that side).</summary>
    private static bool AtWordEdge(string label, string brand)
    {
        for (var i = label.IndexOf(brand, StringComparison.Ordinal); i >= 0; i = label.IndexOf(brand, i + 1, StringComparison.Ordinal))
        {
            var end = i + brand.Length;
            if (i == 0 || !char.IsLetter(label[i - 1]) || end == label.Length || !char.IsLetter(label[end]))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The label as a person reads it: Unicode look-alike letters as Latin, rn → m, vv → w, cl → d, 0 → o, 1 → l.</summary>
    private static string Read(string label)
    {
        var latin = new string([.. label.Select(c => LookalikeGenerator.UnicodeSkeleton.TryGetValue(c, out var l) ? l : c)]);
        return LookalikeSimilarity.Fold(latin);
    }
}
