using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;

using Microsoft.Extensions.Logging;

using SolvoSky.Easm.Application.Common.Validation;
using SolvoSky.Easm.Infrastructure.Scanning;

namespace SolvoSky.Easm.Infrastructure.Modules.InfraSight.HistoricIp;

/// <summary>One historical A/AAAA answer: host, address and when it was seen (first / last).</summary>
internal sealed record PassiveDnsRecord(string Host, string Ip, DateTimeOffset? FirstSeen, DateTimeOffset? LastSeen);

/// <summary>
/// Historical DNS answers from AlienVault OTX passive DNS (free, no key): for a verified domain or subdomain, the
/// addresses its names used; for a verified IP address, the host names that pointed to it. Only the verified
/// identifier is sent. HTTPS through the public-address guard, 10 MB max; a failure only means less history (the
/// current DNS answers and earlier scans still count).
/// </summary>
internal sealed partial class PassiveDnsClient(IHttpClientFactory httpClients, ILogger<PassiveDnsClient> logger)
{
    public const string HttpClientName = "scanner-pdns";
    private const int MaxBytes = 10 * 1024 * 1024;
    private const int MaxRecords = 20_000;

    public async Task<IReadOnlyList<PassiveDnsRecord>?> LookupAsync(string rootDomain, CancellationToken cancellationToken)
    {
        var url = new Uri($"https://otx.alienvault.com/api/v1/indicators/domain/{Uri.EscapeDataString(rootDomain)}/passive_dns");
        var body = await FetchAsync(url, rootDomain, cancellationToken).ConfigureAwait(false);
        if (body is null || body.Length == 0)
        {
            return body is null ? null : [];
        }

        try
        {
            return Parse(body, rootDomain);
        }
        catch (JsonException)
        {
            LogUnavailable(logger, rootDomain, 0);
            return null;
        }
    }

    /// <summary>Host names that resolved to <paramref name="address"/> (a verified, public IP address identifier).</summary>
    public async Task<IReadOnlyList<PassiveDnsRecord>?> LookupAddressAsync(IPAddress address, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(address);
        if (!IpRanges.IsPublic(address))
        {
            return [];
        }

        var family = address.AddressFamily == AddressFamily.InterNetworkV6 ? "IPv6" : "IPv4";
        var url = new Uri($"https://otx.alienvault.com/api/v1/indicators/{family}/{Uri.EscapeDataString(address.ToString())}/passive_dns");
        var body = await FetchAsync(url, address.ToString(), cancellationToken).ConfigureAwait(false);
        return body is null ? null : body.Length == 0 ? [] : ParseAddress(body, address);
    }

    /// <summary>The response body; empty when OTX has nothing for the indicator (404); null when unavailable.</summary>
    private async Task<byte[]?> FetchAsync(Uri url, string indicator, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await httpClients.CreateClient(HttpClientName).GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return [];
            }

            if (response.StatusCode != HttpStatusCode.OK
                || await OutboundSafety.ReadLimitedAsync(response.Content, MaxBytes, cancellationToken).ConfigureAwait(false) is not { } body)
            {
                LogUnavailable(logger, indicator, (int)response.StatusCode);
                return null;
            }

            return body;
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            LogUnavailable(logger, indicator, 0);
            return null;
        }
    }

    /// <summary>A/AAAA records of names under <paramref name="rootDomain"/> with a public address; the rest is ignored.</summary>
    internal static IReadOnlyList<PassiveDnsRecord> Parse(byte[] json, string rootDomain)
    {
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Object
            || !document.RootElement.TryGetProperty("passive_dns", out var list) || list.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var records = new List<PassiveDnsRecord>();
        foreach (var item in list.EnumerateArray().Take(MaxRecords))
        {
            if (item.ValueKind != JsonValueKind.Object
                || Text(item, "record_type") is not ("A" or "AAAA")
                || !DomainName.TryNormalize(Text(item, "hostname"), out var host)
                || !(host == rootDomain || host.EndsWith("." + rootDomain, StringComparison.Ordinal))
                || !IPAddress.TryParse(Text(item, "address"), out var address)
                || !IpRanges.IsPublic(address))
            {
                continue;
            }

            records.Add(new PassiveDnsRecord(host, address.ToString(), Date(Text(item, "first")), Date(Text(item, "last"))));
        }

        return records;
    }

    /// <summary>A/AAAA records whose address is exactly <paramref name="address"/>, with a valid host name; the rest is ignored.</summary>
    internal static IReadOnlyList<PassiveDnsRecord> ParseAddress(byte[] json, IPAddress address)
    {
        ArgumentNullException.ThrowIfNull(address);
        var records = new List<PassiveDnsRecord>();
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("passive_dns", out var list) || list.ValueKind != JsonValueKind.Array)
            {
                return records;
            }

            foreach (var item in list.EnumerateArray().Take(MaxRecords))
            {
                if (item.ValueKind == JsonValueKind.Object
                    && Text(item, "record_type") is "A" or "AAAA"
                    && DomainName.TryNormalize(Text(item, "hostname"), out var host)
                    && IPAddress.TryParse(Text(item, "address"), out var seen)
                    && seen.Equals(address))
                {
                    records.Add(new PassiveDnsRecord(host, address.ToString(), Date(Text(item, "first")), Date(Text(item, "last"))));
                }
            }
        }
        catch (JsonException)
        {
            records.Clear();
        }

        return records;
    }

    private static string? Text(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static DateTimeOffset? Date(string? value) =>
        DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var date)
            ? date
            : null;

    [LoggerMessage(Level = LogLevel.Information, Message = "Passive DNS for {Indicator} unavailable (status {Status}); using current DNS and earlier scans only")]
    private static partial void LogUnavailable(ILogger logger, string indicator, int status);
}