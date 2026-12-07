using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using QRPortal.Api.Configuration;
using QRPortal.Api.Data;
using QRPortal.Api.Exceptions;
using QRPortal.Api.Models.Entities;
using QRPortal.Api.Models.Enums;
using QRPortal.Api.Services.Interfaces;
using QRPortal.Api.Services.Qr;

namespace QRPortal.Api.Services.Portal;

/// <summary>QR codes created for one order line by one generation run.</summary>
public sealed record QrLineResult(int LineId, int LineNum, string ItemCode, int Generated, string FirstQrCode, string LastQrCode,
    string FirstPanelCode, string LastPanelCode, int QrTotal, long? RunId = null);

/// <summary>A line that was not generated for, and why (code from <see cref="QrBlockCodes"/>).</summary>
public sealed record QrBlockedLine(int LineId, int LineNum, string ItemCode, string Code, string Reason);

/// <summary>A line whose generation failed and was rolled back; it can be retried (the failure is in the run log).</summary>
public sealed record QrFailedLine(int LineId, int LineNum, string ItemCode, string Error);

public sealed record QrGenerationResult(int SalesOrderId, int DocNum, int Generated, IReadOnlyList<QrLineResult> Lines,
    IReadOnlyList<QrBlockedLine>? Blocked = null, IReadOnlyList<QrFailedLine>? Failed = null);

/// <summary>What to generate: the FG lines of one sales order (all, selected lines, or one FG code) and why it is being run.</summary>
public sealed record QrGenerationRequest(int SalesOrderId, IReadOnlyCollection<int>? LineIds, QrRunTrigger Trigger, string? FgCode = null);

/// <summary>
/// The portal's QR generation mechanism (FRD section 13; docs/MODULE2-QR-GENERATION-ARCHITECTURE.md, decision B: QR before dispatch advice).
///   * one QR batch (app.QrHeader) per sales-order line, one QR (app.QrPanel) per panel
///   * DELIVERY-BASED: a panel exists only for a unit that a valid (not cancelled) SAP delivery line has delivered; 1 unit = 1 panel.
///     Ordered and open quantity never generate anything. Each panel records the delivery line it belongs to.
///   * generation is allowed only when the as-built is locked or a special approval exists (<see cref="IQrEligibilityService"/>)
///   * idempotent: a line only gets QR codes for panels that do not have one yet; running it twice creates nothing the second time
///   * each line is its own transaction (all of its panels, history and run record, or none); lines are independent, a failed line is
///     reported and recorded and can be retried
///   * concurrent runs for the same line are serialised by a per-line application lock; numbering is serialised per FG code by the
///     counter row (<see cref="IQrIdentifierService"/>), so unrelated lines and customers never wait for each other
///   * every attempt leaves a row in app.QrGenerationRun (completed, blocked or failed); every panel has a "Generated" history row
///   * QR codes are never deleted here
/// </summary>
public interface IQrGenerationService
{
    /// <summary>Entry point of the order drawer's "Generate QR": an administrator, or the primary customer that owns the order. Runs as that user.</summary>
    Task<QrGenerationResult> GenerateForOrderAsync(int salesOrderId, IReadOnlyCollection<int>? lineIds, CancellationToken ct);

    /// <summary>Core entry point for automatic triggers (as-built lock, special approval, quantity change) and retries. No permission check:
    /// the caller decides who the actor is.</summary>
    Task<QrGenerationResult> GenerateAsync(QrGenerationRequest request, QrActor actor, CancellationToken ct);
}

public sealed class QrGenerationService(AppDbContext db, ICurrentUser user, IAuditService audit, IQrEligibilityService eligibility,
    IQrIdentifierService identifiers, IQrTokenService tokens, IOptions<QrOptions> options, ILogger<QrGenerationService> log) : IQrGenerationService
{
    /// <summary>Default of <see cref="QrOptions.MaxPanelsPerRun"/> (shown by the order drawer).</summary>
    public const int MaxPerRequest = 5000;

    /// <summary>Panels for a delivered quantity: 1 unit = 1 panel (a fractional part is not a panel).</summary>
    public static int Panels(decimal quantity) => quantity < 1 ? 0 : (int)Math.Min(decimal.Floor(quantity), int.MaxValue);

    /// <summary>Why QR codes cannot be generated for an order, or null when they can.</summary>
    public static string? BlockedReason(bool cancelled, bool portalCustomer) =>
        cancelled ? "This sales order is cancelled in SAP, so QR codes cannot be generated for it."
        : !portalCustomer ? "This order's customer is not set up as a portal customer. QR codes belong to a portal customer: enable the customer under Primary Customers first."
        : null;

    /// <summary>Idempotency key of one generation attempt on a line: same line, same target, same starting point = same request.</summary>
    public static string RunKey(int lineId, QrRunTrigger trigger, int target, int activeBefore) => $"SOL:{lineId}:{trigger}:{target}:{activeBefore}";

    private sealed record LineFacts(int Id, int LineNum, string ItemCode, int? ItemId, decimal Quantity, int? VisualOrder, int? ItemGroup);
    private sealed record Plan(LineFacts Line, int Target, int Active, int Pending, ApprovalBasis Basis, int? LockId, int? ApprovalId, string Key, int Cap = int.MaxValue);

    /// <summary>A valid delivery line of one sales-order line: how many panels it is entitled to and how many it already has.</summary>
    public sealed record DeliveryEntitlement(int DeliveryLineId, int Entitled, int Active);

    /// <summary>
    /// How many new panels each delivery line needs. Entitlement per delivery line is its delivered quantity; panels already made for it count.
    /// Active panels that have no delivery link (made before delivery-based generation) are treated as covering the earliest deliveries,
    /// so switching to this rule never duplicates them. Pure function, unit-tested.
    /// </summary>
    public static IReadOnlyList<(int DeliveryLineId, int Create)> AllocatePending(IReadOnlyList<DeliveryEntitlement> deliveries, int legacyActive)
    {
        var result = new List<(int, int)>();
        var legacy = Math.Max(0, legacyActive);
        foreach (var d in deliveries)
        {
            var deficit = Math.Max(0, d.Entitled - d.Active);
            var covered = Math.Min(deficit, legacy); legacy -= covered; deficit -= covered;
            if (deficit > 0) result.Add((d.DeliveryLineId, deficit));
        }
        return result;
    }

    /// <summary>Keeps at most <paramref name="cap"/> panels of an allocation, earliest delivery first.</summary>
    private static IReadOnlyList<(int DeliveryLineId, int Create)> CapAllocation(IReadOnlyList<(int DeliveryLineId, int Create)> all, int cap)
    {
        if (cap == int.MaxValue) return all;
        var result = new List<(int, int)>(); var left = cap;
        foreach (var (id, create) in all) { if (left <= 0) break; var take = Math.Min(create, left); result.Add((id, take)); left -= take; }
        return result;
    }

    private sealed record DeliveryState(IReadOnlyList<DeliveryEntitlement> Deliveries, int LegacyActive, int ActiveTotal, IReadOnlyDictionary<int, int> MaxSeq)
    {
        public int Entitled => Deliveries.Sum(d => d.Entitled);
        public IReadOnlyList<(int DeliveryLineId, int Create)> Pending => AllocatePending(Deliveries, LegacyActive);
    }

    /// <summary>Delivery facts of one sales-order line: valid (not cancelled) delivery lines in delivery order, and the panels that exist for them.</summary>
    private async Task<DeliveryState> LoadDeliveryStateAsync(int salesOrderLineId, CancellationToken ct)
    {
        var lines = await (from d in db.SapDeliveryNoteLines.AsNoTracking()
                           join n in db.SapDeliveryNotes.AsNoTracking() on d.DeliveryNoteId equals n.Id
                           where d.SalesOrderLineId == salesOrderLineId && !n.IsCancelled
                           orderby n.DocDate, n.DocEntry, d.LineNum
                           select new { d.Id, d.Quantity }).ToListAsync(ct);
        var panels = await (from p in db.QrPanels.AsNoTracking()
                            join h in db.QrHeaders.AsNoTracking() on p.QrHeaderId equals h.Id
                            where h.SalesOrderLineId == salesOrderLineId
                            select new { p.DeliveryNoteLineId, p.DeliverySequence, p.Status }).ToListAsync(ct);
        var active = panels.Where(p => p.Status != PanelStatus.Voided).ToList();
        var byDelivery = active.Where(p => p.DeliveryNoteLineId != null).GroupBy(p => p.DeliveryNoteLineId!.Value).ToDictionary(g => g.Key, g => g.Count());
        var maxSeq = panels.Where(p => p.DeliveryNoteLineId != null).GroupBy(p => p.DeliveryNoteLineId!.Value).ToDictionary(g => g.Key, g => g.Max(p => p.DeliverySequence ?? 0));
        return new DeliveryState(lines.Select(l => new DeliveryEntitlement(l.Id, Panels(l.Quantity), byDelivery.GetValueOrDefault(l.Id))).ToList(),
            active.Count(p => p.DeliveryNoteLineId == null), active.Count, maxSeq);
    }

    public async Task<QrGenerationResult> GenerateForOrderAsync(int salesOrderId, IReadOnlyCollection<int>? lineIds, CancellationToken ct)
    {
        QrRunTrigger trigger;
        if (user.IsAdministrator) trigger = QrRunTrigger.AdminManual;
        else if (user.IsPrimaryCustomer && user.PrimaryCustomerId is { } mine)
        {
            // a customer only ever acts on its own orders; anyone else's order is reported as not found, never as forbidden
            if (!await db.SapSalesOrders.AsNoTracking().AnyAsync(x => x.Id == salesOrderId && x.CustomerId == mine, ct)) throw new NotFoundException("Sales order not found.");
            trigger = QrRunTrigger.CustomerRequest;
        }
        else throw new ForbiddenException("You cannot generate QR codes.");
        return await GenerateAsync(new QrGenerationRequest(salesOrderId, lineIds, trigger), QrActor.From(user), ct);
    }

    public async Task<QrGenerationResult> GenerateAsync(QrGenerationRequest request, QrActor actor, CancellationToken ct)
    {
        var o = options.Value;
        var order = await db.SapSalesOrders.AsNoTracking().Where(x => x.Id == request.SalesOrderId)
            .Select(x => new { x.Id, x.DocNum, x.DocEntry, x.CustomerId }).FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException("Sales order not found.");
        var gate = await eligibility.LoadAsync(order.Id, ct);
        if (BlockedReason(gate.Cancelled, gate.PortalCustomer) is { } why) throw new ConflictException(why);

        // ---- plan (read only, no locks): which FG lines still need panels, which are blocked ----
        var baseLines = db.SapSalesOrderLines.AsNoTracking().Where(l => l.SalesOrderId == order.Id);
        if (request.LineIds is { Count: > 0 } wanted) baseLines = baseLines.Where(l => wanted.Contains(l.Id));
        if (!string.IsNullOrWhiteSpace(request.FgCode)) baseLines = baseLines.Where(l => l.ItemCode == request.FgCode);
        var lines = await (from l in baseLines
                           join i in db.SapItems.AsNoTracking() on l.ItemId equals i.Id into ij
                           from i in ij.DefaultIfEmpty()
                           orderby l.VisualOrder ?? l.LineNum, l.LineNum
                           select new LineFacts(l.Id, l.LineNum, l.ItemCode, l.ItemId, l.Quantity, l.VisualOrder, i == null ? null : i.ItemsGroupCode)).ToListAsync(ct);
        if (request.LineIds is { Count: > 0 } && lines.Count != request.LineIds.Distinct().Count())
            throw new AppException("One or more selected lines are not on this sales order.");

        var blocked = new List<QrBlockedLine>();
        var plans = new List<Plan>();
        var anyDelivered = false;
        foreach (var l in lines)
        {
            // only delivered quantity can ever become a panel: ordered / open quantity, and lines with no valid delivery, are skipped here
            var state = await LoadDeliveryStateAsync(l.Id, ct);
            var target = state.Entitled;
            if (target == 0) continue;
            anyDelivered = true;
            var decision = eligibility.Evaluate(gate, l.ItemCode, l.ItemGroup);
            if (!decision.Allowed) { blocked.Add(new QrBlockedLine(l.Id, l.LineNum, l.ItemCode, decision.Code!, decision.Reason!)); continue; }
            var pending = state.Pending.Sum(x => x.Create);
            if (pending > 0)
                plans.Add(new Plan(l, target, state.ActiveTotal, pending, decision.Basis, decision.SpecialApprovalId is null ? decision.AsBuiltLockId : null,
                    decision.SpecialApprovalId, RunKey(l.Id, request.Trigger, target, state.ActiveTotal)));
        }

        // blocked lines leave a run so an administrator can see what is waiting for an as-built lock or approval
        await RecordBlockedAsync(order.CustomerId, order.Id, request.Trigger, actor, blocked.Where(b => b.Code == QrBlockCodes.AsBuiltNotLocked), ct);

        if (plans.Count == 0)
        {
            var actionable = blocked.Where(b => b.Code != QrBlockCodes.NotFinishedGood).ToList();
            if (actionable.Count > 0) throw new ConflictException(string.Join(" ", actionable.Select(b => b.Reason).Distinct()));
            throw new ConflictException(anyDelivered
                ? "Every delivered panel of the selected lines already has a QR code. Nothing was generated."
                : "Nothing has been delivered on the selected lines yet. QR codes are generated only for delivered quantity.");
        }
        var total = plans.Sum(p => (long)p.Pending);
        if (total > o.MaxPanelsPerRun && request.Trigger == QrRunTrigger.DeliveryDetected)
        {
            // automatic runs never fail on size: generate up to the limit now, the rest on the next pass (idempotent, nothing is lost)
            var budget = o.MaxPanelsPerRun;
            var capped = new List<Plan>();
            foreach (var pl in plans)
            {
                if (budget <= 0) break;
                var take = Math.Min(pl.Pending, budget);
                capped.Add(pl with { Cap = take, Pending = take }); budget -= take;
            }
            plans = capped; total = plans.Sum(p => (long)p.Pending);
        }
        if (total > o.MaxPanelsPerRun)
            throw new AppException($"This would create {total:N0} QR codes; at most {o.MaxPanelsPerRun:N0} can be generated at a time. Select fewer lines.");

        // ---- generate: one transaction per line ----
        var results = new List<QrLineResult>();
        var failed = new List<QrFailedLine>();
        foreach (var plan in plans)
        {
            try
            {
                var strategy = db.Database.CreateExecutionStrategy();   // EnableRetryOnFailure: user transactions run inside the strategy
                var r = await strategy.ExecuteAsync(() => GenerateLineAsync(plan, order.CustomerId, order.Id, request.Trigger, actor, ct));
                if (r is not null) results.Add(r);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogError(ex, "QR generation failed for sales order {Order} line {Line}", order.DocNum, plan.Line.LineNum);
                await RecordFailureAsync(plan, order.CustomerId, order.Id, request.Trigger, actor, ex.Message, ct);
                failed.Add(new QrFailedLine(plan.Line.Id, plan.Line.LineNum, plan.Line.ItemCode, ex is AppException ? ex.Message : "Unexpected error; see the generation run log."));
            }
        }

        var generated = results.Sum(r => r.Generated);
        if (generated > 0)
            await audit.LogAsync(AuditAction.Create, "QrBatch", order.Id.ToString(), actor.UserId, actor.Name, order.CustomerId,
                newValues: new
                {
                    salesOrder = order.DocNum, trigger = request.Trigger.ToString(), generated,
                    lines = results.Select(r => new { r.LineNum, r.ItemCode, r.Generated, runId = r.RunId, qrCodes = $"{r.FirstQrCode}..{r.LastQrCode}" }),
                }, ct: ct);
        if (generated == 0 && failed.Count > 0)
            throw new AppException("QR generation failed and was rolled back: " + string.Join(" ", failed.Select(f => $"line {f.LineNum}: {f.Error}")),
                StatusCodes.Status500InternalServerError);
        return new QrGenerationResult(order.Id, order.DocNum, generated, results, blocked, failed);
    }

    /// <summary>One line, one transaction. Returns null when, under the lock, nothing was left to do (a concurrent run got there first).</summary>
    private async Task<QrLineResult?> GenerateLineAsync(Plan plan, int customerId, int orderId, QrRunTrigger trigger, QrActor actor, CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await QrLocks.AcquireAsync(db, $"QRPortal.QrLine.{plan.Line.Id}", ct);

        var header = await db.QrHeaders.FirstOrDefaultAsync(h => h.SalesOrderLineId == plan.Line.Id && h.SourceType == QrOrigin.SalesOrder, ct);
        var active = 0; var maxSeq = 0;
        if (header is not null)
        {
            var stats = await db.QrPanels.AsNoTracking().Where(p => p.QrHeaderId == header.Id)
                .GroupBy(p => 1).Select(g => new { Active = g.Count(p => p.Status != PanelStatus.Voided), MaxSeq = g.Max(p => p.SequenceNo) }).FirstOrDefaultAsync(ct);
            active = stats?.Active ?? 0; maxSeq = stats?.MaxSeq ?? 0;
        }
        var state = await LoadDeliveryStateAsync(plan.Line.Id, ct);   // re-read under the lock: a concurrent run may have finished the work
        var allocation = CapAllocation(state.Pending, plan.Cap);
        var pending = allocation.Sum(x => x.Create);
        if (pending <= 0) { await tx.RollbackAsync(ct); return null; }   // idempotent: someone else finished this line

        var now = DateTime.UtcNow;
        if (header is null)
        {
            header = new QrHeader
            {
                PrimaryCustomerId = customerId, SourceType = QrOrigin.SalesOrder, SalesOrderId = orderId, SalesOrderLineId = plan.Line.Id,
                FgCode = plan.Line.ItemCode, ItemId = plan.Line.ItemId, CreatedAtUtc = now, CreatedByUserId = actor.UserId,
                BatchCode = await BatchCodeAsync(orderId, plan.Line, ct),
            };
            db.QrHeaders.Add(header);
        }
        else { header.UpdatedAtUtc = now; header.UpdatedByUserId = actor.UserId; }
        header.Status = QrBatchStatus.Generated;
        header.PanelCount = active + pending;

        // reuse a failed/started run of the same request, but never reopen a completed one
        var run = await db.QrGenerationRuns.FirstOrDefaultAsync(r => r.RunKey == plan.Key, ct);
        var key = plan.Key;
        if (run is { Status: QrRunStatus.Completed }) { run = null; key = $"{plan.Key}:{now:yyyyMMddHHmmssfff}"; }
        if (run is null)
        {
            run = new QrGenerationRun { RunKey = key, PrimaryCustomerId = customerId, CreatedAtUtc = now, StartedAtUtc = now };
            db.QrGenerationRuns.Add(run);
        }
        run.Trigger = trigger; run.SalesOrderId = orderId; run.SalesOrderLineId = plan.Line.Id; run.FgCode = plan.Line.ItemCode;
        run.Basis = plan.Basis; run.AsBuiltLockId = plan.LockId; run.SpecialApprovalId = plan.ApprovalId;
        run.Status = QrRunStatus.Started; run.RequestedPanels = pending; run.CreatedPanels = 0; run.SkippedExisting = active; run.Error = null;
        run.CreatedByUserId = run.CreatedByUserId ?? actor.UserId; run.UpdatedAtUtc = now; run.UpdatedByUserId = actor.UserId;
        await db.SaveChangesAsync(ct);   // batch and run ids

        var firstQr = await identifiers.ReserveQrNumbersAsync(pending, ct);
        var firstNo = await identifiers.ReservePanelNumbersAsync(plan.Line.ItemCode, pending, ct);
        var panels = new List<QrPanel>(pending);
        var n = 0;
        foreach (var (deliveryLineId, create) in allocation)
        {
            var seq = state.MaxSeq.GetValueOrDefault(deliveryLineId);
            for (var k = 0; k < create; k++, n++)
                panels.Add(new QrPanel
                {
                    QrHeaderId = header.Id, PrimaryCustomerId = customerId, SequenceNo = maxSeq + n + 1,
                    QrCode = QrIdentifiers.QrCode(firstQr + n), QrToken = tokens.Generate(), PanelCode = QrIdentifiers.PanelCode(plan.Line.ItemCode, firstNo + n),
                    Status = PanelStatus.Generated, GenerationRunId = run.Id, CreatedAtUtc = now, CreatedByUserId = actor.UserId,
                    DeliveryNoteLineId = deliveryLineId, DeliverySequence = seq + k + 1,
                });
        }
        db.QrPanels.AddRange(panels);
        await db.SaveChangesAsync(ct);   // panel ids

        var note = (plan.Basis == ApprovalBasis.SpecialApproval ? "Generated under a special approval" : "Generated after as-built lock") + " for delivered quantity";
        db.QrPanelHistories.AddRange(panels.Select(p => QrHistory.Generated(p, run.Id, actor, note)));
        run.Status = QrRunStatus.Completed; run.CreatedPanels = pending; run.CompletedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new QrLineResult(plan.Line.Id, plan.Line.LineNum, plan.Line.ItemCode, pending, panels[0].QrCode, panels[^1].QrCode,
            panels[0].PanelCode!, panels[^1].PanelCode!, active + pending, run.Id);
    }

    private async Task<string> BatchCodeAsync(int orderId, LineFacts line, CancellationToken ct)
    {
        var o = await db.SapSalesOrders.AsNoTracking().Where(x => x.Id == orderId).Select(x => new { x.DocNum, x.DocEntry }).FirstAsync(ct);
        return $"SO{o.DocNum}-{o.DocEntry}-L{line.LineNum}";
    }

    private async Task RecordBlockedAsync(int customerId, int orderId, QrRunTrigger trigger, QrActor actor, IEnumerable<QrBlockedLine> blocked, CancellationToken ct)
    {
        try
        {
            db.ChangeTracker.Clear();
            foreach (var b in blocked)
            {
                var key = $"BLK:{b.LineId}:{trigger}:{b.Code}";
                if (await db.QrGenerationRuns.AnyAsync(r => r.RunKey == key, ct)) continue;   // already recorded, do not pile up rows
                var now = DateTime.UtcNow;
                db.QrGenerationRuns.Add(new QrGenerationRun
                {
                    RunKey = key, Trigger = trigger, PrimaryCustomerId = customerId, SalesOrderId = orderId, SalesOrderLineId = b.LineId, FgCode = b.ItemCode,
                    Basis = ApprovalBasis.None, Status = QrRunStatus.Blocked, Error = b.Reason, StartedAtUtc = now, CompletedAtUtc = now,
                    CreatedAtUtc = now, CreatedByUserId = actor.UserId,
                });
            }
            await db.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex is DbUpdateException)   // a parallel request recorded the same block: harmless
        {
            db.ChangeTracker.Clear();
            log.LogDebug(ex, "Blocked run already recorded");
        }
    }

    private async Task RecordFailureAsync(Plan plan, int customerId, int orderId, QrRunTrigger trigger, QrActor actor, string error, CancellationToken ct)
    {
        try
        {
            db.ChangeTracker.Clear();
            var run = await db.QrGenerationRuns.FirstOrDefaultAsync(r => r.RunKey == plan.Key && r.Status != QrRunStatus.Completed, ct);
            var now = DateTime.UtcNow;
            if (run is null)
            {
                run = new QrGenerationRun { RunKey = plan.Key, PrimaryCustomerId = customerId, StartedAtUtc = now, CreatedAtUtc = now, CreatedByUserId = actor.UserId };
                if (await db.QrGenerationRuns.AnyAsync(r => r.RunKey == plan.Key, ct)) run.RunKey = $"{plan.Key}:{now:yyyyMMddHHmmssfff}";
                db.QrGenerationRuns.Add(run);
            }
            run.Trigger = trigger; run.SalesOrderId = orderId; run.SalesOrderLineId = plan.Line.Id; run.FgCode = plan.Line.ItemCode;
            run.Basis = plan.Basis; run.AsBuiltLockId = plan.LockId; run.SpecialApprovalId = plan.ApprovalId;
            run.Status = QrRunStatus.Failed; run.RequestedPanels = plan.Pending; run.CreatedPanels = 0; run.SkippedExisting = plan.Active;
            run.Error = error.Length > 2000 ? error[..2000] : error; run.CompletedAtUtc = now; run.UpdatedAtUtc = now; run.UpdatedByUserId = actor.UserId;
            await db.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            db.ChangeTracker.Clear();
            log.LogError(ex, "Could not record the failed QR generation run");   // never hide the original failure behind this one
        }
    }
}
