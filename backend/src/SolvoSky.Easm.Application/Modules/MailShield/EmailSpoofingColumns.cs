using SolvoSky.Easm.Application.Findings;

namespace SolvoSky.Easm.Application.Modules.MailShield;

/// <summary>
/// Table columns and KPI groups of Email Security › Email Spoofing (keys match catalog.column_definitions and the
/// frontend view spec): the spoofing verdict, then SPF, DMARC and DKIM results.
/// </summary>
public static class EmailSpoofingColumns
{
    public const string SpoofProtected = "Spoof-protected";
    public const string Spoofable = "Spoofable";
    public const string PartialProtection = "Partial protection";

    /// <summary>Columns this sub-module shows from its scan evidence.</summary>
    public static readonly IReadOnlySet<string> Columns = new HashSet<string>(StringComparer.Ordinal) { "spoofStatus", "spf", "dmarc", "dkim" };

    /// <summary>Summary groups behind its KPI cards and charts (besides status, severity and the evidence summary).</summary>
    public static readonly IReadOnlySet<string> Groups = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>Colour of a spoofing verdict: protected green, spoofable red, partial amber, unverified grey.</summary>
    public static string ToneOf(string verdict) => verdict switch
    {
        SpoofProtected => "good",
        Spoofable => "bad",
        PartialProtection => "warn",
        _ => "neutral",
    };

    public static void Fill(IDictionary<string, object?> data, FindingRawRow row)
    {
        EvidenceColumns.Fill(data, row, Columns);

        // Results scanned before the verdict column existed: the verdict is the evidence summary.
        if (!data.ContainsKey("spoofStatus") && data.TryGetValue("summary", out var summary) && summary is string verdict)
        {
            data["spoofStatus"] = verdict;
            data["spoofStatus" + EvidenceColumns.ToneSuffix] = ToneOf(verdict);
        }
    }
}
