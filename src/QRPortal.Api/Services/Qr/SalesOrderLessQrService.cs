using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using QRPortal.Api.Configuration;
using QRPortal.Api.Data;
using QRPortal.Api.Exceptions;
using QRPortal.Api.Models.Entities;
using QRPortal.Api.Models.Enums;
using QRPortal.Api.Services.Interfaces;

namespace QRPortal.Api.Services.Qr;

/// <param name="ClientRequestId">Chosen by the caller (e.g. a GUID per form submit). The same id replays the earlier result instead of creating more QR codes.</param>
public sealed record SalesOrderLessRequest(int PrimaryCustomerId, string FgCode, int Quantity, string Reason, string ClientRequestId);

public sealed record SalesOrderLessResult(long RunId, int Generated, string FirstQrCode, string LastQrCode, string FirstPanelCode, string LastPanelCode, bool Replayed);

/// <summary>
/// Sales-order-less QR codes (FRD): only for sharing documents, reason mandatory and stored in the generation history (run row and every
/// panel's history row), distinguishable by QrHeader.SourceType = SalesOrderLess. No as-built gate applies (nothing is being dispatched).
/// Authorisation: the API policy decides which roles may call this (QrOptions.SalesOrderLessRoles, default Administrator); the service only
/// refuses anything that is not a signed-in user. Assumptions awaiting FRD answer Q8: a customer is required (documents are tenant-owned),
/// the FG must exist in the SAP item master, quantity is capped.
/// </summary>
public interface ISalesOrderLessQrService
{
    Task<SalesOrderLessResult> GenerateAsync(SalesOrderLessRequest request, QrActor actor, CancellationToken ct);
}

public sealed class SalesOrderLessQrService(AppDbContext db, IAuditService audit, IQrIdentifierService identifiers, IQrTokenService tokens,
    IOptions<QrOptions> options) : ISalesOrderLessQrService
{
    private static bool IsRequestId(string s) => s.Length is >= 8 and <= 64 && s.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    public async Task<SalesOrderLessResult> GenerateAsync(SalesOrderLessRequest request, QrActor actor, CancellationToken ct)
    {
        var o = options.Value;
        if (actor.Kind != ActorKind.User || actor.UserId is null) throw new ForbiddenException("Sales-order-less QR codes can only be created by a signed-in user.");
        var reason = (request.Reason ?? "").Trim();
        if (reason.Length < o.EffectiveReasonMinLength)
            throw new FieldException("reason", $"A reason of at least {o.EffectiveReasonMinLength} characters is required.");
        if (reason.Length > 500) throw new FieldException("reason", "The reason can be at most 500 characters.");
        var fg = (request.FgCode ?? "").Trim();
        if (fg.Length == 0) throw new FieldException("fgCode", "FG code is required.");
        if (request.Quantity < 1 || request.Quantity > o.SalesOrderLessMaxQuantity)
            throw new FieldException("quantity", $"Quantity must be between 1 and {o.SalesOrderLessMaxQuantity}.");
        if (!IsRequestId(request.ClientRequestId ?? "")) throw new FieldException("clientRequestId", "A request id of 8-64 letters, digits, '-' or '_' is required.");

        if (!await db.PrimaryCustomers.AsNoTracking().AnyAsync(c => c.Id == request.PrimaryCustomerId && c.IsPortalEnabled, ct))
            throw new FieldException("customer", "The customer is not an enabled portal customer.");
        var item = await db.SapItems.AsNoTracking().Where(i => i.ItemCode == fg).Select(i => new { i.Id, i.ItemCode, i.ItemsGroupCode }).FirstOrDefaultAsync(ct)
            ?? throw new FieldException("fgCode", "This FG code is not in the SAP item master.");
        if (!o.IsFinishedGood(item.ItemCode, item.ItemsGroupCode)) throw new FieldException("fgCode", $"{item.ItemCode} is not a finished-goods item.");

        var key = "SOLESS:" + request.ClientRequestId;
        if (await ReplayAsync(key, request, item.ItemCode, ct) is { } replay) return replay;

        var strategy = db.Database.CreateExecutionStrategy();
        var result = await strategy.ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            await QrLocks.AcquireAsync(db, "QRPortal.SoLess." + key, ct);
            if (await ReplayAsync(key, request, item.ItemCode, ct) is { } again) { await tx.RollbackAsync(ct); return again; }   // lost a race with an identical request

            var now = DateTime.UtcNow;
            var run = new QrGenerationRun
            {
                RunKey = key, Trigger = QrRunTrigger.SalesOrderLess, PrimaryCustomerId = request.PrimaryCustomerId, FgCode = item.ItemCode,
                Basis = ApprovalBasis.NotRequired, Status = QrRunStatus.Started, RequestedPanels = request.Quantity, Reason = reason,
                StartedAtUtc = now, CreatedAtUtc = now, CreatedByUserId = actor.UserId,
            };
            db.QrGenerationRuns.Add(run);
            await db.SaveChangesAsync(ct);

            var header = new QrHeader
            {
                PrimaryCustomerId = request.PrimaryCustomerId, SourceType = QrOrigin.SalesOrderLess, SalesOrderId = null, SalesOrderLineId = null,
                FgCode = item.ItemCode, ItemId = item.Id, BatchCode = $"SOLESS-{run.Id}", Status = QrBatchStatus.Generated, PanelCount = request.Quantity,
                Remarks = reason.Length > 500 ? reason[..500] : reason, CreatedAtUtc = now, CreatedByUserId = actor.UserId,
            };
            db.QrHeaders.Add(header);
            await db.SaveChangesAsync(ct);

            var firstQr = await identifiers.ReserveQrNumbersAsync(request.Quantity, ct);
            var firstNo = await identifiers.ReservePanelNumbersAsync(item.ItemCode, request.Quantity, ct);
            var panels = Enumerable.Range(0, request.Quantity).Select(i => new QrPanel
            {
                QrHeaderId = header.Id, PrimaryCustomerId = request.PrimaryCustomerId, SequenceNo = i + 1,
                QrCode = QrIdentifiers.QrCode(firstQr + i), QrToken = tokens.Generate(), PanelCode = QrIdentifiers.PanelCode(item.ItemCode, firstNo + i),
                Status = PanelStatus.Generated, GenerationRunId = run.Id, CreatedAtUtc = now, CreatedByUserId = actor.UserId,
            }).ToList();
            db.QrPanels.AddRange(panels);
            await db.SaveChangesAsync(ct);

            var note = "Sales-order-less QR. Reason: " + reason;
            db.QrPanelHistories.AddRange(panels.Select(p => QrHistory.Generated(p, run.Id, actor, note)));
            run.Status = QrRunStatus.Completed; run.CreatedPanels = panels.Count; run.CompletedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return new SalesOrderLessResult(run.Id, panels.Count, panels[0].QrCode, panels[^1].QrCode, panels[0].PanelCode!, panels[^1].PanelCode!, false);
        });

        if (!result.Replayed)
            await audit.LogAsync(AuditAction.Create, "QrSalesOrderLess", result.RunId.ToString(), actor.UserId, actor.Name, request.PrimaryCustomerId,
                newValues: new { fgCode = item.ItemCode, generated = result.Generated, reason, qrCodes = $"{result.FirstQrCode}..{result.LastQrCode}" }, ct: ct);
        return result;
    }

    /// <summary>The earlier result of the same request id, or null if none. A reused id with different content is rejected, never merged.</summary>
    private async Task<SalesOrderLessResult?> ReplayAsync(string key, SalesOrderLessRequest request, string fgCode, CancellationToken ct)
    {
        var run = await db.QrGenerationRuns.AsNoTracking().FirstOrDefaultAsync(r => r.RunKey == key, ct);
        if (run is null) return null;
        if (run.PrimaryCustomerId != request.PrimaryCustomerId || run.FgCode != fgCode || run.RequestedPanels != request.Quantity)
            throw new ConflictException("This request id was already used for a different request.");
        if (run.Status != QrRunStatus.Completed) return null;
        var panels = await db.QrPanels.AsNoTracking().Where(p => p.GenerationRunId == run.Id).OrderBy(p => p.QrCode)
            .Select(p => new { p.QrCode, p.PanelCode }).ToListAsync(ct);
        if (panels.Count == 0) return null;
        return new SalesOrderLessResult(run.Id, panels.Count, panels[0].QrCode, panels[^1].QrCode, panels[0].PanelCode!, panels[^1].PanelCode!, true);
    }
}
