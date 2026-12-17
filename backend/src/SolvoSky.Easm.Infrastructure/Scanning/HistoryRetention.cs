using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Infrastructure.Persistence;

namespace SolvoSky.Easm.Infrastructure.Scanning;

/// <summary>
/// Deletes change history older than <see cref="ScanningOptions.HistoryRetentionDays"/> (default 1 year) for all
/// organisations: asset observations (except the latest of each asset and kind, which is the current state) and
/// finding-scan links, and workspace screen activity – pages opened and clicks (the append-only audit log itself is
/// never touched). Runs in the Worker without an organisation, hence the explicit IgnoreQueryFilters; it only
/// deletes by age and never touches findings, finding history (append-only) or comments.
/// </summary>
public sealed partial class HistoryRetention(EasmDbContext db, IClock clock, IOptions<ScanningOptions> options, ILogger<HistoryRetention> logger)
{
    public async Task<(int Observations, int Links, int UiEvents)> PurgeAsync(CancellationToken cancellationToken)
    {
        var cutoff = clock.UtcNow - options.Value.SafeHistoryRetention;

        var observations = await db.AssetObservations.IgnoreQueryFilters()
            .Where(o => o.ObservedAt < cutoff
                && db.AssetObservations.IgnoreQueryFilters().Any(n => n.AssetId == o.AssetId && n.Kind == o.Kind && n.ObservedAt > o.ObservedAt))
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        var links = await db.FindingScans.IgnoreQueryFilters()
            .Where(l => l.SeenAt < cutoff)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        var uiEvents = await db.UiEvents.IgnoreQueryFilters()
            .Where(e => e.OccurredAt < cutoff)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        if (observations + links + uiEvents > 0)
        {
            LogPurged(logger, observations, links, uiEvents, cutoff);
        }

        return (observations, links, uiEvents);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "History retention: deleted {Observations} asset observations, {Links} finding-scan links and {UiEvents} screen events older than {Cutoff}")]
    private static partial void LogPurged(ILogger logger, int observations, int links, int uiEvents, DateTimeOffset cutoff);
}