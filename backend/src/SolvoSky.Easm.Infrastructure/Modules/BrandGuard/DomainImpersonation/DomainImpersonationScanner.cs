using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Npgsql;

using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Application.Common.Validation;
using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Domain.Scanning;
using SolvoSky.Easm.Infrastructure.Modules.AssetScope.WhoisWatchGuard.Lookup;
using SolvoSky.Easm.Infrastructure.Modules.RepuTrac.DomainReputation;
using SolvoSky.Easm.Infrastructure.Persistence;
using SolvoSky.Easm.Infrastructure.Scanning;
using SolvoSky.Easm.Infrastructure.Scanning.Dns;
using SolvoSky.Easm.Infrastructure.Scanning.Geo;
using SolvoSky.Easm.Infrastructure.Scanning.Http;

namespace SolvoSky.Easm.Infrastructure.Modules.BrandGuard.DomainImpersonation;

/// <summary>
/// Brand Defense › Domain Impersonation: registered look-alikes of each verified domain, from real internet data.
/// <list type="number">
/// <item>Look-alike names are generated (typos, look-alike letters, other TLDs, brand + word …, see <see cref="LookalikeGenerator"/>).</item>
/// <item>Names the outside world has really seen are added (see <see cref="BrandMatch"/>): Certificate Transparency logs on
/// crt.sh (names starting with the brand, <see cref="CertificateLogSearch"/>) and the WhoisDS newly registered domains
/// lists (<see cref="NewDomainFeed"/>), asked while the generated names are checked in DNS.</item>
/// <item>Each is asked once in DNS (Google DNS over HTTPS, name servers): NXDOMAIN = not registered. Top-level domains that answer
/// for every name (wildcards) are detected with a random name and skipped.</item>
/// <item>The registered ones, most similar first and up to <see cref="ScanningOptions.LookalikeDeepChecksPerDomain"/>, are
/// confirmed by both resolvers (addresses, name servers, MX), looked up at their registry (RDAP: registrar, dates, status)
/// and their home page is read once through the scanner's safe HTTP client (public addresses only, GET, nothing submitted).</item>
/// <item>The phishunt.io phishing list (downloaded, nothing sent) and the cached IP locations are added.</item>
/// </list>
/// One finding per look-alike (key = the look-alike, asset = the customer's identifier). A look-alike that DNS no longer
/// knows (NXDOMAIN at both resolvers) is resolved automatically like other findings.
/// </summary>
internal sealed partial class DomainImpersonationScanner(
    EasmDbContext db,
    IDnsOverHttps doh,
    IWhoisLookup whois,
    PhishingDomainList phishingList,
    CertificateLogSearch certificateLogs,
    NewDomainFeed newDomains,
    IIpGeolocator geolocator,
    FindingWriter findings,
    IOptions<ScanningOptions> options,
    IClock clock,
    ILogger<DomainImpersonationScanner> logger) : IModuleScanner
{
    private const string FindingType = "domain-impersonation";
    private const int SweepParallelism = 16;
    private const int DeepParallelism = 6;

    /// <summary>Addresses located per scan (free services, paced); the rest wait for the next scan or the hourly refresh.</summary>
    private const int MaxGeoLookups = 100;

    public const string SameDomainCode = "same_registered_domain";
    public const string NotRegistrableCode = "not_registrable";
    public const string MoreRegisteredCode = "more_registered_";
    public const string UnknownCode = "dns_unanswered_";
    public const string WildcardCode = "wildcard_tlds_";
    public const string PhishingDownCode = "phishing_list_unavailable";
    public const string CertificateFoundCode = "ct_found_";
    public const string NewDomainsFoundCode = "new_domains_found_";

    public string ModuleCode => ScanModules.BrandGuard;

    public string SubModuleCode => ScanModules.DomainImpersonation;

    public IReadOnlySet<ScanTargetKind> TargetKinds => ScanTarget.Names;

    private enum Sweep
    {
        Registered,
        NotRegistered,
        Unknown,
    }

    public async Task RunAsync(ScanRunContext run, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(run);
        var settings = options.Value;
        using var pacer = new Pacer(settings.SafeDnsRate);
        var dns = new DnsVerifier(doh, pacer);
        var phishing = await phishingList.GetAsync(clock.UtcNow, cancellationToken).ConfigureAwait(false);
        var done = new HashSet<string>(StringComparer.Ordinal);

        foreach (var target in run.Targets)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var watch = Stopwatch.StartNew();
            var original = DomainSuffixes.Registrable(target.Domain);
            if (original is null || !done.Add(original.Name))
            {
                // Two identifiers under one registered domain share its look-alikes (found with the first one).
                HostScope.Step(db, run, SubModuleCode, target.Domain, ScanStepStatus.Succeeded, 0, watch, original is null ? NotRegistrableCode : SameDomainCode);
                await HostScope.FinishTargetAsync(db, run, cancellationToken).ConfigureAwait(false);
                continue;
            }

            var now = clock.UtcNow;

            // The asset is only looked up here; it is created just before the results are written (see AssetAsync).
            var existing = await FindAssetAsync(target, cancellationToken).ConfigureAwait(false);

            // Look-alikes found before are checked again every scan, even if the generator would not make them now.
            var known = existing is null
                ? []
                : await db.Findings.AsNoTracking()
                    .Where(f => f.AssetId == existing.Id && f.SubModuleCode == SubModuleCode && f.Key != string.Empty)
                    .Select(f => f.Key)
                    .ToListAsync(cancellationToken)
                    .ConfigureAwait(false);
            var candidates = LookalikeGenerator.Generate(original, settings.SafeLookalikeCandidates).ToList();
            var generated = candidates.Select(c => c.Domain).ToHashSet(StringComparer.Ordinal);
            candidates.AddRange(known.Where(k => !generated.Contains(k) && LookalikeGenerator.IsValidName(k))
                .Select(k => new LookalikeCandidate(k, LookalikeGenerator.ToUnicode(k), LookalikeGenerator.Previous)));

            // Names the outside world has actually seen (certificates on crt.sh, the newly registered domains lists): asked
            // while the generated names are checked in DNS (crt.sh can take minutes), then checked themselves. They are real
            // names, so a wildcard TLD does not drop them.
            var notes = new List<string>();
            var ownDomains = run.Targets.Select(t => DomainSuffixes.Registrable(t.Domain)).Where(p => p is not null).Select(p => p!).ToList();
            var observedTask = ObservedAsync(original, ownDomains, settings, now, notes, cancellationToken);

            var wildcards = await WildcardSuffixesAsync(candidates, pacer, cancellationToken).ConfigureAwait(false);
            candidates = candidates.Where(c => !wildcards.Contains(SuffixOf(c.Domain))).ToList();
            var sweep = new Dictionary<string, Sweep>(await SweepAsync(candidates, pacer, cancellationToken).ConfigureAwait(false), StringComparer.Ordinal);

            candidates = Merge(candidates, await observedTask.ConfigureAwait(false));
            var seen = candidates.Where(c => !sweep.ContainsKey(c.Domain)).ToList();
            foreach (var (name, answer) in await SweepAsync(seen, pacer, cancellationToken).ConfigureAwait(false))
            {
                sweep[name] = answer;
            }

            // Most similar first; a name a source has really seen gets a small head start over a guessed one.
            var registered = candidates
                .Where(c => sweep[c.Domain] == Sweep.Registered)
                .Select(c => (Candidate: c, Score: LookalikeSimilarity.Score(original, c.Domain)))
                .OrderByDescending(c => c.Score + (c.Candidate.FoundIn is { Count: > 0 } ? 5 : 0))
                .ThenBy(c => c.Candidate.Domain, StringComparer.Ordinal)
                .ToList();
            var deep = registered.Take(settings.SafeLookalikeDeepChecks).ToList();
            var ownAddresses = await OwnAddressesAsync(original, target.Domain, dns, cancellationToken).ConfigureAwait(false);
            var facts = await CheckAsync(deep, original, target.Domain, dns, phishing, settings, now, cancellationToken).ConfigureAwait(false);

            var asset = existing ?? await AssetAsync(run, target, original, now, cancellationToken).ConfigureAwait(false);
            var countries = await CountriesAsync([.. facts.Select(f => f.Addresses.FirstOrDefault()).OfType<string>()], settings, cancellationToken).ConfigureAwait(false);
            var opened = 0;
            foreach (var fact in facts)
            {
                var located = fact with
                {
                    Country = fact.Addresses.FirstOrDefault() is { } firstIp ? countries.GetValueOrDefault(firstIp) : null,
                    CustomerAddresses = ownAddresses,
                };
                var outcome = ImpersonationRules.Evaluate(located);
                opened += await findings.UpsertAsync(ModuleCode, SubModuleCode, FindingType, asset, fact.Candidate.Domain, fact.Candidate.Domain, outcome.Rule, outcome.Evidence, cancellationToken).ConfigureAwait(false);
            }

            // Look-alikes known before that DNS no longer knows: confirmed at both resolvers before they are closed.
            var resolved = 0;
            foreach (var key in known.Where(k => sweep.TryGetValue(k, out var answer) && answer == Sweep.NotRegistered))
            {
                if ((await dns.ResolveAsync(key, cancellationToken).ConfigureAwait(false)).Kind == ResolutionKind.NotFound)
                {
                    resolved += await findings.MissingAsync(ModuleCode, SubModuleCode, FindingType, asset, key, cancellationToken).ConfigureAwait(false);
                }
            }

            if (registered.Count > deep.Count)
            {
                notes.Add($"{MoreRegisteredCode}{registered.Count - deep.Count}");
            }

            if (sweep.Count(s => s.Value == Sweep.Unknown) is > 0 and var unknown)
            {
                notes.Add($"{UnknownCode}{unknown}");
            }

            if (wildcards.Count > 0)
            {
                notes.Add($"{WildcardCode}{string.Join('+', wildcards.Order(StringComparer.Ordinal))}");
            }

            if (phishing is null)
            {
                notes.Add(PhishingDownCode);
            }

            run.Job.Count(0, opened, resolved);
            HostScope.Step(db, run, SubModuleCode, original.Name, ScanStepStatus.Succeeded, facts.Count, watch, notes.Count > 0 ? string.Join(';', notes) : null);
            await HostScope.FinishTargetAsync(db, run, cancellationToken).ConfigureAwait(false);
            LogChecked(logger, run.Job.Id, original.Name, candidates.Count, registered.Count, facts.Count);
        }
    }

    /// <summary>
    /// Look-alike names seen by the outside sources (name → where), without the organisation's own verified domains.
    /// A source that could not be read is noted in the scan step; it is never taken as "nothing found".
    /// </summary>
    private async Task<IReadOnlyDictionary<string, List<string>>> ObservedAsync(
        DomainParts original,
        IReadOnlyList<DomainParts> ownDomains,
        ScanningOptions settings,
        DateTimeOffset now,
        List<string> notes,
        CancellationToken cancellationToken)
    {
        var sources = new List<(SourceNames Names, string FoundCode)>();
        if (settings.LookalikeCertificateLogs)
        {
            sources.Add((await certificateLogs.SearchAsync(original, cancellationToken).ConfigureAwait(false), CertificateFoundCode));
        }

        if (settings.SafeLookalikeNewDomainDays > 0)
        {
            sources.Add((await newDomains.FindAsync(original, now, settings.SafeLookalikeNewDomainDays, cancellationToken).ConfigureAwait(false), NewDomainsFoundCode));
        }

        var observed = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var (names, foundCode) in sources)
        {
            if (names.Note is { } note)
            {
                notes.Add(note);
            }

            var kept = 0;
            foreach (var (name, where) in names.Names)
            {
                if (ownDomains.Any(own => BrandMatch.IsOwn(own, name)) || !LookalikeGenerator.IsValidName(name))
                {
                    continue;
                }

                kept++;
                if (!observed.TryGetValue(name, out var list))
                {
                    observed[name] = list = [];
                }

                list.Add(where);
            }

            if (kept > 0)
            {
                notes.Add($"{foundCode}{kept}");
            }
        }

        return observed;
    }

    /// <summary>
    /// Generated names a source has also seen keep their technique and get the source; names only a source knows are
    /// added (technique: where they were seen first).
    /// </summary>
    internal static List<LookalikeCandidate> Merge(IReadOnlyList<LookalikeCandidate> candidates, IReadOnlyDictionary<string, List<string>> observed)
    {
        var merged = candidates
            .Select(c => observed.TryGetValue(c.Domain, out var where) ? c with { FoundIn = where } : c)
            .ToList();
        var present = merged.Select(c => c.Domain).ToHashSet(StringComparer.Ordinal);
        foreach (var (name, where) in observed.Where(o => !present.Contains(o.Key)).OrderBy(o => o.Key, StringComparer.Ordinal))
        {
            var technique = where[0].StartsWith("Certificate", StringComparison.Ordinal) ? LookalikeGenerator.CertificateLog : LookalikeGenerator.NewRegistration;
            merged.Add(new LookalikeCandidate(name, LookalikeGenerator.ToUnicode(name), technique, where));
        }

        return merged;
    }

    /// <summary>The customer's asset the look-alikes are filed under (the verified identifier itself), if it exists yet.</summary>
    private async Task<Asset?> FindAssetAsync(ScanTarget target, CancellationToken cancellationToken)
    {
        var kind = target.Kind == ScanTargetKind.Subdomain ? AssetKind.Subdomain : AssetKind.Domain;
        return db.Assets.Local.FirstOrDefault(a => a.Kind == kind && a.Value == target.Domain)
            ?? await db.Assets.SingleOrDefaultAsync(a => a.Kind == kind && a.Value == target.Domain, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Creates the identifier's asset and saves it at once. Other modules of the same organisation (Asset Radar, Email
    /// Security …) scan at the same time and may create it while this scan works for minutes: when one of them got there
    /// first (unique index), theirs is used.
    /// </summary>
    private async Task<Asset> AssetAsync(ScanRunContext run, ScanTarget target, DomainParts original, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (await FindAssetAsync(target, cancellationToken).ConfigureAwait(false) is { } existing)
        {
            return existing;
        }

        var kind = target.Kind == ScanTargetKind.Subdomain ? AssetKind.Subdomain : AssetKind.Domain;
        var asset = Asset.Discover(run.Job.OrganizationId, kind, target.Domain, original.Name, target.IdentifierId, baseline: true, now);
        db.Assets.Add(asset);
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return asset;
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            db.Entry(asset).State = EntityState.Detached;
            return await FindAssetAsync(target, cancellationToken).ConfigureAwait(false)
                ?? throw new InvalidOperationException($"Asset {target.Domain} exists but cannot be read", e);
        }
    }

    /// <summary>Addresses of the customer's own site (the identifier, its registered domain and their www), confirmed by both resolvers.</summary>
    private static async Task<IReadOnlyList<string>> OwnAddressesAsync(DomainParts original, string customerHost, DnsVerifier dns, CancellationToken cancellationToken)
    {
        var addresses = new HashSet<string>(StringComparer.Ordinal);
        foreach (var host in new[] { customerHost, $"www.{customerHost}", original.Name, $"www.{original.Name}" }.Distinct(StringComparer.Ordinal))
        {
            var resolution = await dns.ResolveAsync(host, cancellationToken).ConfigureAwait(false);
            if (resolution.Kind == ResolutionKind.Resolved)
            {
                addresses.UnionWith(resolution.Addresses.Select(a => a.ToString()));
            }
        }

        return [.. addresses];
    }

    /// <summary>Top-level domains (of the candidates) that answer for a random name: every name there would look registered.</summary>
    private async Task<HashSet<string>> WildcardSuffixesAsync(IEnumerable<LookalikeCandidate> candidates, Pacer pacer, CancellationToken cancellationToken)
    {
        var wildcards = new HashSet<string>(StringComparer.Ordinal);
        foreach (var suffix in candidates.Select(c => SuffixOf(c.Domain)).Distinct(StringComparer.Ordinal))
        {
            var probe = $"zq{RandomNumberGenerator.GetHexString(14, lowercase: true)}.{suffix}";
            if (await AskAsync(probe, pacer, cancellationToken).ConfigureAwait(false) == Sweep.Registered)
            {
                wildcards.Add(suffix);
            }
        }

        return wildcards;
    }

    /// <summary>One DNS question per candidate (name servers; addresses when there are none), side by side, paced.</summary>
    private async Task<IReadOnlyDictionary<string, Sweep>> SweepAsync(IReadOnlyList<LookalikeCandidate> candidates, Pacer pacer, CancellationToken cancellationToken)
    {
        var answers = new ConcurrentDictionary<string, Sweep>(StringComparer.Ordinal);
        await Parallel.ForEachAsync(
            candidates,
            new ParallelOptions { MaxDegreeOfParallelism = SweepParallelism, CancellationToken = cancellationToken },
            async (candidate, ct) => answers[candidate.Domain] = await AskAsync(candidate.Domain, pacer, ct).ConfigureAwait(false)).ConfigureAwait(false);
        return answers;
    }

    private async Task<Sweep> AskAsync(string name, Pacer pacer, CancellationToken cancellationToken)
    {
        foreach (var provider in new[] { DohProvider.Google, DohProvider.Cloudflare })
        {
            await pacer.WaitAsync(cancellationToken).ConfigureAwait(false);
            var ns = await doh.QueryAsync(provider, name, DnsRecordType.NS, cancellationToken).ConfigureAwait(false);
            switch (ns.Outcome)
            {
                case DnsOutcome.NxDomain:
                    return Sweep.NotRegistered;
                case DnsOutcome.NoError when ns.Answers.Any(a => a.Type == DnsRecordType.NS && a.Name == name):
                    return Sweep.Registered;
                case DnsOutcome.NoError:
                    // The name exists without its own name servers (inside a zone): registered only if it has an address.
                    await pacer.WaitAsync(cancellationToken).ConfigureAwait(false);
                    var a = await doh.QueryAsync(provider, name, DnsRecordType.A, cancellationToken).ConfigureAwait(false);
                    if (a.Outcome != DnsOutcome.Error)
                    {
                        return a.Answers.Any(x => x.Type == DnsRecordType.A) ? Sweep.Registered : Sweep.NotRegistered;
                    }

                    break;
            }
        }

        return Sweep.Unknown;
    }

    /// <summary>The full check of the registered look-alikes, a few side by side (the registry is still asked one call per second).</summary>
    private async Task<IReadOnlyList<LookalikeFacts>> CheckAsync(
        IReadOnlyList<(LookalikeCandidate Candidate, int Score)> deep,
        DomainParts original,
        string customerHost,
        DnsVerifier dns,
        IReadOnlySet<string>? phishing,
        ScanningOptions settings,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var results = new LookalikeFacts?[deep.Count];
        using var probe = new SafeHttpProbe(settings.SafeUserAgent, settings.SafeHttpRate);
        await Parallel.ForEachAsync(
            Enumerable.Range(0, deep.Count),
            new ParallelOptions { MaxDegreeOfParallelism = DeepParallelism, CancellationToken = cancellationToken },
            async (i, ct) =>
            {
                var (candidate, score) = deep[i];
                var name = candidate.Domain;
                try
                {
                    var nameServers = await dns.LookupNamesAsync(name, DnsRecordType.NS, ct).ConfigureAwait(false);
                    var resolution = await dns.ResolveAsync(name, ct).ConfigureAwait(false);
                    var mx = await dns.LookupMxAsync(name, ct).ConfigureAwait(false);
                    var registration = await RegistrationAsync(name, ct).ConfigureAwait(false);

                    var addresses = resolution.Kind == ResolutionKind.Resolved ? resolution.Addresses : [];
                    var site = SiteCheck.NoWebsite;
                    if (addresses.Any(IpRanges.IsPublic))
                    {
                        var page = await probe.FetchPageAsync(name, addresses, ct).ConfigureAwait(false);
                        if (page.Status is null && page.RedirectsTo is null && page.Error == "tls_invalid")
                        {
                            // A browser still shows the site after a certificate warning (expired, self-signed): read it once more.
                            var anyCertificate = await probe.FetchHomeAnyCertificateAsync(name, addresses, ct).ConfigureAwait(false);
                            if (anyCertificate.Status is not null)
                            {
                                page = anyCertificate;
                            }
                        }

                        site = SiteClassifier.Classify(page, name, candidate.Display, original, customerHost, nameServers);
                    }

                    var listed = phishing is null ? null : PhishingDomainList.Match(phishing, name);
                    results[i] = new LookalikeFacts(
                        candidate,
                        original,
                        customerHost,
                        score,
                        [.. addresses.Select(a => a.ToString())],
                        nameServers,
                        mx,
                        registration,
                        site,
                        listed,
                        phishing is not null,
                        null,
                        now);
                }
                catch (Exception e) when (e is HttpRequestException or IOException or TimeoutException or InvalidOperationException)
                {
                    // One look-alike that could not be read is skipped this time; the others are kept.
                    LogLookalikeFailed(logger, name, e.GetType().Name);
                }
            }).ConfigureAwait(false);
        return [.. results.Where(r => r is not null).Select(r => r!)];
    }

    /// <summary>The registry's record of exactly this name (a record of a parent zone such as bank.in is not this name's).</summary>
    private async Task<RegistrationCheck> RegistrationAsync(string name, CancellationToken cancellationToken)
    {
        // A host under someone else's domain (kalupurbank.zapto.xyz) has no registration of its own.
        if (DomainSuffixes.Registrable(name) is { } parts && parts.Name != name)
        {
            return RegistrationCheck.NotChecked with { HostedUnder = parts.Name };
        }

        var result = await whois.LookupAsync(name, cancellationToken).ConfigureAwait(false);
        return result.Outcome switch
        {
            WhoisOutcome.Found when result.RegisteredDomain is null || string.Equals(result.RegisteredDomain, name, StringComparison.Ordinal)
                => new RegistrationCheck(WhoisOutcome.Found, result.Snapshot),
            WhoisOutcome.Found => new RegistrationCheck(WhoisOutcome.NotFound, null),
            _ => new RegistrationCheck(result.Outcome, null),
        };
    }

    /// <summary>
    /// Country of each address: from results.ip_locations (shared with the other modules, refreshed after 30 days), the
    /// ones never located are looked up now (at most <see cref="MaxGeoLookups"/>, 2 a second; only the IP address is sent).
    /// New locations are saved at once; one another scan saved first is simply not saved again.
    /// </summary>
    private async Task<IReadOnlyDictionary<string, HostCountry>> CountriesAsync(IReadOnlyList<string> addresses, ScanningOptions settings, CancellationToken cancellationToken)
    {
        var ips = addresses.Distinct(StringComparer.Ordinal).ToList();
        var countries = new Dictionary<string, HostCountry>(StringComparer.Ordinal);
        if (ips.Count == 0)
        {
            return countries;
        }

        var known = await db.IpLocations.AsNoTracking()
            .Where(l => ips.Contains(l.Ip))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        foreach (var location in known)
        {
            if (Country(location.CountryCode, location.Country) is { } country)
            {
                countries[location.Ip] = country;
            }
        }

        var unknown = ips.Where(ip => known.All(k => k.Ip != ip) && IPAddress.TryParse(ip, out var a) && IpRanges.IsPublic(a)).Take(MaxGeoLookups).ToList();
        if (!settings.GeoLocation || unknown.Count == 0)
        {
            return countries;
        }

        var added = new List<IpLocation>();
        using var pacer = new Pacer(2);
        foreach (var ip in unknown)
        {
            await pacer.WaitAsync(cancellationToken).ConfigureAwait(false);
            var result = await geolocator.LookupAsync(IPAddress.Parse(ip), cancellationToken).ConfigureAwait(false);
            if (result.RateLimited)
            {
                break; // every service is busy: the rest are located on a later scan
            }

            var location = IpLocation.For(ip);
            if (result.Found)
            {
                location.Apply(result.Source ?? geolocator.Source, result.CountryCode, result.Country, result.Region, result.City, result.Latitude, result.Longitude, result.Asn, result.Network, clock.UtcNow);
                if (Country(result.CountryCode, result.Country) is { } country)
                {
                    countries[ip] = country;
                }
            }
            else
            {
                location.MarkFailed(geolocator.Source, clock.UtcNow);
            }

            added.Add(location);
        }

        db.IpLocations.AddRange(added);
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            foreach (var location in added)
            {
                db.Entry(location).State = EntityState.Detached;
            }
        }

        return countries;
    }

    private static HostCountry? Country(string? code, string? name) =>
        code is { Length: 2 } && code.All(char.IsAsciiLetter)
            ? new HostCountry(code.ToUpperInvariant(), string.IsNullOrWhiteSpace(name) ? code.ToUpperInvariant() : name.Trim())
            : null;

    private static string SuffixOf(string domain) => DomainSuffixes.Registrable(domain)?.Suffix ?? domain[(domain.IndexOf('.', StringComparison.Ordinal) + 1)..];

    [LoggerMessage(Level = LogLevel.Information, Message = "Scan {ScanId}: look-alikes of {Domain}: {Candidates} checked, {Registered} registered, {Checked} fully checked")]
    private static partial void LogChecked(ILogger logger, Guid scanId, string domain, int candidates, int registered, int @checked);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Look-alike {Domain} could not be checked ({Error})")]
    private static partial void LogLookalikeFailed(ILogger logger, string domain, string error);
}