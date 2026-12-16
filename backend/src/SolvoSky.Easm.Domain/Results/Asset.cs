using SolvoSky.Easm.Domain.Common;

namespace SolvoSky.Easm.Domain.Results;

public enum AssetKind
{
    /// <summary>A verified registrable domain from the Watch List.</summary>
    Domain,

    /// <summary>A name under a verified domain, found by passive discovery and proven by live DNS.</summary>
    Subdomain,

    // Added for the next modules (stored as text, so adding values never changes existing rows).

    /// <summary>An IPv4 or IPv6 address (InfraSight, SurfaceWatch).</summary>
    IpAddress,

    /// <summary>A network service on a host, e.g. 203.0.113.5:443/tcp (SurfaceWatch).</summary>
    Service,

    /// <summary>A domain checked for e-mail security: SPF, DKIM, DMARC, MX (MailShield).</summary>
    MailDomain,

    /// <summary>A web address (BrandGuard, VulnIntel).</summary>
    Url,

    /// <summary>A TLS certificate, by SHA-256 fingerprint.</summary>
    Certificate,

    /// <summary>A mobile app or code repository (BrandGuard).</summary>
    Application,
}

public enum AssetState
{
    /// <summary>Found after the organisation's baseline scan; stays New for <see cref="Asset.NewPeriod"/>.</summary>
    New,
    Active,

    /// <summary>Was proven before, but no longer resolves on both resolvers.</summary>
    Inactive,
}

/// <summary>
/// Something discovered on the internet for an organisation (SRS FR-AS-01). A row exists only for a name that was
/// <b>proven</b> by live DNS on two independent resolvers at least once; names seen only in a source (certificate
/// logs etc.) and never resolving are not stored. Evidence (addresses, CNAME chain, HTTP probe) is the last
/// verified observation. Unique per organisation, kind and value.
/// </summary>
public sealed class Asset : Entity, ITenantOwned
{
    public const int ValueMaxLength = 253;
    public const int MaxSources = 10;
    public const int MaxAddresses = 32;
    public const int MaxCnameChain = 8;
    public const int TitleMaxLength = 200;
    public const int ServerMaxLength = 100;
    public const int ErrorMaxLength = 50;
    public static readonly TimeSpan NewPeriod = TimeSpan.FromDays(7);

    private Asset()
    {
    }

    public Guid OrganizationId { get; private set; }

    public AssetKind Kind { get; private set; }

    /// <summary>Normalised name (lower-case, punycode, no trailing dot).</summary>
    public string Value { get; private set; } = string.Empty;

    /// <summary>The verified domain this asset belongs to.</summary>
    public string RootDomain { get; private set; } = string.Empty;

    public Guid? IdentifierId { get; private set; }

    public AssetState State { get; private set; }

    public DateTimeOffset FirstSeenAt { get; private set; }

    /// <summary>Last time the name was proven to resolve.</summary>
    public DateTimeOffset LastSeenAt { get; private set; }

    public DateTimeOffset LastCheckedAt { get; private set; }

    public DateTimeOffset? NewUntil { get; private set; }

    /// <summary>Consecutive scans in which the name did not resolve.</summary>
    public int MissedScans { get; private set; }

    /// <summary>Where the name was found (crt.sh, certspotter, dns …).</summary>
    public List<string> Sources { get; private set; } = [];

    /// <summary>A and AAAA addresses of the last proven resolution (as text).</summary>
    public List<string> Addresses { get; private set; } = [];

    public List<string> CnameChain { get; private set; } = [];

    /// <summary>The name resolves only because the domain has wildcard DNS; it may not be a separate host.</summary>
    public bool IsWildcard { get; private set; }

    /// <summary>The CNAME chain ends in a name that does not exist (NXDOMAIN on both resolvers).</summary>
    public bool DanglingCname { get; private set; }

    /// <summary>At least one address is private, loopback or reserved (published in public DNS).</summary>
    public bool HasNonPublicAddress { get; private set; }

    public int? HttpStatus { get; private set; }

    public int? HttpsStatus { get; private set; }

    /// <summary>Plain HTTP redirects to HTTPS. Null = not probed or no HTTP service.</summary>
    public bool? HttpsRedirect { get; private set; }

    public string? HttpTitle { get; private set; }

    public string? HttpServer { get; private set; }

    public string? ProbeError { get; private set; }

    public DateTimeOffset? ProbedAt { get; private set; }

    /// <summary>Who issued the TLS certificate the host presents (CA organisation, e.g. "DigiCert Inc").</summary>
    public string? TlsIssuer { get; private set; }

    /// <summary>When that certificate expires.</summary>
    public DateTimeOffset? TlsExpiresAt { get; private set; }

    /// <summary>The host's DNS records as JSON (<see cref="DnsRecordSet"/>), null until they were first collected.</summary>
    public string? DnsRecords { get; private set; }

    /// <summary>When the DNS records were last collected.</summary>
    public DateTimeOffset? DnsCheckedAt { get; private set; }

    /// <param name="baseline">First scan of the organisation: everything found is Active, not New.</param>
    public static Asset Discover(Guid organizationId, AssetKind kind, string value, string rootDomain, Guid? identifierId, bool baseline, DateTimeOffset now)
    {
        if (organizationId == Guid.Empty)
        {
            throw new ArgumentException("An organisation is required.", nameof(organizationId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        ArgumentException.ThrowIfNullOrWhiteSpace(rootDomain);
        if (value.Length > ValueMaxLength || rootDomain.Length > ValueMaxLength)
        {
            throw new ArgumentException("Name is too long.");
        }

        return new Asset
        {
            OrganizationId = organizationId,
            Kind = kind,
            Value = value,
            RootDomain = rootDomain,
            IdentifierId = identifierId,
            State = baseline || kind == AssetKind.Domain ? AssetState.Active : AssetState.New,
            NewUntil = baseline || kind == AssetKind.Domain ? null : now.Add(NewPeriod),
            FirstSeenAt = now,
            LastSeenAt = now,
            LastCheckedAt = now,
        };
    }

    /// <summary>The name was proven to resolve in this scan. Returns true when it came back from Inactive.</summary>
    public bool ObserveResolved(
        IEnumerable<string> sources,
        IEnumerable<string> addresses,
        IEnumerable<string> cnameChain,
        bool isWildcard,
        bool danglingCname,
        bool hasNonPublicAddress,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(addresses);
        ArgumentNullException.ThrowIfNull(cnameChain);

        var reappeared = State == AssetState.Inactive;
        Sources = Sources.Concat(sources).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).Take(MaxSources).ToList();
        Addresses = addresses.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).Take(MaxAddresses).ToList();
        CnameChain = cnameChain.Take(MaxCnameChain).ToList();
        IsWildcard = isWildcard;
        DanglingCname = danglingCname;
        HasNonPublicAddress = hasNonPublicAddress;
        LastSeenAt = now;
        LastCheckedAt = now;
        MissedScans = 0;

        if (reappeared)
        {
            State = AssetState.Active;
        }
        else if (State == AssetState.New && NewUntil is { } until && now >= until)
        {
            State = AssetState.Active;
            NewUntil = null;
        }

        return reappeared;
    }

    /// <summary>The name did not resolve on both resolvers in this scan.</summary>
    public void ObserveMissing(DateTimeOffset now)
    {
        MissedScans = Math.Min(MissedScans + 1, 1000);
        LastCheckedAt = now;
        State = AssetState.Inactive;
        NewUntil = null;
        Addresses = [];
        HttpStatus = null;
        HttpsStatus = null;
        HttpsRedirect = null;
        DanglingCname = false;
        HasNonPublicAddress = false;
    }

    public void RecordProbe(int? httpStatus, int? httpsStatus, bool? httpsRedirect, string? title, string? server, string? error, DateTimeOffset now)
    {
        HttpStatus = httpStatus is >= 100 and <= 599 ? httpStatus : null;
        HttpsStatus = httpsStatus is >= 100 and <= 599 ? httpsStatus : null;
        HttpsRedirect = httpsRedirect;
        HttpTitle = Clip(title, TitleMaxLength);
        HttpServer = Clip(server, ServerMaxLength);
        ProbeError = Clip(error, ErrorMaxLength);
        ProbedAt = now;
    }

    /// <summary>Probe skipped (no public address, wildcard or dangling): clear stale results.</summary>
    /// <summary>
    /// Public addresses where a registered domain's website is hosted (WHOIS WatchGuard: the domain itself, else its
    /// www host), used for its location. Does not change the asset's state or sources.
    /// </summary>
    public void ObserveAddresses(IEnumerable<string> addresses, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(addresses);
        Addresses = addresses.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).Take(MaxAddresses).ToList();
        LastCheckedAt = now;
    }

    /// <summary>Stores the DNS records of a fresh lookup (cleaned). Does not change the asset's state or sources.</summary>
    public void ObserveDnsRecords(IEnumerable<DnsRecordEntry> records, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(records);
        DnsRecords = DnsRecordSet.Serialize(records);
        DnsCheckedAt = now;
    }

    /// <summary>
    /// The certificate seen on HTTPS. Only replaced when a certificate was actually presented, so a host that was
    /// briefly unreachable keeps the last known issuer.
    /// </summary>
    public void RecordCertificate(string? issuer, DateTimeOffset? expiresAt)
    {
        if (string.IsNullOrWhiteSpace(issuer))
        {
            return;
        }

        var value = issuer.Trim();
        TlsIssuer = value.Length > ServerMaxLength ? value[..ServerMaxLength] : value;
        TlsExpiresAt = expiresAt;
    }

    public void ClearProbe(string? reason, DateTimeOffset now) => RecordProbe(null, null, null, null, null, reason, now);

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