using System.Text.RegularExpressions;

using FluentValidation;

using SolvoSky.Easm.Application.Common.Validation;
using SolvoSky.Easm.Application.Workspace;

namespace SolvoSky.Easm.Application.Activity;

/// <summary>
/// Records things that are not a change of data: a report downloaded (audit log) and a page opened in the workspace
/// (page views, kept for the retention period). User, organisation and client address come from the request.
/// </summary>
public interface IActivityLog
{
    /// <summary>Records the event for the signed-in organisation user; does nothing outside an organisation.</summary>
    Task RecordAsync(string action, string summary, string? targetType, CancellationToken cancellationToken);

    /// <summary>
    /// Records a page view, unless the same user already opened the same page within
    /// <see cref="PageViews.RepeatWindow"/> (reloads and quick back-and-forth are one view).
    /// </summary>
    Task RecordPageViewAsync(string path, string title, CancellationToken cancellationToken);
}

/// <summary>Audit actions written here and by the handlers that the Activity tab understands.</summary>
public static class ActivityActions
{
    /// <summary>Activity rows built from page views (not stored in the audit log).</summary>
    public const string PageViewed = "page.viewed";
    public const string ReportExported = "report.exported";
}

/// <summary><c>POST /activity/page-views</c>: a workspace page the user opened (path and its title).</summary>
public sealed record PageViewRequest(string Path, string Title);

public sealed partial class PageViewRequestValidator : AbstractValidator<PageViewRequest>
{
    public PageViewRequestValidator()
    {
        RuleFor(x => x.Path)
            .NotEmpty()
            .MaximumLength(Domain.Audit.PageView.PathMaxLength)
            .Matches(PathPattern())
            .Must(path => path is null || !path.Split('/').Any(segment => segment is "." or ".."))
            .WithMessage("Path must be a workspace page such as /app/findings.");
        RuleFor(x => x.Title).NotEmpty().SafeText(Domain.Audit.PageView.TitleMaxLength);
    }

    /// <summary>Only workspace pages: /app followed by up to 6 plain segments (no query string, no fragments).</summary>
    [GeneratedRegex("^/app(?:/[A-Za-z0-9._~-]{1,100}){0,6}/?$", RegexOptions.CultureInvariant)]
    private static partial Regex PathPattern();
}

public static class PageViews
{
    public static readonly TimeSpan RepeatWindow = TimeSpan.FromMinutes(1);
}

/// <summary>Records a page the signed-in organisation user opened (Super Admins outside a workspace are skipped).</summary>
public sealed class RecordPageViewHandler(WorkspaceContext context, IActivityLog log)
{
    public Task HandleAsync(PageViewRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        context.RequireOrganizationId();
        return log.RecordPageViewAsync(request.Path.Trim(), request.Title.Trim(), cancellationToken);
    }
}