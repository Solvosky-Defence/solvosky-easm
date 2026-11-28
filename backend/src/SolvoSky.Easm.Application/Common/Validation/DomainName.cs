using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.RegularExpressions;

namespace SolvoSky.Easm.Application.Common.Validation;

/// <summary>
/// Strict domain-name validation and normalisation (lower-case, IDN → punycode, no scheme/path/port).
/// Used for Domain and Subdomain identifiers (SRS FR-WL-01).
/// </summary>
public static partial class DomainName
{
    public const int MaxLength = 253;

    public static bool TryNormalize(string? input, [NotNullWhen(true)] out string? normalized)
    {
        normalized = null;
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        var value = input.Trim();
        if (value.EndsWith('.'))
        {
            value = value[..^1];
        }

        if (value.Length is 0 or > MaxLength || value.IndexOfAny(ForbiddenCharacters) >= 0)
        {
            return false;
        }

        string ascii;
        try
        {
            ascii = new IdnMapping().GetAscii(value).ToLowerInvariant();
        }
        catch (ArgumentException)
        {
            return false;
        }

        if (ascii.Length > MaxLength)
        {
            return false;
        }

        var labels = ascii.Split('.');
        if (labels.Length < 2 || labels.Any(label => !LabelRegex().IsMatch(label)))
        {
            return false;
        }

        // The top-level domain must not be numeric (rejects IPv4 addresses) and must be at least 2 characters.
        var tld = labels[^1];
        if (tld.Length < 2 || tld.All(char.IsAsciiDigit))
        {
            return false;
        }

        normalized = ascii;
        return true;
    }

    private static readonly char[] ForbiddenCharacters = ['/', '\\', '?', '#', '@', ':', ' ', '*', '\t', '\r', '\n'];

    [GeneratedRegex("^[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?$", RegexOptions.CultureInvariant)]
    private static partial Regex LabelRegex();
}
