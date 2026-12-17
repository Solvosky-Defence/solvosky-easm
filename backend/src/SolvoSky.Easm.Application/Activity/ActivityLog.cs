using FluentValidation;

using SolvoSky.Easm.Domain.Audit;

namespace SolvoSky.Easm.Application.Activity;

/// <summary>
/// Records things that are not a change of data: a report downloaded (audit log) and what a person did on the
/// workspace screen – pages opened and controls clicked (UI events, kept for the retention period). User,
/// organisation and client address always come from the request, never from the browser.
/// </summary>
public interface IActivityLog
{
    /// <summary>Records the event for the signed-in organisation user; does nothing outside an organisation.</summary>
    Task RecordAsync(string action, string summary, string? targetType, CancellationToken cancellationToken);

    /// <summary>
    /// Records a page view, unless the same user already opened the same page within
    /// <see cref="UiActivity.RepeatWindow"/> (reloads and quick back-and-forth are one view).
    /// </summary>
    Task RecordPageViewAsync(string path, string title, CancellationToken cancellationToken);

    /// <summary>Records a batch of clicks (already validated) for the signed-in organisation user.</summary>
    Task RecordClicksAsync(IReadOnlyList<ClickEvent> clicks, CancellationToken cancellationToken);
}

/// <summary>Audit actions written here and by the handlers that the activity log understands.</summary>
public static class ActivityActions
{
    /// <summary>Activity rows built from UI events (not stored in the audit log).</summary>
    public const string PageViewed = "page.viewed";
    public const string Clicked = "ui.clicked";
    public const string ReportExported = "report.exported";
}

public static class UiActivity
{
    public static readonly TimeSpan RepeatWindow = TimeSpan.FromMinutes(1);

    /// <summary>Clicks accepted in one request (the browser sends them in small batches).</summary>
    public const int MaxClicksPerBatch = 25;
}

/// <summary><c>POST /activity/page-views</c>: a workspace page the user opened (path and its title).</summary>
public sealed record PageViewRequest(string Path, string Title);

/// <summary>One click: the page it happened on and the visible label of the control (never field values).</summary>
public sealed record ClickEvent(string Path, string Title, string Label);

/// <summary><c>POST /activity/clicks</c>: clicks since the last batch.</summary>
public sealed record ClickBatchRequest(IReadOnlyList<ClickEvent> Clicks);

public sealed class PageViewRequestValidator : AbstractValidator<PageViewRequest>
{
    public PageViewRequestValidator()
    {
        RuleFor(x => x.Path).WorkspacePath();
        RuleFor(x => x.Title).ScreenText(UiEvent.TitleMaxLength);
    }
}

public sealed class ClickBatchRequestValidator : AbstractValidator<ClickBatchRequest>
{
    public ClickBatchRequestValidator()
    {
        RuleFor(x => x.Clicks)
            .NotEmpty()
            .Must(c => c is null || c.Count <= UiActivity.MaxClicksPerBatch)
            .WithMessage($"Send at most {UiActivity.MaxClicksPerBatch} clicks at a time.");
        RuleForEach(x => x.Clicks).ChildRules(click =>
        {
            click.RuleFor(c => c.Path).WorkspacePath();
            click.RuleFor(c => c.Title).ScreenText(UiEvent.TitleMaxLength);
            click.RuleFor(c => c.Label).ScreenText(UiEvent.LabelMaxLength);
        });
    }
}

/// <summary>Records a page the signed-in organisation user opened (Super Admins outside a workspace are refused).</summary>
public sealed class RecordPageViewHandler(Workspace.WorkspaceContext context, IActivityLog log)
{
    public Task HandleAsync(PageViewRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        context.RequireOrganizationId();
        return log.RecordPageViewAsync(request.Path.Trim(), request.Title.Trim(), cancellationToken);
    }
}

/// <summary>Records clicks of the signed-in organisation user.</summary>
public sealed class RecordClicksHandler(Workspace.WorkspaceContext context, IActivityLog log)
{
    public Task HandleAsync(ClickBatchRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        context.RequireOrganizationId();
        var clicks = request.Clicks
            .Select(c => new ClickEvent(c.Path.Trim(), c.Title.Trim(), c.Label.Trim()))
            .ToList();
        return log.RecordClicksAsync(clicks, cancellationToken);
    }
}