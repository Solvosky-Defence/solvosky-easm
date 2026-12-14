using Asp.Versioning;

using Microsoft.AspNetCore.Mvc;

using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Application.Common.Paging;

namespace SolvoSky.Easm.Api.Controllers.Admin;

[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/admin/identifiers")]
public sealed class AdminIdentifiersController(IAdminQueries queries) : AdminControllerBase
{
    [HttpGet]
    [EndpointSummary("Identifiers of all organisations (verification queue first)")]
    [ProducesResponseType<PagedResult<IdentifierDto>>(StatusCodes.Status200OK)]
    public Task<PagedResult<IdentifierDto>> List([FromQuery] IdentifierListQuery query, CancellationToken cancellationToken) =>
        queries.ListIdentifiersAsync(query, cancellationToken);

    [HttpGet("types")]
    [EndpointSummary("Identifier types and their validation rules (catalogue)")]
    [ProducesResponseType<IReadOnlyList<IdentifierTypeRule>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<IdentifierTypeRule>> Types(CancellationToken cancellationToken) =>
        queries.GetIdentifierTypesAsync(cancellationToken);

    [HttpPost("{id:guid}/review")]
    [EndpointSummary("Approve (optional note) or reject (reason required)")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Review(Guid id, [FromBody] ReviewIdentifierRequest request, [FromServices] ReviewIdentifierHandler handler, CancellationToken cancellationToken)
    {
        await handler.HandleAsync(id, request, cancellationToken);
        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    [EndpointSummary("Remove an identifier: only the identifier (its results stay), or with withResults=true also every result found for it")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Remove(Guid id, [FromServices] RemoveIdentifierHandler handler, CancellationToken cancellationToken, [FromQuery] bool withResults = false)
    {
        await handler.HandleAsync(id, withResults, cancellationToken);
        return NoContent();
    }
}