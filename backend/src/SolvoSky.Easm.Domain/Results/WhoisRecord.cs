using SolvoSky.Easm.Domain.Common;

namespace SolvoSky.Easm.Domain.Results;

public enum WhoisSource
{
    /// <summary>RDAP (RFC 9082/9083) from the registry found in the IANA bootstrap file.</summary>
    Rdap,

    /// <summary>Classic WHOIS on port 43, only for registries without RDAP.</summary>
    Whois,
}

/// <summary>Registration data as read from the authoritative source in one lookup (no guesses, no defaults).</summary>
public sealed record WhoisSnapshot(
    WhoisSource Source,
    string Server,
    string? Registrar,
    string? RegistrarIanaId,
    DateTimeOffset? RegisteredAt,
    DateTimeOffset? RegistryUpdatedAt,
    DateTimeOffset? ExpiresAt,
    IReadOnlyList<string> StatusCodes,
    IReadOnlyList<string> NameServers,
    bool? PrivacyEnabled,
    bool? DnssecSigned);

/// <summary>What changed compared with the previously stored record.</summary>
public sealed record WhoisChanges(bool IsFirst, bool RegistrarChanged, bool NameServersChanged, string? PreviousRegistrar, IReadOnlyList<string> PreviousNameServers);

/// <summary>
/// Current registration data of one verified domain (SRS FR-AS-WH). One row per domain asset; every lookup
/// replaces the data, and the previous registrar / name servers are kept so a change can be shown and alerted.
/// </summary>
public sealed class WhoisRecord : Entity, ITenantOwned
{
    public const int DomainMaxLength = 253;
    public const int ServerMaxLength = 200;
    public const int RegistrarMaxLength = 200;
    public const int IanaIdMaxLength = 20;
    public const int MaxListItems = 20;
    public const int ListItemMaxLength = 253;

    private WhoisRecord()
    {
    }

    public Guid OrganizationId { get; private set; }

    public Guid AssetId { get; private set; }

    public string Domain { get; private set; } = string.Empty;

    public WhoisSource Source { get; private set; }

    public string Server { get; private set; } = string.Empty;

    public string? Registrar { get; private set; }

    public string? RegistrarIanaId { get; private set; }

    public DateTimeOffset? RegisteredAt { get; private set; }

    public DateTimeOffset? RegistryUpdatedAt { get; private set; }

    public DateTimeOffset? ExpiresAt { get; private set; }

    /// <summary>EPP status codes in camelCase, e.g. clientTransferProhibited.</summary>
    public List<string> StatusCodes { get; private set; } = [];

    public List<string> NameServers { get; private set; } = [];

    /// <summary>Registrant details hidden (privacy service or GDPR redaction). Null = could not be determined.</summary>
    public bool? PrivacyEnabled { get; private set; }

    public bool? DnssecSigned { get; private set; }

    public DateTimeOffset FetchedAt { get; private set; }

    public string? PreviousRegistrar { get; private set; }

    public List<string> PreviousNameServers { get; private set; } = [];

    public DateTimeOffset? RegistrarChangedAt { get; private set; }

    public DateTimeOffset? NameServersChangedAt { get; private set; }

    public bool HasTransferLock => StatusCodes.Contains("clientTransferProhibited", StringComparer.Ordinal)
        || StatusCodes.Contains("serverTransferProhibited", StringComparer.Ordinal);

    public static WhoisRecord Create(Guid organizationId, Guid assetId, string domain)
    {
        if (organizationId == Guid.Empty || assetId == Guid.Empty)
        {
            throw new ArgumentException("Organisation and asset are required.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(domain);
        return new WhoisRecord { OrganizationId = organizationId, AssetId = assetId, Domain = domain };
    }

    /// <summary>Stores a fresh lookup and reports what changed. An empty previous value never counts as a change.</summary>
    public WhoisChanges Apply(WhoisSnapshot snapshot, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        var isFirst = FetchedAt == default;
        var registrar = Clip(snapshot.Registrar, RegistrarMaxLength);
        var nameServers = CleanList(snapshot.NameServers);

        var registrarChanged = !isFirst && Registrar is not null && registrar is not null
            && !string.Equals(Registrar, registrar, StringComparison.OrdinalIgnoreCase);
        var nameServersChanged = !isFirst && NameServers.Count > 0 && nameServers.Count > 0
            && !NameServers.SequenceEqual(nameServers, StringComparer.Ordinal);

        var changes = new WhoisChanges(isFirst, registrarChanged, nameServersChanged, Registrar, NameServers.ToList());
        if (registrarChanged)
        {
            PreviousRegistrar = Registrar;
            RegistrarChangedAt = now;
        }

        if (nameServersChanged)
        {
            PreviousNameServers = NameServers.ToList();
            NameServersChangedAt = now;
        }

        Source = snapshot.Source;
        Server = Clip(snapshot.Server, ServerMaxLength) ?? string.Empty;
        Registrar = registrar;
        RegistrarIanaId = Clip(snapshot.RegistrarIanaId, IanaIdMaxLength);
        RegisteredAt = snapshot.RegisteredAt;
        RegistryUpdatedAt = snapshot.RegistryUpdatedAt;
        ExpiresAt = snapshot.ExpiresAt;
        StatusCodes = CleanList(snapshot.StatusCodes);
        NameServers = nameServers;
        PrivacyEnabled = snapshot.PrivacyEnabled;
        DnssecSigned = snapshot.DnssecSigned;
        FetchedAt = now;
        return changes;
    }

    /// <summary>
    /// Whole days until expiry, both dates taken in the same calendar (<paramref name="utcOffset"/>, India = +05:30);
    /// 0 = expires today, negative = expired.
    /// </summary>
    public int? RemainingDays(DateOnly today, TimeSpan utcOffset) =>
        ExpiresAt is { } expires ? DateOnly.FromDateTime(expires.ToOffset(utcOffset).DateTime).DayNumber - today.DayNumber : null;

    private static List<string> CleanList(IEnumerable<string> values) =>
        values.Where(v => !string.IsNullOrWhiteSpace(v))
            .Select(v => v.Trim())
            .Where(v => v.Length <= ListItemMaxLength)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .Take(MaxListItems)
            .ToList();

    private static string? Clip(string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        return trimmed.Length > max ? trimmed[..max] : trimmed;
    }
}
