using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

using SolvoSky.Easm.Application.Common.Security;
using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Application.Common.Validation;
using SolvoSky.Easm.Domain.Audit;
using SolvoSky.Easm.Domain.Identity;

namespace SolvoSky.Easm.Application.Admin;

/// <summary>Business dates (subscription start/end, expiry) use India time (SRS FR-ADM-SUB-06). India has no DST.</summary>
public static class IstCalendar
{
    public static readonly TimeSpan Offset = TimeSpan.FromHours(5.5);

    public static DateOnly Today(IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        return DateOnly.FromDateTime(clock.UtcNow.ToOffset(Offset).DateTime);
    }
}

/// <summary>
/// Validates and normalises identifier values with the rule named in the identifier-type catalogue
/// (domain, public-ip, https-url[:host], email, keyword, bin). Unknown rules reject the value (fail closed).
/// </summary>
public static partial class IdentifierRules
{
    public static bool TryNormalize(string rule, string? input, [NotNullWhen(true)] out string? normalized, [NotNullWhen(false)] out string? error)
    {
        ArgumentNullException.ThrowIfNull(rule);
        normalized = null;
        var value = input?.Trim() ?? string.Empty;

        if (value.Length == 0)
        {
            error = "Enter a value.";
            return false;
        }

        if (value.Length > 300 || value.Any(char.IsControl))
        {
            error = "The value is too long or contains invalid characters.";
            return false;
        }

        var parts = rule.Split(':', 2);
        var name = parts[0];
        string? argument = parts.Length == 2 ? parts[1] : null;

        switch (name)
        {
            case "domain" when DomainName.TryNormalize(value, out var domain):
                normalized = domain;
                break;
            case "domain":
                error = "Enter a domain such as example.com, without https:// or a path.";
                return false;

            case "public-ip" when IpAddressParser.TryParseStrict(value, out var ip) && IpRanges.IsPublic(ip):
                normalized = ip.ToString();
                break;
            case "public-ip":
                error = "Enter a valid public IPv4 or IPv6 address. Private and reserved ranges are not allowed.";
                return false;

            case "https-url" when IsHttpsUrl(value, argument, out var url):
                normalized = url;
                break;
            case "https-url":
                error = argument is null ? "Enter a full https:// link." : $"Enter an https:// link on {argument}.";
                return false;

            case "email" when EmailAddress.TryCreate(value, out var email):
                normalized = email!.Value;
                break;
            case "email":
                error = "Enter a valid e-mail address.";
                return false;

            case "keyword" when value.Length is >= 2 and <= 100:
                normalized = value;
                break;
            case "keyword":
                error = "Keywords are 2–100 characters.";
                return false;

            case "bin" when BinPattern().IsMatch(value):
                normalized = value;
                break;
            case "bin":
                error = "A BIN has 6 or 8 digits.";
                return false;

            default:
                error = "This identifier type cannot be validated.";
                return false;
        }

        error = null;
        return true;
    }

    private static bool IsHttpsUrl(string value, string? host, [NotNullWhen(true)] out string? normalized)
    {
        normalized = null;
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || !string.IsNullOrEmpty(uri.UserInfo)
            || !DomainName.TryNormalize(uri.IdnHost, out var uriHost))
        {
            return false;
        }

        if (host is not null && uriHost != host && !uriHost.EndsWith("." + host, StringComparison.Ordinal))
        {
            return false;
        }

        normalized = uri.GetComponents(UriComponents.HttpRequestUrl, UriFormat.UriEscaped);
        return true;
    }

    [GeneratedRegex("^(?:[0-9]{6}|[0-9]{8})$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex BinPattern();
}

/// <summary>Who is acting and when, plus a one-line audit helper for CPanel handlers.</summary>
public sealed class AdminContext(ICurrentUser currentUser, IClock clock, IAdminStore store)
{
    public DateTimeOffset Now => clock.UtcNow;

    public DateOnly Today => IstCalendar.Today(clock);

    /// <summary>The signed-in Super Admin (the Super Admin policy guarantees one is present).</summary>
    public Guid ActorId => currentUser.UserId ?? throw new InvalidOperationException("No signed-in user.");

    public void Audit(Guid? organizationId, string action, string summary, string? targetType = null, Guid? targetId = null) =>
        store.Add(AuditEntry.Record(Now, currentUser.UserId, organizationId, action, summary, targetType, targetId));
}