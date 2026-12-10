using SolvoSky.Easm.Infrastructure.Scanning;
using SolvoSky.Easm.Infrastructure.Scanning.Geo;

namespace SolvoSky.Easm.Worker.Scanning;

/// <summary>
/// Every 15 minutes looks up the location of new public IP addresses found by scans (Global Threat Map), see
/// <see cref="IpGeolocationRefresher"/>. Several Worker processes may run it: the unique index on the address makes
/// a duplicate insert fail harmlessly, and the next run continues.
/// </summary>
internal sealed partial class IpGeolocationService(IServiceScopeFactory scopes, ILogger<IpGeolocationService> logger) : BackgroundService
{
    private static readonly TimeSpan FirstRun = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(15);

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
                    await scope.ServiceProvider.GetRequiredService<ScanningSettingsRefresher>().RefreshAsync(stoppingToken).ConfigureAwait(false);
                    await scope.ServiceProvider.GetRequiredService<IpGeolocationRefresher>().RefreshAsync(stoppingToken).ConfigureAwait(false);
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

    [LoggerMessage(Level = LogLevel.Error, Message = "IP geolocation failed; retrying on the next run")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}