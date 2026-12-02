using Asp.Versioning;

using Microsoft.AspNetCore.Mvc;

using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Application.Common.Paging;

namespace SolvoSky.Easm.Api.Controllers.Admin;

[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/admin/takedowns")]
public sealed class AdminTakedownsController(IAdminQueries queries) : AdminControllerBase
{
    [HttpGet]
    [EndpointSummary("Takedown requests of all organisations")]
    [ProducesResponseType<PagedResult<TakedownDto>>(StatusCodes.Status200OK)]
    public Task<PagedResult<TakedownDto>> List([FromQuery] TakedownListQuery query, CancellationToken cancellationToken) =>
        queries.ListTakedownsAsync(query, cancellationToken);

    [HttpPost]
    [EndpointSummary("File a takedown on behalf of an organisation")]
    [ProducesResponseType<FileTakedownResult>(StatusCodes.Status201Created)]
    public async Task<IActionResult> FileTakedown([FromBody] FileTakedownRequest request, [FromServices] FileTakedownHandler handler, CancellationToken cancellationToken) =>
        StatusCode(StatusCodes.Status201Created, await handler.HandleAsync(request, cancellationToken));

    [HttpPut("{id:guid}/status")]
    [EndpointSummary("Update status and add a note")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateStatus(Guid id, [FromBody] UpdateTakedownRequest request, [FromServices] UpdateTakedownHandler handler, CancellationToken cancellationToken)
    {
        await handler.HandleAsync(id, request, cancellationToken);
        return NoContent();
    }
}
