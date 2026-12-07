using Microsoft.EntityFrameworkCore;
using QRPortal.Api.Data;
using QRPortal.Api.DTOs.Portal;
using QRPortal.Api.Models.Enums;
using QRPortal.Api.Services.Interfaces;

namespace QRPortal.Api.Services.Portal;

public interface IDashboardService { Task<DashboardDto> GetAsync(CancellationToken ct); }

/// <summary>Dashboard figures, all read from the QRPortal database through the caller's data scope (never hard-coded).</summary>
public sealed class DashboardService(AppDbContext db, IDataScope scope, ICurrentUser user) : IDashboardService
{
    private const string NoSpecialApproval = "Needs a special-approval table (approver, reason, date); not in the database yet.";

    public async Task<DashboardDto> GetAsync(CancellationToken ct)
    {
        var portal = user.IsSecondaryCustomer ? PortalNames.SecondaryCustomer
            : user.IsPrimaryCustomer ? PortalNames.PrimaryCustomer
            : user.IsAuditor ? PortalNames.Auditor : PortalNames.Administrator;

        var orders = scope.Orders();
        var ids = orders.Select(o => o.Id);
        var ordered = await scope.OrderLines().SumAsync(l => (decimal?)l.Quantity, ct) ?? 0;
        var panels = scope.Panels();
        var qrCount = await panels.CountAsync(ct);
        var pendingQr = (long)Math.Max(0, ordered - qrCount);
        var docs = await scope.DocumentMaps().Select(m => m.DocumentId).Distinct().CountAsync(ct);
        var (slots, covered) = await Coverage(ct);
        var locked = await db.AsBuiltLocks.CountAsync(a => a.Status == AsBuiltStatus.Locked && ids.Contains(a.SalesOrderId), ct);
        var orderCount = await orders.CountAsync(o => !o.IsCancelled, ct);
        var asBuiltPending = Math.Max(0, orderCount - locked);
        var da = await scope.Dispatches().CountAsync(ct);

        IReadOnlyList<StatDto> stats;
        switch (portal)
        {
            case PortalNames.SecondaryCustomer:
                stats =
                [
                    new("orders", "Purchase Orders", orderCount, "Your own orders only"),
                    new("products", "Total Products", await scope.OrderLines().Select(l => l.ItemCode).Distinct().CountAsync(ct)),
                    new("dispatched", "Total Dispatched Panels", (long)(await DispatchedQty(ct))),
                    new("qr", "Total QR Codes", qrCount),
                    new("docs", "Available Documents", covered, "Folders with a document"),
                    new("pending", "Pending Documents", slots - covered, "Folders still empty", "red"),
                ];
                break;

            case PortalNames.PrimaryCustomer:
                stats =
                [
                    new("orders", "Total Sales Orders", orderCount),
                    new("da", "Total Dispatch Advices", da),
                    new("panels", "Total Panels", (long)ordered, "Ordered quantity"),
                    new("qr", "Total QR Codes Generated", qrCount),
                    new("pendingqr", "Panels Pending QR", pendingQr, null, "red"),
                    new("locked", "As-built Locked", locked),
                    new("aspending", "As-built Pending", asBuiltPending, null, "red"),
                    new("docs", "Total Documents Uploaded", docs),
                    new("secondary", "Total Secondary Customers", await db.SecondaryCustomers.CountAsync(s => s.PrimaryCustomerId == user.PrimaryCustomerId, ct)),
                    new("registrations", "Pending Registrations", await db.Users.CountAsync(u => u.IsSelfRegistered && u.UserType == PortalUserType.SecondaryCustomer &&
                        u.PrimaryCustomerId == user.PrimaryCustomerId && u.RegistrationStatus == RegistrationStatus.PendingApproval, ct),
                        "Secondary customers waiting for your approval", "red"),
                ];
                break;

            case PortalNames.Auditor:
                stats =
                [
                    new("qr", "Total QR Codes", qrCount),
                    new("docs", "Total Documents", docs),
                    new("docspending", "Documents Pending", slots - covered, "Empty folders across all QR codes", "red"),
                    new("aspending", "As-built Pending", asBuiltPending, null, "red"),
                    new("approvals", "Special Approvals", null, NoSpecialApproval, "grey"),
                    new("scans", "Total Scans", await db.QrScanLogs.CountAsync(ct)),
                    new("downloads", "Total Document Downloads", await db.DocumentAccessLogs.CountAsync(l => l.Action == DocumentAction.Download && l.Result == AccessResult.Granted, ct)),
                ];
                break;

            default:
                stats =
                [
                    new("registrations", "Pending Registrations", await db.Users.CountAsync(u => u.RegistrationStatus == RegistrationStatus.PendingApproval, ct),
                        "Self-registrations awaiting approval", "red"),
                    new("primary", "Total Primary Customers", await db.PrimaryCustomers.CountAsync(ct)),
                    new("secondary", "Total Secondary Customers", await db.SecondaryCustomers.CountAsync(ct)),
                    new("orders", "Total Sales Orders", orderCount),
                    new("da", "Total Dispatch Advices", da),
                    new("panels", "Total Panels", (long)ordered, "Ordered quantity"),
                    new("qr", "Total QR Codes Generated", qrCount),
                    new("pendingqr", "Pending QR Codes", pendingQr, null, "red"),
                    new("docs", "Documents Uploaded", docs),
                    new("aspending", "Pending As-built Drawings", asBuiltPending, null, "red"),
                    new("approvals", "Special Approvals", null, NoSpecialApproval, "grey"),
                ];
                break;
        }
        return new DashboardDto(portal, stats);
    }

    private async Task<decimal> DispatchedQty(CancellationToken ct)
    {
        var das = scope.Dispatches().Select(d => d.Id);
        return await db.DispatchAdviceLines.Where(l => das.Contains(l.DispatchAdviceId)).SumAsync(l => (decimal?)l.Quantity, ct) ?? 0;
    }

    /// <summary>Folder slots = QR codes x active folder types; covered = slots holding at least one visible document.</summary>
    private async Task<(long slots, long covered)> Coverage(CancellationToken ct)
    {
        var maps = scope.DocumentMaps();
        var cross = from p in scope.Panels()
                    from t in db.DocumentTypes.Where(x => x.IsActive)
                    select new
                    {
                        Has = maps.Any(m => (m.QrPanelId == p.Id || (m.QrPanelId == null && m.QrHeaderId == p.QrHeaderId)) &&
                            db.Documents.Any(d => d.Id == m.DocumentId && d.DocumentTypeId == t.Id))
                    };
        var total = await cross.CountAsync(ct);
        var has = await cross.CountAsync(x => x.Has, ct);
        return (total, has);
    }
}
