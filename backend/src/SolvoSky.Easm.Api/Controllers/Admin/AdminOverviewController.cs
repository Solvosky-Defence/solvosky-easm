using Asp.Versioning;

using Microsoft.AspNetCore.Mvc;

using SolvoSky.Easm.Api.Common;
using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Application.Admin.History;
using SolvoSky.Easm.Application.Common.Paging;
using SolvoSky.Easm.Application.Common.Reports;

namespace SolvoSky.Easm.Api.Controllers.Admin;

[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/admin")]
public sealed class AdminOverviewController(IAdminQueries queries, AdminContext context) : AdminControllerBase
{
    [HttpGet("overview")]
    [EndpointSummary("CPanel overview: KPIs and recent activity")]
    [ProducesResponseType<AdminOverviewDto>(StatusCodes.Status200OK)]
    public Task<AdminOverviewDto> Overview(CancellationToken cancellationToken) =>
        queries.GetOverviewAsync(context.Today, cancellationToken);

    [HttpGet("activity")]
    [EndpointSummary("Platform-wide audit log (filter by organisation, dates, text)")]
    [ProducesResponseType<PagedResult<ActivityDto>>(StatusCodes.Status200OK)]
    public Task<PagedResult<ActivityDto>> Activity([FromQuery] ActivityListQuery query, CancellationToken cancellationToken) =>
        queries.ListActivityAsync(query, cancellationToken);

    [HttpGet("activity/export")]
    [ExportRateLimit]
    [EndpointSummary("Audit log as CSV or PDF with the list filters (format=csv|pdf)")]
    [Produces("text/csv", "application/pdf")]
    public async Task<IActionResult> ExportActivity(
        [FromQuery] ActivityListQuery query,
        [FromQuery] ReportFormat format,
        [FromServices] ExportActivityHandler handler,
        CancellationToken cancellationToken) =>
        Download(await handler.HandleAsync(query, format, cancellationToken));
}