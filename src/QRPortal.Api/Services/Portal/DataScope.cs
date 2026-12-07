using Microsoft.EntityFrameworkCore;
using QRPortal.Api.Data;
using QRPortal.Api.Models.Entities;
using QRPortal.Api.Models.Enums;
using QRPortal.Api.Services.Interfaces;

namespace QRPortal.Api.Services.Portal;

/// <summary>
/// Record-level scope for the signed-in user. Every portal query starts from one of these sets, so a customer can never
/// reach a row outside their own data, whatever id they put in a URL. It fails closed: an unknown caller gets nothing.
///   Administrator / Auditor : everything          Primary customer : own customer's records
///   Secondary customer      : only their own orders (and what hangs off those orders): orders their primary customer mapped
///                             to them, and orders whose SAP ship-to is linked to them
/// </summary>
public interface IDataScope
{
    /// <summary>True for customer logins: only customer-visible documents and issued dispatch advices are shown.</summary>
    bool CustomerFacing { get; }
    IQueryable<SapSalesOrder> Orders();
    IQueryable<SapSalesOrder> AttributedToSecondary(IQueryable<SapSalesOrder> orders, int? secondaryCustomerId);
    IQueryable<SapSalesOrder> NotAttributedToSecondary(IQueryable<SapSalesOrder> orders);
    IQueryable<SapSalesOrderLine> OrderLines();
    IQueryable<QrPanel> Panels();
    IQueryable<DispatchAdvice> Dispatches();
    IQueryable<SapDeliveryNote> Deliveries();
    /// <summary>Document maps the caller may see (customer-hidden documents removed for customer logins).</summary>
    IQueryable<QrDocumentMap> DocumentMaps();
    Task<bool> CanDownloadQrAsync(CancellationToken ct);
}

public sealed class DataScope(AppDbContext db, ICurrentUser user) : IDataScope
{
    public bool CustomerFacing => user.IsPrimaryCustomer || user.IsSecondaryCustomer;

    private bool SeesAll => user.IsInternal && (user.IsAdministrator || user.IsAuditor);

    public IQueryable<SapSalesOrder> Orders()
    {
        var orders = db.SapSalesOrders.AsNoTracking();
        if (SeesAll) return orders;

        if (user.IsPrimaryCustomer && user.PrimaryCustomerId is { } pc)
            return orders.Where(o => o.CustomerId == pc);

        if (user.IsSecondaryCustomer && user.PrimaryCustomerId is { } spc && user.SecondaryCustomerId is { } sc)
            return AttributedToSecondary(orders.Where(o => o.CustomerId == spc), sc);

        return orders.Where(_ => false);
    }

    /// <summary>
    /// Orders that belong to a secondary customer of the order's own primary customer: mapped to it order by order
    /// (SecondaryCustomerOrderAccess), or carrying a SAP ship-to linked to it (SecondaryCustomerShipTo).
    /// secondaryCustomerId null = any secondary customer. Only narrows the set passed in; never widens it.
    /// </summary>
    public IQueryable<SapSalesOrder> AttributedToSecondary(IQueryable<SapSalesOrder> orders, int? secondaryCustomerId) =>
        orders.Where(o =>
            db.SecondaryCustomerOrderAccesses.Any(a => a.SalesOrderId == o.Id && a.PrimaryCustomerId == o.CustomerId &&
                (secondaryCustomerId == null || a.SecondaryCustomerId == secondaryCustomerId)) ||
            (o.ShipToCode != null && db.SecondaryCustomerShipTos.Any(t => t.PrimaryCustomerId == o.CustomerId && t.ShipToCode == o.ShipToCode &&
                (secondaryCustomerId == null || t.SecondaryCustomerId == secondaryCustomerId))));

    /// <summary>Orders not attributed to any secondary customer: the primary customer's own purchase orders.</summary>
    public IQueryable<SapSalesOrder> NotAttributedToSecondary(IQueryable<SapSalesOrder> orders) =>
        orders.Where(o =>
            !db.SecondaryCustomerOrderAccesses.Any(a => a.SalesOrderId == o.Id && a.PrimaryCustomerId == o.CustomerId) &&
            !(o.ShipToCode != null && db.SecondaryCustomerShipTos.Any(t => t.PrimaryCustomerId == o.CustomerId && t.ShipToCode == o.ShipToCode)));

    public IQueryable<SapSalesOrderLine> OrderLines()
    {
        var ids = Orders().Select(o => o.Id);
        return db.SapSalesOrderLines.AsNoTracking().Where(l => ids.Contains(l.SalesOrderId));
    }

    public IQueryable<QrPanel> Panels()
    {
        var ids = Orders().Select(o => o.Id);
        // Sales-order-less QR codes belong to a customer, not an order: staff see all, a primary customer sees its own,
        // secondary customers (whose access is order-based) see none.
        var soLessAll = SeesAll;
        int? soLessTenant = user.IsPrimaryCustomer ? user.PrimaryCustomerId : null;
        return db.QrPanels.AsNoTracking().Where(p => p.Status != PanelStatus.Voided &&
            db.QrHeaders.Any(h => h.Id == p.QrHeaderId &&
                ((h.SalesOrderId != null && ids.Contains(h.SalesOrderId.Value)) ||
                 (h.SourceType == QrOrigin.SalesOrderLess && (soLessAll || (soLessTenant != null && h.PrimaryCustomerId == soLessTenant))))));
    }

    public IQueryable<DispatchAdvice> Dispatches()
    {
        var ids = Orders().Select(o => o.Id);
        var q = db.DispatchAdvices.AsNoTracking().Where(d => ids.Contains(d.SalesOrderId));
        return CustomerFacing ? q.Where(d => d.Status == DispatchStatus.Issued) : q;
    }

    public IQueryable<SapDeliveryNote> Deliveries()
    {
        if (SeesAll) return db.SapDeliveryNotes.AsNoTracking();
        var ids = Orders().Select(o => o.Id);
        return db.SapDeliveryNotes.AsNoTracking().Where(d => d.Lines.Any(l =>
            db.SapSalesOrderLines.Any(sl => sl.Id == l.SalesOrderLineId && ids.Contains(sl.SalesOrderId))));
    }

    public IQueryable<QrDocumentMap> DocumentMaps()
    {
        var headerIds = Panels().Select(p => p.QrHeaderId).Distinct();
        var q = db.QrDocumentMaps.AsNoTracking().Where(m => headerIds.Contains(m.QrHeaderId) &&
            db.Documents.Any(d => d.Id == m.DocumentId && !d.IsDeleted));
        return CustomerFacing ? q.Where(m => m.IsVisibleToCustomer) : q;
    }

    public async Task<bool> CanDownloadQrAsync(CancellationToken ct)
    {
        if (user.IsAdministrator || user.IsPrimaryCustomer) return true;
        if (user.IsSecondaryCustomer && user.SecondaryCustomerId is { } sc)
            return await db.SecondaryCustomers.AnyAsync(s => s.Id == sc && s.IsActive && s.CanDownloadQr, ct);
        return false;   // auditors are read-only
    }
}
