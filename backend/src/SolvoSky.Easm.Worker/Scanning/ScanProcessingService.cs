using Microsoft.Extensions.Options;

using SolvoSky.Easm.Infrastructure.Scanning;

namespace SolvoSky.Easm.Worker.Scanning;

/// <summary>
/// Picks up queued scans and runs them, at most <see cref="ScanningOptions.MaxParallelScans"/> at a time per Worker
/// process. Each scan runs in its own DI scope (own DbContext and organisation context). Several Worker processes
/// are safe: the claim is one SQL statement with FOR UPDATE SKIP LOCKED and a renewable lease.
/// </summary>
internal sealed partial class ScanProcessingService(
    IServiceScopeFactory scopes,
    IOptions<ScanningOptions> options,
    ILogger<ScanProcessingService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.ProcessScans)
        {
            LogDisabled(logger);
            return;
        }

        var running = new List<Task>();
        using var timer = new PeriodicTimer(Interval);
        LogStarted(logger);

        try
        {
            do
            {
                running.RemoveAll(t => t.IsCompleted);
                while (running.Count < options.Value.SafeParallelScans && !stoppingToken.IsCancellationRequested)
                {
                    var scanId = await TryClaimAsync(stoppingToken).ConfigureAwait(false);
                    if (scanId is null)
                    {
                        break;
                    }

                    running.Add(RunAsync(scanId.Value, stoppingToken));
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Shutting down.
        }

        // Running scans release their lease on shutdown (ScanJobRunner) so another Worker continues them.
        await Task.WhenAll(running).ConfigureAwait(false);
    }

    private async Task<Guid?> TryClaimAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            // Saved platform settings (speed limits, switches, parallel scans) apply from the next scan on.
            await scope.ServiceProvider.GetRequiredService<ScanningSettingsRefresher>().RefreshAsync(stoppingToken).ConfigureAwait(false);
            return await scope.ServiceProvider.GetRequiredService<IScanJobProcessor>().ClaimNextAsync(stoppingToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
        {
            // Database down or similar: try again on the next tick.
            LogClaimFailed(logger, exception);
            return null;
        }
    }

    private async Task RunAsync(Guid scanId, CancellationToken stoppingToken)
    {
        // Leave the polling loop at once; the scan runs in the background.
        await Task.Yield();
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IScanJobProcessor>().RunAsync(scanId, stoppingToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Shutting down; the runner released the lease.
        }
        catch (Exception exception)
        {
            // The runner records scanner failures itself; this only catches infrastructure errors (database lost).
            // The lease expires and the scan is claimed again (up to its attempt limit).
            LogRunFailed(logger, exception, scanId);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Scan processing started")]
    private static partial void LogStarted(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Scan processing is switched off (Scanning:ProcessScans = false)")]
    private static partial void LogDisabled(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "Claiming the next scan failed; retrying on the next tick")]
    private static partial void LogClaimFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Scan {ScanId} stopped with an infrastructure error; it is retried when its lease expires")]
    private static partial void LogRunFailed(ILogger logger, Exception exception, Guid scanId);
}