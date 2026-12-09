using System.Net;
using System.Text;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using SolvoSky.Easm.Application.Common.Validation;
using SolvoSky.Easm.Infrastructure.Scanning;

namespace SolvoSky.Easm.Infrastructure.Modules.RepuTrac.IpReputation;

/// <summary>
/// abuse.ch Feodo Tracker: IP addresses of botnet command-and-control servers seen in the last 30 days (free, CC0).
/// The whole list is downloaded (nothing about the customer is sent), at most 2 MB, kept in memory for 15 minutes and
/// shared by all scans. When it cannot be downloaded the check is reported as not done – never as "not listed".
/// </summary>
internal sealed partial class FeodoTrackerList(IHttpClientFactory httpClients, IOptions<ScanningOptions> options, ILogger<FeodoTrackerList> logger) : IDisposable
{
    public const string HttpClientName = "scanner-feodo";
    public const string Url = "https://feodotracker.abuse.ch/downloads/ipblocklist.txt";
    private const int MaxBytes = 2 * 1024 * 1024;
    private const int MaxEntries = 100_000;
    private static readonly TimeSpan CacheFor = TimeSpan.FromMinutes(15);

    private readonly SemaphoreSlim gate = new(1, 1);
    private (DateTimeOffset At, IReadOnlySet<string>? List) cached;

    /// <summary>The listed addresses, or null when the list could not be read.</summary>
    public async Task<IReadOnlySet<string>?> GetAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (cached.List is not null && now - cached.At < CacheFor)
        {
            return cached.List;
        }

        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (cached.List is not null && now - cached.At < CacheFor)
            {
                return cached.List;
            }

            var list = await DownloadAsync(cancellationToken).ConfigureAwait(false);
            if (list is not null)
            {
                cached = (now, list);
            }

            return list;
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<IReadOnlySet<string>?> DownloadAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, Url);
            if (options.Value.AbuseChAuthKey is { Length: > 0 } key && key.All(c => c > ' ' && c < 127))
            {
                request.Headers.TryAddWithoutValidation("Auth-Key", key.Trim());
            }

            using var response = await httpClients.CreateClient(HttpClientName).SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            if (response.StatusCode != HttpStatusCode.OK)
            {
                LogUnavailable(logger, (int)response.StatusCode);
                return null;
            }

            var body = await OutboundSafety.ReadLimitedAsync(response.Content, MaxBytes, cancellationToken).ConfigureAwait(false);
            return body is null ? null : Parse(Encoding.UTF8.GetString(body));
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            LogUnavailable(logger, 0);
            return null;
        }
    }

    /// <summary>One address per line; comments (#) and anything that is not a public address are ignored.</summary>
    internal static IReadOnlySet<string> Parse(string text)
    {
        var list = new HashSet<string>(StringComparer.Ordinal);
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line[0] == '#' || list.Count >= MaxEntries)
            {
                continue;
            }

            if (IPAddress.TryParse(line, out var address) && IpRanges.IsPublic(address))
            {
                list.Add(address.ToString());
            }
        }

        return list;
    }

    public void Dispose() => gate.Dispose();

    [LoggerMessage(Level = LogLevel.Warning, Message = "Feodo Tracker list could not be downloaded (HTTP {Status}); the check is skipped this time")]
    private static partial void LogUnavailable(ILogger logger, int status);
}