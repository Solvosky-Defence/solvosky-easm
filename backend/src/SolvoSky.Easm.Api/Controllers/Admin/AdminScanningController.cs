using Asp.Versioning;

using Microsoft.AspNetCore.Mvc;

using SolvoSky.Easm.Api.Security;
using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Application.Workspace;

namespace SolvoSky.Easm.Api.Controllers.Admin;

[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/admin/scanning")]
public sealed class AdminScanningController : AdminControllerBase
{
    [HttpGet]
    [RequirePermission(Permissions.ScansStart)]
    [EndpointSummary("Platform scanning status: kill switch, daily manual limit, queued and running scans")]
    [ProducesResponseType<ScanningStatusDto>(StatusCodes.Status200OK)]
    public Task<ScanningStatusDto> Status([FromServices] GetScanningStatusHandler handler, CancellationToken cancellationToken) =>
        handler.HandleAsync(cancellationToken);

    [HttpPut("kill-switch")]
    [RequirePermission(Permissions.PlatformSettingsManage)]
    [EndpointSummary("Switch scanning on or off platform-wide (off stops every scan at once); asks for the password and authenticator code again")]
    [ProducesResponseType<ScanningStatusDto>(StatusCodes.Status200OK)]
    public Task<ScanningStatusDto> SetKillSwitch([FromBody] SetScanningEnabledRequest request, [FromServices] SetScanningEnabledHandler handler, CancellationToken cancellationToken) =>
        handler.HandleAsync(request, cancellationToken);
}