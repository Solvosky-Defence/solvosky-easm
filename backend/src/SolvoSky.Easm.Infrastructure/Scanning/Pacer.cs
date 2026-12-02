using System.Diagnostics;

namespace SolvoSky.Easm.Infrastructure.Scanning;

/// <summary>
/// Spaces calls evenly at most <c>ratePerSecond</c> per second (across all threads using this instance), so a scan
/// never bursts at a customer's or a data source's servers. One instance per scan run.
/// </summary>
internal sealed class Pacer(int ratePerSecond) : IDisposable
{
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly long intervalTicks = Stopwatch.Frequency / Math.Clamp(ratePerSecond, 1, 1000);
    private long nextTimestamp = Stopwatch.GetTimestamp();

    public async Task WaitAsync(CancellationToken cancellationToken)
    {
        TimeSpan delay;
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var now = Stopwatch.GetTimestamp();
            var slot = Math.Max(now, nextTimestamp);
            nextTimestamp = slot + intervalTicks;
            delay = Stopwatch.GetElapsedTime(now, slot);
        }
        finally
        {
            gate.Release();
        }

        if (delay > TimeSpan.Zero)
        {
            await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
        }
    }

    public void Dispose() => gate.Dispose();
}
