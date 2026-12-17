using FluentValidation;

using SolvoSky.Easm.Application.Common.Reports;
using SolvoSky.Easm.Domain.Results;

namespace SolvoSky.Easm.Application.Findings;

/// <summary>Rows ticked in a findings table, for bulk actions (status change, export of the selection).</summary>
public static class FindingSelection
{
    /// <summary>Most findings one bulk action may touch (the table refuses to tick more).</summary>
    public const int MaxIds = 500;

    /// <summary>1 to <see cref="MaxIds"/> finding IDs, none empty and none twice.</summary>
    public static IRuleBuilderOptions<T, Guid[]?> SelectedFindings<T>(this IRuleBuilder<T, Guid[]?> rule) =>
        rule.NotEmpty()
            .WithMessage("Select at least one finding.")
            .Must(ids => ids is null || ids.Length <= MaxIds)
            .WithMessage($"Select at most {MaxIds} findings at a time.")
            .Must(ids => ids is null || ids.All(id => id != Guid.Empty))
            .WithMessage("Finding IDs must not be empty.")
            .Must(ids => ids is null || ids.Distinct().Count() == ids.Length)
            .WithMessage("Each finding may be selected only once.");
}

/// <summary><c>POST …/export</c> of a module table: CSV of the ticked rows only.</summary>
public sealed record SelectedFindingsRequest(Guid[]? Ids);

public sealed class SelectedFindingsRequestValidator : AbstractValidator<SelectedFindingsRequest>
{
    public SelectedFindingsRequestValidator() => RuleFor(x => x.Ids).SelectedFindings();
}

/// <summary><c>POST /findings/export</c>: the ticked rows of the Findings page as CSV or PDF.</summary>
public sealed record SelectedFindingsExportRequest(Guid[]? Ids, ReportFormat Format = ReportFormat.Csv);

public sealed class SelectedFindingsExportRequestValidator : AbstractValidator<SelectedFindingsExportRequest>
{
    public SelectedFindingsExportRequestValidator()
    {
        RuleFor(x => x.Ids).SelectedFindings();
        RuleFor(x => x.Format).IsInEnum();
    }
}

/// <summary><c>POST /findings/bulk-status</c>: one status for every ticked finding.</summary>
public sealed record BulkFindingStatusRequest(Guid[]? Ids, FindingStatus Status);

public sealed class BulkFindingStatusRequestValidator : AbstractValidator<BulkFindingStatusRequest>
{
    public BulkFindingStatusRequestValidator()
    {
        RuleFor(x => x.Ids).SelectedFindings();
        RuleFor(x => x.Status).IsInEnum();
    }
}

/// <summary>How many findings got the new status, and how many already had it.</summary>
public sealed record BulkFindingStatusResult(int Changed, int Unchanged);