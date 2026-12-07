using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QRPortal.Api.Configuration;
using Microsoft.Extensions.Options;
using QRPortal.Api.Data;
using QRPortal.Api.DTOs.Portal;
using QRPortal.Api.Exceptions;
using QRPortal.Api.Models.Entities;
using QRPortal.Api.Models.Enums;
using QRPortal.Api.Services.Interfaces;
using QRPortal.Api.Services;
using QRPortal.Api.Services.Portal;
using QRPortal.Api.Services.Qr;

namespace QRPortal.Api.Controllers.Portal;

/// <summary>
/// Special approvals (FRD: management approval to go ahead without a locked as-built), per sales order and FG code. Recording one
/// immediately triggers QR generation for that FG (decision B). Administrator only until FRD question Q6 says who may approve.
/// </summary>
[ApiController]
[Route("api/special-approvals")]
[Authorize(Policy = Policies.ReadAll)]
public sealed class SpecialApprovalsController(AppDbContext db, ICurrentUser user, IAuditService audit, IQrAutoGeneration auto, IOptions<QrOptions> options) : ControllerBase
{
    private IQueryable<(SpecialApproval A, int DocNum, string Customer)> Rows() =>
        from a in db.SpecialApprovals.AsNoTracking()
        join o in db.SapSalesOrders.AsNoTracking() on a.SalesOrderId equals o.Id
        select ValueTuple.Create(a, o.DocNum, o.CardName);

    private static SpecialApprovalRow Map(SpecialApproval a, int docNum, string customer) =>
        new(a.Id, a.SalesOrderId, docNum, a.FgCode, customer, a.Reason, a.ApprovedByName, a.ApprovedAtUtc, a.Status.ToString(), a.ClosedAtUtc);

    [HttpGet]
    public async Task<PagedResult<SpecialApprovalRow>> List(string? q, string? status, int? salesOrderId, int page = 1, int pageSize = 25, CancellationToken ct = default)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var query = from a in db.SpecialApprovals.AsNoTracking()
                    join o in db.SapSalesOrders.AsNoTracking() on a.SalesOrderId equals o.Id
                    select new { a, o.DocNum, Customer = o.CardName };
        if (Enum.TryParse<SpecialApprovalStatus>(status, true, out var st)) query = query.Where(x => x.a.Status == st);
        if (salesOrderId is { } so) query = query.Where(x => x.a.SalesOrderId == so);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var s = q.Trim();
            query = query.Where(x => x.a.FgCode.Contains(s) || x.Customer.Contains(s) || x.DocNum.ToString().Contains(s) || x.a.Reason.Contains(s) || x.a.ApprovedByName.Contains(s));
        }
        var total = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(x => x.a.ApprovedAtUtc).ThenByDescending(x => x.a.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new(rows.Select(x => Map(x.a, x.DocNum, x.Customer)).ToList(), total, page, pageSize);
    }

    [HttpPost]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<SpecialApprovalResult> Create([FromBody] CreateSpecialApprovalRequest body, CancellationToken ct)
    {
        var min = options.Value.EffectiveReasonMinLength;
        var reason = (body.Reason ?? "").Trim();
        var by = (body.ApprovedBy ?? "").Trim();
        var fg = (body.FgCode ?? "").Trim();
        if (reason.Length < min) throw new FieldException("reason", $"A reason of at least {min} characters is required.");
        if (reason.Length > 500) throw new FieldException("reason", "The reason can be at most 500 characters.");
        if (by.Length < 2) throw new FieldException("approvedBy", "The approving manager is required.");
        if (by.Length > 150) throw new FieldException("approvedBy", "The approving manager's name is too long.");
        if (fg.Length == 0) throw new FieldException("fgCode", "FG code is required.");

        var order = await db.SapSalesOrders.AsNoTracking().Where(o => o.Id == body.SalesOrderId)
            .Select(o => new { o.Id, o.DocNum, o.CustomerId, o.CardName, o.IsCancelled }).FirstOrDefaultAsync(ct) ?? throw new NotFoundException("Sales order not found.");
        if (order.IsCancelled) throw new ConflictException("This sales order is cancelled in SAP.");
        var itemCode = await db.SapSalesOrderLines.AsNoTracking().Where(l => l.SalesOrderId == order.Id && l.ItemCode == fg).Select(l => l.ItemCode).FirstOrDefaultAsync(ct)
            ?? throw new FieldException("fgCode", "This FG code is not on the sales order.");   // exact SAP spelling, not the typed one
        if (!await db.PrimaryCustomers.AnyAsync(c => c.Id == order.CustomerId && c.IsPortalEnabled, ct))
            throw new ConflictException("This order's customer is not an enabled portal customer.");
        if (await db.AsBuiltLocks.AnyAsync(a => a.SalesOrderId == order.Id && a.Status == AsBuiltStatus.Locked, ct))
            throw new ConflictException("The as-built for this order is already locked, so no special approval is needed.");

        var approval = new SpecialApproval
        {
            PrimaryCustomerId = order.CustomerId, SalesOrderId = order.Id, FgCode = itemCode, Reason = reason, ApprovedByName = by,
            ApprovedByUserId = user.UserId, ApprovedAtUtc = DateTime.UtcNow, Status = SpecialApprovalStatus.Active,
            CreatedAtUtc = DateTime.UtcNow, CreatedByUserId = user.UserId,
        };
        db.SpecialApprovals.Add(approval);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();   // the unique "one active approval per order and FG" index (or a parallel request) may have rejected it
            if (await db.SpecialApprovals.AsNoTracking().AnyAsync(a => a.SalesOrderId == order.Id && a.FgCode == itemCode && a.Status == SpecialApprovalStatus.Active, ct))
                throw new ConflictException("There is already an active special approval for this FG on this order.");
            throw;
        }
        await audit.LogAsync(AuditAction.Approve, "SpecialApproval", approval.Id.ToString(), user.UserId, user.UserName, order.CustomerId,
            newValues: new { salesOrder = order.DocNum, fgCode = itemCode, reason, approvedBy = by }, ct: ct);

        // the approval stands whatever generation does; its outcome is reported, never thrown
        var outcome = await auto.OnSpecialApprovalAsync(order.Id, itemCode, QrActor.From(user), ct);
        return new SpecialApprovalResult(Map(approval, order.DocNum, order.CardName), outcome);
    }

    /// <summary>Withdraws an active approval. QR codes already generated under it are kept (they are never deleted); no new ones are generated.</summary>
    [HttpPost("{id:int}/revoke")]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<SpecialApprovalRow> Revoke(int id, CancellationToken ct)
    {
        var a = await db.SpecialApprovals.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Special approval not found.");
        if (a.Status != SpecialApprovalStatus.Active) throw new ConflictException($"This approval is already {a.Status}.");
        a.Status = SpecialApprovalStatus.Revoked; a.ClosedAtUtc = DateTime.UtcNow; a.UpdatedAtUtc = DateTime.UtcNow; a.UpdatedByUserId = user.UserId;
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw new ConflictException("This approval was changed by someone else. Reload and try again."); }
        await audit.LogAsync(AuditAction.Update, "SpecialApproval", a.Id.ToString(), user.UserId, user.UserName, a.PrimaryCustomerId,
            oldValues: new { status = "Active" }, newValues: new { status = "Revoked" }, ct: ct);
        var o = await db.SapSalesOrders.AsNoTracking().Where(x => x.Id == a.SalesOrderId).Select(x => new { x.DocNum, x.CardName }).FirstAsync(ct);
        return Map(a, o.DocNum, o.CardName);
    }
}
