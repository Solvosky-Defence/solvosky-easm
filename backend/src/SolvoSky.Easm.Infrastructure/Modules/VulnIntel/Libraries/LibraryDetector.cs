using System.Text.RegularExpressions;

namespace SolvoSky.Easm.Infrastructure.Modules.VulnIntel.Libraries;

/// <summary>How a library's version was found (shown in the evidence).</summary>
internal enum SightingSource
{
    /// <summary>The script's address names the version (jquery-3.5.1.min.js, /npm/bootstrap@4.1.0/, /ajax/libs/vue/2.6.14/).</summary>
    FileAddress,

    /// <summary>The licence comment at the top of the script file ("/*! jQuery v1.12.4 */").</summary>
    FileHeader,

    /// <summary>The page itself (a marker the library writes into the page, or an inline script).</summary>
    Page,
}

/// <summary>One library version seen on a site, and where.</summary>
/// <param name="Script">The script's address; null when found in the page itself.</param>
internal sealed record LibrarySighting(JsLibrary Library, string Version, SightingSource Source, Uri? Script);

/// <summary>
/// Finds JavaScript libraries and their exact versions in a web page and in the first part of its script files – text
/// only, nothing is run. A library counts only with a version, because the vulnerability check depends on it.
/// </summary>
internal static partial class LibraryDetector
{
    /// <summary>Most script addresses read from one page.</summary>
    public const int MaxScripts = 80;

    private const int MaxAddressLength = 1024;

    /// <summary>Public CDNs whose folders name the version (code.jquery.com/ui/1.12.1/jquery-ui.min.js).</summary>
    private static readonly HashSet<string> PublicCdns = new(StringComparer.OrdinalIgnoreCase)
    {
        "code.jquery.com", "cdnjs.cloudflare.com", "ajax.googleapis.com", "ajax.aspnetcdn.com", "cdn.jsdelivr.net",
        "unpkg.com", "stackpath.bootstrapcdn.com", "maxcdn.bootstrapcdn.com", "netdna.bootstrapcdn.com",
        "cdn.datatables.net", "cdn.ckeditor.com", "cdn.tiny.cloud",
    };

    [GeneratedRegex(@"<script\b[^>]*?\bsrc\s*=\s*(?:""(?<u>[^""]{1,1024})""|'(?<u>[^']{1,1024})'|(?<u>[^\s>""']{1,1024}))", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 500)]
    private static partial Regex ScriptTag();

    [GeneratedRegex(@"^(?<name>[a-z0-9][a-z0-9._-]{0,60}?)[-.@_]v?(?<v>" + JsLibraries.VersionPattern + @")(?:[.-](?:min|slim|slim\.min|bundle|bundle\.min|full|full\.min|pack|packed|production\.min|umd\.min))*\.js$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 200)]
    private static partial Regex VersionedFile();

    [GeneratedRegex(@"^(?<name>[a-z0-9][a-z0-9._-]{0,60}?)(?:[.-](?:min|slim|slim\.min|bundle|bundle\.min|full|full\.min|pack|packed|production\.min|umd\.min))*\.js$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 200)]
    private static partial Regex PlainFile();

    [GeneratedRegex("^v?(?<v>" + JsLibraries.VersionPattern + ")$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 200)]
    private static partial Regex VersionFolder();

    [GeneratedRegex("^(?<pkg>(?:@[a-z0-9._-]{1,60}/)?[a-z0-9._-]{1,80})@(?<v>" + JsLibraries.VersionPattern + ")$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 200)]
    private static partial Regex PackageAtVersion();

    [GeneratedRegex(@"\bng-version\s*=\s*[""'](?<v>" + JsLibraries.VersionPattern + @")[""']", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 500)]
    private static partial Regex AngularMarker();

    /// <summary>The scripts a page loads (absolute http/https addresses, each once, at most <see cref="MaxScripts"/>).</summary>
    public static IReadOnlyList<Uri> ScriptAddresses(string html, Uri page)
    {
        ArgumentNullException.ThrowIfNull(html);
        ArgumentNullException.ThrowIfNull(page);
        var found = new List<Uri>();
        try
        {
            foreach (Match match in ScriptTag().Matches(html))
            {
                var value = System.Net.WebUtility.HtmlDecode(match.Groups["u"].Value).Trim();
                if (value.Length is 0 or > MaxAddressLength
                    || !Uri.TryCreate(page, value, out var script)
                    || (script.Scheme != Uri.UriSchemeHttps && script.Scheme != Uri.UriSchemeHttp)
                    || !string.IsNullOrEmpty(script.UserInfo)
                    || found.Contains(script))
                {
                    continue;
                }

                found.Add(script);
                if (found.Count >= MaxScripts)
                {
                    break;
                }
            }
        }
        catch (RegexMatchTimeoutException)
        {
            // A page built to slow the reader down: the addresses read so far are used.
        }

        return found;
    }

    /// <summary>The library and version a script's address names, or null.</summary>
    public static LibrarySighting? FromAddress(Uri script)
    {
        ArgumentNullException.ThrowIfNull(script);
        var segments = script.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries).Select(Uri.UnescapeDataString).ToList();
        if (segments.Count == 0)
        {
            return null;
        }

        var file = segments[^1].ToLowerInvariant();

        // jquery-3.5.1.min.js, bootstrap.4.1.0.min.js
        if (VersionedFile().Match(file) is { Success: true } named && JsLibraries.FromFileName(named.Groups["name"].Value) is { } byName)
        {
            return new LibrarySighting(byName, named.Groups["v"].Value, SightingSource.FileAddress, script);
        }

        // /npm/bootstrap@4.1.0/dist/js/bootstrap.min.js, unpkg.com/@angular/core@12.2.0/…
        for (var i = 0; i < segments.Count; i++)
        {
            var part = i > 0 && segments[i - 1].StartsWith('@') ? $"{segments[i - 1]}/{segments[i]}" : segments[i];
            if (PackageAtVersion().Match(part) is { Success: true } package && JsLibraries.FromAlias(package.Groups["pkg"].Value) is { } byPackage)
            {
                return new LibrarySighting(byPackage, package.Groups["v"].Value, SightingSource.FileAddress, script);
            }
        }

        // /ajax/libs/jquery/3.5.1/jquery.min.js – a library's folder followed by a version folder.
        for (var i = 0; i + 1 < segments.Count - 1; i++)
        {
            if (JsLibraries.FromAlias(segments[i]) is { } byFolder && VersionFolder().Match(segments[i + 1]) is { Success: true } folder)
            {
                return new LibrarySighting(byFolder, folder.Groups["v"].Value, SightingSource.FileAddress, script);
            }
        }

        // code.jquery.com/ui/1.12.1/jquery-ui.min.js – on public CDNs only, the file's name with any version folder.
        if (PublicCdns.Contains(script.IdnHost) && PlainFile().Match(file) is { Success: true } plain && JsLibraries.FromFileName(plain.Groups["name"].Value) is { } onCdn)
        {
            var version = segments.Take(segments.Count - 1).Select(s => VersionFolder().Match(s)).LastOrDefault(m => m.Success);
            if (version is not null)
            {
                return new LibrarySighting(onCdn, version.Groups["v"].Value, SightingSource.FileAddress, script);
            }
        }

        // WordPress names the bundled library's own version: /wp-includes/js/jquery/jquery.min.js?ver=3.7.1
        if (script.AbsolutePath.Contains("/wp-includes/js/", StringComparison.OrdinalIgnoreCase)
            && PlainFile().Match(file) is { Success: true } bundled && JsLibraries.FromFileName(bundled.Groups["name"].Value) is { } wordpress
            && QueryValue(script, "ver") is { } ver && VersionFolder().Match(ver) is { Success: true } wpVersion)
        {
            return new LibrarySighting(wordpress, wpVersion.Groups["v"].Value, SightingSource.FileAddress, script);
        }

        return null;
    }

    /// <summary>Libraries named by licence comments in a script file's first part (a bundle can hold several).</summary>
    public static IReadOnlyList<LibrarySighting> FromText(string text, SightingSource source, Uri? script)
    {
        ArgumentNullException.ThrowIfNull(text);
        var found = new List<LibrarySighting>();
        if (text.Length == 0)
        {
            return found;
        }

        foreach (var library in JsLibraries.All)
        {
            if (library.Banner is not { } banner)
            {
                continue;
            }

            try
            {
                if (banner.Match(text) is { Success: true } match)
                {
                    found.Add(new LibrarySighting(library, match.Groups["v"].Value, source, script));
                }
            }
            catch (RegexMatchTimeoutException)
            {
                // Not readable in time: this library is not reported from this text.
            }
        }

        return found;
    }

    /// <summary>Libraries the page itself shows: Angular's version marker and licence comments of inline scripts.</summary>
    public static IReadOnlyList<LibrarySighting> FromPage(string html)
    {
        ArgumentNullException.ThrowIfNull(html);
        var found = FromText(html, SightingSource.Page, null).ToList();
        try
        {
            if (AngularMarker().Match(html) is { Success: true } angular && JsLibraries.Find("angular") is { } library)
            {
                found.Add(new LibrarySighting(library, angular.Groups["v"].Value, SightingSource.Page, null));
            }
        }
        catch (RegexMatchTimeoutException)
        {
            // Not readable in time.
        }

        return found;
    }

    /// <summary>
    /// Whether the scanner may read the first part of this script: a .js file on the site itself (same host, normal
    /// port). Files on other hosts are never downloaded.
    /// </summary>
    public static bool MayRead(Uri script, string host)
    {
        ArgumentNullException.ThrowIfNull(script);
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        var path = script.PathAndQuery;
        return string.Equals(script.IdnHost, host, StringComparison.OrdinalIgnoreCase)
            && script.IsDefaultPort
            && script.AbsolutePath.EndsWith(".js", StringComparison.OrdinalIgnoreCase)
            && path.StartsWith('/') && !path.StartsWith("//", StringComparison.Ordinal) && path.Length <= 512;
    }

    private static string? QueryValue(Uri uri, string name)
    {
        foreach (var pair in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split('=', 2);
            if (parts.Length == 2 && string.Equals(parts[0], name, StringComparison.OrdinalIgnoreCase))
            {
                return Uri.UnescapeDataString(parts[1]);
            }
        }

        return null;
    }
}