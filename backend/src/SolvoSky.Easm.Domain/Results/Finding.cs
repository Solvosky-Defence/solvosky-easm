using SolvoSky.Easm.Domain.Common;

namespace SolvoSky.Easm.Domain.Results;

/// <summary>
/// Severity, the same four levels in every module: Critical, High, Medium, Low. Stored as a number so sorting by
/// severity is a plain ORDER BY. (Value 0 was "Info" until 2026-12-03; such rows were moved to Low.)
/// </summary>
public enum FindingSeverity
{
    Low = 1,
    Medium = 2,
    High = 3,
    Critical = 4,
}

public enum FindingStatus
{
    Open,
    Fixed,
    AcceptedRisk,
    FalsePositive,
}

public enum FindingEventKind
{
    Created,
    SeverityChanged,
    StatusChanged,
    Comment,
    Reopened,
    AutoResolved,

    /// <summary>The finding was given to a person (or unassigned); the text names the new assignee.</summary>
    Assigned,
}

/// <summary>A change caused by a scan, to be written to the finding's history.</summary>
public sealed record FindingChange(FindingEventKind Kind, string? From, string? To, string? Text);

/// <summary>
/// One row of a module table (SRS FR-FND-01). Identified by a fingerprint (module + sub-module + type + asset),
/// so a re-scan updates the row instead of adding a duplicate. Rules:
/// a decision made by a person (Accept Risk, False Positive) is kept across scans;
/// an open finding not seen in <see cref="AutoResolveAfterMisses"/> scans in a row is resolved automatically;
/// a fixed finding that is seen again is re-opened. Every change is written to <see cref="FindingEvent"/>.
/// </summary>
public sealed class Finding : Entity, ITenantOwned
{
    public const int ReferenceMaxLength = 30;
    public const int CodeMaxLength = 50;
    public const int FingerprintLength = 64;
    public const int TitleMaxLength = 200;
    public const int NoteMaxLength = 200;
    public const int AutoResolveAfterMisses = 2;
    public const int KeyMaxLength = 200;

    /// <summary>Largest evidence document kept per finding (UTF-16 characters of JSON).</summary>
    public const int EvidenceMaxLength = 64 * 1024;

    private Finding()
    {
    }

    public Guid OrganizationId { get; private set; }

    /// <summary>Human reference shown as Alert ID, e.g. AS-SD-2612-0001 (December 2026, first of the organisation).</summary>
    public string Reference { get; private set; } = string.Empty;

    public string ModuleCode { get; private set; } = string.Empty;

    public string SubModuleCode { get; private set; } = string.Empty;

    /// <summary>Finding type code, e.g. subdomain, domain-registration.</summary>
    public string Type { get; private set; } = string.Empty;

    public Guid AssetId { get; private set; }

    /// <summary>
    /// What the finding is about on its asset when one asset can have several findings of the same type, e.g.
    /// "tcp/3389", "CVE-2024-1234", "dmarc-missing". Empty for one-per-asset findings (all AssetScope findings).
    /// </summary>
    public string Key { get; private set; } = string.Empty;

    /// <summary>
    /// Evidence of the last scan as a JSON document (jsonb), shaped by the module, e.g. open port and banner, CVE and
    /// version, mail records. Null when the module keeps its evidence on the asset (AssetScope).
    /// </summary>
    public string? Evidence { get; private set; }

    public string Fingerprint { get; private set; } = string.Empty;

    public string Title { get; private set; } = string.Empty;

    /// <summary>Short reason shown under the asset (worst rule matched); null when nothing is wrong.</summary>
    public string? Note { get; private set; }

    public FindingSeverity Severity { get; private set; }

    public FindingStatus Status { get; private set; }

    public DateTimeOffset FirstSeenAt { get; private set; }

    public DateTimeOffset LastSeenAt { get; private set; }

    public int MissedScans { get; private set; }

    public DateTimeOffset? AutoResolvedAt { get; private set; }

    public DateTimeOffset? StatusChangedAt { get; private set; }

    public Guid? StatusChangedBy { get; private set; }

    /// <summary>Organisation user (Org Admin or Analyst) who works on the finding; null when nobody is assigned.</summary>
    public Guid? AssigneeId { get; private set; }

    public DateTimeOffset? AssignedAt { get; private set; }

    public static Finding Open(
        Guid organizationId,
        string reference,
        string moduleCode,
        string subModuleCode,
        string type,
        Guid assetId,
        string fingerprint,
        string title,
        string? note,
        FindingSeverity severity,
        DateTimeOffset now,
        string? key = null)
    {
        if (organizationId == Guid.Empty || assetId == Guid.Empty)
        {
            throw new ArgumentException("Organisation and asset are required.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(reference);
        ArgumentException.ThrowIfNullOrWhiteSpace(moduleCode);
        ArgumentException.ThrowIfNullOrWhiteSpace(subModuleCode);
        ArgumentException.ThrowIfNullOrWhiteSpace(type);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        if (fingerprint is not { Length: FingerprintLength })
        {
            throw new ArgumentException("A SHA-256 fingerprint is required.", nameof(fingerprint));
        }

        return new Finding
        {
            OrganizationId = organizationId,
            Reference = reference,
            ModuleCode = moduleCode,
            SubModuleCode = subModuleCode,
            Type = type,
            AssetId = assetId,
            Key = NormalizeKey(key),
            Fingerprint = fingerprint,
            Title = Clip(title, TitleMaxLength)!,
            Note = Clip(note, NoteMaxLength),
            Severity = severity,
            Status = FindingStatus.Open,
            FirstSeenAt = now,
            LastSeenAt = now,
        };
    }

    /// <summary>The scan saw the issue again. Returns the history entries to write.</summary>
    public IReadOnlyList<FindingChange> Observe(string title, string? note, FindingSeverity severity, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        var changes = new List<FindingChange>();

        if (severity != Severity)
        {
            changes.Add(new FindingChange(FindingEventKind.SeverityChanged, Severity.ToString(), severity.ToString(), Clip(note, NoteMaxLength)));
            Severity = severity;
        }

        Title = Clip(title, TitleMaxLength)!;
        Note = Clip(note, NoteMaxLength);
        LastSeenAt = now;
        MissedScans = 0;

        // Fixed (by a person or automatically) but still there: re-open. Accepted risk / false positive stay.
        if (Status == FindingStatus.Fixed)
        {
            changes.Add(new FindingChange(FindingEventKind.Reopened, FindingStatus.Fixed.ToString(), FindingStatus.Open.ToString(), "Seen again by a scan"));
            Status = FindingStatus.Open;
            AutoResolvedAt = null;
            StatusChangedAt = now;
            StatusChangedBy = null;
        }

        return changes;
    }

    /// <summary>The scan did not see the issue. Returns the history entry when the finding was auto-resolved.</summary>
    public FindingChange? ObserveMissing(DateTimeOffset now)
    {
        MissedScans = Math.Min(MissedScans + 1, 1000);
        if (Status != FindingStatus.Open || MissedScans < AutoResolveAfterMisses)
        {
            return null;
        }

        Status = FindingStatus.Fixed;
        AutoResolvedAt = now;
        StatusChangedAt = now;
        StatusChangedBy = null;
        return new FindingChange(FindingEventKind.AutoResolved, FindingStatus.Open.ToString(), FindingStatus.Fixed.ToString(), $"Not seen in {MissedScans} scans in a row");
    }

    /// <summary>
    /// Replaces the evidence with the latest scan's document. The scanner builds it with a JSON serializer (never
    /// from customer text concatenation); oversized documents are refused rather than cut, so stored JSON stays valid.
    /// </summary>
    public void SetEvidence(string? json)
    {
        if (json is { Length: > EvidenceMaxLength })
        {
            throw new ArgumentException($"Evidence is limited to {EvidenceMaxLength} characters.", nameof(json));
        }

        Evidence = string.IsNullOrWhiteSpace(json) ? null : json;
    }

    /// <summary>Finding key as stored: trimmed, lower-case, empty when not used.</summary>
    public static string NormalizeKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return string.Empty;
        }

        var value = key.Trim().ToLowerInvariant();
        if (value.Length > KeyMaxLength || value.Any(char.IsControl))
        {
            throw new ArgumentException($"A finding key is at most {KeyMaxLength} printable characters.", nameof(key));
        }

        return value;
    }

    /// <summary>Triage by a person. Returns false when the status is already the requested one.</summary>
    public bool ChangeStatus(FindingStatus status, Guid userId, DateTimeOffset now)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("A user is required.", nameof(userId));
        }

        if (status == Status)
        {
            return false;
        }

        Status = status;
        AutoResolvedAt = null;
        StatusChangedAt = now;
        StatusChangedBy = userId;
        return true;
    }

    /// <summary>
    /// Gives the finding to <paramref name="assigneeId"/> (null: nobody). The caller checks that the assignee belongs
    /// to the organisation. Returns false when the finding already has that assignee.
    /// </summary>
    public bool Assign(Guid? assigneeId, DateTimeOffset now)
    {
        if (assigneeId == Guid.Empty)
        {
            throw new ArgumentException("Use null to unassign.", nameof(assigneeId));
        }

        if (assigneeId == AssigneeId)
        {
            return false;
        }

        AssigneeId = assigneeId;
        AssignedAt = assigneeId is null ? null : now;
        return true;
    }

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

/// <summary>History and comments of a finding. Append-only (application interceptor + database trigger).</summary>
public sealed class FindingEvent : Entity, ITenantOwned
{
    public const int TextMaxLength = 2000;
    public const int ValueMaxLength = 30;

    private FindingEvent()
    {
    }

    public Guid OrganizationId { get; private set; }

    public Guid FindingId { get; private set; }

    public FindingEventKind Kind { get; private set; }

    /// <summary>The person who acted; null for the scanner.</summary>
    public Guid? ActorId { get; private set; }

    public string? FromValue { get; private set; }

    public string? ToValue { get; private set; }

    /// <summary>Plain text (never rendered as HTML).</summary>
    public string? Text { get; private set; }

    public static FindingEvent For(Finding finding, FindingEventKind kind, Guid? actorId, string? from, string? to, string? text)
    {
        ArgumentNullException.ThrowIfNull(finding);
        return new FindingEvent
        {
            OrganizationId = finding.OrganizationId,
            FindingId = finding.Id,
            Kind = kind,
            ActorId = actorId,
            FromValue = Clip(from, ValueMaxLength),
            ToValue = Clip(to, ValueMaxLength),
            Text = Clip(text, TextMaxLength),
        };
    }

    public static FindingEvent For(Finding finding, FindingChange change) =>
        For(finding, change?.Kind ?? throw new ArgumentNullException(nameof(change)), null, change.From, change.To, change.Text);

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