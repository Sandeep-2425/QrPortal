using System.Text.RegularExpressions;

namespace QRPortal.Api.Configuration;

/// <summary>Where SAP sales-order data comes from. Swapping the source changes only this setting and its adapter.</summary>
public enum SalesOrderSourceProvider
{
    /// <summary>No source: the portals show whatever is already in the sap.* mirror. Default.</summary>
    None,
    /// <summary>Read-only SQL Server access to a SAP Business One company database (standard OCRD/ORDR/RDR1... tables).</summary>
    SapB1Sql
}

/// <summary>
/// Settings for importing SAP Business One sales-order data into the local sap.* mirror.
/// The connection string is NOT here: it is ConnectionStrings:SalesOrderSourceDb, supplied through
/// user-secrets or the environment variable ConnectionStrings__SalesOrderSourceDb. Everything below is
/// non-secret and can be overridden the same way (e.g. SalesOrderSource__Provider=SapB1Sql).
/// </summary>
public sealed class SalesOrderSourceOptions
{
    public const string SectionName = "SalesOrderSource";
    public const string ConnectionStringName = "SalesOrderSourceDb";

    public SalesOrderSourceProvider Provider { get; set; } = SalesOrderSourceProvider.None;

    /// <summary>Schema that holds the SAP tables in the source database.</summary>
    public string Schema { get; set; } = "dbo";

    /// <summary>Source table names. SAP B1 standard names by default; change them if the source exposes views instead.</summary>
    public SapB1TableNames Tables { get; set; } = new();

    /// <summary>Business-partner types imported as customers (OCRD.CardType). "C" = customer.</summary>
    public string[] CustomerCardTypes { get; set; } = ["C"];

    /// <summary>"Referenced" imports only items that appear on sales-order or delivery lines; "All" imports the whole item master.</summary>
    public string ItemScope { get; set; } = "Referenced";

    /// <summary>Optional lower bound on document date, to limit how much history is imported (e.g. "2024-04-01").</summary>
    public DateOnly? DocumentsFrom { get; set; }

    /// <summary>Minutes between automatic incremental imports. 0 = manual only (Settings page or the sync-sales-orders command).</summary>
    public int ScheduleMinutes { get; set; } = 0;

    /// <summary>Seconds between automatic incremental imports; when above 0 it replaces ScheduleMinutes (minimum 15). SAP B1 cannot push events here, so a short poll is how new deliveries are picked up quickly.</summary>
    public int ScheduleSeconds { get; set; } = 0;

    /// <summary>The effective polling interval, or null when automatic import is off.</summary>
    public TimeSpan? ScheduleInterval => ScheduleSeconds > 0 ? TimeSpan.FromSeconds(Math.Max(15, ScheduleSeconds)) : ScheduleMinutes > 0 ? TimeSpan.FromMinutes(ScheduleMinutes) : null;

    /// <summary>Run an incremental import once when the app starts (only when a provider is configured).</summary>
    public bool RunOnStartup { get; set; } = false;

    public int CommandTimeoutSeconds { get; set; } = 120;

    /// <summary>Documents written to the mirror per database round trip.</summary>
    public int BatchSize { get; set; } = 500;

    /// <summary>
    /// Optional user-defined text column on the sales-order lines that holds an HSN code (SAP B1 UDF, e.g. U_HSN). Used when the
    /// column exists and the line has no HSN from <see cref="SapB1TableNames.HsnCodes"/>. Empty = not used.
    /// </summary>
    public string LineHsnTextColumn { get; set; } = "U_HSN";

    public bool ImportAllItems => string.Equals(ItemScope, "All", StringComparison.OrdinalIgnoreCase);

    private static readonly Regex Identifier = new("^[A-Za-z_][A-Za-z0-9_]{0,127}$", RegexOptions.CultureInvariant);

    /// <summary>Table and schema names are spliced into SQL as identifiers, so they must be plain names. Throws otherwise.</summary>
    public void Validate()
    {
        foreach (var (name, value) in Tables.All().Append(("Schema", Schema)))
            if (!Identifier.IsMatch(value ?? ""))
                throw new InvalidOperationException($"SalesOrderSource:{name} must be a plain SQL identifier (letters, digits, underscore).");
        foreach (var (name, value) in new[] { ("Tables:HsnCodes", Tables.HsnCodes), ("LineHsnTextColumn", LineHsnTextColumn) })
            if (!string.IsNullOrEmpty(value) && !Identifier.IsMatch(value))     // optional: empty switches it off
                throw new InvalidOperationException($"SalesOrderSource:{name} must be empty or a plain SQL identifier (letters, digits, underscore).");
        foreach (var t in CustomerCardTypes)
            if (t is not { Length: 1 } || !char.IsLetter(t[0]))
                throw new InvalidOperationException("SalesOrderSource:CustomerCardTypes entries must be single letters (C, S, L).");
        if (BatchSize is < 1 or > 5000) throw new InvalidOperationException("SalesOrderSource:BatchSize must be between 1 and 5000.");
    }
}

public sealed class SapB1TableNames
{
    public string BusinessPartners { get; set; } = "OCRD";
    public string ItemGroups { get; set; } = "OITB";
    public string Items { get; set; } = "OITM";
    public string SalesOrders { get; set; } = "ORDR";
    public string SalesOrderLines { get; set; } = "RDR1";
    public string DeliveryNotes { get; set; } = "ODLN";
    public string DeliveryNoteLines { get; set; } = "DLN1";
    /// <summary>Sales employees (salesperson name for ORDR.SlpCode).</summary>
    public string SalesEmployees { get; set; } = "OSLP";
    /// <summary>Warehouses (name for RDR1.WhsCode).</summary>
    public string Warehouses { get; set; } = "OWHS";
    /// <summary>
    /// Optional: HSN / chapter master of the India localisation (RDR1.HsnEntry = OCHP.AbsEntry, code in OCHP.ChapterID).
    /// Used only when the table exists in the source; empty = not used.
    /// </summary>
    public string HsnCodes { get; set; } = "OCHP";

    /// <summary>The required tables (HsnCodes is optional and validated separately).</summary>
    public IEnumerable<(string Name, string Value)> All() =>
    [
        ("Tables:BusinessPartners", BusinessPartners), ("Tables:ItemGroups", ItemGroups), ("Tables:Items", Items),
        ("Tables:SalesOrders", SalesOrders), ("Tables:SalesOrderLines", SalesOrderLines),
        ("Tables:DeliveryNotes", DeliveryNotes), ("Tables:DeliveryNoteLines", DeliveryNoteLines),
        ("Tables:SalesEmployees", SalesEmployees), ("Tables:Warehouses", Warehouses)
    ];
}
