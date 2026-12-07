using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using QRPortal.Api.Configuration;
using QRPortal.Api.Data;
using QRPortal.Api.Exceptions;
using QRPortal.Api.Models.Enums;

namespace QRPortal.Api.Services.Qr;

/// <summary>
/// Decides whether QR codes may be generated (FRD generation condition 1): the as-built is locked, or a special approval exists.
/// Loading the facts and deciding are separate so the decision is a pure, unit-tested function. Everything that depends on the
/// still-open FRD answers lives here:
///   Q3  what an FG item is  -> QrOptions.IsFinishedGood (configuration)
///   Q5  lock granularity    -> today the lock is per sales order (app.AsBuiltLock); a per-FG lock changes only LoadAsync/Evaluate
///   Q6  special approval    -> app.SpecialApproval, active, per sales order and FG code
/// </summary>
public interface IQrEligibilityService
{
    Task<QrOrderGate> LoadAsync(int salesOrderId, CancellationToken ct);
    QrEligibility Evaluate(QrOrderGate gate, string fgCode, int? itemGroupNumber);
}

public sealed class QrEligibilityService(AppDbContext db, IOptions<QrOptions> options) : IQrEligibilityService
{
    public async Task<QrOrderGate> LoadAsync(int salesOrderId, CancellationToken ct)
    {
        var order = await db.SapSalesOrders.AsNoTracking().Where(o => o.Id == salesOrderId)
            .Select(o => new { o.Id, o.CustomerId, o.IsCancelled }).FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException("Sales order not found.");
        var portal = await db.PrimaryCustomers.AsNoTracking().AnyAsync(c => c.Id == order.CustomerId && c.IsPortalEnabled, ct);
        var lck = await db.AsBuiltLocks.AsNoTracking().Where(a => a.SalesOrderId == order.Id)
            .Select(a => new { a.Id, a.Status }).FirstOrDefaultAsync(ct);
        var approvals = await db.SpecialApprovals.AsNoTracking()
            .Where(s => s.SalesOrderId == order.Id && s.Status == SpecialApprovalStatus.Active)
            .Select(s => new { s.FgCode, s.Id }).ToListAsync(ct);
        return new QrOrderGate(order.Id, order.IsCancelled, portal, lck?.Id, lck?.Status,
            approvals.ToDictionary(a => a.FgCode, a => a.Id, StringComparer.OrdinalIgnoreCase));
    }

    public QrEligibility Evaluate(QrOrderGate gate, string fgCode, int? itemGroupNumber) =>
        Decide(gate, fgCode, options.Value.IsFinishedGood(fgCode, itemGroupNumber), options.Value.RequireAsBuiltLock);

    /// <summary>Pure decision. Order of checks = order of the reasons shown to the user.</summary>
    public static QrEligibility Decide(QrOrderGate gate, string fgCode, bool isFinishedGood, bool requireAsBuiltLock = true)
    {
        if (gate.Cancelled)
            return QrEligibility.Blocked(QrBlockCodes.OrderCancelled, "This sales order is cancelled in SAP, so QR codes cannot be generated for it.");
        if (!gate.PortalCustomer)
            return QrEligibility.Blocked(QrBlockCodes.NotPortalCustomer,
                "This order's customer is not set up as a portal customer. QR codes belong to a portal customer: enable the customer under Primary Customers first.");
        if (!isFinishedGood)
            return QrEligibility.Blocked(QrBlockCodes.NotFinishedGood, $"{fgCode} is not a finished-goods item, so it has no panels.");
        if (!requireAsBuiltLock)
            return QrEligibility.Ok(ApprovalBasis.NotRequired, null, null);      // as-built step switched off: delivered quantity is enough
        if (gate.AsBuiltStatus == AsBuiltStatus.Locked)
            return QrEligibility.Ok(ApprovalBasis.AsBuiltLocked, gate.AsBuiltLockId, null);
        if (gate.ActiveApprovals.TryGetValue(fgCode, out var approvalId))
            return QrEligibility.Ok(ApprovalBasis.SpecialApproval, gate.AsBuiltLockId, approvalId);
        return QrEligibility.Blocked(QrBlockCodes.AsBuiltNotLocked,
            $"The as-built drawing for {fgCode} is not locked yet and there is no special approval, so QR codes cannot be generated. They become available once the as-built is locked or a special approval is recorded.");
    }
}
