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
    [EndpointSummary("Delete (hide) an organisation and disable its users; withResults=true also deletes all its scan results")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, [FromServices] DeleteOrganizationHandler handler, CancellationToken cancellationToken, [FromQuery] bool withResults = false)
    {
        await handler.HandleAsync(id, withResults, cancellationToken);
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
    [EndpointSummary("Append-only subscription history (newest first) with what changed and who changed it; optional dates")]
    [ProducesResponseType<IReadOnlyList<SubscriptionEventDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<SubscriptionEventDto>> History(
        Guid id,
        [FromQuery] SubscriptionHistoryQuery query,
        [FromServices] GetSubscriptionHistoryHandler handler,
        CancellationToken cancellationToken) =>
        handler.HandleAsync(id, query, cancellationToken);

    [HttpGet("{id:guid}/subscription-history/export")]
    [ExportRateLimit]
    [EndpointSummary("Subscription history as CSV or PDF (format=csv|pdf, optional dates)")]
    [Produces("text/csv", "application/pdf")]
    public async Task<IActionResult> ExportHistory(
        Guid id,
        [FromQuery] SubscriptionHistoryQuery query,
        [FromQuery] ReportFormat format,
        [FromServices] ExportSubscriptionHistoryHandler handler,
        CancellationToken cancellationToken) =>
        Download(await handler.HandleAsync(id, query, format, cancellationToken));

    [HttpGet("{id:guid}/subscription-on")]
    [EndpointSummary("The subscription as it was at the end of a day (India time), e.g. ?date=2026-06-10")]
    [ProducesResponseType<SubscriptionEventDto>(StatusCodes.Status200OK)]
    public Task<SubscriptionEventDto> SubscriptionOn(
        Guid id,
        [FromQuery] DateOnly date,
        [FromServices] GetSubscriptionOnDateHandler handler,
        CancellationToken cancellationToken) =>
        handler.HandleAsync(id, date, cancellationToken);

    [HttpGet("{id:guid}/scan-summary")]
    [RequirePermission(Permissions.ScansStart)]
    [EndpointSummary("Scan history summary: totals by result, this month and one line per module (counts only)")]
    [ProducesResponseType<ScanSummaryDto>(StatusCodes.Status200OK)]
    public Task<ScanSummaryDto> ScanSummary(Guid id, [FromServices] GetScanSummaryHandler handler, CancellationToken cancellationToken) =>
        handler.HandleAsync(id, cancellationToken);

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