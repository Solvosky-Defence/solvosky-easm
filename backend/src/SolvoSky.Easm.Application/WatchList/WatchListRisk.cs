namespace SolvoSky.Easm.Application.WatchList;

/// <summary>Ordering by risk, used to put the riskiest identifiers, hosts and IPs first.</summary>
public static class WatchListRisk
{
    /// <summary>Weight that puts the riskiest first: one critical outranks any number of lower alerts below 1,000.</summary>
    public static long Rank(WatchListAlertCounts alerts)
    {
        ArgumentNullException.ThrowIfNull(alerts);
        return (alerts.Critical * 1_000_000_000L) + (alerts.High * 1_000_000L) + (alerts.Medium * 1_000L) + alerts.Low;
    }
}