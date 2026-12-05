using Asp.Versioning;

using Microsoft.AspNetCore.Mvc;

using SolvoSky.Easm.Api.Security;
using SolvoSky.Easm.Application.Findings;
using SolvoSky.Easm.Application.Workspace;

namespace SolvoSky.Easm.Api.Controllers;

/// <summary>
/// One finding of any module, by id: evidence, history, status and comments, plus my organisation's recent scans.
/// Module tables (list, summary, export) are in each module's own controller (Controllers/Modules/…).
/// The organisation comes from the token; the finding's module must be in the subscription (403 module_disabled);
/// another organisation's finding is 404.
/// </summary>
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}")]
public sealed class FindingsController : ApiControllerBase
{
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