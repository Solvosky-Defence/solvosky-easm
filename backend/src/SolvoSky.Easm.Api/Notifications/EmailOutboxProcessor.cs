using SolvoSky.Easm.Infrastructure.Notifications;

namespace SolvoSky.Easm.Api.Notifications;

/// <summary>
/// Polls the e-mail outbox every few seconds and delivers due messages. Runs in every API instance; the database
/// claim (FOR UPDATE SKIP LOCKED) makes sure each message is sent by one instance only.
/// </summary>
internal sealed partial class EmailOutboxProcessor(IServiceScopeFactory scopes, ILogger<EmailOutboxProcessor> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        do
        {
            try
            {
                int handled;
                do
                {
                    await using var scope = scopes.CreateAsyncScope();
                    handled = await scope.ServiceProvider.GetRequiredService<EmailOutboxWorker>().ProcessDueAsync(stoppingToken);
                }
                while (handled == EmailOutboxWorker.BatchSize && !stoppingToken.IsCancellationRequested);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                // Database down or similar: keep the processor alive and try again on the next tick.
                LogFailed(logger, exception);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "E-mail outbox processing failed; retrying on the next tick")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
