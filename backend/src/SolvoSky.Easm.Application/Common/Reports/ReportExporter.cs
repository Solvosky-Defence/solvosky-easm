using System.Globalization;

using SolvoSky.Easm.Application.Common.Exceptions;
using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Application.Findings;

namespace SolvoSky.Easm.Application.Common.Reports;

/// <summary>Turns a <see cref="ReportTable"/> into a downloadable CSV or PDF file.</summary>
public sealed class ReportExporter(IPdfReportRenderer pdf, IClock clock)
{
    /// <summary>Row limit of every history export (larger periods: narrow the dates).</summary>
    public const int MaxRows = 10_000;

    public ExportFile Create(ReportTable table, ReportFormat format, string fileStem)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileStem);
        var now = clock.UtcNow;
        var stamp = now.ToOffset(Admin.IstCalendar.Offset).ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        return format switch
        {
            ReportFormat.Csv => new ExportFile($"{fileStem}-{stamp}.csv", "text/csv; charset=utf-8", ReportCsv.Write(table)),
            ReportFormat.Pdf => new ExportFile($"{fileStem}-{stamp}.pdf", "application/pdf", pdf.Render(table, now)),
            _ => throw new BusinessRuleException("invalid_format", "Unknown format", "Choose CSV or PDF."),
        };
    }

    /// <summary>File-name part from a free name: lower-case letters, digits and hyphens only.</summary>
    public static string Slug(string? value)
    {
        var chars = (value ?? string.Empty).ToLowerInvariant().Select(c => char.IsAsciiLetterOrDigit(c) ? c : '-').ToArray();
        var slug = string.Join('-', new string(chars).Split('-', StringSplitOptions.RemoveEmptyEntries));
        return slug.Length == 0 ? "organization" : slug[..Math.Min(slug.Length, 40)].Trim('-');
    }
}