using Asp.Versioning;

using Microsoft.AspNetCore.Mvc;

using SolvoSky.Easm.Api.Common;
using SolvoSky.Easm.Api.Security;
using SolvoSky.Easm.Application.Common.Paging;
using SolvoSky.Easm.Application.Findings;
using SolvoSky.Easm.Application.Workspace;

namespace SolvoSky.Easm.Api.Controllers;

/// <summary>
/// Module results (AssetScope plan, "Customer workspace"). Generic over {module}/{subModule}, so later modules need
/// no new routes. The organisation comes from the token; the module must be in the subscription (403
/// module_disabled); another organisation's finding is 404.
/// </summary>
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}")]
public sealed class FindingsController : ApiControllerBase
{
    private const string ModuleRoute = "modules/{moduleCode:regex(^[[a-z0-9-]]{{1,50}}$)}/{subModuleCode:regex(^[[a-z0-9-]]{{1,50}}$)}";

    [HttpGet(ModuleRoute + "/findings")]
    [RequirePermission(Permissions.FindingsView)]
    [EndpointSummary("Table rows of a sub-module: paging, sort, search and filters (status, severity, state, expiry band)")]
    [ProducesResponseType<PagedResult<FindingRowDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<FindingRowDto>>> List(
        string moduleCode,
        string subModuleCode,
        [FromQuery] FindingListQuery query,
        [FromServices] ListFindingsHandler handler,
        CancellationToken cancellationToken) =>
        Ok(await handler.HandleAsync(moduleCode, subModuleCode, query, cancellationToken));

    [HttpGet(ModuleRoute + "/summary")]
    [RequirePermission(Permissions.FindingsView)]
    [EndpointSummary("Summary cards and chart data of a sub-module, and its last scan")]
    [ProducesResponseType<FindingSummaryDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<FindingSummaryDto>> Summary(
        string moduleCode,
        string subModuleCode,
        [FromServices] GetFindingSummaryHandler handler,
        CancellationToken cancellationToken) =>
        Ok(await handler.HandleAsync(moduleCode, subModuleCode, cancellationToken));

    [HttpGet(ModuleRoute + "/export")]
    [RequirePermission(Permissions.ReportsGenerate)]
    [ExportRateLimit]
    [EndpointSummary("CSV export of a sub-module table with the current filters (formula-injection safe)")]
    [Produces("text/csv")]
    public async Task<IActionResult> Export(
        string moduleCode,
        string subModuleCode,
        [FromQuery] FindingListQuery query,
        [FromServices] ExportFindingsHandler handler,
        CancellationToken cancellationToken)
    {
        var file = await handler.HandleAsync(moduleCode, subModuleCode, query, cancellationToken);
        Response.Headers.CacheControl = "no-store";
        return File(file.Content, file.ContentType, file.FileName);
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