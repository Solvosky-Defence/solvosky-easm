using Asp.Versioning;

using Microsoft.AspNetCore.Mvc;

using SolvoSky.Easm.Application.Scanning;

namespace SolvoSky.Easm.Api.Controllers.Modules;

/// <summary>
/// Surface Intelligence (code "surfacewatch"): table, summary and CSV export of its scanned sub-modules
/// (/modules/surfacewatch/{subModuleCode}/findings | summary | export), including Admin Exposure (formerly VulnIntel
/// Admin Portal). The route only accepts these sub-modules; the others (Dead Domain, WAF Status) are served by the
/// generic controller until they are added here.
/// </summary>
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/modules/" + ScanModules.SurfaceWatch + "/{subModuleCode:regex(^(" + ScanModules.HeaderHealth + "|" + ScanModules.CertPulse + "|" + ScanModules.OpenPorts + "|" + ScanModules.AdminPortal + ")$)}")]
[Tags("Surface Intelligence")]
public sealed class SurfaceWatchController : ModuleFindingsControllerBase
{
    protected override string ModuleCode => ScanModules.SurfaceWatch;

    protected override string SubModuleCode => RouteData.Values["subModuleCode"] as string ?? string.Empty;
}