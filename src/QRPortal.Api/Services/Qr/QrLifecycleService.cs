using Microsoft.EntityFrameworkCore;
using QRPortal.Api.Data;
using QRPortal.Api.Exceptions;
using QRPortal.Api.Models.Enums;

namespace QRPortal.Api.Services.Qr;

/// <summary>
/// The single place a panel's status changes. Generated -> Printed -> Dispatched, no skipping, no going back (FRD lifecycle;
/// Q10 assumption). Repeating a transition is a no-op, never an error, so retried print or dispatch events are safe.
/// Every change writes its history row in the same SaveChanges. Voided is not reachable from here (Q9: no void flow until approved).
/// The caller is responsible for tenant scoping of the panel ids it passes.
/// </summary>
public interface IQrLifecycleService
{
    /// <summary>Moves all panels to <paramref name="target"/> atomically: if any panel cannot move, none do.</summary>
    Task<IReadOnlyList<QrTransitionResult>> TransitionAsync(IReadOnlyCollection<long> panelIds, PanelStatus target, QrActor actor,
        QrTransitionContext? context, CancellationToken ct);
}

public sealed class QrLifecycleService(AppDbContext db) : IQrLifecycleService
{
    public static bool IsAllowed(PanelStatus from, PanelStatus to) =>
        (from, to) is (PanelStatus.Generated, PanelStatus.Printed) or (PanelStatus.Printed, PanelStatus.Dispatched);

    public async Task<IReadOnlyList<QrTransitionResult>> TransitionAsync(IReadOnlyCollection<long> panelIds, PanelStatus target, QrActor actor,
        QrTransitionContext? context, CancellationToken ct)
    {
        var ids = panelIds.Distinct().ToList();
        if (ids.Count == 0) return [];
        if (target is not (PanelStatus.Printed or PanelStatus.Dispatched))
            throw new AppException($"A panel cannot be moved to {target} here.");

        var panels = await db.QrPanels.Where(p => ids.Contains(p.Id)).ToListAsync(ct);
        if (panels.Count != ids.Count) throw new NotFoundException("One or more QR codes were not found.");

        var bad = panels.Where(p => p.Status != target && !IsAllowed(p.Status, target)).ToList();
        if (bad.Count > 0)
            throw new ConflictException("These QR codes cannot move to " + target + ": " +
                string.Join(", ", bad.Take(5).Select(p => $"{p.QrCode} is {p.Status}")) + (bad.Count > 5 ? $" and {bad.Count - 5} more." : "."));

        var now = DateTime.UtcNow;
        var results = new List<QrTransitionResult>();
        foreach (var p in panels.OrderBy(p => p.Id))
        {
            var from = p.Status;
            if (from == target)
            {
                // idempotent repeat; a deliberate reprint is still worth a history row
                if (target == PanelStatus.Printed && context?.IsReprint == true)
                    db.QrPanelHistories.Add(QrHistory.Transition(p, QrHistoryEvent.Reprinted, from, target, actor, context));
                results.Add(new QrTransitionResult(p.Id, p.QrCode, from, target, false));
                continue;
            }
            p.Status = target;
            p.UpdatedAtUtc = now; p.UpdatedByUserId = actor.UserId;
            db.QrPanelHistories.Add(QrHistory.Transition(p, target == PanelStatus.Printed ? QrHistoryEvent.Printed : QrHistoryEvent.Dispatched,
                from, target, actor, context));
            results.Add(new QrTransitionResult(p.Id, p.QrCode, from, target, true));
        }

        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException("A QR code was changed by someone else at the same time. Reload and try again.");
        }
        return results;
    }
}
