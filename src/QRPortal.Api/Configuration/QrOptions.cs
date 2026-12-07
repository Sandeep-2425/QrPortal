namespace QRPortal.Api.Configuration;

/// <summary>
/// Settings for automatic QR generation (docs/MODULE2-QR-GENERATION-ARCHITECTURE.md). Section "Qr".
/// Nothing business-specific is hard-coded: what counts as an FG item and who may generate sales-order-less QR codes
/// are configuration, pending FRD answers Q3 and Q8.
/// </summary>
public sealed class QrOptions
{
    public const string SectionName = "Qr";

    /// <summary>Base of the URL printed in the QR code, e.g. https://portal.example.com (the code holds only {base}/qr/{token}).</summary>
    public string PublicBaseUrl { get; set; } = "";

    /// <summary>Most QR codes one generation request may create.</summary>
    public int MaxPanelsPerRun { get; set; } = 5000;

    /// <summary>Most QR codes one sales-order-less request may create.</summary>
    public int SalesOrderLessMaxQuantity { get; set; } = 500;

    /// <summary>Minimum length of a sales-order-less reason (never below 5: the database enforces that floor).</summary>
    public int ReasonMinLength { get; set; } = 5;

    /// <summary>SAP item group numbers (OITB.ItmsGrpCod) that are finished goods. Empty together with the prefixes = every item qualifies.</summary>
    public int[] FgItemGroupNumbers { get; set; } = [];

    /// <summary>Item-code prefixes that are finished goods (alternative to item groups). Empty together with the groups = every item qualifies.</summary>
    public string[] FgItemCodePrefixes { get; set; } = [];

    /// <summary>Roles allowed to create sales-order-less QR codes. Empty = Administrator only. Enforced by the API policy.</summary>
    public string[] SalesOrderLessRoles { get; set; } = [];

    /// <summary>
    /// FRD rule: QR codes only after the as-built drawing is locked (or a special approval). The class default is true; appsettings.json sets it to false
    /// for now so that delivered quantity gets QR codes without the as-built step. Switch back to true when the lock flow exists.
    /// </summary>
    public bool RequireAsBuiltLock { get; set; } = true;

    /// <summary>Show the unit price on the public scan page (anyone holding the sticker can scan it). Off by default; the signed-in QR page shows it to staff and primary customers regardless.</summary>
    public bool ShowUnitPriceOnPublicPage { get; set; } = false;

    public int EffectiveReasonMinLength => Math.Max(5, ReasonMinLength);
    public bool HasFgRule => FgItemGroupNumbers.Length > 0 || FgItemCodePrefixes.Length > 0;

    /// <summary>True when the item is a finished good under the configured rule (no rule configured = every item).</summary>
    public bool IsFinishedGood(string itemCode, int? itemGroupNumber)
    {
        if (!HasFgRule) return true;
        if (itemGroupNumber is { } g && FgItemGroupNumbers.Contains(g)) return true;
        return FgItemCodePrefixes.Any(p => !string.IsNullOrEmpty(p) && itemCode.StartsWith(p, StringComparison.OrdinalIgnoreCase));
    }
}
