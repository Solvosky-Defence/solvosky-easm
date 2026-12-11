namespace SolvoSky.Easm.Infrastructure.Modules.VulnIntel.Vulnerabilities;

/// <summary>CVSS score and what its vector says in plain words (null when the vector does not say it).</summary>
internal sealed record CvssScore(
    double Score,
    string Version,
    string Vector,
    string? AttackVector,
    string? Complexity,
    string? Privileges,
    string? UserInteraction);

/// <summary>An entry of CISA's Known Exploited Vulnerabilities catalogue.</summary>
internal sealed record KnownExploit(string? AddedOn, string? DueOn, bool Ransomware, string? RequiredAction);

/// <summary>FIRST EPSS: probability (0–1) of exploitation in the next 30 days, and the share of CVEs that score lower.</summary>
internal sealed record ExploitProbability(double Score, double Percentile);

/// <summary>EPSS scores found, and how many CVEs stayed without a score because FIRST did not answer.</summary>
internal sealed record EpssScores(IReadOnlyDictionary<string, ExploitProbability> Scores, int Unchecked);

/// <summary>
/// "These versions are affected": one exact version, or a range. <see cref="Before"/> is the first fixed version.
/// </summary>
/// <param name="Condition">What else must be true (e.g. "Microsoft Windows"); null = the version alone decides.</param>
/// <param name="Platform">The condition when it is one operating system ("windows", "alpine"), so a server known to run another one is left out.</param>
internal sealed record AffectedRange(
    string? Exact,
    string? From,
    bool FromIncluded,
    string? Before,
    string? UpTo,
    string? Condition = null,
    string? Platform = null,
    bool LongTermOnly = false,
    bool RegularOnly = false);

/// <summary>CISA's SSVC decision points for a CVE (from NVD's CISA-ADP data), each null when not assessed.</summary>
/// <param name="Exploitation">"none", "poc" or "active".</param>
/// <param name="Automatable">"yes" or "no": whether an attacker can run the attack automatically against many targets.</param>
/// <param name="TechnicalImpact">"partial" or "total": how much control a successful attack gives.</param>
internal sealed record SsvcRating(string? Exploitation, string? Automatable, string? TechnicalImpact);

/// <summary>A reference link of the CVE with NVD's tags ("Patch", "Vendor Advisory", "Exploit", "Mitigation" …).</summary>
internal sealed record CveReference(string Url, IReadOnlyList<string> Tags);

/// <summary>One CVE with the data a finding needs, cut down to the versions of one product.</summary>
/// <param name="Exploitation">CISA SSVC: "none", "poc" (exploit published) or "active"; null when CISA did not assess it.</param>
/// <param name="VendorData">The versions come from the vendor's own CVE entry (NVD has not analysed the CVE).</param>
/// <param name="LastModified">When NVD last changed the CVE.</param>
/// <param name="Ssvc">CISA's SSVC rating, when CISA assessed the CVE.</param>
/// <param name="References">Reference links with their tags (at most a few dozen).</param>
internal sealed record CveRecord(
    string Id,
    DateTimeOffset Published,
    string Description,
    CvssScore? Cvss,
    IReadOnlyList<string> Weaknesses,
    bool Disputed,
    KnownExploit? KnownExploit,
    string? Exploitation,
    IReadOnlyList<string> ExploitLinks,
    IReadOnlyList<string> AdvisoryLinks,
    bool HasPatch,
    bool VendorData,
    IReadOnlyList<AffectedRange> Affected,
    DateTimeOffset? LastModified = null,
    SsvcRating? Ssvc = null,
    IReadOnlyList<CveReference>? References = null);

/// <param name="FixedIn">First version without the problem, when the data names one.</param>
/// <param name="LastAffected">Newest affected version, when only that is known: every later one is fine.</param>
internal sealed record CveMatch(CveRecord Cve, string? FixedIn, string? LastAffected, string? Condition)
{
    /// <summary>"2.4.51", "later than 2.4.49", or null when no version without the problem is known.</summary>
    public string? Fix => FixedIn ?? (LastAffected is null ? null : $"later than {LastAffected}");
}

/// <summary>Decides whether a version is affected by a CVE. Pure comparison: nothing is sent to the customer's server.</summary>
internal static class CveMatcher
{
    /// <param name="windows">True / false when the software's own text names the operating system, null when unknown.</param>
    /// <param name="distribution">The Linux distribution the server names ("Ubuntu"), null when unknown.</param>
    public static CveMatch? Match(CveRecord cve, SoftwareProduct product, string version, bool? windows, string? distribution = null)
    {
        ArgumentNullException.ThrowIfNull(cve);
        ArgumentNullException.ThrowIfNull(product);
        ArgumentException.ThrowIfNullOrWhiteSpace(version);
        CveMatch? conditional = null;
        foreach (var range in cve.Affected)
        {
            var system = range.Platform is null ? null : RunsOn(range.Platform, windows, distribution);
            if (!IsIn(range, version)
                || system == false
                || (product.LongTermReleases && range.LongTermOnly && !IsLongTerm(version))
                || (product.LongTermReleases && range.RegularOnly && IsLongTerm(version)))
            {
                continue;
            }

            var condition = system == true ? null : range.Condition;
            var (fixedIn, lastAffected) = range.Before is { } before ? (before, null) : Fix(cve);
            var match = new CveMatch(cve, fixedIn, lastAffected, condition);
            if (condition is null)
            {
                return match;
            }

            conditional ??= match;
        }

        return conditional;
    }

    /// <summary>The version is free of the CVE, as far as the data says.</summary>
    public static bool IsFixed(CveRecord cve, string version)
    {
        ArgumentNullException.ThrowIfNull(cve);
        return !cve.Affected.Any(r => IsIn(r, version));
    }

    /// <summary>
    /// The end of the affected versions when the matching entry names none (NVD lists single versions: "2.4.49"): the
    /// highest version of all entries. Nothing when one entry has no end.
    /// </summary>
    private static (string? FixedIn, string? LastAffected) Fix(CveRecord cve)
    {
        string? top = null;
        var topIsFixed = false;
        foreach (var range in cve.Affected)
        {
            if ((range.Before ?? range.UpTo ?? range.Exact) is not { } end)
            {
                return (null, null);
            }

            var order = top is null ? 1 : SoftwareVersion.Compare(end, top);
            if (order > 0 || (order == 0 && range.Before is null))
            {
                top = end;
                topIsFixed = range.Before is not null;
            }
        }

        return topIsFixed ? (top, null) : (null, top);
    }

    /// <summary>True / false when the server's system is known to be this one or another one; null when it is not known.</summary>
    private static bool? RunsOn(string system, bool? windows, string? distribution)
    {
        if (system == "windows")
        {
            return windows;
        }

        if (windows == true)
        {
            return false;
        }

        // ".el8" packages fit several systems (Red Hat, CentOS, AlmaLinux …): not enough to decide.
        if (distribution is null || distribution == SoftwareCatalog.RedHatBased)
        {
            return null;
        }

        return distribution.Contains(system, StringComparison.OrdinalIgnoreCase);
    }

    internal static bool IsIn(AffectedRange range, string version)
    {
        ArgumentNullException.ThrowIfNull(range);
        if (range.Exact is { } exact)
        {
            return CompareTo(version, exact) == 0;
        }

        if (range.From is null && range.Before is null && range.UpTo is null)
        {
            return false; // "all versions": says nothing about this one
        }

        if (range.From is { } from)
        {
            var low = CompareTo(version, from);
            if (low < 0 || (low == 0 && !range.FromIncluded))
            {
                return false;
            }
        }

        if (range.Before is { } before && CompareTo(version, before) >= 0)
        {
            return false;
        }

        return range.UpTo is not { } upTo || CompareTo(version, upTo) <= 0;
    }

    /// <summary>"8.9p1" counts as 8.9, unless the other side names a portable release itself.</summary>
    private static int CompareTo(string version, string bound) =>
        SoftwareVersion.Compare(SoftwareVersion.IsPortable(bound) ? version : SoftwareVersion.WithoutPortable(version), bound);

    /// <summary>Jenkins: long-term releases have three numbers (2.426.1), weekly ones two (2.440).</summary>
    private static bool IsLongTerm(string version) => SoftwareVersion.Parts(version) >= 3;
}