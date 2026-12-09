using System.Net;
using System.Text;

using Microsoft.Extensions.Logging;

using SolvoSky.Easm.Application.Common.Validation;
using SolvoSky.Easm.Infrastructure.Scanning;

namespace SolvoSky.Easm.Infrastructure.Modules.RepuTrac.DomainReputation;

/// <summary>
/// phishunt.io phishing domain blocklist (free, CC0, updated hourly): domains that host phishing pages, collapsed to
/// the registrable domain (shared hosting keeps the full host name). The whole list is downloaded – nothing about the
/// customer is sent – at most 10 MB, kept in memory for an hour and shared by all scans. When it cannot be downloaded
/// the check is reported as not done – never as "not listed".
/// </summary>
internal sealed partial class PhishingDomainList(IHttpClientFactory httpClients, ILogger<PhishingDomainList> logger) : IDisposable
{
    public const string HttpClientName = "scanner-phishunt";
    public const string Url = "https://phishunt.io/blocklist/domains.txt";
    private const int MaxBytes = 10 * 1024 * 1024;
    private const int MaxEntries = 500_000;
    private static readonly TimeSpan CacheFor = TimeSpan.FromHours(1);

    private readonly SemaphoreSlim gate = new(1, 1);
    private (DateTimeOffset At, IReadOnlySet<string>? List) cached;

    /// <summary>The listed domains, or null when the list could not be read.</summary>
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

    /// <summary>The listed entry that covers the domain (the domain itself or a parent of it), or null.</summary>
    public static string? Match(IReadOnlySet<string> list, string domain)
    {
        ArgumentNullException.ThrowIfNull(list);
        var name = domain.Trim().TrimEnd('.').ToLowerInvariant();
        while (name.Contains('.', StringComparison.Ordinal))
        {
            if (list.Contains(name))
            {
                return name;
            }

            name = name[(name.IndexOf('.', StringComparison.Ordinal) + 1)..];
        }

        return null;
    }

    private async Task<IReadOnlySet<string>?> DownloadAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var response = await httpClients.CreateClient(HttpClientName).GetAsync(new Uri(Url), HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            if (response.StatusCode != HttpStatusCode.OK)
            {
                LogUnavailable(logger, (int)response.StatusCode);
                return null;
            }

            var body = await OutboundSafety.ReadLimitedAsync(response.Content, MaxBytes, cancellationToken).ConfigureAwait(false);
            if (body is null)
            {
                LogUnavailable(logger, 0);
                return null;
            }

            return Parse(Encoding.UTF8.GetString(body));
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            LogUnavailable(logger, 0);
            return null;
        }
    }

    /// <summary>One domain per line (a hosts-style "0.0.0.0 name" line also works); comments (#) and invalid names are ignored.</summary>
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

            var name = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)[^1];
            if (DomainName.TryNormalize(name, out var domain))
            {
                list.Add(domain);
            }
        }

        return list;
    }

    public void Dispose() => gate.Dispose();

    [LoggerMessage(Level = LogLevel.Warning, Message = "phishunt.io phishing list could not be downloaded (HTTP {Status}); the check is skipped this time")]
    private static partial void LogUnavailable(ILogger logger, int status);
}