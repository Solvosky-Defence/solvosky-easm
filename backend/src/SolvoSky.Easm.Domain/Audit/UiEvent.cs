using SolvoSky.Easm.Domain.Common;

namespace SolvoSky.Easm.Domain.Audit;

/// <summary>What a person did in the workspace screen (Audit Log): opened a page, or clicked a control.</summary>
public enum UiEventKind
{
    PageView,
    Click,
}

/// <summary>
/// A page opened or a control clicked in the workspace (Audit Log → Admin / User Activity). Kept apart from the
/// append-only audit log because these are not changes of data: they are deleted after the retention period
/// (default 1 year) and with the organisation's data. Only the page, its title and the control's visible label are
/// kept – never anything typed into a field.
/// </summary>
public sealed class UiEvent : Entity, ITenantOwned
{
    public const int PathMaxLength = 300;
    public const int TitleMaxLength = 100;
    public const int LabelMaxLength = 100;

    private UiEvent()
    {
    }

    public Guid OrganizationId { get; private set; }

    public Guid UserId { get; private set; }

    public UiEventKind Kind { get; private set; }

    /// <summary>Workspace path, e.g. /app/findings (validated by the API, never a full URL or query string).</summary>
    public string Path { get; private set; } = string.Empty;

    /// <summary>Page title as the user saw it, e.g. "Findings" (plain text).</summary>
    public string Title { get; private set; } = string.Empty;

    /// <summary>Visible label of the clicked control, e.g. "Export CSV" (clicks only; plain text).</summary>
    public string? Label { get; private set; }

    public string? IpAddress { get; private set; }

    public DateTimeOffset OccurredAt { get; private set; }

    public static UiEvent PageView(Guid organizationId, Guid userId, string path, string title, string? ipAddress, DateTimeOffset now) =>
        Create(UiEventKind.PageView, organizationId, userId, path, title, null, ipAddress, now);

    public static UiEvent Click(Guid organizationId, Guid userId, string path, string title, string label, string? ipAddress, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        return Create(UiEventKind.Click, organizationId, userId, path, title, label, ipAddress, now);
    }

    private static UiEvent Create(
        UiEventKind kind,
        Guid organizationId,
        Guid userId,
        string path,
        string title,
        string? label,
        string? ipAddress,
        DateTimeOffset now)
    {
        if (organizationId == Guid.Empty || userId == Guid.Empty)
        {
            throw new ArgumentException("Organisation and user are required.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        var cleanPath = path.Trim();
        var cleanTitle = PlainText(title);
        var cleanLabel = label is null ? null : PlainText(label);
        if (cleanPath.Length > PathMaxLength
            || cleanTitle.Length is 0 or > TitleMaxLength
            || cleanLabel is { Length: 0 or > LabelMaxLength })
        {
            throw new ArgumentException("Path, title or label is empty or too long.");
        }

        return new UiEvent
        {
            OrganizationId = organizationId,
            UserId = userId,
            Kind = kind,
            Path = cleanPath,
            Title = cleanTitle,
            Label = cleanLabel,
            IpAddress = AuditEntry.NormalizeIp(ipAddress),
            OccurredAt = now,
        };
    }

    private static string PlainText(string value) => new string(value.Where(c => !char.IsControl(c)).ToArray()).Trim();
}