using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using SolvoSky.Easm.Api.Security;
using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Application.Findings;

namespace SolvoSky.Easm.Api.Controllers.Admin;

// Super Admin Panel API (SRS 4). Every endpoint requires a Super Admin signed in through the CPanel login
// (separate token audience, SEC-AUTH-12); everything else gets 401/403. All changes are written to the audit log.

/// <summary>Base for CPanel controllers: Super Admin policy on every action.</summary>
[Authorize(Policy = AuthPolicies.SuperAdmin)]
public abstract class AdminControllerBase : ApiControllerBase
{
    /// <summary>Module codes in routes: lower-case letters, digits and hyphens.</summary>
    protected const string ModuleCodeRoute = "{moduleCode:regex(^[[a-z0-9-]]{{1,50}}$)}";

    /// <summary>A history export as a download; never cached (it can contain customer business data).</summary>
    protected IActionResult Download(ExportFile file)
    {
        ArgumentNullException.ThrowIfNull(file);
        Response.Headers.CacheControl = "no-store";
        return File(file.Content, file.ContentType, file.FileName);
    }
}