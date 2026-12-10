using System.Globalization;
using System.Text.RegularExpressions;

namespace SolvoSky.Easm.Infrastructure.Modules.VulnIntel.Vulnerabilities;

/// <summary>
/// Compares version numbers the way vendors write them: "2.4.9" &lt; "2.4.10", "1.1.1" &lt; "1.1.1w" (OpenSSL patch letter),
/// "9.0.0-M1" / "2.0-rc1" &lt; "9.0.0" / "2.0" (pre-releases), "8.9" &lt; "8.9p1" (OpenSSH portable).
/// </summary>
internal static partial class SoftwareVersion
{
    private const int MaxLength = 60;

    /// <summary>Words that mark a version before the release itself, in order.</summary>
    private static readonly string[] PreRelease = ["dev", "pre", "alpha", "a", "beta", "b", "m", "milestone", "rc", "cr"];

    [GeneratedRegex("[0-9]+|[a-z]+", RegexOptions.CultureInvariant)]
    private static partial Regex Tokens();

    [GeneratedRegex("^(?<base>[0-9]+(?:\\.[0-9]+)*)p[0-9]+$", RegexOptions.CultureInvariant)]
    private static partial Regex Portable();

    /// <summary>True for text that starts like a version number ("8.9p1", "2.4.49"); "*", "n/a" and words are not versions.</summary>
    public static bool IsVersion(string? text) => text is { Length: > 0 and <= MaxLength } && char.IsAsciiDigit(text[0]);

    /// <summary>How many number parts the version has: "2.4.49" = 3, "8.9p1" = 2.</summary>
    public static int Parts(string version)
    {
        ArgumentNullException.ThrowIfNull(version);
        return new string(version.TakeWhile(c => char.IsAsciiDigit(c) || c == '.').ToArray())
            .Split('.', StringSplitOptions.RemoveEmptyEntries).Length;
    }

    /// <summary>OpenSSH's portable releases: "8.9p1" is release 8.9 for every range that does not name a "p" version.</summary>
    public static string WithoutPortable(string version)
    {
        ArgumentNullException.ThrowIfNull(version);
        var match = Portable().Match(version.ToLowerInvariant());
        return match.Success ? match.Groups["base"].Value : version;
    }

    public static bool IsPortable(string version)
    {
        ArgumentNullException.ThrowIfNull(version);
        return Portable().IsMatch(version.ToLowerInvariant());
    }

    public static int Compare(string a, string b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        var x = Split(a);
        var y = Split(b);
        for (var i = 0; i < Math.Max(x.Count, y.Count); i++)
        {
            var result = CompareToken(i < x.Count ? x[i] : null, i < y.Count ? y[i] : null);
            if (result != 0)
            {
                return result;
            }
        }

        return 0;
    }

    private static List<string> Split(string version)
    {
        var text = version.Length > MaxLength ? version[..MaxLength] : version;
        return Tokens().Matches(text.ToLowerInvariant()).Select(m => m.Value).ToList();
    }

    private static int CompareToken(string? a, string? b)
    {
        if (a is null && b is null)
        {
            return 0;
        }

        if (a is null)
        {
            return -CompareToken(b, a);
        }

        if (b is null)
        {
            // "2.4.0" = "2.4"; "1.1.1w" is later than "1.1.1"; "2.0-rc" is earlier than "2.0".
            return char.IsAsciiDigit(a[0]) ? Math.Sign(Number(a)) : IsPreRelease(a) ? -1 : 1;
        }

        var numberA = char.IsAsciiDigit(a[0]);
        var numberB = char.IsAsciiDigit(b[0]);
        if (numberA && numberB)
        {
            return Number(a).CompareTo(Number(b));
        }

        if (numberA != numberB)
        {
            // "1.0.2" against "1.0b": a further number is later than a letter.
            return numberA ? 1 : -1;
        }

        if (IsPreRelease(a) && IsPreRelease(b))
        {
            return Array.IndexOf(PreRelease, a).CompareTo(Array.IndexOf(PreRelease, b));
        }

        if (a.Length > 1 && b.Length > 1 && IsPreRelease(a) != IsPreRelease(b))
        {
            return IsPreRelease(a) ? -1 : 1;
        }

        return Math.Sign(string.CompareOrdinal(a, b));
    }

    /// <summary>Single letters are patch letters (OpenSSL 1.0.2a), except "m" milestones, which are compared with numbers only.</summary>
    private static bool IsPreRelease(string token) => (token.Length > 1 || token == "m") && Array.IndexOf(PreRelease, token) >= 0;

    private static long Number(string token) =>
        long.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value : long.MaxValue;
}