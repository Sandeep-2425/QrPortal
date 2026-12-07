namespace QRPortal.Api.Integration.SalesOrders;

// The contract between a sales-order data source and the importer. Records are already mapped to QRPortal's
// mirror semantics (statuses as "bost_Open"/"bost_Close", IsActive, DateOnly dates), so the importer, the
// portals and the frontend never see source table or column names. A new source (the production SAP B1
// database, or the Service Layer) is one more implementation of this interface.

public sealed record SourceCustomer(string CardCode, string CardName, string? CardType, string? EmailAddress, string? Phone1,
    bool IsActive, DateTime? UpdatedAt);

public sealed record SourceItemGroup(int GroupNumber, string GroupName);

public sealed record SourceItem(string ItemCode, string ItemName, int? ItemsGroupCode, string? InventoryUom, bool IsActive,
    DateTime? UpdatedAt);

public sealed record SourceSalesOrder(int DocEntry, int DocNum, int? Series, DateOnly DocDate, DateOnly? DocDueDate,
    string CardCode, string CardName, string? NumAtCard, string? Project, string? ShipToCode, string? DocCurrency, decimal DocTotal,
    string DocumentStatus, bool IsCancelled, string? Comments, DateTime? UpdatedAt, int? SalesPersonCode, string? SalesPersonName,
    SourceOrderAmounts Amounts, IReadOnlyList<SourceSalesOrderLine> Lines);

/// <summary>
/// Order amounts as SAP stores them: the plain columns in the company's local currency, the FC columns in the document
/// currency (0 when the document is in the local currency). DocTotal = Σ line totals − Discount + Vat + Freight + Rounding.
/// </summary>
public sealed record SourceOrderAmounts(decimal? DocRate, decimal? DocTotalFC, decimal? VatSum, decimal? VatSumFC,
    decimal? DiscountSum, decimal? DiscountSumFC, decimal? FreightTotal, decimal? FreightTotalFC, decimal? RoundingDiff, decimal? RoundingDiffFC);

/// <summary>UnitPrice is in PriceCurrency (normally the document currency); LineTotal / VatSum in local currency, *FC in the document currency.</summary>
public sealed record SourceSalesOrderLine(int LineNum, string ItemCode, string? ItemDescription, decimal Quantity,
    decimal? UnitPrice, decimal? LineTotal, string? WarehouseCode, string? UomCode, string? LineStatus, DateOnly? ShipDate,
    SourceLineDetails Details);

public sealed record SourceLineDetails(int? VisualOrder, string? PriceCurrency, decimal? LineTotalFC, string? TaxCode, decimal? VatPercent,
    decimal? VatSum, decimal? VatSumFC, int? HsnEntry, string? HsnCode, string? WarehouseName);

public sealed record SourceDeliveryNote(int DocEntry, int DocNum, int? Series, DateOnly DocDate, string CardCode,
    string CardName, string? NumAtCard, string? Project, string DocumentStatus, bool IsCancelled, string? Comments,
    DateTime? UpdatedAt, IReadOnlyList<SourceDeliveryNoteLine> Lines);

public sealed record SourceDeliveryNoteLine(int LineNum, string ItemCode, string? ItemDescription, decimal Quantity,
    string? WarehouseCode, int? BaseType, int? BaseEntry, int? BaseLine);

/// <summary>A source row that could not be mapped (missing or invalid required data). The importer logs it and moves on.</summary>
public sealed record SourceRejected(string Key, string Reason);

/// <summary>One read result: either a mapped record or a rejection.</summary>
public readonly record struct SourceRow<T>(T? Value, SourceRejected? Rejected) where T : class
{
    public static SourceRow<T> Ok(T value) => new(value, null);
    public static SourceRow<T> Fail(string key, string reason) => new(null, new SourceRejected(key, reason));
}

public sealed record SourceCheck(bool Reachable, string Message);

/// <summary>Read-only access to sales-order data. Implementations must never write to the source.</summary>
public interface ISalesOrderSource
{
    /// <summary>Short, non-secret description of the source for the admin UI (never a server name or credential).</summary>
    string Description { get; }

    /// <summary>Opens a connection and runs a trivial read. Never throws for connectivity problems.</summary>
    Task<SourceCheck> CheckAsync(CancellationToken ct);

    /// <param name="changedSince">Only rows changed on or after this date; null = everything.</param>
    IAsyncEnumerable<SourceRow<SourceCustomer>> ReadCustomersAsync(DateTime? changedSince, CancellationToken ct);
    IAsyncEnumerable<SourceRow<SourceItemGroup>> ReadItemGroupsAsync(CancellationToken ct);
    IAsyncEnumerable<SourceRow<SourceItem>> ReadItemsAsync(DateTime? changedSince, CancellationToken ct);
    IAsyncEnumerable<SourceRow<SourceSalesOrder>> ReadSalesOrdersAsync(DateTime? changedSince, CancellationToken ct);
    IAsyncEnumerable<SourceRow<SourceDeliveryNote>> ReadDeliveryNotesAsync(DateTime? changedSince, CancellationToken ct);
}

/// <summary>The source cannot be used: not configured, unreachable, or the expected tables/columns are missing.</summary>
public sealed class SalesOrderSourceException(string message, Exception? inner = null) : Exception(message, inner);
