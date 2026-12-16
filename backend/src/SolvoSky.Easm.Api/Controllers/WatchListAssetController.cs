using Asp.Versioning;

using Microsoft.AspNetCore.Mvc;

using SolvoSky.Easm.Api.Security;
using SolvoSky.Easm.Application.Common.Paging;
using SolvoSky.Easm.Application.WatchList;
using SolvoSky.Easm.Application.WatchList.Profile;
using SolvoSky.Easm.Application.Workspace;

namespace SolvoSky.Easm.Api.Controllers;

/// <summary>
/// Detail page of one Watch List asset (read-only, Org Admins and Security Analysts). Only the organisation in the
/// token is read; another organisation's identifier is 404.
/// </summary>
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/watchlist/{id:guid}")]
[RequirePermission(Permissions.WatchListView)]
public sealed class WatchListAssetController : ApiControllerBase
{
    [HttpGet("profile")]
    [EndpointSummary("Overview of one asset: counts, host, WHOIS, DNS, web security and scan health")]
    [ProducesResponseType<WatchListProfileDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<WatchListProfileDto>> Profile(
        Guid id,
        [FromServices] GetWatchListProfileHandler handler,
        CancellationToken cancellationToken) =>
        Ok(await handler.HandleAsync(id, cancellationToken));

    [HttpGet("findings")]
    [RequirePermission(Permissions.FindingsView)]
    [EndpointSummary("Open alerts on the asset and everything found under it, most severe first")]
    [ProducesResponseType<PagedResult<WatchListFindingDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<WatchListFindingDto>>> Findings(
        Guid id,
        [FromQuery] WatchListFindingQuery query,
        [FromServices] ListWatchListFindingsHandler handler,
        CancellationToken cancellationToken) =>
        Ok(await handler.HandleAsync(id, query, cancellationToken));

    [HttpGet("linked-domains")]
    [EndpointSummary("Domains and subdomains of the organisation that point at an IP address identifier")]
    [ProducesResponseType<PagedResult<WatchListLinkedHostDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<WatchListLinkedHostDto>>> LinkedDomains(
        Guid id,
        [FromQuery] WatchListLinkedHostQuery query,
        [FromServices] ListWatchListLinkedHostsHandler handler,
        CancellationToken cancellationToken) =>
        Ok(await handler.HandleAsync(id, query, cancellationToken));

    [HttpGet("trends")]
    [EndpointSummary("Day-by-day totals of this asset (7, 30 or 90 days): subdomains, IPs and open alerts")]
    [ProducesResponseType<WatchListTrendsDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<WatchListTrendsDto>> Trends(
        Guid id,
        [FromQuery] WatchListTrendsQuery query,
        [FromServices] GetWatchListAssetTrendsHandler handler,
        CancellationToken cancellationToken) =>
        Ok(await handler.HandleAsync(id, query, cancellationToken));

    [HttpGet("graph")]
    [EndpointSummary("Attack-surface fan of this asset: what was found under it, riskiest first")]
    [ProducesResponseType<WatchListGraphNode>(StatusCodes.Status200OK)]
    public async Task<ActionResult<WatchListGraphNode>> Graph(
        Guid id,
        [FromServices] GetWatchListAssetGraphHandler handler,
        CancellationToken cancellationToken) =>
        Ok(await handler.HandleAsync(id, cancellationToken));

    [HttpGet("history")]
    [EndpointSummary("Timeline of the asset: added, verified, scans and new subdomains found")]
    [ProducesResponseType<IReadOnlyList<WatchListEventDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<WatchListEventDto>>> History(
        Guid id,
        [FromServices] GetWatchListHistoryHandler handler,
        CancellationToken cancellationToken) =>
        Ok(await handler.HandleAsync(id, cancellationToken));
}