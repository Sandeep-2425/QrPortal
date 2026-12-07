using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QRPortal.Api.DTOs.Common;
using QRPortal.Api.Services.Interfaces;

namespace QRPortal.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/health")]
public sealed class HealthController(IHealthService healthService) : ControllerBase
{
    /// <summary>Liveness probe. Always 200 while the process is running.</summary>
    [HttpGet]
    [ProducesResponseType<HealthStatusDto>(StatusCodes.Status200OK)]
    public ActionResult<HealthStatusDto> Get() => Ok(healthService.GetLiveness());

    /// <summary>Readiness probe. 200 when SQL Server is reachable, otherwise 503.</summary>
    [HttpGet("ready")]
    [ProducesResponseType<HealthStatusDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<HealthStatusDto>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<HealthStatusDto>> GetReady(CancellationToken cancellationToken)
    {
        var result = await healthService.GetReadinessAsync(cancellationToken);
        return result.Status == "Healthy" ? Ok(result) : StatusCode(StatusCodes.Status503ServiceUnavailable, result);
    }
}
