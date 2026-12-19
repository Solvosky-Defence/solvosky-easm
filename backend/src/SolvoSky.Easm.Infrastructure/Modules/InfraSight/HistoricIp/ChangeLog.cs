using System.Globalization;
using System.Text.Json;

namespace SolvoSky.Easm.Infrastructure.Modules.InfraSight.HistoricIp;

/// <summary>One recorded change of a row: "IP change" or "Location change", from → to, on a day (yyyy-MM-dd, UTC).</summary>
internal sealed record IpTrackingChange(string Type, string Previous, string Current, string Detected);

/// <summary>
/// Change history of an IP Tracking row: every IP change and location change, newest first, carried from scan to scan
/// in the evidence ("changes"). The first scan with this layout starts it from what the history already shows (the
/// address used before the current one, and the earlier location); after that each scan adds what changed since the
/// previous one. An unknown address or location never counts as a change.
/// </summary>
internal static class ChangeLog
{
    public const string IpChange = "IP change";
    public const string LocationChange = "Location change";
    private const int MaxEntries = 50;

    /// <param name="earlier">What the previous scan stored; null on the first scan.</param>
    /// <param name="currentIp">Current address now (null when not resolving).</param>
    /// <param name="location">Location of the current address now.</param>
    /// <param name="seedPreviousIp">Address used before the current one (seeds the log on the first scan).</param>
    /// <param name="seedIpChangedOn">Day the current address replaced it.</param>
    /// <param name="seedPreviousLocation">Earlier location from location tracking (seeds the log on the first scan).</param>
    /// <param name="seedLocationChangedOn">Day the location changed.</param>
    /// <param name="today">Day of this scan.</param>
    public static IReadOnlyList<IpTrackingChange> Next(
        LocationTrail? earlier,
        string? currentIp,
        string? location,
        string? seedPreviousIp,
        string? seedIpChangedOn,
        string? seedPreviousLocation,
        string? seedLocationChangedOn,
        DateOnly today)
    {
        var day = today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var added = new List<IpTrackingChange>();
        if (earlier?.Changes is null)
        {
            // First scan with a change log: start it from the history we already hold.
            if (Known(currentIp) && Known(seedPreviousIp) && !Same(seedPreviousIp, currentIp))
            {
                added.Add(new IpTrackingChange(IpChange, seedPreviousIp!, currentIp!, seedIpChangedOn ?? day));
            }

            if (Known(location) && Known(seedPreviousLocation) && !Same(seedPreviousLocation, location))
            {
                added.Add(new IpTrackingChange(LocationChange, seedPreviousLocation!, location!, seedLocationChangedOn ?? day));
            }

            return [.. added.OrderByDescending(c => c.Detected, StringComparer.Ordinal).Take(MaxEntries)];
        }

        if (Known(currentIp) && Known(earlier.CurrentIp) && !Same(earlier.CurrentIp, currentIp))
        {
            added.Add(new IpTrackingChange(IpChange, earlier.CurrentIp!, currentIp!, day));
        }

        if (Known(location) && Known(earlier.Location) && !Same(earlier.Location, location))
        {
            added.Add(new IpTrackingChange(LocationChange, earlier.Location!, location!, day));
        }

        return [.. added.Concat(earlier.Changes).Take(MaxEntries)];
    }

    /// <summary>"3 changes", "1 change" or "No changes" (the Changes column).</summary>
    public static string Label(int count) => count switch
    {
        0 => "No changes",
        1 => "1 change",
        _ => $"{count} changes",
    };

    /// <summary>The change list the previous scan stored; null when it stored none (an earlier layout).</summary>
    internal static IReadOnlyList<IpTrackingChange>? Read(JsonElement root)
    {
        if (!root.TryGetProperty("changes", out var changes) || changes.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var list = new List<IpTrackingChange>();
        foreach (var item in changes.EnumerateArray().Take(MaxEntries))
        {
            if (item.ValueKind == JsonValueKind.Object
                && Text(item, "type") is { } type && (type == IpChange || type == LocationChange)
                && Text(item, "previous") is { } previous && Text(item, "current") is { } current
                && Text(item, "detected") is { } detected
                && DateOnly.TryParseExact(detected, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            {
                list.Add(new IpTrackingChange(type, previous, current, detected));
            }
        }

        return list;
    }

    private static bool Known(string? value) => !string.IsNullOrWhiteSpace(value) && value != "Unknown" && value != "Not resolving";

    private static bool Same(string? a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    /// <summary>Stored text values are our own, but still bounded: at most 120 characters.</summary>
    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String && value.GetString() is { Length: > 0 and <= 120 } text
            ? text
            : null;
}