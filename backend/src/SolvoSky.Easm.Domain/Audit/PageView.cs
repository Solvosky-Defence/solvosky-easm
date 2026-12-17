using SolvoSky.Easm.Domain.Common;

namespace SolvoSky.Easm.Domain.Audit;

/// <summary>
/// A workspace page a user opened (Users → Activity). Kept apart from the append-only audit log because page views
/// are not changes and are deleted after the retention period (default 1 year) and with the organisation's data.
/// </summary>
public sealed class PageView : Entity, ITenantOwned
{
    public const int PathMaxLength = 300;
    public const int TitleMaxLength = 100;

    private PageView()
    {
    }

    public Guid OrganizationId { get; private set; }

    public Guid UserId { get; private set; }

    /// <summary>Workspace path, e.g. /app/findings (validated by the API, never a full URL or query string).</summary>
    public string Path { get; private set; } = string.Empty;

    /// <summary>Page title as the user saw it, e.g. "Findings" (plain text).</summary>
    public string Title { get; private set; } = string.Empty;

    public string? IpAddress { get; private set; }

    public DateTimeOffset ViewedAt { get; private set; }

    public static PageView Record(Guid organizationId, Guid userId, string path, string title, string? ipAddress, DateTimeOffset now)
    {
        if (organizationId == Guid.Empty || userId == Guid.Empty)
        {
            throw new ArgumentException("Organisation and user are required.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        var cleanPath = path.Trim();
        var cleanTitle = new string(title.Where(c => !char.IsControl(c)).ToArray()).Trim();
        if (cleanPath.Length > PathMaxLength || cleanTitle.Length is 0 or > TitleMaxLength)
        {
            throw new ArgumentException("Path or title is too long.");
        }

        return new PageView
        {
            OrganizationId = organizationId,
            UserId = userId,
            Path = cleanPath,
            Title = cleanTitle,
            IpAddress = AuditEntry.NormalizeIp(ipAddress),
            ViewedAt = now,
        };
    }
}
