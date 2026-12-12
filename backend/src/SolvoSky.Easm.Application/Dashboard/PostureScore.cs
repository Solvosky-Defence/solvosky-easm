namespace SolvoSky.Easm.Application.Dashboard;

/// <summary>Open findings by severity.</summary>
public sealed record SeverityCountsDto(int Critical, int High, int Medium, int Low)
{
    public static readonly SeverityCountsDto None = new(0, 0, 0, 0);

    public int Total => Critical + High + Medium + Low;

    public SeverityCountsDto Add(SeverityCountsDto other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return new(Critical + other.Critical, High + other.High, Medium + other.Medium, Low + other.Low);
    }
}

/// <summary>A security rating out of 100 with its letter grade and word.</summary>
public sealed record PostureRating(int Score, string Grade, string Label);

/// <summary>
/// The security rating (0–100, higher is better) from the open findings and the size of the attack surface.
/// <list type="number">
/// <item>Risk points per asset: Critical 10, High 4, Medium 1, Low 0.25, divided by the monitored assets (at least 10),
/// so 50 findings on 500 assets weigh less than 50 findings on 10 assets.</item>
/// <item>Score = 100 × e^(−risk ÷ 8): it falls quickly at first and never jumps to zero.</item>
/// <item>Caps, so a serious finding is never hidden by a large clean surface: any Critical caps the score at 69
/// (grade D), 2 points lower per further Critical, never below 20; any High caps it at 84 (grade B), half a point
/// lower per further High, never below 70.</item>
/// </list>
/// </summary>
public static class PostureScore
{
    private const double CriticalPoints = 10;
    private const double HighPoints = 4;
    private const double MediumPoints = 1;
    private const double LowPoints = 0.25;
    private const double Steepness = 8;
    private const int MinimumAssets = 10;

    public static PostureRating Rate(SeverityCountsDto open, int assets)
    {
        ArgumentNullException.ThrowIfNull(open);
        var points = (Math.Max(0, open.Critical) * CriticalPoints)
            + (Math.Max(0, open.High) * HighPoints)
            + (Math.Max(0, open.Medium) * MediumPoints)
            + (Math.Max(0, open.Low) * LowPoints);
        var risk = points / Math.Max(assets, MinimumAssets);
        var score = Math.Min(100 * Math.Exp(-risk / Steepness), Cap(open));
        var rounded = (int)Math.Round(Math.Clamp(score, 0, 100), MidpointRounding.AwayFromZero);
        return new PostureRating(rounded, GradeOf(rounded), LabelOf(rounded));
    }

    /// <summary>The highest score the open Critical and High findings allow.</summary>
    public static double Cap(SeverityCountsDto open)
    {
        ArgumentNullException.ThrowIfNull(open);
        if (open.Critical > 0)
        {
            return Math.Max(20, 69 - (2 * (open.Critical - 1)));
        }

        return open.High > 0 ? Math.Max(70, 84 - ((open.High - 1) / 2d)) : 100;
    }

    public static string GradeOf(int score) => score switch
    {
        >= 90 => "A",
        >= 80 => "B",
        >= 70 => "C",
        >= 60 => "D",
        _ => "F",
    };

    public static string LabelOf(int score) => score switch
    {
        >= 90 => "Excellent",
        >= 80 => "Good",
        >= 70 => "Fair",
        >= 60 => "Weak",
        _ => "Poor",
    };
}