using Asp.Versioning;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace SolvoSky.Easm.Api.Controllers;

/// <summary>Public, minimal API information. Exposes no versions of libraries, hosts or environment details.</summary>
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/system")]
[AllowAnonymous]
public sealed class SystemController : ApiControllerBase
{
    [HttpGet("info")]
    [EndpointSummary("Basic API information")]
    [ProducesResponseType<SystemInfoResponse>(StatusCodes.Status200OK)]
    public ActionResult<SystemInfoResponse> GetInfo() => Ok(new SystemInfoResponse("SolvoSky EASM API", "1.0"));
}

public sealed record SystemInfoResponse(string Name, string ApiVersion);