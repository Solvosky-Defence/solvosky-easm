namespace SolvoSky.Easm.Infrastructure.Scanning.Evidence;

/// <summary>Colour of a value in the results table and the details panel.</summary>
internal static class Tone
{
    public const string Good = "good";
    public const string Warn = "warn";
    public const string Bad = "bad";
    public const string Neutral = "neutral";
}

/// <summary>
/// A table value with its colour, e.g. SPF "Hard fail" (good). <paramref name="Items"/>: a list column instead
/// (technologies of a host), shown as chips.
/// </summary>
internal sealed record CellValue(string Text, string Tone, IReadOnlyList<string>? Items = null);

/// <summary>
/// One card of the details panel (opened by clicking a row): the check's result, what was found, the current
/// record(s) or evidence and what to do. All text is plain; records are shown exactly as found.
/// <paramref name="Cves"/>: CVE numbers the card is about (Library Scanner), shown in their own column; null elsewhere.
/// </summary>
internal sealed record EvidenceCard(
    string Name,
    string Status,
    string Tone,
    IReadOnlyList<string> Lines,
    IReadOnlyList<string> Records,
    string Recommendation,
    IReadOnlyList<string>? Cves = null);

/// <summary>
/// Evidence of one finding, stored as JSON on the finding (Email Security, InfraSight):
/// <see cref="Columns"/> fill the table, <see cref="Checks"/> the expanded row, <see cref="Summary"/> the line under
/// the name, <see cref="Facets"/> the KPI and chart groups (one value, or a list, per key).
/// </summary>
internal sealed record FindingEvidence(
    string Summary,
    string? Grade,
    IReadOnlyDictionary<string, CellValue> Columns,
    IReadOnlyList<EvidenceCard> Checks,
    IReadOnlyDictionary<string, IReadOnlyList<string>>? Facets = null);