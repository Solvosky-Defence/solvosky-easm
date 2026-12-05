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
        if (!options.Value.ProcessScans || !options.Value.AutoScans)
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

    [LoggerMessage(Level = LogLevel.Information, Message = "Automatic scans are switched off (Scanning:ProcessScans / Scanning:AutoScans); only requested scans run")]
    private static partial void LogOff(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Queued {Count} automatic scan(s)")]
    private static partial void LogQueued(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "Queueing automatic scans failed; retrying on the next tick")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}