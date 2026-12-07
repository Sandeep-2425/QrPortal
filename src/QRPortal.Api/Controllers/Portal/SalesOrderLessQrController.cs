using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QRPortal.Api.DTOs.Portal;
using QRPortal.Api.Services.Interfaces;
using QRPortal.Api.Services;
using QRPortal.Api.Services.Portal;
using QRPortal.Api.Services.Qr;

namespace QRPortal.Api.Controllers.Portal;

/// <summary>
/// Sales-order-less QR codes: only to share documents, reason mandatory and kept in the generation history. Who may do it is
/// configuration (Qr:SalesOrderLessRoles, default Administrator) through the QrSalesOrderLess policy.
/// </summary>
[ApiController]
[Route("api/qr-codes/sales-order-less")]
[Authorize(Policy = Policies.QrSalesOrderLess)]
public sealed class SalesOrderLessQrController(ISalesOrderLessQrService service, ICurrentUser user) : ControllerBase
{
    /// <summary>Send a new clientRequestId (e.g. a GUID) per form; resubmitting the same id returns the same QR codes (replayed=true) instead of creating more.</summary>
    [HttpPost]
    public Task<SalesOrderLessResult> Create([FromBody] SalesOrderLessQrRequest body, CancellationToken ct) =>
        service.GenerateAsync(new SalesOrderLessRequest(body.PrimaryCustomerId, body.FgCode, body.Quantity, body.Reason, body.ClientRequestId), QrActor.From(user), ct);
}
