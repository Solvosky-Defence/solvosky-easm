using SolvoSky.Easm.Domain.Common;

namespace SolvoSky.Easm.Domain.Operations;

public enum TakedownPriority
{
    Critical,
    High,
    Medium,
    Low,
}

/// <summary>Takedown workflow (SRS 5.5.4 / FR-ADM-TKD-01).</summary>
public enum TakedownStatus
{
    SubmittedToHost,
    InReview,
    TakenDown,
    Rejected,
}

/// <summary>
/// A request to remove an abusive target (phishing site, rogue app, fake profile …) for an organisation.
/// The target URL is stored as text and never fetched or opened by the platform.
/// </summary>
public sealed class Takedown : Entity, ITenantOwned
{
    public const int ReferenceMaxLength = 20;
    public const int TitleMaxLength = 150;
    public const int VectorMaxLength = 100;
    public const int TargetMaxLength = 2000;
    public const int NoteMaxLength = 1000;

    private Takedown()
    {
    }

    public Guid OrganizationId { get; private set; }

    /// <summary>Case reference, e.g. TKD-2026-088.</summary>
    public string Reference { get; private set; } = string.Empty;

    public string Title { get; private set; } = string.Empty;

    /// <summary>How the target was found / what kind of abuse, e.g. "Rogue app detection".</summary>
    public string Vector { get; private set; } = string.Empty;

    public string TargetUrl { get; private set; } = string.Empty;

    public TakedownPriority Priority { get; private set; }

    public TakedownStatus Status { get; private set; }

    public DateOnly FiledOn { get; private set; }

    public DateOnly DueOn { get; private set; }

    public string? LatestNote { get; private set; }

    public DateTimeOffset? ResolvedAt { get; private set; }

    public static Takedown File(
        Guid organizationId,
        string reference,
        string title,
        string vector,
        string targetUrl,
        TakedownPriority priority,
        DateOnly filedOn,
        DateOnly dueOn)
    {
        if (organizationId == Guid.Empty)
        {
            throw new ArgumentException("An organisation is required.", nameof(organizationId));
        }

        if (dueOn < filedOn)
        {
            throw new ArgumentException("The due date cannot be before the filing date.", nameof(dueOn));
        }

        return new Takedown
        {
            OrganizationId = organizationId,
            Reference = Required(reference, ReferenceMaxLength),
            Title = Required(title, TitleMaxLength),
            Vector = Required(vector, VectorMaxLength),
            TargetUrl = Required(targetUrl, TargetMaxLength),
            Priority = priority,
            Status = TakedownStatus.SubmittedToHost,
            FiledOn = filedOn,
            DueOn = dueOn,
        };
    }

    public void ChangeStatus(TakedownStatus status, string? note, DateTimeOffset now)
    {
        Status = status;
        ResolvedAt = status is TakedownStatus.TakenDown or TakedownStatus.Rejected ? now : null;
        var cleaned = note?.Trim();
        if (!string.IsNullOrEmpty(cleaned))
        {
            LatestNote = cleaned.Length > NoteMaxLength ? cleaned[..NoteMaxLength] : cleaned;
        }
    }

    private static string Required(string value, int max)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        if (trimmed.Length is 0 || trimmed.Length > max || trimmed.Any(char.IsControl))
        {
            throw new ArgumentException($"A value of 1–{max} characters without control characters is required.");
        }

        return trimmed;
    }
}