using Asp.Versioning;

using Microsoft.AspNetCore.Mvc;

using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Application.Common.Paging;

namespace SolvoSky.Easm.Api.Controllers.Admin;

[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/admin/users")]
public sealed class AdminUsersController(IAdminQueries queries) : AdminControllerBase
{
    [HttpGet]
    [EndpointSummary("Org Admins and Analysts of all organisations")]
    [ProducesResponseType<PagedResult<AdminUserDto>>(StatusCodes.Status200OK)]
    public Task<PagedResult<AdminUserDto>> List([FromQuery] UserListQuery query, CancellationToken cancellationToken) =>
        queries.ListUsersAsync(query, cancellationToken);

    [HttpPost]
    [EndpointSummary("Invite a user – returns the one-time temporary password once")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType<InvitationResult>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] CreateUserRequest request, [FromServices] CreateUserHandler handler, CancellationToken cancellationToken) =>
        StatusCode(StatusCodes.Status201Created, await handler.HandleAsync(request, cancellationToken));

    [HttpPut("{id:guid}")]
    [EndpointSummary("Change name or role")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateUserRequest request, [FromServices] UpdateUserHandler handler, CancellationToken cancellationToken)
    {
        await handler.HandleAsync(id, request, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/suspend")]
    [EndpointSummary("Suspend: sign-in blocked, sessions end")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Suspend(Guid id, [FromServices] SetUserSuspendedHandler handler, CancellationToken cancellationToken)
    {
        await handler.HandleAsync(id, suspend: true, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/reactivate")]
    [EndpointSummary("Lift a suspension (seat allowance is checked)")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Reactivate(Guid id, [FromServices] SetUserSuspendedHandler handler, CancellationToken cancellationToken)
    {
        await handler.HandleAsync(id, suspend: false, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/resend-invitation")]
    [EndpointSummary("Credential resend: new temporary password, the previous one stops working")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType<InvitationResult>(StatusCodes.Status200OK)]
    public Task<InvitationResult> ResendInvitation(Guid id, [FromServices] ResendInvitationHandler handler, CancellationToken cancellationToken) =>
        handler.HandleAsync(id, cancellationToken);
}
