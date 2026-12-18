using FluentValidation;

using SolvoSky.Easm.Application.Common.Paging;
using SolvoSky.Easm.Application.Common.Reports;
using SolvoSky.Easm.Application.Common.Validation;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Domain.Scope;

namespace SolvoSky.Easm.Application.WatchList;

/// <summary>Subdomains found under one identifier.</summary>
public sealed class WatchListSubdomainQuery : PagedQuery
{
    public static readonly string[] SortFields = ["name", "state", "firstSeen", "lastSeen"];

    public AssetState? State { get; init; }
}

public sealed class WatchListSubdomainQueryValidator : PagedQueryValidator<WatchListSubdomainQuery>
{
    public WatchListSubdomainQueryValidator()
    {
        RuleFor(x => x.State).IsInEnum();
    }
}

/// <summary>IP addresses found under one identifier.</summary>
public sealed class WatchListAddressQuery : PagedQuery
{
    public static readonly string[] SortFields = ["ip", "hosts"];
}

public sealed class WatchListAddressQueryValidator : PagedQueryValidator<WatchListAddressQuery>
{
}

public enum WatchListExportView
{
    Identifiers,
    Subdomains,
    Addresses,
}

/// <summary>CSV or PDF export of the whole Watch List: identifiers, subdomains or IP addresses.</summary>
public sealed class WatchListExportQuery
{
    public ReportFormat Format { get; init; } = ReportFormat.Csv;

    public WatchListExportView View { get; init; } = WatchListExportView.Identifiers;

    /// <summary>Identifier type code (identifiers view).</summary>
    public string? Type { get; init; }

    /// <summary>Watch List tab, e.g. <c>domains</c> or <c>app-urls</c> (identifiers view).</summary>
    public string? Group { get; init; }

    /// <summary>Verification status (identifiers view).</summary>
    public VerificationStatus? Status { get; init; }

    public string? Search { get; init; }
}

public sealed class WatchListExportQueryValidator : AbstractValidator<WatchListExportQuery>
{
    public WatchListExportQueryValidator()
    {
        RuleFor(x => x.Format).IsInEnum();
        RuleFor(x => x.View).IsInEnum();
        RuleFor(x => x.Type).SafeText(50);
        RuleFor(x => x.Group).Must(g => g is null || WatchListGroups.IsKnown(g)).WithMessage("Unknown Asset Radar tab.");
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.Search).SafeText(PagedQueryValidator<WatchListSubdomainQuery>.MaxSearchLength);
    }
}