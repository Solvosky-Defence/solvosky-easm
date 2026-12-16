using SolvoSky.Easm.Domain.Results;

namespace SolvoSky.Easm.Application.Findings.Queue;

/// <summary>
/// Risk of one finding, 0–100, for the queue's Risk column (higher = look first). Only open findings carry risk.
/// <list type="number">
/// <item>Severity sets the base: Critical 90, High 70, Medium 45, Low 20.</item>
/// <item>Recently seen adds up to 10: last 24 hours +10, last 7 days +6, last 30 days +3, older +0.</item>
/// </list>
/// The bonus never lifts a finding above the next severity, so "Risk" sorting is simply: open first, then severity,
/// then most recently seen – which the database can do with an index.
/// </summary>
public static class FindingRisk
{
    public const int Max = 100;

    public static int Score(FindingSeverity severity, FindingStatus status, DateTimeOffset lastSeenAt, DateTimeOffset now)
    {
        if (status != FindingStatus.Open)
        {
            return 0;
        }

        var age = now - lastSeenAt;
        var recency = age <= TimeSpan.FromDays(1) ? 10
            : age <= TimeSpan.FromDays(7) ? 6
            : age <= TimeSpan.FromDays(30) ? 3
            : 0;
        return Math.Min(Max, Base(severity) + recency);
    }

    private static int Base(FindingSeverity severity) => severity switch
    {
        FindingSeverity.Critical => 90,
        FindingSeverity.High => 70,
        FindingSeverity.Medium => 45,
        _ => 20,
    };
}