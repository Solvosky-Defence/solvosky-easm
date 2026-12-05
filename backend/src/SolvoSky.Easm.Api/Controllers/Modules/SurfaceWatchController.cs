using Asp.Versioning;

using Microsoft.AspNetCore.Mvc;

using SolvoSky.Easm.Application.Scanning;

namespace SolvoSky.Easm.Api.Controllers.Modules;

/// <summary>
/// SurfaceWatch: table, summary and CSV export of its scanned sub-modules
/// (/modules/surfacewatch/{subModuleCode}/findings | summary | export). The route only accepts this module's own
/// scanned sub-modules; the others (Open Ports, Subdomain Takeover, WAFlyzer) are served by the generic controller
/// until their scanners are added here.
/// </summary>
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/modules/" + ScanModules.SurfaceWatch + "/{subModuleCode:regex(^(" + ScanModules.HeaderHealth + "|" + ScanModules.CertPulse + "|" + ScanModules.OpenPorts + ")$)}")]
[Tags("SurfaceWatch")]
public sealed class SurfaceWatchController : ModuleFindingsControllerBase
{
    protected override string ModuleCode => ScanModules.SurfaceWatch;

    protected override string SubModuleCode => RouteData.Values["subModuleCode"] as string ?? string.Empty;
}