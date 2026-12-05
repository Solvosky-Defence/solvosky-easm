using System.Net;

using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Domain.Scanning;

namespace SolvoSky.Easm.Infrastructure.Scanning;

// Contracts between the shared scan engine (queue, runner, finding writer) and the module scanners
// (Modules/<Module>/<SubModule>/…Scanner.cs). A module scanner never touches the queue directly.

/// <summary>What a verified identifier is, as far as the scanners are concerned.</summary>
internal enum ScanTargetKind
{
    /// <summary>A registrable domain (identifier type "domain").</summary>
    Domain,

    /// <summary>A host name below a registered domain (identifier type "subdomain").</summary>
    Subdomain,

    /// <summary>A public IPv4 or IPv6 address (identifier type "ip-address").</summary>
    IpAddress,
}

/// <summary>
/// A verified identifier to scan. <see cref="Value"/> is normalised: a lower-case host name, or an IP address in
/// its canonical text form. The runner only builds targets whose value passed the same validation again.
/// </summary>
internal sealed record ScanTarget(Guid IdentifierId, ScanTargetKind Kind, string Value)
{
    /// <summary>Identifier type codes (catalog.identifier_types) and the kind of target each becomes.</summary>
    public static readonly IReadOnlyDictionary<string, ScanTargetKind> KindsByType = new Dictionary<string, ScanTargetKind>(StringComparer.Ordinal)
    {
        ["domain"] = ScanTargetKind.Domain,
        ["subdomain"] = ScanTargetKind.Subdomain,
        ["ip-address"] = ScanTargetKind.IpAddress,
    };

    /// <summary>Domain and subdomain targets: every check that works on a host name.</summary>
    public static readonly IReadOnlySet<ScanTargetKind> Names = new HashSet<ScanTargetKind> { ScanTargetKind.Domain, ScanTargetKind.Subdomain };

    /// <summary>Host names and IP addresses.</summary>
    public static readonly IReadOnlySet<ScanTargetKind> NamesAndAddresses = new HashSet<ScanTargetKind> { ScanTargetKind.Domain, ScanTargetKind.Subdomain, ScanTargetKind.IpAddress };

    public bool IsAddress => Kind == ScanTargetKind.IpAddress;

    /// <summary>The host name of a domain or subdomain target. Fails for an IP target, so no name check ever runs on an address by mistake.</summary>
    public string Domain => IsAddress
        ? throw new InvalidOperationException("An IP address target has no domain name.")
        : Value;

    /// <summary>The address of an IP target.</summary>
    public IPAddress Address => IsAddress
        ? IPAddress.Parse(Value)
        : throw new InvalidOperationException("A domain target has no address.");

    /// <summary>Kind and value only (the record's default text would read <see cref="Domain"/> and <see cref="Address"/>, one of which always fails).</summary>
    public override string ToString() => $"{Kind} {Value}";
}

/// <summary>State of one scan run shared by its sub-module scanners.</summary>
internal sealed class ScanRunContext(ScanJob job, IReadOnlyList<ScanTarget> targets)
{
    public ScanJob Job { get; } = job;

    /// <summary>Every verified identifier of the module's types.</summary>
    public IReadOnlyList<ScanTarget> AllTargets { get; } = targets;

    /// <summary>The targets of the scanner that is running now (the kinds it supports, see <see cref="IModuleScanner.TargetKinds"/>).</summary>
    public IReadOnlyList<ScanTarget> Targets { get; private set; } = targets;

    public bool Partial { get; private set; }

    public string? PartialReason { get; private set; }

    /// <summary>Called by the runner before each scanner: only the identifier kinds that scanner can work on.</summary>
    public void UseTargetsOf(IModuleScanner scanner)
    {
        ArgumentNullException.ThrowIfNull(scanner);
        Targets = TargetsOf(scanner, AllTargets);
    }

    public static IReadOnlyList<ScanTarget> TargetsOf(IModuleScanner scanner, IReadOnlyList<ScanTarget> targets)
    {
        ArgumentNullException.ThrowIfNull(scanner);
        ArgumentNullException.ThrowIfNull(targets);
        return targets.Where(t => scanner.TargetKinds.Contains(t.Kind)).ToList();
    }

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

    /// <summary>Which identifier kinds this sub-module scans (e.g. WHOIS: names only; IP Tracking: names and addresses).</summary>
    IReadOnlySet<ScanTargetKind> TargetKinds { get; }

    Task RunAsync(ScanRunContext run, CancellationToken cancellationToken);
}

/// <summary>Severity and the short note shown under the asset. The worst matching rule wins.</summary>
internal sealed record RuleResult(FindingSeverity Severity, string? Note);