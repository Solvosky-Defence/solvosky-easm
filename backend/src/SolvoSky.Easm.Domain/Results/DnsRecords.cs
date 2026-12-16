using System.Text.Json;

namespace SolvoSky.Easm.Domain.Results;

/// <summary>
/// One DNS record of a host as resolved during a scan. <see cref="Name"/> is "@" for the host itself, otherwise the
/// part in front of it ("www" for www.bank.in). <see cref="Ttl"/> is in seconds, null when the resolver gave none.
/// </summary>
public sealed record DnsRecordEntry(string Type, string Name, string Value, int? Ttl);

/// <summary>
/// The DNS records kept for a host (pure, unit-tested): only the known record types, short printable values, at most
/// <see cref="MaxRecords"/>, duplicates removed and in a stable order. Stored as JSON on the asset.
/// </summary>
public static class DnsRecordSet
{
    public const int MaxRecords = 200;
    public const int NameMaxLength = 253;
    public const int ValueMaxLength = 1024;

    /// <summary>Record types collected, in the order they are shown.</summary>
    public static readonly IReadOnlyList<string> Types = ["A", "AAAA", "MX", "CNAME", "NS", "TXT", "CAA", "SOA"];

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Cleans the records and writes them as JSON.</summary>
    public static string Serialize(IEnumerable<DnsRecordEntry> records) => JsonSerializer.Serialize(Clean(records), Json);

    /// <summary>Reads stored JSON back; anything unreadable gives no records (and is cleaned again).</summary>
    public static IReadOnlyList<DnsRecordEntry> Deserialize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            return Clean(JsonSerializer.Deserialize<List<DnsRecordEntry>>(json, Json) ?? []);
        }
        catch (JsonException)
        {
            return [];
        }
    }

    public static IReadOnlyList<DnsRecordEntry> Clean(IEnumerable<DnsRecordEntry?> records)
    {
        ArgumentNullException.ThrowIfNull(records);
        return records
            .OfType<DnsRecordEntry>()
            .Where(r => Types.Contains(r.Type, StringComparer.Ordinal))
            .Select(r => r with
            {
                Name = Printable(r.Name, NameMaxLength) ?? "@",
                Value = Printable(r.Value, ValueMaxLength) ?? string.Empty,
                Ttl = r.Ttl is >= 0 ? r.Ttl : null,
            })
            .Where(r => r.Value.Length > 0)
            .DistinctBy(r => (r.Type, r.Name, r.Value))
            .OrderBy(r => Order(r.Type))
            .ThenBy(r => r.Name == "@" ? 0 : 1)
            .ThenBy(r => r.Name, StringComparer.Ordinal)
            .ThenBy(r => r.Value, StringComparer.Ordinal)
            .Take(MaxRecords)
            .ToList();
    }

    private static int Order(string type)
    {
        for (var i = 0; i < Types.Count; i++)
        {
            if (string.Equals(Types[i], type, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return Types.Count;
    }

    /// <summary>Printable text only (no control characters), trimmed; null when empty or too long.</summary>
    private static string? Printable(string? value, int max)
    {
        if (value is null)
        {
            return null;
        }

        var text = new string(value.Where(c => !char.IsControl(c)).ToArray()).Trim();
        return text.Length is 0 || text.Length > max ? null : text;
    }
}