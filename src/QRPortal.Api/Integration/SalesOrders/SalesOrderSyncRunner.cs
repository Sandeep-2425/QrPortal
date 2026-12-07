using Microsoft.Extensions.Options;
using QRPortal.Api.Configuration;
using QRPortal.Api.Exceptions;
using QRPortal.Api.Models.Enums;

namespace QRPortal.Api.Integration.SalesOrders;

/// <summary>Used when SalesOrderSource:Provider is None: reports "not configured" and has no data.</summary>
public sealed class NotConfiguredSalesOrderSource : ISalesOrderSource
{
    public string Description => "Not configured";
    public Task<SourceCheck> CheckAsync(CancellationToken ct) =>
        Task.FromResult(new SourceCheck(false, "No Sales Order source is configured (SalesOrderSource:Provider is None)."));
    private static IAsyncEnumerable<SourceRow<T>> None<T>() where T : class =>
        throw new SalesOrderSourceException("No Sales Order source is configured.");
    public IAsyncEnumerable<SourceRow<SourceCustomer>> ReadCustomersAsync(DateTime? changedSince, CancellationToken ct) => None<SourceCustomer>();
    public IAsyncEnumerable<SourceRow<SourceItemGroup>> ReadItemGroupsAsync(CancellationToken ct) => None<SourceItemGroup>();
    public IAsyncEnumerable<SourceRow<SourceItem>> ReadItemsAsync(DateTime? changedSince, CancellationToken ct) => None<SourceItem>();
    public IAsyncEnumerable<SourceRow<SourceSalesOrder>> ReadSalesOrdersAsync(DateTime? changedSince, CancellationToken ct) => None<SourceSalesOrder>();
    public IAsyncEnumerable<SourceRow<SourceDeliveryNote>> ReadDeliveryNotesAsync(DateTime? changedSince, CancellationToken ct) => None<SourceDeliveryNote>();
}

/// <summary>
/// Starts imports in the background (an import of the full history takes minutes, longer than a web request should wait)
/// and runs the optional schedule. One import at a time; the importer enforces the same across instances.
/// </summary>
public sealed class SalesOrderSyncRunner(IServiceScopeFactory scopes, IHostApplicationLifetime lifetime, ILogger<SalesOrderSyncRunner> log)
{
    private readonly object _lock = new();
    private Task? _current;

    public bool IsRunning { get { lock (_lock) return _current is { IsCompleted: false }; } }

    /// <summary>Starts an import and returns at once. False if one is already running in this process.</summary>
    public bool TryStart(SyncMode mode, string triggeredBy)
    {
        lock (_lock)
        {
            if (_current is { IsCompleted: false }) return false;
            _current = Task.Run(() => RunAsync(mode, triggeredBy, lifetime.ApplicationStopping));
            return true;
        }
    }

    /// <summary>Runs an import to completion. Never throws: failures are recorded in log.SapSyncRun and the app log.</summary>
    public async Task RunAsync(SyncMode mode, string triggeredBy, CancellationToken ct)
    {
        try
        {
            using var scope = scopes.CreateScope();
            await scope.ServiceProvider.GetRequiredService<ISalesOrderImporter>().RunAsync(mode, triggeredBy, ct);
            // new deliveries have arrived: generate QR codes for the delivered quantity (a failure here never fails the import)
            try { await scope.ServiceProvider.GetRequiredService<QRPortal.Api.Services.Qr.IQrDeliveryProcessor>().ProcessAsync(ct); }
            catch (Exception ex) when (ex is not OperationCanceledException) { log.LogError(ex, "Delivery QR processing failed after the import"); }
        }
        catch (ConflictException ex) { log.LogInformation("Sales order import skipped: {Message}", ex.Message); }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch (Exception ex) { log.LogError(ex, "Sales order import failed to start"); }
    }
}

/// <summary>Optional automatic import: once at startup (RunOnStartup) and every ScheduleMinutes. Off unless configured.</summary>
public sealed class SalesOrderSyncScheduler(SalesOrderSyncRunner runner, IOptions<SalesOrderSourceOptions> options, ILogger<SalesOrderSyncScheduler> log)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var o = options.Value;
        if (o.Provider == SalesOrderSourceProvider.None || (o.ScheduleInterval is null && !o.RunOnStartup)) return;
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);         // let the app finish starting
            if (o.RunOnStartup) await runner.RunAsync(SyncMode.Incremental, "schedule (startup)", stoppingToken);
            if (o.ScheduleInterval is not { } every) return;
            log.LogInformation("Sales order import scheduled every {Interval}", every);
            using var timer = new PeriodicTimer(every);
            while (await timer.WaitForNextTickAsync(stoppingToken))
                if (!runner.IsRunning) await runner.RunAsync(SyncMode.Incremental, "schedule", stoppingToken);
        }
        catch (OperationCanceledException) { }
    }
}
