using System.Data;
using System.Runtime.CompilerServices;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;
using QRPortal.Api.Configuration;
using M = QRPortal.Api.Integration.SalesOrders.SapB1Mapping;

namespace QRPortal.Api.Integration.SalesOrders;

/// <summary>
/// Reads a SAP Business One company database directly over SQL, read-only.
/// This is the only class that knows SAP table and column names. Safety:
///  - the connection is opened with ApplicationIntent=ReadOnly;
///  - every statement is a constant SELECT; values travel as parameters, never spliced into SQL;
///  - table/schema names come from configuration and are validated as plain identifiers, then bracket-quoted;
///  - the columns used are checked against INFORMATION_SCHEMA before any import, so a schema that differs
///    from the expected one fails with a clear message instead of a half-done import.
/// The account in the connection string should itself be read-only (db_datareader); this class does not rely on it.
/// </summary>
public sealed class SapB1SqlSource(IConfiguration config, IOptions<SalesOrderSourceOptions> options, ILogger<SapB1SqlSource> log)
    : ISalesOrderSource
{
    private readonly SalesOrderSourceOptions _o = options.Value;

    public string Description => "SAP Business One database (SQL Server, read-only)";

    // Mirror column lengths (Data/Configurations/SapConfigurations.cs).
    private const int CardCodeLen = 15, CardNameLen = 100, CardTypeLen = 20, EmailLen = 100, PhoneLen = 20, ItemCodeLen = 50,
        ItemNameLen = 200, UomLen = 20, GroupNameLen = 100, NumAtCardLen = 100, ProjectLen = 40, CurrencyLen = 10, CommentsLen = 500,
        WhsLen = 20, ShipToLen = 100, SalesPersonLen = 155, WhsNameLen = 100, TaxCodeLen = 20, HsnLen = 20;

    /// <summary>Every source column this adapter reads, per configured table. Optional HSN sources are checked separately.</summary>
    private Dictionary<string, string[]> RequiredColumns() => new()
    {
        [_o.Tables.BusinessPartners] = ["CardCode", "CardName", "CardType", "E_Mail", "Phone1", "validFor", "frozenFor", "UpdateDate", "CreateDate"],
        [_o.Tables.ItemGroups] = ["ItmsGrpCod", "ItmsGrpNam"],
        [_o.Tables.Items] = ["ItemCode", "ItemName", "ItmsGrpCod", "InvntryUom", "SalUnitMsr", "validFor", "frozenFor", "UpdateDate", "CreateDate"],
        [_o.Tables.SalesOrders] = ["DocEntry", "DocNum", "Series", "DocDate", "DocDueDate", "CardCode", "CardName", "NumAtCard", "Project",
            "ShipToCode", "DocCur", "DocTotal", "DocStatus", "CANCELED", "Comments", "UpdateDate", "CreateDate",
            "SlpCode", "DocRate", "DocTotalFC", "VatSum", "VatSumFC", "DiscSum", "DiscSumFC", "TotalExpns", "TotalExpFC", "RoundDif", "RoundDifFC"],
        [_o.Tables.SalesOrderLines] = ["DocEntry", "LineNum", "ItemCode", "Dscription", "Quantity", "Price", "LineTotal", "WhsCode",
            "unitMsr", "UomCode", "LineStatus", "ShipDate", "VisOrder", "Currency", "TotalFrgn", "TaxCode", "VatPrcnt", "VatSum", "VatSumFrgn"],
        [_o.Tables.SalesEmployees] = ["SlpCode", "SlpName"],
        [_o.Tables.Warehouses] = ["WhsCode", "WhsName"],
        [_o.Tables.DeliveryNotes] = ["DocEntry", "DocNum", "Series", "DocDate", "CardCode", "CardName", "NumAtCard", "Project",
            "DocStatus", "CANCELED", "Comments", "UpdateDate", "CreateDate"],
        [_o.Tables.DeliveryNoteLines] = ["DocEntry", "LineNum", "ItemCode", "Dscription", "Quantity", "WhsCode", "BaseType", "BaseEntry", "BaseLine"]
    };

    private string T(string table) => $"[{_o.Schema}].[{table}]";

    private async Task<SqlConnection> OpenAsync(CancellationToken ct)
    {
        _o.Validate();
        var cs = config.GetConnectionString(SalesOrderSourceOptions.ConnectionStringName);
        if (string.IsNullOrWhiteSpace(cs))
            throw new SalesOrderSourceException(
                $"No connection string for the Sales Order source. Set ConnectionStrings:{SalesOrderSourceOptions.ConnectionStringName} " +
                $"(user-secrets) or the environment variable ConnectionStrings__{SalesOrderSourceOptions.ConnectionStringName}.");
        SqlConnectionStringBuilder b;
        try { b = new SqlConnectionStringBuilder(cs); }
        catch (Exception ex) { throw new SalesOrderSourceException("The Sales Order source connection string is not valid.", ex); }
        b.ApplicationIntent = ApplicationIntent.ReadOnly;
        b.ApplicationName = "QRPortal SalesOrderSource (read-only)";
        var conn = new SqlConnection(b.ConnectionString);
        try { await conn.OpenAsync(ct); }
        catch (SqlException ex)
        {
            await conn.DisposeAsync();
            throw new SalesOrderSourceException($"Could not connect to the Sales Order source database: {ex.Message}", ex);
        }
        return conn;
    }

    private SqlCommand Cmd(SqlConnection c, string sql)
    {
        var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        cmd.CommandTimeout = _o.CommandTimeoutSeconds;
        return cmd;
    }

    public async Task<SourceCheck> CheckAsync(CancellationToken ct)
    {
        if (_o.Provider != SalesOrderSourceProvider.SapB1Sql) return new(false, "No Sales Order source is configured (SalesOrderSource:Provider is None).");
        try
        {
            await using var c = await OpenAsync(ct);
            var present = await EnsureSchemaAsync(c, ct);
            return new(true, "Connected. All expected tables and columns are present. HSN codes: " + FindHsnSources(present).Describe() + ".");
        }
        catch (Exception ex) when (ex is SalesOrderSourceException or SqlException or InvalidOperationException)
        {
            log.LogWarning("Sales Order source check failed: {Message}", ex.Message);
            return new(false, ex.Message);
        }
    }

    /// <summary>Checks the required columns and returns every "TABLE.COLUMN" present in the schema (for the optional ones).</summary>
    private async Task<HashSet<string>> EnsureSchemaAsync(SqlConnection c, CancellationToken ct)
    {
        var required = RequiredColumns();
        await using var cmd = Cmd(c, "SELECT TABLE_NAME, COLUMN_NAME FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_SCHEMA = @s");
        cmd.Parameters.Add("@s", SqlDbType.NVarChar, 128).Value = _o.Schema;
        var present = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using (var r = await cmd.ExecuteReaderAsync(ct))
            while (await r.ReadAsync(ct)) present.Add(r.GetString(0) + "." + r.GetString(1));
        var missing = required.SelectMany(kv => kv.Value.Where(col => !present.Contains(kv.Key + "." + col)).Select(col => kv.Key + "." + col)).ToList();
        if (missing.Count > 0)
            throw new SalesOrderSourceException(
                $"The Sales Order source database does not have the expected structure. Missing in schema '{_o.Schema}': {string.Join(", ", missing.Take(15))}" +
                (missing.Count > 15 ? $" and {missing.Count - 15} more" : "") + ".");
        return present;
    }

    /// <summary>Which optional HSN sources this database has (they depend on the SAP localisation and on user-defined fields).</summary>
    private sealed record HsnSources(bool Entry, bool Master, string? TextColumn)
    {
        public string Describe() => (Master, TextColumn) switch
        {
            (true, not null) => "HSN master table, then the line text field " + TextColumn,
            (true, null) => "HSN master table",
            (false, not null) => "line text field " + TextColumn + " (no HSN master table in the source)",
            _ => "none (no HSN master table or text field in the source)"
        };
    }

    private HsnSources FindHsnSources(HashSet<string> present)
    {
        var lines = _o.Tables.SalesOrderLines;
        var entry = present.Contains(lines + ".HsnEntry");
        var master = entry && !string.IsNullOrEmpty(_o.Tables.HsnCodes) &&
            present.Contains(_o.Tables.HsnCodes + ".AbsEntry") && present.Contains(_o.Tables.HsnCodes + ".ChapterID");
        var text = !string.IsNullOrEmpty(_o.LineHsnTextColumn) && present.Contains(lines + "." + _o.LineHsnTextColumn) ? _o.LineHsnTextColumn : null;
        return new HsnSources(entry, master, text);
    }

    // ---------- readers ----------

    public async IAsyncEnumerable<SourceRow<SourceCustomer>> ReadCustomersAsync(DateTime? changedSince, [EnumeratorCancellation] CancellationToken ct)
    {
        await using var c = await OpenAsync(ct);
        await EnsureSchemaAsync(c, ct);
        var types = _o.CustomerCardTypes.Select((_, i) => "@t" + i).ToArray();
        await using var cmd = Cmd(c, $@"
SELECT CardCode, CardName, CardType, E_Mail, Phone1, validFor, frozenFor, COALESCE(UpdateDate, CreateDate)
FROM {T(_o.Tables.BusinessPartners)}
WHERE CardType IN ({string.Join(",", types)}) AND (@since IS NULL OR COALESCE(UpdateDate, CreateDate) >= @since)
ORDER BY CardCode");
        for (var i = 0; i < types.Length; i++) cmd.Parameters.Add(types[i], SqlDbType.Char, 1).Value = _o.CustomerCardTypes[i];
        cmd.Parameters.Add("@since", SqlDbType.DateTime).Value = (object?)changedSince ?? DBNull.Value;
        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
        {
            var code = M.Text(Str(r, 0), CardCodeLen);
            if (code is null) { yield return SourceRow<SourceCustomer>.Fail("(blank)", "Business partner without CardCode."); continue; }
            yield return SourceRow<SourceCustomer>.Ok(new SourceCustomer(code, M.Required(Str(r, 1), CardNameLen) is { Length: > 0 } n ? n : code,
                M.Text(M.CardType(Str(r, 2)), CardTypeLen), M.Text(Str(r, 3), EmailLen), M.Text(Str(r, 4), PhoneLen),
                M.IsActive(Str(r, 5), Str(r, 6)), Dt(r, 7)));
        }
    }

    public async IAsyncEnumerable<SourceRow<SourceItemGroup>> ReadItemGroupsAsync([EnumeratorCancellation] CancellationToken ct)
    {
        await using var c = await OpenAsync(ct);
        await EnsureSchemaAsync(c, ct);
        await using var cmd = Cmd(c, $"SELECT ItmsGrpCod, ItmsGrpNam FROM {T(_o.Tables.ItemGroups)} ORDER BY ItmsGrpCod");
        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
        {
            var num = Int(r, 0);
            if (num is null) { yield return SourceRow<SourceItemGroup>.Fail("(blank)", "Item group without number."); continue; }
            yield return SourceRow<SourceItemGroup>.Ok(new SourceItemGroup(num.Value, M.Required(Str(r, 1), GroupNameLen) is { Length: > 0 } n ? n : "Group " + num));
        }
    }

    public async IAsyncEnumerable<SourceRow<SourceItem>> ReadItemsAsync(DateTime? changedSince, [EnumeratorCancellation] CancellationToken ct)
    {
        await using var c = await OpenAsync(ct);
        await EnsureSchemaAsync(c, ct);
        string ol = T(_o.Tables.SalesOrderLines), oh = T(_o.Tables.SalesOrders), dl = T(_o.Tables.DeliveryNoteLines), dh = T(_o.Tables.DeliveryNotes);
        // Incremental: items changed since the watermark, plus items on documents changed since then (a new order can use an old item).
        var changed = $@"(@since IS NULL OR COALESCE(i.UpdateDate, i.CreateDate) >= @since
   OR EXISTS (SELECT 1 FROM {ol} l JOIN {oh} h ON h.DocEntry = l.DocEntry WHERE l.ItemCode = i.ItemCode AND COALESCE(h.UpdateDate, h.CreateDate) >= @since)
   OR EXISTS (SELECT 1 FROM {dl} l JOIN {dh} h ON h.DocEntry = l.DocEntry WHERE l.ItemCode = i.ItemCode AND COALESCE(h.UpdateDate, h.CreateDate) >= @since))";
        var referenced = _o.ImportAllItems ? "" : $@"
  AND (EXISTS (SELECT 1 FROM {ol} l WHERE l.ItemCode = i.ItemCode) OR EXISTS (SELECT 1 FROM {dl} l WHERE l.ItemCode = i.ItemCode))";
        await using var cmd = Cmd(c, $@"
SELECT i.ItemCode, i.ItemName, i.ItmsGrpCod, i.InvntryUom, i.validFor, i.frozenFor, COALESCE(i.UpdateDate, i.CreateDate)
FROM {T(_o.Tables.Items)} i
WHERE {changed}{referenced}
ORDER BY i.ItemCode");
        cmd.Parameters.Add("@since", SqlDbType.DateTime).Value = (object?)changedSince ?? DBNull.Value;
        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
        {
            var code = M.Text(Str(r, 0), ItemCodeLen);
            if (code is null) { yield return SourceRow<SourceItem>.Fail("(blank)", "Item without ItemCode."); continue; }
            yield return SourceRow<SourceItem>.Ok(new SourceItem(code, M.Required(Str(r, 1), ItemNameLen) is { Length: > 0 } n ? n : code,
                Int(r, 2), M.Text(Str(r, 3), UomLen), M.IsActive(Str(r, 4), Str(r, 5)), Dt(r, 6)));
        }
    }

    public async IAsyncEnumerable<SourceRow<SourceSalesOrder>> ReadSalesOrdersAsync(DateTime? changedSince, [EnumeratorCancellation] CancellationToken ct)
    {
        await using var c = await OpenAsync(ct);
        var hsn = FindHsnSources(await EnsureSchemaAsync(c, ct));
        log.LogInformation("Sales order import: HSN codes from {HsnSource}.", hsn.Describe());
        // Optional HSN columns: a typed NULL when the source does not have them, so the column positions never change.
        var hsnEntry = hsn.Entry ? "l.HsnEntry" : "CAST(NULL AS int)";
        var hsnMaster = hsn.Master ? "h.ChapterID" : "CAST(NULL AS nvarchar(20))";
        var hsnText = hsn.TextColumn is { } col ? $"l.[{col}]" : "CAST(NULL AS nvarchar(20))";
        var hsnJoin = hsn.Master ? $"LEFT JOIN {T(_o.Tables.HsnCodes)} h ON h.AbsEntry = l.HsnEntry" : "";
        var after = 0;
        while (true)
        {
            var heads = new List<object[]>();
            await using (var cmd = Cmd(c, $@"
SELECT TOP (@n) o.DocEntry, o.DocNum, o.Series, o.DocDate, o.DocDueDate, o.CardCode, o.CardName, o.NumAtCard, o.Project, o.DocCur, o.DocTotal,
  o.DocStatus, o.CANCELED, o.Comments, COALESCE(o.UpdateDate, o.CreateDate), o.ShipToCode,
  o.SlpCode, s.SlpName, o.DocRate, o.DocTotalFC, o.VatSum, o.VatSumFC, o.DiscSum, o.DiscSumFC, o.TotalExpns, o.TotalExpFC, o.RoundDif, o.RoundDifFC
FROM {T(_o.Tables.SalesOrders)} o
LEFT JOIN {T(_o.Tables.SalesEmployees)} s ON s.SlpCode = o.SlpCode
WHERE o.DocEntry > @after AND ISNULL(o.CANCELED, 'N') <> 'C'
  AND (@since IS NULL OR COALESCE(o.UpdateDate, o.CreateDate) >= @since) AND (@from IS NULL OR o.DocDate >= @from)
ORDER BY o.DocEntry"))
            {
                AddPaging(cmd, after, changedSince);
                await using var r = await cmd.ExecuteReaderAsync(ct);
                while (await r.ReadAsync(ct)) { var v = new object[r.FieldCount]; r.GetValues(v); heads.Add(v); }
            }
            if (heads.Count == 0) yield break;
            int min = (int)heads[0][0], max = (int)heads[^1][0];
            after = max;

            var lines = new Dictionary<int, List<SourceSalesOrderLine>>();
            await using (var cmd = Cmd(c, $@"
SELECT l.DocEntry, l.LineNum, l.ItemCode, l.Dscription, l.Quantity, l.Price, l.LineTotal, l.WhsCode, l.unitMsr, l.UomCode, l.LineStatus, l.ShipDate,
  i.SalUnitMsr, i.InvntryUom, l.VisOrder, l.Currency, l.TotalFrgn, l.TaxCode, l.VatPrcnt, l.VatSum, l.VatSumFrgn, w.WhsName,
  {hsnEntry}, {hsnMaster}, {hsnText}
FROM {T(_o.Tables.SalesOrderLines)} l
LEFT JOIN {T(_o.Tables.Items)} i ON i.ItemCode = l.ItemCode
LEFT JOIN {T(_o.Tables.Warehouses)} w ON w.WhsCode = l.WhsCode
{hsnJoin}
WHERE l.DocEntry BETWEEN @min AND @max
ORDER BY l.DocEntry, l.LineNum"))
            {
                cmd.Parameters.Add("@min", SqlDbType.Int).Value = min;
                cmd.Parameters.Add("@max", SqlDbType.Int).Value = max;
                await using var r = await cmd.ExecuteReaderAsync(ct);
                while (await r.ReadAsync(ct))
                {
                    var doc = r.GetInt32(0);
                    if (!lines.TryGetValue(doc, out var list)) lines[doc] = list = [];
                    var details = new SourceLineDetails(Int(r, 14), M.Text(Str(r, 15), CurrencyLen), Dec(r, 16), M.Text(Str(r, 17), TaxCodeLen),
                        Dec(r, 18), Dec(r, 19), Dec(r, 20), Int(r, 22) is > 0 and var e ? e : null,
                        M.Hsn(Str(r, 23), Str(r, 24), HsnLen), M.Text(Str(r, 21), WhsNameLen));
                    list.Add(new SourceSalesOrderLine(r.GetInt32(1), M.Required(Str(r, 2), ItemCodeLen), M.Text(Str(r, 3), ItemNameLen),
                        Dec(r, 4) ?? 0, Dec(r, 5), Dec(r, 6), M.Text(Str(r, 7), WhsLen), M.Uom(Str(r, 8), Str(r, 9), Str(r, 12), Str(r, 13), UomLen),
                        M.DocumentStatus(Str(r, 10)), M.Date(Dt(r, 11)), details));
                }
            }

            foreach (var h in heads) yield return MapOrder(h, lines.GetValueOrDefault((int)h[0]) ?? []);
        }
    }

    private static SourceRow<SourceSalesOrder> MapOrder(object[] h, List<SourceSalesOrderLine> lines)
    {
        var docEntry = (int)h[0];
        var key = docEntry.ToString();
        if (V<int?>(h[1]) is not { } docNum) return SourceRow<SourceSalesOrder>.Fail(key, "Sales order without DocNum.");
        if (M.Date(V<DateTime?>(h[3])) is not { } docDate) return SourceRow<SourceSalesOrder>.Fail(key, $"Sales order {docNum} has no document date.");
        if (M.Text(V<string>(h[5]), CardCodeLen) is not { } card) return SourceRow<SourceSalesOrder>.Fail(key, $"Sales order {docNum} has no customer code.");
        if (M.DocumentStatus(V<string>(h[11])) is not { } status) return SourceRow<SourceSalesOrder>.Fail(key, $"Sales order {docNum} has an unknown status '{V<string>(h[11])}'.");
        return SourceRow<SourceSalesOrder>.Ok(new SourceSalesOrder(docEntry, docNum, ToInt(h[2]), docDate, M.Date(V<DateTime?>(h[4])), card,
            M.Required(V<string>(h[6]), CardNameLen), M.Text(V<string>(h[7]), NumAtCardLen), M.Text(V<string>(h[8]), ProjectLen),
            M.Text(V<string>(h[15]), ShipToLen), M.Text(V<string>(h[9]), CurrencyLen), V<decimal?>(h[10]) ?? 0, status, M.IsCancelled(V<string>(h[12])),
            M.Text(V<string>(h[13]), CommentsLen), V<DateTime?>(h[14]),
            M.SalesEmployee(ToInt(h[16])), M.SalesEmployee(ToInt(h[16])) is null ? null : M.Text(V<string>(h[17]), SalesPersonLen),
            new SourceOrderAmounts(V<decimal?>(h[18]), V<decimal?>(h[19]), V<decimal?>(h[20]), V<decimal?>(h[21]), V<decimal?>(h[22]),
                V<decimal?>(h[23]), V<decimal?>(h[24]), V<decimal?>(h[25]), V<decimal?>(h[26]), V<decimal?>(h[27])),
            lines));
    }

    public async IAsyncEnumerable<SourceRow<SourceDeliveryNote>> ReadDeliveryNotesAsync(DateTime? changedSince, [EnumeratorCancellation] CancellationToken ct)
    {
        await using var c = await OpenAsync(ct);
        await EnsureSchemaAsync(c, ct);
        var after = 0;
        while (true)
        {
            var heads = new List<object[]>();
            await using (var cmd = Cmd(c, $@"
SELECT TOP (@n) DocEntry, DocNum, Series, DocDate, CardCode, CardName, NumAtCard, Project, DocStatus, CANCELED, Comments, COALESCE(UpdateDate, CreateDate)
FROM {T(_o.Tables.DeliveryNotes)}
WHERE DocEntry > @after AND ISNULL(CANCELED, 'N') <> 'C'
  AND (@since IS NULL OR COALESCE(UpdateDate, CreateDate) >= @since) AND (@from IS NULL OR DocDate >= @from)
ORDER BY DocEntry"))
            {
                AddPaging(cmd, after, changedSince);
                await using var r = await cmd.ExecuteReaderAsync(ct);
                while (await r.ReadAsync(ct)) { var v = new object[r.FieldCount]; r.GetValues(v); heads.Add(v); }
            }
            if (heads.Count == 0) yield break;
            int min = (int)heads[0][0], max = (int)heads[^1][0];
            after = max;

            var lines = new Dictionary<int, List<SourceDeliveryNoteLine>>();
            await using (var cmd = Cmd(c, $@"
SELECT DocEntry, LineNum, ItemCode, Dscription, Quantity, WhsCode, BaseType, BaseEntry, BaseLine
FROM {T(_o.Tables.DeliveryNoteLines)}
WHERE DocEntry BETWEEN @min AND @max
ORDER BY DocEntry, LineNum"))
            {
                cmd.Parameters.Add("@min", SqlDbType.Int).Value = min;
                cmd.Parameters.Add("@max", SqlDbType.Int).Value = max;
                await using var r = await cmd.ExecuteReaderAsync(ct);
                while (await r.ReadAsync(ct))
                {
                    var doc = r.GetInt32(0);
                    if (!lines.TryGetValue(doc, out var list)) lines[doc] = list = [];
                    var baseType = M.BaseType(Int(r, 6));
                    list.Add(new SourceDeliveryNoteLine(r.GetInt32(1), M.Required(Str(r, 2), ItemCodeLen), M.Text(Str(r, 3), ItemNameLen),
                        Dec(r, 4) ?? 0, M.Text(Str(r, 5), WhsLen), baseType, baseType is null ? null : Int(r, 7), baseType is null ? null : Int(r, 8)));
                }
            }

            foreach (var h in heads)
            {
                var docEntry = (int)h[0];
                var key = docEntry.ToString();
                if (V<int?>(h[1]) is not { } docNum) { yield return SourceRow<SourceDeliveryNote>.Fail(key, "Delivery without DocNum."); continue; }
                if (M.Date(V<DateTime?>(h[3])) is not { } docDate) { yield return SourceRow<SourceDeliveryNote>.Fail(key, $"Delivery {docNum} has no document date."); continue; }
                if (M.Text(V<string>(h[4]), CardCodeLen) is not { } card) { yield return SourceRow<SourceDeliveryNote>.Fail(key, $"Delivery {docNum} has no customer code."); continue; }
                if (M.DocumentStatus(V<string>(h[8])) is not { } status) { yield return SourceRow<SourceDeliveryNote>.Fail(key, $"Delivery {docNum} has an unknown status."); continue; }
                yield return SourceRow<SourceDeliveryNote>.Ok(new SourceDeliveryNote(docEntry, docNum, ToInt(h[2]), docDate, card,
                    M.Required(V<string>(h[5]), CardNameLen), M.Text(V<string>(h[6]), NumAtCardLen), M.Text(V<string>(h[7]), ProjectLen),
                    status, M.IsCancelled(V<string>(h[9])), M.Text(V<string>(h[10]), CommentsLen), V<DateTime?>(h[11]),
                    lines.GetValueOrDefault(docEntry) ?? []));
            }
        }
    }

    private void AddPaging(SqlCommand cmd, int after, DateTime? since)
    {
        cmd.Parameters.Add("@n", SqlDbType.Int).Value = _o.BatchSize;
        cmd.Parameters.Add("@after", SqlDbType.Int).Value = after;
        cmd.Parameters.Add("@since", SqlDbType.DateTime).Value = (object?)since ?? DBNull.Value;
        cmd.Parameters.Add("@from", SqlDbType.Date).Value = _o.DocumentsFrom is { } f ? f.ToDateTime(TimeOnly.MinValue) : DBNull.Value;
    }

    // ---------- null-safe readers (source columns are nullable and their numeric types vary by SAP version) ----------
    private static string? Str(SqlDataReader r, int i) => r.IsDBNull(i) ? null : Convert.ToString(r.GetValue(i));
    private static int? Int(SqlDataReader r, int i) => r.IsDBNull(i) ? null : Convert.ToInt32(r.GetValue(i));
    private static decimal? Dec(SqlDataReader r, int i) => r.IsDBNull(i) ? null : Convert.ToDecimal(r.GetValue(i));
    private static DateTime? Dt(SqlDataReader r, int i) => r.IsDBNull(i) ? null : r.GetDateTime(i);
    private static int? ToInt(object v) => v is DBNull or null ? null : Convert.ToInt32(v);

    private static T? V<T>(object v)
    {
        if (v is DBNull or null) return default;
        var target = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
        return (T)Convert.ChangeType(v, target);
    }
}
