using Asp.Versioning;

using Microsoft.AspNetCore.Mvc;

using SolvoSky.Easm.Application.Scanning;

namespace SolvoSky.Easm.Api.Controllers.Modules.AssetScope;

/// <summary>AssetScope › WHOIS WatchGuard: domain registration, expiry and registrar changes.</summary>
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/modules/" + ScanModules.AssetScope + "/" + ScanModules.WhoisWatchGuard)]
[Tags("AssetScope · WHOIS WatchGuard")]
public sealed class WhoisWatchGuardController : ModuleFindingsControllerBase
{
    protected override string ModuleCode => ScanModules.AssetScope;

    protected override string SubModuleCode => ScanModules.WhoisWatchGuard;
}
