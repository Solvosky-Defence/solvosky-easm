namespace SolvoSky.Easm.Application.Common.Time;

/// <summary>Current time in UTC. Inject instead of calling DateTimeOffset.UtcNow so code stays testable.</summary>
public interface IClock
{
    DateTimeOffset UtcNow { get; }
}
