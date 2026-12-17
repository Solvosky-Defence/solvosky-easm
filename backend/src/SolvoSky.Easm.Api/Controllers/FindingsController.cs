using Asp.Versioning;

using Microsoft.AspNetCore.Mvc;

using SolvoSky.Easm.Api.Common;
using SolvoSky.Easm.Api.Security;
using SolvoSky.Easm.Application.Common.Paging;
using SolvoSky.Easm.Application.Findings;
using SolvoSky.Easm.Application.Findings.Queue;
using SolvoSky.Easm.Application.Workspace;

namespace SolvoSky.Easm.Api.Controllers;

/// <summary>
/// The Findings page (one queue over every module in the subscription: list, summary, export, assignment) and one
/// finding of any module by id: evidence, history, status and comments, plus my organisation's recent scans.
/// Module tables (list, summary, export) are in each module's own controller (Controllers/Modules/…).
/// The organisation comes from the token; the finding's module must be in the subscription (403 module_disabled);
/// another organisation's finding is 404.
/// </summary>
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}")]
public sealed class FindingsController : ApiControllerBase
{
    [HttpGet("findings")]
    [RequirePermission(Permissions.FindingsView)]
    [EndpointSummary("Findings of every subscribed module: search, filters (module, severity, status, assignee, last seen), sort, paging")]
    [ProducesResponseType<PagedResult<FindingQueueItemDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<FindingQueueItemDto>>> List(
        [FromQuery] FindingQueueQuery query,
        [FromServices] ListFindingQueueHandler handler,
        CancellationToken cancellationToken) =>
        Ok(await handler.HandleAsync(query, cancellationToken));

    [HttpGet("findings/summary")]
    [RequirePermission(Permissions.FindingsView)]
    [EndpointSummary("Open findings per severity and module, assigned to me and unassigned")]
    [ProducesResponseType<FindingQueueSummaryDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<FindingQueueSummaryDto>> Summary([FromServices] GetFindingQueueSummaryHandler handler, CancellationToken cancellationToken) =>
        Ok(await handler.HandleAsync(cancellationToken));

    [HttpGet("findings/assignees")]
    [RequirePermission(Permissions.FindingsView)]
    [EndpointSummary("People a finding can be assigned to: active Org Admins and Analysts of my organisation")]
    [ProducesResponseType<IReadOnlyList<FindingAssigneeDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<FindingAssigneeDto>>> Assignees([FromServices] ListFindingAssigneesHandler handler, CancellationToken cancellationToken) =>
        Ok(await handler.HandleAsync(cancellationToken));

    [HttpGet("findings/export")]
    [RequirePermission(Permissions.ReportsGenerate)]
    [ExportRateLimit]
    [EndpointSummary("CSV or PDF of the findings with the current filters (formula-injection safe, up to 10,000 rows)")]
    [Produces("text/csv", "application/pdf")]
    public async Task<IActionResult> Export(
        [FromQuery] FindingQueueQuery query,
        [FromServices] ExportFindingQueueHandler handler,
        CancellationToken cancellationToken)
    {
        var file = await handler.HandleAsync(query, cancellationToken);
        Response.Headers.CacheControl = "no-store";
        return File(file.Content, file.ContentType, file.FileName);
    }

    [HttpPost("findings/export")]
    [RequirePermission(Permissions.ReportsGenerate)]
    [ExportRateLimit]
    [EndpointSummary("CSV or PDF of the findings ticked on the Findings page (1 to 500)")]
    [Produces("text/csv", "application/pdf")]
    public async Task<IActionResult> ExportSelected(
        [FromBody] SelectedFindingsExportRequest request,
        [FromServices] ExportFindingQueueHandler handler,
        CancellationToken cancellationToken)
    {
        var file = await handler.HandleAsync(new FindingQueueQuery { Ids = request.Ids, Format = request.Format }, cancellationToken);
        Response.Headers.CacheControl = "no-store";
        return File(file.Content, file.ContentType, file.FileName);
    }

    [HttpPost("findings/bulk-status")]
    [RequirePermission(Permissions.FindingsStatusChange)]
    [EndpointSummary("Set Open / Fixed / Accept Risk / False Positive on 1 to 500 findings at once (all or nothing)")]
    [ProducesResponseType<BulkFindingStatusResult>(StatusCodes.Status200OK)]
    public async Task<ActionResult<BulkFindingStatusResult>> BulkStatus(
        [FromBody] BulkFindingStatusRequest request,
        [FromServices] BulkFindingStatusHandler handler,
        CancellationToken cancellationToken) =>
        Ok(await handler.HandleAsync(request, cancellationToken));

    [HttpPut("findings/{id:guid}/assignee")]
    [RequirePermission(Permissions.FindingsAssign)]
    [EndpointSummary("Assign the finding to an Org Admin or Analyst of my organisation, or to nobody (null)")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Assign(
        Guid id,
        [FromBody] AssignFindingRequest request,
        [FromServices] AssignFindingHandler handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(id, request, cancellationToken);
        return NoContent();
    }

    [HttpGet("findings/{id:guid}")]
    [RequirePermission(Permissions.FindingsView)]
    [EndpointSummary("One finding with its evidence (DNS records, HTTP probe or WHOIS record)")]
    [ProducesResponseType<FindingDetailDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<FindingDetailDto>> Get(Guid id, [FromServices] GetFindingHandler handler, CancellationToken cancellationToken) =>
        Ok(await handler.HandleAsync(id, cancellationToken));

    [HttpGet("findings/{id:guid}/events")]
    [RequirePermission(Permissions.FindingsView)]
    [EndpointSummary("History and comments of a finding (oldest first)")]
    [ProducesResponseType<IReadOnlyList<FindingEventDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<FindingEventDto>>> Events(Guid id, [FromServices] ListFindingEventsHandler handler, CancellationToken cancellationToken) =>
        Ok(await handler.HandleAsync(id, cancellationToken));

    [HttpGet("findings/{id:guid}/history")]
    [RequirePermission(Permissions.FindingsView)]
    [EndpointSummary("Data history: scans that saw the finding, its latest evidence and every change of its asset (newest first, 1-year retention)")]
    [ProducesResponseType<FindingHistoryDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<FindingHistoryDto>> History(Guid id, [FromServices] GetFindingHistoryHandler handler, CancellationToken cancellationToken) =>
        Ok(await handler.HandleAsync(id, cancellationToken));

    [HttpPost("findings/{id:guid}/status")]
    [RequirePermission(Permissions.FindingsStatusChange)]
    [EndpointSummary("Set Open / Fixed / Accept Risk / False Positive, with an optional comment")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ChangeStatus(
        Guid id,
        [FromBody] ChangeFindingStatusRequest request,
        [FromServices] ChangeFindingStatusHandler handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(id, request, cancellationToken);
        return NoContent();
    }

    [HttpPost("findings/{id:guid}/comments")]
    [RequirePermission(Permissions.FindingsComment)]
    [EndpointSummary("Add a comment (plain text, max 2,000 characters)")]
    [ProducesResponseType<FindingEventDto>(StatusCodes.Status201Created)]
    public async Task<IActionResult> AddComment(
        Guid id,
        [FromBody] AddFindingCommentRequest request,
        [FromServices] AddFindingCommentHandler handler,
        CancellationToken cancellationToken) =>
        StatusCode(StatusCodes.Status201Created, await handler.HandleAsync(id, request, cancellationToken));

    [HttpGet("scans")]
    [RequirePermission(Permissions.FindingsView)]
    [EndpointSummary("Last scans of my organisation, optionally for one module (\"Last scanned\" on the page)")]
    [ProducesResponseType<IReadOnlyList<ScanBriefDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ScanBriefDto>>> Scans(
        [FromQuery(Name = "module")] string? moduleCode,
        [FromServices] ListRecentScansHandler handler,
        CancellationToken cancellationToken) =>
        Ok(await handler.HandleAsync(moduleCode, cancellationToken));
}