using Asp.Versioning;

using Microsoft.AspNetCore.Mvc;

using SolvoSky.Easm.Application.Scanning;

namespace SolvoSky.Easm.Api.Controllers.Modules;

/// <summary>
/// AssetScope: table, summary and CSV export of each of its sub-modules
/// (/modules/assetscope/{subModuleCode}/findings | summary | export). The route only accepts this module's own sub-modules.
/// </summary>
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/modules/" + ScanModules.AssetScope + "/{subModuleCode:regex(^(" + ScanModules.SubdomainMapper + "|" + ScanModules.WhoisWatchGuard + ")$)}")]
[Tags("AssetScope")]
public sealed class AssetScopeController : ModuleFindingsControllerBase
{
    protected override string ModuleCode => ScanModules.AssetScope;

    protected override string SubModuleCode => RouteData.Values["subModuleCode"] as string ?? string.Empty;
}
