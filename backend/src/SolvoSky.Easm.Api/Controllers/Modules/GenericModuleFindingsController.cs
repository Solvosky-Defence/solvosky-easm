using Asp.Versioning;

using Microsoft.AspNetCore.Mvc;

namespace SolvoSky.Easm.Api.Controllers.Modules;

/// <summary>
/// Fallback for modules that do not have their own controller yet (their scanners are not built, so their tables
/// are empty). A module's own controller (e.g. AssetScope) always wins over this route because literal route
/// segments take precedence over parameters. When a module is built it gets its own controller in
/// Controllers/Modules/&lt;Module&gt;/ and nothing changes for the frontend.
/// </summary>
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/modules/{moduleCode:regex(^[[a-z0-9-]]{{1,50}}$)}/{subModuleCode:regex(^[[a-z0-9-]]{{1,50}}$)}")]
[Tags("Other modules")]
public sealed class GenericModuleFindingsController : ModuleFindingsControllerBase
{
    protected override string ModuleCode => RouteValue("moduleCode");

    protected override string SubModuleCode => RouteValue("subModuleCode");

    private string RouteValue(string key) => RouteData.Values[key] as string ?? string.Empty;
}
