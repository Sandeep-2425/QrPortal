using Microsoft.EntityFrameworkCore;
using QRPortal.Api.Data;
using QRPortal.Api.DTOs.Portal;
using QRPortal.Api.Exceptions;
using QRPortal.Api.Models.Entities;

namespace QRPortal.Api.Services.Portal;

/// <summary>
/// SAP ship-to links (app.SecondaryCustomerShipTo). ORDR.ShipToCode names the party a primary customer's order is shipped to,
/// which is the primary customer's own customer; linking a ship-to to a secondary customer gives that secondary customer every
/// order of the primary with that ship-to. Used by secondary-customer management and by registration approval.
/// Callers authorise first: these helpers only check that the ship-to really occurs on the tenant's own orders.
/// </summary>
public static class ShipToLinks
{
    public static async Task<List<ShipToOption>> OptionsAsync(AppDbContext db, int primaryCustomerId, CancellationToken ct)
    {
        var codes = await db.SapSalesOrders.AsNoTracking().Where(o => o.CustomerId == primaryCustomerId && o.ShipToCode != null)
            .GroupBy(o => o.ShipToCode!).Select(g => new { Code = g.Key, Orders = g.Count(), Last = g.Max(o => o.DocDate) }).ToListAsync(ct);
        var links = await db.SecondaryCustomerShipTos.AsNoTracking().Where(t => t.PrimaryCustomerId == primaryCustomerId)
            .Join(db.SecondaryCustomers, t => t.SecondaryCustomerId, s => s.Id, (t, s) => new { t.ShipToCode, s.Id, s.Name }).ToListAsync(ct);
        return codes.Select(c =>
        {
            var l = links.FirstOrDefault(x => string.Equals(x.ShipToCode, c.Code, StringComparison.OrdinalIgnoreCase));
            return new ShipToOption(c.Code, c.Orders, c.Last, l?.Id, l?.Name);
        }).OrderByDescending(x => x.Orders).ThenBy(x => x.ShipToCode).ToList();
    }


    /// <summary>Stages the ship-to links of one secondary customer (caller saves). Validates every code against the tenant's own orders.</summary>
    public static async Task<List<string>> SetAsync(AppDbContext db, SecondaryCustomer s, IEnumerable<string>? requested, int? byUserId, CancellationToken ct)
    {
        var wanted = (requested ?? []).Where(c => !string.IsNullOrWhiteSpace(c)).Select(c => c.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (wanted.Count > 0)
        {
            var known = await db.SapSalesOrders.Where(o => o.CustomerId == s.PrimaryCustomerId && o.ShipToCode != null && wanted.Contains(o.ShipToCode))
                .Select(o => o.ShipToCode!).Distinct().ToListAsync(ct);
            var unknown = wanted.Where(w => !known.Contains(w, StringComparer.OrdinalIgnoreCase)).ToList();
            if (unknown.Count > 0) throw new AppException("Not a ship-to on this customer's SAP orders: " + string.Join(", ", unknown.Take(5)));
            var takenBy = await db.SecondaryCustomerShipTos.Where(t => t.PrimaryCustomerId == s.PrimaryCustomerId && t.SecondaryCustomerId != s.Id && wanted.Contains(t.ShipToCode))
                .Join(db.SecondaryCustomers, t => t.SecondaryCustomerId, x => x.Id, (t, x) => t.ShipToCode + " (" + x.Name + ")").ToListAsync(ct);
            if (takenBy.Count > 0) throw new ConflictException("Already linked to another secondary customer: " + string.Join(", ", takenBy.Take(5)));
            wanted = known;                                              // SAP's own spelling
        }
        var existing = await db.SecondaryCustomerShipTos.Where(t => t.SecondaryCustomerId == s.Id).ToListAsync(ct);
        db.SecondaryCustomerShipTos.RemoveRange(existing.Where(e => !wanted.Contains(e.ShipToCode, StringComparer.OrdinalIgnoreCase)));
        db.SecondaryCustomerShipTos.AddRange(wanted.Where(w => !existing.Any(e => string.Equals(e.ShipToCode, w, StringComparison.OrdinalIgnoreCase)))
            .Select(w => new SecondaryCustomerShipTo { PrimaryCustomerId = s.PrimaryCustomerId, SecondaryCustomerId = s.Id, ShipToCode = w,
                GrantedAtUtc = DateTime.UtcNow, GrantedByUserId = byUserId }));
        return wanted;
    }
}
