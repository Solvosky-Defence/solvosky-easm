using System.Diagnostics;
using System.Net;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Application.Common.Validation;
using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Domain.Scanning;
using SolvoSky.Easm.Infrastructure.Persistence;
using SolvoSky.Easm.Infrastructure.Scanning;
using SolvoSky.Easm.Infrastructure.Scanning.Dns;

namespace SolvoSky.Easm.Infrastructure.Modules.MailShield;

/// <summary>Colour of a check result in the table and the details panel.</summary>
internal static class Tone
{
    public const string Good = "good";
    public const string Warn = "warn";
    public const string Bad = "bad";
    public const string Neutral = "neutral";
}

/// <summary>A value in the results table (e.g. SPF "Hard fail") with its colour.</summary>
internal sealed record CellValue(string Text, string Tone);

/// <summary>
/// One card of the details panel (Email Security template): the check's result, what was found, the current DNS
/// record(s) and what to do. All text is plain; records are shown exactly as published.
/// </summary>
internal sealed record MailCheck(string Name, string Status, string Tone, IReadOnlyList<string> Lines, IReadOnlyList<string> Records, string Recommendation);

/// <summary>
/// Evidence of one Email Security finding (stored as JSON on the finding). <see cref="Columns"/> fills the table,
/// <see cref="Checks"/> the expanded row, <see cref="Summary"/> the line under the domain.
/// </summary>
internal sealed record MailEvidence(string Summary, string? Grade, IReadOnlyDictionary<string, CellValue> Columns, IReadOnlyList<MailCheck> Checks);

/// <summary>Result of checking one domain: severity and note, the evidence, and whether DNS could be trusted.</summary>
internal sealed record MailOutcome(RuleResult Rule, MailEvidence Evidence, bool Unverified);

/// <summary>
/// Shared run loop of the Email Security scanners: one finding per verified domain and sub-module, on a MailDomain
/// asset. A domain whose DNS answers could not be confirmed keeps its previous result (only a first result is
/// stored as "Unverified"). Changes are written to the asset's history.
/// </summary>
internal abstract partial class MailScannerBase(
    EasmDbContext db,
    IDnsOverHttps doh,
    FindingWriter findings,
    AssetObservationWriter observations,
    IClock clock,
    ILogger logger) : IModuleScanner
{
    public string ModuleCode => ScanModules.MailShield;

    public abstract string SubModuleCode { get; }

    protected abstract string FindingType { get; }

    protected EasmDbContext Db => db;

    protected IClock Clock => clock;

    protected abstract Task<MailOutcome> CheckAsync(string domain, DnsVerifier dns, CancellationToken cancellationToken);

    public async Task RunAsync(ScanRunContext run, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(run);
        using var pacer = new Pacer(10);
        var dns = new DnsVerifier(doh, pacer);

        foreach (var target in run.Targets)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var watch = Stopwatch.StartNew();
            var domain = target.Domain;
            var outcome = await CheckAsync(domain, dns, cancellationToken).ConfigureAwait(false);
            var now = clock.UtcNow;

            var asset = await db.Assets.SingleOrDefaultAsync(a => a.Kind == AssetKind.MailDomain && a.Value == domain, cancellationToken).ConfigureAwait(false);
            var newAsset = asset is null;
            if (outcome.Unverified)
            {
                run.MarkPartial("dns_unconfirmed");
            }

            if (outcome.Unverified && !newAsset)
            {
                Step(run, domain, ScanStepStatus.Failed, 0, watch.Elapsed, "dns_unconfirmed"); // keep the last result
            }
            else
            {
                if (asset is null)
                {
                    asset = Asset.Discover(run.Job.OrganizationId, AssetKind.MailDomain, domain, domain, target.IdentifierId, baseline: true, now);
                    db.Assets.Add(asset);
                }

                var snapshot = AssetObservationWriter.Snapshot(outcome.Evidence);
                var previous = newAsset
                    ? null
                    : await db.AssetObservations.Where(o => o.AssetId == asset.Id && o.Kind == SubModuleCode)
                        .OrderByDescending(o => o.ObservedAt)
                        .Select(o => o.Data)
                        .FirstOrDefaultAsync(cancellationToken)
                        .ConfigureAwait(false);
                observations.Record(asset, SubModuleCode, previous is null ? null : Normalize(previous), snapshot);

                var opened = await findings.UpsertAsync(ModuleCode, SubModuleCode, FindingType, asset, key: null, domain, outcome.Rule, outcome.Evidence, cancellationToken).ConfigureAwait(false);
                run.Job.Count(newAsset ? 1 : 0, opened, 0);
                Step(run, domain, outcome.Unverified ? ScanStepStatus.Failed : ScanStepStatus.Succeeded, 1, watch.Elapsed, outcome.Unverified ? "dns_unconfirmed" : null);
            }

            run.Job.TargetDone();
            await db.SaveWithScanJobAsync(run.Job, cancellationToken).ConfigureAwait(false);
            db.ChangeTracker.Clear();
            db.Attach(run.Job);
            LogChecked(logger, run.Job.Id, SubModuleCode, domain, outcome.Evidence.Summary);
        }
    }

    /// <summary>The database returns jsonb re-formatted; re-serialise so equal content compares equal.</summary>
    private static string Normalize(string json)
    {
        using var document = System.Text.Json.JsonDocument.Parse(json);
        return AssetObservationWriter.Snapshot(document.RootElement);
    }

    private void Step(ScanRunContext run, string target, ScanStepStatus status, int items, TimeSpan duration, string? error) =>
        db.ScanSteps.Add(ScanStep.Record(run.Job, SubModuleCode, target, status, items, duration, error));

    [LoggerMessage(Level = LogLevel.Information, Message = "Scan {ScanId}: {SubModule} {Domain} – {Summary}")]
    private static partial void LogChecked(ILogger logger, Guid scanId, string subModule, string domain, string summary);
}

/// <summary>Helpers shared by the Email Security checks.</summary>
internal static class MailText
{
    /// <summary>TXT records that start with a version tag, e.g. "v=spf1" (case-insensitive, followed by space/; or end).</summary>
    public static List<string> WithVersion(IEnumerable<string> records, string version) =>
        records.Where(r =>
        {
            var t = r.TrimStart();
            return t.StartsWith(version, StringComparison.OrdinalIgnoreCase)
                && (t.Length == version.Length || t[version.Length] is ' ' or ';' or '\t');
        }).ToList();

    /// <summary>"tag=value; tag=value" records (DMARC, DKIM, BIMI, TLS-RPT, MTA-STS), tags lower-case.</summary>
    public static Dictionary<string, string> Tags(string record)
    {
        var tags = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var part in record.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var equals = part.IndexOf('=', StringComparison.Ordinal);
            if (equals > 0)
            {
                tags.TryAdd(part[..equals].Trim().ToLowerInvariant(), part[(equals + 1)..].Trim());
            }
        }

        return tags;
    }

    /// <summary>"First issue +N issues" as in the template's Issue column.</summary>
    public static string IssueSummary(IReadOnlyList<string> issues) => issues.Count switch
    {
        0 => "No issues",
        1 => issues[0],
        _ => $"{issues[0]} +{issues.Count - 1} issue{(issues.Count > 2 ? "s" : string.Empty)}",
    };

    /// <summary>An https URL on the default port with a valid public host name; null otherwise.</summary>
    public static Uri? SafeHttpsUrl(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || !Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps || !uri.IsDefaultPort || !string.IsNullOrEmpty(uri.UserInfo)
            || IPAddress.TryParse(uri.Host, out _) || !DomainName.TryNormalize(uri.Host, out _))
        {
            return null;
        }

        return uri;
    }
}
