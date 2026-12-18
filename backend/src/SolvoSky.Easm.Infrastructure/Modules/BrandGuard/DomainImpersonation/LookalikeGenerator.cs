using System.Globalization;
using System.Text;

namespace SolvoSky.Easm.Infrastructure.Modules.BrandGuard.DomainImpersonation;

/// <summary>A registrable domain split into its own label and the public suffix it is registered under.</summary>
internal sealed record DomainParts(string Label, string Suffix)
{
    public string Name => $"{Label}.{Suffix}";
}

/// <summary>
/// Public suffixes that have two labels (co.in, bank.in, co.uk …), enough to find the registrable domain of the names
/// customers verify. Everything else is treated as a one-label top-level domain.
/// </summary>
internal static class DomainSuffixes
{
    private static readonly HashSet<string> TwoLabel = new(StringComparer.Ordinal)
    {
        // India (incl. the bank.in / fin.in zones for banks and financial institutions).
        "co.in", "net.in", "org.in", "gen.in", "firm.in", "ind.in", "ac.in", "edu.in", "res.in", "gov.in", "mil.in", "nic.in",
        "bank.in", "fin.in",
        // Common elsewhere.
        "co.uk", "org.uk", "me.uk", "ltd.uk", "plc.uk", "ac.uk", "gov.uk", "net.uk",
        "com.au", "net.au", "org.au", "edu.au", "gov.au",
        "co.nz", "co.za", "co.jp", "co.kr", "co.id", "co.th", "co.il",
        "com.br", "com.sg", "com.my", "com.cn", "com.hk", "com.tw", "com.mx", "com.ar", "com.tr", "com.pk", "com.bd",
        "com.np", "com.lk", "com.sa", "com.eg", "com.ng", "com.ph", "com.vn", "com.ua",
        "net.br", "org.br", "gov.br", "net.cn", "org.cn",
    };

    /// <summary>The registrable domain of a host name (onlinesbi.sbi.bank.in → sbi + bank.in); null for a bare suffix.</summary>
    public static DomainParts? Registrable(string host)
    {
        ArgumentNullException.ThrowIfNull(host);
        var labels = host.Trim().TrimEnd('.').ToLowerInvariant().Split('.');
        if (labels.Length < 2 || labels.Any(l => l.Length == 0))
        {
            return null;
        }

        var lastTwo = $"{labels[^2]}.{labels[^1]}";
        if (TwoLabel.Contains(lastTwo))
        {
            return labels.Length >= 3 ? new DomainParts(labels[^3], lastTwo) : null;
        }

        return new DomainParts(labels[^2], labels[^1]);
    }
}

/// <summary>
/// One possible look-alike. <paramref name="Domain"/> is the ASCII (punycode) name DNS knows, <paramref name="Display"/>
/// the name as a person sees it (Unicode for internationalised names), <paramref name="Technique"/> how it was made,
/// <paramref name="FoundIn"/> the outside sources that saw the name (certificate logs, newly registered domains).
/// </summary>
internal sealed record LookalikeCandidate(string Domain, string Display, string Technique, IReadOnlyList<string>? FoundIn = null);

/// <summary>
/// Makes the look-alike names of a domain, as typo-squatters do (the dnstwist techniques): letters missing, doubled,
/// swapped or replaced by a neighbouring key, look-alike letters (ASCII and Unicode), flipped bits, hyphens, vowel swaps,
/// the brand joined with common words, and the same name under other top-level domains. Pure code, no network. The most
/// convincing kinds come first, so a cap keeps the best ones.
/// </summary>
internal static class LookalikeGenerator
{
    public const string Omission = "Missing letter";
    public const string Repetition = "Doubled letter";
    public const string Transposition = "Swapped letters";
    public const string Replacement = "Wrong key";
    public const string Insertion = "Extra key";
    public const string Homoglyph = "Look-alike letters";
    public const string UnicodeHomoglyph = "Unicode look-alike";
    public const string Bitsquatting = "Bit flip";
    public const string Hyphenation = "Hyphen added";
    public const string VowelSwap = "Vowel swap";
    public const string Combo = "Brand + word";
    public const string TldSwap = "Other TLD";
    public const string JoinedSuffix = "Joined suffix";
    public const string Subdomain = "Dot added";
    public const string Previous = "Found earlier";
    public const string CertificateLog = "Certificate log";
    public const string NewRegistration = "New registration";

    /// <summary>Top-level domains a look-alike is commonly registered under (cheap, popular or abused for phishing).</summary>
    public static readonly IReadOnlyList<string> CommonTlds =
    [
        "com", "in", "net", "org", "co.in", "net.in", "org.in", "co", "io", "info", "biz", "online", "site", "xyz", "top",
        "live", "app", "shop", "store", "tech", "club", "cc", "us", "me", "finance", "money", "cloud", "website", "space",
        "icu", "vip", "ltd", "support", "services", "digital", "link", "click", "help", "page", "pro",
    ];

    /// <summary>Words phishers join with a brand (varachha-login, securevarachha …).</summary>
    public static readonly IReadOnlyList<string> ComboWords =
    [
        "login", "secure", "online", "netbanking", "bank", "banking", "pay", "app", "support", "help", "verify", "update",
        "kyc", "account", "portal", "mobile", "india", "official", "customer", "care", "service", "my", "web", "mail", "auth",
        "signin", "net", "cards", "loan", "rewards", "offer", "alert", "ebank", "ibank",
    ];

    private static readonly string[] QwertyRows = ["1234567890-", "qwertyuiop", "asdfghjkl", "zxcvbnm"];

    private static readonly Dictionary<char, string> Neighbours = BuildNeighbours();

    /// <summary>ASCII look-alikes: a letter (or pair) and what it can be mistaken for.</summary>
    private static readonly (string From, string To)[] AsciiGlyphs =
    [
        ("m", "rn"), ("rn", "m"), ("w", "vv"), ("vv", "w"), ("d", "cl"), ("cl", "d"), ("m", "nn"), ("o", "0"), ("0", "o"),
        ("l", "1"), ("1", "l"), ("i", "1"), ("l", "i"), ("i", "l"), ("g", "q"), ("q", "g"), ("u", "v"), ("v", "u"),
        ("e", "c"), ("a", "o"), ("s", "5"), ("b", "6"), ("z", "2"), ("h", "n"), ("n", "h"), ("k", "lc"), ("ii", "u"),
    ];

    /// <summary>Unicode letters that look like Latin ones (Cyrillic, Greek, Latin with marks); registered as punycode.</summary>
    private static readonly Dictionary<char, string> UnicodeGlyphs = new()
    {
        ['a'] = "аạàáâãäå",
        ['b'] = "ḃ",
        ['c'] = "сçċ",
        ['d'] = "ԁḍ",
        ['e'] = "еẹèéêë",
        ['g'] = "ġ",
        ['h'] = "һ",
        ['i'] = "іíìîï",
        ['j'] = "ј",
        ['k'] = "κ",
        ['l'] = "ӏḷ",
        ['m'] = "ṃ",
        ['n'] = "ոñṅ",
        ['o'] = "оοọòóôõö",
        ['p'] = "р",
        ['q'] = "ԛ",
        ['r'] = "ṛ",
        ['s'] = "ѕṣ",
        ['t'] = "ṭ",
        ['u'] = "υùúûü",
        ['v'] = "ѵ",
        ['w'] = "ԝẉ",
        ['x'] = "х",
        ['y'] = "уýÿ",
        ['z'] = "ẓ",
    };

    private static readonly IdnMapping Idn = new() { AllowUnassigned = false, UseStd3AsciiRules = true };

    /// <summary>Latin letters the Unicode look-alikes stand for (for the similarity score).</summary>
    public static readonly IReadOnlyDictionary<char, char> UnicodeSkeleton = UnicodeGlyphs
        .SelectMany(g => g.Value.Select(c => (Glyph: c, Latin: g.Key)))
        .GroupBy(x => x.Glyph)
        .ToDictionary(g => g.Key, g => g.First().Latin);

    /// <summary>
    /// Look-alikes of <paramref name="original"/>, most convincing first, without the original itself, at most
    /// <paramref name="max"/>. Every name is a valid DNS name (labels of a–z, 0–9 and inner hyphens, or punycode).
    /// </summary>
    public static IReadOnlyList<LookalikeCandidate> Generate(DomainParts original, int max)
    {
        ArgumentNullException.ThrowIfNull(original);
        var label = original.Label;
        var suffix = original.Suffix;
        var seen = new HashSet<string>(StringComparer.Ordinal) { original.Name };
        var result = new List<LookalikeCandidate>();

        void Add(string candidateLabel, string candidateSuffix, string technique)
        {
            if (result.Count >= max)
            {
                return;
            }

            var unicode = $"{candidateLabel}.{candidateSuffix}";
            string ascii;
            try
            {
                ascii = Idn.GetAscii(unicode);
            }
            catch (ArgumentException)
            {
                return; // not a valid internationalised name
            }

            if (!IsValidName(ascii) || !seen.Add(ascii))
            {
                return;
            }

            result.Add(new LookalikeCandidate(ascii, unicode, technique));
        }

        // 1. The same name under other top-level domains: as convincing as it gets.
        foreach (var tld in CommonTlds.Where(t => t != suffix))
        {
            Add(label, tld, TldSwap);
        }

        // 2. Look-alike letters and typos under the original suffix, then under .com and .in.
        string[] typoSuffixes = [suffix, .. new[] { "com", "in" }.Where(s => s != suffix)];
        foreach (var typoSuffix in typoSuffixes)
        {
            foreach (var (variant, technique) in Typos(label))
            {
                Add(variant, typoSuffix, technique);
            }
        }

        // 3. A suffix of two labels joined to the name (varachha.bank.in → varachhabank.in, varachha-bank.in).
        if (suffix.Contains('.', StringComparison.Ordinal))
        {
            var dot = suffix.IndexOf('.', StringComparison.Ordinal);
            var first = suffix[..dot];
            var rest = suffix[(dot + 1)..];
            foreach (var tld in new[] { rest, "com", "in", "net", "co.in" }.Distinct(StringComparer.Ordinal))
            {
                Add(label + first, tld, JoinedSuffix);
                Add($"{label}-{first}", tld, JoinedSuffix);
            }
        }

        // 4. "www" or a dot dropped into the name (wwwvarachha.com, var.achha.com is a subdomain, so only the joined form).
        foreach (var tld in typoSuffixes)
        {
            Add("www" + label, tld, Subdomain);
            Add("www-" + label, tld, Subdomain);
        }

        // 5. The brand with common words, under the original suffix, .com and .in.
        foreach (var tld in typoSuffixes)
        {
            foreach (var word in ComboWords)
            {
                Add($"{label}-{word}", tld, Combo);
                Add($"{word}-{label}", tld, Combo);
                Add(label + word, tld, Combo);
                Add(word + label, tld, Combo);
            }
        }

        // 6. Typos under the remaining common TLDs, while there is room.
        foreach (var tld in CommonTlds.Where(t => !typoSuffixes.Contains(t)))
        {
            foreach (var (variant, technique) in Typos(label).Where(t => t.Technique is Omission or Transposition or Repetition or Homoglyph))
            {
                Add(variant, tld, technique);
            }
        }

        return result;
    }

    /// <summary>Typo and look-alike variants of one label (without a suffix), most convincing kinds first.</summary>
    public static IEnumerable<(string Label, string Technique)> Typos(string label)
    {
        ArgumentNullException.ThrowIfNull(label);

        // Look-alike letters (ASCII), one place at a time.
        foreach (var (from, to) in AsciiGlyphs)
        {
            for (var i = label.IndexOf(from, StringComparison.Ordinal); i >= 0; i = label.IndexOf(from, i + 1, StringComparison.Ordinal))
            {
                yield return (string.Concat(label.AsSpan(0, i), to, label.AsSpan(i + from.Length)), Homoglyph);
            }
        }

        // Unicode look-alikes, one letter at a time.
        for (var i = 0; i < label.Length; i++)
        {
            if (UnicodeGlyphs.TryGetValue(label[i], out var glyphs))
            {
                foreach (var glyph in glyphs)
                {
                    yield return (string.Concat(label.AsSpan(0, i), glyph.ToString(), label.AsSpan(i + 1)), UnicodeHomoglyph);
                }
            }
        }

        for (var i = 0; i < label.Length; i++)
        {
            yield return (label.Remove(i, 1), Omission);
        }

        for (var i = 0; i < label.Length - 1; i++)
        {
            if (label[i] != label[i + 1])
            {
                var chars = label.ToCharArray();
                (chars[i], chars[i + 1]) = (chars[i + 1], chars[i]);
                yield return (new string(chars), Transposition);
            }
        }

        for (var i = 0; i < label.Length; i++)
        {
            yield return (label.Insert(i, label[i].ToString()), Repetition);
        }

        for (var i = 0; i < label.Length; i++)
        {
            if (Neighbours.TryGetValue(label[i], out var keys))
            {
                foreach (var key in keys)
                {
                    yield return (string.Concat(label.AsSpan(0, i), key.ToString(), label.AsSpan(i + 1)), Replacement);
                }
            }
        }

        const string vowels = "aeiou";
        for (var i = 0; i < label.Length; i++)
        {
            if (vowels.Contains(label[i], StringComparison.Ordinal))
            {
                foreach (var vowel in vowels.Where(v => v != label[i]))
                {
                    yield return (string.Concat(label.AsSpan(0, i), vowel.ToString(), label.AsSpan(i + 1)), VowelSwap);
                }
            }
        }

        for (var i = 1; i < label.Length; i++)
        {
            yield return (label.Insert(i, "-"), Hyphenation);
        }

        for (var i = 0; i < label.Length; i++)
        {
            if (Neighbours.TryGetValue(label[i], out var keys))
            {
                foreach (var key in keys)
                {
                    yield return (label.Insert(i, key.ToString()), Insertion);
                    yield return (label.Insert(i + 1, key.ToString()), Insertion);
                }
            }
        }

        for (var i = 0; i < label.Length; i++)
        {
            for (var bit = 0; bit < 8; bit++)
            {
                var flipped = (char)(label[i] ^ (1 << bit));
                if (flipped is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-')
                {
                    yield return (string.Concat(label.AsSpan(0, i), flipped.ToString(), label.AsSpan(i + 1)), Bitsquatting);
                }
            }
        }
    }

    /// <summary>A name DNS accepts: 2+ labels of 1–63 characters (a–z, 0–9, inner hyphens; "xn--" for punycode), ≤ 253 in all.</summary>
    public static bool IsValidName(string name)
    {
        if (string.IsNullOrEmpty(name) || name.Length > 253)
        {
            return false;
        }

        var labels = name.Split('.');
        if (labels.Length < 2)
        {
            return false;
        }

        foreach (var l in labels)
        {
            if (l.Length is 0 or > 63 || l[0] == '-' || l[^1] == '-' || l.Any(c => c is not ((>= 'a' and <= 'z') or (>= '0' and <= '9') or '-')))
            {
                return false;
            }

            if (l.Length >= 4 && l[2] == '-' && l[3] == '-' && !l.StartsWith("xn--", StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The Unicode form of a punycode name (for display), or the name itself.</summary>
    public static string ToUnicode(string ascii)
    {
        try
        {
            return Idn.GetUnicode(ascii);
        }
        catch (ArgumentException)
        {
            return ascii;
        }
    }

    private static Dictionary<char, string> BuildNeighbours()
    {
        var map = new Dictionary<char, StringBuilder>();
        for (var row = 0; row < QwertyRows.Length; row++)
        {
            for (var col = 0; col < QwertyRows[row].Length; col++)
            {
                var key = QwertyRows[row][col];
                var near = new StringBuilder();
                foreach (var (r, c) in new[] { (row, col - 1), (row, col + 1), (row - 1, col), (row - 1, col + 1), (row + 1, col), (row + 1, col - 1) })
                {
                    if (r >= 0 && r < QwertyRows.Length && c >= 0 && c < QwertyRows[r].Length)
                    {
                        near.Append(QwertyRows[r][c]);
                    }
                }

                map[key] = near;
            }
        }

        return map.ToDictionary(m => m.Key, m => m.Value.ToString());
    }
}