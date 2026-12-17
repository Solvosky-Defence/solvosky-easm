using Microsoft.AspNetCore.Mvc;

using SolvoSky.Easm.Api.Common;
using SolvoSky.Easm.Api.Security;
using SolvoSky.Easm.Application.Common.Paging;
using SolvoSky.Easm.Application.Findings;
using SolvoSky.Easm.Application.Workspace;

namespace SolvoSky.Easm.Api.Controllers.Modules;

/// <summary>
/// Table, summary and CSV export of one sub-module. Each sub-module has its own controller deriving from this one
/// (Controllers/Modules/&lt;Module&gt;/&lt;SubModule&gt;Controller.cs) with its own route and Swagger group; the actions are
/// shared so every module gets the same security: the organisation comes from the token, the permission is
/// checked here, and the handler refuses a module outside the subscription (403 module_disabled).
/// </summary>
public abstract class ModuleFindingsControllerBase : ApiControllerBase
{
    protected abstract string ModuleCode { get; }

    protected abstract string SubModuleCode { get; }

    [HttpGet("findings")]
    [RequirePermission(Permissions.FindingsView)]
    [EndpointSummary("Table rows: paging, sort, search (every shown value) and filters (status, severity, state, expiry band, column:value)")]
    [ProducesResponseType<PagedResult<FindingRowDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<FindingRowDto>>> List(
        [FromQuery] FindingListQuery query,
        [FromServices] ListFindingsHandler handler,
        CancellationToken cancellationToken) =>
        Ok(await handler.HandleAsync(ModuleCode, SubModuleCode, query, cancellationToken));

    [HttpGet("summary")]
    [RequirePermission(Permissions.FindingsView)]
    [EndpointSummary("Summary cards and chart data, and the last scan")]
    [ProducesResponseType<FindingSummaryDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<FindingSummaryDto>> Summary(
        [FromServices] GetFindingSummaryHandler handler,
        CancellationToken cancellationToken) =>
        Ok(await handler.HandleAsync(ModuleCode, SubModuleCode, cancellationToken));

    [HttpGet("filter-options")]
    [RequirePermission(Permissions.FindingsView)]
    [EndpointSummary("Values shown in the given columns, for the table's filter dropdowns (most common first)")]
    [ProducesResponseType<IReadOnlyDictionary<string, IReadOnlyList<CountDto>>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyDictionary<string, IReadOnlyList<CountDto>>>> FilterOptions(
        [FromQuery] FilterOptionsQuery query,
        [FromServices] GetFilterOptionsHandler handler,
        CancellationToken cancellationToken) =>
        Ok(await handler.HandleAsync(ModuleCode, SubModuleCode, query, cancellationToken));

    [HttpGet("export")]
    [RequirePermission(Permissions.ReportsGenerate)]
    [ExportRateLimit]
    [EndpointSummary("CSV export with the current filters (formula-injection safe)")]
    [Produces("text/csv")]
    public async Task<IActionResult> Export(
        [FromQuery] FindingListQuery query,
        [FromServices] ExportFindingsHandler handler,
        CancellationToken cancellationToken)
    {
        var file = await handler.HandleAsync(ModuleCode, SubModuleCode, query, cancellationToken);
        Response.Headers.CacheControl = "no-store";
        return File(file.Content, file.ContentType, file.FileName);
    }

    [HttpPost("export")]
    [RequirePermission(Permissions.ReportsGenerate)]
    [ExportRateLimit]
    [EndpointSummary("CSV export of the rows ticked in the table (1 to 500, formula-injection safe)")]
    [Produces("text/csv")]
    public async Task<IActionResult> ExportSelected(
        [FromBody] SelectedFindingsRequest request,
        [FromServices] ExportFindingsHandler handler,
        CancellationToken cancellationToken)
    {
        var file = await handler.HandleAsync(ModuleCode, SubModuleCode, new FindingListQuery { Ids = request.Ids }, cancellationToken);
        Response.Headers.CacheControl = "no-store";
        return File(file.Content, file.ContentType, file.FileName);
    }
}