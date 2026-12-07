using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QRPortal.Api.DTOs.Portal;
using QRPortal.Api.Services;
using QRPortal.Api.Services.Portal;

namespace QRPortal.Api.Controllers.Portal;

/// <summary>Dashboard tiles for whichever of the four portals the caller belongs to.</summary>
[ApiController]
[Route("api/dashboard")]
[Authorize(Policy = Policies.PortalData)]
public sealed class DashboardController(IDashboardService dashboard) : ControllerBase
{
    [HttpGet]
    public Task<DashboardDto> Get(CancellationToken ct) => dashboard.GetAsync(ct);
}
