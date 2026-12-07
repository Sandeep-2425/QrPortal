using Microsoft.EntityFrameworkCore;
using QRPortal.Api.Data;
using QRPortal.Api.Models.Enums;

namespace QRPortal.Api.Services.Qr;

public sealed record QrDeliveryProcessingResult(int OrdersProcessed, int Generated, int OrdersWithProblems, int PanelsInvalidated, int DispatchedNeedingReview);

/// <summary>
/// Reacts to what the SAP import brought in (FRD: automatic, no manual order picking). Runs after every import and can be started by an administrator.
///   1. Deliveries cancelled in SAP: their panels are invalidated (never deleted; history kept).
///   2. Valid delivery lines that still lack panels: QR codes are generated for the delivered quantity (as-built gate and approvals still apply).
/// Idempotent: running it twice, or while another run is in progress, creates nothing twice (the generation service guarantees that).
/// </summary>
public interface IQrDeliveryProcessor
{
    Task<QrDeliveryProcessingResult> ProcessAsync(CancellationToken ct);
}

public sealed class QrDeliveryProcessor(AppDbContext db, IQrAutoGeneration auto, ILogger<QrDeliveryProcessor> log) : IQrDeliveryProcessor
{
    private const int MaxOrdersPerPass = 500;
    private const int InvalidateBatch = 500;

    public async Task<QrDeliveryProcessingResult> ProcessAsync(CancellationToken ct)
    {
        var actor = QrActor.System("sap-delivery-sync");
        var invalidated = await InvalidateCancelledAsync(actor, ct);
        var review = await db.QrPanels.AsNoTracking().CountAsync(p => p.Status == PanelStatus.Dispatched && p.DeliveryNoteLineId != null &&
            db.SapDeliveryNoteLines.Any(d => d.Id == p.DeliveryNoteLineId && db.SapDeliveryNotes.Any(n => n.Id == d.DeliveryNoteId && n.IsCancelled)), ct);
        if (review > 0) log.LogWarning("{Count} dispatched panel(s) belong to a delivery cancelled in SAP and need manual review", review);

        // valid delivery lines that have fewer active panels than delivered units
        var orderIds = await (from d in db.SapDeliveryNoteLines.AsNoTracking()
                              join n in db.SapDeliveryNotes.AsNoTracking() on d.DeliveryNoteId equals n.Id
                              join l in db.SapSalesOrderLines.AsNoTracking() on d.SalesOrderLineId equals l.Id
                              where !n.IsCancelled && d.Quantity >= 1 &&
                                    db.QrPanels.Count(p => p.DeliveryNoteLineId == d.Id && p.Status != PanelStatus.Voided) + 1 <= d.Quantity
                              select l.SalesOrderId).Distinct().OrderBy(x => x).Take(MaxOrdersPerPass).ToListAsync(ct);

        int generated = 0, problems = 0;
        foreach (var orderId in orderIds)
        {
            ct.ThrowIfCancellationRequested();
            var r = await auto.OnDeliveryDetectedAsync(orderId, actor, ct);
            generated += r.Generated;
            if (r.Failed) problems++;
        }
        if (generated > 0 || invalidated > 0 || problems > 0)
            log.LogInformation("Delivery QR processing: {Orders} order(s), {Generated} generated, {Invalidated} invalidated, {Problems} with problems", orderIds.Count, generated, invalidated, problems);
        return new QrDeliveryProcessingResult(orderIds.Count, generated, problems, invalidated, review);
    }

    /// <summary>Generated and Printed panels of a cancelled delivery become Voided with a history row; Dispatched ones are left for a person to resolve.</summary>
    private async Task<int> InvalidateCancelledAsync(QrActor actor, CancellationToken ct)
    {
        var total = 0;
        while (true)
        {
            db.ChangeTracker.Clear();
            var batch = await (from p in db.QrPanels
                               join d in db.SapDeliveryNoteLines on p.DeliveryNoteLineId equals d.Id
                               join n in db.SapDeliveryNotes on d.DeliveryNoteId equals n.Id
                               where n.IsCancelled && (p.Status == PanelStatus.Generated || p.Status == PanelStatus.Printed)
                               orderby p.Id
                               select new { Panel = p, n.DocNum }).Take(InvalidateBatch).ToListAsync(ct);
            if (batch.Count == 0) return total;
            var now = DateTime.UtcNow;
            foreach (var x in batch)
            {
                var from = x.Panel.Status;
                var reason = $"Delivery {x.DocNum} was cancelled in SAP" + (from == PanelStatus.Printed ? "; the sticker was already printed and must be recalled" : "");
                x.Panel.Status = PanelStatus.Voided; x.Panel.InvalidatedAtUtc = now; x.Panel.InvalidatedReason = reason;
                x.Panel.UpdatedAtUtc = now; x.Panel.UpdatedByUserId = actor.UserId;
                db.QrPanelHistories.Add(QrHistory.Transition(x.Panel, QrHistoryEvent.Voided, from, PanelStatus.Voided, actor, new QrTransitionContext(Note: reason)));
            }
            await db.SaveChangesAsync(ct);   // panels and their history rows commit together
            total += batch.Count;
        }
    }
}
