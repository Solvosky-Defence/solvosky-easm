using System.Text.Json;

using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Persistence;

namespace SolvoSky.Easm.Infrastructure.Scanning;

/// <summary>
/// Writes the change history of assets (results.asset_observations). A scanner takes a snapshot of what it is about
/// to change (<see cref="Snapshot"/>), updates the asset, and calls <see cref="Record"/> with the before and after
/// snapshots: a row is added only for a new asset or when something really changed, so the history is a list of
/// changes, not a copy of every scan. Snapshots must contain only observed values (no timestamps, no counters).
/// </summary>
internal sealed class AssetObservationWriter(EasmDbContext db, IClock clock)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private Guid? scanJobId;

    /// <summary>Called by the job runner: observations from now on belong to this scan.</summary>
    public void BeginScan(Guid scanId) => scanJobId = scanId;

    /// <summary>Stable JSON of the observed values (same values → same text).</summary>
    public static string Snapshot(object values) => JsonSerializer.Serialize(values, Json);

    /// <summary>Adds an observation when <paramref name="after"/> differs from <paramref name="before"/> (null = new asset).</summary>
    /// <returns>True when a change was recorded.</returns>
    public bool Record(Asset asset, string kind, string? before, string after)
    {
        ArgumentNullException.ThrowIfNull(asset);
        ArgumentException.ThrowIfNullOrWhiteSpace(after);
        if (string.Equals(before, after, StringComparison.Ordinal) || after.Length > AssetObservation.DataMaxLength)
        {
            return false;
        }

        db.AssetObservations.Add(AssetObservation.Record(asset, scanJobId, kind, after, clock.UtcNow));
        return true;
    }
}
