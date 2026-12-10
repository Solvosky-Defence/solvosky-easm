using Asp.Versioning;

using Microsoft.AspNetCore.Mvc;

using SolvoSky.Easm.Api.Common;
using SolvoSky.Easm.Api.Security;
using SolvoSky.Easm.Application.Settings;
using SolvoSky.Easm.Application.Workspace;

namespace SolvoSky.Easm.Api.Controllers.Admin;

/// <summary>Platform settings → Providers &amp; e-mail. Shows whether a key is set, never the key itself.</summary>
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/admin/settings/integrations")]
[RequirePermission(Permissions.PlatformSettingsManage)]
public sealed class AdminIntegrationsController : AdminControllerBase
{
    [HttpGet]
    [EndpointSummary("Outside services and e-mail: is a key set?")]
    [ProducesResponseType<IntegrationsDto>(StatusCodes.Status200OK)]
    public IntegrationsDto Get([FromServices] GetIntegrationsHandler handler) => handler.Handle();

    // Each test is a request to an outside service: the hourly per-user "scan" window keeps them rare.
    [HttpPost("{code:regex(^[[a-z]]{{1,30}}$)}/test")]
    [ScanRateLimit]
    [EndpointSummary("Test the connection to one provider with the configured key")]
    [ProducesResponseType<IntegrationTestResult>(StatusCodes.Status200OK)]
    public Task<IntegrationTestResult> Test(string code, [FromServices] TestProviderHandler handler, CancellationToken cancellationToken) =>
        handler.HandleAsync(code, cancellationToken);

    [HttpPost("test-email")]
    [ScanRateLimit]
    [EndpointSummary("Send a test e-mail to the signed-in Super Admin")]
    [ProducesResponseType<IntegrationTestResult>(StatusCodes.Status200OK)]
    public Task<IntegrationTestResult> TestEmail([FromServices] SendTestEmailHandler handler, CancellationToken cancellationToken) =>
        handler.HandleAsync(cancellationToken);
}