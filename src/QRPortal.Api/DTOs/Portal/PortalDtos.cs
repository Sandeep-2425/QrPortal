namespace QRPortal.Api.DTOs.Portal;

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

/// <summary>One dashboard tile. Value is null when the figure cannot be produced yet (Note says why).</summary>
public sealed record StatDto(string Key, string Label, long? Value, string? Note = null, string Tone = "");

public sealed record DashboardDto(string Portal, IReadOnlyList<StatDto> Stats);

public sealed record SalesOrderRow(int Id, int DocNum, DateOnly DocDate, string CustomerName, string? Project, string? CustomerPo,
    string Status, decimal OrderedQty, int QrGenerated, string AsBuiltStatus, string? ShipTo = null, string? SecondaryCustomer = null,
    string? CustomerCode = null, string? SalesPerson = null, string? Currency = null, decimal? DocTotal = null,
    // Line-level values summarised for the list (amounts in the document currency; null when prices are not visible):
    int LineCount = 0, DateOnly? DeliveryFrom = null, DateOnly? DeliveryTo = null, int DeliveryDates = 0,
    decimal? LineTotal = null, decimal? VatSum = null, IReadOnlyList<string>? Hsn = null, int HsnLines = 0);

/// <summary>
/// One order line. Amounts are in the document currency (UnitPrice in PriceCurrency, which SAP allows to differ per line);
/// they are null for callers that may not see prices (secondary customers).
/// </summary>
public sealed record SalesOrderLineDto(int Id, int LineNum, string ItemCode, string? Description, decimal Quantity, int QrGenerated,
    string? Uom = null, decimal? UnitPrice = null, string? PriceCurrency = null, decimal? LineTotal = null, DateOnly? DeliveryDate = null,
    string? Hsn = null, string? TaxCode = null, decimal? VatPercent = null, decimal? VatSum = null, string? WarehouseCode = null,
    string? WarehouseName = null, int Panels = 0,
    decimal Delivered = 0, decimal Open = 0, IReadOnlyList<int>? DeliveryNos = null, string DeliveryStatus = "Awaiting Delivery",
    string QrStatus = "Awaiting Delivery", int QrInvalidated = 0);

/// <summary>QR state of one order for the order drawer: panels = delivered quantity of all lines (1 unit = 1 panel); undelivered quantity never counts.</summary>
public sealed record SalesOrderQrInfo(int Panels, int Generated, bool CanGenerate, string? BlockedReason, int MaxPerRequest);

/// <summary>Order totals in the document currency: Total = LinesTotal − Discount + Freight + Vat + Rounding (as in SAP).</summary>
public sealed record SalesOrderTotals(string? Currency, decimal LinesTotal, decimal? Discount, decimal? Freight, decimal? Vat,
    decimal? Rounding, decimal? Total);

public sealed record DispatchRow(int Id, string AdviceNo, DateOnly DispatchDate, int SalesOrderId, int SalesOrderNo, string CustomerName,
    string Status, decimal Quantity, int? DeliveryNo, string? VehicleNo);

public sealed record DeliveryRow(int Id, int DocNum, DateOnly DocDate, string CustomerName, string? Project, string Status, decimal Quantity);

public sealed record ProductRow(string ItemCode, string? ProductName, int SalesOrderId, int SalesOrderNo, string CustomerName,
    decimal OrderedQty, decimal DispatchedQty, int QrGenerated, int QrPending);

/// <summary>SalesOrderNo is null and Origin is "SalesOrderLess" for sales-order-less QR codes.</summary>
public sealed record QrRow(long Id, string QrCode, string? PanelCode, string FgCode, string? ProductName, string CustomerName,
    int? SalesOrderNo, string? DispatchAdviceNo, string Status, DateTime GeneratedAtUtc, string AsBuiltStatus, string Origin = "SalesOrder");

public sealed record DocumentVersionDto(int VersionNo, string FileName, long SizeBytes, DateTime UploadedAtUtc, string? UploadedBy, string? ChangeNote, bool IsCurrent);

public sealed record DocumentDto(int Id, string Title, string Status, DateTime UploadedAtUtc, string? UploadedBy, bool VisibleToCustomer,
    IReadOnlyList<DocumentVersionDto> Versions);

public sealed record FolderDto(int TypeId, string Name, string Status, IReadOnlyList<DocumentDto> Documents);

public sealed record QrPermissions(bool CanUpload, bool CanDownloadQr, bool CanManage, bool ReadOnly);

public sealed record QrDetailDto(long Id, string QrCode, string? PanelCode, string FgCode, string? ProductName, string? ProductType,
    string CustomerName, int? SalesOrderNo, string? DispatchAdviceNo, string? Project, string PanelInfo, DateTime GeneratedAtUtc,
    string Status, string AsBuiltStatus, IReadOnlyList<FolderDto> Folders, QrPermissions Permissions, string Origin = "SalesOrder",
    DateOnly? DeliveryDate = null, int? DeliveryNo = null, decimal? UnitPrice = null, string? Currency = null);

public sealed record DocumentStatusRow(long QrId, string QrCode, string FgCode, string CustomerName, int SalesOrderNo,
    int Uploaded, int Remaining, IReadOnlyDictionary<string, string> Folders);

public sealed record CustomerRow(int Id, string Name, bool PortalEnabled, int Secondary, int SalesOrders, int QrCodes);

public sealed record SecondaryRow(int Id, int PrimaryCustomerId, string PrimaryName, string Name, string? ContactName, string? Email, string? Phone,
    bool IsActive, bool CanDownloadQr, int MappedOrders, string? LoginUserName, DateTime? LastLoginUtc, int ShipTos = 0);

public sealed record SecondaryCreateRequest(string Name, string? ContactName, string? Email, string? Phone, bool CanDownloadQr,
    string UserName, string Password, int? PrimaryCustomerId);

public sealed record SecondaryUpdateRequest(string Name, string? ContactName, string? Email, string? Phone, bool CanDownloadQr);

public sealed record ResetPasswordRequest(string NewPassword);

public sealed record OrderMappingDto(int[] SalesOrderIds);

public sealed record MappableOrder(int Id, int DocNum, string? Project, bool Mapped);

/// <summary>One audit entry. Message is the plain-English text the pages show (AuditMessages); Details keeps the stored JSON.</summary>
public sealed record AuditRow(long Id, DateTime OccurredAtUtc, string? UserName, string Action, string Entity, string? EntityId, string? Details, string? Ip,
    string? Message = null);

public sealed record ScanRow(long Id, DateTime ScannedAtUtc, string? QrCode, string Result, string? Ip);

public sealed record DownloadRow(long Id, DateTime AccessedAtUtc, string Document, string? QrCode, string Action, string Result, string? UserName);

public sealed record PublicQrDto(string QrCode, string? PanelCode, string CustomerName, string? ProductName, string? ProductType, string FgCode,
    int? SalesOrderNo, string? DispatchAdviceNo, string? Project, int PanelQuantity, string PanelInfo,
    DateOnly? DeliveryDate = null, int? DeliveryNo = null, decimal? UnitPrice = null, string? Currency = null);

/// <summary>A SAP ship-to on a primary customer's orders (ORDR.ShipToCode) and the secondary customer it is linked to, if any.</summary>
public sealed record ShipToOption(string ShipToCode, int Orders, DateOnly LastOrderDate, int? SecondaryCustomerId, string? SecondaryCustomerName);

public sealed record ShipToMappingDto(List<string>? ShipToCodes);
