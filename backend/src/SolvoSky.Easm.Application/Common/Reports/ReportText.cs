using System.Globalization;

using SolvoSky.Easm.Application.Admin;

namespace SolvoSky.Easm.Application.Common.Reports;

/// <summary>Formatting shared by the exports: India time and readable dates (en-IN style, invariant digits).</summary>
public static class ReportText
{
    public static string IstDateTime(DateTimeOffset value) =>
        value.ToOffset(IstCalendar.Offset).ToString("d MMM yyyy, h:mm tt", CultureInfo.InvariantCulture) + " IST";

    public static string Date(DateOnly value) => value.ToString("d MMM yyyy", CultureInfo.InvariantCulture);

    public static string Number(decimal value) => value.ToString("#,##0.##", CultureInfo.InvariantCulture);

    public static string Number(int value) => value.ToString("#,##0", CultureInfo.InvariantCulture);

    /// <summary>"1 Jun 2026 – 30 Jun 2026", "from 1 Jun 2026", "until …" or "All dates" (India days).</summary>
    public static string Period(DateTimeOffset? from, DateTimeOffset? to) => (from, to) switch
    {
        ({ } f, { } t) => $"{Day(f)} – {Day(t)}",
        ({ } f, null) => $"From {Day(f)}",
        (null, { } t) => $"Until {Day(t)}",
        _ => "All dates",
    };

    private static string Day(DateTimeOffset value) => Date(DateOnly.FromDateTime(value.ToOffset(IstCalendar.Offset).DateTime));
}