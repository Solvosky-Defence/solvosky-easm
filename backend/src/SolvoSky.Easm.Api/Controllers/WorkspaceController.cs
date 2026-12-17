using Asp.Versioning;

using Microsoft.AspNetCore.Mvc;

using SolvoSky.Easm.Api.Security;
using SolvoSky.Easm.Application.Activity;
using SolvoSky.Easm.Application.Catalog;
using SolvoSky.Easm.Application.Common.Paging;
using SolvoSky.Easm.Application.Workspace;

namespace SolvoSky.Easm.Api.Controllers;

/// <summary>
/// Organisation workspace (SRS 5). Every route needs a signed-in user; data routes also need a permission and
/// read only the organisation in the token (tenant filter, SEC-AZ-03/04). Objects of other organisations are 404.
/// </summary>
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}")]
public sealed class WorkspaceController : ApiControllerBase
{
    [HttpPost("activity/page-views")]
    [EndpointSummary("Records a workspace page the signed-in user opened (Users → Activity; repeats within a minute are ignored)")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> PageView(
        [FromBody] PageViewRequest request,
        [FromServices] RecordPageViewHandler handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(request, cancellationToken);
        return NoContent();
    }

    [HttpPost("activity/clicks")]
    [EndpointSummary("Records clicks of the signed-in user in the workspace: page and the control's visible label (up to 25 per request)")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Clicks(
        [FromBody] ClickBatchRequest request,
        [FromServices] RecordClicksHandler handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(request, cancellationToken);
        return NoContent();
    }

    [HttpGet("me")]
    [EndpointSummary("Signed-in user, organisation, enabled modules and effective permissions")]
    [ProducesResponseType<MeResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<MeResponse>> Me([FromServices] GetMeHandler handler, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(await handler.HandleAsync(cancellationToken));
    }

    [HttpGet("workspace/modules")]
    [RequirePermission(Permissions.FindingsView)]
    [EndpointSummary("Modules enabled for the organisation (sidebar)")]
    [ProducesResponseType<IReadOnlyList<ModuleDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ModuleDto>>> Modules(
        [FromServices] GetWorkspaceModulesHandler handler,
        CancellationToken cancellationToken) =>
        Ok(await handler.HandleAsync(cancellationToken));

    [HttpGet("workspace/modules/{moduleCode:regex(^[[a-z0-9-]]{{1,50}}$)}")]
    [RequirePermission(Permissions.FindingsView)]
    [EndpointSummary("One module, if the organisation's subscription includes it (403 module_disabled otherwise)")]
    [ProducesResponseType<ModuleDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ModuleDto>> Module(
        string moduleCode,
        [FromServices] GetWorkspaceModuleHandler handler,
        CancellationToken cancellationToken) =>
        Ok(await handler.HandleAsync(moduleCode, cancellationToken));

    [HttpGet("watchlist")]
    [RequirePermission(Permissions.WatchListView)]
    [EndpointSummary("Watch List: the organisation's identifiers and their verification status")]
    [ProducesResponseType<PagedResult<WatchListItemDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<WatchListItemDto>>> WatchList(
        [FromQuery] WatchListQuery query,
        [FromServices] ListWatchListHandler handler,
        CancellationToken cancellationToken) =>
        Ok(await handler.HandleAsync(query, cancellationToken));

    [HttpGet("watchlist/{id:guid}")]
    [RequirePermission(Permissions.WatchListView)]
    [EndpointSummary("One Watch List identifier")]
    [ProducesResponseType<WatchListItemDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<WatchListItemDto>> WatchListItem(
        Guid id,
        [FromServices] GetWatchListItemHandler handler,
        CancellationToken cancellationToken) =>
        Ok(await handler.HandleAsync(id, cancellationToken));
}