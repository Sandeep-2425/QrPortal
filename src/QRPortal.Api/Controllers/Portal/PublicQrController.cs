using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using QRPortal.Api.Data;
using QRPortal.Api.DTOs.Portal;
using QRPortal.Api.Exceptions;
using QRPortal.Api.Models.Entities;
using QRPortal.Api.Models.Enums;

namespace QRPortal.Api.Controllers.Portal;

/// <summary>
/// The public QR page's API (FRD section 9): no login, product details only. It never returns documents; document access
/// needs the document password, which has no storage in the database yet, so that endpoint refuses explicitly.
/// </summary>
[ApiController]
[AllowAnonymous]
[EnableRateLimiting("public")]
[Route("api/public/qr")]
public sealed class PublicQrController(AppDbContext db, Microsoft.Extensions.Options.IOptions<QRPortal.Api.Configuration.QrOptions> options) : ControllerBase
{
    [HttpGet("{token}")]
    public async Task<PublicQrDto> Get(string token, CancellationToken ct)
    {
        token = (token ?? "").Trim();
        var ok = token.Length is >= 8 and <= 64 && token.All(char.IsLetterOrDigit);
        // Sales-order-less QR codes have no order or line: the customer comes from the batch's tenant, the product from the FG item.
        var hit = !ok ? null : await (from p in db.QrPanels.AsNoTracking().Where(x => x.QrToken == token && x.Status != PanelStatus.Voided)
                                      join h in db.QrHeaders on p.QrHeaderId equals h.Id
                                      join c in db.SapCustomers on h.PrimaryCustomerId equals c.Id
                                      join o0 in db.SapSalesOrders on h.SalesOrderId equals o0.Id into oj
                                      from o in oj.DefaultIfEmpty()
                                      join l0 in db.SapSalesOrderLines on h.SalesOrderLineId equals l0.Id into lj
                                      from l in lj.DefaultIfEmpty()
                                      join i0 in db.SapItems on h.ItemId equals i0.Id into ij
                                      from i in ij.DefaultIfEmpty()
                                      select new
                                      {
                                          p.Id, p.PrimaryCustomerId, p.QrCode, p.PanelCode, p.SequenceNo, p.DeliveryNoteLineId, h.PanelCount, ItemCode = h.FgCode,
                                          UnitPrice = l != null ? l.UnitPrice : null,
                                          Currency = l != null ? (l.PriceCurrency ?? (o != null ? o.DocCurrency : null)) : null,
                                          ItemDescription = l != null ? l.ItemDescription : i.ItemName,
                                          ItemId = h.ItemId ?? (l != null ? l.ItemId : null),
                                          CardName = o != null ? o.CardName : c.CardName,
                                          DocNum = o != null ? (int?)o.DocNum : null,
                                          Project = o != null ? o.Project : null,
                                          Da = db.DispatchAdvices.Where(d => d.Status == DispatchStatus.Issued &&
                                              db.DispatchAdviceLines.Any(x => x.QrPanelId == p.Id && x.DispatchAdviceId == d.Id)).Select(d => d.AdviceNo).FirstOrDefault(),
                                      }).FirstOrDefaultAsync(ct);

        db.QrScanLogs.Add(new QrScanLog
        {
            ScannedAtUtc = DateTime.UtcNow, QrPanelId = hit?.Id, PrimaryCustomerId = hit?.PrimaryCustomerId,
            ScannedToken = token.Length > 64 ? token[..64] : token, Result = hit is null ? ScanResult.Invalid : ScanResult.Valid,
            IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(), UserAgent = Request.Headers.UserAgent.ToString() is { Length: > 0 } ua ? ua[..Math.Min(ua.Length, 400)] : null,
        });
        await db.SaveChangesAsync(ct);
        if (hit is null) throw new NotFoundException("QR code not found.");

        string? type = hit.ItemId is { } iid
            ? await (from i in db.SapItems join g in db.SapItemGroups on i.ItemsGroupCode equals g.GroupNumber where i.Id == iid select g.GroupName).FirstOrDefaultAsync(ct) : null;
        var delivery = await QRPortal.Api.Services.Qr.QrDeliveryInfo.LoadAsync(db, hit.DeliveryNoteLineId, ct);
        var price = options.Value.ShowUnitPriceOnPublicPage;   // the page is public: anyone with the sticker can open it
        return new PublicQrDto(hit.QrCode, hit.PanelCode, hit.CardName, hit.ItemDescription, type, hit.ItemCode, hit.DocNum, hit.Da, hit.Project, hit.PanelCount,
            $"{hit.SequenceNo} of {hit.PanelCount}", delivery?.DeliveryDate, delivery?.DeliveryNo, price ? hit.UnitPrice : null, price ? hit.Currency : null);
    }

    [HttpPost("{token}/documents")]
    public IActionResult Documents(string token) => StatusCode(StatusCodes.Status501NotImplemented, new ProblemDetails
    {
        Title = "Not available yet",
        Detail = "Password-protected document access is not configured: the database has no document-password store yet.",
    });
}
