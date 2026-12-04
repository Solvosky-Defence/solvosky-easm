using Asp.Versioning;

using Microsoft.AspNetCore.Mvc;

using SolvoSky.Easm.Application.Scanning;

namespace SolvoSky.Easm.Api.Controllers.Modules;

/// <summary>
/// InfraSight: table, summary and CSV export of each of its sub-modules
/// (/modules/infrasight/{subModuleCode}/findings | summary | export). The route only accepts this module's own sub-modules.
/// </summary>
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/modules/" + ScanModules.InfraSight + "/{subModuleCode:regex(^(" + ScanModules.TechStack + "|" + ScanModules.HistoricIp + ")$)}")]
[Tags("InfraSight")]
public sealed class InfraSightController : ModuleFindingsControllerBase
{
    protected override string ModuleCode => ScanModules.InfraSight;

    protected override string SubModuleCode => RouteData.Values["subModuleCode"] as string ?? string.Empty;
}
