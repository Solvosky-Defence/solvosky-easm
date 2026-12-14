using System.Diagnostics;
using System.Net;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Application.Common.Validation;
using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Domain.Scanning;
using SolvoSky.Easm.Infrastructure.Persistence;
using SolvoSky.Easm.Infrastructure.Scanning;
using SolvoSky.Easm.Infrastructure.Scanning.Dns;

namespace SolvoSky.Easm.Infrastructure.Modules.RepuTrac.IpReputation;

/// <summary>
/// RepuTrac › IP Reputation: whether the organisation's public IP addresses are known as sources of spam, attacks or
/// malware. Addresses: the live hosts AssetScope found for each verified domain or subdomain (resolved again on both
/// resolvers) and verified IP identifiers. CDN / WAF edge addresses are skipped – they are shared by many sites and
/// say nothing about the organisation. Per address: the AbuseIPDB score (when a key is set, cached 24 h), DNS
/// blocklists (<see cref="Blocklists"/>, asked side by side, each tested once per scan with its test entries) and the
/// abuse.ch Feodo Tracker botnet list. Only the public address is ever sent. One finding per address; an address where
/// no source could be checked keeps its last result.
/// </summary>
internal sealed partial class IpReputationScanner(
    EasmDbContext db,
    IDnsOverHttps doh,
    FindingWriter findings,
    AssetObservationWriter observations,
    AbuseIpDbClient abuseIpDb,
    FeodoTrackerList feodo,
    IOptions<ScanningOptions> options,
    IClock clock,
    ILogger<IpReputationScanner> logger) : IModuleScanner
{
    private const string FindingType = "ip-reputation";

    /// <summary>AbuseIPDB lookups per second (well inside its limits).</summary>
    private const int AbuseLookupsPerSecond = 2;

    /// <summary>A list that gives no usable answer this many times in a row is skipped for the rest of the scan.</summary>
    private const int MaxFailuresInARow = 3;

    public const string NotCheckedCode = "addresses_not_checked_";
    public const string EdgeSkippedCode = "cdn_addresses_skipped_";
    public const string AbuseLimitCode = "abuseipdb_limit";
    public const string AbuseOffCode = "abuseipdb_off";
    public const string SpamhausOffCode = "spamhaus_off";
    public const string ListsDownCode = "blocklists_unavailable_";

    public string ModuleCode => ScanModules.RepuTrac;

    public string SubModuleCode => ScanModules.IpReputation;

    /// <summary>Addresses of domains and subdomains, and IP address identifiers.</summary>
    public IReadOnlySet<ScanTargetKind> TargetKinds => ScanTarget.NamesAndAddresses;

    private sealed record Candidate(IPAddress Address, bool Edge, SortedSet<string> Hosts);

    public async Task RunAsync(ScanRunContext run, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(run);
        var settings = options.Value;
        using var dnsPacer = new Pacer(settings.SafeDnsRate);
        using var abusePacer = new Pacer(AbuseLookupsPerSecond);
        var dns = new DnsVerifier(doh, dnsPacer);

        // Lists that pass their tests now; a list that does not is skipped for the whole scan.
        var lists = Blocklists.For(settings.SpamhausDqsKey);
        var tests = await Task.WhenAll(lists.Select(l => IsWorkingAsync(l, dnsPacer, cancellationToken))).ConfigureAwait(false);
        var working = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < lists.Count; i++)
        {
            if (tests[i])
            {
                working.Add(lists[i].Name);
            }
            else
            {
                LogListDown(logger, run.Job.Id, lists[i].Name);
            }
        }

        var failures = new Dictionary<string, int>(StringComparer.Ordinal);

        var botnets = await feodo.GetAsync(clock.UtcNow, cancellationToken).ConfigureAwait(false);
        var abuseLimited = false;
        var checkedThisRun = new HashSet<string>(StringComparer.Ordinal);

        foreach (var target in run.Targets)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var watch = Stopwatch.StartNew();
            var candidates = await CandidatesAsync(run, target, dns, settings, cancellationToken).ConfigureAwait(false);
            var skippedEdge = candidates.Count(c => c.Value.Edge);
            var pending = candidates.Where(c => !c.Value.Edge && !checkedThisRun.Contains(c.Key)).ToList();
            var toCheck = pending.Take(settings.SafeReputationMaxAddresses).ToList();
            foreach (var (ip, _) in toCheck)
            {
                checkedThisRun.Add(ip);
            }

            if (pending.Count > toCheck.Count)
            {
                run.MarkPartial("address_limit");
            }

            var ips = toCheck.Select(c => c.Key).ToList();
            var countries = await db.IpLocations.AsNoTracking()
                .Where(l => ips.Contains(l.Ip) && l.Country != null)
                .Select(l => new { l.Ip, l.Country })
                .ToDictionaryAsync(l => l.Ip, l => l.Country, StringComparer.Ordinal, cancellationToken)
                .ConfigureAwait(false);

            var opened = 0;
            var checkedAddresses = 0;
            var notChecked = 0;
            var listed = 0;
            foreach (var (ip, candidate) in toCheck)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var address = candidate.Address;

                var abuse = AbuseLookup.NotConfigured;
                if (abuseIpDb.Configured && !abuseLimited)
                {
                    await abusePacer.WaitAsync(cancellationToken).ConfigureAwait(false);
                    abuse = await abuseIpDb.LookupAsync(address, cancellationToken).ConfigureAwait(false);
                    abuseLimited = abuse.Status == AbuseLookupStatus.Limited;
                }
                else if (abuseLimited)
                {
                    abuse = AbuseLookup.Limited;
                }

                var asked = lists.Select(l => working.Contains(l.Name) ? Blocklists.QueryName(address, l.Zone) : null).ToList();
                var checks = await Task.WhenAll(lists.Select((l, i) => CheckAsync(l, asked[i], dnsPacer, cancellationToken))).ConfigureAwait(false);
                for (var i = 0; i < checks.Length; i++)
                {
                    if (asked[i] is null)
                    {
                        continue;
                    }

                    var list = lists[i].Name;
                    failures[list] = checks[i].Result.Answer == ZoneAnswer.Unavailable && !lists[i].OnlyListingsCount ? failures.GetValueOrDefault(list) + 1 : 0;
                    if (failures[list] >= MaxFailuresInARow && working.Remove(list))
                    {
                        LogListDown(logger, run.Job.Id, list);
                    }
                }

                var facts = new IpReputationFacts(address, abuse, checks, botnets?.Contains(ip), countries.GetValueOrDefault(ip), target.Value, [.. candidate.Hosts.OrderBy(h => h.Length)]);
                if (IpReputationRules.Evaluate(facts) is not { } outcome)
                {
                    notChecked++;
                    continue;
                }

                checkedAddresses++;
                if (outcome.Reputation == IpReputationRules.Listed)
                {
                    listed++;
                }

                var asset = await AddressAssets.GetOrAddAsync(db, run.Job.OrganizationId, ip, target.IdentifierId, clock.UtcNow, cancellationToken).ConfigureAwait(false);
                opened += await findings.UpsertAsync(ModuleCode, SubModuleCode, FindingType, asset, key: null, ip, outcome.Rule, outcome.Evidence, cancellationToken).ConfigureAwait(false);
                await HostScope.RecordAsync(db, observations, asset, SubModuleCode, new { outcome.Score, outcome.Reputation }, cancellationToken).ConfigureAwait(false);
            }

            run.Job.Count(0, opened, 0);
            var notes = new List<string>();
            if (notChecked > 0)
            {
                notes.Add($"{NotCheckedCode}{notChecked}");
            }

            if (skippedEdge > 0)
            {
                notes.Add($"{EdgeSkippedCode}{skippedEdge}");
            }

            if (!abuseIpDb.Configured)
            {
                notes.Add(AbuseOffCode);
            }
            else if (abuseLimited)
            {
                notes.Add(AbuseLimitCode);
            }

            if (!lists.Any(l => l.Spamhaus))
            {
                notes.Add(SpamhausOffCode);
            }

            if (lists.Count(l => !l.OnlyListingsCount && !working.Contains(l.Name)) + (botnets is null ? 1 : 0) is > 0 and var down)
            {
                notes.Add($"{ListsDownCode}{down}");
            }

            HostScope.Step(db, run, SubModuleCode, target.Value, ScanStepStatus.Succeeded, checkedAddresses, watch, notes.Count > 0 ? string.Join(';', notes) : null);
            await HostScope.FinishTargetAsync(db, run, cancellationToken).ConfigureAwait(false);
            LogChecked(logger, run.Job.Id, target.Value, checkedAddresses, listed, skippedEdge, notChecked);
        }
    }

    /// <summary>
    /// Public addresses of the target: an IP identifier itself, or the addresses of the live hosts of a domain. Edge =
    /// a CDN / WAF server (by CNAME, Cloudflare's address ranges or the network owner from earlier location lookups).
    /// </summary>
    private async Task<Dictionary<string, Candidate>> CandidatesAsync(ScanRunContext run, ScanTarget target, DnsVerifier dns, ScanningOptions settings, CancellationToken cancellationToken)
    {
        var map = new Dictionary<string, Candidate>(StringComparer.Ordinal);
        if (target.IsAddress)
        {
            if (IpRanges.IsPublic(target.Address))
            {
                map[target.Address.ToString()] = new Candidate(target.Address, Edge: false, []); // verified by the customer: always checked
            }

            return map;
        }

        // Every live host the Subdomain Mapper found and every public address on it (up to the safety limit).
        var hosts = await HostScope.HostsAsync(db, run, target, webOnly: false, settings.SafeAddressScanMaxHosts, clock.UtcNow, cancellationToken, allAddresses: true).ConfigureAwait(false);
        if (hosts.Count >= settings.SafeAddressScanMaxHosts)
        {
            run.MarkPartial("address_limit");
        }

        foreach (var host in await HostScope.ResolveAsync(hosts, dns, cancellationToken, keepKnown: true).ConfigureAwait(false))
        {
            var behindEdge = host.CnameChain.Any(EdgeNetworks.IsEdgeCname);
            foreach (var address in host.Addresses.Where(IpRanges.IsPublic))
            {
                var ip = address.ToString();
                var edge = behindEdge || EdgeNetworks.IsEdgeAddress(address);
                var candidate = map.TryGetValue(ip, out var known) ? known with { Edge = known.Edge || edge } : new Candidate(address, edge, new SortedSet<string>(StringComparer.Ordinal));
                candidate.Hosts.Add(host.Asset.Value);
                map[ip] = candidate;
            }
        }

        if (map.Count > 0)
        {
            var ips = map.Keys.ToList();
            var edgeNetworks = await db.IpLocations.AsNoTracking()
                .Where(l => ips.Contains(l.Ip) && l.Network != null)
                .Select(l => new { l.Ip, l.Network })
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
            foreach (var row in edgeNetworks.Where(n => EdgeNetworks.IsEdgeNetwork(n.Network)))
            {
                map[row.Ip] = map[row.Ip] with { Edge = true };
            }
        }

        return map;
    }

    private async Task<bool> IsWorkingAsync(DnsBlocklist list, Pacer pacer, CancellationToken cancellationToken)
    {
        var test = list.HasTestEntry
            ? await QueryAsync(Blocklists.TestName(list.Zone), DnsRecordType.A, pacer, cancellationToken).ConfigureAwait(false)
            : await QueryAsync(list.Zone, DnsRecordType.NS, pacer, cancellationToken).ConfigureAwait(false);
        var control = await QueryAsync(Blocklists.ControlName(list.Zone), DnsRecordType.A, pacer, cancellationToken).ConfigureAwait(false);
        return Blocklists.IsWorking(list, test, control);
    }

    /// <param name="name">The name to ask; null when the list is skipped or has no data for this kind of address.</param>
    private async Task<ListCheck> CheckAsync(DnsBlocklist list, string? name, Pacer pacer, CancellationToken cancellationToken) =>
        new(list, name is null
            ? BlocklistResult.Unavailable
            : Blocklists.Interpret(list, await QueryAsync(name, DnsRecordType.A, pacer, cancellationToken).ConfigureAwait(false)));

    /// <summary>One blocklist question: Google's resolver, Cloudflare's when Google gives no usable answer.</summary>
    private async Task<DnsResponse> QueryAsync(string name, DnsRecordType type, Pacer pacer, CancellationToken cancellationToken)
    {
        await pacer.WaitAsync(cancellationToken).ConfigureAwait(false);
        var first = await doh.QueryAsync(DohProvider.Google, name, type, cancellationToken).ConfigureAwait(false);
        return first.Outcome != DnsOutcome.Error
            ? first
            : await doh.QueryAsync(DohProvider.Cloudflare, name, type, cancellationToken).ConfigureAwait(false);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Scan {ScanId}: IP Reputation {Domain} – {Addresses} addresses checked, {Listed} listed, {Edge} CDN addresses skipped, {NotChecked} not checked")]
    private static partial void LogChecked(ILogger logger, Guid scanId, string domain, int addresses, int listed, int edge, int notChecked);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Scan {ScanId}: blocklist {List} failed its test or stopped answering; skipped this scan")]
    private static partial void LogListDown(ILogger logger, Guid scanId, string list);
}