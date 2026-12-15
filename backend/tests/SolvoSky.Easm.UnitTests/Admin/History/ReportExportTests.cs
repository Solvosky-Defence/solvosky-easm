using System.Text;

using SolvoSky.Easm.Application.Admin.History;
using SolvoSky.Easm.Application.Common.Exceptions;
using SolvoSky.Easm.Application.Common.Reports;
using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Infrastructure.Reports;

namespace SolvoSky.Easm.UnitTests.Admin.History;

public sealed class ReportExportTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 20, 0, 0, TimeSpan.Zero); // 15 Dec, 01:30 IST

    private static readonly ReportTable Table = new(
        "Scan history",
        ["Organization: Acme"],
        ["Date", "Activity"],
        [["15 Dec 2026", "=HYPERLINK(\"http://evil\")"], ["14 Dec 2026", "Plain \"quoted\" text"]]);

    [Fact]
    public void Csv_HasBom_QuotesEveryCell_AndNeutralisesFormulas()
    {
        var bytes = ReportCsv.Write(Table);
        bytes.Take(3).ShouldBe(Encoding.UTF8.GetPreamble());

        var text = Encoding.UTF8.GetString(bytes[3..]);
        text.ShouldBe(
            "\"Date\",\"Activity\"\r\n" +
            "\"15 Dec 2026\",\"'=HYPERLINK(\"\"http://evil\"\")\"\r\n" +
            "\"14 Dec 2026\",\"Plain \"\"quoted\"\" text\"\r\n");
    }

    [Fact]
    public void Exporter_NamesFilesByIndiaDate_AndSetsTheType()
    {
        var pdf = new RecordingPdf();
        var exporter = new ReportExporter(pdf, new FixedClock(Now));

        var csv = exporter.Create(Table, ReportFormat.Csv, "scan-history-acme");
        csv.FileName.ShouldBe("scan-history-acme-20261215.csv");
        csv.ContentType.ShouldBe("text/csv; charset=utf-8");

        var document = exporter.Create(Table, ReportFormat.Pdf, "scan-history-acme");
        document.FileName.ShouldBe("scan-history-acme-20261215.pdf");
        document.ContentType.ShouldBe("application/pdf");
        pdf.GeneratedAt.ShouldBe(Now);

        Should.Throw<BusinessRuleException>(() => exporter.Create(Table, (ReportFormat)7, "x")).Code.ShouldBe("invalid_format");
    }

    [Theory]
    [InlineData("Acme Bank Ltd.", "acme-bank-ltd")]
    [InlineData("  मेरा संगठन  ", "organization")]
    [InlineData("../../etc/passwd", "etc-passwd")]
    public void Slug_IsSafeForFileNames(string name, string expected) => ReportExporter.Slug(name).ShouldBe(expected);

    [Fact]
    public void Text_UsesIndiaTime_AndReadablePeriods()
    {
        ReportText.IstDateTime(Now).ShouldBe("15 Dec 2026, 1:30 AM IST");
        ReportText.Period(null, null).ShouldBe("All dates");
        ReportText.Number(6_777_770m).ShouldBe("67,77,770"); // Indian grouping, as in the CPanel
        ReportText.Rows(1).ShouldBe("1 row");
        ReportText.Rows(1200).ShouldBe("1,200 rows");
        ReportText.Period(new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.FromHours(5.5)), null).ShouldBe("From 1 Jun 2026");
    }

    [Theory]
    [InlineData(0, 35, "35 s")]
    [InlineData(4, 5, "4 min 05 s")]
    public void Duration_IsShort(int minutes, int seconds, string expected) =>
        ExportScansHandler.Duration(Now, Now.AddMinutes(minutes).AddSeconds(seconds)).ShouldBe(expected);

    [Fact]
    public void Duration_IsEmptyUntilFinished() => ExportScansHandler.Duration(Now, null).ShouldBe(string.Empty);

    [Fact]
    public void Pdf_IsAValidDocument_EvenWithoutRows()
    {
        var renderer = new QuestPdfReportRenderer();

        var withRows = renderer.Render(Table, Now);
        var empty = renderer.Render(Table with { Rows = [] }, Now);

        Encoding.ASCII.GetString(withRows, 0, 5).ShouldBe("%PDF-");
        Encoding.ASCII.GetString(empty, 0, 5).ShouldBe("%PDF-");
    }

    [Fact]
    public void Pdf_ColumnWidthsFollowTheText_AndControlCharactersAreRemoved()
    {
        var weights = QuestPdfReportRenderer.Weights(new ReportTable("t", [], ["A", "Long header"], [["x", new string('y', 100)]]));

        weights.ShouldBe([1f, 4f]);
        QuestPdfReportRenderer.Clean("line\nbreak\u0007").ShouldBe("line break ");
    }

    private sealed class RecordingPdf : IPdfReportRenderer
    {
        public DateTimeOffset? GeneratedAt { get; private set; }

        public byte[] Render(ReportTable table, DateTimeOffset generatedAt)
        {
            GeneratedAt = generatedAt;
            return "%PDF-1.7"u8.ToArray();
        }
    }

    private sealed class FixedClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow => now;
    }
}