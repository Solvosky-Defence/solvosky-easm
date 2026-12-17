using Asp.Versioning;

using Microsoft.AspNetCore.Mvc;

using SolvoSky.Easm.Api.Common;
using SolvoSky.Easm.Api.Security;
using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Application.Common.Paging;
using SolvoSky.Easm.Application.Workspace;

namespace SolvoSky.Easm.Api.Controllers;

/// <summary>
/// Team management in the customer workspace (spec 2.2): Org Admins see their organisation's users and invite and
/// manage Analysts. Analysts have neither permission (403, FR-AUTH-14). The organisation comes from the token only;
/// users of other organisations are 404.
/// </summary>
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/team")]
public sealed class TeamController : ApiControllerBase
{
    [HttpGet]
    [RequirePermission(Permissions.UsersManage)]
    [EndpointSummary("Users of my organisation")]
    [ProducesResponseType<PagedResult<TeamMemberDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<TeamMemberDto>>> List(
        [FromQuery] TeamListQuery query,
        [FromServices] ListTeamHandler handler,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(await handler.HandleAsync(query, cancellationToken));
    }

    [HttpGet("summary")]
    [RequirePermission(Permissions.UsersManage)]
    [EndpointSummary("Counter cards: members, Org Admins, Analysts, pending invitations, active, suspended")]
    [ProducesResponseType<TeamSummaryDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<TeamSummaryDto>> Summary([FromServices] GetTeamSummaryHandler handler, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(await handler.HandleAsync(cancellationToken));
    }

    [HttpGet("activity")]
    [RequirePermission(Permissions.UsersManage)]
    [EndpointSummary("Activity log of my organisation, newest first: filters actor (repeat), category, resource, from/to (India dates), search")]
    [ProducesResponseType<PagedResult<TeamActivityDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<TeamActivityDto>>> Activity(
        [FromQuery] TeamActivityQuery query,
        [FromServices] ListTeamActivityHandler handler,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(await handler.HandleAsync(query, cancellationToken));
    }

    [HttpGet("activity/options")]
    [RequirePermission(Permissions.UsersManage)]
    [EndpointSummary("Filter values of the activity log: people of my organisation, action types, resource types")]
    [ProducesResponseType<TeamActivityOptionsDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<TeamActivityOptionsDto>> ActivityOptions([FromServices] GetTeamActivityOptionsHandler handler, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(await handler.HandleAsync(cancellationToken));
    }

    [HttpGet("activity/export")]
    [RequirePermission(Permissions.UsersManage)]
    [RequirePermission(Permissions.ReportsGenerate)]
    [ExportRateLimit]
    [EndpointSummary("CSV or PDF of the activity log with the current filters (formula-injection safe, up to 10,000 rows)")]
    [Produces("text/csv", "application/pdf")]
    public async Task<IActionResult> ExportActivity(
        [FromQuery] TeamActivityQuery query,
        [FromServices] ExportTeamActivityHandler handler,
        CancellationToken cancellationToken)
    {
        var file = await handler.HandleAsync(query, cancellationToken);
        Response.Headers.CacheControl = "no-store";
        return File(file.Content, file.ContentType, file.FileName);
    }

    [HttpPost]
    [RequirePermission(Permissions.UsersAnalystCreate)]
    [EndpointSummary("Invite an Analyst to my organisation")]
    [ProducesResponseType<InvitationResult>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Invite(
        [FromBody] InviteAnalystRequest request,
        [FromServices] InviteAnalystHandler handler,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var result = await handler.HandleAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpPut("{id:guid}")]
    [RequirePermission(Permissions.UsersManage)]
    [EndpointSummary("Rename an Analyst")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Rename(
        Guid id,
        [FromBody] RenameTeamMemberRequest request,
        [FromServices] RenameTeamMemberHandler handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(id, request, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/resend-invitation")]
    [RequirePermission(Permissions.UsersManage)]
    [EndpointSummary("Resend an Analyst's invitation (the previous temporary password stops working)")]
    [ProducesResponseType<InvitationResult>(StatusCodes.Status200OK)]
    public async Task<ActionResult<InvitationResult>> ResendInvitation(
        Guid id,
        [FromServices] ResendTeamInvitationHandler handler,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(await handler.HandleAsync(id, cancellationToken));
    }

    [HttpPost("{id:guid}/suspend")]
    [RequirePermission(Permissions.UsersManage)]
    [EndpointSummary("Suspend an Analyst (signs them out everywhere)")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Suspend(Guid id, [FromServices] SetTeamMemberSuspendedHandler handler, CancellationToken cancellationToken)
    {
        await handler.HandleAsync(id, suspend: true, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/reactivate")]
    [RequirePermission(Permissions.UsersManage)]
    [EndpointSummary("Reactivate a suspended Analyst")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Reactivate(Guid id, [FromServices] SetTeamMemberSuspendedHandler handler, CancellationToken cancellationToken)
    {
        await handler.HandleAsync(id, suspend: false, cancellationToken);
        return NoContent();
    }
}