using Asp.Versioning;

using Microsoft.AspNetCore.Mvc;

using SolvoSky.Easm.Application.Scanning;

namespace SolvoSky.Easm.Api.Controllers.Modules;

/// <summary>
/// Mail Defense (code "mailshield"): table, summary and CSV export of each of its sub-modules
/// (/modules/mailshield/{subModuleCode}/findings | summary | export). The route only accepts this module's own sub-modules.
/// </summary>
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/modules/" + ScanModules.MailShield + "/{subModuleCode:regex(^(" + ScanModules.EmailSpoofing + "|" + ScanModules.MailSecurity + "|" + ScanModules.BimiRecords + ")$)}")]
[Tags("Mail Defense")]
public sealed class EmailSecurityController : ModuleFindingsControllerBase
{
    protected override string ModuleCode => ScanModules.MailShield;

    protected override string SubModuleCode => RouteData.Values["subModuleCode"] as string ?? string.Empty;
}