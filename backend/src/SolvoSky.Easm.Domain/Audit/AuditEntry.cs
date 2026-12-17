using System.Net;

using SolvoSky.Easm.Domain.Common;

namespace SolvoSky.Easm.Domain.Audit;

/// <summary>
/// One audit-log event (SRS FR-ADM-ACT-01, FR-ADM-ORG-08, SEC-LOG). Append-only: the application role may insert
/// and read but not change or delete rows. The summary is written for people and never contains secrets
/// (passwords, tokens, temporary passwords).
/// </summary>
public sealed class AuditEntry : Entity
{
    public const int ActionMaxLength = 80;
    public const int SummaryMaxLength = 500;
    public const int TargetTypeMaxLength = 50;
    public const int IpAddressMaxLength = 45;

    private AuditEntry()
    {
    }

    public DateTimeOffset OccurredAt { get; private set; }

    /// <summary>User who did it; null for system jobs.</summary>
    public Guid? ActorUserId { get; private set; }

    /// <summary>Organisation the event belongs to; null for platform-level events.</summary>
    public Guid? OrganizationId { get; private set; }

    /// <summary>Stable machine code, e.g. <c>organization.created</c>.</summary>
    public string Action { get; private set; } = string.Empty;

    public string Summary { get; private set; } = string.Empty;

    public string? TargetType { get; private set; }

    public Guid? TargetId { get; private set; }

    /// <summary>Client address of the request that caused the event (canonical form); null for system jobs and older rows.</summary>
    public string? IpAddress { get; private set; }

    public static AuditEntry Record(
        DateTimeOffset now,
        Guid? actorUserId,
        Guid? organizationId,
        string action,
        string summary,
        string? targetType = null,
        Guid? targetId = null,
        string? ipAddress = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(action);
        ArgumentException.ThrowIfNullOrWhiteSpace(summary);

        var cleanSummary = new string(summary.Where(c => !char.IsControl(c)).ToArray()).Trim();
        return new AuditEntry
        {
            OccurredAt = now,
            ActorUserId = actorUserId,
            OrganizationId = organizationId,
            Action = action.Length > ActionMaxLength ? action[..ActionMaxLength] : action,
            Summary = cleanSummary.Length > SummaryMaxLength ? cleanSummary[..SummaryMaxLength] : cleanSummary,
            TargetType = targetType is { Length: > TargetTypeMaxLength } ? targetType[..TargetTypeMaxLength] : targetType,
            TargetId = targetId,
            IpAddress = NormalizeIp(ipAddress),
        };
    }

    /// <summary>A valid IPv4/IPv6 address in canonical form, or null (anything else is never stored).</summary>
    public static string? NormalizeIp(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || !IPAddress.TryParse(value.Trim(), out var address))
        {
            return null;
        }

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        var text = address.ToString();
        return text.Length <= IpAddressMaxLength ? text : null;
    }
}