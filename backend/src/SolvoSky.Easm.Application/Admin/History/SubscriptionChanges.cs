using SolvoSky.Easm.Application.Common.Reports;
using SolvoSky.Easm.Domain.Tenancy;

namespace SolvoSky.Easm.Application.Admin.History;

/// <summary>
/// "What changed" of a subscription history entry, in plain words, by comparing its snapshot with the previous one
/// (e.g. "Modules added: Mail Defense", "Analyst seats 5 → 10"). Pure function: easy to test, no database.
/// </summary>
public static class SubscriptionChanges
{
    public static IReadOnlyList<string> Describe(SubscriptionEventDto? previous, SubscriptionEventDto current, Func<string, string> moduleName)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(moduleName);
        if (previous is null)
        {
            return
            [
                $"Subscription created: {current.Plan}, {Term(current.Term)}, {Period(current)}",
                $"Modules: {Modules(current.Modules, moduleName)}",
                $"Amount ₹{ReportText.Number(current.Amount)}",
            ];
        }

        var changes = new List<string>();
        if (previous.Plan != current.Plan)
        {
            changes.Add($"Plan {previous.Plan} → {current.Plan}");
        }

        var added = current.Modules.Except(previous.Modules, StringComparer.Ordinal).ToList();
        var removed = previous.Modules.Except(current.Modules, StringComparer.Ordinal).ToList();
        if (added.Count > 0)
        {
            changes.Add($"Modules added: {Modules(added, moduleName)}");
        }

        if (removed.Count > 0)
        {
            changes.Add($"Modules removed: {Modules(removed, moduleName)}");
        }

        if (previous.Term != current.Term)
        {
            changes.Add($"Term {Term(previous.Term)} → {Term(current.Term)}");
        }

        if (previous.StartsOn != current.StartsOn || previous.EndsOn != current.EndsOn)
        {
            changes.Add($"Period {Period(previous)} → {Period(current)}");
        }

        if (previous.Amount != current.Amount)
        {
            changes.Add($"Amount ₹{ReportText.Number(previous.Amount)} → ₹{ReportText.Number(current.Amount)}");
        }

        if (previous.Status != current.Status)
        {
            changes.Add($"Status {previous.Status} → {current.Status}");
        }

        AddSeats(changes, "Org Admin seats", previous.Allowances.OrgAdmins, current.Allowances.OrgAdmins);
        AddSeats(changes, "Analyst seats", previous.Allowances.Analysts, current.Allowances.Analysts);
        AddSeats(changes, "Identifier allowance", previous.Allowances.Identifiers, current.Allowances.Identifiers);

        return changes.Count > 0 ? changes : ["No change to the subscription"];
    }

    public static string Term(SubscriptionTerm term) => term switch
    {
        SubscriptionTerm.Trial => "Free trial",
        SubscriptionTerm.OneYear => "1 year",
        SubscriptionTerm.ThreeYears => "3 years",
        _ => "Custom dates",
    };

    public static string Modules(IEnumerable<string> codes, Func<string, string> moduleName)
    {
        ArgumentNullException.ThrowIfNull(moduleName);
        var names = codes.Select(moduleName).ToList();
        return names.Count == 0 ? "none" : string.Join(", ", names);
    }

    private static string Period(SubscriptionEventDto entry) => $"{ReportText.Date(entry.StartsOn)} – {ReportText.Date(entry.EndsOn)}";

    private static void AddSeats(List<string> changes, string label, int before, int after)
    {
        if (before != after)
        {
            changes.Add($"{label} {ReportText.Number(before)} → {ReportText.Number(after)}");
        }
    }
}