using System.Net;
using System.Text.RegularExpressions;

using SolvoSky.Easm.Infrastructure.Scanning.Http;

namespace SolvoSky.Easm.Infrastructure.Modules.BrandGuard.DomainImpersonation;

/// <summary>What the look-alike's web site shows, worst first.</summary>
internal enum SiteKind
{
    /// <summary>A login form (password field) on a page about the brand: a phishing page.</summary>
    LoginPage,

    /// <summary>The page names the brand or links to the customer's own site.</summary>
    BrandContent,

    /// <summary>A working page without the brand.</summary>
    Live,

    /// <summary>Redirects to another host (not the customer's).</summary>
    Redirect,

    /// <summary>A parking or "domain for sale" page.</summary>
    Parked,

    /// <summary>Redirects to the customer's own domain: most likely a defensive registration.</summary>
    RedirectToYou,

    /// <summary>Has an address but no web server answered.</summary>
    Unreachable,

    /// <summary>No public address: nothing to visit.</summary>
    NoWebsite,

    /// <summary>Not checked (cap reached).</summary>
    NotChecked,
}

/// <summary>Result of the one GET of the look-alike's home page.</summary>
internal sealed record SiteCheck(
    SiteKind Kind,
    int? Status,
    string? Url,
    string? Title,
    string? RedirectsTo,
    string? Server,
    string? CertificateIssuer,
    bool LoginForm,
    IReadOnlyList<string> BrandHits,
    string? ParkingMarker,
    string? Error)
{
    public static readonly SiteCheck NoWebsite = new(SiteKind.NoWebsite, null, null, null, null, null, null, false, [], null, null);
    public static readonly SiteCheck NotChecked = new(SiteKind.NotChecked, null, null, null, null, null, null, false, [], null, null);
}

/// <summary>
/// Reads the home page of a look-alike: parked or for sale, a redirect (to the customer or elsewhere), the brand on the
/// page, or a login form. Only the text the page itself contains is read; nothing on it is followed or submitted.
/// </summary>
internal static partial class SiteClassifier
{
    /// <summary>Text of parking and domain-sale pages.</summary>
    private static readonly string[] ParkingText =
    [
        "domain is for sale", "this domain may be for sale", "parking page", "parked domain", "domain parked", "buy this domain", "domain for sale", "is for sale!",
        "make an offer", "parked free", "domain parking", "this domain is parked", "parkingcrew", "sedoparking", "bodis.com",
        "afternic", "dan.com", "hugedomains", "parklogic", "above.com", "domainmarket", "sav.com", "related searches",
        "the domain name", "register this domain", "future home of something", "coming soon", "under construction",
        "website coming soon", "index of /", "default web site page", "welcome to nginx", "apache2 default page",
        "it works!", "iis windows server", "account suspended", "this account has been suspended", "cpanel",
        "domain is expired", "domain has expired", "domain name has expired", "this domain has expired", "renew this domain",
    ];

    /// <summary>Name servers of parking services.</summary>
    public static readonly string[] ParkingNameServers =
    [
        "sedoparking.com", "parkingcrew.net", "bodis.com", "above.com", "dsredirection.com", "afternic.com", "hugedomains.com",
        "dan.com", "parklogic.com", "domainparking", "parking", "cashparking", "namebrightdns.com", "uniregistrymarket.link",
        "expireddomain", "expired-domain", "dns-expired", "expired.com",
    ];

    public static SiteCheck Classify(PageResult page, string lookalike, string lookalikeUnicode, DomainParts original, string customerHost, IReadOnlyList<string> nameServers)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(nameServers);
        var title = Title(page.Html);
        var server = page.Headers.TryGetValue("server", out var s) ? Clip(s, 80) : null;

        if (page.Status is null && page.RedirectsTo is null)
        {
            return new SiteCheck(SiteKind.Unreachable, null, page.Url?.ToString(), null, null, null, page.CertificateIssuer, false, [], null, page.Error);
        }

        var redirectHost = RedirectHost(page.RedirectsTo);
        if (redirectHost is not null && redirectHost != lookalike && !redirectHost.EndsWith("." + lookalike, StringComparison.Ordinal))
        {
            var toYou = redirectHost == original.Name || redirectHost.EndsWith("." + original.Name, StringComparison.Ordinal)
                || redirectHost == customerHost || redirectHost.EndsWith("." + customerHost, StringComparison.Ordinal);
            return new SiteCheck(
                toYou ? SiteKind.RedirectToYou : SiteKind.Redirect,
                page.Status,
                page.Url?.ToString(),
                title,
                Clip(page.RedirectsTo!, 200),
                server,
                page.CertificateIssuer,
                false,
                [],
                null,
                null);
        }

        var html = page.Html.ToLowerInvariant();

        // The page mentions the look-alike's own name (parking pages do); that is not the brand.
        var text = html.Replace(lookalike, " ", StringComparison.Ordinal).Replace(lookalikeUnicode.ToLowerInvariant(), " ", StringComparison.Ordinal);
        var login = PasswordField().IsMatch(html);
        var hits = new List<string>();
        if (ContainsName(text, original.Name) || ContainsName(text, customerHost))
        {
            hits.Add($"links to or names {original.Name}");
        }

        // The brand as a word of its own (vsbank is not in bvsbank). When the look-alike's name is exactly the brand
        // under another TLD (vsbank.xyz), the page naming itself is no evidence: only a mention of the real domain counts.
        var ownLabel = LookalikeGenerator.ToUnicode(lookalike).Split('.')[0];
        if (original.Label.Length >= 4 && ownLabel != original.Label && ContainsWord(text, original.Label))
        {
            hits.Add($"mentions \"{original.Label}\"");
        }

        var parking = ParkingText.FirstOrDefault(p => html.Contains(p, StringComparison.Ordinal))
            ?? nameServers.Select(ns => ParkingNameServers.FirstOrDefault(p => ns.Contains(p, StringComparison.Ordinal))).FirstOrDefault(p => p is not null);

        var kind = (login, hits.Count > 0, parking is not null) switch
        {
            (true, true, _) => SiteKind.LoginPage,
            (_, true, false) => SiteKind.BrandContent,
            (true, false, false) => SiteKind.Live, // a login form without the brand: shown in the evidence
            (_, _, true) => SiteKind.Parked,
            _ => page.Status is >= 200 and < 400 ? SiteKind.Live : SiteKind.Unreachable,
        };

        return new SiteCheck(kind, page.Status, page.Url?.ToString(), title, null, server, page.CertificateIssuer, login, hits, parking, page.Error);
    }

    /// <summary>The page title, decoded and cut to 120 characters; null without one.</summary>
    public static string? Title(string html)
    {
        var match = TitleTag().Match(html ?? string.Empty);
        if (!match.Success)
        {
            return null;
        }

        var title = WebUtility.HtmlDecode(Spaces().Replace(match.Groups[1].Value, " ")).Trim();
        return title.Length == 0 ? null : Clip(title, 120);
    }

    /// <summary>The word on its own: no letter or digit right before or after it (vsbank is not in bvsbank).</summary>
    public static bool ContainsWord(string text, string word)
    {
        for (var i = text.IndexOf(word, StringComparison.Ordinal); i >= 0; i = text.IndexOf(word, i + 1, StringComparison.Ordinal))
        {
            var before = i == 0 || !char.IsLetterOrDigit(text[i - 1]);
            var end = i + word.Length;
            var after = end >= text.Length || !char.IsLetterOrDigit(text[end]);
            if (before && after)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>A host name as a whole name or the end of one (www.varachha.bank.in), never inside another word.</summary>
    private static bool ContainsName(string text, string name)
    {
        for (var i = text.IndexOf(name, StringComparison.Ordinal); i >= 0; i = text.IndexOf(name, i + 1, StringComparison.Ordinal))
        {
            var before = i == 0 || text[i - 1] == '.' || !(char.IsLetterOrDigit(text[i - 1]) || text[i - 1] == '-');
            var end = i + name.Length;
            var after = end >= text.Length || !(char.IsLetterOrDigit(text[end]) || text[end] == '-' || (text[end] == '.' && end + 1 < text.Length && char.IsLetter(text[end + 1])));
            if (before && after)
            {
                return true;
            }
        }

        return false;
    }

    private static string? RedirectHost(string? location)
    {
        if (string.IsNullOrWhiteSpace(location))
        {
            return null;
        }

        return Uri.TryCreate(location, UriKind.Absolute, out var uri) ? uri.IdnHost.ToLowerInvariant().TrimEnd('.') : null;
    }

    private static string Clip(string value, int max)
    {
        var clean = new string(value.Where(c => !char.IsControl(c)).ToArray());
        return clean.Length <= max ? clean : clean[..max] + "…";
    }

    [GeneratedRegex(@"<title[^>]*>(.*?)</title>", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant, 200)]
    private static partial Regex TitleTag();

    [GeneratedRegex(@"<input[^>]+type\s*=\s*[""']?password", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 200)]
    private static partial Regex PasswordField();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant, 200)]
    private static partial Regex Spaces();
}
