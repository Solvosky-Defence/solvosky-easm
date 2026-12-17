using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Infrastructure.Persistence;

namespace SolvoSky.Easm.Infrastructure.Scanning;

/// <summary>
/// Deletes change history older than <see cref="ScanningOptions.HistoryRetentionDays"/> (default 1 year) for all
/// organisations: asset observations (except the latest of each asset and kind, which is the current state) and
/// finding-scan links, and workspace page views (the append-only audit log itself is never touched). Runs in the Worker without an organisation, hence the explicit IgnoreQueryFilters; it only
/// deletes by age and never touches findings, finding history (append-only) or comments.
/// </summary>
public sealed partial class HistoryRetention(EasmDbContext db, IClock clock, IOptions<ScanningOptions> options, ILogger<HistoryRetention> logger)
{
    public async Task<(int Observations, int Links, int PageViews)> PurgeAsync(CancellationToken cancellationToken)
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

        var pageViews = await db.PageViews.IgnoreQueryFilters()
            .Where(p => p.ViewedAt < cutoff)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        if (observations + links + pageViews > 0)
        {
            LogPurged(logger, observations, links, pageViews, cutoff);
        }

        return (observations, links, pageViews);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "History retention: deleted {Observations} asset observations, {Links} finding-scan links and {PageViews} page views older than {Cutoff}")]
    private static partial void LogPurged(ILogger logger, int observations, int links, int pageViews, DateTimeOffset cutoff);
}