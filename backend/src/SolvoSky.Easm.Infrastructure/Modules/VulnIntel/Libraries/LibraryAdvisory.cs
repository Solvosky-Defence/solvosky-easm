using SolvoSky.Easm.Domain.Results;

namespace SolvoSky.Easm.Infrastructure.Modules.VulnIntel.Libraries;

/// <summary>
/// One published security advisory that affects a library version (from OSV.dev: GitHub's advisory database for npm).
/// </summary>
/// <param name="Id">The advisory's own ID (GHSA-…).</param>
/// <param name="Cves">Its CVE numbers, when it has any.</param>
/// <param name="Summary">One line: what the weakness is.</param>
/// <param name="Fixed">The first version without it; null when no fixed version exists.</param>
/// <param name="References">Advisory and fix pages (at most a few, http/https only).</param>
internal sealed record LibraryAdvisory(
    string Id,
    IReadOnlyList<string> Cves,
    string Summary,
    FindingSeverity Severity,
    string? Fixed,
    DateOnly? Published,
    IReadOnlyList<string> References)
{
    /// <summary>The name shown for the advisory: its first CVE number, else its own ID.</summary>
    public string Label => Cves.Count > 0 ? Cves[0] : Id;
}