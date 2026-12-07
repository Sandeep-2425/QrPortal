using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using QRPortal.Api.Configuration;
using QRPortal.Api.Data;
using QRPortal.Api.Exceptions;
using QRPortal.Api.Integration.SalesOrders;
using QRPortal.Api.Models.Enums;
using QRPortal.Api.Services;
using QRPortal.Api.Services.Interfaces;

namespace QRPortal.Api.Controllers.Portal;

/// <summary>Sales Order data source: connection status, import history and "import now". Administrator only.</summary>
[ApiController]
[Route("api/sap-sync")]
[Authorize(Policy = Policies.AdminOnly)]
public sealed class SapSyncController(AppDbContext db, ISalesOrderSource source, SalesOrderSyncRunner runner,
    IOptions<SalesOrderSourceOptions> options, IAuditService audit, ICurrentUser current) : ControllerBase
{
    public sealed record RunRequest(bool Full = false);
    public sealed record MirrorCounts(int Customers, int Items, int SalesOrders, int OpenSalesOrders, int Deliveries, int PortalCustomers);
    public sealed record RunRow(long Id, string ObjectType, string Mode, string Status, DateTime StartedAtUtc, DateTime? CompletedAtUtc,
        string? TriggeredBy, int Fetched, int Inserted, int Updated, int Unchanged, int Failed, string? ErrorSummary);
    public sealed record ItemRow(string SapKey, string Outcome, string? Message, DateTime LoggedAtUtc);
    public sealed record StatusDto(string Provider, string Description, bool Configured, bool Reachable, string Message, bool Running,
        int ScheduleMinutes, string ItemScope, DateOnly? DocumentsFrom, MirrorCounts Mirror, IReadOnlyList<RunRow> Latest);

    [HttpGet("status")]
    public async Task<StatusDto> Status(CancellationToken ct)
    {
        var o = options.Value;
        var check = await source.CheckAsync(ct);
        var mirror = new MirrorCounts(await db.SapCustomers.CountAsync(ct), await db.SapItems.CountAsync(ct), await db.SapSalesOrders.CountAsync(ct),
            await db.SapSalesOrders.CountAsync(x => x.DocumentStatus == "bost_Open" && !x.IsCancelled, ct), await db.SapDeliveryNotes.CountAsync(ct),
            await db.PrimaryCustomers.CountAsync(ct));
        // Latest run per object type, in import order.
        var latestIds = await db.SapSyncRuns.GroupBy(r => r.ObjectType).Select(g => g.Max(r => r.Id)).ToListAsync(ct);
        var latest = await Runs(db.SapSyncRuns.Where(r => latestIds.Contains(r.Id)), ct);
        latest = latest.OrderBy(r => Enum.Parse<SapObjectType>(r.ObjectType)).ToList();
        return new StatusDto(o.Provider.ToString(), source.Description, o.Provider != SalesOrderSourceProvider.None, check.Reachable, check.Message,
            runner.IsRunning || latest.Any(r => r.Status == nameof(SyncStatus.Running)), o.ScheduleInterval is { } iv ? (int)Math.Ceiling(iv.TotalMinutes) : 0, o.ImportAllItems ? "All" : "Referenced",
            o.DocumentsFrom, mirror, latest);
    }

    [HttpGet("runs")]
    public async Task<IReadOnlyList<RunRow>> List(int take = 30, CancellationToken ct = default) =>
        await Runs(db.SapSyncRuns.OrderByDescending(r => r.Id).Take(Math.Clamp(take, 1, 200)), ct);

    [HttpGet("runs/{id:long}/items")]
    public async Task<IReadOnlyList<ItemRow>> Items(long id, string? outcome = "Failed", CancellationToken ct = default)
    {
        var q = db.SapSyncItemLogs.AsNoTracking().Where(x => x.SyncRunId == id);
        if (Enum.TryParse<SyncOutcome>(outcome, true, out var oc)) q = q.Where(x => x.Outcome == oc);
        return (await q.OrderBy(x => x.Id).Take(500).ToListAsync(ct)).Select(x => new ItemRow(x.SapKey, x.Outcome.ToString(), x.Message, x.LoggedAtUtc)).ToList();
    }

    /// <summary>Starts an import in the background. Incremental unless Full is set. 202 Accepted; poll /status.</summary>
    [HttpPost("run")]
    public async Task<IActionResult> Run(RunRequest? r, CancellationToken ct)
    {
        if (options.Value.Provider == SalesOrderSourceProvider.None)
            throw new AppException("No Sales Order source is configured. Set SalesOrderSource:Provider and the SalesOrderSourceDb connection string.");
        var mode = r?.Full == true ? SyncMode.Full : SyncMode.Incremental;
        if (!runner.TryStart(mode, current.UserName ?? "administrator")) throw new ConflictException("An import is already running. Wait for it to finish.");
        await audit.LogAsync(AuditAction.Other, "SapSync", null, current.UserId, current.UserName, newValues: new { mode = mode.ToString() }, ct: ct);
        return Accepted(new { started = true, mode = mode.ToString() });
    }

    private static async Task<List<RunRow>> Runs(IQueryable<Models.Entities.SapSyncRun> q, CancellationToken ct) =>
        (await q.AsNoTracking().ToListAsync(ct)).Select(r => new RunRow(r.Id, r.ObjectType.ToString(), r.Mode.ToString(), r.Status.ToString(),
            r.StartedAtUtc, r.CompletedAtUtc, r.TriggeredBy, r.RecordsFetched, r.RecordsInserted, r.RecordsUpdated, r.RecordsUnchanged,
            r.RecordsFailed, r.ErrorSummary)).ToList();
}
