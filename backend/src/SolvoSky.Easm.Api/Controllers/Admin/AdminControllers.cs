using Asp.Versioning;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using SolvoSky.Easm.Api.Common;
using SolvoSky.Easm.Api.Security;
using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Application.Common.Exceptions;
using SolvoSky.Easm.Application.Common.Paging;
using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Application.Workspace;

namespace SolvoSky.Easm.Api.Controllers.Admin;

// Super Admin Panel API (SRS 4). Every endpoint requires a Super Admin signed in through the CPanel login
// (separate token audience, SEC-AUTH-12); everything else gets 401/403. All changes are written to the audit log.

/// <summary>Base for CPanel controllers: Super Admin policy on every action.</summary>
[Authorize(Policy = AuthPolicies.SuperAdmin)]
public abstract class AdminControllerBase : ApiControllerBase
{
    /// <summary>Module codes in routes: lower-case letters, digits and hyphens.</summary>
    protected const string ModuleCodeRoute = "{moduleCode:regex(^[[a-z0-9-]]{{1,50}}$)}";
}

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
}

[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/admin/organizations")]
public sealed class AdminOrganizationsController(IAdminQueries queries, AdminContext context) : AdminControllerBase
{
    [HttpGet]
    [EndpointSummary("List organisations (search, plan, status, expiry)")]
    [ProducesResponseType<PagedResult<OrganizationListItemDto>>(StatusCodes.Status200OK)]
    public Task<PagedResult<OrganizationListItemDto>> List([FromQuery] OrganizationListQuery query, CancellationToken cancellationToken) =>
        queries.ListOrganizationsAsync(query, context.Today, cancellationToken);

    [HttpPost]
    [EndpointSummary("Create an organisation with subscription, modules, allowances, identifiers and optional first Org Admin")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType<CreateOrganizationResult>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(
        [FromBody] CreateOrganizationRequest request,
        [FromServices] CreateOrganizationHandler handler,
        CancellationToken cancellationToken) =>
        StatusCode(StatusCodes.Status201Created, await handler.HandleAsync(request, cancellationToken));

    [HttpGet("{id:guid}")]
    [EndpointSummary("Organisation details with usage and allowances")]
    [ProducesResponseType<OrganizationDetailDto>(StatusCodes.Status200OK)]
    public async Task<OrganizationDetailDto> Get(Guid id, CancellationToken cancellationToken) =>
        await queries.GetOrganizationAsync(id, context.Today, cancellationToken) ?? throw new NotFoundException("organization");

    [HttpPut("{id:guid}")]
    [EndpointSummary("Edit name, onboarded date, modules and allowances")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateOrganizationRequest request, [FromServices] UpdateOrganizationHandler handler, CancellationToken cancellationToken)
    {
        await handler.HandleAsync(id, request, cancellationToken);
        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    [EndpointSummary("Delete (hide) an organisation and disable its users; history is kept")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, [FromServices] DeleteOrganizationHandler handler, CancellationToken cancellationToken)
    {
        await handler.HandleAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/suspend")]
    [EndpointSummary("Suspend: users cannot sign in, scans stop")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> Suspend(Guid id, [FromServices] SetOrganizationSuspendedHandler handler, CancellationToken cancellationToken) =>
        Run(() => handler.HandleAsync(id, suspend: true, cancellationToken));

    [HttpPost("{id:guid}/reactivate")]
    [EndpointSummary("Lift a suspension")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> Reactivate(Guid id, [FromServices] SetOrganizationSuspendedHandler handler, CancellationToken cancellationToken) =>
        Run(() => handler.HandleAsync(id, suspend: false, cancellationToken));

    // ── Subscription ───────────────────────────────────────────────────────────────────────────────────

    [HttpGet("{id:guid}/subscription-history")]
    [EndpointSummary("Append-only subscription history (newest first)")]
    [ProducesResponseType<IReadOnlyList<SubscriptionEventDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<SubscriptionEventDto>> History(Guid id, CancellationToken cancellationToken) =>
        queries.GetSubscriptionHistoryAsync(id, cancellationToken);

    [HttpPut("{id:guid}/subscription")]
    [EndpointSummary("Manage subscription: plan, modules, period, amount, status")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> ChangeSubscription(Guid id, [FromBody] ChangeSubscriptionRequest request, [FromServices] ChangeSubscriptionHandler handler, CancellationToken cancellationToken) =>
        Run(() => handler.HandleAsync(id, request, cancellationToken));

    [HttpPost("{id:guid}/subscription/renew")]
    [EndpointSummary("Renew: same package or change plan and modules")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> Renew(Guid id, [FromBody] RenewSubscriptionRequest request, [FromServices] RenewSubscriptionHandler handler, CancellationToken cancellationToken) =>
        Run(() => handler.HandleAsync(id, request, cancellationToken));

    [HttpPost("{id:guid}/subscription/pause")]
    [EndpointSummary("Pause the subscription (blocks scans, end date unchanged)")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> Pause(Guid id, [FromServices] SetSubscriptionPausedHandler handler, CancellationToken cancellationToken) =>
        Run(() => handler.HandleAsync(id, pause: true, cancellationToken));

    [HttpPost("{id:guid}/subscription/resume")]
    [EndpointSummary("Resume a paused subscription")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> Resume(Guid id, [FromServices] SetSubscriptionPausedHandler handler, CancellationToken cancellationToken) =>
        Run(() => handler.HandleAsync(id, pause: false, cancellationToken));

    // ── Modules & scanning ─────────────────────────────────────────────────────────────────────────────

    [HttpPost("{id:guid}/scanning/pause")]
    [EndpointSummary("Pause all scanning for the organisation")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> PauseScanning(Guid id, [FromServices] SetScanningHandler handler, CancellationToken cancellationToken) =>
        Run(() => handler.HandleAsync(id, enabled: false, cancellationToken));

    [HttpPost("{id:guid}/scanning/enable")]
    [EndpointSummary("Enable scanning for the organisation")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> EnableScanning(Guid id, [FromServices] SetScanningHandler handler, CancellationToken cancellationToken) =>
        Run(() => handler.HandleAsync(id, enabled: true, cancellationToken));

    [HttpGet("{id:guid}/modules")]
    [EndpointSummary("Scan settings of the organisation's enabled modules")]
    [ProducesResponseType<IReadOnlyList<ModuleSettingDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<ModuleSettingDto>> Modules(Guid id, CancellationToken cancellationToken) =>
        queries.GetModuleSettingsAsync(id, cancellationToken);

    [HttpPut("{id:guid}/modules/" + ModuleCodeRoute + "/scan-mode")]
    [EndpointSummary("Set Manual / Auto scanning for one module")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> SetScanMode(Guid id, string moduleCode, [FromBody] SetScanModeRequest request, [FromServices] SetModuleScanModeHandler handler, CancellationToken cancellationToken) =>
        Run(() => handler.HandleAsync(id, moduleCode, request, cancellationToken));

    [HttpPost("{id:guid}/scans")]
    [RequirePermission(Permissions.ScansStart)]
    [ScanRateLimit]
    [EndpointSummary("Scan now: queue a scan of a module or one sub-module (202 + scan ID; 422 with the reason when a pre-check refuses it)")]
    [ProducesResponseType<StartScanResult>(StatusCodes.Status202Accepted)]
    public async Task<IActionResult> StartScan(Guid id, [FromBody] StartScanRequest request, [FromServices] StartScanHandler handler, CancellationToken cancellationToken) =>
        StatusCode(StatusCodes.Status202Accepted, await handler.HandleAsync(id, request, cancellationToken));

    [HttpPost("{id:guid}/modules/" + ModuleCodeRoute + "/scan-requests")]
    [RequirePermission(Permissions.ScansStart)]
    [ScanRateLimit]
    [EndpointSummary("Scan now for a whole module (same as POST {id}/scans)")]
    [ProducesResponseType<StartScanResult>(StatusCodes.Status202Accepted)]
    public async Task<IActionResult> RequestScan(Guid id, string moduleCode, [FromServices] StartScanHandler handler, CancellationToken cancellationToken) =>
        StatusCode(StatusCodes.Status202Accepted, await handler.HandleAsync(id, new StartScanRequest(moduleCode, null), cancellationToken));

    // ── Identifiers of one organisation ───────────────────────────────────────────────────────────────

    [HttpPost("{id:guid}/identifiers")]
    [EndpointSummary("Add identifiers (single or bulk) – they start as Pending")]
    [ProducesResponseType<AddIdentifiersResult>(StatusCodes.Status200OK)]
    public Task<AddIdentifiersResult> AddIdentifiers(Guid id, [FromBody] AddIdentifiersRequest request, [FromServices] AddIdentifiersHandler handler, CancellationToken cancellationToken) =>
        handler.HandleAsync(id, request, cancellationToken);

    private async Task<IActionResult> Run(Func<Task> action)
    {
        await action();
        return NoContent();
    }
}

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
    [EndpointSummary("Remove an identifier (kept in history)")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Remove(Guid id, [FromServices] RemoveIdentifierHandler handler, CancellationToken cancellationToken)
    {
        await handler.HandleAsync(id, cancellationToken);
        return NoContent();
    }
}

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

[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/admin/scanning")]
public sealed class AdminScanningController : AdminControllerBase
{
    [HttpGet]
    [RequirePermission(Permissions.ScansStart)]
    [EndpointSummary("Platform scanning status: kill switch, daily manual limit, queued and running scans")]
    [ProducesResponseType<ScanningStatusDto>(StatusCodes.Status200OK)]
    public Task<ScanningStatusDto> Status([FromServices] GetScanningStatusHandler handler, CancellationToken cancellationToken) =>
        handler.HandleAsync(cancellationToken);

    [HttpPut("kill-switch")]
    [RequirePermission(Permissions.PlatformSettingsManage)]
    [EndpointSummary("Switch scanning on or off platform-wide (off stops every scan at once)")]
    [ProducesResponseType<ScanningStatusDto>(StatusCodes.Status200OK)]
    public Task<ScanningStatusDto> SetKillSwitch([FromBody] SetScanningEnabledRequest request, [FromServices] SetScanningEnabledHandler handler, CancellationToken cancellationToken) =>
        handler.HandleAsync(request, cancellationToken);
}