using Asp.Versioning;

using Microsoft.AspNetCore.Mvc;

using SolvoSky.Easm.Api.Common;
using SolvoSky.Easm.Api.Security;
using SolvoSky.Easm.Application.Common.Paging;
using SolvoSky.Easm.Application.WatchList;
using SolvoSky.Easm.Application.WatchList.Spider;
using SolvoSky.Easm.Application.Workspace;

namespace SolvoSky.Easm.Api.Controllers;

/// <summary>
/// Customer Watch List details (SRS FR-WL-01): what the scans found under each identifier. Read-only for Org Admins
/// and Security Analysts; only the organisation in the token is read, another organisation's identifier is 404.
/// The list and one identifier stay at <c>GET watchlist</c> and <c>GET watchlist/{id}</c> (WorkspaceController).
/// </summary>
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/watchlist")]
[RequirePermission(Permissions.WatchListView)]
public sealed class WatchListController : ApiControllerBase
{
    [HttpGet("summary")]
    [EndpointSummary("Asset Radar cards: identifiers by status, subdomains and IP addresses found")]
    [ProducesResponseType<WatchListSummaryDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<WatchListSummaryDto>> Summary(
        [FromServices] GetWatchListSummaryHandler handler,
        CancellationToken cancellationToken) =>
        Ok(await handler.HandleAsync(cancellationToken));

    [HttpGet("trends")]
    [EndpointSummary("Day-by-day totals behind the Asset Radar cards (7, 30 or 90 days)")]
    [ProducesResponseType<WatchListTrendsDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<WatchListTrendsDto>> Trends(
        [FromQuery] WatchListTrendsQuery query,
        [FromServices] GetWatchListTrendsHandler handler,
        CancellationToken cancellationToken) =>
        Ok(await handler.HandleAsync(query, cancellationToken));

    [HttpGet("spider")]
    [EndpointSummary("SpiderMap first level: the organisation and every identifier with its open alerts, riskiest first")]
    [ProducesResponseType<SpiderRootDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<SpiderRootDto>> Spider(
        [FromServices] GetWatchListSpiderHandler handler,
        CancellationToken cancellationToken) =>
        Ok(await handler.HandleAsync(cancellationToken));

    [HttpGet("subdomains")]
    [EndpointSummary("Every subdomain found under the organisation's domains, with the main domain it is under")]
    [ProducesResponseType<PagedResult<WatchListFoundSubdomainDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<WatchListFoundSubdomainDto>>> FoundSubdomains(
        [FromQuery] WatchListFoundSubdomainQuery query,
        [FromServices] ListWatchListFoundSubdomainsHandler handler,
        CancellationToken cancellationToken) =>
        Ok(await handler.HandleAsync(query, cancellationToken));

    [HttpGet("{id:guid}/subdomains")]
    [EndpointSummary("Subdomains found under a domain or subdomain identifier (inactive ones are labelled)")]
    [ProducesResponseType<PagedResult<WatchListSubdomainDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<WatchListSubdomainDto>>> Subdomains(
        Guid id,
        [FromQuery] WatchListSubdomainQuery query,
        [FromServices] ListWatchListSubdomainsHandler handler,
        CancellationToken cancellationToken) =>
        Ok(await handler.HandleAsync(id, query, cancellationToken));

    [HttpGet("{id:guid}/addresses")]
    [EndpointSummary("Public IP addresses found under an identifier, with the hosts on each and their network")]
    [ProducesResponseType<PagedResult<WatchListAddressDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<WatchListAddressDto>>> Addresses(
        Guid id,
        [FromQuery] WatchListAddressQuery query,
        [FromServices] ListWatchListAddressesHandler handler,
        CancellationToken cancellationToken) =>
        Ok(await handler.HandleAsync(id, query, cancellationToken));

    [HttpGet("export")]
    [RequirePermission(Permissions.ReportsGenerate)]
    [ExportRateLimit]
    [EndpointSummary("CSV or PDF of the identifiers, subdomains or IP addresses (formula-injection safe)")]
    [Produces("text/csv", "application/pdf")]
    public async Task<IActionResult> Export(
        [FromQuery] WatchListExportQuery query,
        [FromServices] ExportWatchListHandler handler,
        CancellationToken cancellationToken)
    {
        var file = await handler.HandleAsync(query, cancellationToken);
        Response.Headers.CacheControl = "no-store";
        return File(file.Content, file.ContentType, file.FileName);
    }
}