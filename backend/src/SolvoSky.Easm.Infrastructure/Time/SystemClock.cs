using SolvoSky.Easm.Application.Common.Time;

namespace SolvoSky.Easm.Infrastructure.Time;

internal sealed class SystemClock(TimeProvider timeProvider) : IClock
{
    public DateTimeOffset UtcNow => timeProvider.GetUtcNow();
}
