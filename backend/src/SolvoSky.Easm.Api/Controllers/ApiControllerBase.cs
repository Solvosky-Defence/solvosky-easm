using Microsoft.AspNetCore.Mvc;

namespace SolvoSky.Easm.Api.Controllers;

/// <summary>
/// Base for all API controllers. Controllers stay thin: bind input → call a use-case handler → return result
/// (docs/foundation/01). Routes follow <c>api/v{version:apiVersion}/…</c> (docs/foundation/06).
/// </summary>
[ApiController]
public abstract class ApiControllerBase : ControllerBase
{
}