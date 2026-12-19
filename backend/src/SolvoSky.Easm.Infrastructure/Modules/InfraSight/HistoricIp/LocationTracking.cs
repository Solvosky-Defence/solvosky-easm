using System.Globalization;
using System.Text.Json;

namespace SolvoSky.Easm.Infrastructure.Modules.InfraSight.HistoricIp;

/// <summary>
/// What the previous scan stored about a row's location (evidence.profile): the location then, and the earlier location
/// and change date it already carried. Dates are yyyy-MM-dd (UTC).
/// </summary>
internal sealed record LocationTrail(string? Location, string? PreviousLocation, string? ChangedOn)
{
    /// <summary>Current address the previous scan stored (for the change log).</summary>
    public string? CurrentIp { get; init; }

    /// <summary>Change log the previous scan stored; null when it stored none (an earlier layout).</summary>
    public IReadOnlyList<IpTrackingChange>? Changes { get; init; }
}

/// <summary>
/// Location tracking for IP Tracking: when a host's (or address's) location changes – because it moved to another IP,
/// or because the same IP is now located elsewhere – the earlier location and the day of the change are kept, scan
/// after scan, until the location changes again. An unknown location (lookup off or failed) never counts as a change.
/// </summary>
internal static class LocationTracking
{
    private const string Unknown = "Unknown";

    /// <summary>
    /// The previous location and when it changed, or (null, null) when the location never changed.
    /// </summary>
    /// <param name="current">Location of the current address now.</param>
    /// <param name="earlier">What the previous scan stored, when there was one.</param>
    /// <param name="ipChangeLocation">Location of the address used before the current one (IP change), when known.</param>
    /// <param name="ipChangeOn">Day the current address replaced it.</param>
    /// <param name="today">Day of this scan.</param>
    public static (string? Previous, string? ChangedOn) Track(
        string? current,
        LocationTrail? earlier,
        string? ipChangeLocation,
        string? ipChangeOn,
        DateOnly today)
    {
        // 1. Located somewhere else than at the previous scan (same IP re-located, or a new IP elsewhere).
        if (Known(current) && earlier is not null && Known(earlier.Location) && !Same(earlier.Location, current))
        {
            return (earlier.Location, today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        }

        // 2. Unchanged since the previous scan: keep the change it already recorded (unless it moved back there).
        if (earlier is not null && Known(earlier.PreviousLocation) && !Same(earlier.PreviousLocation, current))
        {
            return (earlier.PreviousLocation, earlier.ChangedOn);
        }

        // 3. First scan with this layout: the address used before the current one was located elsewhere.
        if (Known(current) && Known(ipChangeLocation) && !Same(ipChangeLocation, current))
        {
            return (ipChangeLocation, ipChangeOn);
        }

        return (null, null);
    }

    /// <summary>Reads the location trail the previous scan stored; null when there is none or it cannot be read.</summary>
    public static LocationTrail? Read(string? evidence)
    {
        if (string.IsNullOrWhiteSpace(evidence))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(evidence);
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("profile", out var profile)
                || profile.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            return new LocationTrail(Text(profile, "location"), Text(profile, "previousLocation"), Day(Text(profile, "locationChanged")))
            {
                CurrentIp = Text(profile, "currentIp"),
                Changes = ChangeLog.Read(document.RootElement),
            };
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static bool Known(string? location) => !string.IsNullOrWhiteSpace(location) && location != Unknown;

    private static bool Same(string? a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    /// <summary>Stored text values are our own, but still bounded: at most 120 characters.</summary>
    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String && value.GetString() is { Length: > 0 and <= 120 } text
            ? text
            : null;

    private static string? Day(string? text) =>
        DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _) ? text : null;
}