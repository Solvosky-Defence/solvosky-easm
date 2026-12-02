using System.Net;
using System.Net.Sockets;
using System.Text.Json;

using SolvoSky.Easm.Application.Common.Validation;

namespace SolvoSky.Easm.Infrastructure.Scanning.Dns;

internal enum DnsRecordType
{
    A = 1,
    NS = 2,
    CNAME = 5,
    MX = 15,
    AAAA = 28,
}

internal enum DnsOutcome
{
    /// <summary>The name exists (records may or may not be present for the asked type).</summary>
    NoError,

    /// <summary>The name does not exist (authoritative NXDOMAIN).</summary>
    NxDomain,

    /// <summary>SERVFAIL, refused, timeout, bad response … – nothing can be concluded.</summary>
    Error,
}

/// <summary>One validated answer record. <see cref="Data"/> is a normalised name or a strictly parsed address.</summary>
internal sealed record DnsAnswer(string Name, DnsRecordType Type, string Data);

internal sealed record DnsResponse(DnsOutcome Outcome, IReadOnlyList<DnsAnswer> Answers)
{
    public static readonly DnsResponse Failed = new(DnsOutcome.Error, []);
}

/// <summary>
/// Parses the JSON DNS-over-HTTPS format (Google / Cloudflare "application/dns-json"). Everything is validated:
/// addresses with the strict parser, names with the domain-name rules; anything else is dropped, never guessed.
/// </summary>
internal static class DohParser
{
    public const int MaxAnswers = 64;

    public static DnsResponse Parse(ReadOnlySpan<byte> json)
    {
        try
        {
            var reader = new Utf8JsonReader(json, new JsonReaderOptions { MaxDepth = 8 });
            using var document = JsonDocument.ParseValue(ref reader);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("Status", out var status)
                || status.ValueKind != JsonValueKind.Number
                || !status.TryGetInt32(out var code))
            {
                return DnsResponse.Failed;
            }

            // Truncated answers cannot be trusted as complete.
            if (root.TryGetProperty("TC", out var truncated) && truncated.ValueKind == JsonValueKind.True)
            {
                return DnsResponse.Failed;
            }

            var outcome = code switch
            {
                0 => DnsOutcome.NoError,
                3 => DnsOutcome.NxDomain,
                _ => DnsOutcome.Error,
            };
            if (outcome == DnsOutcome.Error)
            {
                return DnsResponse.Failed;
            }

            var answers = new List<DnsAnswer>();
            if (root.TryGetProperty("Answer", out var list) && list.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in list.EnumerateArray())
                {
                    if (answers.Count >= MaxAnswers)
                    {
                        break;
                    }

                    if (TryReadAnswer(item, out var answer))
                    {
                        answers.Add(answer);
                    }
                }
            }

            return new DnsResponse(outcome, answers);
        }
        catch (JsonException)
        {
            return DnsResponse.Failed;
        }
    }

    private static bool TryReadAnswer(JsonElement item, out DnsAnswer answer)
    {
        answer = null!;
        if (item.ValueKind != JsonValueKind.Object
            || !item.TryGetProperty("name", out var nameElement) || nameElement.ValueKind != JsonValueKind.String
            || !item.TryGetProperty("type", out var typeElement) || !typeElement.TryGetInt32(out var typeCode)
            || !item.TryGetProperty("data", out var dataElement) || dataElement.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        if (!DomainName.TryNormalize(nameElement.GetString(), out var name))
        {
            return false;
        }

        var data = dataElement.GetString() ?? string.Empty;
        switch ((DnsRecordType)typeCode)
        {
            case DnsRecordType.A when IpAddressParser.TryParseStrict(data, out var v4) && v4.AddressFamily == AddressFamily.InterNetwork:
                answer = new DnsAnswer(name, DnsRecordType.A, v4.ToString());
                return true;

            case DnsRecordType.AAAA when IpAddressParser.TryParseStrict(data, out var v6) && v6.AddressFamily == AddressFamily.InterNetworkV6:
                answer = new DnsAnswer(name, DnsRecordType.AAAA, v6.ToString());
                return true;

            case DnsRecordType.CNAME or DnsRecordType.NS when DomainName.TryNormalize(data, out var target):
                answer = new DnsAnswer(name, (DnsRecordType)typeCode, target);
                return true;

            case DnsRecordType.MX:
                // "10 mail.example.com." – preference then exchange.
                var parts = data.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 2 && ushort.TryParse(parts[0], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out _)
                    && DomainName.TryNormalize(parts[1], out var exchange))
                {
                    answer = new DnsAnswer(name, DnsRecordType.MX, exchange);
                    return true;
                }

                return false;

            default:
                return false;
        }
    }

    /// <summary>Follows the CNAME records in an answer, starting at <paramref name="name"/> (max 8 hops, loop-safe).</summary>
    public static IReadOnlyList<string> CnameChain(string name, IReadOnlyList<DnsAnswer> answers)
    {
        var chain = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal) { name };
        var current = name;
        for (var hop = 0; hop < 8; hop++)
        {
            var next = answers.FirstOrDefault(a => a.Type == DnsRecordType.CNAME && string.Equals(a.Name, current, StringComparison.Ordinal));
            if (next is null || !seen.Add(next.Data))
            {
                break;
            }

            chain.Add(next.Data);
            current = next.Data;
        }

        return chain;
    }

    public static bool IsAddress(DnsAnswer answer) => answer.Type is DnsRecordType.A or DnsRecordType.AAAA;

    public static IPAddress ToAddress(DnsAnswer answer) => IPAddress.Parse(answer.Data);
}
