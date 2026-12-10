using System.Security.Claims;

using Asp.Versioning;

using Microsoft.AspNetCore.Mvc;

using SolvoSky.Easm.Api.Security;
using SolvoSky.Easm.Application.Settings;
using SolvoSky.Easm.Application.Workspace;

namespace SolvoSky.Easm.Api.Controllers.Admin;

/// <summary>
/// Super Admin accounts, two-step status and sessions (SRS FR-ADM-USR-03, FR-ADM-SET-03). Giving or taking access asks
/// for the password and authenticator code again (422 <c>reauthentication_failed</c>).
/// </summary>
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/admin/super-admins")]
[RequirePermission(Permissions.PlatformSettingsManage)]
public sealed class AdminSuperAdminsController : AdminControllerBase
{
    private Guid? CurrentSessionId => Guid.TryParse(User.FindFirstValue(AppClaims.SessionId), out var id) ? id : null;

    [HttpGet]
    [EndpointSummary("Super Admins with two-step status and active sessions")]
    [ProducesResponseType<IReadOnlyList<SuperAdminDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<SuperAdminDto>>> List([FromServices] ListSuperAdminsHandler handler, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(await handler.HandleAsync(CurrentSessionId, cancellationToken));
    }

    [HttpPost]
    [EndpointSummary("Add a Super Admin – returns the one-time temporary password once")]
    [ProducesResponseType<SuperAdminInvitation>(StatusCodes.Status201Created)]
    public async Task<ActionResult<SuperAdminInvitation>> Add([FromBody] AddSuperAdminRequest request, [FromServices] AddSuperAdminHandler handler, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        return StatusCode(StatusCodes.Status201Created, await handler.HandleAsync(request, cancellationToken));
    }

    [HttpPost("{id:guid}/temporary-password")]
    [EndpointSummary("New temporary password for a Super Admin who has not finished the first sign-in")]
    [ProducesResponseType<SuperAdminInvitation>(StatusCodes.Status200OK)]
    public async Task<ActionResult<SuperAdminInvitation>> Reissue(Guid id, [FromBody] ConfirmIdentityRequest request, [FromServices] ReissueSuperAdminPasswordHandler handler, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(await handler.HandleAsync(id, request, cancellationToken));
    }

    [HttpPost("{id:guid}/disable")]
    [EndpointSummary("Disable a Super Admin: sign-in blocked, all sessions end")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Disable(Guid id, [FromBody] ConfirmIdentityRequest request, [FromServices] SetSuperAdminDisabledHandler handler, CancellationToken cancellationToken)
    {
        await handler.HandleAsync(id, disable: true, request, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/reactivate")]
    [EndpointSummary("Let a disabled Super Admin sign in again")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Reactivate(Guid id, [FromBody] ConfirmIdentityRequest request, [FromServices] SetSuperAdminDisabledHandler handler, CancellationToken cancellationToken)
    {
        await handler.HandleAsync(id, disable: false, request, cancellationToken);
        return NoContent();
    }

    [HttpDelete("{id:guid}/sessions/{sessionId:guid}")]
    [EndpointSummary("End one session of a Super Admin (not the current one)")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> EndSession(Guid id, Guid sessionId, [FromServices] EndSuperAdminSessionHandler handler, CancellationToken cancellationToken)
    {
        await handler.HandleAsync(id, sessionId, CurrentSessionId, cancellationToken);
        return NoContent();
    }
}