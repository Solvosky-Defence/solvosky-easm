using System.Diagnostics;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Domain.Scanning;
using SolvoSky.Easm.Infrastructure.Persistence;
using SolvoSky.Easm.Infrastructure.Scanning;
using SolvoSky.Easm.Infrastructure.Scanning.Dns;
using SolvoSky.Easm.Infrastructure.Scanning.Http;

namespace SolvoSky.Easm.Infrastructure.Modules.VulnIntel.AdminPortal;

/// <summary>
/// VulnIntel › Admin Portal: admin and management pages of each live web site of a verified domain or subdomain that
/// anyone on the internet can reach (database tools, hosting panels, Jenkins, website admin logins …). Per site: one
/// GET of an address that cannot exist (to recognise sites that answer every address alike) and one GET of each known
/// admin address (<see cref="AdminPortals.Paths"/>). A redirect to a panel port of the same site (/cpanel → :2083) is
/// opened once to confirm the real login page; and once per server address the hosting panel ports are asked for
/// (<see cref="AdminPortals.PanelChecks"/>: cPanel 2083, WHM 2087, DirectAdmin 2222, Plesk 8443, Webmin 10000).
/// Read-only: no login is ever tried, no form is sent. Same safe fetch as SurfaceWatch: pinned public addresses, only
/// ports 80/443 and the panel ports, no redirects followed, no cookies, size-capped, paced.
/// One finding per portal (tool and address); a portal not found in two scans of an answering site is resolved.
/// </summary>
internal sealed partial class AdminPortalScanner(
    EasmDbContext db,
    IDnsOverHttps doh,
    FindingWriter findings,
    IOptions<ScanningOptions> options,
    IClock clock,
    ILogger<AdminPortalScanner> logger) : IModuleScanner
{
    private const string FindingType = "admin-portal";
    private const int FetchParallelism = 4;

    /// <summary>Most same-site redirect steps followed from one admin address.</summary>
    private const int MaxFollow = 2;

    /// <summary>Scan step note "sites_not_checked_{count}" (the CPanel shows it in plain words).</summary>
    public const string NotCheckedCode = "sites_not_checked_";

    public string ModuleCode => ScanModules.SurfaceWatch; // shown as Surface Intelligence › Admin Exposure (formerly VulnIntel)

    public string SubModuleCode => ScanModules.AdminPortal;

    /// <summary>Web sites by name (domains and subdomains).</summary>
    public IReadOnlySet<ScanTargetKind> TargetKinds => ScanTarget.Names;

    public async Task RunAsync(ScanRunContext run, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(run);
        var settings = options.Value;
        using var pacer = new Pacer(settings.SafeDnsRate);
        var dns = new DnsVerifier(doh, pacer);
        var keys = AdminPortals.Keys.Select(k => (string?)k).ToList();

        foreach (var target in run.Targets)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var watch = Stopwatch.StartNew();
            var hosts = await HostScope.HostsAsync(db, run, target, webOnly: true, settings.SafeSurfaceWatchMaxHosts, clock.UtcNow, cancellationToken).ConfigureAwait(false);
            var live = await HostScope.ResolveAsync(hosts, dns, cancellationToken).ConfigureAwait(false);

            var missing = new PageResult[live.Count];
            var pages = new Dictionary<string, PageResult>[live.Count];
            var hits = new List<PortalHit>[live.Count];
            var panelAnswers = new Dictionary<string, PageResult>[live.Count];

            // Panel ports are a server's, not a site's: ask once per server address (the first site on it).
            var panelHosts = live
                .Select((h, i) => (Index: i, Server: string.Join(',', h.Addresses.Select(a => a.ToString()).Order(StringComparer.Ordinal))))
                .GroupBy(x => x.Server, StringComparer.Ordinal)
                .Select(g => g.First().Index)
                .ToHashSet();
            using (var probe = new SafeHttpProbe(settings.SafeUserAgent, settings.SafeHttpRate))
            {
                await Parallel.ForEachAsync(
                    Enumerable.Range(0, live.Count),
                    new ParallelOptions { MaxDegreeOfParallelism = FetchParallelism, CancellationToken = cancellationToken },
                    async (i, ct) =>
                    {
                        var host = live[i];
                        missing[i] = await probe.FetchOnceAsync(host.Asset.Value, host.Addresses, AdminPortals.MissingPath, ct).ConfigureAwait(false);
                        var answers = new Dictionary<string, PageResult>(StringComparer.Ordinal);
                        if (missing[i].Status is not null)
                        {
                            // One address at a time per site; the probe paces all requests.
                            foreach (var path in AdminPortals.Paths)
                            {
                                answers[path] = await probe.FetchOnceAsync(host.Asset.Value, host.Addresses, path, ct).ConfigureAwait(false);
                            }
                        }

                        pages[i] = answers;
                        hits[i] = [];
                        panelAnswers[i] = new Dictionary<string, PageResult>(StringComparer.Ordinal);
                        if (missing[i].Status is null)
                        {
                            return;
                        }

                        // Same-site redirects (/admin → /admin/login.php), at most two steps, each target read once.
                        var followed = new Dictionary<string, PageResult>(StringComparer.Ordinal);
                        var reached = new Dictionary<string, PageResult>(StringComparer.Ordinal);
                        foreach (var (path, first) in answers)
                        {
                            var page = first;
                            for (var hop = 0; hop < MaxFollow && AdminPortals.SameHostRedirect(host.Asset.Value, page, missing[i]) is { } next; hop++)
                            {
                                if (!reached.TryGetValue(next, out var known))
                                {
                                    known = await probe.FetchOnceAsync(host.Asset.Value, host.Addresses, next, ct).ConfigureAwait(false);
                                    reached[next] = known;
                                }

                                page = known;
                            }

                            if (!ReferenceEquals(page, first) && page.Status is (>= 200 and < 300) or 401)
                            {
                                followed[path] = page;
                            }
                        }

                        var confirmedPorts = new HashSet<int>();
                        foreach (var hit in AdminPortals.Find(host.Asset.Value, answers, missing[i], followed))
                        {
                            hits[i].Add(await ConfirmAsync(probe, host.Asset.Value, host.Addresses, hit, confirmedPorts, ct).ConfigureAwait(false));
                        }

                        if (!panelHosts.Contains(i))
                        {
                            return;
                        }

                        foreach (var check in AdminPortals.PanelChecks)
                        {
                            // Already confirmed through a redirect of this site: the same login, not a second portal.
                            if (confirmedPorts.Contains(check.Port!.Value))
                            {
                                continue;
                            }

                            var page = await probe.FetchPanelAsync(host.Asset.Value, host.Addresses, check.Port.Value, check.Path, ct).ConfigureAwait(false);
                            panelAnswers[i][check.Key] = page;
                            if (AdminPortals.MatchPanel(check, page) is { } panel)
                            {
                                hits[i].Add(panel);
                            }
                        }
                    }).ConfigureAwait(false);
            }

            await findings.PreloadAsync(ModuleCode, SubModuleCode, FindingType, live.Select(h => h.Asset), _ => keys, cancellationToken).ConfigureAwait(false);
            var opened = 0;
            var resolved = 0;
            var found = 0;
            var notChecked = 0;
            for (var i = 0; i < live.Count; i++)
            {
                var host = live[i];
                if (missing[i].Status is null)
                {
                    // The site did not answer: its earlier results stay.
                    notChecked++;
                    continue;
                }

                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (var hit in hits[i])
                {
                    var outcome = AdminPortalRules.Evaluate(host.Asset.Value, hit);
                    opened += await findings.UpsertAsync(ModuleCode, SubModuleCode, FindingType, host.Asset, outcome.Key, outcome.Title, outcome.Rule, outcome.Evidence, cancellationToken).ConfigureAwait(false);
                    seen.Add(outcome.Key);
                    found++;
                }

                // A portal not found now: resolved after two such scans. An address that did not answer proves nothing.
                foreach (var check in AdminPortals.All.Where(c => !seen.Contains(c.Key) && pages[i].TryGetValue(c.Path, out var page) && page.Status is not null))
                {
                    resolved += await findings.MissingAsync(ModuleCode, SubModuleCode, FindingType, host.Asset, check.Key, cancellationToken).ConfigureAwait(false);
                }

                // A panel port asked for on this site and not a login now (closed, or another page): gone after two scans.
                foreach (var key in panelAnswers[i].Keys.Where(k => !seen.Contains(k)))
                {
                    resolved += await findings.MissingAsync(ModuleCode, SubModuleCode, FindingType, host.Asset, key, cancellationToken).ConfigureAwait(false);
                }
            }

            run.Job.Count(0, opened, resolved);
            HostScope.Step(db, run, SubModuleCode, target.Value, ScanStepStatus.Succeeded, found, watch, notChecked > 0 ? $"{NotCheckedCode}{notChecked}" : null);
            await HostScope.FinishTargetAsync(db, run, cancellationToken).ConfigureAwait(false);
            LogChecked(logger, run.Job.Id, target.Value, live.Count - notChecked, live.Count, found, notChecked);
        }
    }

    /// <summary>
    /// For a redirect to a panel port of the same site (/cpanel → https://site:2083/): opens that login page once and
    /// records whether it is really the tool. Any other hit is returned with its login address only.
    /// </summary>
    private static async Task<PortalHit> ConfirmAsync(SafeHttpProbe probe, string host, IReadOnlyList<System.Net.IPAddress> addresses, PortalHit hit, HashSet<int> confirmedPorts, CancellationToken cancellationToken)
    {
        if (AdminPortals.PanelTarget(host, hit) is not { } target)
        {
            return AdminPortals.RedirectTarget(hit) is { } other ? hit with { LoginUrl = other } : hit;
        }

        var page = await probe.FetchPanelAsync(host, addresses, target.Port, target.PathAndQuery, cancellationToken).ConfigureAwait(false);
        if (page.Status is null)
        {
            return hit with { LoginUrl = target.Url, Panel = PanelState.NoAnswer, PanelPage = page };
        }

        // The login page may itself redirect once more on the same port (":2083/" → ":2083/login/"): that is still the panel.
        var confirmed = AdminPortals.IsPanelLogin(hit.Check, page)
            || (page.Status is >= 300 and < 400 && page.Url is { } at && at.Port == target.Port && hit.Check.Marker is { } marker
                && page.Headers.TryGetValue("location", out var next) && marker.IsMatch(next));
        if (!confirmed)
        {
            return hit with { LoginUrl = target.Url, Panel = PanelState.NotTheTool, PanelPage = page };
        }

        confirmedPorts.Add(target.Port);
        return hit with { LoginUrl = page.Url ?? target.Url, Panel = PanelState.Confirmed, PanelPage = page };
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Scan {ScanId}: Admin Portal {Domain} – {Sites} of {Hosts} live sites checked, {Portals} portals found, {NotChecked} not checked")]
    private static partial void LogChecked(ILogger logger, Guid scanId, string domain, int sites, int hosts, int portals, int notChecked);
}