using System.Diagnostics;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Domain.Scanning;
using SolvoSky.Easm.Infrastructure.Persistence;
using SolvoSky.Easm.Infrastructure.Scanning;
using SolvoSky.Easm.Infrastructure.Scanning.Dns;

namespace SolvoSky.Easm.Infrastructure.Modules.SurfaceWatch.CertPulse;

/// <summary>
/// SurfaceWatch › CertPulse: the TLS certificate of each live web site of a verified domain or subdomain. One TLS
/// handshake per site on port 443 (see <see cref="TlsInspector"/>: pinned public addresses, SNI, no data sent, no
/// URLs from the certificate fetched), paced like every other probe. One finding per HTTPS site. A site where
/// nothing listens on 443 any more resolves on its own; a site that cannot be resolved now keeps its last result.
/// </summary>
internal sealed partial class CertPulseScanner(
    EasmDbContext db,
    IDnsOverHttps doh,
    FindingWriter findings,
    AssetObservationWriter observations,
    IOptions<ScanningOptions> options,
    IClock clock,
    ILogger<CertPulseScanner> logger) : IModuleScanner
{
    private const string FindingType = "certificate";
    private const int HandshakeParallelism = 8;

    /// <summary>Scan step note "sites_not_checked_{count}" (the CPanel shows it in plain words).</summary>
    public const string NotCheckedCode = "sites_not_checked_";

    public string ModuleCode => ScanModules.SurfaceWatch;

    public string SubModuleCode => ScanModules.CertPulse;

    /// <summary>Web sites by name (domains and subdomains): a certificate is issued for a name.</summary>
    public IReadOnlySet<ScanTargetKind> TargetKinds => ScanTarget.Names;

    public async Task RunAsync(ScanRunContext run, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(run);
        var settings = options.Value;
        using var dnsPacer = new Pacer(settings.SafeDnsRate);
        using var tlsPacer = new Pacer(settings.SafeHttpRate);
        var dns = new DnsVerifier(doh, dnsPacer);

        foreach (var target in run.Targets)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var watch = Stopwatch.StartNew();
            var hosts = await HostScope.HostsAsync(db, run, target, webOnly: true, settings.SafeSurfaceWatchMaxHosts, clock.UtcNow, cancellationToken).ConfigureAwait(false);
            var live = await HostScope.ResolveAsync(hosts, dns, cancellationToken).ConfigureAwait(false);

            var results = new TlsProbe[live.Count];
            await Parallel.ForEachAsync(
                Enumerable.Range(0, live.Count),
                new ParallelOptions { MaxDegreeOfParallelism = HandshakeParallelism, CancellationToken = cancellationToken },
                async (i, ct) =>
                {
                    await tlsPacer.WaitAsync(ct).ConfigureAwait(false);
                    results[i] = await TlsInspector.InspectAsync(live[i].Asset.Value, live[i].Addresses, ct).ConfigureAwait(false);
                }).ConfigureAwait(false);

            await findings.PreloadAsync(ModuleCode, SubModuleCode, FindingType, live.Select(h => h.Asset), cancellationToken).ConfigureAwait(false);
            var now = clock.UtcNow;
            var opened = 0;
            var resolved = 0;
            var checkedSites = 0;
            var notChecked = 0;
            for (var i = 0; i < live.Count; i++)
            {
                var asset = live[i].Asset;
                if (results[i].Observation is not { } tls)
                {
                    if (results[i].Closed)
                    {
                        // Port 443 refused: the site has no HTTPS now; an earlier finding resolves after two such scans.
                        resolved += await findings.MissingAsync(ModuleCode, SubModuleCode, FindingType, asset, cancellationToken).ConfigureAwait(false);
                    }
                    else
                    {
                        // No answer in time or unreachable: never a reason to close a finding – keep the last result.
                        notChecked++;
                    }

                    continue;
                }

                checkedSites++;
                var outcome = CertRules.Evaluate(asset.Value, tls, now);
                opened += await findings.UpsertAsync(ModuleCode, SubModuleCode, FindingType, asset, key: null, asset.Value, outcome.Rule, outcome.Evidence, cancellationToken).ConfigureAwait(false);
                await HostScope.RecordAsync(db, observations, asset, SubModuleCode, new { tls.Thumbprint, tls.Issuer, expires = tls.NotAfter, outcome.Rule.Severity }, cancellationToken).ConfigureAwait(false);
            }

            run.Job.Count(0, opened, resolved);
            HostScope.Step(db, run, SubModuleCode, target.Value, ScanStepStatus.Succeeded, checkedSites, watch, notChecked > 0 ? $"{NotCheckedCode}{notChecked}" : null);
            await HostScope.FinishTargetAsync(db, run, cancellationToken).ConfigureAwait(false);
            LogChecked(logger, run.Job.Id, target.Value, checkedSites, live.Count);
            if (notChecked > 0)
            {
                LogNotChecked(logger, run.Job.Id, target.Value, notChecked);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Scan {ScanId}: CertPulse {Domain} – {Sites} HTTPS sites of {Hosts} live hosts")]
    private static partial void LogChecked(ILogger logger, Guid scanId, string domain, int sites, int hosts);

    [LoggerMessage(Level = LogLevel.Information, Message = "Scan {ScanId}: CertPulse {Domain} – {Count} sites did not answer on port 443 in time; earlier results kept")]
    private static partial void LogNotChecked(ILogger logger, Guid scanId, string domain, int count);
}