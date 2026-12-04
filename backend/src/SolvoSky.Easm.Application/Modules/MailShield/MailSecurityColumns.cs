using SolvoSky.Easm.Application.Findings;

namespace SolvoSky.Easm.Application.Modules.MailShield;

/// <summary>Table columns and KPI groups of Email Security › Mail Security (keys match catalog.column_definitions and the frontend view spec): MX, MTA-STS, TLS-RPT, STARTTLS and the issue summary.</summary>
public static class MailSecurityColumns
{
    /// <summary>Columns this sub-module shows from its scan evidence.</summary>
    public static readonly IReadOnlySet<string> Columns = new HashSet<string>(StringComparer.Ordinal) { "mx", "mtaSts", "tlsRpt", "starttls", "issue" };

    /// <summary>Summary groups behind its KPI cards and charts (besides status, severity and the evidence summary).</summary>
    public static readonly IReadOnlySet<string> Groups = new HashSet<string>(StringComparer.Ordinal);

    public static void Fill(IDictionary<string, object?> data, FindingRawRow row) => EvidenceColumns.Fill(data, row, Columns);
}
