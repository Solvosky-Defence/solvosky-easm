using Asp.Versioning;

using Microsoft.AspNetCore.Mvc;

using SolvoSky.Easm.Api.Security;
using SolvoSky.Easm.Application.Dashboard;
using SolvoSky.Easm.Application.Workspace;

namespace SolvoSky.Easm.Api.Controllers;

/// <summary>Organisation dashboard widgets. The organisation comes from the token; nothing of others is visible.</summary>
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/dashboard")]
[Tags("Dashboard")]
public sealed class DashboardController : ApiControllerBase
{
    [HttpGet("overview")]
    [RequirePermission(Permissions.FindingsView)]
    [EndpointSummary("Overview page: security rating, open findings by severity, 30-day activity, most serious findings and each module")]
    [ProducesResponseType<OverviewDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<OverviewDto>> Overview([FromServices] GetOverviewHandler handler, CancellationToken cancellationToken) =>
        Ok(await handler.HandleAsync(cancellationToken));

    [HttpGet("insights")]
    [RequirePermission(Permissions.FindingsView)]
    [EndpointSummary("Overview insights: certificates and domains expiring soon, changes of the last 7 days, most exposed hosts and findings age")]
    [ProducesResponseType<InsightsDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<InsightsDto>> Insights([FromServices] GetInsightsHandler handler, CancellationToken cancellationToken) =>
        Ok(await handler.HandleAsync(cancellationToken));

    [HttpGet("threat-map")]
    [RequirePermission(Permissions.FindingsView)]
    [EndpointSummary("Global Threat Map: where the organisation's exposed IP addresses are located, with open findings per place")]
    [ProducesResponseType<ThreatMapDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ThreatMapDto>> ThreatMap([FromServices] GetThreatMapHandler handler, CancellationToken cancellationToken) =>
        Ok(await handler.HandleAsync(cancellationToken));
}