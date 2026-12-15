using System.Text;

namespace SolvoSky.Easm.Application.Common.Reports;

/// <summary>CSV for spreadsheets: UTF-8 with BOM, CRLF lines, every cell quoted and formula-injection safe.</summary>
public static class ReportCsv
{
    public static byte[] Write(ReportTable table)
    {
        ArgumentNullException.ThrowIfNull(table);
        var csv = new StringBuilder();
        AppendRow(csv, table.Headers);
        foreach (var row in table.Rows)
        {
            AppendRow(csv, row);
        }

        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(csv.ToString())];
    }

    /// <summary>CSV cell: quoted, inner quotes doubled, formula starters (= + - @ tab CR) neutralised with a leading quote.</summary>
    public static string Cell(string? value)
    {
        var text = value ?? string.Empty;
        if (text.Length > 0 && text[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
        {
            text = "'" + text;
        }

        return "\"" + text.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    }

    private static void AppendRow(StringBuilder csv, IEnumerable<string?> cells) =>
        csv.Append(string.Join(',', cells.Select(Cell))).Append("\r\n");
}