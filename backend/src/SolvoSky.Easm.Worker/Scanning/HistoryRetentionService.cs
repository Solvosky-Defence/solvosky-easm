using SolvoSky.Easm.Infrastructure.Scanning;

namespace SolvoSky.Easm.Worker.Scanning;

/// <summary>
/// Once a day deletes change history older than the retention period (<see cref="HistoryRetention"/>, default
/// 1 year). Safe in several Worker processes: deleting by age is idempotent.
/// </summary>
internal sealed partial class HistoryRetentionService(IServiceScopeFactory scopes, ILogger<HistoryRetentionService> logger) : BackgroundService
{
    private static readonly TimeSpan FirstRun = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan Interval = TimeSpan.FromHours(24);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(FirstRun, stoppingToken).ConfigureAwait(false);
            using var timer = new PeriodicTimer(Interval);
            do
            {
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    await scope.ServiceProvider.GetRequiredService<HistoryRetention>().PurgeAsync(stoppingToken).ConfigureAwait(false);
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

    [LoggerMessage(Level = LogLevel.Error, Message = "History retention failed; retrying tomorrow")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
