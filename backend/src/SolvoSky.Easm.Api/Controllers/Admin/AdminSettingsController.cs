using Asp.Versioning;

using Microsoft.AspNetCore.Mvc;

using SolvoSky.Easm.Api.Security;
using SolvoSky.Easm.Application.Settings;
using SolvoSky.Easm.Application.Workspace;

namespace SolvoSky.Easm.Api.Controllers.Admin;

/// <summary>
/// Platform settings (SRS 4.9): General, Scanning and Modules. The kill switch stays on
/// <see cref="AdminScanningController"/>.
/// </summary>
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/admin/settings")]
[RequirePermission(Permissions.PlatformSettingsManage)]
public sealed class AdminSettingsController : AdminControllerBase
{
    [HttpGet("general")]
    [EndpointSummary("Trial length, invitation expiry and display time zone")]
    [ProducesResponseType<GeneralSettingsDto>(StatusCodes.Status200OK)]
    public Task<GeneralSettingsDto> General([FromServices] GetGeneralSettingsHandler handler, CancellationToken cancellationToken) =>
        handler.HandleAsync(cancellationToken);

    [HttpPut("general")]
    [EndpointSummary("Change the general settings (audited with old and new values)")]
    [ProducesResponseType<GeneralSettingsDto>(StatusCodes.Status200OK)]
    public Task<GeneralSettingsDto> UpdateGeneral([FromBody] UpdateGeneralSettingsRequest request, [FromServices] UpdateGeneralSettingsHandler handler, CancellationToken cancellationToken) =>
        handler.HandleAsync(request, cancellationToken);

    [HttpGet("scanning")]
    [EndpointSummary("Scanner switches, limits and speed")]
    [ProducesResponseType<ScanningSettingsDto>(StatusCodes.Status200OK)]
    public Task<ScanningSettingsDto> Scanning([FromServices] GetScanningSettingsHandler handler, CancellationToken cancellationToken) =>
        handler.HandleAsync(cancellationToken);

    [HttpPut("scanning")]
    [EndpointSummary("Change the scanner settings; they apply from the next scan on")]
    [ProducesResponseType<ScanningSettingsDto>(StatusCodes.Status200OK)]
    public Task<ScanningSettingsDto> UpdateScanning([FromBody] UpdateScanningSettingsRequest request, [FromServices] UpdateScanningSettingsHandler handler, CancellationToken cancellationToken) =>
        handler.HandleAsync(request, cancellationToken);

    [HttpGet("modules")]
    [EndpointSummary("All modules and sub-modules, including hidden ones")]
    [ProducesResponseType<ModuleSettingsListDto>(StatusCodes.Status200OK)]
    public Task<ModuleSettingsListDto> Modules([FromServices] GetModuleSettingsHandler handler, CancellationToken cancellationToken) =>
        handler.HandleAsync(cancellationToken);

    [HttpPut("modules/" + ModuleCodeRoute)]
    [EndpointSummary("Rename a module, change its status, and rename, reorder or switch its sub-modules")]
    [ProducesResponseType<ModuleSettingsListDto>(StatusCodes.Status200OK)]
    public Task<ModuleSettingsListDto> UpdateModule(string moduleCode, [FromBody] UpdateModuleRequest request, [FromServices] UpdateModuleHandler handler, CancellationToken cancellationToken) =>
        handler.HandleAsync(moduleCode, request, cancellationToken);

    [HttpPut("module-order")]
    [EndpointSummary("Change the order of the modules in the sidebar")]
    [ProducesResponseType<ModuleSettingsListDto>(StatusCodes.Status200OK)]
    public Task<ModuleSettingsListDto> ReorderModules([FromBody] ReorderModulesRequest request, [FromServices] ReorderModulesHandler handler, CancellationToken cancellationToken) =>
        handler.HandleAsync(request, cancellationToken);
}