using Asp.Versioning;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using SolvoSky.Easm.Application.Catalog;

namespace SolvoSky.Easm.Api.Controllers;

/// <summary>
/// Platform catalogues served from the database (SRS 3.7, ADR 0002).
/// TEMPORARY: anonymous until sign-in exists (Phase B, task B9), then it requires an authenticated user and
/// returns only modules enabled for the organisation and allowed for the user. The registry contains no
/// customer data.
/// </summary>
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/catalog")]
[AllowAnonymous]
public sealed class CatalogController(GetModuleRegistryHandler getModuleRegistry) : ApiControllerBase
{
    [HttpGet("modules")]
    [EndpointSummary("Module registry for the workspace sidebar")]
    [ProducesResponseType<IReadOnlyList<ModuleDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ModuleDto>>> GetModules(CancellationToken cancellationToken) =>
        Ok(await getModuleRegistry.HandleAsync(cancellationToken));
}