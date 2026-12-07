using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QRPortal.Api.Data;
using QRPortal.Api.DTOs.Portal;
using QRPortal.Api.Exceptions;
using QRPortal.Api.Models.Enums;
using QRPortal.Api.Services;
using QRPortal.Api.Services.Portal;

namespace QRPortal.Api.Controllers.Portal;

/// <summary>
/// Read-only views of SAP-synchronised orders, dispatches, deliveries and products. Every query starts from IDataScope,
/// so the same endpoint serves all four portals with each caller seeing only their own records. No write endpoints here
/// (QR generation for an order is QrGenerationController).
/// </summary>
[ApiController]
[Route("api")]
[Authorize(Policy = Policies.PortalData)]
public sealed class OrdersController(AppDbContext db, IDataScope scope, QRPortal.Api.Services.Interfaces.ICurrentUser current,
    Microsoft.Extensions.Options.IOptions<QRPortal.Api.Configuration.QrOptions> qrOptions) : ControllerBase
{
    private static (int page, int size) Paging(int page, int pageSize) => (Math.Max(1, page), Math.Clamp(pageSize, 1, 100));

    /// <param name="view">Primary customers only (ignored for other portals):
    ///   "own" = the primary customer's own purchase orders (not attributed to any of its secondary customers);
    ///   "customers" = orders of its secondary customers. Both only narrow the caller's scope; neither can widen it.</param>
    /// <param name="secondaryCustomerId">With view=customers: one secondary customer of the caller's own tenant (else 404).</param>
    [HttpGet("sales-orders")]
    public async Task<PagedResult<SalesOrderRow>> Orders(string? q, int page = 1, int pageSize = 25, string? view = null,
        int? secondaryCustomerId = null, CancellationToken ct = default)
    {
        var (p, size) = Paging(page, pageSize);
        var query = scope.Orders();
        if (current.IsPrimaryCustomer)
        {
            if (string.Equals(view, "own", StringComparison.OrdinalIgnoreCase)) query = scope.NotAttributedToSecondary(query);
            else if (string.Equals(view, "customers", StringComparison.OrdinalIgnoreCase))
            {
                if (secondaryCustomerId is { } sid && !await db.SecondaryCustomers.AnyAsync(s => s.Id == sid && s.PrimaryCustomerId == current.PrimaryCustomerId, ct))
                    throw new NotFoundException("Secondary customer not found.");
                query = scope.AttributedToSecondary(query, secondaryCustomerId);
            }
        }
        if (!string.IsNullOrWhiteSpace(q))
        {
            var s = q.Trim();
            query = query.Where(o => o.DocNum.ToString().Contains(s) || o.CardName.Contains(s) ||
                (o.Project != null && o.Project.Contains(s)) || (o.NumAtCard != null && o.NumAtCard.Contains(s)) ||
                (o.ShipToCode != null && o.ShipToCode.Contains(s)));
        }
        var hideSecondary = current.IsSecondaryCustomer;     // a secondary customer never sees other customers' names
        var total = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(o => o.DocDate).ThenByDescending(o => o.DocNum).Skip((p - 1) * size).Take(size)
            .Select(o => new
            {
                o.Id, o.DocNum, o.DocDate, o.CardName, o.Project, o.NumAtCard, o.DocumentStatus, o.IsCancelled,
                Qty = o.Lines.Sum(l => (decimal?)l.Quantity) ?? 0,
                Qr = db.QrPanels.Count(x => x.Status != PanelStatus.Voided && db.QrHeaders.Any(h => h.Id == x.QrHeaderId && h.SalesOrderId == o.Id)),
                Lock = db.AsBuiltLocks.Where(a => a.SalesOrderId == o.Id).Select(a => (AsBuiltStatus?)a.Status).FirstOrDefault(),
                o.ShipToCode,
                Secondary = db.SecondaryCustomers.Where(s => !hideSecondary && s.PrimaryCustomerId == o.CustomerId &&
                        (db.SecondaryCustomerOrderAccesses.Any(a => a.SalesOrderId == o.Id && a.SecondaryCustomerId == s.Id) ||
                         (o.ShipToCode != null && db.SecondaryCustomerShipTos.Any(t => t.SecondaryCustomerId == s.Id && t.PrimaryCustomerId == o.CustomerId && t.ShipToCode == o.ShipToCode))))
                    .OrderBy(s => s.Name).Select(s => s.Name).FirstOrDefault(),
                o.CardCode, o.SalesPersonName, o.DocCurrency, o.DocRate, o.DocTotal, o.DocTotalFC,
                // line-level values summarised per order (scalar subqueries: one row per order, never one per line)
                LineCount = o.Lines.Count(),
                DeliveryFrom = o.Lines.Min(l => l.ShipDate),
                DeliveryTo = o.Lines.Max(l => l.ShipDate),
                DeliveryDates = o.Lines.Where(l => l.ShipDate != null).Select(l => l.ShipDate).Distinct().Count(),
                LinesLocal = o.Lines.Sum(l => l.LineTotal),
                LinesFC = o.Lines.Sum(l => l.LineTotalFC),
                VatLocal = o.Lines.Sum(l => l.VatSum),
                VatFC = o.Lines.Sum(l => l.VatSumFC),
                HsnLines = o.Lines.Count(l => l.HsnCode != null),
            }).ToListAsync(ct);

        // Distinct HSN codes of the orders on this page (one grouped query, not one per order).
        var pageIds = rows.Select(r => r.Id).ToList();
        var hsn = (await db.SapSalesOrderLines.AsNoTracking().Where(l => pageIds.Contains(l.SalesOrderId) && l.HsnCode != null)
                .Select(l => new { l.SalesOrderId, l.HsnCode }).Distinct().ToListAsync(ct))
            .GroupBy(x => x.SalesOrderId).ToDictionary(g => g.Key, g => (IReadOnlyList<string>)g.Select(x => x.HsnCode!).OrderBy(c => c).ToList());

        var prices = PricesVisible;
        return new(rows.Select(r => new SalesOrderRow(r.Id, r.DocNum, r.DocDate, r.CardName, r.Project, r.NumAtCard,
            r.IsCancelled ? "Cancelled" : r.DocumentStatus.Replace("bost_", ""), r.Qty, r.Qr, AsBuilt(r.Lock), r.ShipToCode, r.Secondary,
            r.CardCode, r.SalesPersonName, r.DocCurrency, prices ? InDocCurrency(r.DocRate, r.DocTotal, r.DocTotalFC) : null,
            r.LineCount, r.DeliveryFrom, r.DeliveryTo, r.DeliveryDates,
            prices ? InDocCurrency(r.DocRate, r.LinesLocal, r.LinesFC) : null, prices ? InDocCurrency(r.DocRate, r.VatLocal, r.VatFC) : null,
            hsn.GetValueOrDefault(r.Id) ?? [], r.HsnLines)).ToList(), total, p, size);
    }

    /// <summary>
    /// SAP prices on these orders are TriSquare's prices to the primary customer. A secondary customer buys from the primary
    /// customer, so it never sees them (amounts are left out of the response, not just hidden in the page).
    /// </summary>
    private bool PricesVisible => !current.IsSecondaryCustomer;

    /// <summary>
    /// SAP keeps amounts in the local currency and, for foreign-currency documents, also in the document currency (FC columns).
    /// A document in the local currency has rate 1 and FC = 0, so the rate tells which column holds the document-currency amount.
    /// Orders imported before the FC columns existed (rate unknown) fall back to the local amount.
    /// </summary>
    public static decimal? InDocCurrency(decimal? docRate, decimal? local, decimal? fc) =>
        docRate is { } r && r != 1m ? fc : local;


    /// <summary>One order with its lines. An order outside the caller's scope is reported as 404, never 403.</summary>
    [HttpGet("sales-orders/{id:int}")]
    public async Task<ActionResult<object>> Order(int id, CancellationToken ct)
    {
        var o = await scope.Orders().Where(x => x.Id == id).Select(x => new
        {
            x.Id, x.DocNum, x.DocDate, x.DocDueDate, x.CardCode, x.CardName, x.Project, x.NumAtCard, x.Comments, x.DocumentStatus, x.IsCancelled,
            x.SalesPersonName, x.DocCurrency, x.DocRate, x.DocTotal, x.DocTotalFC, x.VatSum, x.VatSumFC, x.DiscountSum, x.DiscountSumFC,
            x.FreightTotal, x.FreightTotalFC, x.RoundingDiff, x.RoundingDiffFC, x.CustomerId,
            PortalCustomer = db.PrimaryCustomers.Any(c => c.Id == x.CustomerId),
            Lock =db.AsBuiltLocks.Where(a => a.SalesOrderId == x.Id).Select(a => (AsBuiltStatus?)a.Status).FirstOrDefault(),
        }).FirstOrDefaultAsync(ct) ?? throw new NotFoundException("Sales order not found.");

        // SAP shows lines in VisOrder; LineNum is the stable key (and the order used before VisOrder was imported).
        var rows = await db.SapSalesOrderLines.AsNoTracking().Where(l => l.SalesOrderId == id)
            .OrderBy(l => l.VisualOrder ?? l.LineNum).ThenBy(l => l.LineNum)
            .Select(l => new
            {
                l.Id, l.LineNum, l.ItemCode, l.ItemDescription, l.Quantity, l.UomCode, l.UnitPrice, l.PriceCurrency, l.LineTotal, l.LineTotalFC,
                l.ShipDate, l.HsnCode, l.TaxCode, l.VatPercent, l.VatSum, l.VatSumFC, l.WarehouseCode, l.WarehouseName,
                Qr = db.QrPanels.Count(p => p.Status != PanelStatus.Voided && db.QrHeaders.Any(h => h.Id == p.QrHeaderId && h.SalesOrderLineId == l.Id)),
            }).ToListAsync(ct);

        // delivered quantity per line: valid (not cancelled) SAP deliveries based on the line; 1 unit = 1 panel
        var lineIds = rows.Select(r => r.Id).ToList();
        var delivs = await (from d in db.SapDeliveryNoteLines.AsNoTracking()
                            join n in db.SapDeliveryNotes.AsNoTracking() on d.DeliveryNoteId equals n.Id
                            where d.SalesOrderLineId != null && lineIds.Contains(d.SalesOrderLineId.Value) && !n.IsCancelled
                            select new { LineId = d.SalesOrderLineId!.Value, d.Quantity, n.DocNum }).ToListAsync(ct);
        var invalidated = await (from p in db.QrPanels.AsNoTracking()
                                 join h in db.QrHeaders.AsNoTracking() on p.QrHeaderId equals h.Id
                                 where h.SalesOrderLineId != null && lineIds.Contains(h.SalesOrderLineId.Value) && p.Status == PanelStatus.Voided
                                 group p by h.SalesOrderLineId into g select new { LineId = g.Key!.Value, Count = g.Count() }).ToDictionaryAsync(x => x.LineId, x => x.Count, ct);
        var failedLines = (await db.QrGenerationRuns.AsNoTracking().Where(r => r.SalesOrderId == id && r.Status == QrRunStatus.Failed && r.SalesOrderLineId != null)
            .Select(r => r.SalesOrderLineId!.Value).Distinct().ToListAsync(ct)).ToHashSet();
        var approved = (await db.SpecialApprovals.AsNoTracking().Where(a => a.SalesOrderId == id && a.Status == SpecialApprovalStatus.Active).Select(a => a.FgCode).ToListAsync(ct)).ToHashSet();

        var prices = PricesVisible;
        decimal? Doc(decimal? local, decimal? fc) => prices ? InDocCurrency(o.DocRate, local, fc) : null;
        var lines = rows.Select(l =>
        {
            var mine = delivs.Where(d => d.LineId == l.Id).ToList();
            var delivered = mine.Sum(d => d.Quantity);
            var panels = mine.Sum(d => QrGenerationService.Panels(d.Quantity));
            var open = Math.Max(0, l.Quantity - delivered);
            var pendingPanels = Math.Max(0, panels - l.Qr);
            var gateOpen = !qrOptions.Value.RequireAsBuiltLock || o.Lock == AsBuiltStatus.Locked || approved.Contains(l.ItemCode);
            var deliveryStatus = delivered <= 0 ? "Awaiting Delivery" : delivered < l.Quantity ? "Partially Delivered" : "Delivered";
            var qrStatus = panels == 0 ? "Awaiting Delivery"
                : pendingPanels == 0 ? "QR Generated"
                : failedLines.Contains(l.Id) ? "Generation Failed"
                : !gateOpen ? "Awaiting As-Built Lock"
                : l.Qr > 0 ? "Partially Generated" : "QR Pending";
            return new SalesOrderLineDto(l.Id, l.LineNum, l.ItemCode, l.ItemDescription, l.Quantity, l.Qr,
                l.UomCode, prices ? l.UnitPrice : null, prices ? l.PriceCurrency ?? o.DocCurrency : null, Doc(l.LineTotal, l.LineTotalFC), l.ShipDate,
                l.HsnCode, l.TaxCode, l.VatPercent, Doc(l.VatSum, l.VatSumFC), l.WarehouseCode, l.WarehouseName,
                panels, delivered, open, mine.Select(d => d.DocNum).Distinct().OrderBy(x => x).ToList(), deliveryStatus, qrStatus, invalidated.GetValueOrDefault(l.Id));
        }).ToList();
        var blocked = QrGenerationService.BlockedReason(o.IsCancelled, o.PortalCustomer);
        var qr = new SalesOrderQrInfo(lines.Sum(l => l.Panels), lines.Sum(l => l.QrGenerated),
            (current.IsAdministrator || current.IsPrimaryCustomer) && blocked is null, blocked, QrGenerationService.MaxPerRequest);
        var totals = prices
            ? new SalesOrderTotals(o.DocCurrency, lines.Sum(l => l.LineTotal ?? 0), Doc(o.DiscountSum, o.DiscountSumFC), Doc(o.FreightTotal, o.FreightTotalFC),
                Doc(o.VatSum, o.VatSumFC), Doc(o.RoundingDiff, o.RoundingDiffFC), Doc(o.DocTotal, o.DocTotalFC))
            : null;
        return new { o.Id, o.DocNum, o.DocDate, o.DocDueDate, customer = o.CardName, o.Project, customerPo = o.NumAtCard, o.Comments,
            status = o.IsCancelled ? "Cancelled" : o.DocumentStatus.Replace("bost_", ""), asBuilt = AsBuilt(o.Lock), lines,
            customerCode = o.CardCode, salesPerson = o.SalesPersonName, currency = o.DocCurrency, pricesVisible = prices, totals, qr };
    }

    [HttpGet("dispatch-advices")]
    public async Task<PagedResult<DispatchRow>> Dispatches(string? q, int page = 1, int pageSize = 25, CancellationToken ct = default)
    {
        var (p, size) = Paging(page, pageSize);
        var query = from d in scope.Dispatches()
                    join o in db.SapSalesOrders on d.SalesOrderId equals o.Id
                    select new { d, o };
        if (!string.IsNullOrWhiteSpace(q))
        {
            var s = q.Trim();
            query = query.Where(x => x.d.AdviceNo.Contains(s) || x.o.DocNum.ToString().Contains(s) || x.o.CardName.Contains(s));
        }
        var total = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(x => x.d.DispatchDate).ThenByDescending(x => x.d.Id).Skip((p - 1) * size).Take(size)
            .Select(x => new
            {
                x.d.Id, x.d.AdviceNo, x.d.DispatchDate, x.d.SalesOrderId, x.o.DocNum, x.o.CardName, x.d.Status, x.d.VehicleNo,
                Qty = db.DispatchAdviceLines.Where(l => l.DispatchAdviceId == x.d.Id).Sum(l => (decimal?)l.Quantity) ?? 0,
                Delivery = db.SapDeliveryNotes.Where(n => n.Id == x.d.DeliveryNoteId).Select(n => (int?)n.DocNum).FirstOrDefault(),
            }).ToListAsync(ct);
        return new(rows.Select(r => new DispatchRow(r.Id, r.AdviceNo, r.DispatchDate, r.SalesOrderId, r.DocNum, r.CardName, r.Status.ToString(), r.Qty, r.Delivery, r.VehicleNo)).ToList(), total, p, size);
    }

    [HttpGet("deliveries")]
    public async Task<PagedResult<DeliveryRow>> Deliveries(string? q, int page = 1, int pageSize = 25, CancellationToken ct = default)
    {
        var (p, size) = Paging(page, pageSize);
        var query = scope.Deliveries();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var s = q.Trim();
            query = query.Where(d => d.DocNum.ToString().Contains(s) || d.CardName.Contains(s) || (d.Project != null && d.Project.Contains(s)));
        }
        var total = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(d => d.DocDate).ThenByDescending(d => d.DocNum).Skip((p - 1) * size).Take(size)
            .Select(d => new { d.Id, d.DocNum, d.DocDate, d.CardName, d.Project, d.DocumentStatus, d.IsCancelled, Qty = d.Lines.Sum(l => (decimal?)l.Quantity) ?? 0 })
            .ToListAsync(ct);
        return new(rows.Select(r => new DeliveryRow(r.Id, r.DocNum, r.DocDate, r.CardName, r.Project,
            r.IsCancelled ? "Cancelled" : r.DocumentStatus.Replace("bost_", ""), r.Qty)).ToList(), total, p, size);
    }

    /// <summary>Products / panels: one row per order line with ordered, dispatched and QR figures.</summary>
    [HttpGet("products")]
    public async Task<PagedResult<ProductRow>> Products(string? q, int page = 1, int pageSize = 25, CancellationToken ct = default)
    {
        var (p, size) = Paging(page, pageSize);
        var query = from l in scope.OrderLines()
                    join o in db.SapSalesOrders on l.SalesOrderId equals o.Id
                    select new { l, o };
        if (!string.IsNullOrWhiteSpace(q))
        {
            var s = q.Trim();
            query = query.Where(x => x.l.ItemCode.Contains(s) || (x.l.ItemDescription != null && x.l.ItemDescription.Contains(s)) || x.o.DocNum.ToString().Contains(s));
        }
        var total = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(x => x.o.DocDate).ThenBy(x => x.l.LineNum).Skip((p - 1) * size).Take(size)
            .Select(x => new
            {
                x.l.ItemCode, x.l.ItemDescription, x.o.Id, x.o.DocNum, x.o.CardName, x.l.Quantity,
                Dispatched = db.DispatchAdviceLines.Where(d => d.SalesOrderLineId == x.l.Id &&
                    scope.Dispatches().Any(a => a.Id == d.DispatchAdviceId)).Sum(d => (decimal?)d.Quantity) ?? 0,
                Qr = db.QrPanels.Count(pp => pp.Status != PanelStatus.Voided && db.QrHeaders.Any(h => h.Id == pp.QrHeaderId && h.SalesOrderLineId == x.l.Id)),
            }).ToListAsync(ct);
        return new(rows.Select(r => new ProductRow(r.ItemCode, r.ItemDescription, r.Id, r.DocNum, r.CardName, r.Quantity, r.Dispatched, r.Qr,
            (int)Math.Max(0, r.Quantity - r.Qr))).ToList(), total, p, size);
    }

    internal static string AsBuilt(AsBuiltStatus? s) => s switch
    {
        AsBuiltStatus.Locked => "Locked",
        AsBuiltStatus.PendingApproval => "Pending approval",
        _ => "Pending",
    };
}
