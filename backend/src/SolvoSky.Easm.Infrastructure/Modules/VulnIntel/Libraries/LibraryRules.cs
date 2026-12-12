using System.Globalization;

using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Modules.VulnIntel.Vulnerabilities;
using SolvoSky.Easm.Infrastructure.Scanning;
using SolvoSky.Easm.Infrastructure.Scanning.Evidence;

namespace SolvoSky.Easm.Infrastructure.Modules.VulnIntel.Libraries;

/// <summary>What is known about one library version on one site.</summary>
/// <param name="Advisories">Known advisories of the version (empty = none known).</param>
/// <param name="Latest">The latest released version, when the npm registry answered.</param>
internal sealed record LibraryReport(JsLibrary Library, string Version, IReadOnlyList<LibrarySighting> Sightings, IReadOnlyList<LibraryAdvisory> Advisories, string? Latest);

internal sealed record LibraryOutcome(string Key, string Title, RuleResult Rule, FindingEvidence Evidence);

/// <summary>
/// Library Scanner rules for one library version on one site.
/// <list type="bullet">
/// <item>Vulnerable: the version has known advisories – the most severe one sets the severity.</item>
/// <item>Outdated (Low): no known advisory, but a whole major version behind the latest release (Bootstrap 4 when 5 is
/// current) – it no longer gets fixes, so new weaknesses will not be fixed in it.</item>
/// <item>Anything else is not a finding.</item>
/// </list>
/// </summary>
internal static class LibraryRules
{
    public const string VulnerableRisk = "Vulnerable";
    public const string OutdatedRisk = "Outdated";

    /// <summary>Advisories listed in one finding's evidence (the most severe first).</summary>
    public const int MaxListed = 20;

    /// <summary>The finding key: library and version ("jquery:1.12.4"); a new version is a new finding.</summary>
    public static string Key(JsLibrary library, string version)
    {
        ArgumentNullException.ThrowIfNull(library);
        ArgumentException.ThrowIfNullOrWhiteSpace(version);
        return $"{library.Code}:{version}".ToLowerInvariant();
    }

    /// <summary>The library code of a finding key ("jquery:1.12.4" → "jquery").</summary>
    public static string CodeOf(string key) => key.Split(':', 2)[0];

    public static LibraryOutcome? Evaluate(string host, LibraryReport report)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        ArgumentNullException.ThrowIfNull(report);
        var library = report.Library;
        var vulnerable = report.Advisories.Count > 0;
        var outdated = !vulnerable && IsMajorBehind(report.Version, report.Latest);
        if (!vulnerable && !outdated)
        {
            return null;
        }

        var severity = vulnerable ? report.Advisories.Max(a => a.Severity) : FindingSeverity.Low;
        var risk = vulnerable ? VulnerableRisk : OutdatedRisk;
        var fix = FixVersion(report);
        var name = $"{library.Name} {report.Version}";
        var issue = vulnerable
            ? $"{name} has {Count(report.Advisories.Count, "known vulnerability", "known vulnerabilities")}"
            : $"{name} is a major version behind the latest release ({report.Latest})";

        var tone = severity >= FindingSeverity.High ? Tone.Bad : severity == FindingSeverity.Medium ? Tone.Warn : Tone.Neutral;
        var columns = new Dictionary<string, CellValue>(StringComparer.Ordinal)
        {
            ["library"] = new(library.Name, Tone.Neutral),
            ["version"] = new(report.Version, tone),
            ["risk"] = new(risk, tone),
            ["fix"] = new(fix ?? "—", Tone.Neutral),
        };
        var facets = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            ["library"] = [library.Name],
            ["risk"] = [risk],
            ["domain"] = [host],
        };

        var card = new EvidenceCard(name, risk, tone, Lines(report, fix), Records(report), Recommendation(report, fix), Cves(report));
        return new LibraryOutcome(
            Key(library, report.Version),
            $"{name} on {host}",
            new RuleResult(severity, issue),
            new FindingEvidence(issue, null, columns, [card], facets));
    }

    /// <summary>True when <paramref name="version"/>'s first number is lower than the latest release's.</summary>
    public static bool IsMajorBehind(string version, string? latest)
    {
        ArgumentNullException.ThrowIfNull(version);
        return latest is not null && Major(version) is { } own && Major(latest) is { } current && own < current;
    }

    /// <summary>
    /// The version to update to: the highest "fixed in" of the advisories (null when none of them is fixed yet); for an
    /// outdated library without advisories, the latest release.
    /// </summary>
    public static string? FixVersion(LibraryReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        if (report.Advisories.Count == 0)
        {
            return report.Latest;
        }

        var fixes = report.Advisories.Select(a => a.Fixed).OfType<string>().ToList();
        return fixes.Count == 0 ? null : fixes.Aggregate((a, b) => SoftwareVersion.Compare(a, b) >= 0 ? a : b);
    }

    private static List<string> Lines(LibraryReport report, string? fix)
    {
        var library = report.Library;
        var lines = new List<string>
        {
            $"Library: {library.Name} ({library.Vendor})",
            $"Version found: {report.Version}",
            $"Latest version: {report.Latest ?? "not known"}",
        };
        if (report.Advisories.Count > 0)
        {
            var bySeverity = report.Advisories
                .GroupBy(a => a.Severity)
                .OrderByDescending(g => g.Key)
                .Select(g => $"{g.Count().ToString(CultureInfo.InvariantCulture)} {g.Key}");
            lines.Add($"Known vulnerabilities: {report.Advisories.Count.ToString(CultureInfo.InvariantCulture)} ({string.Join(", ", bySeverity)})");
        }

        if (fix is not null)
        {
            lines.Add($"Safe version: {fix} or later");
        }

        foreach (var sighting in report.Sightings.Take(3))
        {
            lines.Add(sighting.Script is { } script
                ? $"Found in: {script} ({SourceName(sighting.Source)})"
                : $"Found in: the page itself ({SourceName(sighting.Source)})");
        }

        lines.Add("Checked read-only: the page and the first part of the site's own script files were only read.");
        return lines;
    }

    /// <summary>One line per advisory: name, severity, what it is and the fixed version.</summary>
    private static List<string> Records(LibraryReport report) => report.Advisories
        .Take(MaxListed)
        .Select(a => $"{a.Label} · {a.Severity} · {a.Summary}{(a.Fixed is { } fixedIn ? $" · fixed in {fixedIn}" : " · no fixed version yet")}")
        .ToList();

    /// <summary>Every CVE number of the version's advisories, most severe advisory first, each once.</summary>
    public static IReadOnlyList<string> Cves(LibraryReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        return report.Advisories.SelectMany(a => a.Cves).Distinct(StringComparer.Ordinal).Take(MaxListed).ToList();
    }

    private static string Recommendation(LibraryReport report, string? fix)
    {
        var name = report.Library.Name;
        if (report.Advisories.Count == 0)
        {
            return $"Plan an update of {name} to the current major version ({report.Latest}); version {report.Version} no longer receives fixes.";
        }

        return fix is not null
            ? $"Update {name} to {fix} or later and remove the old file from the site. Test the pages that use it after the update."
            : $"No fixed version of {name} {report.Version} exists yet: replace the library or limit what the affected feature can do, and watch for a fix.";
    }

    private static string SourceName(SightingSource source) => source switch
    {
        SightingSource.FileAddress => "version in the file address",
        SightingSource.FileHeader => "version in the file's licence comment",
        _ => "version written in the page",
    };

    private static int? Major(string version)
    {
        var digits = new string(version.TakeWhile(char.IsAsciiDigit).ToArray());
        return digits.Length is > 0 and <= 4 ? int.Parse(digits, CultureInfo.InvariantCulture) : null;
    }

    private static string Count(int count, string one, string many) =>
        count == 1 ? $"1 {one}" : $"{count.ToString(CultureInfo.InvariantCulture)} {many}";
}