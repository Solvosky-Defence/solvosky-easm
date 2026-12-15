namespace SolvoSky.Easm.Application.Common.Reports;

/// <summary>File formats of the CPanel history exports.</summary>
public enum ReportFormat
{
    Csv,
    Pdf,
}

/// <summary>
/// A titled table that is exported as CSV or PDF (CPanel history: subscriptions, scans, activity). Every cell is plain
/// text, already formatted for people (India time, names instead of codes); nothing is ever interpreted as markup.
/// </summary>
/// <param name="Title">Document title, e.g. "Scan history".</param>
/// <param name="Details">Lines under the title: organisation, period, filters.</param>
/// <param name="Headers">Column headers.</param>
/// <param name="Rows">One list of cells per row, in header order.</param>
public sealed record ReportTable(
    string Title,
    IReadOnlyList<string> Details,
    IReadOnlyList<string> Headers,
    IReadOnlyList<IReadOnlyList<string>> Rows);

/// <summary>Draws a <see cref="ReportTable"/> as a PDF document (Infrastructure: QuestPDF).</summary>
public interface IPdfReportRenderer
{
    byte[] Render(ReportTable table, DateTimeOffset generatedAt);
}