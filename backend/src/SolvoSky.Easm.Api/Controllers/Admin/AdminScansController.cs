using Asp.Versioning;

using Microsoft.AspNetCore.Mvc;

using SolvoSky.Easm.Api.Common;
using SolvoSky.Easm.Api.Security;
using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Application.Admin.History;
using SolvoSky.Easm.Application.Common.Exceptions;
using SolvoSky.Easm.Application.Common.Paging;
using SolvoSky.Easm.Application.Common.Reports;
using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Application.Workspace;

namespace SolvoSky.Easm.Api.Controllers.Admin;

[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/admin/scans")]
[RequirePermission(Permissions.ScansStart)]
public sealed class AdminScansController(IScanAdministration scans) : AdminControllerBase
{
    [HttpGet]
    [EndpointSummary("Scans across organisations (organisation, module, status, trigger, dates)")]
    [ProducesResponseType<PagedResult<ScanListItemDto>>(StatusCodes.Status200OK)]
    public Task<PagedResult<ScanListItemDto>> List([FromQuery] ScanListQuery query, CancellationToken cancellationToken) =>
        scans.ListAsync(query, cancellationToken);

    [HttpGet("export")]
    [ExportRateLimit]
    [EndpointSummary("Scan history as CSV or PDF with the list filters (format=csv|pdf)")]
    [Produces("text/csv", "application/pdf")]
    public async Task<IActionResult> Export(
        [FromQuery] ScanListQuery query,
        [FromQuery] ReportFormat format,
        [FromServices] ExportScansHandler handler,
        CancellationToken cancellationToken) =>
        Download(await handler.HandleAsync(query, format, cancellationToken));

    [HttpGet("{id:guid}")]
    [EndpointSummary("Progress and steps of one scan")]
    [ProducesResponseType<ScanDetailDto>(StatusCodes.Status200OK)]
    public async Task<ScanDetailDto> Get(Guid id, CancellationToken cancellationToken) =>
        await scans.GetAsync(id, cancellationToken) ?? throw new NotFoundException("scan");

    [HttpPost("{id:guid}/cancel")]
    [EndpointSummary("Cancel a queued scan or stop a running one at the next target")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Cancel(Guid id, [FromServices] CancelScanHandler handler, CancellationToken cancellationToken)
    {
        await handler.HandleAsync(id, cancellationToken);
        return NoContent();
    }
}