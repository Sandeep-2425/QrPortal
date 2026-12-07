namespace QRPortal.Api.Models.Entities;

// Mirrors of SAP B1 objects as exposed by the Service Layer. Column names follow the Service Layer
// property names (DocEntry, DocNum, CardCode ...). Only standard fields are used; no UDFs.

public class SapCustomer : SapSourcedEntity            // BusinessPartners (CardType = customer)
{
    public string CardCode { get; set; } = "";
    public string CardName { get; set; } = "";
    public string? CardType { get; set; }
    public string? EmailAddress { get; set; }
    public string? Phone1 { get; set; }
    public bool IsActive { get; set; } = true;          // derived from Valid / Frozen
}

public class SapItemGroup : SapSourcedEntity            // ItemGroups
{
    public int GroupNumber { get; set; }                // ItemGroups.Number
    public string GroupName { get; set; } = "";
}

public class SapItem : SapSourcedEntity                 // Items
{
    public string ItemCode { get; set; } = "";
    public string ItemName { get; set; } = "";
    public int? ItemsGroupCode { get; set; }
    public string? InventoryUom { get; set; }
    public bool IsActive { get; set; } = true;
}

public class SapSalesOrder : SapSourcedEntity           // Orders
{
    public int DocEntry { get; set; }
    public int DocNum { get; set; }
    public int? Series { get; set; }
    public DateOnly DocDate { get; set; }
    public DateOnly? DocDueDate { get; set; }
    public int CustomerId { get; set; }
    public string CardCode { get; set; } = "";          // as on the SAP document (snapshot)
    public string CardName { get; set; } = "";
    public string? NumAtCard { get; set; }              // customer PO reference
    public string? Project { get; set; }
    /// <summary>Ship-to address name (ShipToCode). Names the primary customer's own customer; see SecondaryCustomerShipTo.</summary>
    public string? ShipToCode { get; set; }
    public string? DocCurrency { get; set; }
    public decimal DocTotal { get; set; }               // local currency (ORDR.DocTotal)
    public string DocumentStatus { get; set; } = "";    // bost_Open / bost_Close
    public bool IsCancelled { get; set; }
    public string? Comments { get; set; }
    /// <summary>Sales employee (ORDR.SlpCode / OSLP.SlpName); null when SAP has none (-1).</summary>
    public int? SalesPersonCode { get; set; }
    public string? SalesPersonName { get; set; }
    // Amounts as SAP stores them: plain = local currency, FC = document currency (0 when the document is in local currency).
    public decimal? DocRate { get; set; }
    public decimal? DocTotalFC { get; set; }
    public decimal? VatSum { get; set; }
    public decimal? VatSumFC { get; set; }
    public decimal? DiscountSum { get; set; }
    public decimal? DiscountSumFC { get; set; }
    public decimal? FreightTotal { get; set; }          // ORDR.TotalExpns (freight / additional expenses)
    public decimal? FreightTotalFC { get; set; }
    public decimal? RoundingDiff { get; set; }
    public decimal? RoundingDiffFC { get; set; }
    public SapCustomer Customer { get; set; } = null!;
    public List<SapSalesOrderLine> Lines { get; set; } = [];
}

public class SapSalesOrderLine                          // Orders.DocumentLines
{
    public int Id { get; set; }
    public int SalesOrderId { get; set; }
    public int LineNum { get; set; }
    public string ItemCode { get; set; } = "";
    public int? ItemId { get; set; }                    // resolved link to sap.Item when present
    public string? ItemDescription { get; set; }
    public decimal Quantity { get; set; }
    public decimal? UnitPrice { get; set; }             // in PriceCurrency (RDR1.Price, after discount)
    public decimal? LineTotal { get; set; }             // local currency (RDR1.LineTotal)
    public string? WarehouseCode { get; set; }
    public string? UomCode { get; set; }                // unit of measure shown on the line (see SapB1Mapping.Uom)
    public string? LineStatus { get; set; }
    public DateOnly? ShipDate { get; set; }             // delivery date of the line (RDR1.ShipDate)
    public int? VisualOrder { get; set; }               // display order on the SAP document (RDR1.VisOrder)
    public string? PriceCurrency { get; set; }          // RDR1.Currency
    public decimal? LineTotalFC { get; set; }           // document currency (RDR1.TotalFrgn); 0 for local-currency documents
    public string? TaxCode { get; set; }
    public decimal? VatPercent { get; set; }
    public decimal? VatSum { get; set; }                // local currency
    public decimal? VatSumFC { get; set; }              // document currency
    public int? HsnEntry { get; set; }                  // RDR1.HsnEntry: key into the SAP HSN master
    public string? HsnCode { get; set; }                // resolved HSN code, when the source provides one
    public string? WarehouseName { get; set; }
}

public class SapDeliveryNote : SapSourcedEntity         // DeliveryNotes
{
    public int DocEntry { get; set; }
    public int DocNum { get; set; }
    public int? Series { get; set; }
    public DateOnly DocDate { get; set; }
    public int CustomerId { get; set; }
    public string CardCode { get; set; } = "";
    public string CardName { get; set; } = "";
    public string? NumAtCard { get; set; }
    public string? Project { get; set; }
    public string DocumentStatus { get; set; } = "";
    public bool IsCancelled { get; set; }
    public string? Comments { get; set; }
    public SapCustomer Customer { get; set; } = null!;
    public List<SapDeliveryNoteLine> Lines { get; set; } = [];
}

public class SapDeliveryNoteLine                        // DeliveryNotes.DocumentLines
{
    public int Id { get; set; }
    public int DeliveryNoteId { get; set; }
    public int LineNum { get; set; }
    public string ItemCode { get; set; } = "";
    public string? ItemDescription { get; set; }
    public decimal Quantity { get; set; }
    public string? WarehouseCode { get; set; }
    public int? BaseType { get; set; }                  // 17 = sales order
    public int? BaseEntry { get; set; }
    public int? BaseLine { get; set; }
    public int? SalesOrderLineId { get; set; }          // resolved from BaseType/BaseEntry/BaseLine
}
