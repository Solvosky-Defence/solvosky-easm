using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Microsoft.Extensions.Logging;

using SolvoSky.Easm.Infrastructure.Scanning;

namespace SolvoSky.Easm.Infrastructure.Modules.VulnIntel.Libraries;

/// <summary>
/// Known security advisories of one library version from OSV.dev (Google's open vulnerability database; free, no
/// account). Only the package name and version are sent – never anything about the customer or the site. Answers are
/// kept in memory for a day and shared by all scans; when OSV does not answer, the last answer is used for up to a
/// week, and without one the library is reported as not checked – never as "no vulnerabilities".
/// </summary>
internal sealed partial class OsvClient(IHttpClientFactory httpClients, ILogger<OsvClient> logger) : IDisposable
{
    public const string HttpClientName = "scanner-osv";
    private const string Endpoint = "https://api.osv.dev/v1/query";
    private const int MaxBytes = 8 * 1024 * 1024;
    private const int MaxCached = 5_000;
    private static readonly TimeSpan CacheFor = TimeSpan.FromHours(24);
    private static readonly TimeSpan UseOldFor = TimeSpan.FromDays(7);
    private static readonly TimeSpan[] RetryDelays = [TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5)];

    private readonly SemaphoreSlim gate = new(4, 4);
    private readonly ConcurrentDictionary<string, (DateTimeOffset At, IReadOnlyList<LibraryAdvisory> Advisories)> cache = new(StringComparer.Ordinal);

    /// <summary>The advisories of the version (empty = none known), or null when OSV could not be read and there is no recent copy.</summary>
    public async Task<IReadOnlyList<LibraryAdvisory>?> AdvisoriesAsync(JsLibrary library, string version, DateTimeOffset now, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(library);
        ArgumentException.ThrowIfNullOrWhiteSpace(version);
        var key = $"{library.Package}@{version}";
        if (cache.TryGetValue(key, out var cached) && now - cached.At < CacheFor)
        {
            return cached.Advisories;
        }

        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (await ReadAsync(library.Package, version, cancellationToken).ConfigureAwait(false) is { } advisories)
            {
                if (cache.Count > MaxCached)
                {
                    cache.Clear();
                }

                cache[key] = (now, advisories);
                return advisories;
            }
        }
        finally
        {
            gate.Release();
        }

        LogUnavailable(logger, library.Name, version);
        return cached.Advisories is not null && now - cached.At < UseOldFor ? cached.Advisories : null;
    }

    private async Task<IReadOnlyList<LibraryAdvisory>?> ReadAsync(string package, string version, CancellationToken cancellationToken)
    {
        var query = new { package = new { name = package, ecosystem = "npm" }, version };
        for (var attempt = 0; attempt <= RetryDelays.Length; attempt++)
        {
            if (attempt > 0)
            {
                await Task.Delay(RetryDelays[attempt - 1], cancellationToken).ConfigureAwait(false);
            }

            try
            {
                using var response = await httpClients.CreateClient(HttpClientName).PostAsJsonAsync(Endpoint, query, cancellationToken).ConfigureAwait(false);
                if (response.StatusCode == HttpStatusCode.OK
                    && await OutboundSafety.ReadLimitedAsync(response.Content, MaxBytes, cancellationToken).ConfigureAwait(false) is { } body)
                {
                    return OsvParser.Parse(body, package, version);
                }

                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                    return []; // OSV does not know the package or version: no advisory on record
                }

                if (response.StatusCode == HttpStatusCode.BadRequest)
                {
                    return null; // asking again would get the same refusal
                }
            }
            catch (Exception exception) when (exception is HttpRequestException or IOException or JsonException
                || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
            {
                // Tried again below; after the last attempt the caller uses the last answer.
            }
        }

        return null;
    }

    public void Dispose() => gate.Dispose();

    [LoggerMessage(Level = LogLevel.Warning, Message = "OSV.dev: the advisories of {Library} {Version} could not be read; its earlier results stay")]
    private static partial void LogUnavailable(ILogger logger, string library, string version);
}