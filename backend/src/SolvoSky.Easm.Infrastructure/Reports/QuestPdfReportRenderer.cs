using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

using SolvoSky.Easm.Application.Common.Reports;

namespace SolvoSky.Easm.Infrastructure.Reports;

/// <summary>
/// PDF exports of the CPanel history with QuestPDF (Community licence – free while the company's annual revenue is
/// under USD 1M; review the licence before that). A4 landscape: title, details, a striped table and page numbers.
/// Cells are plain text only; control characters are removed.
/// </summary>
internal sealed class QuestPdfReportRenderer : IPdfReportRenderer
{
    private const int SampleRows = 50;

    static QuestPdfReportRenderer()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] Render(ReportTable table, DateTimeOffset generatedAt)
    {
        ArgumentNullException.ThrowIfNull(table);
        var weights = Weights(table);

        return Document.Create(container => container.Page(page =>
        {
            page.Size(PageSizes.A4.Landscape());
            page.Margin(1.2f, Unit.Centimetre);
            page.DefaultTextStyle(style => style.FontSize(8).FontColor(Colors.Grey.Darken4));

            page.Header().PaddingBottom(8).Column(header =>
            {
                header.Item().Text("SolvoSky Defender · CPanel").FontSize(9).FontColor(Colors.Grey.Darken1);
                header.Item().Text(Clean(table.Title)).FontSize(16).Bold();
                foreach (var detail in table.Details)
                {
                    header.Item().Text(Clean(detail)).FontSize(9).FontColor(Colors.Grey.Darken2);
                }

                header.Item().Text($"Generated {ReportText.IstDateTime(generatedAt)} · {ReportText.Number(table.Rows.Count)} rows")
                    .FontSize(8)
                    .FontColor(Colors.Grey.Darken1);
            });

            page.Content().Element(content =>
            {
                if (table.Rows.Count == 0)
                {
                    content.PaddingTop(12).Text("No entries for these filters.").FontSize(10).Italic();
                    return;
                }

                content.Table(grid =>
                {
                    grid.ColumnsDefinition(columns =>
                    {
                        foreach (var weight in weights)
                        {
                            columns.RelativeColumn(weight);
                        }
                    });

                    grid.Header(head =>
                    {
                        foreach (var title in table.Headers)
                        {
                            head.Cell().Background(Colors.Grey.Lighten3).Padding(4).Text(Clean(title)).Bold();
                        }
                    });

                    for (var index = 0; index < table.Rows.Count; index++)
                    {
                        var background = index % 2 == 0 ? Colors.White : Colors.Grey.Lighten5;
                        foreach (var cell in table.Rows[index])
                        {
                            grid.Cell().Background(background).BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(Clean(cell));
                        }
                    }
                });
            });

            page.Footer().AlignCenter().Text(text =>
            {
                text.Span("Page ");
                text.CurrentPageNumber();
                text.Span(" of ");
                text.TotalPages();
            });
        })).GeneratePdf();
    }

    /// <summary>Column widths from the longest text in the header and the first rows (1–4 parts each).</summary>
    internal static float[] Weights(ReportTable table) =>
        table.Headers
            .Select((header, column) => table.Rows
                .Take(SampleRows)
                .Select(row => column < row.Count ? row[column].Length : 0)
                .Append(header.Length)
                .Max())
            .Select(length => Math.Clamp(length / 12f, 1f, 4f))
            .ToArray();

    /// <summary>Plain text without control characters (line breaks become spaces).</summary>
    internal static string Clean(string? value) =>
        new((value ?? string.Empty).Select(c => char.IsControl(c) ? ' ' : c).ToArray());
}