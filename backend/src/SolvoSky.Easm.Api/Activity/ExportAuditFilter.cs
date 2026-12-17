using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

using SolvoSky.Easm.Api.Common;
using SolvoSky.Easm.Application.Activity;
using SolvoSky.Easm.Application.Findings;

namespace SolvoSky.Easm.Api.Activity;

/// <summary>
/// Writes "report exported" to the organisation's audit log after a download endpoint (marked with
/// <see cref="ExportRateLimitAttribute"/>) returned a file. Only the path and format are recorded, never the filters'
/// values beyond that, and nothing for failed requests or outside an organisation (CPanel exports).
/// </summary>
internal sealed class ExportAuditFilter(IActivityLog activityLog) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);
        var executed = await next();

        var isExport = context.ActionDescriptor.EndpointMetadata.OfType<ExportRateLimitAttribute>().Any();
        if (!isExport || executed.Exception is not null || executed.Result is not FileResult)
        {
            return;
        }

        var request = context.HttpContext.Request;
        // Exports of ticked rows are POSTs: the format is in the body, and the summary says it was a selection.
        var selection = context.ActionArguments.Values.FirstOrDefault(a => a is SelectedFindingsRequest or SelectedFindingsExportRequest);
        var format = selection is SelectedFindingsExportRequest body ? body.Format.ToString() : request.Query["format"].ToString();
        var summary = ExportSummary(request.Path.Value, format);
        await activityLog.RecordAsync(
            ActivityActions.ReportExported,
            selection is null ? summary : $"{summary} · selected rows",
            "report",
            context.HttpContext.RequestAborted);
    }

    /// <summary>"Exported /api/v1/findings/export (PDF)" – the format defaults to CSV.</summary>
    public static string ExportSummary(string? path, string? format)
    {
        var shown = string.IsNullOrWhiteSpace(format) ? "CSV" : format.Trim().ToUpperInvariant();
        if (shown is not ("CSV" or "PDF"))
        {
            shown = "CSV";
        }

        var clean = string.IsNullOrWhiteSpace(path) ? "export" : path.Trim();
        return $"Exported {(clean.Length > 200 ? clean[..200] : clean)} ({shown})";
    }
}