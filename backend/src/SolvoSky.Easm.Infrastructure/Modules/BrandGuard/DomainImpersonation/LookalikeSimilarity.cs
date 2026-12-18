using System.Text;

namespace SolvoSky.Easm.Infrastructure.Modules.BrandGuard.DomainImpersonation;

/// <summary>
/// How similar a look-alike is to the customer's domain, 0–100 (100 = the same name). The names are compared as a
/// person reads them: Unicode and ASCII look-alike letters count as the letter they imitate (раураl = paypal), one
/// typo costs less on a long name than on a short one (Damerau-Levenshtein, transpositions count once), a name that
/// contains the whole brand (varachha-login) stays high, and another top-level domain costs a few points.
/// </summary>
internal static class LookalikeSimilarity
{
    private const double OtherSuffixPenalty = 0.06;

    /// <summary>ASCII pairs read as one letter, applied when comparing (rn → m, vv → w, cl → d, 0 → o, 1 → l).</summary>
    private static readonly (string From, string To)[] Skeleton = [("rn", "m"), ("vv", "w"), ("cl", "d"), ("0", "o"), ("1", "l")];

    public static int Score(DomainParts original, string candidateDomain)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(candidateDomain);
        var unicode = LookalikeGenerator.ToUnicode(candidateDomain).ToLowerInvariant();
        return Math.Max(RegisteredScore(original, unicode), SubdomainScore(original, unicode));
    }

    /// <summary>The registered name (label and suffix) compared with the customer's.</summary>
    private static int RegisteredScore(DomainParts original, string unicode)
    {
        var candidate = Split(unicode, original);
        if (candidate is null)
        {
            return 0;
        }

        var brand = original.Label;
        var label = Latin(candidate.Value.Label);

        // Best of the label as written and as read (look-alike pairs folded); hyphens are not read as letters.
        var best = Math.Max(Similar(brand, label), Similar(brand, Fold(label)));
        best = Math.Max(best, Similar(brand, label.Replace("-", string.Empty, StringComparison.Ordinal)));
        if (label.Contains(brand, StringComparison.Ordinal) && label != brand)
        {
            // The whole brand plus words: the brand is what the reader sees.
            best = Math.Max(best, 0.62 + (0.33 * brand.Length / label.Length));
        }

        var visuallySame = label == brand || Fold(label) == brand;
        if (candidate.Value.Suffix != original.Suffix)
        {
            best -= OtherSuffixPenalty;
        }

        var score = (int)Math.Round(best * 100, MidpointRounding.AwayFromZero);

        // Only the identical name is 100.
        var max = visuallySame && candidate.Value.Suffix == original.Suffix && unicode != original.Name ? 99 : 98;
        return Math.Clamp(score, 0, unicode == original.Name ? 100 : max);
    }

    /// <summary>
    /// A brand-named host under someone else's domain (kalupurbank.zapto.xyz): the best of its subdomain labels scored
    /// like a registered name under the customer's suffix, less 10 points – the domain itself is not the look-alike.
    /// </summary>
    private static int SubdomainScore(DomainParts original, string unicode)
    {
        var parts = DomainSuffixes.Registrable(unicode);
        if (parts is null || unicode.Length <= parts.Name.Length)
        {
            return 0;
        }

        var labels = unicode[..^(parts.Name.Length + 1)].Split('.', StringSplitOptions.RemoveEmptyEntries);
        var best = labels.Where(l => l != "www").Select(l => RegisteredScore(original, $"{l}.{original.Suffix}")).DefaultIfEmpty(0).Max();
        return Math.Clamp(best - 10, 0, 98);
    }

    /// <summary>Damerau-Levenshtein distance (optimal string alignment): insert, delete, replace, swap neighbours.</summary>
    public static int Distance(string a, string b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        var d = new int[a.Length + 1, b.Length + 1];
        for (var i = 0; i <= a.Length; i++)
        {
            d[i, 0] = i;
        }

        for (var j = 0; j <= b.Length; j++)
        {
            d[0, j] = j;
        }

        for (var i = 1; i <= a.Length; i++)
        {
            for (var j = 1; j <= b.Length; j++)
            {
                var cost = a[i - 1] == b[j - 1] ? 0 : 1;
                d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + cost);
                if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1])
                {
                    d[i, j] = Math.Min(d[i, j], d[i - 2, j - 2] + 1);
                }
            }
        }

        return d[a.Length, b.Length];
    }

    private static double Similar(string a, string b)
    {
        var longest = Math.Max(a.Length, b.Length);
        return longest == 0 ? 0 : 1.0 - ((double)Distance(a, b) / longest);
    }

    /// <summary>Unicode look-alike letters replaced by the Latin letter they imitate.</summary>
    private static string Latin(string label)
    {
        var builder = new StringBuilder(label.Length);
        foreach (var c in label)
        {
            builder.Append(LookalikeGenerator.UnicodeSkeleton.TryGetValue(c, out var latin) ? latin : c);
        }

        return builder.ToString();
    }

    internal static string Fold(string label)
    {
        foreach (var (from, to) in Skeleton)
        {
            label = label.Replace(from, to, StringComparison.Ordinal);
        }

        return label;
    }

    /// <summary>Label and suffix of a candidate, read with the suffix rules (a joined-suffix name such as varachhabank.in has suffix "in").</summary>
    private static (string Label, string Suffix)? Split(string unicodeName, DomainParts original)
    {
        if (unicodeName.EndsWith("." + original.Suffix, StringComparison.Ordinal))
        {
            var label = unicodeName[..^(original.Suffix.Length + 1)];
            return label.Contains('.', StringComparison.Ordinal) ? null : (label, original.Suffix);
        }

        var parts = DomainSuffixes.Registrable(unicodeName);
        return parts is null ? null : (parts.Label, parts.Suffix);
    }
}
