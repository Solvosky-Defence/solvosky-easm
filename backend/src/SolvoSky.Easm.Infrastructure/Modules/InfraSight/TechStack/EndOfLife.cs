using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Text.Json;

using Microsoft.Extensions.Logging;

using SolvoSky.Easm.Infrastructure.Scanning;
using SolvoSky.Easm.Infrastructure.Scanning.Evidence;

namespace SolvoSky.Easm.Infrastructure.Modules.InfraSight.TechStack;

/// <summary>One release cycle of a product on endoflife.date (e.g. PHP 8.0: end of life 2023-11-26, latest 8.0.30).</summary>
internal sealed record ReleaseCycle(string Cycle, DateOnly? EndOfLife, bool EndOfLifeFlag, string? Latest);

/// <summary>Version status of a detected technology.</summary>
internal sealed record VersionVerdict(string Status, string Tone, string? Cycle, DateOnly? EndOfLife, string? Latest)
{
    public const string EndOfLifeStatus = "End-of-life";
    public const string OutdatedStatus = "Outdated";
    public const string UpToDateStatus = "Up to date";
    public const string SupportedStatus = "Supported";
    public const string HiddenStatus = "Version hidden";
    public const string DetectedStatus = "Detected";
    public const string UnknownStatus = "Unknown release";

    public bool IsEndOfLife => Status == EndOfLifeStatus;

    public bool IsOutdated => Status == OutdatedStatus;
}

/// <summary>
/// Release and end-of-life data from the public endoflife.date API (product name only is sent, never anything about
/// the customer). HTTPS through the public-address guard, 512 KB max, cached in memory for 12 hours per product;
/// when the service cannot be reached the version is reported without a verdict.
/// </summary>
internal sealed partial class EndOfLifeCatalog(IHttpClientFactory httpClients, ILogger<EndOfLifeCatalog> logger)
{
    public const string HttpClientName = "scanner-eol";
    private const int MaxBytes = 512 * 1024;
    private static readonly TimeSpan CacheFor = TimeSpan.FromHours(12);

    private readonly ConcurrentDictionary<string, (DateTimeOffset At, IReadOnlyList<ReleaseCycle>? Cycles)> cache = new(StringComparer.Ordinal);

    public async Task<IReadOnlyList<ReleaseCycle>?> CyclesAsync(string product, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (cache.TryGetValue(product, out var cached) && now - cached.At < CacheFor)
        {
            return cached.Cycles;
        }

        IReadOnlyList<ReleaseCycle>? cycles = null;
        try
        {
            var url = new Uri($"https://endoflife.date/api/{Uri.EscapeDataString(product)}.json");
            using var response = await httpClients.CreateClient(HttpClientName).GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.OK
                && await OutboundSafety.ReadLimitedAsync(response.Content, MaxBytes, cancellationToken).ConfigureAwait(false) is { } body)
            {
                cycles = Parse(body);
            }
            else if (response.StatusCode == HttpStatusCode.NotFound)
            {
                cycles = [];
            }
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or JsonException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            LogUnavailable(logger, product);
        }

        if (cycles is not null)
        {
            cache[product] = (now, cycles);
        }

        return cycles;
    }

    /// <summary>The API's JSON list of cycles; unknown or malformed entries are skipped.</summary>
    internal static IReadOnlyList<ReleaseCycle> Parse(byte[] json)
    {
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var cycles = new List<ReleaseCycle>();
        foreach (var item in document.RootElement.EnumerateArray().Take(300))
        {
            if (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty("cycle", out var cycleValue))
            {
                continue;
            }

            var cycle = cycleValue.ValueKind switch
            {
                JsonValueKind.String => cycleValue.GetString(),
                JsonValueKind.Number => cycleValue.GetRawText(),
                _ => null,
            };
            if (string.IsNullOrWhiteSpace(cycle) || cycle.Length > 20)
            {
                continue;
            }

            DateOnly? eolDate = null;
            var eolFlag = false;
            if (item.TryGetProperty("eol", out var eol))
            {
                if (eol.ValueKind == JsonValueKind.String && DateOnly.TryParseExact(eol.GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                {
                    eolDate = date;
                }
                else if (eol.ValueKind == JsonValueKind.True)
                {
                    eolFlag = true;
                }
            }

            var latest = item.TryGetProperty("latest", out var latestValue) && latestValue.ValueKind == JsonValueKind.String ? latestValue.GetString() : null;
            cycles.Add(new ReleaseCycle(cycle, eolDate, eolFlag, latest is { Length: <= 30 } ? latest : null));
        }

        return cycles;
    }

    /// <summary>
    /// Verdict for a version against the product's cycles (the longest matching cycle wins: "8.0.30" → cycle "8.0").
    /// </summary>
    internal static VersionVerdict Evaluate(string? version, IReadOnlyList<ReleaseCycle>? cycles, DateOnly today)
    {
        if (version is null)
        {
            return new VersionVerdict(VersionVerdict.HiddenStatus, Tone.Neutral, null, null, null);
        }

        if (cycles is null || cycles.Count == 0)
        {
            return new VersionVerdict(VersionVerdict.DetectedStatus, Tone.Neutral, null, null, null);
        }

        var cycle = cycles
            .Where(c => version == c.Cycle || version.StartsWith(c.Cycle + ".", StringComparison.Ordinal))
            .OrderByDescending(c => c.Cycle.Length)
            .FirstOrDefault();
        if (cycle is null)
        {
            return new VersionVerdict(VersionVerdict.UnknownStatus, Tone.Neutral, null, null, null);
        }

        if (cycle.EndOfLifeFlag || (cycle.EndOfLife is { } end && end <= today))
        {
            return new VersionVerdict(VersionVerdict.EndOfLifeStatus, Tone.Bad, cycle.Cycle, cycle.EndOfLife, cycle.Latest);
        }

        // Only a full version can be "behind the latest patch"; "1.25" just says the cycle is supported.
        if (cycle.Latest is { } latest && Parts(version).Length >= Parts(latest).Length && Compare(version, latest) < 0)
        {
            return new VersionVerdict(VersionVerdict.OutdatedStatus, Tone.Warn, cycle.Cycle, cycle.EndOfLife, latest);
        }

        var status = Parts(version).Length >= Parts(cycle.Latest ?? version).Length ? VersionVerdict.UpToDateStatus : VersionVerdict.SupportedStatus;
        return new VersionVerdict(status, Tone.Good, cycle.Cycle, cycle.EndOfLife, cycle.Latest);
    }

    internal static int Compare(string a, string b)
    {
        var x = Parts(a);
        var y = Parts(b);
        for (var i = 0; i < Math.Max(x.Length, y.Length); i++)
        {
            var left = i < x.Length ? x[i] : 0;
            var right = i < y.Length ? y[i] : 0;
            if (left != right)
            {
                return left.CompareTo(right);
            }
        }

        return 0;
    }

    private static int[] Parts(string version) =>
        version.Split('.')
            .Select(p => int.TryParse(new string(p.TakeWhile(char.IsAsciiDigit).ToArray()), NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 0)
            .ToArray();

    [LoggerMessage(Level = LogLevel.Information, Message = "End-of-life data for {Product} unavailable; versions reported without a verdict")]
    private static partial void LogUnavailable(ILogger logger, string product);
}
