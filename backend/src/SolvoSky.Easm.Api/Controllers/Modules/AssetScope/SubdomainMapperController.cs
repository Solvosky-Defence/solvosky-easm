using Asp.Versioning;

using Microsoft.AspNetCore.Mvc;

using SolvoSky.Easm.Application.Scanning;

namespace SolvoSky.Easm.Api.Controllers.Modules.AssetScope;

/// <summary>AssetScope › Subdomain Mapper: subdomains found and proven by DNS.</summary>
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/modules/" + ScanModules.AssetScope + "/" + ScanModules.SubdomainMapper)]
[Tags("AssetScope · Subdomain Mapper")]
public sealed class SubdomainMapperController : ModuleFindingsControllerBase
{
    protected override string ModuleCode => ScanModules.AssetScope;

    protected override string SubModuleCode => ScanModules.SubdomainMapper;
}
