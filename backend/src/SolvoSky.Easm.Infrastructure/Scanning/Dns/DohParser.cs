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
    SOA = 6,
    MX = 15,
    TXT = 16,
    AAAA = 28,
    CAA = 257,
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

/// <summary>
/// One validated answer record. <see cref="Data"/> is a normalised name, a strictly parsed address, or cleaned text
/// (TXT, CAA, SOA).
/// </summary>
/// <param name="Preference">MX preference (lower = preferred); null for other types.</param>
/// <param name="Ttl">Seconds the answer may be cached, as the resolver reported it; null when missing.</param>
internal sealed record DnsAnswer(string Name, DnsRecordType Type, string Data, int? Preference = null, int? Ttl = null);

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

    /// <summary>Longest TXT value kept (SPF/DKIM/DMARC records are far shorter; DKIM 4096-bit keys fit).</summary>
    public const int MaxTextLength = 4096;

    /// <summary>Longest CAA or SOA value kept (both are short: a tag and a CA name, or names and five numbers).</summary>
    public const int MaxRecordTextLength = 512;

    /// <summary>"." as an MX exchange: the domain accepts no email (RFC 7505 null MX).</summary>
    public const string NullMx = ".";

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

    /// <summary>An answer with its TTL (a whole number of seconds) when the resolver sent one.</summary>
    private static bool TryReadAnswer(JsonElement item, out DnsAnswer answer)
    {
        if (!TryReadRecord(item, out answer))
        {
            return false;
        }

        if (item.TryGetProperty("TTL", out var ttl) && ttl.ValueKind == JsonValueKind.Number && ttl.TryGetInt32(out var seconds) && seconds >= 0)
        {
            answer = answer with { Ttl = seconds };
        }

        return true;
    }

    private static bool TryReadRecord(JsonElement item, out DnsAnswer answer)
    {
        answer = null!;
        if (item.ValueKind != JsonValueKind.Object
            || !item.TryGetProperty("name", out var nameElement) || nameElement.ValueKind != JsonValueKind.String
            || !item.TryGetProperty("type", out var typeElement) || !typeElement.TryGetInt32(out var typeCode)
            || !item.TryGetProperty("data", out var dataElement) || dataElement.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        if (!TryName(nameElement.GetString(), out var name))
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

            case DnsRecordType.CNAME or DnsRecordType.NS when TryName(data, out var target):
                answer = new DnsAnswer(name, (DnsRecordType)typeCode, target);
                return true;

            case DnsRecordType.TXT when ReadText(data) is { } text:
                answer = new DnsAnswer(name, DnsRecordType.TXT, text);
                return true;

            case DnsRecordType.CAA or DnsRecordType.SOA when RecordText(data) is { } value:
                answer = new DnsAnswer(name, (DnsRecordType)typeCode, value);
                return true;

            case DnsRecordType.MX:
                // "10 mail.example.com." – preference then exchange.
                var parts = data.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 2 && ushort.TryParse(parts[0], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var preference)
                    && parts[1] == NullMx)
                {
                    answer = new DnsAnswer(name, DnsRecordType.MX, NullMx, preference);
                    return true;
                }

                if (parts.Length == 2 && ushort.TryParse(parts[0], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out preference)
                    && DomainName.TryNormalize(parts[1], out var exchange))
                {
                    answer = new DnsAnswer(name, DnsRecordType.MX, exchange, preference);
                    return true;
                }

                return false;

            default:
                return false;
        }
    }

    /// <summary>
    /// A DNS name as returned by a resolver: a normal domain name, or a service name with underscore labels
    /// (_dmarc.example.com, selector1._domainkey.example.com, _mta-sts.example.com). Lower-case ASCII only.
    /// </summary>
    internal static bool TryName(string? raw, out string name)
    {
        if (DomainName.TryNormalize(raw, out var normal))
        {
            name = normal;
            return true;
        }

        name = string.Empty;
        var value = raw?.Trim().TrimEnd('.').ToLowerInvariant();
        if (string.IsNullOrEmpty(value) || value.Length > DomainName.MaxLength)
        {
            return false;
        }

        var labels = value.Split('.');
        if (labels.Length < 2 || !labels.Any(l => l.StartsWith('_')))
        {
            return false;
        }

        foreach (var label in labels)
        {
            if (label.Length is 0 or > 63 || label[0] == '-' || label[^1] == '-'
                || !label.All(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-' or '_'))
            {
                return false;
            }
        }

        name = value;
        return true;
    }

    /// <summary>
    /// TXT data as one string: resolvers return either the plain text or one or more quoted character-strings
    /// ("v=DKIM1; k=rsa; " "p=MIIB…") that belong together. Control characters are removed; over-long values dropped.
    /// </summary>
    internal static string? ReadText(string? data)
    {
        if (string.IsNullOrEmpty(data))
        {
            return null;
        }

        var trimmed = data.Trim();
        string text;
        if (trimmed.StartsWith('"'))
        {
            var builder = new System.Text.StringBuilder();
            var inside = false;
            for (var i = 0; i < trimmed.Length; i++)
            {
                var c = trimmed[i];
                if (c == '\\' && inside && i + 1 < trimmed.Length)
                {
                    builder.Append(trimmed[++i]);
                }
                else if (c == '"')
                {
                    inside = !inside;
                }
                else if (inside)
                {
                    builder.Append(c);
                }
            }

            text = builder.ToString();
        }
        else
        {
            text = trimmed;
        }

        text = new string(text.Where(c => !char.IsControl(c)).ToArray());
        return text.Length is 0 or > MaxTextLength ? null : text;
    }

    /// <summary>
    /// CAA or SOA data as shown by the resolver ("0 issue \"letsencrypt.org\"", "ns1.bank.in. admin.bank.in. 2026…"):
    /// printable characters only, trimmed, at most <see cref="MaxRecordTextLength"/>; null otherwise.
    /// </summary>
    internal static string? RecordText(string? data)
    {
        if (string.IsNullOrWhiteSpace(data))
        {
            return null;
        }

        var text = new string(data.Where(c => !char.IsControl(c)).ToArray()).Trim();
        return text.Length is 0 or > MaxRecordTextLength ? null : text;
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