using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QRPortal.Api.Data;
using QRPortal.Api.DTOs.Portal;
using QRPortal.Api.Exceptions;
using QRPortal.Api.Models.Enums;
using QRPortal.Api.Services;
using QRPortal.Api.Services.Portal;
using QRPortal.Api.Services.Qr;
using QRPortal.Api.Services.Interfaces;

namespace QRPortal.Api.Controllers.Portal;

/// <summary>
/// Generation run log: every attempt to generate QR codes, including the ones that were blocked (waiting for an as-built lock or
/// approval) or failed. Staff only; retry is administrator only.
/// </summary>
[ApiController]
[Route("api/qr-generation/runs")]
[Authorize(Policy = Policies.ReadAll)]
public sealed class QrGenerationRunsController(AppDbContext db, IQrGenerationService generation, ICurrentUser user, IQrDeliveryProcessor deliveries) : ControllerBase
{
    /// <summary>Processes deliveries now (the same step that runs after every SAP import): invalidates panels of cancelled deliveries and generates QR codes for delivered quantity that has none.</summary>
    [HttpPost("process-deliveries")]
    [Authorize(Policy = Policies.AdminOnly)]
    public Task<QrDeliveryProcessingResult> ProcessDeliveries(CancellationToken ct) => deliveries.ProcessAsync(ct);

    private IQueryable<RunProjection> Query() =>
        from r in db.QrGenerationRuns.AsNoTracking()
        join c in db.SapCustomers.AsNoTracking() on r.PrimaryCustomerId equals c.Id
        join o0 in db.SapSalesOrders.AsNoTracking() on r.SalesOrderId equals o0.Id into oj
        from o in oj.DefaultIfEmpty()
        join u0 in db.Users.AsNoTracking() on r.CreatedByUserId equals u0.Id into uj
        from u in uj.DefaultIfEmpty()
        select new RunProjection
        {
            Run = r, Customer = c.CardName, DocNum = o != null ? (int?)o.DocNum : null, By = u == null ? null : u.DisplayName,
        };

    private sealed class RunProjection
    {
        public QRPortal.Api.Models.Entities.QrGenerationRun Run { get; set; } = null!;
        public string Customer { get; set; } = "";
        public int? DocNum { get; set; }
        public string? By { get; set; }
    }

    private static QrRunRow Map(RunProjection x) => new(x.Run.Id, x.Run.StartedAtUtc, x.Run.CompletedAtUtc, x.Run.Trigger.ToString(), x.Run.Status.ToString(),
        x.Run.Basis.ToString(), x.DocNum, x.Run.SalesOrderId, x.Run.SalesOrderLineId, x.Run.FgCode, x.Customer, x.Run.RequestedPanels, x.Run.CreatedPanels,
        x.Run.SkippedExisting, x.Run.Reason, x.Run.Error, x.By ?? (x.Run.CreatedByUserId is null ? "System" : "Unknown user"));

    [HttpGet]
    public async Task<PagedResult<QrRunRow>> List(string? q, string? status, string? trigger, int? salesOrderId, int page = 1, int pageSize = 25, CancellationToken ct = default)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var query = Query();
        if (Enum.TryParse<QrRunStatus>(status, true, out var st)) query = query.Where(x => x.Run.Status == st);
        if (Enum.TryParse<QrRunTrigger>(trigger, true, out var tr)) query = query.Where(x => x.Run.Trigger == tr);
        if (salesOrderId is { } so) query = query.Where(x => x.Run.SalesOrderId == so);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var s = q.Trim();
            query = query.Where(x => x.Run.FgCode.Contains(s) || x.Customer.Contains(s) || (x.DocNum != null && x.DocNum.Value.ToString().Contains(s)) ||
                (x.Run.Reason != null && x.Run.Reason.Contains(s)));
        }
        var total = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(x => x.Run.StartedAtUtc).ThenByDescending(x => x.Run.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new(rows.Select(Map).ToList(), total, page, pageSize);
    }

    [HttpGet("{id:long}")]
    public async Task<QrRunRow> Get(long id, CancellationToken ct) =>
        Map(await Query().FirstOrDefaultAsync(x => x.Run.Id == id, ct) ?? throw new NotFoundException("Generation run not found."));

    /// <summary>Retries a failed or blocked sales-order run (e.g. after the as-built was locked). A sales-order-less run is retried by resubmitting it with the same request id.</summary>
    [HttpPost("{id:long}/retry")]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<QrGenerationResult> Retry(long id, CancellationToken ct)
    {
        var run = await db.QrGenerationRuns.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id, ct) ?? throw new NotFoundException("Generation run not found.");
        if (run.Status is not (QrRunStatus.Failed or QrRunStatus.Blocked))
            throw new ConflictException($"Only failed or blocked runs can be retried; this run is {run.Status}.");
        if (run.SalesOrderId is not { } orderId || run.SalesOrderLineId is not { } lineId)
            throw new ConflictException("A sales-order-less run is retried by submitting it again with the same request id.");
        return await generation.GenerateAsync(new QrGenerationRequest(orderId, [lineId], QrRunTrigger.AdminRetry), QrActor.From(user), ct);
    }
}
