using Asp.Versioning;

using Microsoft.AspNetCore.Mvc;

using SolvoSky.Easm.Application.Catalog;

namespace SolvoSky.Easm.Api.Controllers;

/// <summary>
/// Platform catalogues served from the database (SRS 3.7, ADR 0002). The full module registry, for any signed-in
/// user (the CPanel uses it to pick modules). The workspace sidebar uses <c>GET /workspace/modules</c>, which is
/// limited to the organisation's subscription.
/// </summary>
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/catalog")]
public sealed class CatalogController(GetModuleRegistryHandler getModuleRegistry) : ApiControllerBase
{
    [HttpGet("modules")]
    [EndpointSummary("Module registry for the workspace sidebar")]
    [ProducesResponseType<IReadOnlyList<ModuleDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ModuleDto>>> GetModules(CancellationToken cancellationToken) =>
        Ok(await getModuleRegistry.HandleAsync(cancellationToken));
}