# Sales Order list / detail: SAP field mapping

**Status:** the backend is implemented (migration `20261204125048_SalesOrderDetailFields`, importer, `GET /api/sales-orders`
and `GET /api/sales-orders/{id}`), the Sales Order list pages use it (section 8), and orders open in a right-side drawer with
Generate QR (section 9).

Source: the temporary SAP Business One database (read-only, schema `dbo`, 26 tables), inspected on 2026-12-04.
Every column below was verified in `INFORMATION_SCHEMA.COLUMNS` and against the data (19,305 orders, 93,585 lines;
counts exclude cancellation documents, `CANCELED = 'C'`, like the existing importer).

## 1. Tables

| Table | Role | In source DB |
|---|---|---|
| `ORDR` | Sales Order header | yes |
| `RDR1` | Sales Order lines | yes |
| `OITM` | Item master (UoM fallback) | yes |
| `OSLP` | Sales employees | yes (1 row only: `-1 -No Sales Employee-`) |
| `OWHS` | Warehouses (name) | yes |
| `OCRD` | Business partners (customer) | yes |
| `OADM` | Company: local currency (`MainCurncy` = INR) | yes |
| `OCHP` | HSN / chapter master (code behind `RDR1.HsnEntry`) | **no** |
| `OUOM`, `OSTC`, `OVTG`, `RDR3`, `RDR4`, `OUSR`, `OHEM` | UoM master, tax codes, freight lines, tax lines, users, employees | **no** |

## 2. Header fields (ORDR)

| Requested | Column | Type | Data | Already in mirror (`sap.SalesOrder`) |
|---|---|---|---|---|
| Document Number | `ORDR.DocNum` (key `DocEntry`) | int | always | yes `DocNum` |
| Document Date | `ORDR.DocDate` | datetime | always | yes `DocDate` |
| Customer Code | `ORDR.CardCode` → `OCRD.CardCode` | nvarchar(15) | always, 100 % match | yes `CardCode` |
| Customer Name | `ORDR.CardName` (snapshot on the document; differs from `OCRD.CardName` on 8 orders) | nvarchar(100) | always | yes `CardName` |
| Salesperson | `ORDR.SlpCode` → `OSLP.SlpName` | int / nvarchar(155) | **`-1` on every order** ("-No Sales Employee-") | no |
| Customer PO Number | `ORDR.NumAtCard` | nvarchar(100) | empty on 4 orders | yes `NumAtCard` |
| Document Total | `ORDR.DocTotal` (local INR), `ORDR.DocTotalFC` (document currency), `ORDR.DocCur` | numeric(19,6) | always | `DocTotal`, `DocCurrency` only (no FC) |
| Document Status | `ORDR.DocStatus` (`O`/`C`) + `ORDR.CANCELED` (`Y`) | char(1) | O 587, C 18,614, cancelled 104 | yes (`DocumentStatus`, `IsCancelled`) |
| (totals block) | `VatSum`/`VatSumFC`, `TotalExpns`/`TotalExpFC` (freight), `DiscSum`/`DiscSumFC`, `RoundDif`/`RoundDifFC` | numeric(19,6) | freight on 6,699 orders, discount on none, tax on 28 | no |

Verified on 100 % of orders: `DocTotal = Σ RDR1.LineTotal − DiscSum + VatSum + TotalExpns + RoundDif`, the same with the FC
columns for foreign-currency orders, and `ORDR.VatSum = Σ RDR1.VatSum`.

## 3. Line fields (RDR1)

| Requested | Column | Type | Data | Already in mirror (`sap.SalesOrderLine`) |
|---|---|---|---|---|
| Line Number | `RDR1.LineNum` (display order `RDR1.VisOrder`) | int | always | `LineNum` |
| Item Code | `RDR1.ItemCode` → `OITM.ItemCode` | nvarchar(50) | always, 100 % match | `ItemCode` |
| Item Description | `RDR1.Dscription` | nvarchar(200) | always | `ItemDescription` |
| Quantity | `RDR1.Quantity` | numeric(19,6) | always | `Quantity` |
| Unit Price | `RDR1.Price` (after discount; `PriceBefDi` before), in **document currency** `RDR1.Currency` | numeric(19,6) | always | `UnitPrice` |
| Line Total | `RDR1.TotalFrgn` (document currency) / `RDR1.LineTotal` (**local INR**) | numeric(19,6) | always | `LineTotal` = local only |
| Delivery Date | `RDR1.ShipDate` | datetime | always | `ShipDate` |
| HSN | `RDR1.HsnEntry` → `OCHP.AbsEntry` (table missing); text UDF `RDR1.U_HSN` | int / nvarchar(15) | `HsnEntry` on 93,205 lines; `U_HSN` on **312 lines only** (2020-2023) | no |
| VAT Sum | `RDR1.VatSum` (local), `RDR1.VatSumFrgn` (doc currency); rate `RDR1.VatPrcnt`, code `RDR1.TaxCode` | numeric(19,6) | non-zero on 52 lines (28 orders); mostly `IGST0` / `Exempt` | no |
| Warehouse | `RDR1.WhsCode` → `OWHS.WhsName` | nvarchar(8) / nvarchar(100) | always, 100 % match (e.g. `Dipatch` = "Dispatch") | code only `WarehouseCode` |
| UoM | `RDR1.unitMsr`, fallback `OITM.SalUnitMsr` (`RDR1.UomCode` is always `Manual`) | nvarchar(100) | `unitMsr` empty on 52 lines | `UomCode`; current fallback gives "Manual" |

## 4. Joins

```sql
-- header
SELECT o.DocEntry, o.DocNum, o.DocDate, o.CardCode, o.CardName, o.SlpCode, s.SlpName, o.NumAtCard,
       o.DocCur, o.DocTotal, o.DocTotalFC, o.VatSum, o.VatSumFC, o.TotalExpns, o.TotalExpFC, o.DiscSum, o.RoundDif,
       o.DocStatus, o.CANCELED
FROM dbo.ORDR o
LEFT JOIN dbo.OSLP s ON s.SlpCode = o.SlpCode
WHERE ISNULL(o.CANCELED, 'N') <> 'C';

-- lines
SELECT l.DocEntry, l.LineNum, l.VisOrder, l.ItemCode, l.Dscription, l.Quantity, l.Price, l.Currency,
       l.TotalFrgn, l.LineTotal, l.ShipDate,
       NULLIF(LTRIM(RTRIM(l.U_HSN)), '') AS U_HSN, l.HsnEntry,      -- + h.ChapterID once OCHP is available
       l.TaxCode, l.VatPrcnt, l.VatSum, l.VatSumFrgn,
       l.WhsCode, w.WhsName,
       COALESCE(NULLIF(LTRIM(RTRIM(l.unitMsr)), ''), i.SalUnitMsr, i.InvntryUom) AS Uom
FROM dbo.RDR1 l
JOIN dbo.ORDR o      ON o.DocEntry = l.DocEntry
LEFT JOIN dbo.OITM i ON i.ItemCode = l.ItemCode
LEFT JOIN dbo.OWHS w ON w.WhsCode  = l.WhsCode
-- LEFT JOIN dbo.OCHP h ON h.AbsEntry = l.HsnEntry   -- table not in the temporary database
WHERE ISNULL(o.CANCELED, 'N') <> 'C';
```

## 5. Do values differ between lines of one order? (12,156 orders have more than one line, up to 1,160)

| Field | Orders where lines differ | Level |
|---|---|---|
| Delivery date (`ShipDate`) | 5 (e.g. SO 1653, 101541); equals header `DocDueDate` on 99.8 % of lines | line |
| HSN (`HsnEntry`) | 2,304 | line |
| HSN text (`U_HSN`) | 6 | line |
| VAT amount (`VatSum`) | 12 (same rate, amounts follow the line total); tax code differs in 1 | line (header holds the sum) |
| Warehouse | 1 | line |
| UoM | 14 | line |

## 6. Gaps

1. **Salesperson**: not filled in SAP (`SlpCode = -1` on every order, no user-defined alternative, `OHEM`/`OUSR` absent).
2. **HSN code**: needs `OCHP` (`AbsEntry`, `ChapterID`) in the temporary database. `U_HSN` covers 0.3 % of lines and one
   `HsnEntry` has two different `U_HSN` values, so deriving codes from it would be guesswork.
3. **Currency**: `Price` is in the document currency but `LineTotal`/`DocTotal` are in INR; 6,790 orders are USD/GBP/AUD.
   The mirror stores `UnitPrice` (doc currency) next to `LineTotal` (INR) today. Showing SAP-like figures needs `TotalFrgn`,
   `DocTotalFC`, `VatSumFrgn`/`VatSumFC`.
4. **Mirror columns missing**: header salesperson, `DocTotalFC`, tax / freight / rounding totals; line `TotalFrgn`, HSN,
   tax code / rate / sum, warehouse name. Adding them is an additive change to the portal's `sap.*` mirror (nullable columns),
   not to the SAP source, followed by one full import.
5. **UoM fallback**: the importer falls back to `RDR1.UomCode` = `Manual` for 52 lines; `OITM.SalUnitMsr` is the right fallback.
6. **Freight breakdown** (`RDR3`) is not available; only the header total `TotalExpns`.

## 7. Implementation (backend)

Mirror columns added (all nullable; filled by the next full import):

* `sap.SalesOrder`: `SalesPersonCode`, `SalesPersonName`, `DocRate`, `DocTotalFC`, `VatSum`/`VatSumFC`, `DiscountSum`/`DiscountSumFC`,
  `FreightTotal`/`FreightTotalFC` (`TotalExpns`), `RoundingDiff`/`RoundingDiffFC`.
* `sap.SalesOrderLine`: `VisualOrder`, `PriceCurrency`, `LineTotalFC`, `TaxCode`, `VatPercent`, `VatSum`/`VatSumFC`, `HsnEntry`, `HsnCode`,
  `WarehouseName`. `UomCode` now falls back past SAP's `Manual` to the item's sales / inventory unit.

Rules:

* **HSN**: `OCHP.ChapterID` via `RDR1.HsnEntry` when the source has `OCHP`, else `RDR1.U_HSN`. Both are optional
  (`SalesOrderSource:Tables:HsnCodes`, `SalesOrderSource:LineHsnTextColumn`); the source check on System Settings says which is used.
  Adding `OCHP` to the source later needs no code change, only a full import.
* **Salesperson**: `null` when SAP has `-1` ("-No Sales Employee-").
* **Currency**: the API returns amounts in the **document currency** (`currency`): the FC column for foreign-currency documents
  (`DocRate` ≠ 1), else the local column. A line's unit price is in its own `priceCurrency` (28 lines are priced in INR on USD/AUD orders).
* **Prices are not returned to Secondary Customer logins** (`pricesVisible: false`; prices, line totals, tax amounts and totals are
  `null`). They are TriSquare's prices to the primary customer. Administrators, auditors and primary customers see them.

API additions (existing fields unchanged):

* List rows: `customerCode`, `salesPerson`, `currency`, `docTotal`.
* Detail: `customerCode`, `salesPerson`, `currency`, `pricesVisible`, `totals { currency, linesTotal, discount, freight, vat, rounding, total }`;
  each line adds `uom`, `unitPrice`, `priceCurrency`, `lineTotal`, `deliveryDate`, `hsn`, `taxCode`, `vatPercent`, `vatSum`,
  `warehouseCode`, `warehouseName`. Lines are ordered as in SAP (`VisOrder`).

## 8. Sales Order list (Step 2)

One shared page script (`wwwroot/js/pages/orders.js`) serves Administrator *Sales Orders*, Auditor *Sales Orders*, Primary
*Sales Orders* and Secondary *Purchase Orders*. Primary *Sales Orders* lists all of the customer's orders, including
those shipped to its secondary customers (the Ship-to column tells them apart); the separate *My Customers' Sales Orders* page was
removed on 2026-12-05.

Columns: Order no. · Date · Delivery date · Customer · Ship-to · Customer PO · HSN ·
Ordered qty · Line total · VAT sum · Status. Project, QR generated and As-built were removed from the list (still in the API, and
As-built is still on the order detail). Line total and VAT sum are not shown to Secondary Customer logins (the API sends no amounts).

One row per order: the line values are aggregated in the same SQL query as the page (correlated sub-queries per order, no join
that multiplies rows), plus one query for the page's distinct HSN codes. Nothing is taken from a single line:

| Column | Source | Shown as |
|---|---|---|
| Delivery date | `RDR1.ShipDate` of all lines | the date when every line has the same date; otherwise earliest – latest and "N dates" (tooltip points to the detail) |
| Line total | Σ `RDR1.TotalFrgn` (foreign-currency documents) or Σ `RDR1.LineTotal` (INR) | amount in the document currency, e.g. `USD 190.00`, with "Sum of N lines"; before tax, freight and rounding |
| VAT sum | Σ `RDR1.VatSumFrgn` / Σ `RDR1.VatSum` (= `ORDR.VatSum`) | amount in the document currency; `0.00` when untaxed |
| HSN | distinct line HSN codes | one code, or "first +N more" with all codes in the tooltip; "on X of Y lines" when only some lines have one; `-` when none (most orders today, see gap 2) |

Search also matches the ship-to. Paging and the newest-first order are unchanged. The list has no column sorting or export
(it had none before this change).

## 9. Order drawer and Generate QR (Step 3)

**Drawer** (`wwwroot/js/components/order-drawer.js`, styles `.so-drawer*` in `app.css`): the **Open** button (last column) or the
order number opens the order in a panel on the right of the list page. The list is not reloaded or re-rendered, so closing (X,
Escape, or a click on the dimmed list) returns to the same page, search, filter and scroll position. A Ctrl/Cmd/middle click on the
order number still opens the full page `/order-detail.html`, which links from other pages (dispatch, products) keep using.

| Drawer part | Source (`GET /api/sales-orders/{id}`) |
|---|---|
| Sales order number, date, status | `ORDR.DocNum`, `DocDate`, `DocStatus` / `CANCELED` |
| Customer code — name | `ORDR.CardCode`, `ORDR.CardName` |
| Salesperson | `OSLP.SlpName` ("No salesperson in SAP" for `-1`, every order in the current data) |
| Line value / Quantity / Document total | Σ line totals / Σ `RDR1.Quantity` / `ORDR.DocTotal(FC)`, in the document currency |
| Lines: Line no., Item code, Item description, Quantity, Unit price, Line total, WHSE, UOM, Delivery date, HSN, VAT sum | section 3 (WHSE shows the code, name on hover; VAT sum shows tax code and rate underneath) |

Secondary customers see the same drawer without Line value, Document total, Unit price, Line total and VAT sum (prices are not sent to them).

**Generate QR** (`POST /api/sales-orders/{id}/qr-codes`, body `{ "lineIds": [...] }`, `Services/Portal/QrGenerationService.cs`).
The repository had the QR tables (`app.QrHeader`, `app.QrPanel`) and the pages that read them (QR Codes, QR detail, public `/qr/<token>`,
dashboards) but no code that created QR codes; this service is that one mechanism, on those tables, following the FRD rules also used
by the earlier Node implementation (`TS/services/qrService.js`):

* one QR batch per order line, one QR code per **panel** = whole ordered quantity of the line (fractional part ignored);
* **no duplicates**: only panels without a QR code get one (a second click answers 409 "already has a QR code"); runs are
  serialised with `sp_getapplock`, so two simultaneous clicks create the codes once;
* QR code `QR` + 10-digit running number (unique index), panel ID `<FG code>-0001` running per FG code across orders, scan token
  128-bit random (hex) for `/qr/<token>`; nothing is ever deleted;
* at most **5,000** QR codes per request (some lines are consumables with quantities up to 814,919): the drawer lets the administrator
  untick lines and says when the selection is too large;
* not for cancelled orders, nor for orders of SAP customers that are not portal (primary) customers — a QR batch belongs to a
  portal customer (foreign keys); the drawer shows the reason;
* **Administrators only** (`AdminOnly` policy). Primary, secondary and auditor logins see the per-line QR status but no button.
  The FRD's "as permitted" generation rights for customers are not defined, as in the Node implementation;
* every run is written to the audit log (`QrBatch`, with the code ranges).

The drawer's QR section lists, per line: panels, QR generated, pending and status; after a run it shows the generated code ranges and
reloads the counts. Generated codes appear at once on QR Codes, the QR detail page, the public scan page and the dashboards.
