using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QRPortal.Api.Services;
using QRPortal.Api.Services.Portal;

namespace QRPortal.Api.Controllers.Portal;

/// <summary>
/// Generate QR for a sales order (the "Generate QR" button of the order drawer): administrators, and a primary customer for its own
/// orders. Secondary customers and auditors cannot. The as-built / special-approval gate applies to everyone.
/// </summary>
[ApiController]
[Route("api/sales-orders")]
[Authorize(Policy = Policies.AdminOrPrimary)]
public sealed class QrGenerationController(IQrGenerationService qr) : ControllerBase
{
    /// <param name="lineIds">Lines to generate for; empty or missing = every line of the order.</param>
    public sealed record GenerateQrRequest(int[]? LineIds);

    /// <summary>Creates QR codes for the panels of the selected lines that do not have one yet (409 when there are none).</summary>
    [HttpPost("{id:int}/qr-codes")]
    public Task<QrGenerationResult> Generate(int id, [FromBody] GenerateQrRequest? body, CancellationToken ct) =>
        qr.GenerateForOrderAsync(id, body?.LineIds, ct);
}
