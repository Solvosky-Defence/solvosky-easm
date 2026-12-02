using SolvoSky.Easm.Domain.Common;

namespace SolvoSky.Easm.Domain.Scope;

/// <summary>Ownership verification of an identifier (SRS FR-ADM-IDN-02). Only verified identifiers are scanned.</summary>
public enum VerificationStatus
{
    Pending,
    Verified,
    Rejected,
}

/// <summary>
/// Something an organisation asks us to monitor: a domain, IP address, app link, VIP e-mail, keyword, BIN …
/// (type codes and validation rules come from the identifier-type catalogue). Removing hides it (soft delete)
/// so findings and history stay explainable.
/// </summary>
public sealed class Identifier : Entity, ITenantOwned, ISoftDeletable
{
    public const int TypeCodeMaxLength = 50;
    public const int ValueMaxLength = 300;
    public const int NoteMaxLength = 500;

    private Identifier()
    {
    }

    private Identifier(Guid organizationId, string typeCode, string value)
    {
        OrganizationId = organizationId;
        TypeCode = typeCode;
        Value = value;
        Status = VerificationStatus.Pending;
    }

    public Guid OrganizationId { get; private set; }

    public string TypeCode { get; private set; } = string.Empty;

    /// <summary>Normalised value (validated against the type's rule before it gets here).</summary>
    public string Value { get; private set; } = string.Empty;

    public VerificationStatus Status { get; private set; }

    public Guid? ReviewedBy { get; private set; }

    public DateTimeOffset? ReviewedAt { get; private set; }

    /// <summary>Approval note (e.g. reference to a Power of Attorney) or rejection reason.</summary>
    public string? ReviewNote { get; private set; }

    public DateTimeOffset? LastScannedAt { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public static Identifier Submit(Guid organizationId, string typeCode, string normalisedValue)
    {
        if (organizationId == Guid.Empty)
        {
            throw new ArgumentException("An organisation is required.", nameof(organizationId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(typeCode);
        ArgumentException.ThrowIfNullOrWhiteSpace(normalisedValue);
        if (typeCode.Length > TypeCodeMaxLength || normalisedValue.Length > ValueMaxLength)
        {
            throw new ArgumentException("Identifier type or value is too long.");
        }

        return new Identifier(organizationId, typeCode, normalisedValue);
    }

    public void Approve(Guid reviewerId, DateTimeOffset now, string? note)
    {
        Status = VerificationStatus.Verified;
        ReviewedBy = reviewerId;
        ReviewedAt = now;
        ReviewNote = Clean(note);
    }

    /// <summary>Keeps the identifier Pending with a note saying why a person has to look at it.</summary>
    public void FlagForReview(string note)
    {
        Status = VerificationStatus.Pending;
        ReviewNote = Clean(note) ?? throw new ArgumentException("A note is required.", nameof(note));
    }

    /// <summary>A reason is required when rejecting (SRS FR-ADM-IDN-02).</summary>
    public void Reject(Guid reviewerId, DateTimeOffset now, string reason)
    {
        ReviewNote = Clean(reason) ?? throw new ArgumentException("A reason is required.", nameof(reason));
        Status = VerificationStatus.Rejected;
        ReviewedBy = reviewerId;
        ReviewedAt = now;
    }

    private static string? Clean(string? text)
    {
        var value = text?.Trim();
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        return value.Length > NoteMaxLength ? value[..NoteMaxLength] : value;
    }
}