using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using QRPortal.Api.Configuration;
using QRPortal.Api.Data;
using QRPortal.Api.Exceptions;
using QRPortal.Api.Models.Entities;
using QRPortal.Api.Models.Enums;
using QRPortal.Api.Services.Interfaces;
using QRPortal.Api.Services.Portal;
using QRPortal.Api.Services.Qr;

namespace QRPortal.Tests;

/// <summary>
/// Database tests for Module 2. They run against a throw-away database created from the real migrations on SQL Server LocalDB
/// ((localdb)\MSSQLLocalDB, or the server in QRPORTAL_TEST_SERVER). Without a reachable SQL Server they return immediately and
/// pass (the fixture says so in <see cref="QrDbFixture.Skipped"/>), so a machine without LocalDB can still run the unit tests.
/// </summary>
public sealed class QrDbFixture : IAsyncLifetime
{
    private readonly string _server = Environment.GetEnvironmentVariable("QRPORTAL_TEST_SERVER") ?? @"(localdb)\MSSQLLocalDB";
    private readonly string _db = "QRPortal_Test_" + Guid.NewGuid().ToString("N");
    public bool Available { get; private set; }
    public string? Skipped { get; private set; }
    private string Conn => new SqlConnectionStringBuilder { DataSource = _server, InitialCatalog = _db, IntegratedSecurity = true, TrustServerCertificate = true }.ConnectionString;

    public AppDbContext NewDb() => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseSqlServer(Conn, s => s.EnableRetryOnFailure(3)).Options);

    public async Task InitializeAsync()
    {
        try
        {
            await using var db = NewDb();
            await db.Database.MigrateAsync();
            Available = true;
        }
        catch (Exception ex) { Skipped = "SQL Server not available: " + ex.Message; }
    }

    public async Task DisposeAsync()
    {
        if (!Available) return;
        await using var db = NewDb();
        await db.Database.EnsureDeletedAsync();
    }
}

public class QrGenerationDbTests(QrDbFixture fx) : IClassFixture<QrDbFixture>
{
    private static int _docEntry = Random.Shared.Next(1_000_000, 2_000_000);

    private sealed class FakeUser(bool admin = true) : ICurrentUser
    {
        public bool IsAuthenticated => true; public int? UserId => null; public string? UserName => "tester"; public PortalUserType? UserType => PortalUserType.Internal;
        public int? PrimaryCustomerId => null; public int? SecondaryCustomerId => null; public bool IsInternal => true; public bool IsAdministrator => admin;
        public bool IsAuditor => false; public bool IsPrimaryCustomer => false; public bool IsSecondaryCustomer => false; public string? IpAddress => null; public string? CorrelationId => null;
        public void EnsureCanAccessCustomer(int primaryCustomerId) { }
    }

    private sealed class NoAudit : IAuditService
    {
        public Task LogAsync(AuditAction action, string entityName, string? entityId, int? userId, string? userName, int? primaryCustomerId = null,
            object? oldValues = null, object? newValues = null, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class FailingTokens(int okCount) : IQrTokenService
    {
        private int _n;
        public string Generate() => ++_n > okCount ? throw new InvalidOperationException("simulated failure") : Convert.ToHexString(Guid.NewGuid().ToByteArray());
        public bool IsWellFormed(string? token) => true;
        public string BuildUrl(string token) => token;
    }

    private static QrGenerationService Service(AppDbContext db, QrOptions? o = null, IQrTokenService? tokens = null)
    {
        var opts = Options.Create(o ?? new QrOptions());
        return new QrGenerationService(db, new FakeUser(), new NoAudit(), new QrEligibilityService(db, opts), new QrIdentifierService(db),
            tokens ?? new QrTokenService(opts), opts, NullLogger<QrGenerationService>.Instance);
    }

    private sealed record Seeded(int CustomerId, int OrderId, int LineId, string Fg, int DeliveryLineId = 0);

    /// <summary>One portal customer, one order with one FG line of <paramref name="qty"/>. lockStatus null = no as-built record.</summary>
    private async Task<Seeded> SeedAsync(int qty, string? fg = null, AsBuiltStatus? lockStatus = AsBuiltStatus.Locked, int? customerId = null, decimal? delivered = null)
    {
        fg ??= "FG-" + Guid.NewGuid().ToString("N")[..8];
        await using var db = fx.NewDb();
        if (customerId is null)
        {
            var c = new SapCustomer { CardCode = "C" + Guid.NewGuid().ToString("N")[..10], CardName = "Test customer" };
            db.SapCustomers.Add(c);
            await db.SaveChangesAsync();
            db.PrimaryCustomers.Add(new PrimaryCustomer { Id = c.Id, DisplayName = "Test customer", IsPortalEnabled = true });
            await db.SaveChangesAsync();
            customerId = c.Id;
        }
        var cust = await db.SapCustomers.AsNoTracking().FirstAsync(x => x.Id == customerId);
        var de = Interlocked.Increment(ref _docEntry);
        var o = new SapSalesOrder { DocEntry = de, DocNum = de, DocDate = new DateOnly(2026, 1, 1), CustomerId = cust.Id, CardCode = cust.CardCode, CardName = cust.CardName, DocumentStatus = "bost_Open" };
        o.Lines.Add(new SapSalesOrderLine { LineNum = 0, ItemCode = fg, Quantity = qty });
        db.SapSalesOrders.Add(o);
        await db.SaveChangesAsync();
        if (lockStatus is { } st)
        {
            db.AsBuiltLocks.Add(new AsBuiltLock { SalesOrderId = o.Id, PrimaryCustomerId = cust.Id, Status = st });
            await db.SaveChangesAsync();
        }
        // by default the whole ordered quantity has been delivered (one delivery), so tests about other rules need no extra setup;
        // pass delivered: 0 for an order nothing has shipped on
        var dq = delivered ?? qty;
        var dl = dq > 0 ? (await AddDeliveryAsync(cust.Id, o.Id, o.Lines[0].Id, fg, dq)).LineId : 0;
        return new Seeded(cust.Id, o.Id, o.Lines[0].Id, fg, dl);
    }

    private static int _deliveryEntry = Random.Shared.Next(5_000_000, 6_000_000);

    /// <summary>One SAP delivery with one line based on the sales-order line (BaseType 17, BaseEntry/BaseLine of the order).</summary>
    private async Task<(int DeliveryId, int LineId)> AddDeliveryAsync(int customerId, int orderId, int orderLineId, string item, decimal qty, bool cancelled = false)
    {
        await using var db = fx.NewDb();
        var cust = await db.SapCustomers.AsNoTracking().FirstAsync(x => x.Id == customerId);
        var order = await db.SapSalesOrders.AsNoTracking().FirstAsync(x => x.Id == orderId);
        var line = await db.SapSalesOrderLines.AsNoTracking().FirstAsync(x => x.Id == orderLineId);
        var de = Interlocked.Increment(ref _deliveryEntry);
        var d = new SapDeliveryNote { DocEntry = de, DocNum = de, DocDate = new DateOnly(2026, 2, 1), CustomerId = customerId, CardCode = cust.CardCode, CardName = cust.CardName,
            DocumentStatus = "bost_Open", IsCancelled = cancelled };
        d.Lines.Add(new SapDeliveryNoteLine { LineNum = 0, ItemCode = item, Quantity = qty, BaseType = 17, BaseEntry = order.DocEntry, BaseLine = line.LineNum, SalesOrderLineId = orderLineId });
        db.SapDeliveryNotes.Add(d);
        await db.SaveChangesAsync();
        return (d.Id, d.Lines[0].Id);
    }

    private async Task SetCancelledAsync(int deliveryId, bool cancelled)
    {
        await using var db = fx.NewDb();
        var d = await db.SapDeliveryNotes.FirstAsync(x => x.Id == deliveryId);
        d.IsCancelled = cancelled; await db.SaveChangesAsync();
    }

    private async Task<List<QrPanel>> PanelsOf(int lineId)
    {
        await using var db = fx.NewDb();
        return await (from p in db.QrPanels.AsNoTracking() join h in db.QrHeaders on p.QrHeaderId equals h.Id where h.SalesOrderLineId == lineId orderby p.SequenceNo select p).ToListAsync();
    }

    private static Task<QrGenerationResult> Gen(AppDbContext db, int orderId, QrOptions? o = null, IQrTokenService? t = null, IReadOnlyCollection<int>? lines = null) =>
        Service(db, o, t).GenerateAsync(new QrGenerationRequest(orderId, lines, QrRunTrigger.AsBuiltLocked), QrActor.System("test"), CancellationToken.None);

    [Fact]
    public async Task Generates_one_panel_per_unit_with_unique_identifiers_history_and_run()
    {
        if (!fx.Available) return;
        var s = await SeedAsync(5);
        await using var db = fx.NewDb();
        var r = await Gen(db, s.OrderId);
        Assert.Equal(5, r.Generated);

        var panels = await PanelsOf(s.LineId);
        Assert.Equal(Enumerable.Range(1, 5).Select(i => $"{s.Fg}-{i:D4}"), panels.Select(p => p.PanelCode));
        Assert.Equal(5, panels.Select(p => p.QrCode).Distinct().Count());
        Assert.Equal(5, panels.Select(p => p.QrToken).Distinct().Count());
        Assert.All(panels, p => { Assert.Matches("^QR[0-9]{10}$", p.QrCode); Assert.Equal(32, p.QrToken.Length); Assert.Equal(PanelStatus.Generated, p.Status); Assert.NotNull(p.GenerationRunId); });

        var run = await db.QrGenerationRuns.AsNoTracking().SingleAsync(x => x.SalesOrderLineId == s.LineId);
        Assert.Equal(QrRunStatus.Completed, run.Status);
        Assert.Equal(ApprovalBasis.AsBuiltLocked, run.Basis);
        Assert.Equal(5, run.CreatedPanels);
        var ids = panels.Select(p => p.Id).ToList();
        Assert.Equal(5, await db.QrPanelHistories.CountAsync(h => ids.Contains(h.QrPanelId) && h.Event == QrHistoryEvent.Generated));
        var header = await db.QrHeaders.AsNoTracking().SingleAsync(h => h.SalesOrderLineId == s.LineId);
        Assert.Equal((s.Fg, QrOrigin.SalesOrder, 5), (header.FgCode, header.SourceType, header.PanelCount));
    }

    [Fact]
    public async Task Running_again_creates_nothing()
    {
        if (!fx.Available) return;
        var s = await SeedAsync(4);
        await using (var db = fx.NewDb()) await Gen(db, s.OrderId);
        await using (var db = fx.NewDb()) await Assert.ThrowsAsync<ConflictException>(() => Gen(db, s.OrderId));
        Assert.Equal(4, (await PanelsOf(s.LineId)).Count);
        await using var chk = fx.NewDb();
        Assert.Equal(1, await chk.QrGenerationRuns.CountAsync(r => r.SalesOrderLineId == s.LineId && r.Status == QrRunStatus.Completed));
    }

    [Fact]
    public async Task Without_lock_or_approval_nothing_is_generated_and_the_block_is_recorded_then_special_approval_unblocks()
    {
        if (!fx.Available) return;
        var s = await SeedAsync(3, lockStatus: AsBuiltStatus.Open);
        await using (var db = fx.NewDb()) await Assert.ThrowsAsync<ConflictException>(() => Gen(db, s.OrderId));
        Assert.Empty(await PanelsOf(s.LineId));
        await using (var db = fx.NewDb())
            Assert.Equal(1, await db.QrGenerationRuns.CountAsync(r => r.SalesOrderLineId == s.LineId && r.Status == QrRunStatus.Blocked && r.Basis == ApprovalBasis.None));

        await using (var db = fx.NewDb())
        {
            await Assert.ThrowsAsync<ConflictException>(() => Gen(db, s.OrderId));   // asking again does not pile up blocked rows
        }
        await using (var db = fx.NewDb())
        {
            Assert.Equal(1, await db.QrGenerationRuns.CountAsync(r => r.SalesOrderLineId == s.LineId && r.Status == QrRunStatus.Blocked));
            db.SpecialApprovals.Add(new SpecialApproval { PrimaryCustomerId = s.CustomerId, SalesOrderId = s.OrderId, FgCode = s.Fg, Reason = "Customer needs the panels early", ApprovedByName = "A Manager" });
            await db.SaveChangesAsync();
        }
        await using (var db = fx.NewDb())
        {
            Assert.Equal(3, (await Gen(db, s.OrderId)).Generated);
            var run = await db.QrGenerationRuns.AsNoTracking().SingleAsync(r => r.SalesOrderLineId == s.LineId && r.Status == QrRunStatus.Completed);
            Assert.Equal(ApprovalBasis.SpecialApproval, run.Basis);
            Assert.NotNull(run.SpecialApprovalId);
        }
    }

    [Fact]
    public async Task A_second_delivery_generates_only_its_own_panels_and_numbering_continues()
    {
        if (!fx.Available) return;
        var s = await SeedAsync(3);
        await using (var db = fx.NewDb()) await Gen(db, s.OrderId);
        await using (var db = fx.NewDb())
        {
            await AddDeliveryAsync(s.CustomerId, s.OrderId, s.LineId, s.Fg, 2);   // a second delivery of 2 more units
        }
        await using (var db = fx.NewDb()) Assert.Equal(2, (await Gen(db, s.OrderId)).Generated);
        var panels = await PanelsOf(s.LineId);
        Assert.Equal(Enumerable.Range(1, 5).Select(i => $"{s.Fg}-{i:D4}"), panels.Select(p => p.PanelCode));
        Assert.Equal(Enumerable.Range(1, 5), panels.Select(p => p.SequenceNo));
        await using var chk = fx.NewDb();
        Assert.Equal(1, await chk.QrHeaders.CountAsync(h => h.SalesOrderLineId == s.LineId));
    }

    [Fact]
    public async Task Parallel_runs_for_one_order_never_duplicate_panels()
    {
        if (!fx.Available) return;
        var s = await SeedAsync(20);
        var tasks = Enumerable.Range(0, 4).Select(async _ =>
        {
            await using var db = fx.NewDb();
            try { return (await Gen(db, s.OrderId)).Generated; }
            catch (ConflictException) { return 0; }    // lost the race: nothing left to do
        });
        var created = await Task.WhenAll(tasks);
        Assert.Equal(20, created.Sum());
        var panels = await PanelsOf(s.LineId);
        Assert.Equal(20, panels.Count);
        Assert.Equal(20, panels.Select(p => p.PanelCode).Distinct().Count());
        Assert.Equal(20, panels.Select(p => p.QrCode).Distinct().Count());
        Assert.Equal(Enumerable.Range(1, 20), panels.Select(p => p.SequenceNo));
    }

    [Fact]
    public async Task Panel_numbers_continue_across_orders_of_the_same_fg()
    {
        if (!fx.Available) return;
        var a = await SeedAsync(2);
        var b = await SeedAsync(2, fg: a.Fg);
        await using (var db = fx.NewDb()) await Gen(db, a.OrderId);
        await using (var db = fx.NewDb()) await Gen(db, b.OrderId);
        Assert.Equal([$"{a.Fg}-0003", $"{a.Fg}-0004"], (await PanelsOf(b.LineId)).Select(p => p.PanelCode));
    }

    [Fact]
    public async Task Only_fg_lines_get_panels_when_an_fg_rule_is_configured()
    {
        if (!fx.Available) return;
        var s = await SeedAsync(2, fg: "FGX-" + Guid.NewGuid().ToString("N")[..6]);
        int consLine;
        await using (var db = fx.NewDb())
        {
            var cons = new SapSalesOrderLine { SalesOrderId = s.OrderId, LineNum = 1, ItemCode = "CONSUMABLE-1", Quantity = 100000 };
            db.SapSalesOrderLines.Add(cons); await db.SaveChangesAsync(); consLine = cons.Id;
        }
        await AddDeliveryAsync(s.CustomerId, s.OrderId, consLine, "CONSUMABLE-1", 100000);
        await using (var db = fx.NewDb())
        {
            var r = await Gen(db, s.OrderId, new QrOptions { FgItemCodePrefixes = ["FGX-"] });
            Assert.Equal(2, r.Generated);
            Assert.Contains(r.Blocked!, b => b.LineId == consLine && b.Code == QrBlockCodes.NotFinishedGood);
        }
        Assert.Empty(await PanelsOf(consLine));
    }

    [Fact]
    public async Task A_failure_rolls_the_line_back_is_recorded_and_a_retry_reuses_the_run()
    {
        if (!fx.Available) return;
        var s = await SeedAsync(5);
        await using (var db = fx.NewDb())
        {
            var ex = await Assert.ThrowsAsync<AppException>(() => Gen(db, s.OrderId, t: new FailingTokens(okCount: 3)));
            Assert.Equal(500, ex.StatusCode);
        }
        Assert.Empty(await PanelsOf(s.LineId));                      // all-or-nothing
        await using (var db = fx.NewDb())
        {
            Assert.Equal(0, await db.QrHeaders.CountAsync(h => h.SalesOrderLineId == s.LineId));
            var failed = await db.QrGenerationRuns.AsNoTracking().SingleAsync(r => r.SalesOrderLineId == s.LineId);
            Assert.Equal(QrRunStatus.Failed, failed.Status);
            Assert.Contains("simulated", failed.Error);
        }
        await using (var db = fx.NewDb()) Assert.Equal(5, (await Gen(db, s.OrderId)).Generated);   // retry works
        await using (var db = fx.NewDb())
        {
            var runs = await db.QrGenerationRuns.AsNoTracking().Where(r => r.SalesOrderLineId == s.LineId).ToListAsync();
            Assert.Single(runs);
            Assert.Equal(QrRunStatus.Completed, runs[0].Status);
        }
        Assert.Equal(Enumerable.Range(1, 5).Select(i => $"{s.Fg}-{i:D4}"), (await PanelsOf(s.LineId)).Select(p => p.PanelCode));   // numbers of the rolled-back attempt were not lost
    }

    // ---------- sales-order-less ----------

    private async Task<(int customerId, string fg)> SeedSoLessAsync()
    {
        var s = await SeedAsync(1);
        await using var db = fx.NewDb();
        db.SapItems.Add(new SapItem { ItemCode = s.Fg, ItemName = "Test panel" });
        await db.SaveChangesAsync();
        return (s.CustomerId, s.Fg);
    }

    private static SalesOrderLessQrService SoLess(AppDbContext db, QrOptions? o = null)
    {
        var opts = Options.Create(o ?? new QrOptions());
        return new SalesOrderLessQrService(db, new NoAudit(), new QrIdentifierService(db), new QrTokenService(opts), opts);
    }

    private static readonly QrActor Alice = new(1, ActorKind.User, "alice");

    private async Task<int> UserIdAsync()
    {
        await using var db = fx.NewDb();
        var u = new PortalUser { UserName = "u" + Guid.NewGuid().ToString("N")[..8], Email = Guid.NewGuid().ToString("N")[..8] + "@t.test", DisplayName = "Alice", PasswordHash = "x", UserType = PortalUserType.Internal };
        db.Users.Add(u); await db.SaveChangesAsync();
        return u.Id;
    }

    [Fact]
    public async Task Sales_order_less_needs_a_reason_and_is_stored_apart_from_sales_order_qr()
    {
        if (!fx.Available) return;
        var (cust, fg) = await SeedSoLessAsync();
        var actor = new QrActor(await UserIdAsync(), ActorKind.User, "alice");
        var rid = Guid.NewGuid().ToString("N");

        await using (var db = fx.NewDb())
        {
            await Assert.ThrowsAsync<FieldException>(() => SoLess(db).GenerateAsync(new(cust, fg, 3, "  ", rid), actor, default));
            await Assert.ThrowsAsync<FieldException>(() => SoLess(db).GenerateAsync(new(cust, fg, 0, "Share certificate", rid), actor, default));
            await Assert.ThrowsAsync<ForbiddenException>(() => SoLess(db).GenerateAsync(new(cust, fg, 3, "Share certificate", rid), QrActor.System(), default));
            await Assert.ThrowsAsync<FieldException>(() => SoLess(db).GenerateAsync(new(cust, "NO-SUCH-FG", 3, "Share certificate", rid), actor, default));
        }
        SalesOrderLessResult res;
        await using (var db = fx.NewDb()) res = await SoLess(db).GenerateAsync(new(cust, fg, 3, "Share test certificate", rid), actor, default);
        Assert.Equal(3, res.Generated);
        Assert.False(res.Replayed);

        await using var chk = fx.NewDb();
        var h = await chk.QrHeaders.AsNoTracking().SingleAsync(x => x.BatchCode == $"SOLESS-{res.RunId}");
        Assert.Equal(QrOrigin.SalesOrderLess, h.SourceType);
        Assert.Null(h.SalesOrderId); Assert.Null(h.SalesOrderLineId);
        Assert.Equal(fg, h.FgCode);
        var run = await chk.QrGenerationRuns.AsNoTracking().SingleAsync(x => x.Id == res.RunId);
        Assert.Equal(("Share test certificate", ApprovalBasis.NotRequired, QrRunTrigger.SalesOrderLess), (run.Reason, run.Basis, run.Trigger));
        var hist = await chk.QrPanelHistories.AsNoTracking().Where(x => x.GenerationRunId == res.RunId).ToListAsync();
        Assert.Equal(3, hist.Count);
        Assert.All(hist, x => Assert.Contains("Share test certificate", x.Note));
    }

    [Fact]
    public async Task Sales_order_less_replays_the_same_request_id_instead_of_creating_more()
    {
        if (!fx.Available) return;
        var (cust, fg) = await SeedSoLessAsync();
        var actor = new QrActor(await UserIdAsync(), ActorKind.User, "alice");
        var rid = Guid.NewGuid().ToString("N");
        SalesOrderLessResult a, b;
        await using (var db = fx.NewDb()) a = await SoLess(db).GenerateAsync(new(cust, fg, 3, "Share test certificate", rid), actor, default);
        await using (var db = fx.NewDb()) b = await SoLess(db).GenerateAsync(new(cust, fg, 3, "Share test certificate", rid), actor, default);
        Assert.True(b.Replayed);
        Assert.Equal((a.RunId, a.FirstQrCode, a.LastQrCode), (b.RunId, b.FirstQrCode, b.LastQrCode));
        await using (var db = fx.NewDb()) Assert.Equal(3, await db.QrPanels.CountAsync(p => p.GenerationRunId == a.RunId));
        await using (var db = fx.NewDb())
            await Assert.ThrowsAsync<ConflictException>(() => SoLess(db).GenerateAsync(new(cust, fg, 4, "Share test certificate", rid), actor, default));
    }

    // ---------- delivery-based generation ----------

    [Fact]
    public void Allocation_covers_each_delivery_line_and_lets_legacy_panels_cover_the_earliest()
    {
        var d = new[] { new QrGenerationService.DeliveryEntitlement(1, 10, 10), new QrGenerationService.DeliveryEntitlement(2, 20, 5), new QrGenerationService.DeliveryEntitlement(3, 15, 0) };
        Assert.Equal([(2, 15), (3, 15)], QrGenerationService.AllocatePending(d, 0));
        Assert.Equal([(2, 10), (3, 15)], QrGenerationService.AllocatePending(d, 5));      // 5 old panels cover part of the first open delivery
        Assert.Empty(QrGenerationService.AllocatePending([new(1, 4, 4)], 0));
    }

    [Fact]
    public async Task T1_only_the_delivered_quantity_gets_qr_codes_not_the_ordered_quantity()
    {
        if (!fx.Available) return;
        var s = await SeedAsync(100, delivered: 10);
        await using (var db = fx.NewDb()) Assert.Equal(10, (await Gen(db, s.OrderId)).Generated);
        Assert.Equal(10, (await PanelsOf(s.LineId)).Count);
        await using var chk = fx.NewDb();
        Assert.All(await PanelsOf(s.LineId), p => Assert.Equal(s.DeliveryLineId, p.DeliveryNoteLineId));
    }

    [Fact]
    public async Task T2_and_T8_each_partial_delivery_adds_only_its_own_panels_and_old_ones_stay()
    {
        if (!fx.Available) return;
        var s = await SeedAsync(100, delivered: 10);
        await using (var db = fx.NewDb()) Assert.Equal(10, (await Gen(db, s.OrderId)).Generated);
        var first = (await PanelsOf(s.LineId)).Select(p => (p.Id, p.QrCode, p.QrToken)).ToList();

        var d2 = await AddDeliveryAsync(s.CustomerId, s.OrderId, s.LineId, s.Fg, 20);
        await using (var db = fx.NewDb()) Assert.Equal(20, (await Gen(db, s.OrderId)).Generated);
        var d3 = await AddDeliveryAsync(s.CustomerId, s.OrderId, s.LineId, s.Fg, 15);
        await using (var db = fx.NewDb()) Assert.Equal(15, (await Gen(db, s.OrderId)).Generated);

        var all = await PanelsOf(s.LineId);
        Assert.Equal(45, all.Count);
        Assert.Equal(first, all.Take(10).Select(p => (p.Id, p.QrCode, p.QrToken)).ToList());   // earlier panels unchanged
        Assert.Equal(20, all.Count(p => p.DeliveryNoteLineId == d2.LineId));
        Assert.Equal(15, all.Count(p => p.DeliveryNoteLineId == d3.LineId));
        Assert.Equal(Enumerable.Range(1, 20), all.Where(p => p.DeliveryNoteLineId == d2.LineId).Select(p => p.DeliverySequence!.Value));
        Assert.Equal(45, all.Select(p => p.PanelCode).Distinct().Count());
        await using (var db = fx.NewDb()) await Assert.ThrowsAsync<ConflictException>(() => Gen(db, s.OrderId));   // nothing new delivered: nothing generated
    }

    [Fact]
    public async Task T3_nothing_delivered_means_zero_qr_codes()
    {
        if (!fx.Available) return;
        var s = await SeedAsync(30, delivered: 0);
        await using (var db = fx.NewDb()) await Assert.ThrowsAsync<ConflictException>(() => Gen(db, s.OrderId));
        Assert.Empty(await PanelsOf(s.LineId));
    }

    [Fact]
    public async Task T4_only_lines_with_a_valid_delivery_become_eligible()
    {
        if (!fx.Available) return;
        var a = await SeedAsync(100, delivered: 10);
        int l2, l3;
        await using (var db = fx.NewDb())
        {
            var x = new SapSalesOrderLine { SalesOrderId = a.OrderId, LineNum = 1, ItemCode = a.Fg + "-B", Quantity = 20 };
            var y = new SapSalesOrderLine { SalesOrderId = a.OrderId, LineNum = 2, ItemCode = a.Fg + "-C", Quantity = 30 };
            db.SapSalesOrderLines.AddRange(x, y); await db.SaveChangesAsync(); l2 = x.Id; l3 = y.Id;
        }
        await AddDeliveryAsync(a.CustomerId, a.OrderId, l2, a.Fg + "-B", 5);
        await using (var db = fx.NewDb()) Assert.Equal(15, (await Gen(db, a.OrderId)).Generated);
        Assert.Equal(10, (await PanelsOf(a.LineId)).Count);
        Assert.Equal(5, (await PanelsOf(l2)).Count);
        Assert.Empty(await PanelsOf(l3));                        // delivered 0
    }

    [Fact]
    public async Task T5_syncing_the_same_delivery_again_creates_no_duplicates_and_selected_undelivered_lines_do_nothing()
    {
        if (!fx.Available) return;
        var s = await SeedAsync(50, delivered: 8);
        await using (var db = fx.NewDb()) Assert.Equal(8, (await Gen(db, s.OrderId)).Generated);
        for (var i = 0; i < 3; i++) await using (var db = fx.NewDb()) await Assert.ThrowsAsync<ConflictException>(() => Gen(db, s.OrderId));
        Assert.Equal(8, (await PanelsOf(s.LineId)).Count);
    }

    [Fact]
    public async Task T6_a_cancelled_delivery_invalidates_its_panels_keeps_history_and_blocks_regeneration()
    {
        if (!fx.Available) return;
        var s = await SeedAsync(20, delivered: 0);
        var d1 = await AddDeliveryAsync(s.CustomerId, s.OrderId, s.LineId, s.Fg, 4);
        var d2 = await AddDeliveryAsync(s.CustomerId, s.OrderId, s.LineId, s.Fg, 6);
        await using (var db = fx.NewDb()) Assert.Equal(10, (await Gen(db, s.OrderId)).Generated);

        // one panel of the cancelled delivery already has its sticker printed
        await using (var db = fx.NewDb())
        {
            var one = await db.QrPanels.FirstAsync(p => p.DeliveryNoteLineId == d1.LineId);
            one.Status = PanelStatus.Printed; await db.SaveChangesAsync();
        }
        await SetCancelledAsync(d1.DeliveryId, true);
        QrDeliveryProcessingResult r;
        await using (var db = fx.NewDb()) r = await new QrDeliveryProcessor(db, new QrAutoGeneration(Service(db), NullLogger<QrAutoGeneration>.Instance), NullLogger<QrDeliveryProcessor>.Instance).ProcessAsync(default);
        Assert.Equal(4, r.PanelsInvalidated);

        await using var chk = fx.NewDb();
        var cancelled = await chk.QrPanels.AsNoTracking().Where(p => p.DeliveryNoteLineId == d1.LineId).ToListAsync();
        Assert.Equal(4, cancelled.Count);                         // rows are kept
        Assert.All(cancelled, p => { Assert.Equal(PanelStatus.Voided, p.Status); Assert.NotNull(p.InvalidatedAtUtc); Assert.Contains("cancelled in SAP", p.InvalidatedReason); });
        Assert.Contains(cancelled, p => p.InvalidatedReason!.Contains("recalled"));
        var ids = cancelled.Select(p => p.Id).ToList();
        Assert.Equal(4, await chk.QrPanelHistories.CountAsync(h => ids.Contains(h.QrPanelId) && h.Event == QrHistoryEvent.Voided));
        Assert.Equal(4, await chk.QrPanelHistories.CountAsync(h => ids.Contains(h.QrPanelId) && h.Event == QrHistoryEvent.Generated));   // audit trail intact
        Assert.All(await chk.QrPanels.AsNoTracking().Where(p => p.DeliveryNoteLineId == d2.LineId).ToListAsync(), p => Assert.Equal(PanelStatus.Generated, p.Status));
        await using (var db = fx.NewDb()) await Assert.ThrowsAsync<ConflictException>(() => Gen(db, s.OrderId));   // the cancelled delivery is not re-generated
        await using (var db = fx.NewDb()) Assert.Equal(0, (await new QrDeliveryProcessor(db, new QrAutoGeneration(Service(db), NullLogger<QrAutoGeneration>.Instance), NullLogger<QrDeliveryProcessor>.Instance).ProcessAsync(default)).PanelsInvalidated);
    }

    [Fact]
    public async Task A_cancelled_delivery_never_generates()
    {
        if (!fx.Available) return;
        var s = await SeedAsync(10, delivered: 0);
        await AddDeliveryAsync(s.CustomerId, s.OrderId, s.LineId, s.Fg, 10, cancelled: true);
        await using (var db = fx.NewDb()) await Assert.ThrowsAsync<ConflictException>(() => Gen(db, s.OrderId));
        Assert.Empty(await PanelsOf(s.LineId));
    }

    [Fact]
    public async Task T7_no_as_built_lock_means_delivered_panels_wait_then_generate_when_the_lock_appears()
    {
        if (!fx.Available) return;
        var s = await SeedAsync(10, delivered: 6, lockStatus: AsBuiltStatus.Open);
        await using (var db = fx.NewDb()) await Assert.ThrowsAsync<ConflictException>(() => Gen(db, s.OrderId));
        Assert.Empty(await PanelsOf(s.LineId));
        await using (var db = fx.NewDb())
        {
            var l = await db.AsBuiltLocks.FirstAsync(x => x.SalesOrderId == s.OrderId);
            l.Status = AsBuiltStatus.Locked; await db.SaveChangesAsync();
        }
        await using (var db = fx.NewDb()) Assert.Equal(6, (await Auto(db).OnAsBuiltLockedAsync(s.OrderId, QrActor.System("lock"), default)).Generated);
    }

    [Fact]
    public async Task The_delivery_processor_generates_for_new_deliveries_by_itself_and_is_safe_to_repeat()
    {
        if (!fx.Available) return;
        var s = await SeedAsync(40, delivered: 7);
        var none = await SeedAsync(40, delivered: 0);
        QrDeliveryProcessor Proc(AppDbContext db) => new(db, new QrAutoGeneration(Service(db), NullLogger<QrAutoGeneration>.Instance), NullLogger<QrDeliveryProcessor>.Instance);
        await using (var db = fx.NewDb()) Assert.True((await Proc(db).ProcessAsync(default)).Generated >= 7);
        Assert.Equal(7, (await PanelsOf(s.LineId)).Count);
        Assert.Empty(await PanelsOf(none.LineId));                // sales order alone never triggers QR
        await using (var db = fx.NewDb()) Assert.Equal(0, (await Proc(db).ProcessAsync(default)).Generated);
        await AddDeliveryAsync(s.CustomerId, s.OrderId, s.LineId, s.Fg, 3);
        await using (var db = fx.NewDb()) Assert.Equal(3, (await Proc(db).ProcessAsync(default)).Generated);
        Assert.Equal(10, (await PanelsOf(s.LineId)).Count);
    }

    [Fact]
    public async Task Panels_made_before_delivery_based_generation_are_not_duplicated()
    {
        if (!fx.Available) return;
        var s = await SeedAsync(10, delivered: 0);
        // a legacy panel: generated under the old rule, no delivery link
        await using (var db = fx.NewDb())
        {
            var h = new QrHeader { PrimaryCustomerId = s.CustomerId, SourceType = QrOrigin.SalesOrder, SalesOrderId = s.OrderId, SalesOrderLineId = s.LineId, FgCode = s.Fg, BatchCode = "LEGACY-" + Guid.NewGuid().ToString("N")[..8], PanelCount = 3, Status = QrBatchStatus.Generated };
            db.QrHeaders.Add(h); await db.SaveChangesAsync();
            for (var i = 1; i <= 3; i++)
                db.QrPanels.Add(new QrPanel { QrHeaderId = h.Id, PrimaryCustomerId = s.CustomerId, SequenceNo = i, QrCode = "QRL" + Guid.NewGuid().ToString("N")[..7], QrToken = Guid.NewGuid().ToString("N"), PanelCode = $"{s.Fg}-L{i}" });
            await db.SaveChangesAsync();
        }
        await AddDeliveryAsync(s.CustomerId, s.OrderId, s.LineId, s.Fg, 5);
        await using (var db = fx.NewDb()) Assert.Equal(2, (await Gen(db, s.OrderId)).Generated);   // 5 delivered, 3 already have panels
        Assert.Equal(5, (await PanelsOf(s.LineId)).Count);
    }

    [Fact]
    public async Task With_the_as_built_requirement_off_delivered_quantity_generates_without_lock_or_approval()
    {
        if (!fx.Available) return;
        var s = await SeedAsync(100, delivered: 12, lockStatus: null);          // no as-built record at all
        await using (var db = fx.NewDb()) await Assert.ThrowsAsync<ConflictException>(() => Gen(db, s.OrderId));   // required (default): blocked
        await using (var db = fx.NewDb()) Assert.Equal(12, (await Gen(db, s.OrderId, new QrOptions { RequireAsBuiltLock = false })).Generated);
        await using var chk = fx.NewDb();
        Assert.Equal(ApprovalBasis.NotRequired, (await chk.QrGenerationRuns.AsNoTracking().SingleAsync(r => r.SalesOrderLineId == s.LineId && r.Status == QrRunStatus.Completed)).Basis);
        await using (var db = fx.NewDb()) await Assert.ThrowsAsync<ConflictException>(() => Gen(db, s.OrderId, new QrOptions { RequireAsBuiltLock = false }));   // still nothing more than delivered
    }

    [Fact]
    public void Decide_skips_the_as_built_check_only_when_it_is_switched_off()
    {
        var gate = new QrOrderGate(1, false, true, null, null, new Dictionary<string, int>());
        Assert.False(QrEligibilityService.Decide(gate, "FG", true).Allowed);
        var off = QrEligibilityService.Decide(gate, "FG", true, requireAsBuiltLock: false);
        Assert.True(off.Allowed); Assert.Equal(ApprovalBasis.NotRequired, off.Basis);
        Assert.Equal(QrBlockCodes.NotFinishedGood, QrEligibilityService.Decide(gate, "FG", false, requireAsBuiltLock: false).Code);   // other rules still apply
        Assert.Equal(QrBlockCodes.OrderCancelled, QrEligibilityService.Decide(gate with { Cancelled = true }, "FG", true, requireAsBuiltLock: false).Code);
    }

    [Fact]
    public async Task Automatic_runs_generate_in_chunks_when_more_than_the_limit_is_waiting()
    {
        if (!fx.Available) return;
        var s = await SeedAsync(30, delivered: 0);
        await AddDeliveryAsync(s.CustomerId, s.OrderId, s.LineId, s.Fg, 12);
        await AddDeliveryAsync(s.CustomerId, s.OrderId, s.LineId, s.Fg, 13);
        var small = new QrOptions { MaxPanelsPerRun = 20 };
        await using (var db = fx.NewDb()) Assert.Equal(20, (await Service(db, small).GenerateAsync(new QrGenerationRequest(s.OrderId, null, QrRunTrigger.DeliveryDetected), QrActor.System("t"), default)).Generated);
        await using (var db = fx.NewDb()) Assert.Equal(5, (await Service(db, small).GenerateAsync(new QrGenerationRequest(s.OrderId, null, QrRunTrigger.DeliveryDetected), QrActor.System("t"), default)).Generated);
        Assert.Equal(25, (await PanelsOf(s.LineId)).Count);
        await using (var db = fx.NewDb()) await Assert.ThrowsAsync<ConflictException>(() => Service(db, small).GenerateAsync(new QrGenerationRequest(s.OrderId, null, QrRunTrigger.DeliveryDetected), QrActor.System("t"), default));
        // a person asking for more than the limit at once is still told to select fewer lines
        var big = await SeedAsync(30);
        await using (var db = fx.NewDb()) await Assert.ThrowsAsync<AppException>(() => Gen(db, big.OrderId, small));
    }

    // ---------- Phase 4: automatic triggers and visibility ----------

    private sealed class ScopedUser(int? primaryCustomerId) : ICurrentUser
    {
        public bool IsAuthenticated => true; public int? UserId => null; public string? UserName => "scoped";
        public PortalUserType? UserType => primaryCustomerId is null ? PortalUserType.Internal : PortalUserType.PrimaryCustomer;
        public int? PrimaryCustomerId => primaryCustomerId; public int? SecondaryCustomerId => null;
        public bool IsInternal => primaryCustomerId is null; public bool IsAdministrator => primaryCustomerId is null; public bool IsAuditor => false;
        public bool IsPrimaryCustomer => primaryCustomerId is not null; public bool IsSecondaryCustomer => false;
        public string? IpAddress => null; public string? CorrelationId => null;
        public void EnsureCanAccessCustomer(int primaryCustomerId) { }
    }

    private static QrAutoGeneration Auto(AppDbContext db) => new(Service(db), NullLogger<QrAutoGeneration>.Instance);

    [Fact]
    public async Task Auto_generation_on_lock_generates_and_reports_and_never_throws_when_not_eligible()
    {
        if (!fx.Available) return;
        var ok = await SeedAsync(3);
        await using (var db = fx.NewDb())
        {
            var r = await Auto(db).OnAsBuiltLockedAsync(ok.OrderId, QrActor.System("lock"), default);
            Assert.Equal((3, false), (r.Generated, r.Failed));
        }
        await using (var db = fx.NewDb())
        {
            var again = await Auto(db).OnAsBuiltLockedAsync(ok.OrderId, QrActor.System("lock"), default);   // nothing left to do: a message, not an error
            Assert.Equal((0, false), (again.Generated, again.Failed));
        }
        var blocked = await SeedAsync(2, lockStatus: AsBuiltStatus.Open);
        await using (var db = fx.NewDb())
        {
            var r = await Auto(db).OnAsBuiltLockedAsync(blocked.OrderId, QrActor.System("lock"), default);
            Assert.Equal((0, false), (r.Generated, r.Failed));
            Assert.Empty(await PanelsOf(blocked.LineId));
        }
        await using (var db = fx.NewDb())
        {
            var missing = await Auto(db).OnAsBuiltLockedAsync(int.MaxValue, QrActor.System("lock"), default);
            Assert.Equal(0, missing.Generated);
        }
    }

    [Fact]
    public async Task Auto_generation_on_special_approval_generates_only_that_fg()
    {
        if (!fx.Available) return;
        var s = await SeedAsync(2, lockStatus: AsBuiltStatus.Open);
        await using (var db = fx.NewDb())
        {
            db.SpecialApprovals.Add(new SpecialApproval { PrimaryCustomerId = s.CustomerId, SalesOrderId = s.OrderId, FgCode = s.Fg, Reason = "Customer needs the panels early", ApprovedByName = "A Manager" });
            await db.SaveChangesAsync();
        }
        await using (var db = fx.NewDb())
        {
            var r = await Auto(db).OnSpecialApprovalAsync(s.OrderId, s.Fg, QrActor.System("approval"), default);
            Assert.Equal((2, false), (r.Generated, r.Failed));
        }
        Assert.Equal(2, (await PanelsOf(s.LineId)).Count);
    }

    [Fact]
    public async Task Sales_order_less_panels_are_visible_to_staff_and_their_own_customer_only()
    {
        if (!fx.Available) return;
        var (cust, fg) = await SeedSoLessAsync();
        var other = await SeedAsync(1);
        var actor = new QrActor(await UserIdAsync(), ActorKind.User, "alice");
        SalesOrderLessResult res;
        await using (var db = fx.NewDb()) res = await SoLess(db).GenerateAsync(new(cust, fg, 2, "Share test certificate", Guid.NewGuid().ToString("N")), actor, default);

        await using var q = fx.NewDb();
        Assert.Equal(2, await new DataScope(q, new ScopedUser(null)).Panels().CountAsync(p => p.GenerationRunId == res.RunId));
        Assert.Equal(2, await new DataScope(q, new ScopedUser(cust)).Panels().CountAsync(p => p.GenerationRunId == res.RunId));
        Assert.Equal(0, await new DataScope(q, new ScopedUser(other.CustomerId)).Panels().CountAsync(p => p.GenerationRunId == res.RunId));
    }

    private static QrGenerationService ServiceFor(AppDbContext db, ICurrentUser who)
    {
        var opts = Options.Create(new QrOptions());
        return new QrGenerationService(db, who, new NoAudit(), new QrEligibilityService(db, opts), new QrIdentifierService(db), new QrTokenService(opts), opts, NullLogger<QrGenerationService>.Instance);
    }

    [Fact]
    public async Task A_primary_customer_generates_for_its_own_orders_only()
    {
        if (!fx.Available) return;
        var mine = await SeedAsync(3);
        var theirs = await SeedAsync(2);
        await using (var db = fx.NewDb())
            await Assert.ThrowsAsync<NotFoundException>(() => ServiceFor(db, new ScopedUser(mine.CustomerId)).GenerateForOrderAsync(theirs.OrderId, null, default));
        await using (var db = fx.NewDb())
            Assert.Equal(3, (await ServiceFor(db, new ScopedUser(mine.CustomerId)).GenerateForOrderAsync(mine.OrderId, null, default)).Generated);
        await using var chk = fx.NewDb();
        Assert.Equal(1, await chk.QrGenerationRuns.CountAsync(r => r.SalesOrderLineId == mine.LineId && r.Trigger == QrRunTrigger.CustomerRequest && r.Status == QrRunStatus.Completed));
        Assert.Empty(await PanelsOf(theirs.LineId));
    }

    [Fact]
    public async Task A_primary_customer_cannot_bypass_the_as_built_gate()
    {
        if (!fx.Available) return;
        var s = await SeedAsync(2, lockStatus: AsBuiltStatus.Open);
        await using var db = fx.NewDb();
        await Assert.ThrowsAsync<ConflictException>(() => ServiceFor(db, new ScopedUser(s.CustomerId)).GenerateForOrderAsync(s.OrderId, null, default));
        Assert.Empty(await PanelsOf(s.LineId));
    }

    // ---------- lifecycle ----------

    [Fact]
    public async Task Lifecycle_moves_forward_only_idempotently_with_history()
    {
        if (!fx.Available) return;
        var s = await SeedAsync(2);
        await using (var db = fx.NewDb()) await Gen(db, s.OrderId);
        var ids = (await PanelsOf(s.LineId)).Select(p => p.Id).ToList();
        var actor = QrActor.System("test");

        await using (var db = fx.NewDb())
        {
            var life = new QrLifecycleService(db);
            await Assert.ThrowsAsync<ConflictException>(() => life.TransitionAsync(ids, PanelStatus.Dispatched, actor, null, default));   // cannot skip printing
            var printed = await life.TransitionAsync(ids, PanelStatus.Printed, actor, new QrTransitionContext(Note: "batch 1"), default);
            Assert.All(printed, r => Assert.True(r.Changed));
            var again = await life.TransitionAsync(ids, PanelStatus.Printed, actor, null, default);      // repeat = no-op
            Assert.All(again, r => Assert.False(r.Changed));
            await life.TransitionAsync([ids[0]], PanelStatus.Printed, actor, new QrTransitionContext(IsReprint: true), default);
            await life.TransitionAsync(ids, PanelStatus.Dispatched, actor, null, default);
            await Assert.ThrowsAsync<ConflictException>(() => life.TransitionAsync(ids, PanelStatus.Printed, actor, null, default));        // no going back
        }
        await using var chk = fx.NewDb();
        Assert.All(await chk.QrPanels.AsNoTracking().Where(p => ids.Contains(p.Id)).ToListAsync(), p => Assert.Equal(PanelStatus.Dispatched, p.Status));
        var events = await chk.QrPanelHistories.AsNoTracking().Where(h => h.QrPanelId == ids[0]).OrderBy(h => h.Id).Select(h => h.Event).ToListAsync();
        Assert.Equal([QrHistoryEvent.Generated, QrHistoryEvent.Printed, QrHistoryEvent.Reprinted, QrHistoryEvent.Dispatched], events);
    }

    [Fact]
    public async Task A_lifecycle_batch_is_all_or_nothing()
    {
        if (!fx.Available) return;
        var s = await SeedAsync(2);
        await using (var db = fx.NewDb()) await Gen(db, s.OrderId);
        var ids = (await PanelsOf(s.LineId)).Select(p => p.Id).ToList();
        await using (var db = fx.NewDb()) await new QrLifecycleService(db).TransitionAsync([ids[0]], PanelStatus.Printed, QrActor.System(), null, default);
        await using (var db = fx.NewDb())   // panel 1 is Printed, panel 2 is Generated: Dispatched is impossible for panel 2, so neither moves
            await Assert.ThrowsAsync<ConflictException>(() => new QrLifecycleService(db).TransitionAsync(ids, PanelStatus.Dispatched, QrActor.System(), null, default));
        Assert.Equal([PanelStatus.Printed, PanelStatus.Generated], (await PanelsOf(s.LineId)).Select(p => p.Status));
    }
}
