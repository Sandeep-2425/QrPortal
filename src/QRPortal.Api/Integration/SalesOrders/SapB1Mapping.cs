namespace QRPortal.Api.Integration.SalesOrders;

/// <summary>
/// SAP B1 database codes to QRPortal mirror values. Pure functions, no I/O.
/// The mirror follows Service Layer naming (bost_Open, cCustomer ...), so a later Service Layer adapter
/// produces the same values without any change to the portals.
/// </summary>
public static class SapB1Mapping
{
    /// <summary>ORDR/ODLN.DocStatus, RDR1.LineStatus: O = open, C = closed. Anything else is not a valid status.</summary>
    public static string? DocumentStatus(string? code) => code?.Trim().ToUpperInvariant() switch
    {
        "O" => "bost_Open",
        "C" => "bost_Close",
        _ => null
    };

    /// <summary>CANCELED: Y = cancelled document, N = normal, C = the cancellation (reversal) document itself.</summary>
    public static bool IsCancelled(string? canceled) => string.Equals(canceled?.Trim(), "Y", StringComparison.OrdinalIgnoreCase);

    public static bool IsCancellationDocument(string? canceled) => string.Equals(canceled?.Trim(), "C", StringComparison.OrdinalIgnoreCase);

    /// <summary>A business partner or item is usable unless it is marked inactive (validFor = N) or frozen (frozenFor = Y).</summary>
    public static bool IsActive(string? validFor, string? frozenFor) =>
        !string.Equals(validFor?.Trim(), "N", StringComparison.OrdinalIgnoreCase) &&
        !string.Equals(frozenFor?.Trim(), "Y", StringComparison.OrdinalIgnoreCase);

    /// <summary>OCRD.CardType: C customer, S supplier, L lead.</summary>
    public static string? CardType(string? code) => code?.Trim().ToUpperInvariant() switch
    {
        "C" => "cCustomer",
        "S" => "cSupplier",
        "L" => "cLid",
        null or "" => null,
        var other => other
    };

    /// <summary>Base document type 17 = sales order; -1 (no base document) becomes null.</summary>
    public static int? BaseType(int? value) => value is null or < 0 ? null : value;

    public static DateOnly? Date(DateTime? value) => value is null ? null : DateOnly.FromDateTime(value.Value);

    /// <summary>ORDR.SlpCode: -1 is SAP's "-No Sales Employee-", so it (and any negative code) means no salesperson.</summary>
    public static int? SalesEmployee(int? code) => code is null or < 0 ? null : code;

    /// <summary>
    /// Unit of measure shown on a line: the line's own unit (RDR1.unitMsr); else its UoM code, except "Manual", which SAP writes
    /// when no UoM group is used and is not a unit; else the item's sales unit, then its inventory unit.
    /// </summary>
    public static string? Uom(string? lineUnit, string? uomCode, string? itemSalesUnit, string? itemInventoryUnit, int max)
    {
        var code = Text(uomCode, max);
        return Text(lineUnit, max)
            ?? (string.Equals(code, "Manual", StringComparison.OrdinalIgnoreCase) ? null : code)
            ?? Text(itemSalesUnit, max) ?? Text(itemInventoryUnit, max);
    }

    /// <summary>HSN code of a line: the localisation's HSN master (OCHP.ChapterID via RDR1.HsnEntry) first, else the text UDF.</summary>
    public static string? Hsn(string? masterCode, string? lineText, int max) => Text(masterCode, max) ?? Text(lineText, max);

    /// <summary>Trims, turns empty into null, and cuts to the mirror column's length so one long value never fails an import.</summary>
    public static string? Text(string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var s = value.Trim();
        return s.Length <= max ? s : s[..max];
    }

    /// <summary>Like <see cref="Text"/> but never null (for NOT NULL mirror columns).</summary>
    public static string Required(string? value, int max) => Text(value, max) ?? "";
}
