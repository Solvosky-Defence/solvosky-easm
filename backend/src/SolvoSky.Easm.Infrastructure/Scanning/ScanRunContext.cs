using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Domain.Scanning;

namespace SolvoSky.Easm.Infrastructure.Scanning;

// Contracts between the shared scan engine (queue, runner, finding writer) and the module scanners
// (Modules/<Module>/<SubModule>/…Scanner.cs). A module scanner never touches the queue directly.

/// <summary>A verified domain identifier to scan.</summary>
internal sealed record ScanTarget(Guid IdentifierId, string Domain);

/// <summary>State of one scan run shared by its sub-module scanners.</summary>
internal sealed class ScanRunContext(ScanJob job, IReadOnlyList<ScanTarget> targets)
{
    public ScanJob Job { get; } = job;

    public IReadOnlyList<ScanTarget> Targets { get; } = targets;

    public bool Partial { get; private set; }

    public string? PartialReason { get; private set; }

    public void MarkPartial(string reason)
    {
        Partial = true;
        PartialReason ??= reason;
    }
}

internal interface IModuleScanner
{
    string ModuleCode { get; }

    string SubModuleCode { get; }

    Task RunAsync(ScanRunContext run, CancellationToken cancellationToken);
}

/// <summary>Severity and the short note shown under the asset. The worst matching rule wins.</summary>
internal sealed record RuleResult(FindingSeverity Severity, string? Note);
