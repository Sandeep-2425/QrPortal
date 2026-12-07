# QRPortal 2.0 – Database Design

SQL Server 2019 · EF Core 8 migrations · database `QRPortal`

## 1. Ownership: three schemas

| Schema | Owner | Rule |
|---|---|---|
| `sap` | SAP Business One (mirror) | Written **only** by the sync process. Column names follow Service Layer property names (`DocEntry`, `DocNum`, `CardCode`, `LineNum`, `BaseType/BaseEntry/BaseLine`). Standard fields only; no UDFs. |
| `app` | QRPortal | Business data that exists only in QRPortal. Every row has audit columns + `RowVersion`. |
| `log` | QRPortal | Append-only history. `log.AuditLog` additionally has a trigger rejecting UPDATE/DELETE. |

The SAP database is never touched; `sap.*` is filled later through the Service Layer.

## 2. ER diagram

```mermaid
erDiagram
    %% ---------- sap (mirror) ----------
    sap_Customer ||--o{ sap_SalesOrder : "CustomerId"
    sap_Customer ||--o{ sap_DeliveryNote : "CustomerId"
    sap_SalesOrder ||--|{ sap_SalesOrderLine : "SalesOrderId"
    sap_DeliveryNote ||--|{ sap_DeliveryNoteLine : "DeliveryNoteId"
    sap_SalesOrderLine ||--o{ sap_DeliveryNoteLine : "BaseEntry/BaseLine resolved"
    sap_Item ||--o{ sap_SalesOrderLine : "ItemId (optional)"
    sap_ItemGroup }o..o{ sap_Item : "ItemsGroupCode (soft)"

    %% ---------- tenants, users ----------
    sap_Customer ||--o| app_PrimaryCustomer : "same Id (tenant)"
    app_PrimaryCustomer ||--o{ app_SecondaryCustomer : ""
    app_SecondaryCustomer ||--o{ app_SecondaryCustomerOrderAccess : ""
    sap_SalesOrder ||--o{ app_SecondaryCustomerOrderAccess : ""
    app_PrimaryCustomer ||--o{ app_User : "customer users"
    app_SecondaryCustomer ||--o{ app_User : "secondary users"
    app_User ||--o{ app_UserRole : ""
    app_Role ||--o{ app_UserRole : ""

    %% ---------- as-built ----------
    sap_SalesOrder ||--o| app_AsBuiltLock : "1 per order"
    app_AsBuiltLock ||--o{ app_AsBuiltApproval : ""
    app_User ||--o{ app_AsBuiltApproval : "approver"

    %% ---------- QR ----------
    sap_SalesOrderLine ||--o{ app_QrHeader : "batch per line"
    app_QrHeader ||--|{ app_QrPanel : ""

    %% ---------- documents ----------
    app_DocumentType ||--o{ app_Document : ""
    app_Document ||--|{ app_DocumentVersion : ""
    app_QrHeader ||--o{ app_QrDocumentMap : ""
    app_QrPanel ||--o{ app_QrDocumentMap : "optional"
    app_Document ||--o{ app_QrDocumentMap : ""
    app_DocumentVersion ||--o{ app_QrDocumentMap : "pinned (optional)"

    %% ---------- dispatch ----------
    sap_SalesOrder ||--o{ app_DispatchAdvice : ""
    sap_DeliveryNote ||--o{ app_DispatchAdvice : "fulfilled by (optional)"
    app_DispatchAdvice ||--|{ app_DispatchAdviceLine : ""
    sap_SalesOrderLine ||--o{ app_DispatchAdviceLine : ""
    app_QrPanel ||--o{ app_DispatchAdviceLine : "optional"

    %% ---------- logs ----------
    app_QrPanel ||--o{ log_QrScanLog : ""
    app_Document ||--o{ log_DocumentAccessLog : ""
    app_QrPanel ||--o{ log_DocumentAccessLog : "optional"
    log_SapSyncRun ||--o{ log_SapSyncItemLog : ""
    log_SapSyncRun ||--o{ sap_SalesOrder : "LastSyncRunId"
```
`log.AuditLog` has no foreign keys by design (snapshot rows that must outlive what they describe).
`app_PrimaryCustomerId` links from every customer-scoped table to `app.PrimaryCustomer` are omitted from the diagram for readability.

## 3. Table catalogue

### sap – mirrored from SAP B1
| Table | SAP object | Notes |
|---|---|---|
| `sap.Customer` | BusinessPartners | Unique `CardCode`. |
| `sap.ItemGroup` | ItemGroups | Unique `GroupNumber`. |
| `sap.Item` | Items | Unique `ItemCode`. |
| `sap.SalesOrder` | Orders | **Unique `DocEntry`** (duplicate-sync guard); `DocNum`, `Series`, `NumAtCard`, `Project`, status/cancelled preserved. `CardCode/CardName` kept as on the document. |
| `sap.SalesOrderLine` | Orders.DocumentLines | Unique (`SalesOrderId`,`LineNum`). |
| `sap.DeliveryNote` | DeliveryNotes | Unique `DocEntry`. |
| `sap.DeliveryNoteLine` | DeliveryNotes.DocumentLines | Keeps raw `BaseType/BaseEntry/BaseLine` and a resolved `SalesOrderLineId`. |

Every header row carries `SyncedAtUtc`, `LastSyncRunId`, `SourceHash` (SHA-256 for change detection) and `SapUpdatedAt` (incremental watermark).

### app – QRPortal-managed
| Table | Purpose |
|---|---|
| `app.PrimaryCustomer` | Portal tenant. `Id` = `sap.Customer.Id` (shared key), so tenant and SAP customer cannot diverge. |
| `app.SecondaryCustomer` | Customer's customer, always under one primary. |
| `app.SecondaryCustomerOrderAccess` | Which orders a secondary customer may see. |
| `app.Role`, `app.User`, `app.UserRole` | Users and RBAC. `UserType` is Internal / PrimaryCustomer / SecondaryCustomer; a CHECK constraint ties type to customer columns. Password stored as hash only. Roles seeded: Administrator, InternalUser, Approver, CustomerUser. |
| `app.AsBuiltLock` | One lock per sales order (Open / PendingApproval / Locked). |
| `app.AsBuiltApproval` | Append-only approval rounds (`SubmissionNo`, `Level`, approver, decision). |
| `app.QrHeader` | QR batch for one sales-order line. |
| `app.QrPanel` | One QR/panel: short `QrCode`, unguessable `QrToken`, status. |
| `app.DocumentType` | Lookup (e.g. test certificate). Unseeded. |
| `app.Document` | Logical document per tenant (soft delete). |
| `app.DocumentVersion` | Version history: file metadata, SHA-256, storage path (files live outside SQL). Exactly one current version per document. |
| `app.QrDocumentMap` | Document ↔ QR mapping, batch-wide (`QrPanelId` NULL) or per panel; optional pinned version. |
| `app.DispatchAdvice` / `DispatchAdviceLine` | QRPortal dispatch records; optional link to the SAP delivery that fulfils it; lines optionally name panels. |

### log – history
| Table | Purpose |
|---|---|
| `log.QrScanLog` | Every scan, including unknown tokens (`QrPanelId` NULL, token kept). |
| `log.DocumentAccessLog` | View/download attempts, granted or denied. |
| `log.AuditLog` | General audit: who, what, entity, old/new JSON, correlation id. Append-only (trigger). |
| `log.SapSyncRun` | One row per sync run with counters and watermark. |
| `log.SapSyncItemLog` | Per-document outcome (Inserted/Updated/Failed; Unchanged not logged). |

## 4. How the requirements are enforced

* **No duplicate SAP sync** – unique indexes on `DocEntry` / `CardCode` / `ItemCode`; plus `UX_SapSyncRun_OneRunningPerType` allows only one running sync per object type.
* **SAP identifiers preserved** – `DocEntry`, `DocNum`, `Series`, `LineNum`, `BaseType/Entry/Line`, `CardCode`, `ItemCode` stored under their SAP names.
* **Customer-wise isolation** – structural, not just a filter. Child tables reference parents by composite keys `(Id, PrimaryCustomerId)` (e.g. `QrHeader` → `SalesOrder(Id, CustomerId)`), so a row can never reference another tenant's order, panel, document or delivery. Queries must still filter by `PrimaryCustomerId`; Row-Level Security is a possible later hardening.
* **No silent deletes** – all FKs are `NO ACTION`; documents use soft delete; audit table is trigger-protected.
* **Concurrency** – `RowVersion` on `app` entities.

## 5. Assumptions to confirm (please review)

1. **As-built lock is per sales order** (legacy was per order + item code).
2. **QR batch = one per sales-order line; panels are individual rows.** Legacy allowed "SO-less" QRs; the new design requires an order. Say if SO-less QRs are still needed.
3. **Dispatch advice is QRPortal-managed**; the SAP side is `sap.DeliveryNote`. Legacy `SAP_Dispatch_*` had a `Source` column, which suggests it may also come from elsewhere.
4. **Primary customer = SAP customer who orders; secondary = their downstream customer.**
5. **Documents** are stored as files with a path pointer, not as BLOBs.
6. Legacy features **not** included because they were not in the brief: print jobs, document passwords, per-folder permissions, system settings, QR sequence counter. Easy to add as separate migrations.
7. `sap.*` field list is the minimum; more standard fields can be added when the sync mapping is agreed.
8. Legacy `dbo.*` tables (incl. 4 user rows) are untouched and **not migrated**.

## 6. Migration workflow
```powershell
cd D:\Sandeep_Bisht\QRPortal
dotnet ef migrations add <Name> --project src\QRPortal.Api --output-dir Data\Migrations
dotnet ef database update --project src\QRPortal.Api
dotnet ef migrations script --idempotent --project src\QRPortal.Api -o database\scripts\<file>.sql   # for DBA review / prod
```
Tests: `database/tests/001_integrity_tests.sql` (run with `sqlcmd ... -I`; rolls back everything).
