using System.Collections.Concurrent;
using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Text;

using Microsoft.Extensions.Logging;

using SolvoSky.Easm.Application.Common.Validation;
using SolvoSky.Easm.Infrastructure.Scanning;

namespace SolvoSky.Easm.Infrastructure.Modules.BrandGuard.DomainImpersonation;

/// <summary>
/// Newly registered domains from WhoisDS (free daily list, one ZIP per day with up to 70,000 new names of the day
/// before, many TLDs including .in): look-alikes are seen the day they are registered, before they get a certificate
/// or a website. The lists of the last <c>days</c> days are downloaded – nothing about the customer is sent – checked
/// (ZIP and text size capped), kept in memory and shared by all scans; a day's list never changes, so it is downloaded
/// once. A day that cannot be downloaded is reported (<c>new_domains_days_missing_N</c>) and tried again next scan.
/// The free list is a sample of each day's registrations (all of them are a paid feed).
/// </summary>
internal sealed partial class NewDomainFeed(IHttpClientFactory httpClients, ILogger<NewDomainFeed> logger) : IDisposable
{
    public const string HttpClientName = "scanner-whoisds";
    private const string BaseUrl = "https://www.whoisds.com/whois-database/newly-registered-domains/";
    private const int MaxZipBytes = 10 * 1024 * 1024;
    private const int MaxTextBytes = 40 * 1024 * 1024;
    private const int MaxNamesPerDay = 500_000;

    private readonly ConcurrentDictionary<DateOnly, string[]> days = new();
    private readonly SemaphoreSlim gate = new(1, 1);

    /// <summary>Look-alikes of the brand in the lists of the last <paramref name="dayCount"/> days (name → which list).</summary>
    public async Task<SourceNames> FindAsync(DomainParts original, DateTimeOffset now, int dayCount, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(original);
        var wanted = Enumerable.Range(1, dayCount).Select(i => DateOnly.FromDateTime(now.UtcDateTime.Date.AddDays(-i))).ToList();
        await LoadAsync(wanted, cancellationToken).ConfigureAwait(false);

        var found = new Dictionary<string, string>(StringComparer.Ordinal);
        var missing = 0;
        foreach (var day in wanted)
        {
            if (!days.TryGetValue(day, out var names))
            {
                missing++;
                continue;
            }

            foreach (var name in names)
            {
                if (BrandMatch.Lookalike(original, name) is { } lookalike)
                {
                    found.TryAdd(lookalike, $"Newly registered domains list of {day:yyyy-MM-dd} (WhoisDS)");
                }
            }
        }

        return new SourceNames(found, missing < wanted.Count, missing > 0 ? $"new_domains_days_missing_{missing}" : null);
    }

    /// <summary>Downloads the days not in memory yet (one at a time, shared by all scans) and forgets days older than the window.</summary>
    private async Task LoadAsync(IReadOnlyList<DateOnly> wanted, CancellationToken cancellationToken)
    {
        if (wanted.All(days.ContainsKey))
        {
            return;
        }

        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            foreach (var day in wanted.Where(d => !days.ContainsKey(d)))
            {
                if (await DownloadAsync(day, cancellationToken).ConfigureAwait(false) is { } names)
                {
                    days[day] = names;
                }
            }

            var oldest = wanted.Min();
            foreach (var old in days.Keys.Where(d => d < oldest.AddDays(-30)))
            {
                days.TryRemove(old, out _);
            }
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<string[]?> DownloadAsync(DateOnly day, CancellationToken cancellationToken)
    {
        var file = Convert.ToBase64String(Encoding.ASCII.GetBytes(day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".zip"));
        try
        {
            using var response = await httpClients.CreateClient(HttpClientName)
                .GetAsync(new Uri($"{BaseUrl}{file}/nrd"), HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);
            if (response.StatusCode != HttpStatusCode.OK)
            {
                LogUnavailable(logger, day, (int)response.StatusCode);
                return null;
            }

            var zip = await OutboundSafety.ReadLimitedAsync(response.Content, MaxZipBytes, cancellationToken).ConfigureAwait(false);
            var names = zip is null ? null : ReadZip(zip);
            if (names is null)
            {
                LogUnavailable(logger, day, 0);
            }

            return names;
        }
        catch (Exception e) when (e is HttpRequestException or IOException
            || (e is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            LogUnavailable(logger, day, 0);
            return null;
        }
    }

    /// <summary>The names in the ZIP's text file (one per line), or null when it is not a ZIP with one or is too large.</summary>
    internal static string[]? ReadZip(byte[] zip)
    {
        try
        {
            using var archive = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read);
            var entry = archive.Entries.FirstOrDefault(e => e.FullName.EndsWith(".txt", StringComparison.OrdinalIgnoreCase));
            if (entry is null || entry.Length > MaxTextBytes)
            {
                return null;
            }

            using var reader = new StreamReader(entry.Open(), Encoding.UTF8);
            var names = new List<string>();
            var read = 0L;
            while (reader.ReadLine() is { } line && names.Count < MaxNamesPerDay)
            {
                read += line.Length + 1;
                if (read > MaxTextBytes)
                {
                    break;
                }

                if (DomainName.TryNormalize(line.Trim(), out var name))
                {
                    names.Add(name);
                }
            }

            return [.. names];
        }
        catch (InvalidDataException)
        {
            return null;
        }
    }

    public void Dispose() => gate.Dispose();

    [LoggerMessage(Level = LogLevel.Warning, Message = "Newly registered domains list of {Day} could not be downloaded (HTTP {Status}); tried again next scan")]
    private static partial void LogUnavailable(ILogger logger, DateOnly day, int status);
}
