# Sales Order data source

The portals read SAP data only from QRPortal's own `sap.*` mirror tables. An importer fills those tables from a
configurable, **read-only** source. Authentication, registration and all `app.*` tables are separate and are never
touched by the import.

```
source DB (read-only)  ->  ISalesOrderSource adapter  ->  SalesOrderImporter  ->  sap.* mirror  ->  portals / API / UI
                           (SQL + mapping, only place       (upsert by SAP key,
                            that knows SAP table names)      run log in log.SapSync*)
```

| Piece | File |
|---|---|
| Settings (non-secret) | `Configuration/SalesOrderSourceOptions.cs`, `appsettings.json` → `SalesOrderSource` |
| Source contract | `Integration/SalesOrders/ISalesOrderSource.cs` |
| SAP B1 SQL adapter | `Integration/SalesOrders/SapB1SqlSource.cs` |
| Code mapping (O/C → bost_Open/bost_Close …) | `Integration/SalesOrders/SapB1Mapping.cs` |
| Importer | `Integration/SalesOrders/SalesOrderImporter.cs` |
| Background runs and schedule | `Integration/SalesOrders/SalesOrderSyncRunner.cs` |
| Admin API | `Controllers/Portal/SapSyncController.cs` (`/api/sap-sync`, Administrator only) |
| Admin UI | System Settings page, `wwwroot/js/pages/sap-sync.js` |

## Configuration

Secret, never in a file in the repository:

```powershell
cd src\QRPortal.Api
dotnet user-secrets set "ConnectionStrings:SalesOrderSourceDb" "Server=...;Database=...;User Id=...;Password=...;TrustServerCertificate=True"
```

or the environment variable `ConnectionStrings__SalesOrderSourceDb`. The app forces `ApplicationIntent=ReadOnly` and runs
SELECT statements only; the login should still be read-only (`db_datareader`) on the source database.

Non-secret (appsettings or environment variables such as `SalesOrderSource__Provider`):

| Setting | Default | Meaning |
|---|---|---|
| `Provider` | `None` (`SapB1Sql` in Development) | `None` = no import; `SapB1Sql` = SAP B1 company database over SQL |
| `Schema`, `Tables:*` | `dbo`, `OCRD OITB OITM ORDR RDR1 ODLN DLN1 OSLP OWHS` | Where the SAP tables are; change if the source exposes views |
| `Tables:HsnCodes` | `OCHP` | Optional HSN master (`RDR1.HsnEntry` = `AbsEntry`, code in `ChapterID`); used only if it exists; empty = off |
| `LineHsnTextColumn` | `U_HSN` | Optional user-defined HSN text column on `RDR1`, used when the line has no HSN from the master; empty = off |
| `CustomerCardTypes` | `["C"]` | Business-partner types imported as customers |
| `ItemScope` | `Referenced` | `Referenced` = items used on orders/deliveries; `All` = whole item master |
| `DocumentsFrom` | null | Oldest document date to import |
| `ScheduleMinutes` | 0 | Automatic incremental import interval; 0 = manual |
| `RunOnStartup` | false | Incremental import once at startup |

## Running an import

* Administrator → System Settings → **Import changes now** / **Full re-import**.
* Command line: `dotnet run --launch-profile http -- sync-sales-orders` (add `--full` to re-read everything).

Incremental imports read rows whose `UpdateDate` (or `CreateDate`) is on or after the last completed run; unchanged rows
are skipped by hash. Rows that cannot be imported are listed per run (`log.SapSyncItemLog`) and shown on the settings page.
Mirror documents are never deleted, and an order whose customer changes in SAP is not moved (QR, dispatch and access records
are tied to the customer); both cases are logged for review.

## Moving to the production TRISQUARE SAP B1 database

* Same SAP B1 schema over SQL: change only the connection string (and `Schema`/`Tables` if needed). No code change.
* SAP Service Layer instead of SQL: add one `ISalesOrderSource` implementation that returns the same records and register it
  for a new `Provider` value in `ServiceCollectionExtensions.AddQrPortalSalesOrderSource`. The importer, mirror, portals and
  UI stay as they are.

Before switching, run a full import against an empty mirror, or make sure the `DocEntry`/`CardCode` values in the mirror come
from the same SAP company: the mirror is keyed by SAP keys.
