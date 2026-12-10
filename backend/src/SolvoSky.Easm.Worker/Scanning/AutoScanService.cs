using Microsoft.Extensions.Options;

using SolvoSky.Easm.Infrastructure.Scanning;

namespace SolvoSky.Easm.Worker.Scanning;

/// <summary>
/// Every 5 minutes queues the first scans and Auto scans that are due (<see cref="AutoScanScheduler"/>). Running it in several
/// Worker processes is safe: the queue keeps one waiting scan per organisation and module (unique index).
/// </summary>
internal sealed partial class AutoScanService(
    IServiceScopeFactory scopes,
    IOptions<ScanningOptions> options,
    ILogger<AutoScanService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.ProcessScans)
        {
            LogOff(logger);
            return;
        }

        using var timer = new PeriodicTimer(Interval);
        try
        {
            do
            {
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    await scope.ServiceProvider.GetRequiredService<ScanningSettingsRefresher>().RefreshAsync(stoppingToken).ConfigureAwait(false);
                    if (!options.Value.AutoScans)
                    {
                        continue; // switched off (Platform settings → Scanning, or Scanning:AutoScans); checked again on the next tick
                    }

                    var queued = await scope.ServiceProvider.GetRequiredService<AutoScanScheduler>().QueueDueAsync(stoppingToken).ConfigureAwait(false);
                    if (queued > 0)
                    {
                        LogQueued(logger, queued);
                    }
                }
                catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
                {
                    LogFailed(logger, exception);
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Shutting down.
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "This process does not run scans (Scanning:ProcessScans = false), so it queues no automatic scans either")]
    private static partial void LogOff(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Queued {Count} automatic scan(s)")]
    private static partial void LogQueued(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "Queueing automatic scans failed; retrying on the next tick")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}