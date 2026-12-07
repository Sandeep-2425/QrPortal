using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using QRPortal.Api.Configuration;
using QRPortal.Api.Data;
using QRPortal.Api.Exceptions;
using QRPortal.Api.Models.Entities;
using QRPortal.Api.Models.Enums;

namespace QRPortal.Api.Integration.SalesOrders;

public interface ISalesOrderImporter
{
    /// <summary>
    /// Imports customers, item groups, items, sales orders and deliveries from the configured source into the sap.* mirror,
    /// one log.SapSyncRun per object type. Incremental mode reads only rows changed since the last completed run.
    /// Returns the run ids. Throws ConflictException if an import is already running.
    /// </summary>
    Task<IReadOnlyList<long>> RunAsync(SyncMode mode, string triggeredBy, CancellationToken ct);
}

/// <summary>
/// Writes source data into the existing sap.* mirror tables (the only place the portals read SAP data from).
/// Upserts by SAP key (CardCode, ItemCode, DocEntry), skips unchanged rows by SHA-256 of the mapped record, and never
/// deletes a mirror document: QR codes, dispatch advices and as-built records refer to them. A bad source row is logged
/// in log.SapSyncItemLog and skipped; a source outage fails the run without touching the mirror.
/// </summary>
public sealed class SalesOrderImporter(AppDbContext db, ISalesOrderSource source, IOptions<SalesOrderSourceOptions> options,
    ILogger<SalesOrderImporter> log) : ISalesOrderImporter
{
    private static readonly SemaphoreSlim Gate = new(1, 1);                 // one import at a time in this process
    private static readonly TimeSpan AbandonedAfter = TimeSpan.FromHours(6);
    private static readonly JsonSerializerOptions HashJson = new();
    private readonly SalesOrderSourceOptions _o = options.Value;

    private static readonly SapObjectType[] Order =
        [SapObjectType.Customer, SapObjectType.ItemGroup, SapObjectType.Item, SapObjectType.SalesOrder, SapObjectType.DeliveryNote];

    public async Task<IReadOnlyList<long>> RunAsync(SyncMode mode, string triggeredBy, CancellationToken ct)
    {
        if (_o.Provider == SalesOrderSourceProvider.None)
            throw new AppException("No Sales Order source is configured. Set SalesOrderSource:Provider and the SalesOrderSourceDb connection string.");
        if (!await Gate.WaitAsync(0, ct)) throw new ConflictException("An import is already running. Wait for it to finish.");
        try
        {
            await ReleaseAbandonedRunsAsync(ct);
            var ids = new List<long>();
            foreach (var type in Order)
            {
                var run = await StartRunAsync(type, mode, triggeredBy, ct);
                ids.Add(run.Id);
                var ok = await ExecuteAsync(run, ct);
                if (!ok) break;                                             // later types depend on earlier ones (orders need customers)
            }
            return ids;
        }
        finally { Gate.Release(); }
    }

    // ---------- run bookkeeping ----------

    private sealed class Counts
    {
        public int Fetched, Inserted, Updated, Unchanged, Failed;
        public DateTime? MaxUpdated;
        public void Seen(DateTime? updated) { Fetched++; if (updated > MaxUpdated || MaxUpdated is null) MaxUpdated = updated ?? MaxUpdated; }
    }

    private async Task ReleaseAbandonedRunsAsync(CancellationToken ct)
    {
        // A crash or restart mid-import leaves a Running row, which would block that object type forever (unique index).
        var cutoff = DateTime.UtcNow - AbandonedAfter;
        await db.SapSyncRuns.Where(r => r.Status == SyncStatus.Running && r.StartedAtUtc < cutoff)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, SyncStatus.Failed).SetProperty(r => r.CompletedAtUtc, DateTime.UtcNow)
                .SetProperty(r => r.ErrorSummary, "Abandoned: the run did not finish (the application stopped while it was running)."), ct);
    }

    private async Task<SapSyncRun> StartRunAsync(SapObjectType type, SyncMode mode, string triggeredBy, CancellationToken ct)
    {
        DateTime? since = null;
        if (mode == SyncMode.Incremental && type != SapObjectType.ItemGroup)   // item groups carry no change date: always read in full (small)
            since = await db.SapSyncRuns.AsNoTracking()
                .Where(r => r.ObjectType == type && (r.Status == SyncStatus.Succeeded || r.Status == SyncStatus.PartiallyFailed) && r.WatermarkTo != null)
                .OrderByDescending(r => r.Id).Select(r => r.WatermarkTo).FirstOrDefaultAsync(ct);
        var run = new SapSyncRun
        {
            ObjectType = type, Mode = since is null ? SyncMode.Full : SyncMode.Incremental, Status = SyncStatus.Running,
            StartedAtUtc = DateTime.UtcNow, TriggeredBy = Cut(triggeredBy, 100), WatermarkFrom = since
        };
        db.SapSyncRuns.Add(run);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            throw new ConflictException($"An import of {type} is already running in another instance.");
        }
        db.ChangeTracker.Clear();
        return run;
    }

    private async Task<bool> ExecuteAsync(SapSyncRun run, CancellationToken ct)
    {
        var c = new Counts();
        string? error = null;
        try
        {
            switch (run.ObjectType)
            {
                case SapObjectType.Customer: await ImportCustomersAsync(run, c, ct); break;
                case SapObjectType.ItemGroup: await ImportItemGroupsAsync(run, c, ct); break;
                case SapObjectType.Item: await ImportItemsAsync(run, c, ct); break;
                case SapObjectType.SalesOrder: await ImportSalesOrdersAsync(run, c, ct); break;
                case SapObjectType.DeliveryNote: await ImportDeliveryNotesAsync(run, c, ct); break;
            }
        }
        catch (OperationCanceledException) { error = "Cancelled."; }
        catch (SalesOrderSourceException ex) { error = ex.Message; }

        catch (Exception ex)
        {
            log.LogError(ex, "Sales order import of {Type} failed", run.ObjectType);
            error = "Import failed: " + ex.GetBaseException().Message;
        }

        db.ChangeTracker.Clear();
        var status = error is not null ? SyncStatus.Failed : c.Failed > 0 ? SyncStatus.PartiallyFailed : SyncStatus.Succeeded;
        // The watermark is the newest change date seen, so the next incremental run starts there (inclusive: the source only has dates).
        var watermark = c.MaxUpdated ?? run.WatermarkFrom;
        await db.SapSyncRuns.Where(r => r.Id == run.Id).ExecuteUpdateAsync(s => s
            .SetProperty(r => r.Status, status).SetProperty(r => r.CompletedAtUtc, DateTime.UtcNow)
            .SetProperty(r => r.WatermarkTo, watermark)
            .SetProperty(r => r.RecordsFetched, c.Fetched).SetProperty(r => r.RecordsInserted, c.Inserted)
            .SetProperty(r => r.RecordsUpdated, c.Updated).SetProperty(r => r.RecordsUnchanged, c.Unchanged)
            .SetProperty(r => r.RecordsFailed, c.Failed).SetProperty(r => r.ErrorSummary, Cut(error, 2000)), CancellationToken.None);

        log.LogInformation("Sales order import {Type}: {Status}; fetched {Fetched}, inserted {Inserted}, updated {Updated}, unchanged {Unchanged}, failed {Failed}",
            run.ObjectType, status, c.Fetched, c.Inserted, c.Updated, c.Unchanged, c.Failed);
        return error is null;
    }


    private void LogItem(SapSyncRun run, string key, SyncOutcome outcome, string? message) =>
        db.SapSyncItemLogs.Add(new SapSyncItemLog
        {
            SyncRunId = run.Id, ObjectType = run.ObjectType, SapKey = Cut(key, 50)!, Outcome = outcome,
            Message = Cut(message, 2000), LoggedAtUtc = DateTime.UtcNow
        });

    private async Task FlushAsync(CancellationToken ct)
    {
        await db.SaveChangesAsync(ct);
        db.ChangeTracker.Clear();
    }

    private static byte[] Hash<T>(T record) => SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(record, HashJson));

    private static void Stamp(SapSourcedEntity e, SapSyncRun run, byte[] hash, DateTime? updated)
    {
        e.SourceHash = hash; e.LastSyncRunId = run.Id; e.SyncedAtUtc = DateTime.UtcNow; e.SapUpdatedAt = updated;
    }

    private static string? Cut(string? s, int max) => s is null ? null : s.Length <= max ? s : s[..max];

    // ---------- master data: customers, item groups, items ----------

    /// <summary>Batch upsert for master data keyed by one SAP code. Rejected source rows are logged and skipped.</summary>
    private async Task UpsertAsync<TSrc, TEnt>(SapSyncRun run, Counts c, IAsyncEnumerable<SourceRow<TSrc>> rows,
        Func<TSrc, string> key, Func<TSrc, DateTime?> updated, Func<List<string>, CancellationToken, Task<List<TEnt>>> load,
        Func<TEnt, string> entityKey, Func<TEnt> create, Action<TSrc, TEnt> apply, CancellationToken ct)
        where TSrc : class where TEnt : SapSourcedEntity
    {
        var batch = new List<TSrc>(_o.BatchSize);
        async Task Write()
        {
            var existing = (await load(batch.Select(key).ToList(), ct)).ToDictionary(entityKey, StringComparer.OrdinalIgnoreCase);
            foreach (var src in batch)
            {
                var hash = Hash(src);
                if (existing.TryGetValue(key(src), out var e))
                {
                    if (e.SourceHash.AsSpan().SequenceEqual(hash)) { c.Unchanged++; continue; }
                    apply(src, e); Stamp(e, run, hash, updated(src)); c.Updated++;
                }
                else
                {
                    e = create(); apply(src, e); Stamp(e, run, hash, updated(src));
                    db.Add(e); existing[key(src)] = e; c.Inserted++;
                }
            }
            await FlushAsync(ct);
            batch.Clear();
        }

        await foreach (var row in rows.WithCancellation(ct))
        {
            if (row.Rejected is { } bad) { c.Fetched++; c.Failed++; LogItem(run, bad.Key, SyncOutcome.Failed, bad.Reason); continue; }
            var src = row.Value!;
            c.Seen(updated(src));
            batch.Add(src);
            if (batch.Count >= _o.BatchSize) await Write();
        }
        if (batch.Count > 0) await Write();
        else await FlushAsync(ct);                                          // pending failure logs
    }

    private Task ImportCustomersAsync(SapSyncRun run, Counts c, CancellationToken ct) =>
        UpsertAsync<SourceCustomer, SapCustomer>(run, c, source.ReadCustomersAsync(run.WatermarkFrom, ct),
            s => s.CardCode, s => s.UpdatedAt,
            (keys, t) => db.SapCustomers.Where(x => keys.Contains(x.CardCode)).ToListAsync(t), e => e.CardCode,
            () => new SapCustomer(),
            (s, e) => { e.CardCode = s.CardCode; e.CardName = s.CardName; e.CardType = s.CardType; e.EmailAddress = s.EmailAddress; e.Phone1 = s.Phone1; e.IsActive = s.IsActive; },
            ct);

    private Task ImportItemGroupsAsync(SapSyncRun run, Counts c, CancellationToken ct) =>
        UpsertAsync<SourceItemGroup, SapItemGroup>(run, c, source.ReadItemGroupsAsync(ct),
            s => s.GroupNumber.ToString(), _ => null,
            async (keys, t) => { var n = keys.Select(int.Parse).ToList(); return await db.SapItemGroups.Where(x => n.Contains(x.GroupNumber)).ToListAsync(t); },
            e => e.GroupNumber.ToString(),
            () => new SapItemGroup(),
            (s, e) => { e.GroupNumber = s.GroupNumber; e.GroupName = s.GroupName; },
            ct);

    private Task ImportItemsAsync(SapSyncRun run, Counts c, CancellationToken ct) =>
        UpsertAsync<SourceItem, SapItem>(run, c, source.ReadItemsAsync(run.WatermarkFrom, ct),
            s => s.ItemCode, s => s.UpdatedAt,
            (keys, t) => db.SapItems.Where(x => keys.Contains(x.ItemCode)).ToListAsync(t), e => e.ItemCode,
            () => new SapItem(),
            (s, e) => { e.ItemCode = s.ItemCode; e.ItemName = s.ItemName; e.ItemsGroupCode = s.ItemsGroupCode; e.InventoryUom = s.InventoryUom; e.IsActive = s.IsActive; },
            ct);

    // ---------- documents: sales orders and deliveries ----------

    private async Task<Dictionary<string, int>> CustomerIdsAsync(CancellationToken ct) =>
        await db.SapCustomers.AsNoTracking().Select(x => new { x.CardCode, x.Id }).ToDictionaryAsync(x => x.CardCode, x => x.Id, StringComparer.OrdinalIgnoreCase, ct);

    /// <summary>
    /// Writes a batch of documents. If the batch fails to save, it is retried one document at a time so that one bad
    /// document is logged as Failed instead of failing the whole run.
    /// </summary>
    private async Task WriteDocumentsAsync<TSrc>(SapSyncRun run, Counts c, List<TSrc> batch, Func<TSrc, string> key,
        Func<List<TSrc>, Counts, CancellationToken, Task> apply, CancellationToken ct)
    {
        var trial = new Counts();
        try
        {
            await apply(batch, trial, ct);
            await FlushAsync(ct);
            Add(c, trial);
        }
        catch (DbUpdateException ex)
        {
            db.ChangeTracker.Clear();
            log.LogWarning(ex, "Batch of {Count} {Type} documents failed to save; retrying one by one", batch.Count, run.ObjectType);
            foreach (var doc in batch)
            {
                var one = new Counts();
                try { await apply([doc], one, ct); await FlushAsync(ct); Add(c, one); }
                catch (DbUpdateException e1)
                {
                    db.ChangeTracker.Clear();
                    c.Failed++;
                    LogItem(run, key(doc), SyncOutcome.Failed, "Could not be saved: " + e1.GetBaseException().Message);
                    await FlushAsync(ct);
                }
            }
        }
        batch.Clear();

        static void Add(Counts to, Counts from)
        {
            to.Inserted += from.Inserted; to.Updated += from.Updated; to.Unchanged += from.Unchanged; to.Failed += from.Failed;
        }
    }

    private async Task ImportSalesOrdersAsync(SapSyncRun run, Counts c, CancellationToken ct)
    {
        var customers = await CustomerIdsAsync(ct);
        var items = await db.SapItems.AsNoTracking().Select(x => new { x.ItemCode, x.Id })
            .ToDictionaryAsync(x => x.ItemCode, x => x.Id, StringComparer.OrdinalIgnoreCase, ct);
        var batch = new List<SourceSalesOrder>(_o.BatchSize);

        async Task Apply(List<SourceSalesOrder> docs, Counts k, CancellationToken t)
        {
            var entries = docs.Select(d => d.DocEntry).ToList();
            var existing = await db.SapSalesOrders.Include(o => o.Lines).Where(o => entries.Contains(o.DocEntry)).ToDictionaryAsync(o => o.DocEntry, t);
            foreach (var s in docs)
            {
                var key = s.DocEntry.ToString();
                if (!customers.TryGetValue(s.CardCode, out var customerId))
                {
                    k.Failed++; LogItem(run, key, SyncOutcome.Failed, $"Sales order {s.DocNum}: customer {s.CardCode} is not in the imported customers (CardType not imported?).");
                    continue;
                }
                var hash = Hash(s);
                existing.TryGetValue(s.DocEntry, out var o);
                if (o is not null && o.SourceHash.AsSpan().SequenceEqual(hash)) { k.Unchanged++; continue; }
                if (o is not null && o.CustomerId != customerId)
                {
                    // QR codes, dispatch advices and secondary-customer access are tied to (order, customer); moving it would break them.
                    k.Failed++; LogItem(run, key, SyncOutcome.Failed, $"Sales order {s.DocNum}: customer changed in SAP to {s.CardCode}. Not applied; review the order manually.");
                    continue;
                }
                var isNew = o is null;
                o ??= new SapSalesOrder();
                o.DocEntry = s.DocEntry; o.DocNum = s.DocNum; o.Series = s.Series; o.DocDate = s.DocDate; o.DocDueDate = s.DocDueDate;
                o.CustomerId = customerId; o.CardCode = s.CardCode; o.CardName = s.CardName; o.NumAtCard = s.NumAtCard; o.Project = s.Project; o.ShipToCode = s.ShipToCode;
                o.DocCurrency = s.DocCurrency; o.DocTotal = s.DocTotal; o.DocumentStatus = s.DocumentStatus; o.IsCancelled = s.IsCancelled; o.Comments = s.Comments;
                o.SalesPersonCode = s.SalesPersonCode; o.SalesPersonName = s.SalesPersonName;
                var a = s.Amounts;
                o.DocRate = a.DocRate; o.DocTotalFC = a.DocTotalFC; o.VatSum = a.VatSum; o.VatSumFC = a.VatSumFC;
                o.DiscountSum = a.DiscountSum; o.DiscountSumFC = a.DiscountSumFC; o.FreightTotal = a.FreightTotal; o.FreightTotalFC = a.FreightTotalFC;
                o.RoundingDiff = a.RoundingDiff; o.RoundingDiffFC = a.RoundingDiffFC;
                Stamp(o, run, hash, s.UpdatedAt);

                var byNum = o.Lines.ToDictionary(l => l.LineNum);
                foreach (var sl in s.Lines)
                {
                    if (!byNum.TryGetValue(sl.LineNum, out var l)) { l = new SapSalesOrderLine { LineNum = sl.LineNum }; o.Lines.Add(l); }
                    l.ItemCode = sl.ItemCode; l.ItemId = items.TryGetValue(sl.ItemCode, out var itemId) ? itemId : null;
                    l.ItemDescription = sl.ItemDescription; l.Quantity = sl.Quantity; l.UnitPrice = sl.UnitPrice; l.LineTotal = sl.LineTotal;
                    l.WarehouseCode = sl.WarehouseCode; l.UomCode = sl.UomCode; l.LineStatus = sl.LineStatus; l.ShipDate = sl.ShipDate;
                    var d = sl.Details;
                    l.VisualOrder = d.VisualOrder; l.PriceCurrency = d.PriceCurrency; l.LineTotalFC = d.LineTotalFC; l.TaxCode = d.TaxCode;
                    l.VatPercent = d.VatPercent; l.VatSum = d.VatSum; l.VatSumFC = d.VatSumFC; l.HsnEntry = d.HsnEntry; l.HsnCode = d.HsnCode;
                    l.WarehouseName = d.WarehouseName;
                }
                var note = await RemoveDroppedOrderLinesAsync(o, s.Lines.Select(l => l.LineNum).ToHashSet(), t);
                if (isNew) { db.SapSalesOrders.Add(o); k.Inserted++; } else k.Updated++;
                LogItem(run, key, isNew ? SyncOutcome.Inserted : SyncOutcome.Updated, $"Sales order {s.DocNum}" + note);
            }
        }

        await foreach (var row in source.ReadSalesOrdersAsync(run.WatermarkFrom, ct).WithCancellation(ct))
        {
            if (row.Rejected is { } bad) { c.Fetched++; c.Failed++; LogItem(run, bad.Key, SyncOutcome.Failed, bad.Reason); continue; }
            c.Seen(row.Value!.UpdatedAt);
            batch.Add(row.Value);
            if (batch.Count >= _o.BatchSize) await WriteDocumentsAsync(run, c, batch, d => d.DocEntry.ToString(), Apply, ct);
        }
        if (batch.Count > 0) await WriteDocumentsAsync(run, c, batch, d => d.DocEntry.ToString(), Apply, ct);
        else await FlushAsync(ct);
    }

    /// <summary>Lines deleted in SAP are removed from the mirror unless QRPortal records still point at them.</summary>
    private async Task<string> RemoveDroppedOrderLinesAsync(SapSalesOrder o, HashSet<int> keep, CancellationToken ct)
    {
        var dropped = o.Lines.Where(l => !keep.Contains(l.LineNum)).ToList();
        if (dropped.Count == 0) return "";
        var ids = dropped.Where(l => l.Id != 0).Select(l => l.Id).ToList();
        HashSet<int> used = ids.Count == 0 ? [] : (await db.QrHeaders.Where(h => h.SalesOrderLineId != null && ids.Contains(h.SalesOrderLineId.Value)).Select(h => h.SalesOrderLineId!.Value)
            .Concat(db.DispatchAdviceLines.Where(d => ids.Contains(d.SalesOrderLineId)).Select(d => d.SalesOrderLineId))
            .Concat(db.SapDeliveryNoteLines.Where(d => d.SalesOrderLineId != null && ids.Contains(d.SalesOrderLineId.Value)).Select(d => d.SalesOrderLineId!.Value))
            .ToListAsync(ct)).ToHashSet();
        foreach (var l in dropped.Where(l => !used.Contains(l.Id))) o.Lines.Remove(l);
        var kept = dropped.Where(l => used.Contains(l.Id)).Select(l => l.LineNum).ToList();
        return kept.Count == 0 ? $"; removed {dropped.Count} line(s) deleted in SAP"
            : $"; line(s) {string.Join(", ", kept)} were deleted in SAP but are kept because QR codes, dispatch or deliveries use them";
    }

    private async Task ImportDeliveryNotesAsync(SapSyncRun run, Counts c, CancellationToken ct)
    {
        var customers = await CustomerIdsAsync(ct);
        var batch = new List<SourceDeliveryNote>(_o.BatchSize);

        async Task Apply(List<SourceDeliveryNote> docs, Counts k, CancellationToken t)
        {
            var entries = docs.Select(d => d.DocEntry).ToList();
            var existing = await db.SapDeliveryNotes.Include(d => d.Lines).Where(d => entries.Contains(d.DocEntry)).ToDictionaryAsync(d => d.DocEntry, t);
            // Resolve each delivery line's base sales-order line (BaseType 17) to the mirror's line id.
            var baseEntries = docs.SelectMany(d => d.Lines).Where(l => l.BaseType == 17 && l.BaseEntry != null).Select(l => l.BaseEntry!.Value).Distinct().ToList();
            var baseLines = baseEntries.Count == 0 ? new Dictionary<(int, int), int>() :
                (await (from l in db.SapSalesOrderLines join o in db.SapSalesOrders on l.SalesOrderId equals o.Id
                        where baseEntries.Contains(o.DocEntry) select new { o.DocEntry, l.LineNum, l.Id }).ToListAsync(t))
                .ToDictionary(x => (x.DocEntry, x.LineNum), x => x.Id);

            foreach (var s in docs)
            {
                var key = s.DocEntry.ToString();
                if (!customers.TryGetValue(s.CardCode, out var customerId))
                {
                    k.Failed++; LogItem(run, key, SyncOutcome.Failed, $"Delivery {s.DocNum}: customer {s.CardCode} is not in the imported customers.");
                    continue;
                }
                var hash = Hash(s);
                existing.TryGetValue(s.DocEntry, out var d);
                if (d is not null && d.SourceHash.AsSpan().SequenceEqual(hash))
                {
                    // Content unchanged, but a base order imported after this delivery can now be linked.
                    if (!d.Lines.Any(l => l.SalesOrderLineId == null && l.BaseType == 17)) { k.Unchanged++; continue; }
                }
                if (d is not null && d.CustomerId != customerId)
                {
                    k.Failed++; LogItem(run, key, SyncOutcome.Failed, $"Delivery {s.DocNum}: customer changed in SAP to {s.CardCode}. Not applied.");
                    continue;
                }
                var isNew = d is null;
                d ??= new SapDeliveryNote();
                d.DocEntry = s.DocEntry; d.DocNum = s.DocNum; d.Series = s.Series; d.DocDate = s.DocDate; d.CustomerId = customerId;
                d.CardCode = s.CardCode; d.CardName = s.CardName; d.NumAtCard = s.NumAtCard; d.Project = s.Project;
                d.DocumentStatus = s.DocumentStatus; d.IsCancelled = s.IsCancelled; d.Comments = s.Comments;
                Stamp(d, run, hash, s.UpdatedAt);

                var byNum = d.Lines.ToDictionary(l => l.LineNum);
                foreach (var sl in s.Lines)
                {
                    if (!byNum.TryGetValue(sl.LineNum, out var l)) { l = new SapDeliveryNoteLine { LineNum = sl.LineNum }; d.Lines.Add(l); }
                    l.ItemCode = sl.ItemCode; l.ItemDescription = sl.ItemDescription; l.Quantity = sl.Quantity; l.WarehouseCode = sl.WarehouseCode;
                    l.BaseType = sl.BaseType; l.BaseEntry = sl.BaseEntry; l.BaseLine = sl.BaseLine;
                    l.SalesOrderLineId = sl is { BaseType: 17, BaseEntry: { } be, BaseLine: { } bl } && baseLines.TryGetValue((be, bl), out var lineId) ? lineId : null;
                }
                var keep = s.Lines.Select(l => l.LineNum).ToHashSet();
                foreach (var gone in d.Lines.Where(l => !keep.Contains(l.LineNum)).ToList()) d.Lines.Remove(gone);
                if (isNew) { db.SapDeliveryNotes.Add(d); k.Inserted++; } else k.Updated++;
                LogItem(run, key, isNew ? SyncOutcome.Inserted : SyncOutcome.Updated, $"Delivery {s.DocNum}");
            }
        }

        await foreach (var row in source.ReadDeliveryNotesAsync(run.WatermarkFrom, ct).WithCancellation(ct))
        {
            if (row.Rejected is { } bad) { c.Fetched++; c.Failed++; LogItem(run, bad.Key, SyncOutcome.Failed, bad.Reason); continue; }
            c.Seen(row.Value!.UpdatedAt);
            batch.Add(row.Value);
            if (batch.Count >= _o.BatchSize) await WriteDocumentsAsync(run, c, batch, d => d.DocEntry.ToString(), Apply, ct);
        }
        if (batch.Count > 0) await WriteDocumentsAsync(run, c, batch, d => d.DocEntry.ToString(), Apply, ct);
        else await FlushAsync(ct);
    }
}
