using System.Globalization;

using SolvoSky.Easm.Application.Admin;

namespace SolvoSky.Easm.Application.Common.Reports;

/// <summary>Formatting shared by the exports: India time, readable dates and Indian digit grouping (67,77,770).</summary>
public static class ReportText
{
    // Indian grouping (3 then 2 digits) on invariant digits, independent of the server's culture data.
    private static readonly NumberFormatInfo Indian = CreateIndianFormat();

    public static string IstDateTime(DateTimeOffset value) =>
        value.ToOffset(IstCalendar.Offset).ToString("d MMM yyyy, h:mm tt", CultureInfo.InvariantCulture) + " IST";

    public static string Date(DateOnly value) => value.ToString("d MMM yyyy", CultureInfo.InvariantCulture);

    public static string Number(decimal value) => value.ToString("#,##0.##", Indian);

    public static string Number(int value) => value.ToString("#,##0", Indian);

    /// <summary>"1 row", "12 rows".</summary>
    public static string Rows(int count) => count == 1 ? "1 row" : $"{Number(count)} rows";

    /// <summary>"1 Jun 2026 – 30 Jun 2026", "from 1 Jun 2026", "until …" or "All dates" (India days).</summary>
    public static string Period(DateTimeOffset? from, DateTimeOffset? to) => (from, to) switch
    {
        ({ } f, { } t) => $"{Day(f)} – {Day(t)}",
        ({ } f, null) => $"From {Day(f)}",
        (null, { } t) => $"Until {Day(t)}",
        _ => "All dates",
    };

    private static string Day(DateTimeOffset value) => Date(DateOnly.FromDateTime(value.ToOffset(IstCalendar.Offset).DateTime));

    private static NumberFormatInfo CreateIndianFormat()
    {
        var format = (NumberFormatInfo)CultureInfo.InvariantCulture.NumberFormat.Clone();
        format.NumberGroupSizes = [3, 2];
        return NumberFormatInfo.ReadOnly(format);
    }
}